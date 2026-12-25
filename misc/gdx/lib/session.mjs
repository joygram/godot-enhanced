// 켜진 게임 세션: 띄우기, 요청, 끄기. 명령줄, 워크벤치 서버, 검사 실행기가 함께 쓴다.
import { spawn, spawnSync } from "node:child_process";
import { randomBytes } from "node:crypto";
import { closeSync, existsSync, mkdirSync, openSync, readdirSync, readFileSync, rmSync, writeFileSync } from "node:fs";
import { connect } from "node:net";
import { dirname, join, resolve } from "node:path";
import { GDX, sessionsDir } from "./paths.mjs";

// 엔진이 user:// 의 뿌리를 정할 때 읽는 운영체제 변수. 세션마다 바꿔 실제 저장 파일과 나눈다.
export const DATA_HOME = { win32: "APPDATA", darwin: "HOME" }[process.platform] ?? "XDG_DATA_HOME";
const sleep =(ms) => new Promise((done) => setTimeout(done, ms));

// code: failed = 게임이 거절, usage = 잘못된 사용, no_session = 켜진 게임 없음, timeout = 제한 시간 초과
export class GdxError extends Error {
	constructor(code, message, detail) {
		super(message);
		this.code = code;
		this.detail = detail;
	}
}

export function findProject(from = process.cwd()) {
	for (let dir = resolve(from); ; dir = dirname(dir)) {
		if (existsSync(join(dir, "project.godot"))) return dir;
		if (dirname(dir) === dir) throw new GdxError("usage", `project.godot not found from ${from}. Use --project.`);
	}
}

export function findEngine(given) {
	const win = process.platform === "win32";
	const arch = process.arch === "arm64" ? "arm64" : "x86_64";
	const names = win ? [`godot.windows.editor.${arch}.exe`, `godot.windows.editor.${arch}.mono.exe`]
		: process.platform === "darwin" ? [`godot.macos.editor.${arch}`, "Godot.app/Contents/MacOS/Godot"]
			: [`godot.linuxbsd.editor.${arch}`, `godot.linuxbsd.editor.${arch}.mono`];
	const wanted = given || process.env.GDX_ENGINE;
	if (wanted) {
		if (existsSync(wanted)) return resolve(wanted);
		throw new GdxError("usage", `engine not found: ${wanted}`);
	}
	// 저장소의 bin 먼저, 다음은 설치 폴더 (gdx 폴더 옆).
	for (const dir of [resolve(GDX, "..", "..", "bin"), dirname(GDX)]) {
		for (const name of names) if (existsSync(join(dir, name))) return join(dir, name);
	}
	throw new GdxError("usage", "engine not found. Use --engine or GDX_ENGINE.");
}

export function sessionDir(project, name = "main") {
	if (!/^[\w-]+$/.test(name)) throw new GdxError("usage", `bad session name: ${name}`);
	return join(sessionsDir(project), name);
}

function readSession(project, name) {
	const file = join(sessionDir(project, name), "session.json");
	if (!existsSync(file)) throw new GdxError("no_session", `no session "${name}". Start one with: gdx run`);
	return JSON.parse(readFileSync(file, "utf8"));
}

// 요청 하나 = 연결 하나. 줄 하나를 보내고 줄 하나를 받는다.
function send(session, cmd, args, timeoutMs) {
	return new Promise((done, fail) => {
		const socket = connect(session.port, "127.0.0.1");
		const chunks = [];
		let settled = false;
		const finish = (action) => { if (!settled) { settled = true; clearTimeout(timer); socket.destroy(); action(); } };
		const timer = setTimeout(() => finish(() => fail(new GdxError("timeout", `no answer to "${cmd}" in ${timeoutMs / 1000}s`))), timeoutMs);
		socket.on("connect", () => socket.write(JSON.stringify({ key: session.key, cmd, args }) + "\n"));
		socket.on("data", (chunk) => {
			chunks.push(chunk);
			if (chunk[chunk.length - 1] !== 10) return;
			finish(() => {
				const answer = JSON.parse(Buffer.concat(chunks).toString("utf8"));
				if (answer.ok) return done(answer.result);
				const error = answer.error;
				const message = typeof error === "string" ? error : error.message;
				fail(new GdxError(message === "timeout" ? "timeout" : "failed", message, typeof error === "string" ? undefined : error));
			});
		});
		socket.on("error", (error) => finish(() => fail(new GdxError(error.code === "ECONNREFUSED" ? "no_session" : "failed",
			error.code === "ECONNREFUSED" ? "the game is not running" : `connection lost: ${error.message}`))));
		socket.on("close", () => finish(() => fail(new GdxError("failed", "the game closed the connection"))));
	});
}

