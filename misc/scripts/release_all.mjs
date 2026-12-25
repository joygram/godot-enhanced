// 한 버전(ENHANCED_VERSION)의 릴리스 3종을 로컬·빌드 에이전트로 전부 빌드·업로드하고, 빠진 자산이 없는지 확인
// 사용: npm run release -- <editor|web|csharp ...> · npm run release:check -- <종류 ...> (빌드 없이 확인만)
//   릴리스에 빠진 자산만 빌드 → 성공한 것만 초안에 업로드 → 끝에 확인 (빠진 것 남으면 종료 코드 1)
//   종류마다 버전을 따로 관리: 바뀐 종류만 패치 버전을 올려(ENHANCED_VERSION) 그 종류만 공개
//   editor  → editor-<버전>      편집기 Windows·Linux(x86_64·arm64) + macOS universal   (build_editors.mjs)
//   web     → web-template-<버전> GDScript 웹 템플릿 4종 (threads·nothreads × 정적+SQLite·dlink) — linux 에이전트
//   csharp  → dotnet-web-<버전>  C# 웹 템플릿 4종 + 키트 (windows-x86_64·linux-x86_64·macos-arm64)
// Editor-only releases install verified unchanged templates into the new editor version folder.
// 에이전트 = 별칭 linux·mac (~/.config/godot-enhanced/agents.json, 저장소에 내부망 주소 금지)
import { spawnSync } from "node:child_process";
import { existsSync, readFileSync, rmSync, writeFileSync } from "node:fs";
import { dirname, join, resolve } from "node:path";
import { fileURLToPath } from "node:url";
import { gzipSync } from "node:zlib";
import { distribute, idleLinux, runPinned } from "./release_workers.mjs";
import { plan, products } from "./release_plan.mjs";
import { releaseAsset, releaseName } from "./release_name.mjs";

const root = resolve(dirname(fileURLToPath(import.meta.url)), "..", "..");
const REPO = "joygram/godot-enhanced";
const ver = readFileSync(join(root, "version.py"), "utf8");
const pick = (k) => ver.match(new RegExp(`^${k}\\s*=\\s*(\\d+)`, "m"))[1];
const version = `${pick("major")}.${pick("minor")}.${pick("patch")}-${readFileSync(join(root, "ENHANCED_VERSION"), "utf8").trim()}`;
const node = (...args) => spawnSync(process.execPath, args, { cwd: root, stdio: "inherit" }).status === 0;
const commit = () => spawnSync("git", ["rev-parse", "HEAD"], { cwd: root, encoding: "utf8" }).stdout.trim();
const remote = (host, ...args) => node(join("misc", "scripts", "remote_build.mjs"), host, ...args, "--wait");
const flags = ["accesskit=no", "debug_symbols=no"];

// 릴리스별 있어야 할 자산 (설치기 install.sh·install.ps1 와 소비 프로젝트가 찾는 이름)
const expected = {
	[`editor-${version}`]: ["windows.editor.x86_64", "windows.editor.arm64", "linuxbsd.editor.x86_64", "linuxbsd.editor.arm64", "macos.editor.universal"]
		.map((p) => `godot-${version}-enhanced.${p}.zip`),
	[`web-template-${version}`]: ["", ".nothreads", ".dlink", ".nothreads.dlink"].map((s) => `godot.web.template_release.wasm32${s}.zip`),
	[`dotnet-web-${version}`]: [
		...["template_release", "template_debug"].flatMap((t) => ["", ".nothreads"].map((s) => `godot.web.${t}.wasm32${s}.mono.zip`)),
		...["windows-x86_64", "linux-x86_64", "macos-arm64"].map((k) => `godot-${version}-enhanced.dotnet-web.${k}.zip`),
	],
};

