// 빌드 에이전트: 원격 머신(macOS·Linux)에서 상주. 신호(HTTP)를 받으면 받은 커밋으로 SCons 빌드.
// 실행: BUILD_AGENT_TOKEN=<토큰> node misc/scripts/build_agent.mjs
// 환경: BUILD_AGENT_TOKEN (필수), BUILD_AGENT_PORT (기본 8790), BUILD_AGENT_HOST (기본 0.0.0.0, Tailscale IP 권장),
//       BUILD_AGENT_PRE (빌드 전 셸, 예: "source ~/emsdk/emsdk_env.sh")
// API: POST /build?sha=<커밋>&args=<scons 인자> (본문 = 푸시 전 커밋 git bundle, 없으면 빈 본문)
//        → 로그 스트림, 끝줄 "@@FILES <json>"
//      GET /result/<job>, /log/<job>, /files/<job>/<파일>, /status
import { spawn, spawnSync } from "node:child_process";
import { createReadStream, createWriteStream, existsSync, mkdirSync, readdirSync, readFileSync, rmSync, statSync, copyFileSync, writeFileSync } from "node:fs";
import { createServer } from "node:http";
import { dirname, join, resolve } from "node:path";
import { cpus, freemem, homedir, hostname, loadavg, totalmem, uptime } from "node:os";
import { fileURLToPath } from "node:url";

const root = resolve(dirname(fileURLToPath(import.meta.url)), "..", "..");
const token = process.env.BUILD_AGENT_TOKEN;
if (!token) { console.error("BUILD_AGENT_TOKEN 필요"); process.exit(2); }
const port = Number(process.env.BUILD_AGENT_PORT || 8790);
const host = process.env.BUILD_AGENT_HOST || "0.0.0.0";
const pre = process.env.BUILD_AGENT_PRE ? `${process.env.BUILD_AGENT_PRE} && ` : "";
const out = join(root, "bin", "agent-jobs");
const self = fileURLToPath(import.meta.url);
const selfSource = readFileSync(self, "utf8");
let busy = false;
let current = null; // { job, child }
// /exec 미러와 허용 도구
const mirrorRoot = resolve(process.env.BUILD_AGENT_MIRROR || join(homedir(), "agent-mirror"));
mkdirSync(mirrorRoot, { recursive: true });
const EXEC_TOOLS = ["cmake", "g++", "clang++", "python3", "node", "cargo"];

// GitHub 토큰: 설치 때 agent.env 에 복사한 GH_TOKEN 은 다시 로그인하면 옛 값이 됨
// → 작업마다 gh 자체 로그인과 저장된 값 중 GitHub 이 받아 주는 것을 고름 (토큰 값은 로그에 남기지 않음)
const storedGhToken = process.env.GH_TOKEN || "";
const ghRun = (script, env = {}) => spawnSync("bash", ["-lc", script], { encoding: "utf8", timeout: 20000, env: { ...process.env, ...env } });
const pickGhToken = (log) => {
	const login = (ghRun("env -u GH_TOKEN -u GITHUB_TOKEN gh auth token").stdout || "").trim();
	for (const [name, value] of [["gh 로그인", login], ["agent.env", storedGhToken]]) {
		if (!value) { log.write(`[agent] GitHub 토큰 (${name}): 못 읽음\n`); continue; }
		const r = ghRun("gh api user --silent", { GH_TOKEN: value });
		if (r.status === 0) { process.env.GH_TOKEN = value; log.write(`[agent] GitHub 토큰: ${name} 사용\n`); return; }
		log.write(`[agent] GitHub 토큰 (${name}): ${/HTTP 401/.test(r.stderr || "") ? "만료 (HTTP 401)" : "확인 실패"}\n`);
	}
	log.write("[agent] ⚠ 확인된 GitHub 토큰 없음 → 업로드와 초안 다운로드가 실패할 수 있음\n");
};

