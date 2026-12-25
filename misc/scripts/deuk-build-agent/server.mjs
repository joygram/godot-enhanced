import { spawn, spawnSync } from "node:child_process";
import { createReadStream, createWriteStream, existsSync, mkdirSync, readdirSync, readFileSync, rmSync, statSync, writeFileSync } from "node:fs";
import { pipeline } from "node:stream/promises";
import { createServer } from "node:http";
import { join, resolve, sep } from "node:path";
import { cpus, freemem, homedir, hostname, loadavg, totalmem, uptime } from "node:os";
import { fileURLToPath } from "node:url";


export function serve({ root = process.cwd(), build, watch = [] } = {}) {
	const token = process.env.BUILD_AGENT_TOKEN;
	if (!token) { console.error("BUILD_AGENT_TOKEN 필요"); process.exit(2); }
	const port = Number(process.env.BUILD_AGENT_PORT || 8790);
	const host = process.env.BUILD_AGENT_HOST || "127.0.0.1";
	const out = join(root, "bin", "agent-jobs");
	const self = fileURLToPath(import.meta.url);
	const sources = [self, ...watch].map(file => [file, readFileSync(file, "utf8")]);
	let busy = false;
	let current = null; // { job, child }
	// /exec 미러와 허용 도구
	const mirrorRoot = resolve(process.env.BUILD_AGENT_MIRROR || join(homedir(), "agent-mirror"));
	mkdirSync(mirrorRoot, { recursive: true });
	const EXEC_TOOLS = ["cmake", "g++", "clang++", "python3", "node", "cargo"];


	// 단계별 시간 제한 (초): 빌드 BUILD_AGENT_BUILD_TIMEOUT 기본 7200, 검사 BUILD_AGENT_CHECK_TIMEOUT 기본 1800
	const sh = (script, log, seconds = 7200) => new Promise((done) => {
		const child = spawn("bash", ["-lc", script], { cwd: root, detached: true });
		if (current) current.child = child;
		const timer = setTimeout(() => { log.write(`\n[agent] ✘ 시간 초과 ${seconds}s → 중단\n`); try { process.kill(-child.pid, "SIGKILL"); } catch {} }, seconds * 1000);
		child.stdout.on("data", (d) => log.write(d));
		child.stderr.on("data", (d) => log.write(d));
		child.on("close", (code) => { clearTimeout(timer); done(code ?? 124); });
	});

	return createServer(async (req, res) => {
		const url = new URL(req.url, "http://x");
		if (req.headers.authorization !== `Bearer ${token}`) { res.writeHead(401).end(); return; }
		if (url.pathname === "/status") { res.end(busy ? `busy ${current?.job ?? ""}` : "idle"); return; }
		// 대시보드: 머신 정보, 최근 작업 목록
		if (url.pathname === "/info") {
			const head = spawnSync("git", ["rev-parse", "--short=10", "HEAD"], { cwd: root, encoding: "utf8" }).stdout?.trim() || "";
			res.setHeader("Content-Type", "application/json");
			res.end(JSON.stringify({ host: hostname(), platform: process.platform, arch: process.arch, cpus: cpus().length, load: loadavg(),
				mem_total_gb: Math.round(totalmem() / 1e9), mem_free_gb: Math.round(freemem() / 1e9 * 10) / 10, uptime_h: Math.round(uptime() / 360) / 10,
				agent: "deuk-build-agent", busy, job: current?.job ?? null, head, node: process.version }));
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
			if (!file.startsWith(out + sep) || !existsSync(file) || !statSync(file).isFile()) { res.writeHead(404).end(); return; }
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
			const tool = argv?.[0];
			const allowed = typeof tool === "string" && (EXEC_TOOLS.includes(tool) || (tool.startsWith(mirrorRoot + "/") && inside(tool)));
			if (!rel || resolve(mirrorRoot, rel) === mirrorRoot || !inside(rel) || !inside(cwdRel) || /(^|\/)\.\.(\/|$)/.test(rel + "/" + cwdRel) || !Array.isArray(argv) || !argv.every((a) => typeof a === "string") || !allowed) {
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
				await pipeline(req, createWriteStream(incoming));
				if (statSync(incoming).size > 0) spawnSync("tar", ["-xzf", incoming, "-C", base]);
				rmSync(incoming, { force: true });
				const marker = join(mirrorRoot, `.mark-${process.pid}-${Date.now()}`);
				writeFileSync(marker, "");
				const run = spawnSync(tool, argv.slice(1), { cwd: resolve(mirrorRoot, cwdRel), encoding: "utf8", maxBuffer: 512 * 1024 * 1024,
					timeout: Number(process.env.BUILD_AGENT_EXEC_TIMEOUT || 3600) * 1000 });
				// 실행 중 바뀐 파일만 돌려줌 (빌드 폴더 제외: 호출자는 결과 파일만 읽음)
				const list = spawnSync("bash", ["-o", "pipefail", "-c", `find . -type f -newer "$1" -not -path '*/build*/*' -print0 | tar --null -T - -czf - | base64`, "changes", marker],
					{ cwd: base, encoding: "utf8", maxBuffer: 1024 * 1024 * 1024 });
				rmSync(marker, { force: true });
				if (list.status !== 0) throw Error("Could not collect changed files");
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
		if (!build || req.method !== "POST" || url.pathname !== "/build") { res.writeHead(404).end(); return; }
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
			await pipeline(req, createWriteStream(bundle));
			result = await build({ root, dir, job, url, bundle, log, sh });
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
			if (sources.some(([file, source]) => !existsSync(file) || readFileSync(file, "utf8") !== source) || existsSync(join(dir, ".restart"))) { console.log("[agent] 코드·도구 갱신 → 재시작"); setTimeout(() => process.exit(0), 1000); }
		}
	}).listen(port, host, () => console.log(`[agent] ${host}:${port} 대기 (소스 ${root})`));
}