// 빠진 자산만 빌드. 각 빌드는 성공해야 그 산출물을 올림 (실패 = 안 올림, 다음 항목 계속, 끝에 확인)
const has = (s) => (m) => m.includes(s);
const steps = {
	editor: (missing) => {
		const targets = { "windows.editor.x86_64": "windows-x86_64", "windows.editor.arm64": "windows-arm64", "linuxbsd.editor.x86_64": "linux-x86_64",
			"linuxbsd.editor.arm64": "linux-arm64", "macos.editor.universal": "mac-universal" };
		const want = Object.entries(targets).filter(([a]) => missing.some(has(`.${a}.zip`))).map(([, t]) => t);
		return node(join("misc", "scripts", "build_editors.mjs"), ...want);
	},
	// 정적 템플릿(C# 포함) = SQLite 내장(module_sqlite_enabled), dlink 템플릿 = GDExtension 용
	web: (missing) => [
		["wasm32.zip", ["module_sqlite_enabled=yes"]], ["wasm32.nothreads.zip", ["module_sqlite_enabled=yes", "threads=no"]],
		["wasm32.dlink.zip", ["dlink_enabled=yes"]], ["wasm32.nothreads.dlink.zip", ["dlink_enabled=yes", "threads=no"]],
	].filter(([a]) => missing.includes(`godot.web.template_release.${a}`))
		.map(([, v]) => remote("linux", "platform=web", "target=template_release", ...v, "--release", "web-template")).every(Boolean),
	csharp: async (missing) => {
		const results = [];
		// 머신별 편집기·glue 준비 → 빠진 템플릿 병렬 빌드 → 업로드 완료 후 키트 생성
		// (템플릿 = 빌드 단계로: 검사 단계 제한 1800s 로는 4종 못 끝냄)
		const tpls = [["template_release", ""], ["template_debug", ""], ["template_release", ".nothreads"], ["template_debug", ".nothreads"]]
			.filter(([t, s]) => missing.includes(`godot.web.${t}.wasm32${s}.mono.zip`));
		const lin = missing.some(has(".dotnet-web.linux-x86_64.zip"));
		if (tpls.length || lin) {
			const sha = commit();
			const linux = await distribute(idleLinux(), tpls,
				host => runPinned(host, sha, "platform=linuxbsd", "arch=x86_64", "target=editor",
					"module_mono_enabled=yes", ...flags, "--test", "dotnet-glue"),
				(host, [target, suffix]) => remoteTemplate(host, sha, target, suffix));
			if (!linux || commit() !== sha) return false;
			if (lin) results.push(remoteKit(linux, "linux-x86_64", "--pin", "--commit", sha, "--test", "dotnet-kit"));
		}
		if (results.includes(false)) return false;
		// mac: C# 편집기 arm64 → 키트
		if (missing.some(has(".dotnet-web.macos-arm64.zip")))
			results.push(remoteKit("mac", "macos-arm64", "platform=macos", "arch=arm64", "target=editor", "module_mono_enabled=yes", "vulkan=no", "angle=no", ...flags, "--test", "dotnet-kit"));
		// windows(이 PC): C# 편집기 → 키트 (Git Bash 로 dotnet_kit.sh)
		if (missing.some(has(".dotnet-web.windows-x86_64.zip"))) results.push(windowsKit());
		return results.every(Boolean);
	},
};
const tagOf = Object.fromEntries(Object.entries(products).map(([key, prefix]) => [key, prefix + "-" + version]));

// C# 웹 템플릿 = 에이전트가 빌드, 이 PC 가 업로드 (에이전트의 GitHub 로그인에 기대지 않음).
// 릴리스 템플릿은 함수 이름표도 함께 올림 (오류 위치 추적용)
async function remoteTemplate(host, sha, target, suffix) {
	const name = `godot.web.${target}.wasm32${suffix}.mono`;
	const dir = join(root, "bin", "remote", host);
	for (const file of [`${name}.zip`, `${name}.js.symbols`, `${name}.js.symbols.txt`]) rmSync(join(dir, file), { force: true });
	if (!await runPinned(host, sha, "platform=web", `target=${target}`, "module_mono_enabled=yes", "module_sqlite_enabled=yes", "optimize=speed", "lto=thin",
		...(suffix ? ["threads=no"] : []), "ccflags=-DNDEBUG", "linkflags=-sMALLOC=mimalloc", "--test", "dotnet-template")) return false;
	if (commit() !== sha) throw Error("HEAD changed during template build");
	const files = [join(dir, `${name}.zip`)];
	if (!existsSync(files[0])) { console.error(`[release-all] ✘ ${host} 가 ${name}.zip 을 돌려주지 않음`); return false; }
	if (target === "template_release") {
		const symbols = join(dir, `${name}.symbols.gz`);
		const raw = join(dir, `${name}.js.symbols`);
		writeFileSync(symbols, gzipSync(readFileSync(existsSync(raw) ? raw : raw + ".txt"), { level: 9 }));
		files.push(symbols);
	}
	ensureDraft("dotnet-web");
	return spawnSync("gh", ["release", "upload", tagOf.csharp, "-R", REPO, ...files.map((file) => releaseAsset("dotnet-web", file)), "--clobber"], { stdio: "inherit" }).status === 0;
}

