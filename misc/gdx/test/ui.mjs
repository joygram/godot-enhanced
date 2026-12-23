// gdx ui 검사: 수입, 덮어쓰기 방지, 견본 창에서 누르고 밀기. 사용 = node misc/gdx/test/ui.mjs
// 배치 규칙 전수 대조는 ui_rules.mjs.
import assert from "node:assert/strict";
import { existsSync, readFileSync, rmSync, writeFileSync } from "node:fs";
import { join } from "node:path";
import { fileURLToPath } from "node:url";
import { BUNDLE, GDX, sessionsDir, UI } from "../lib/paths.mjs";
import { request, start, stop } from "../lib/session.mjs";
import { importUi } from "../lib/ui.mjs";

const project = fileURLToPath(new URL("project", import.meta.url));
const name = "ui-test";
const design = (file) => join(project, "ui", file);
const ask = (cmd, args) => request(project, name, cmd, args, 20000);
const nodes = async (args) => (await ask("tree", { controls: true, visible: true, ...args })).nodes;
const pressed = async (id) => (await nodes({ match: id })).some((node) => node.class === "Label" && node.text?.endsWith(id));

const tests = {
	async "import saves a scene with the names of the design"() {
		for (const file of ["reward.html", "list.html"]) assert.deepEqual((await importUi(project, design(file))).defects, []);
		const scene = readFileSync(design("reward.tscn"), "utf8");
		assert.match(scene, /metadata\/gdx_id = "reward\.take"/);
		assert.match(scene, /autoplay = &?"enter"/);
	},
	async "the same design gives the same file"() {
		const before = readFileSync(design("list.tscn"), "utf8");
		await importUi(project, design("list.html"));
		assert.equal(readFileSync(design("list.tscn"), "utf8"), before);
		// 엔진이 뽑은 번호가 하나라도 남으면 다음 날 만든 파일이 달라진다.
		for (const file of ["list.tscn", "reward.tscn"]) {
			const ids = [...readFileSync(design(file), "utf8").matchAll(/^\[(?:ext|sub)_resource .* id="([^"]+)"/gm)].map((match) => match[1]);
			assert.deepEqual(ids.filter((id) => !/^(\d+|[a-z]+_\d+)$/.test(id)), []);
		}
	},
	async "check keeps the record of the import"() {
		const file = join(sessionsDir(project), "ui", "list", "result.json");
		const before = readFileSync(file, "utf8");
		await importUi(project, design("list.html"), { check: true });
		assert.equal(readFileSync(file, "utf8"), before);
	},
	async "a scene changed by hand is left as it is"() {
		const before = readFileSync(design("list.tscn"), "utf8");
		const changed = before.replace("Gate", "Door");
		assert.notEqual(changed, before);
		writeFileSync(design("list.tscn"), changed);
		try {
			await assert.rejects(importUi(project, design("list.html")), /changed by hand/);
			assert.equal(readFileSync(design("list.tscn"), "utf8"), changed);
		} finally {
			writeFileSync(design("list.tscn"), before);
		}
	},
	async "a design that cannot be carried over is refused"() {
		const file = design("refused.html");
		writeFileSync(file, readFileSync(design("list.html"), "utf8").replace(".title {", ".title { filter: blur(2px);"));
		try {
			await assert.rejects(importUi(project, file), (error) => error.detail.some((line) => line.includes("filter")));
			assert.ok(!existsSync(design("refused.tscn")));
		} finally {
			rmSync(file);
		}
	},
	async "buttons and lists work in the play window"() {
		const list = join(sessionsDir(project), "ui", "play-test.json");
		writeFileSync(list, JSON.stringify([JSON.parse(readFileSync(join(sessionsDir(project), "ui", "list", "result.json"), "utf8"))]));
		await start(project, { name, size: "900x900", args: ["--script", join(UI, "play.gd"), "--", list] });
		try {
			await ask("input", { kind: "tap", target: { id: "list.2" } });
			assert.ok(await pressed("list.2"), "tap did not press");
			// 버튼을 잡고 민다. 목록은 움직이고 그 버튼은 눌리지 않아야 한다.
			const middle = (node) => [node.rect[0] + node.rect[2] / 2, node.rect[1] + node.rect[3] / 2];
			const find = async () => (await nodes()).find((node) => node.id === "list.4");
			const from = await find();
			const [x, y] = middle(from);
			await ask("input", { kind: "drag", x, y, to_x: x, to_y: y - 200, frames: 12 });
			const to = await find();
			assert.ok(from.rect[1] - to.rect[1] > 100, `the list moved ${from.rect[1] - to.rect[1]} px`);
			assert.ok(await pressed("list.2"), "drag pressed a button");
		} finally {
			await stop(project, name);
		}
	},
	async "the bundle holds every folder the command needs"() {
		for (const part of BUNDLE) assert.ok(existsSync(join(GDX, part)), part);
		assert.ok(BUNDLE.map((part) => join(GDX, part)).includes(UI));
	},
};

let failed = 0;
await stop(project, name).catch((error) => { if (error.code !== "no_session") throw error; });
for (const [title, test] of Object.entries(tests)) {
	try {
		await test();
		console.log(`ok    ${title}`);
	} catch (error) {
		failed++;
		console.log(`FAIL  ${title}\n${error.stack}\n${error.detail ? JSON.stringify(error.detail) : ""}`);
	}
}
console.log(failed ? `${failed} failed` : "all passed");
process.exitCode = failed ? 1 : 0;