// Preserve an explicitly named session. Do not guess between several editor launches.
export async function activeSession(project, requested) {
	if (requested) return requested;
	const names = (await list(project)).filter(row => row.running).map(row => row.name);
	if (names.includes("main")) return "main";
	if (names.length > 1) throw new GdxError("usage", "Choose --session " + names.join(" or "));
	return names[0] ?? "main";
}

export async function request(project, name, cmd, args = {}, timeoutMs = 60000) {
	const session = readSession(project, name);
	const deadline = Date.now() + timeoutMs;
	let reply = await send(session, cmd, args, timeoutMs);
	// Managed callbacks can return before the preview has finished across frames.
	if (cmd !== "state" || !["ui.design", "ui.exercise"].includes(args.name)) return reply;
	while (reply?.pendingPreview === true) {
		await sleep(16);
		const left = deadline - Date.now();
		if (left <= 0) throw new Error("Timed out waiting for " + args.name);
		reply = await send(session, "state", {name:"ui.preview.result", args:{}}, left);
	}
	return reply;
}

const logTail = (file) => (existsSync(file) ? readFileSync(file, "utf8").trim().split(/\r?\n/).slice(-15).join("\n") : "");

// 한 번도 열지 않은 프로젝트이거나, 쓸 파일(files) 가운데 아직 가져오지 않은 것이 있을 때만 가져온다.
export function importProject(project, engine, files = []) {
	const ready = (file) => {
		if (/\.(res|tres|tscn|scn)$/.test(file)) return true;
		if (!existsSync(`${file}.import`)) return false;
		// 저장소에는 .import만 있고 실제 변환 파일은 아직 없을 수 있다.
		const metadata = readFileSync(`${file}.import`, "utf8");
		const paths = [...metadata.matchAll(/^path(?:\.[^=\r\n]+)?="res:\/\/([^"]+)"/gm)];
		return paths.length > 0 && paths.every(([, path]) => existsSync(join(project, path)));
	};
	if (existsSync(join(project, ".godot", "uid_cache.bin")) && files.every(ready)) return;
	const load = () => spawnSync(engine, ["--headless", "--path", project, "--import"], { encoding: "utf8", windowsHide: true });
	let imported = load();
	// 편집기가 첫 가져오기를 마치고 종료하다 죽는 경우가 있다. 결과는 남으므로 한 번 더 돌려 판정한다.
	if (imported.status !== 0) imported = load();
	if (imported.status !== 0) throw new GdxError("failed", `import failed\n${imported.stdout}\n${imported.stderr}`);
}