function ensureDraft(kind) {
	const tag = `${kind}-${version}`;
	if (spawnSync("gh", ["release", "view", tag, "-R", REPO], { stdio: "ignore" }).status === 0) return;
	const sha = spawnSync("git", ["rev-parse", "HEAD"], { cwd: root, encoding: "utf8" }).stdout.trim();
	spawnSync("gh", ["release", "create", tag, "--draft", "-R", REPO, "--target", sha, "--title", releaseName(kind).title, "--notes", releaseName(kind).notes], { stdio: "inherit" });
}

// 에이전트가 키트를 못 올리고 돌려줬으면 (GitHub 로그인 만료) 이 PC 가 올림
function remoteKit(host, platform, ...args) {
	const file = join(root, "bin", "remote", host, `godot-${version}-enhanced.dotnet-web.${platform}.zip`);
	rmSync(file, { force: true });
	if (!remote(host, ...args)) return false;
	if (!existsSync(file)) return true;
	console.log(`[release-all] ${host} 가 돌려준 키트를 이 PC 에서 올림`);
	return spawnSync("gh", ["release", "upload", tagOf.csharp, "-R", REPO, releaseAsset("dotnet-web", file), "--clobber"], { stdio: "inherit" }).status === 0;
}

function windowsKit() {
	if (process.platform !== "win32") { console.error("[release-all] windows 키트는 Windows PC 에서"); return false; }
	const scons = spawnSync("python", ["-m", "SCons", "platform=windows", "arch=x86_64", "target=editor", "module_mono_enabled=yes", "d3d12=no", ...flags], { cwd: root, stdio: "inherit" });
	if (scons.status !== 0) return false;
	const bash = ["C:\\Program Files\\Git\\bin\\bash.exe", "C:\\Program Files (x86)\\Git\\bin\\bash.exe"].find(existsSync);
	if (!bash) { console.error("[release-all] Git Bash 없음 (Git for Windows 필요)"); return false; }
	return spawnSync(bash, ["misc/scripts/dotnet_kit.sh"], { cwd: root, stdio: "inherit" }).status === 0;
}

function missingOf(tag) {
	let r;
	for (let i = 0; i < 3; i++) if ((r = spawnSync("gh", ["release", "view", tag, "--repo", REPO, "--json", "assets", "--jq", ".assets[].name"], { encoding: "utf8" })).status === 0) break;
	const have = new Set(r.status === 0 ? r.stdout.split(/\r?\n/).filter(Boolean) : []);
	return expected[tag].filter((n) => !have.has(n));
}

function check() {
	let ok = true;
	console.log(`\n[release-all] 자산 확인 (${version})`);
	for (const [tag, names] of selected.map((s) => [tagOf[s], expected[tagOf[s]]])) {
		// 조회 실패가 네트워크(TLS) 탓일 수 있어 3번까지
		let r;
		for (let i = 0; i < 3; i++) if ((r = spawnSync("gh", ["release", "view", tag, "--repo", REPO, "--json", "assets", "--jq", ".assets[].name"], { encoding: "utf8" })).status === 0) break;
		const have = new Set(r.status === 0 ? r.stdout.split(/\r?\n/).filter(Boolean) : []);
		const missing = names.filter((n) => !have.has(n));
		ok &&= missing.length === 0;
		console.log(`  ${missing.length ? "✘" : "✔"} ${tag}${r.status !== 0 ? " (릴리스 없음)" : ""}${missing.length ? `\n      빠짐: ${missing.join("\n            ")}` : ""}`);
	}
	return ok;
}

