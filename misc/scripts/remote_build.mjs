// 원격 빌드 신호: 이 PC의 현재 커밋을 빌드 에이전트(build_agent.mjs)로 보내 빌드 → 산출물 회수.
// SSH 접속 없음. 푸시 전 커밋은 그것만 묶어(git bundle) 보냄, 나머지는 에이전트가 origin 에서 받음.
// 사용: node misc/scripts/remote_build.mjs <host> <scons 인자...>
//       node misc/scripts/remote_build.mjs <host> --resume <job>   (연결이 끊긴 빌드의 결과 받기)
//   예) node misc/scripts/remote_build.mjs mac platform=macos target=editor arch=arm64
// 에이전트: ~/.config/godot-enhanced/agents.json (저장소 밖, 커밋 금지 — 내부망 주소는 여기에만)
//   {"<별칭>": {"host": "<주소>", "token": "<토큰>"}} 또는 {"<host>": "<토큰>"}. 없으면 BUILD_AGENT_TOKEN. 포트: BUILD_AGENT_PORT (기본 8790)
// 산출물: bin/remote/<별칭>/
import { spawnSync } from "node:child_process";
import { appendFileSync, existsSync, mkdirSync, readFileSync, rmSync, writeFileSync } from "node:fs";
import { dirname, join, resolve } from "node:path";
import { homedir } from "node:os";
import { fileURLToPath } from "node:url";