// 단계별 시간 제한 (초): 빌드 BUILD_AGENT_BUILD_TIMEOUT 기본 7200, 검사 BUILD_AGENT_CHECK_TIMEOUT 기본 1800
const sh = (script, log, seconds = 7200) => new Promise((done) => {
	const child = spawn("bash", ["-lc", script], { cwd: root, detached: true });
	if (current) current.child = child;
	const timer = setTimeout(() => { log.write(`\n[agent] ✘ 시간 초과 ${seconds}s → 중단\n`); try { process.kill(-child.pid, "SIGKILL"); } catch {} }, seconds * 1000);
	child.stdout.on("data", (d) => log.write(d));
	child.stderr.on("data", (d) => log.write(d));
	child.on("close", (code) => { clearTimeout(timer); done(code ?? 124); });
});

createServer(async (req, res) => {
	const url = new URL(req.url, "http://x");
	if (req.headers.authorization !== `Bearer ${token}`) { res.writeHead(401).end(); return; }
	if (url.pathname === "/status") { res.end(busy ? `busy ${current?.job ?? ""}` : "idle"); return; }
	// 대시보드: 머신 정보, 최근 작업 목록
	if (url.pathname === "/info") {
		const head = spawnSync("git", ["rev-parse", "--short=10", "HEAD"], { cwd: root, encoding: "utf8" }).stdout.trim();
		res.setHeader("Content-Type", "application/json");
		res.end(JSON.stringify({ host: hostname(), platform: process.platform, arch: process.arch, cpus: cpus().length, load: loadavg(),
			mem_total_gb: Math.round(totalmem() / 1e9), mem_free_gb: Math.round(freemem() / 1e9 * 10) / 10, uptime_h: Math.round(uptime() / 360) / 10,
			busy, job: current?.job ?? null, head, node: process.version }));
		return;
	}
	if (url.pathname === "/jobs") {
		const list = existsSync(out) ? readdirSync(out).filter((d) => /^\d+$/.test(d)).sort().reverse().slice(0, Number(url.searchParams.get("n") || 15)) : [];
		const jobsOut = list.map((j) => {
			const m = join(out, j, "meta.json"), r = join(out, j, "result.json");
			if (existsSync(m)) return JSON.parse(readFileSync(m, "utf8"));
			const rr = existsSync(r) ? JSON.parse(readFileSync(r, "utf8")) : null;
			return { job: j, status: rr ? (rr.code === 0 ? "success" : "fail") : "unknown", started: Number(j), steps: [], checks: rr?.checks, files: rr?.files };
		});
		res.setHeader("Content-Type", "application/json");
		res.end(JSON.stringify(jobsOut));
		return;
	}
	// 진행 중 작업 취소
	if (req.method === "POST" && url.pathname === "/cancel") {
		if (current?.child) { try { process.kill(-current.child.pid, "SIGKILL"); } catch {} res.end(`cancel ${current.job}`); }
		else res.end("idle");
		return;
	}
	if (req.method === "GET" && url.pathname.startsWith("/files/")) {
		const file = resolve(out, decodeURIComponent(url.pathname.slice(7)));
		if (!file.startsWith(out) || !existsSync(file)) { res.writeHead(404).end(); return; }
		res.writeHead(200, { "Content-Length": statSync(file).size });
		createReadStream(file).pipe(res);
		return;
	}
	// 끊긴 뒤 다시 받기: GET /result/<job> → 결과 JSON (진행 중이면 202), GET /log/<job> → 로그
	if (req.method === "GET" && /^\/(result|log)\/\d+$/.test(url.pathname)) {
		const [, kind, job] = url.pathname.split("/");
		const file = join(out, job, kind === "result" ? "result.json" : "log.txt");
		if (!existsSync(file)) { res.writeHead(kind === "result" && existsSync(join(out, job)) ? 202 : 404).end(); return; }
		createReadStream(file).pipe(res);
		return;
	}
	// 원격 실행 (다른 저장소의 검사, 예: DeukPack serializer-gate 의 linux 빌드와 실행)
	//   POST /exec?root=<미러 상대 경로>&cwd=<미러 상대 경로>&argv=<JSON 배열>[&fresh=1]  본문 = root 아래 파일 tar.gz (없으면 빈 본문)
	//   → JSON { code, stdout, stderr, changed: <실행 중 바뀐 파일 tar.gz base64, build* 폴더 제외> }
	//   미러 = ~/agent-mirror. argv[0] = 허용 도구(cmake, g++, clang++, python3, node) 또는 미러 안 실행 파일만
	//   GET /exec-root → 미러 절대 경로
	if (url.pathname === "/exec-root") { res.end(mirrorRoot); return; }
	if (req.method === "POST" && url.pathname === "/exec") {
		if (busy) { res.writeHead(409).end("busy"); return; }
		const clean = (p) => (p || "").replace(/\\/g, "/").replace(/^\/+/, "");
		const rel = clean(url.searchParams.get("root"));
		const cwdRel = clean(url.searchParams.get("cwd") || rel);
		let argv;
		try { argv = JSON.parse(url.searchParams.get("argv") || "[]"); } catch { argv = []; }
		const inside = (p) => { const r = resolve(mirrorRoot, p); return r === mirrorRoot || r.startsWith(mirrorRoot + "/"); };
		const tool = argv[0];
		const allowed = typeof tool === "string" && (EXEC_TOOLS.includes(tool) || (tool.startsWith(mirrorRoot + "/") && inside(tool)));
		if (!rel || /(^|\/)\.\.(\/|$)/.test(rel + "/" + cwdRel) || !Array.isArray(argv) || !argv.every((a) => typeof a === "string") || !allowed) {
			res.writeHead(400).end("bad exec request");
			return;
		}
		busy = true;
		current = { job: `exec-${Date.now()}`, child: null };
		try {
			const base = resolve(mirrorRoot, rel);
			// fresh=1: 이전 실행이 남긴 파일 없이 받은 그대로 시작
			if (url.searchParams.get("fresh") === "1") rmSync(base, { recursive: true, force: true });
			mkdirSync(base, { recursive: true });
			const incoming = join(mirrorRoot, `.in-${process.pid}-${Date.now()}.tar.gz`);
			await new Promise((done) => req.pipe(createWriteStream(incoming)).on("finish", done));
			if (statSync(incoming).size > 0) spawnSync("tar", ["-xzf", incoming, "-C", base]);
			rmSync(incoming, { force: true });
			const marker = join(mirrorRoot, `.mark-${process.pid}-${Date.now()}`);
			writeFileSync(marker, "");
			const run = spawnSync(tool, argv.slice(1), { cwd: resolve(mirrorRoot, cwdRel), encoding: "utf8", maxBuffer: 512 * 1024 * 1024,
				timeout: Number(process.env.BUILD_AGENT_EXEC_TIMEOUT || 3600) * 1000 });
			// 실행 중 바뀐 파일만 돌려줌 (빌드 폴더 제외: 호출자는 결과 파일만 읽음)
			const list = spawnSync("bash", ["-lc", `cd "${base}" && find . -type f -newer "${marker}" -not -path '*/build*/*' -print0 | tar --null -T - -czf - | base64 -w0`],
				{ encoding: "utf8", maxBuffer: 1024 * 1024 * 1024 });
			rmSync(marker, { force: true });
			res.setHeader("Content-Type", "application/json");
			res.end(JSON.stringify({ code: run.error ? -1 : run.status, stdout: run.stdout ?? "", stderr: `${run.stderr ?? ""}${run.error ? String(run.error) : ""}`, changed: list.stdout.trim() }));
		} catch (e) {
			res.writeHead(500).end(String(e));
		} finally {
			busy = false;
			current = null;
		}
		return;
	}
	if (req.method !== "POST" || url.pathname !== "/build") { res.writeHead(404).end(); return; }
	if (busy) { res.writeHead(409).end("busy"); return; }
	busy = true;
	const job = `${Date.now()}`;
	current = { job, child: null };
	const dir = join(out, job);
	mkdirSync(dir, { recursive: true });
	res.on("error", () => {});
	res.writeHead(200, { "Content-Type": "text/plain; charset=utf-8" });
	// 로그 = 파일 + (연결이 살아 있으면) 응답
	const file = createWriteStream(join(dir, "log.txt"));
	const log = { write: (d) => { file.write(d); if (!res.destroyed) res.write(d); } };
	// 조용한 단계(다운로드 등)에도 연결 유지: 30초마다 빈 줄 신호
	const beat = setInterval(() => { if (!res.destroyed) res.write("​\n"); }, 30000);
	res.on("close", () => clearInterval(beat));
	let result;
	try {
		const bundle = join(dir, "src.bundle");
		await new Promise((done) => req.pipe(createWriteStream(bundle)).on("finish", done));
		const sha = (url.searchParams.get("sha") || "").replace(/[^0-9a-f]/g, "");
		const args = (url.searchParams.get("args") || "").replace(/[^\w=.,+\-:/~@ ]/g, ""); // 경로·static_gdextensions(lib.a:entry)·패키지@버전
		// 검사 = 저장소의 misc/scripts/agent_tests/<이름>.sh 만 (목록 밖 명령 실행 안 함)
		const tests = (url.searchParams.get("test") || "").split(",").map((t) => t.replace(/[^a-z0-9-]/g, "")).filter(Boolean);
		const release = (url.searchParams.get("release") || "").replace(/[^a-z-]/g, "");
		// 검사에 넘길 값 (허용 목록만): WEB_URL = 측정할 웹 빌드 zip 주소, BROWSER
		const testEnv = [...url.searchParams.getAll("env")]
			.map((kv) => kv.split("=", 2)).filter(([k, v]) => ["WEB_URL", "BROWSER"].includes(k) && /^[\w.:/%?&=+-]*$/.test(v ?? ""))
			.map(([k, v]) => `${k}='${v}'`).join(" ");
		const jobs = "$(getconf _NPROCESSORS_ONLN 2>/dev/null || sysctl -n hw.ncpu)";
		log.write(`[agent] job ${job}: ${sha.slice(0, 10)} scons ${args || "(없음)"} test=${tests.join(",") || "-"} release=${release || "-"}\n`);
		pickGhToken(log);
		// 원격 이력은 origin 에서, 푸시 전 커밋만 묶음(bundle)으로 받음
		const fetchBundle = statSync(bundle).size > 0 ? `git fetch -q "${bundle}" HEAD:refs/heads/agent-build -f && ` : "";
		// 웹 빌드: ~/emsdk 를 받은 커밋의 misc/scripts/emscripten-version 으로 설치·활성화
		// (macOS 기본 python 3.9 → brew python@3.12 있으면 EMSDK_PYTHON 지정)
		const emsdk = /platform=web/.test(args) && existsSync(join(homedir(), "emsdk", "emsdk_env.sh"))
			? `{ command -v brew >/dev/null && [ -x "$(brew --prefix python@3.12 2>/dev/null)/bin/python3.12" ] && export EMSDK_PYTHON="$(brew --prefix python@3.12)/bin/python3.12"; true; } && emver="$(tr -d '[:space:]' < misc/scripts/emscripten-version)" && ~/emsdk/emsdk install "$emver" >/dev/null && ~/emsdk/emsdk activate "$emver" >/dev/null && source ~/emsdk/emsdk_env.sh >/dev/null 2>&1 && `
			: "";
		// 단계 기록 (대시보드용): meta.json = { 작업 정보, steps: [{ name, status, start, end }] }
		const meta = { job, sha, args, tests, release, status: "running", started: Date.now(), ended: null,
			steps: [{ name: "소스" }, ...(args ? [{ name: "빌드" }] : []), ...tests.map((t) => ({ name: `검사 ${t}` })), ...(release ? [{ name: `릴리스 ${release}` }] : [])]
				.map((s) => ({ ...s, status: "pending", start: null, end: null })) };
		const saveMeta = () => writeFileSync(join(dir, "meta.json"), JSON.stringify(meta));
		const step = async (name, run) => {
			const s = meta.steps.find((x) => x.name === name);
			s.status = "running"; s.start = Date.now(); meta.current = name; saveMeta();
			const c = await run();
			s.status = c === 0 ? "pass" : "fail"; s.end = Date.now(); saveMeta();
			return c;
		};
		saveMeta();
		let code = await step("소스", () => sh(`git fetch -q origin && ${fetchBundle}git checkout -q -f ${sha} && touch "${dir}/.start"`, log, 600));
		// 엔진 빌드 캐시(~/godot-cache/<platform>): 비어 있으면 릴리스에서 받고, cache_path 로 사용
		// → 모듈 조합·정적 확장을 바꿔도 바뀐 부분만 컴파일 (misc/scripts/engine_cache.sh)
		const platform = args.match(/platform=([a-z]+)/)?.[1];
		const useCache = platform && !/cache_path=/.test(args) && process.env.BUILD_AGENT_NO_CACHE !== "1";
		const cacheFetch = useCache ? `{ bash misc/scripts/engine_cache.sh fetch ${platform} || true; } && ` : "";
		const cacheArg = useCache ? ` cache_path=${join(process.env.GODOT_CACHE_DIR || join(homedir(), "godot-cache"), platform)}` : "";
		// 릴리스 작업: 이미 최신이라 산출물이 안 생기는 경우 방지 → 이 플랫폼·대상의 bin 산출물을 지우고 다시 링크
		const target = args.match(/target=(\w+)/)?.[1];
		const relink = release && platform && target ? `rm -f bin/godot.${platform}.${target}.* && ` : "";
		if (code === 0 && args) code = await step("빌드", () => sh(`${pre}${emsdk}${cacheFetch}${relink}scons ${args}${cacheArg} -j${jobs}`, log, Number(process.env.BUILD_AGENT_BUILD_TIMEOUT || 7200)));
		const files = code === 0 && args
			? readdirSync(join(root, "bin")).filter((f) => { const p = join(root, "bin", f); return statSync(p).isFile() && statSync(p).mtimeMs > statSync(join(dir, ".start")).mtimeMs; })
			: [];
		for (const f of files) copyFileSync(join(root, "bin", f), join(dir, f));
		// 빌드 → 검사 → 통과 시 릴리스 업로드
		const checks = {};
		for (const t of tests) {
			if (code !== 0) break;
			if (!existsSync(join(root, "misc", "scripts", "agent_tests", `${t}.sh`))) { log.write(`[agent] ✘ 검사 없음: ${t}\n`); code = 2; break; }
			log.write(`\n[agent] ── 검사 ${t}\n`);
			const c = await step(`검사 ${t}`, () => sh(`${pre}${emsdk}JOB_DIR="${dir}" SCONS_ARGS="${args}" ${testEnv} bash misc/scripts/agent_tests/${t}.sh`, log, Number(process.env.BUILD_AGENT_CHECK_TIMEOUT || 1800)));
			checks[t] = c === 0 ? "pass" : "fail";
			if (c !== 0) code = c;
		}
		for (const f of readdirSync(dir)) if (!files.includes(f) && /\.(png|json|txt|zip)$/.test(f) && !["result.json", "log.txt", "meta.json"].includes(f)) files.push(f);
		if (code === 0 && release) {
			log.write(`\n[agent] ── 릴리스 ${release}\n`);
			code = await step(`릴리스 ${release}`, () => sh(`JOB_DIR="${dir}" bash misc/scripts/agent_release.sh ${release}`, log));
		}
		for (const s of meta.steps) if (s.status === "pending") s.status = "skip";
		meta.status = code === 0 ? "success" : code === 137 || code === 124 ? "cancelled" : "fail";
		meta.ended = Date.now(); meta.current = null; meta.checks = checks; meta.files = files; saveMeta();
		result = { code, job, files, checks, release: release && code === 0 ? release : null };
	} catch (e) {
		result = { code: 1, job, files: [], error: String(e) };
	} finally {
		busy = false;
		current = null;
		clearInterval(beat);
		writeFileSync(join(dir, "result.json"), JSON.stringify(result));
		file.end();
		if (!res.destroyed) res.end(`\n@@FILES ${JSON.stringify(result)}\n`);
		// 작업 중 체크아웃으로 에이전트 코드가 바뀌었으면 종료 → 서비스(launchd/systemd)가 새 코드로 재시작
		if (readFileSync(self, "utf8") !== selfSource || existsSync(join(dir, ".restart"))) { console.log("[agent] 코드·도구 갱신 → 재시작"); setTimeout(() => process.exit(0), 1000); }
	}
}).listen(port, host, () => console.log(`[agent] ${host}:${port} 대기 (소스 ${root})`));
