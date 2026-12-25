import { spawnSync } from "node:child_process";
import { copyFileSync, existsSync, readdirSync, statSync, writeFileSync } from "node:fs";
import { join } from "node:path";
import { homedir } from "node:os";
const pre = process.env.BUILD_AGENT_PRE ? `${process.env.BUILD_AGENT_PRE} && ` : "";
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

export async function build({ root, dir, job, url, bundle, log, sh }) {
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
	return { code, job, files, checks, release: release && code === 0 ? release : null };
}