// options: name, engine, scene, size "360x640", lang, visible, sound, headless, keepUser, env, args, timeout(초)
export async function start(project, options = {}) {
	const name = options.name ?? "main";
	const dir = sessionDir(project, name);
	try {
		await request(project, name, "status", {}, 5000);
		throw new GdxError("usage", `session "${name}" is already running. Stop it with: gdx stop`);
	} catch (error) {
		if (error.code === "timeout") throw new GdxError("failed", `session "${name}" does not answer. Stop it with: gdx stop`);
		if (error.code !== "no_session") throw error;
	}
	if (options.size && !/^\d+x\d+$/.test(options.size)) throw new GdxError("usage", `bad size: ${options.size}. Example: 360x640`);

	const engine = findEngine(options.engine);
	importProject(project, engine);

	const user = join(dir, "user");
	const portFile = join(dir, "port");
	const log = join(dir, "game.log");
	// 이전 실행의 결과만 지운다. 폴더는 전부 gdx 소유.
	if (existsSync(dir)) {
		for (const entry of readdirSync(dir)) {
			if (entry !== "user" || !options.keepUser) rmSync(join(dir, entry), { recursive: true, force: true });
		}
	}
	mkdirSync(user, { recursive: true });

	// 팝업까지 한 창에 그려야 그림에 담기고, 커서가 없는 창에서도 입력 위치가 계산된다.
	const args = ["--path", project, "--single-window"];
	if (options.headless) args.push("--headless");
	else if (!options.visible) args.push("--position", "-4000,-4000");
	if (!options.sound) args.push("--audio-driver", "Dummy");
	if (options.size) args.push("--resolution", options.size);
	if (options.lang) args.push("--language", options.lang);
	if (options.scene) args.push("--scene", options.scene);
	args.push(...(options.args ?? []));

	const key = randomBytes(24).toString("hex");
	const out = openSync(log, "w");
	const child = spawn(engine, args, {
		cwd: project, detached: true, windowsHide: true, stdio: ["ignore", out, out],
		env: { ...process.env, ...options.env, GDX_PORT_FILE: portFile, GDX_KEY: key, [DATA_HOME]: user },
	});
	closeSync(out);
	let ended = null;
	child.on("error", (error) => { ended = error.message; });
	child.on("exit", (code) => { ended = `exit code ${code}`; });
	child.unref();

	const deadline = Date.now() + (options.timeout ?? 60) * 1000;
	const check = () => {
		if (ended !== null) throw new GdxError("failed", `the game ended while starting (${ended})\n${logTail(log)}`);
	};
	let port = "";
	while (!port) {
		check();
		if (Date.now() > deadline) {
			child.kill();
			throw new GdxError("timeout", `the game did not open the channel. Is the engine godot-enhanced with gdx?\n${logTail(log)}`);
		}
		await sleep(50);
		port = existsSync(portFile) ? readFileSync(portFile, "utf8") : "";
	}
	const session = { name, pid: child.pid, port: Number(port), key, engine, args, started: new Date().toISOString() };
	writeFileSync(join(dir, "session.json"), JSON.stringify(session, null, "\t"), { mode: 0o600 });
	const left = Math.max(1, (deadline - Date.now()) / 1000);
	try {
		await send(session, "wait", { timeout: left }, left * 1000 + 5000);
	} catch (error) {
		check();
		throw error;
	}
	return { name, dir, log, ...(await send(session, "status", {}, 10000)) };
}

export async function stop(project, name = "main") {
	const session = readSession(project, name);
	if (session.automatic) {
		// A game started by the user may contain an unsaved project or play session.
		throw new GdxError("usage", "Close this game in its window or stop it in the editor.");
	}
	const alive = () => { try { process.kill(session.pid, 0); return true; } catch { return false; } };
	try {
		await send(session, "quit", {}, 5000);
		for (let i = 0; i < 100 && alive(); i++) await sleep(100);
		if (alive()) process.kill(session.pid);
	} catch (error) {
		// 답이 없으면 멈춘 게임이라 강제로 끈다. 연결 거부면 이미 꺼진 것이라 pid 를 건드리지 않는다.
		if (error.code === "timeout") process.kill(session.pid);
		else if (error.code !== "no_session") throw error;
	}
	rmSync(join(sessionDir(project, name), "session.json"), { force: true });
}

export async function list(project) {
	const dir = sessionsDir(project);
	const names = existsSync(dir) ? readdirSync(dir).filter((name) => existsSync(join(dir, name, "session.json"))) : [];
	return Promise.all(names.map(async (name) => {
		try {
			return { name, running: true, ...(await request(project, name, "status", {}, 5000)) };
		} catch (error) {
			return { name, running: false, reason: error.message };
		}
	}));
}