const root = resolve(dirname(fileURLToPath(import.meta.url)), "..", "..");
const [host, ...rest] = process.argv.slice(2);
// 에이전트 설정 (내부망 정보 = 커밋 금지): 저장소 .env → 환경 변수 → ~/.config/godot-enhanced/agents.json
//   BUILD_AGENT_<별칭>_HOST=<주소>, BUILD_AGENT_<별칭>_TOKEN=<토큰>, BUILD_AGENT_PORT (예: .env.example)
const envFile = join(root, ".env");
if (existsSync(envFile)) for (const line of readFileSync(envFile, "utf8").split(/\r?\n/)) {
	const m = line.match(/^\s*([A-Z0-9_]+)\s*=\s*(.*?)\s*$/);
	if (m && process.env[m[1]] === undefined) process.env[m[1]] = m[2].replace(/^(['"])(.*)\1$/, "$2");
}
if (host === "--pair") {
	const { pairLinux } = await import("./pair_agent.mjs");
	await pairLinux(envFile, rest[0], rest[1], process.env.BUILD_AGENT_PORT);
	process.exit(process.exitCode ?? 0);
}
const key = host?.toUpperCase().replace(/[^A-Z0-9]/g, "_");
const agentsFile = join(homedir(), ".config", "godot-enhanced", "agents.json");
const agents = existsSync(agentsFile) ? JSON.parse(readFileSync(agentsFile, "utf8")) : {};
const entry = agents[host];
const token = process.env[`BUILD_AGENT_${key}_TOKEN`] || (typeof entry === "object" ? entry?.token : entry) || process.env.BUILD_AGENT_TOKEN;
const address = process.env[`BUILD_AGENT_${key}_HOST`] || (typeof entry === "object" && entry?.host) || host;
if (!host || rest.length === 0 || !token) {
	// 예) ... linux platform=linuxbsd target=editor --test smoke-editor --release editor
	console.error("사용: BUILD_AGENT_TOKEN=<토큰> node misc/scripts/remote_build.mjs <host> <scons 인자...> | --resume <job>");
	process.exit(2);
}
const port = process.env.BUILD_AGENT_PORT || 8790;
// 머신 순서 = 별칭 본체 → 예비 BUILD_AGENT_<별칭>_<이름>_HOST, _TOKEN (이름순). 앞 머신이 바쁘거나 꺼져 있으면 다음 머신
const pinned = rest.includes("--pin");
if (pinned) rest.splice(rest.indexOf("--pin"), 1);
const machines = [{ alias: host, address, token }];
for (const k of Object.keys(process.env).sort()) {
	const spare = k.match(new RegExp(`^BUILD_AGENT_(${key}_\\w+)_HOST$`))?.[1];
	if (!pinned && spare && process.env[k]) machines.push({ alias: spare.toLowerCase(), address: process.env[k], token: process.env[`BUILD_AGENT_${spare}_TOKEN`] || token });
}
for (const m of machines) { m.base = `http://${m.address}:${port}`; m.auth = { Authorization: `Bearer ${m.token}` }; }
const ask = async (m, path) => {
	try { const r = await fetch(`${m.base}${path}`, { headers: m.auth, signal: AbortSignal.timeout(8000) }); return { code: r.status, text: await r.text() }; }
	catch { return { code: 0, text: "응답 없음" }; }
};
let { base, auth } = machines[0];
const use = (m) => ({ base, auth } = m);
// 작업 번호가 있는 머신으로 (머신이 여럿일 때 --follow, --resume)
async function useJob(job) {
	if (machines.length < 2) return;
	for (const m of machines) if ([200, 202].includes((await ask(m, `/result/${job}`)).code)) return use(m);
}
async function pickIdle() {
	for (const m of machines) {
		const s = await ask(m, "/status");
		if (s.code === 200 && s.text.startsWith("idle")) return m;
		console.error(`[remote-build] ${m.alias}: ${s.code === 200 || !s.code ? s.text : `거부 (${s.code})`} → 건너뜀`);
	}
	return null;
}
const git =(...args) => spawnSync("git", args, { cwd: root, encoding: "utf8" });
const sleep = (ms) => new Promise((done) => setTimeout(done, ms));

// 이 PC 로그 파일 경로
function localLog(job) {
	const dir = join(root, "bin", "remote", host);
	mkdirSync(dir, { recursive: true });
	return join(dir, `job-${job}.log`);
}

async function download(result) {
	if (result.code !== 0) {
		const log = await (await fetch(`${base}/log/${result.job}`, { headers: auth })).text();
		console.error(log.split("\n").slice(-30).join("\n"));
		console.error(`[remote-build] ✘ 빌드 실패 (${result.code}) job ${result.job}`);
		process.exit(1);
	}
	const local = join(root, "bin", "remote", host);
	mkdirSync(local, { recursive: true });
	for (const f of result.files) {
		const r = await fetch(`${base}/files/${result.job}/${encodeURIComponent(f)}`, { headers: auth });
		writeFileSync(join(local, f), Buffer.from(await r.arrayBuffer()));
	}
	console.log(`[remote-build] ✔ ${result.files.length}개 → bin/remote/${host}/\n  ${result.files.join("\n  ")}`);
	if (result.checks && Object.keys(result.checks).length) console.log(`[remote-build] 검사: ${Object.entries(result.checks).map(([k, v]) => `${k}=${v}`).join(", ")}`);
	if (result.release) console.log(`[remote-build] 릴리스 업로드: ${result.release}`);
}

// Parallel releases use explicit aliases. Never move a later step to a different build tree.
if (rest[0] === "--idle") {
	const seen = new Set();
	const available = await Promise.all(machines.filter(m => {
		if (seen.has(m.base)) return false;
		seen.add(m.base);
		return true;
	}).map(async m => {
		const s = await ask(m, "/status");
		if (s.code === 200 && s.text.startsWith("idle")) return m.alias;
		console.error(`[remote-build] ${m.alias}: ${s.code === 200 ? s.text : s.code || "offline"}`);
		return null;
	}));
	console.log(JSON.stringify(available.filter(Boolean)));
	process.exit(0);
}

// 상태·취소
if (rest[0] === "--status") {
	for (const m of machines) { const s = await ask(m, "/status"); console.log(`[remote-build] ${m.alias}: ${s.code === 200 || !s.code ? s.text : `거부 (${s.code})`}`); }
	process.exit(0);
}
if (rest[0] === "--cancel") {
	const busy = [];
	for (const m of machines) if ((await ask(m, "/status")).text.startsWith("busy")) busy.push(m);
	if (busy.length > 1) { console.error(`[remote-build] 둘 이상 작업 중 → 별칭으로 지정: ${busy.map((m) => m.alias).join(", ")}`); process.exit(1); }
	const m = busy[0] ?? machines[0];
	const r = await fetch(`${m.base}/cancel`, { method: "POST", headers: m.auth });
	console.log(`[remote-build] ${m.alias}: ${await r.text()}`);
	process.exit(0);
}
// 쓸 머신의 별칭만 출력: 여러 작업을 같은 머신에 보내야 할 때 (release_all.mjs)
if (rest[0] === "--pick") {
	const m = await pickIdle();
	if (!m) { console.error(`[remote-build] ✘ ${host}: 쓸 수 있는 머신 없음`); process.exit(1); }
	console.log(m.alias);
	process.exit(0);
}

// 진행 로그 따라 보기: 원격 로그를 bin/remote/<host>/job-<번호>.log 로 받으며 화면에도 출력, 끝나면 결과 수신
if (rest[0] === "--follow") {
	let job = rest[1];
	if (!job) for (const m of machines) { job = (await ask(m, "/status")).text.match(/^busy (\d+)/)?.[1]; if (job) { use(m); break; } }
	else await useJob(job);
	if (!job) { console.error(`[remote-build] ${host}: 진행 중 작업 없음`); process.exit(1); }
	const file = localLog(job);
	console.log(`[remote-build] ${host} job ${job} → ${file}`);
	let shown = 0;
	for (;;) {
		const text = await (await fetch(`${base}/log/${job}`, { headers: auth })).text();
		if (text.length > shown) { process.stdout.write(text.slice(shown)); shown = text.length; writeFileSync(file, text); }
		const r = await fetch(`${base}/result/${job}`, { headers: auth });
		if (r.status === 200) { await download(await r.json()); process.exit(0); }
		if (r.status !== 202) { console.error(`[remote-build] ✘ job ${job} 없음 (${r.status})`); process.exit(1); }
		await sleep(5000);
	}
}

// 끊긴 빌드 이어 받기
if (rest[0] === "--resume") {
	const job = rest[1];
	await useJob(job);
	for (;;) {
		const r = await fetch(`${base}/result/${job}`, { headers: auth });
		if (r.status === 200) { await download(await r.json()); process.exit(0); }
		if (r.status !== 202) { console.error(`[remote-build] ✘ job ${job} 없음 (${r.status})`); process.exit(1); }
		await sleep(15000);
	}
}

const machine = await pickIdle();
if (!machine) { console.error(`[remote-build] ✘ ${host}: 쓸 수 있는 머신 없음`); process.exit(1); }
use(machine);
if (machines.length > 1) console.log(`[remote-build] 머신: ${machine.alias}`);

// 푸시 전 커밋만 묶음
const commit = rest.indexOf("--commit");
const sha = commit < 0 ? git("rev-parse", "HEAD").stdout.trim() : rest.splice(commit, 2)[1];
if (!/^[a-f0-9]{40}$/.test(sha ?? "") || git("cat-file", "-e", sha + "^{commit}").status !== 0) throw Error("Invalid build commit");
git("fetch", "-q", "origin");
const pushed = git("merge-base", "--is-ancestor", sha, "origin/main").status === 0;
let body = Buffer.alloc(0);
if (!pushed) {
	if (sha !== git("rev-parse", "HEAD").stdout.trim()) throw Error("Unpublished build commit changed during dispatch");
	const bundle = join(root, "bin", "remote", host, `godot-enhanced-${process.pid}.bundle`);
	mkdirSync(dirname(bundle), { recursive: true });
	const b = spawnSync("git", ["bundle", "create", bundle, "origin/main..HEAD"], { cwd: root, stdio: ["ignore", "ignore", "inherit"] });
	if (b.status !== 0) process.exit(1);
	body = readFileSync(bundle);
	rmSync(bundle);
}
// --test a,b (misc/scripts/agent_tests/<이름>.sh), --release <kind> (검사 통과 시 에이전트가 GitHub 릴리스 업로드)
const opt = (name) => { const i = rest.indexOf(name); if (i < 0) return ""; const v = rest[i + 1] ?? ""; rest.splice(i, 2); return v; };
const waitAll = rest.includes("--wait") && (rest.splice(rest.indexOf("--wait"), 1), true);
const test = opt("--test");
const release = opt("--release");
const sconsArgs = rest;
console.log(`[remote-build] ${host} ← ${sha.slice(0, 10)} (${pushed ? "푸시됨" : `미푸시 묶음 ${(body.length / 1048576).toFixed(1)}MB`}) : scons ${sconsArgs.join(" ") || "(없음)"}${test ? ` → 검사 ${test}` : ""}${release ? ` → 릴리스 ${release}` : ""}`);
const q = new URLSearchParams({ sha, args: sconsArgs.join(" "), test, release });
// --env KEY=VAL (검사에 넘김, 에이전트 허용 목록: WEB_URL, BROWSER). 여러 번 가능
for (let i; (i = sconsArgs.indexOf("--env")) >= 0;) { q.append("env", sconsArgs[i + 1] ?? ""); sconsArgs.splice(i, 2); }
q.set("args", sconsArgs.join(" "));
const res = await fetch(`${base}/build?${q}`, { method: "POST", headers: auth, body });
if (!res.ok) { console.error(`[remote-build] ✘ ${res.status} ${await res.text()}`); process.exit(1); }

// 로그 스트림 → 끝줄 @@FILES. 끊기면 --resume 안내
let tail = "";
let job = "";
let logFile = "";
const decoder = new TextDecoder();
try {
	for await (const chunk of res.body) {
		const text = decoder.decode(chunk, { stream: true }).replace(/​\n/g, "");
		tail = (tail + text).slice(-4000);
		if (!job && (job = tail.match(/\[agent\] job (\d+)/)?.[1] ?? "")) {
			logFile = localLog(job);
			console.log(`[remote-build] 로그 파일: ${logFile}`);
			writeFileSync(logFile, "");
		}
		if (logFile) appendFileSync(logFile, text);
		// 기본 = 작업 번호만 받고 바로 반환 (에이전트는 계속). --wait 면 끝까지 따라감
		if (job && !waitAll) {
			console.log(`[remote-build] 보냄: ${host} job ${job} — 진행: --follow ${job} | 상태: --status | 취소: --cancel`);
			process.exit(0);
		}
		process.stdout.write(text.replace(/\n@@FILES .*\n?$/s, ""));
	}
} catch { /* 연결 끊김 */ }
const done = tail.match(/@@FILES (\{.*\})/s);
if (!done) {
	console.error(`\n[remote-build] 연결 끊김 — 빌드는 계속될 수 있음. 이어 보기: node misc/scripts/remote_build.mjs ${host} --follow ${job}`);
	process.exit(3);
}
await download(JSON.parse(done[1]));
