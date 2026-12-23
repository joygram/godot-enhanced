// 릴리스: 빌드 경로에 따라 분기.
//   로컬 빌드 → 바로 GitHub 릴리스 업로드
//   원격 빌드(빌드 에이전트) → 산출물 회수 후 바로 업로드
//   ci → GitHub Actions 워크플로 실행
// 사용: node misc/scripts/release.mjs <kind> <via> [scons 인자...]
//   kind: editor | web-template | dotnet-web
//   via:  local | ci | <에이전트 호스트>
//   예) node misc/scripts/release.mjs editor linux platform=linuxbsd target=editor
//       node misc/scripts/release.mjs web-template local platform=web target=template_release threads=no
//       node misc/scripts/release.mjs editor ci
// 태그: <kind>-<Godot 버전>-<ENHANCED_VERSION> (예: editor-4.7.2-0.1.1)
import { spawnSync } from "node:child_process";
import { existsSync, readFileSync, readdirSync, statSync, writeFileSync } from "node:fs";
import { dirname, join, resolve } from "node:path";
import { fileURLToPath } from "node:url";
import { BUNDLE } from "../gdx/lib/paths.mjs";

const root = resolve(dirname(fileURLToPath(import.meta.url)), "..", "..");
// 저장소를 못박는다 — 업스트림 원격이 있으면 gh 가 godotengine/godot 로 보낸다.
const REPO = "joygram/godot-enhanced";
const [kind, via, ...sconsArgs] = process.argv.slice(2);
const workflows = { editor: "enhanced_editor_release.yml", "web-template": "enhanced_web_template.yml", "dotnet-web": "enhanced_dotnet_release.yml" };
if (!workflows[kind] || !via || (via !== "ci" && sconsArgs.length === 0)) {
	console.error("사용: node misc/scripts/release.mjs <editor|web-template|dotnet-web> <local|ci|호스트> [scons 인자...]");
	process.exit(2);
}
const run = (cmd, args, opts = {}) => {
	const r = spawnSync(cmd, args, { cwd: root, stdio: "inherit", shell: process.platform === "win32" && cmd === "scons", ...opts });
	if (r.status !== 0) { console.error(`[release] ✘ ${cmd} ${args.join(" ")}`); process.exit(r.status ?? 1); }
};

// CI 경로
if (via === "ci") {
	// 저장소를 못박는다 — 업스트림 원격이 있으면 gh 가 godotengine/godot 로 보낸다.
	run("gh", ["workflow", "run", workflows[kind], "--ref", "main", "--repo", REPO]);
	console.log(`[release] ✔ CI 실행: ${workflows[kind]} (gh run list --workflow ${workflows[kind]})`);
	process.exit(0);
}

// 버전·태그
const ver = readFileSync(join(root, "version.py"), "utf8");
const pick = (k) => ver.match(new RegExp(`^${k}\\s*=\\s*(\\d+)`, "m"))[1];
const version = `${pick("major")}.${pick("minor")}.${pick("patch")}-${readFileSync(join(root, "ENHANCED_VERSION"), "utf8").trim()}`;
const tag = `${kind}-${version}`;
const sha = spawnSync("git", ["rev-parse", "HEAD"], { cwd: root, encoding: "utf8" }).stdout.trim();

// 빌드
// 릴리스 대상 = 이번 빌드 시작 뒤 생긴 zip·편집기 실행 파일 (job 로그·이전 작업 산출물 제외)
const releasable = (p, started) => statSync(p).isFile() && statSync(p).mtimeMs > started
	&& /\.(zip|exe|app|x86_64|arm64)$|\.editor\./.test(p) && !/\.(lib|exp|pdb|log)$/.test(p);
let files;
if (via === "local") {
	const stamp = join(root, "bin", ".release_start");
	writeFileSync(stamp, "");
	const started = statSync(stamp).mtimeMs;
	run(process.platform === "win32" ? "python" : "scons", process.platform === "win32" ? ["-m", "SCons", ...sconsArgs] : sconsArgs);
	files = readdirSync(join(root, "bin"))
		.map((f) => join(root, "bin", f))
		.filter((p) => releasable(p, started));
} else {
	const started = Date.now();
	run(process.execPath, [join("misc", "scripts", "remote_build.mjs"), via, ...sconsArgs, "--wait"]);
	const dir = join(root, "bin", "remote", via);
	files = readdirSync(dir).map((f) => join(dir, f)).filter((p) => releasable(p, started));
	// 다시 돌린 경우: 에이전트는 이미 빌드돼 있어 새 파일을 안 보냄 → 앞선 실행이 받아 둔 이 버전의 편집기를 올림
	// (앞선 실행이 빌드와 수신까지 하고 업로드에서만 실패했을 때)
	if (!files.length && kind === "editor") {
		const arg = (k) => sconsArgs.find((a) => a.startsWith(`${k}=`))?.slice(k.length + 1);
		const fetched = join(dir, `godot.${arg("platform")}.editor.${arg("arch")}`);
		const enhanced = version.split("-")[1];
		if (existsSync(fetched) && readFileSync(fetched).includes(`enhanced-${enhanced}`)) {
			console.log(`[release] 새 산출물 없음 → 받아 둔 ${enhanced} 편집기 사용: ${fetched}`);
			files = [fetched];
		}
	}
}
if (!files.length) { console.error("[release] ✘ 올릴 산출물 없음"); process.exit(1); }