const args = process.argv.slice(2);
if (args.includes("--plan") || args.includes("--build-changed")) {
	const [mode, base, ...requested] = args;
	if (!["--plan", "--build-changed"].includes(mode) || requested.some(key => !Object.hasOwn(products, key))) throw Error("Use --plan BASE or --build-changed BASE [editor web csharp]");
	const targets = plan(root, version, base);
	console.log(JSON.stringify({ version, targets }, null, 2));
	if (mode === "--plan") process.exit(0);
	if (spawnSync("git", ["status", "--porcelain"], { cwd: root, encoding: "utf8" }).stdout.trim()) throw Error("Commit changes before a release build");
	for (const key of requested.length ? new Set(requested) : Object.keys(targets)) {
		if (!targets[key].build) continue;
		const missing = missingOf(tagOf[key]);
		if (missing.length && !await steps[key](missing)) process.exit(1);
		if (missingOf(tagOf[key]).length) process.exit(1);
	}
	console.log("Selected build complete, still a draft. Publish with: npm run release -- <kind>");
	process.exit(0);
}
if (args.some(a => a.startsWith("--") && a !== "--check")) throw Error("Unknown release option");
const selected = args.filter((a) => !a.startsWith("--"));
const unknown = selected.filter((s) => !steps[s]);
if (unknown.length || !selected.length) { console.error(`배포할 종류를 지정: editor, web, csharp${unknown.length ? ` (알 수 없음: ${unknown.join(", ")})` : ""}`); process.exit(2); }
// 편집기만 새 버전이면 설치기가 쓸 웹 템플릿 버전이 설치기에 적혀 있어야 함
if (selected.includes("editor") && !selected.includes("web") && missingOf(tagOf.web).length)
	for (const file of ["install.sh", "install.ps1"])
		if (!readFileSync(join(root, file), "utf8").includes(tagOf.editor)) throw Error("Missing template mapping in " + file);
if (!args.includes("--check")) {
	for (const s of selected) {
		const missing = missingOf(tagOf[s]);
		if (!missing.length) { console.log(`\n[release-all] ── ${s}: ${tagOf[s]} 자산 다 있음 → 건너뜀`); continue; }
		console.log(`\n[release-all] ── ${s}: 빠진 ${missing.length}개 빌드·업로드\n  ${missing.join("\n  ")}`);
		if (!await steps[s](missing)) console.error(`[release-all] ✘ ${s} 일부 실패 — 실패한 산출물은 안 올림, 다음 단계 계속`);
	}
}
// 공개 = 지정한 종류의 자산이 다 찼을 때. 비면 초안으로 남아 설치기와 게임이 받지 않음
function publish() {
	const isDraft = (tag) => spawnSync("gh", ["release", "view", tag, "--repo", REPO, "--json", "isDraft", "--jq", ".isDraft"], { encoding: "utf8" }).stdout?.trim() === "true";
	const drafts = Object.keys(steps).filter((s) => selected.includes(s)).map((s) => tagOf[s]).filter(isDraft).reverse(); // 편집기를 마지막에 = 저장소 첫 화면의 최신
	return drafts.every((tag) => {
		const done = spawnSync("gh", ["release", "edit", tag, "--repo", REPO, "--draft=false", ...(tag === tagOf.editor ? ["--latest"] : [])], { stdio: "inherit" }).status === 0;
		console.log(`[release-all] ${done ? "✔ 공개" : "✘ 공개 실패"}: ${tag}`);
		return done;
	});
}

const complete = check();
if (args.includes("--check")) process.exit(complete ? 0 : 1);
if (!complete) console.error("[release-all] ✘ 빠진 자산이 있어 공개하지 않음 → npm run release 를 다시 실행하면 빠진 것만 빌드");
process.exit(complete && publish() ? 0 : 1);
