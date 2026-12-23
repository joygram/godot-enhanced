// gdx 검사: 검사용 게임을 한 번 띄워 전 기능을 확인. 사용 = node misc/gdx/test/run.mjs
import assert from "node:assert/strict";
import { spawnSync } from "node:child_process";
import { existsSync, mkdirSync, readFileSync, writeFileSync } from "node:fs";
import { connect } from "node:net";
import { delimiter, dirname, join, relative } from "node:path";
import { fileURLToPath } from "node:url";
import { request, sessionDir, start, stop } from "../lib/session.mjs";

const here = dirname(fileURLToPath(import.meta.url));
const project = join(here, "project");
const name = "test";
const ask = (cmd, args) => request(project, name, cmd, args, 20000);
const tap = (target) => ask("input", { kind: "tap", target });
const count = () => ask("probe", { name: "count" });
const cli = (...args) => spawnSync(process.execPath, [join(here, "..", "gdx.mjs"), ...args, "--project", project, "--session", name], { encoding: "utf8" });

const tests = {
	async "session has its own user folder"() {
		const status = await ask("status");
		assert.equal(status.scene, "res://main.tscn");
		assert.ok(!relative(join(sessionDir(project, name), "user"), status.user_dir).startsWith(".."), status.user_dir);
		assert.equal(await ask("probe", { name: "save.works" }), true);
		assert.ok(existsSync(join(status.user_dir, "saves", "slot.txt")));
	},
	async "wrong key gets no answer"() {
		const { port } = JSON.parse(readFileSync(join(sessionDir(project, name), "session.json"), "utf8"));
		const received = await new Promise((done, fail) => {
			let data = "";
			const socket = connect(port, "127.0.0.1", () => socket.write('{"key":"x","cmd":"status"}\n'));
			socket.setTimeout(5000, () => fail(new Error("not disconnected")));
			socket.on("data", (chunk) => { data += chunk; });
			socket.on("error", () => {});
			socket.on("close", () => done(data));
		});
		assert.equal(received, "");
	},
	async "tree gives rects in picture pixels"() {
		const { nodes } = await ask("tree", { controls: true, visible: true });
		const add = nodes.find((node) => node.id === "add");
		// 창은 720x1280, 게임은 360x640.
		assert.deepEqual(add.rect.map(Math.round), [40, 120, 280, 100]);
		assert.ok(!nodes.some((node) => node.path.endsWith("/Later")));
	},
	async "shot of a control has its size"() {
		const shot = await ask("shot", { target: { path: "Cover" } });
		const png = readFileSync(shot.file);
		assert.deepEqual([png.readUInt32BE(16), png.readUInt32BE(20)], [320, 140]);
	},
	async "tap presses the button"() {
		const before = await count();
		await tap({ id: "add" });
		await tap({ text: "Add", class: "Button" });
		assert.equal(await count(), before + 2);
	},
	async "tap refuses what a player cannot press"() {
		await assert.rejects(tap({ text: "Off" }), /disabled/);
		await assert.rejects(tap({ path: "Later" }), /hidden/);
		await assert.rejects(tap({ text: "Covered" }), (error) => error.detail.covered_by === "/root/Main/Cover");
		await assert.rejects(tap({ text: "Same" }), (error) => error.detail.candidates.length === 2);
		await assert.rejects(tap({ text: "None" }), /nothing visible/);
	},
	async "drag and text reach the controls"() {
		await ask("input", { kind: "drag", x: 56, y: 550, to_x: 400, to_y: 550, frames: 5 });
		assert.ok((await ask("inspect", { target: { path: "Slider" }, props: ["value"] })).props.value > 30);
		await tap({ path: "Name" });
		await ask("input", { kind: "text", text: "가나 ab" });
		await ask("input", { kind: "key", name: "Backspace" });
		assert.equal((await ask("inspect", { target: { path: "Name" }, props: ["text"] })).props.text, "가나 a");
	},
	async "state checks arguments, runs and reports events"() {
		const { last } = await ask("events", { since: 0 });
		assert.equal(await ask("state", { name: "count.set", args: { value: 7 } }), 7);
		await assert.rejects(ask("state", { name: "count.set", args: {} }), /missing argument: value/);
		await assert.rejects(ask("state", { name: "count.set", args: { value: "7" } }), /needs int/);
		await assert.rejects(ask("state", { name: "count.set", args: { value: 7, x: 1 } }), /unknown argument: x/);
		await assert.rejects(ask("state", { name: "none" }), /not registered/);
		const { events } = await ask("events", { since: last });
		assert.deepEqual(events.map((event) => [event.name, event.data.value]), [["count.changed", 7]]);
	},
	async "wait and awaiting states"() {
		await assert.rejects(ask("wait", { target: { text: "Later" }, timeout: 0.2 }), (error) => error.code === "timeout");
		const waiting = ask("wait", { target: { text: "Later" }, timeout: 10 });
		assert.equal(await ask("state", { name: "later.show", args: { frames: 10 } }), "shown");
		assert.equal(await waiting, true);
	},
	async "script errors fail the call"() {
		await assert.rejects(ask("command", { name: "broken" }), (error) => error.detail.stack[0].includes("main.gd"));
	},
	async "open loads the scene again"() {
		await ask("open", { scene: "res://main.tscn" });
		assert.equal(await count(), 0);
		await assert.rejects(ask("open", { scene: "res://none.tscn" }), /scene not found/);
	},
	async "skills reach Claude and Codex"() {
		const repo = join(sessionDir(project, name), "repo");
		const game = join(repo, "game");
		mkdirSync(join(repo, ".git"), { recursive: true });
		mkdirSync(game);
		writeFileSync(join(game, "project.godot"), "");
		const gdx = (...args) => spawnSync(process.execPath, [join(here, "..", "gdx.mjs"), "skill", ...args], { cwd: game, encoding: "utf8" });
		assert.equal(gdx("install").status, 0);
		assert.equal(gdx("install").status, 0);
		for (const folder of [".claude", ".agents"]) {
			const stub = readFileSync(join(repo, folder, "skills", "play-godot-game", "SKILL.md"), "utf8");
			assert.match(stub, /^---\nname: play-godot-game\ndescription: .+\n---\n/);
			assert.match(stub, /gdx skill show play-godot-game/);
			const ui = readFileSync(join(repo, folder, "skills", "make-godot-ui", "SKILL.md"), "utf8");
			assert.match(ui, /gdx skill show make-godot-ui/);
		}
		assert.match(gdx("show", "play-godot-game").stdout, /## Work order/);
		assert.equal(gdx("show", "../lib").status, 2);
		const own = join(repo, ".claude", "skills", "play-godot-game", "SKILL.md");
		writeFileSync(own, "mine");
		assert.equal(gdx("install").status, 1);
		assert.equal(readFileSync(own, "utf8"), "mine");
		assert.equal(gdx("install", "--agent", "codex").status, 0);
	},
	async "setup exposes gdx to the agents of this computer"() {
		// 진짜 홈 폴더를 건드리지 않도록 가짜 홈에서 확인.
		const home = join(sessionDir(project, name), "home");
		const bin = join(home, "bin");
		mkdirSync(join(home, ".codex"), { recursive: true });
		const env = { ...process.env, USERPROFILE: home, HOME: home };
		const done = spawnSync(process.execPath, [join(here, "..", "gdx.mjs"), "setup", "--bin", bin], { env, encoding: "utf8" });
		assert.equal(done.status, 0, done.stderr);
		assert.ok(!existsSync(join(home, ".claude"))); // 없는 에이전트의 폴더는 만들지 않는다.
		const stub = readFileSync(join(home, ".agents", "skills", "play-godot-game", "SKILL.md"), "utf8");
		const [, script] = /node "(.+?)"/.exec(stub);
		assert.match(spawnSync(process.execPath, [script, "skill", "show", "play-godot-game"], { encoding: "utf8" }).stdout, /## Work order/);
		const ui = readFileSync(join(home, ".agents", "skills", "make-godot-ui", "SKILL.md"), "utf8");
		assert.match(ui, /gdx skill show make-godot-ui/);
		const [, uiScript] = /node "(.+?)"/.exec(ui);
		const guide = spawnSync(process.execPath, [uiScript, "skill", "show", "make-godot-ui"], { encoding: "utf8" });
		assert.equal(guide.status, 0, guide.stderr);
		const defaults = guide.stdout.split("## Choose the source before editing")[0];
		for (const owner of ["Design tokens", "Component roles", "Frames", "Motion", "Scene integration", "Validation"]) {
			assert.ok(defaults.includes("| " + owner + " |"), owner);
		}
		assert.match(guide.stdout, /Frames\.audit\(original, host\.theme\)/);
		const [shell, args] = process.platform === "win32" ? ["cmd", ["/c", "gdx", "--help"]] : ["sh", ["-c", "gdx --help"]];
		const PATH = `${bin}${delimiter}${process.env.PATH}`;
		assert.match(spawnSync(shell, args, { env: { ...env, PATH, Path: PATH }, encoding: "utf8" }).stdout, /AI agents/);
	},
	async "command line"() {
		assert.match(cli("tree", "--controls").stdout, /Add \[Button\] id:add/);
		assert.equal(cli("state", "count.set", "value=3").stdout.trim(), "3");
		assert.equal(cli("tap", "id:add").status, 0);
		assert.equal(cli("probe", "count").stdout.trim(), "4");
		assert.equal(cli("tap", "text:Off").status, 1);
		assert.equal(cli("tap", "Off").status, 2);
		assert.equal(cli("wait", "text:None", "--timeout", "0.1").status, 4);
	},
};

let failed = 0;
await stop(project, name).catch((error) => { if (error.code !== "no_session") throw error; });
await start(project, { name, size: "720x1280" });
try {
	for (const [title, test] of Object.entries(tests)) {
		try {
			await test();
			console.log(`ok    ${title}`);
		} catch (error) {
			failed++;
			console.log(`FAIL  ${title}\n${error.stack}\n${error.detail ? JSON.stringify(error.detail) : ""}`);
		}
	}
} finally {
	await stop(project, name);
}
if (cli("status").status !== 3 || !existsSync(join(sessionDir(project, name), "user"))) {
	failed++;
	console.log("FAIL  stop");
}
console.log(failed ? `${failed} failed` : "all passed");
process.exitCode = failed ? 1 : 0;