// Windows = 시스템 bsdtar. PATH 의 Git Bash tar 는 D: 를 원격 주소로 읽고 zip 도 못 만듦
const TAR = process.platform === "win32" ? join(process.env.SystemRoot ?? "C:\\Windows", "System32", "tar.exe") : "tar";
// 편집기 = 설치기(install_godot.mjs·godot.mjs)가 찾는 이름 godot-<버전>-enhanced.<platform>.editor.<arch>.zip 로 묶음
if (kind === "editor") {
	files = files.map((f) => {
		const m = f.match(/godot\.(\w+)\.editor\.(\w+?)(?:\.console)?(?:\.exe)?$/);
		if (!m) return null;
		const zip = join(dirname(f), `godot-${version}-enhanced.${m[1]}.editor.${m[2]}.zip`);
		const parts = readdirSync(dirname(f)).filter((n) => n.startsWith(`godot.${m[1]}.editor.${m[2]}`) && !/\.(lib|exp|pdb|zip)$/.test(n)
			&& /\.mono/.test(n) === /\.mono/.test(f)); // C# 편집기(.mono)가 같은 폴더에 있어도 일반 편집기 zip 에 섞지 않음
		if (!existsSync(zip) || statSync(zip).mtimeMs < statSync(f).mtimeMs) run(TAR, ["-a", "-c", "-f", zip, "-C", dirname(f), ...parts,
			"-C", join(root, "misc"), ...BUNDLE.map((part) => `gdx/${part}`)]);
		return zip;
	}).filter((z, i, a) => z && a.indexOf(z) === i);
}

// 업로드 (릴리스 없으면 생성). 조회 실패가 네트워크 탓일 수 있어 3번 확인
const viewOk = () => spawnSync("gh", ["release", "view", tag, "--repo", REPO], { cwd: root, stdio: "ignore" }).status === 0;
const exists = viewOk() || viewOk() || viewOk();
// 조회 3번이 다 네트워크로 실패하면 이미 있는 릴리스를 또 만들려다 실패함 → 생성 실패는 넘기고 업로드(재시도)가 판정
if (!exists) {
	const created = spawnSync("gh", ["release", "create", tag, "--repo", REPO, "--target", sha, "--title", `${kind} ${version} (godot-enhanced)`, "--notes", `godot-enhanced ${version} — ${kind}. Built ${via === "local" ? "locally" : "on a build agent"} from ${sha.slice(0, 10)}.`], { cwd: root, stdio: "inherit" });
	if (created.status !== 0) console.error("[release] 릴리스 생성 실패 (이미 있거나 접속 문제) → 업로드로 계속");
}
// 릴리스 자산 = 템플릿 zip·편집기 묶음만 (빌드 중간 산출물 wasm·js 는 올리지 않음)
// GitHub 접속이 간헐적으로 시간 초과 → 업로드는 여러 번 시도 (--clobber 라 다시 올려도 같음)
const uploadArgs = ["release", "upload", tag, "--repo", REPO, ...files.filter((f) => !/\.(wasm|js)$/.test(f)), "--clobber"];
const UPLOAD_TRIES = 6;
let uploaded = false;
for (let attempt = 1; attempt <= UPLOAD_TRIES && !uploaded; attempt++) {
	uploaded = spawnSync("gh", uploadArgs, { cwd: root, stdio: "inherit" }).status === 0;
	if (!uploaded) console.error(`[release] 업로드 실패 (${attempt}/${UPLOAD_TRIES})${attempt < UPLOAD_TRIES ? " → 다시 시도" : ""}`);
}
if (!uploaded) { console.error(`[release] ✘ gh ${uploadArgs.join(" ")}`); process.exit(1); }
console.log(`[release] ✔ ${tag} ← ${files.length}개 (${via})\n  ${files.map((f) => f.slice(root.length + 1)).join("\n  ")}`);
