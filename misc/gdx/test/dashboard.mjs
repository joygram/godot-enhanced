import { liveEditor } from "../lib/live_editor.mjs";
import test from "node:test";
import assert from "node:assert/strict";
import { mkdtempSync, mkdirSync, writeFileSync, readFileSync, rmSync } from "node:fs";
import { join } from "node:path";
import { fileURLToPath } from "node:url";
import { auditLayout } from "../lib/audit.mjs";
import { dashboard, screenNodes } from "../lib/dashboard.mjs";
import { sessionDir } from "../lib/session.mjs";

test("loopback capture, preview allowlist, project-scoped Paseo handoff", async (t) => {
	const root = fileURLToPath(new URL("./project/", import.meta.url));
	const project = mkdtempSync(join(root, ".dashboard-test-"));
	t.after(() => rmSync(project, { recursive: true, force: true }));
	const dir = sessionDir(project, "main");
	mkdirSync(dir, { recursive: true });
	const file = join(dir, "shot-1.png");
	writeFileSync(file, "fixture");
	const path = "/root/HUD";
	const calls = [],
		states = [];
	const ask = async (cmd, args) => {
		switch (cmd) {
			case "status":
				return { ready: true, pid: 5, size: [360, 640], frame: 1, key: "secret" };
			case "offers":
				return [
					{ kind: "state", name: "ui.preview.test" },
					{ kind: "state", name: "reset" },
				];
			case "state":
				states.push(args.name);
				return;
			case "tree":
				return { nodes: [{ path, rect: [1, 2, 3, 4] }], total: 1 };
			case "shot":
				return { file };
			default:
				throw Error(cmd);
		}
	};
	const call = async (cwd, args) => {
		assert.equal(cwd, project);
		if (args[0] === "ls")
			return JSON.stringify({
				data: [
					{ id: "a1", cwd: project, title: "same" },
					{ id: "a2", cwd: root },
					{ id: "bad&cmd", cwd: project },
					{ id: "old", cwd: project, archivedAt: "yesterday" },
				],
			});
		calls.push(args);
	};
	const { server, url } = await dashboard(project, "main", { ask, call });
	t.after(() => server.close());
	const { origin, hash } = new URL(url);
	const post = (route, body = {}, extra = {}) =>
		fetch(origin + "/" + route, {
			method: "POST",
			headers: { origin, authorization: "Bearer " + hash.slice(1), ...extra },
			body: JSON.stringify(body),
		});
	assert.equal((await post("capture", {}, { origin: "https://invalid.example" })).status, 403);
	assert.equal((await post("capture", {}, { authorization: "" })).status, 403);
	assert.equal((await post("capture", { action: "reset" })).status, 400);
	const shot = await (await post("capture", { action: "ui.preview.test" })).json();
	assert.deepEqual(states, ["ui.preview.test"]);
	assert.deepEqual(shot.actions, states);
	assert.equal(shot.measured, undefined);
	assert.deepEqual(
		(await (await post("agents")).json()).map((a) => a.id),
		["a1"],
	);
	const job = await (await post("prepare", { id: shot.id, path, prompt: "한글 & shell | test" })).json();
	assert.equal(readFileSync(join(project, job.dir, "screen.png"), "utf8"), "fixture");
	assert.doesNotMatch(readFileSync(join(project, job.dir, "context.json"), "utf8"), /secret/);
	const send = { id: job.id, confirm: true, agent: "a1" };
	assert.equal((await post("send", { ...send, agent: "a2" })).status, 400);
	assert.equal((await post("send", { ...send, confirm: false })).status, 400);
	assert.equal((await post("send", send)).status, 200);
	assert.equal((await post("send", send)).status, 400);
	assert.deepEqual(calls, [
		[
			"send",
			"a1",
			"--prompt-file",
			job.dir + "/request.md",
			"--image",
			job.dir + "/screen.png",
			"--behavior",
			"queue",
			"--no-wait",
		],
	]);
});

test("layout ignores float32 noise but reports real overflow", () => {
	const item = {
		path: "/Ticker",
		role: "RichTextLabel",
		text: "Guide",
		width: 377,
		room: 376.999969482422,
		rect: [0, 0, 377, 15],
		padding: [0, 0, 0, 0],
	};
	const snapshot = { viewport: [360, 640], touchMin: 33, items: [item] };
	assert.equal(auditLayout(snapshot).issues.length, 0);
	item.room = 376.9;
	assert.equal(auditLayout(snapshot).issues[0].kind, "text width");
});

test("screen scope respects clipping, partial intersections and logical viewport scaling", () => {
	const rows = screenNodes(
		[
			{ path: "/scroll", rect: [10, 10, 100, 80], clip: true },
			{ path: "/scroll/wrap/out", rect: [20, 91, 60, 20] },
			{ path: "/edge", rect: [440, 0, 30, 40] },
			{ path: "/off", rect: [450, 0, 20, 40] },
			{ path: "/zero", rect: [0, 0, 0, 42] },
			{ path: "/label", rect: [10, 15, 430, 770] },
		],
		[450, 800],
		[{ path: "/label", rect: [8, 12, 344, 616], visibleRect: [8, 12, 344, 616] }],
		[360, 640],
	);
	assert.ok(rows.get("/scroll/wrap/out").outside);
	assert.deepEqual(rows.get("/edge").visibleRect, [440, 0, 10, 40]);
	assert.ok(rows.get("/off").outside);
	assert.ok(rows.get("/zero").outside);
	assert.deepEqual(rows.get("/label").visibleRect, [10, 15, 430, 770]);
	assert.deepEqual(rows.get("/label").rect, [10, 15, 430, 770]);
});

test("scene review preserves untouched dimensions and rejects concurrent changes", async (t) => {
	const root = fileURLToPath(new URL("./project/", import.meta.url));
	const project = mkdtempSync(join(root, ".edit-test-"));
	t.after(() => rmSync(project, { recursive: true, force: true }));
	const file = join(project, "hud.tscn");
	const source =
		'[gd_scene format=3]\r\n[node name="HUD" type="Control"]\r\ncustom_minimum_size = Vector2(5, 18)\r\n[node name="Child" type="Label" parent="."]\r\n';
	writeFileSync(file, source);
	const node = {
		instance: "1",
		class: "Control",
		path: "/root/HUD",
		scene: "res://hud.tscn",
		sourceNode: ".",
		editable: { width: 5, height: 120 },
	};
	let fields = node.editable;
	const editor = liveEditor(project, async (_, d) => {
		if (d.op === "edit") fields = { ...fields, [d.field]: d.value };
		return { ...node, editable: fields };
	});
	await editor.run(node, { op: "set", field: "width", value: 72 });
	const review = await editor.run(node, { op: "review" });
	const commit = { op: "save", token: review.token, confirm: true };
	assert.equal(review.changes[0].after, "custom_minimum_size = Vector2(72, 18)");
	await assert.rejects(editor.run(node, { ...commit, confirm: false }));
	writeFileSync(file, source + "; external edit");
	await assert.rejects(editor.run(node, commit));
	assert.equal(readFileSync(file, "utf8"), source + "; external edit");
	writeFileSync(file, source);
	await editor.run(node, commit);
	assert.equal(readFileSync(file, "utf8"), source.replace("5, 18", "72, 18"));
});
