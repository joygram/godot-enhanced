// Release all three GE products from one clean commit via the DeukBuilder coordinator.
import { spawnSync } from "node:child_process";
import { existsSync, readFileSync, rmSync, writeFileSync } from "node:fs";
import { dirname, join, resolve } from "node:path";
import { fileURLToPath } from "node:url";
import { gzipSync } from "node:zlib";
import { distribute, idleLinux, runPinned } from "./release_workers.mjs";
import { plan, products } from "./release_plan.mjs";
import { inspect, inventory } from "./release_inventory.mjs";
import { releaseAsset, releaseName, releaseVersion } from "./release_name.mjs";

const root = resolve(dirname(fileURLToPath(import.meta.url)), "..", "..");
const REPO = "joygram/godot-enhanced";
const version = releaseVersion;
const node = (...args) => spawnSync(process.execPath, args, { cwd: root, stdio: "inherit" }).status === 0;
const commit = () => spawnSync("git", ["rev-parse", "HEAD"], { cwd: root, encoding: "utf8" }).stdout.trim();
const remote = (host, ...args) => node(join("misc", "scripts", "remote_build.mjs"), host, ...args, "--wait");
const flags = ["accesskit=no", "debug_symbols=no"];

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
		.every(([suffix, flags]) => {
			const name = "godot.web.template_release." + suffix;
			const file = join(root, "bin", "remote", "linux", name);
			rmSync(file, {force:true});
			if (!remote("linux", "--pin", "--commit", commit(), "platform=web", "target=template_release", ...flags, "--test", "web-template")) return false;
			checkSource();
			ensureDraft("web-template");
			return existsSync(file) && spawnSync("gh", ["release","upload",tagOf.web,"-R",REPO,releaseAsset("web-template",file)], {stdio:"inherit"}).status === 0;
		}),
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
			if (lin) {
				const kitHost = process.env.GE_LINUX_KIT_WORKER || linux;
				if (kitHost !== linux && !await runPinned(kitHost, sha, "platform=linuxbsd", "arch=x86_64", "target=editor", "module_mono_enabled=yes", ...flags, "--test", "dotnet-glue")) return false;
				results.push(remoteKit(kitHost, "linux-x86_64", "--pin", "--commit", sha, "--test", "dotnet-kit"));
			}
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
	const base = file.replace(/\.zip$/, ".base.zip");
	rmSync(base, { force: true });
	if (!remote(host, ...args)) return false;
	checkSource();
	if (platform === "macos-arm64") {
		if (!existsSync(base)) return false;
		if (spawnSync("python", ["misc/scripts/complete_macos_kit.py", base, file, tagOf.csharp, sha], {cwd:root, stdio:"inherit"}).status !== 0) return false;
		checkSource();
	}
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

const args = process.argv.slice(2);
if (args[0] === "--plan" && args.length === 2) {
	console.log(JSON.stringify({version, targets:plan(root, version, args[1])}, null, 2));
	process.exit(0);
}

function status() {
	const {releases, tags} = inventory();
	return inspect(version, releases, tags);
}
if (args.length === 1 && args[0] === "--check") {
	const report = status();
	console.log(JSON.stringify(report, null, 2));
	process.exit(report.publicReady ? 0 : 1);
}
if (args.length === 0) {
	const command = ["run", "release-all", "linux"];
	const result = spawnSync("dbuilder", command, { cwd:root, stdio:"inherit", shell:process.platform === "win32" });
	if (result.error) throw result.error;
	process.exit(result.status ?? 1);
}
if (args.length !== 2 || !["--coordinated", "--stage"].includes(args[0]) || args[1] !== commit())
	throw Error("Use npm run release for the full release, or --plan BASE / --check for read-only checks");
const sha = args[1];
function checkSource() {
	const git = spawnSync("git", ["status", "--porcelain"], {cwd:root, encoding:"utf8"});
	if (git.status !== 0 || git.stdout.trim() || commit() !== sha) throw Error("Release requires the same clean commit throughout");
}
checkSource();
const todo = readFileSync(join(root,"TODO.md"), "utf8");
const gate = todo.split("<!-- release-optimizations:start -->")[1]?.split("<!-- release-optimizations:end -->");
if (gate?.length !== 2 || !/^- \[x\] /m.test(gate[0]) || /^- \[ \] /m.test(gate[0])) throw Error("Finish the GE optimization checklist in TODO.md before building a release");

const selected = Object.keys(products);
const initial = status();
for (const row of initial.rows) {
	if ((row.state !== "missing" || row.sha) && row.sha !== sha) throw Error("Different commit for " + row.tag);
	if (row.state === "prerelease" || (row.state === "published" && row.missing.length))
		throw Error("Cannot replace public assets on " + row.tag);
}
for (const key of selected) {
	checkSource();
	const { missing } = initial.rows.find(row => row.tag === tagOf[key]);
	if (missing.length && !await steps[key](missing)) throw Error("Failed building " + key + ". Keep drafts and retry.");
}
checkSource();
const built = status();
if (!built.aligned || built.rows.some(r => r.sha !== sha)) throw Error("Incomplete or mismatched GE artifacts. Drafts retained.");
if (args[0] === "--stage") { console.log("All three releases staged", sha); process.exit(0); }
function publish() {
	const isDraft = tag => built.rows.some(row => row.tag === tag && row.state === "draft");
	const drafts = Object.keys(steps).filter((s) => selected.includes(s)).map((s) => tagOf[s]).filter(isDraft).reverse(); // 편집기를 마지막에 = 저장소 첫 화면의 최신
	return drafts.every((tag) => {
		checkSource();
		const done = spawnSync("gh", ["release", "edit", tag, "--repo", REPO, "--draft=false", ...(tag === tagOf.editor ? ["--latest"] : [])], { stdio: "inherit" }).status === 0;
		console.log(`[release-all] ${done ? "✔ 공개" : "✘ 공개 실패"}: ${tag}`);
		return done;
	});
}

if (!publish() || !status().publicReady) throw Error("Release incomplete. Retry from the same commit.");
