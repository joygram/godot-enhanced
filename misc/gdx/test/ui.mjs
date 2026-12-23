// gdx ui 검사: 수입, 덮어쓰기 방지, 견본 창에서 누르고 밀기. 사용 = node misc/gdx/test/ui.mjs
// 배치 규칙 전수 대조는 ui_rules.mjs.
import { spawnSync } from "node:child_process";
import assert from "node:assert/strict";
import { copyFileSync, existsSync, readdirSync, readFileSync, rmSync, writeFileSync } from "node:fs";
import { join } from "node:path";
import { fileURLToPath } from "node:url";
import { makePart, makeParts } from "../lib/art.mjs";
import { BUNDLE, GDX, sessionsDir, UI } from "../lib/paths.mjs";
import { findEngine, request, start, stop } from "../lib/session.mjs";
import { conceptPrompt, KIT } from "../lib/prompt.mjs";
import { makeTheme } from "../lib/theme.mjs";
import { liveThemeTargets, themeFitReport, importUi } from "../lib/ui.mjs";

const project = fileURLToPath(new URL("project", import.meta.url));
const name = "ui-test";
const design = (file) => join(project, "ui", file);
const ask = (cmd, args) => request(project, name, cmd, args, 20000);
const nodes = async (args) => (await ask("tree", { controls: true, visible: true, ...args })).nodes;
const pressed = async (id) => (await nodes({ match: id })).some((node) => node.class === "Label" && node.text?.endsWith(id));

import { auditLayout } from "../lib/audit.mjs";

const tests = {
	async "theme packages preserve the base, switch roles and cancel stale transitions"() {
		const folder = design("test-package");
		assert.ok(!existsSync(folder));
		const install = () => spawnSync(process.execPath, [join(GDX, "gdx.mjs"), "ui", "package", folder], { cwd: project, encoding: "utf8" });
		const created = install();
		assert.equal(created.status, 0, created.stderr);
		try {
			assert.notEqual(install().status, 0);
			const run = spawnSync(findEngine(), ["--headless", "--path", project, "--quit-after", "360", "--script", join(GDX, "test", "package_test.gd")], { encoding: "utf8", timeout: 30000 });
			assert.equal(run.status, 0, run.stdout + run.stderr);
			assert.match(run.stdout, /PACKAGE_OK/, run.stdout + run.stderr);
			assert.doesNotMatch(run.stderr, /SCRIPT ERROR/);
		} finally {
			rmSync(folder, { recursive: true, force: true });
		}
	},
	async "layout includes visible embedded windows in root coordinates"() {
		const file = design("test-layout-probe.gd");
		const frames = design("test-frames.gd");
		assert.ok(!existsSync(file) && !existsSync(frames));
		try {
			copyFileSync(join(UI, "theme_frames.gd"), frames);
			copyFileSync(join(UI, "layout_probe.gd"), file);
			const run = spawnSync(findEngine(), ["--headless", "--path", project, "--quit-after", "90", "--script", join(GDX, "test", "window_layout_test.gd")], { encoding: "utf8", timeout: 30000 });
			assert.equal(run.status, 0, run.stdout + run.stderr);
			assert.match(run.stdout, /EMBEDDED_LAYOUT_OK/, run.stdout + run.stderr);
			assert.doesNotMatch(run.stderr, /SCRIPT ERROR/);
		} finally {
			rmSync(frames, { force: true });
			rmSync(file, { force: true });
		}
	},
	async "required popup images must be visible, unique and unclipped"() {
		const icon = { id: "crest", path: "/Popup/Icon", role: "TextureRect", image: true, rect: [10, 10, 30, 30], padding: [0, 0, 0, 0] };
		const run = (...items) => auditLayout({ viewport: [360, 640], items, touchMin: 33 }, { requiredImages: ["crest"] }).issues;
		assert.deepEqual(run(icon), []);
		assert.equal(run({ ...icon, image: false })[0].kind, "missing image");
		assert.equal(run({ ...icon, id: "other" })[0].kind, "image count");
		assert.equal(run(icon, icon)[0].kind, "image count");
		assert.equal(run({ ...icon, visibleRect: [10, 10, 30, 12] })[0].kind, "clipped image");
	},
	async "layout compares languages, measures gaps and keeps ambiguous ids separate"() {
		const a = { path: "/Bar/a", role: "Nav", rect: [0, 0, 40, 40], padding: [4, 0, 4, 0], button: true, text: "가방", width: 24, room: 32 };
		const b = { ...a, path: "/Bar/b", rect: [42, 0, 41, 40] };
		const ko = { locale: "ko", viewport: [360, 640], items: [a, b], touchMin: 33 };
		const en = { ...ko, locale: "en", items: [{ ...a, text: "Inventory", width: 54 }, { ...b, rect: [39, 0, 30, 40] }] };
		const rules = { roles: { Nav: { gapX: 2, width: 40, padding: a.padding } }, tolerance: 0 };
		assert.deepEqual(auditLayout(ko).variations, []);
		assert.equal(auditLayout({ ...ko, items: [{ ...a, width: 33 }] }).issues[0].kind, "text width");
		assert.equal(auditLayout({ ...ko, items: [a, { ...b, rect: a.rect }] }).issues[0].kind, "overlap");
		const result = auditLayout(en, rules, ko);
		assert.deepEqual(result.issues.map(i => i.kind), ["text width", "touch", "width", "overlap"]);
		assert.equal(result.changes.length, 2);
		const slot = { ...a, layoutPath: "/Bar/@Button[0]" };
		assert.deepEqual(auditLayout({ ...en, items: [{ ...slot, path: "/Bar/@Button@42" }] },
			{}, { ...ko, items: [slot] }).unmatched, []);
		assert.equal(result.variations.length, 1);
		assert.deepEqual(auditLayout({ ...ko, items: [{ ...a, wrap: true, width: 90 }] }).issues, []);
		assert.deepEqual(auditLayout({ ...ko, items: [a, a] }, {}, ko).unmatched, [a.path, b.path]);
		assert.throws(() => auditLayout(en, {}, { ...ko, viewport: [640, 360] }), /viewport/);
		assert.throws(() => auditLayout(en, { roles: { Nav: { padding: [0] } } }), /padding/);
	},
	async "visible theme audit detects missing frames and reports unused roles"() {
		const look = { props: { theme_type_variation: "Card" }, rect: [0, 0, 72, 72], theme: { normal: { class: "StyleBoxTexture", props: { texture: "card.png" } } } };
		const targets = await liveThemeTargets(["visible"], async () => ({ nodes: [{ path: "/Card", look }], total: 1 }));
		const result = themeFitReport({ themeTypes: ["Card", "Other"], styles: { normal: {} } }, targets);
		assert.equal(result.passed, 0);
		assert.equal(result.defects[0].kind, "frame removed");
		assert.deepEqual(result.unused, ["Other"]);
		await assert.rejects(liveThemeTargets(["visible"], async () => ({ nodes: [], total: 1 })), /Incomplete/);
	},
	async "live theme fit reports missing roles and oversized tab artwork"() {
		const checkThemeFit = (root, targets) => themeFitReport(root, targets).defects;
		const frame = { columns: [147, 290], rows: [], density: 2.925, picture: [514, 117], outset: [0, 0, 0, 0] };
		const root = { children: [{ themeTypes: ["TabButton"], styles: { normal: { frame }, pressed: { frame } } }] };
		const card = { path: "/root/Card", role: "AvatarCardButton", size: [72, 72] };
		assert.equal(checkThemeFit(root, [card])[0].kind, "missing theme");
		const errors = checkThemeFit(root, [{ ...card, role: "TabButton" }]);
		assert.equal(errors.length, 2);
		assert.match(errors[0].detail, /need 127/);
		assert.match(errors[1].detail, /Use 40/);
		assert.deepEqual(checkThemeFit(root, [{ ...card, role: "TabButton", size: [144, 40] }]), []);
	},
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
	async "parts of any shape stretch only where they repeat"() {
		const folder = join(sessionsDir(project), "sheet-test");
		const { parts } = await makeParts(project, design("sheet.svg"), { out: folder, names: ["plate", "step", "ring", "window"] });
		const { plate, step, ring, window } = parts;
		// 가운데 장식의 양옆이 같은 길이로 늘어나야 장식이 가운데에 남는다.
		assert.equal(plate.columns.length, 4);
		assert.equal(plate.columns[1] - plate.columns[0], plate.columns[3] - plate.columns[2]);
		assert.deepEqual(plate.rows, [], "slanted ends cannot stretch downwards");
		assert.equal(step.columns.length, 4);
		assert.ok(step.padding[0] > step.padding[2] + 10, "text would lie on the step");
		assert.ok(ring.whole);
		assert.deepEqual([window.columns.length, window.rows.length], [2, 2]);
		// 시안에 적힌 띠가 지금 만들어지는 부품과 같은지.
		for (const name of ["plate", "step"]) {
			const rule = readFileSync(design("patch.html"), "utf8").split("\n").find((line) => line.startsWith(`.${name} {`));
			assert.ok(rule.includes(parts[name].look.slice(parts[name].look.indexOf("--"))), `${name}: ${parts[name].look}`);
			copyFileSync(parts[name].picture, design(`patch-${name}.png`));
		}
		await assert.rejects(makeParts(project, design("sheet.svg"), { out: folder, names: ["one"] }), /4 parts found, 1 names/);
	},
	async "a traced outline leaves the background and the content out"() {
		const part = await makePart(project, design("concept.svg"), { at: [40, 40, 300, 200], out: join(sessionsDir(project), "sheet-test", "traced"),
			cut: [[40, 40], [340, 40], [340, 240], [40, 240]], holes: [[[52, 60], [328, 60], [328, 228], [52, 228]]], fill: "#201810" });
		assert.ok(part.columns.length && part.rows.length, JSON.stringify(part));
	},
	async "parts of any shape come into the scene"() {
		assert.deepEqual((await importUi(project, design("patch.html"))).defects, []);
		const scene = readFileSync(design("patch.tscn"), "utf8");
		assert.match(scene, /columns = PackedFloat32Array\(\d+, \d+, \d+, \d+\)/);
		const file = design("patch-bent.html");
		writeFileSync(file, readFileSync(design("patch.html"), "utf8").replace("height: 57px;", "height: 90px;"));
		try {
			await assert.rejects(importUi(project, file, { check: true }), (error) => error.detail.some((defect) => /does not stretch/.test(defect.detail)));
		} finally {
			rmSync(file);
		}
	},
	async "a sentence becomes a theme"() {
		// 그림을 그리는 도구 대신 준비된 부품판. 도구를 부르는 일은 gdx ui concept 가 맡는다.
		const { prompt } = conceptPrompt("parts", "", { style: "old stone" });
		assert.ok(prompt.includes("old stone") && KIT.every(({ text }) => prompt.includes(text)));
		assert.throws(() => conceptPrompt("screen", ""), /needs a text/);
		const out = design("kit-test");
		try {
			const made = await makeTheme(project, "", { out, from: design("kit.svg"), font: design("Inter_Bold.woff2") });
			const theme = readFileSync(join(out, "kit-test.theme.tres"), "utf8");
			assert.equal(made.scene, "res://ui/kit-test/kit-test.tscn");
			for (const style of ["Button/styles/pressed", "WindowPanel/styles/panel", "TabButtonActive/styles/normal"]) assert.ok(theme.includes(`${style} = `), style);
		} finally {
			rmSync(out, { recursive: true, force: true });
		}
	},
	async "borders made from pictures are imported once and stay the same"() {
		const result = await importUi(project, design("ornate.html"));
		assert.ok(existsSync(result.parts));
		const art = () => readdirSync(join(project, "ui")).filter((file) => /^ornate.*\.res$/.test(file)).map((file) => [file, readFileSync(design(file)).toString("base64")]);
		const before = art();
		assert.equal(before.length, 2);
		const scene = readFileSync(design("ornate.tscn"), "utf8");
		assert.match(scene, /type="SurfaceFrame"/);
		assert.match(scene, /type="SurfacePicture"/);
		await importUi(project, design("ornate.html"));
		assert.deepEqual(art(), before);
		assert.equal(readFileSync(design("ornate.tscn"), "utf8"), scene);
	},
	async "a box too small for its corners is a defect"() {
		const file = design("crowded.html");
		writeFileSync(file, readFileSync(design("ornate.html"), "utf8").replace("height: 56px;", "height: 56px; width: 50px;"));
		try {
			await assert.rejects(importUi(project, file, { check: true }), (error) => error.detail.some((defect) => defect.kind === "crowded border"));
		} finally {
			rmSync(file);
		}
	},
	async "theme press tweens survive release, reversal and hiding"() {
		const file = design("press-demo.html");
		const helper = design("press-helper.gd");
		try {
			copyFileSync(join(UI, "theme_motion.gd"), helper);
			writeFileSync(file, readFileSync(design("reward.html"), "utf8").replace('id="reward.take"', 'data-theme="Button" id="reward.take"'));
			await importUi(project, file);
			const run = spawnSync(findEngine(), ["--headless", "--path", project, "--script", join(GDX, "test", "press_test.gd")], { encoding: "utf8", timeout: 30000 });
			assert.equal(run.status, 0, run.stdout + run.stderr);
			assert.match(run.stdout, /PRESS_OK/);
			assert.doesNotMatch(run.stderr, /SCRIPT ERROR/);
		} finally {
			for (const ext of ["html", "tscn", "theme.tres"]) rmSync(design("press-demo." + ext), { force: true });
			for (const path of [helper, helper + ".uid"]) rmSync(path, { force: true });
		}
	},
	async "named parts are saved as a theme"() {
		const file = design("themed.html");
		writeFileSync(file, readFileSync(design("ornate.html"), "utf8").replace('id="ornate.button"', 'data-theme="Button" id="ornate.button"'));
		try {
			const result = await importUi(project, file);
			const theme = readFileSync(design("themed.theme.tres"), "utf8");
			assert.equal(result.theme, "res://ui/themed.theme.tres");
			for (const state of ["normal", "hover", "pressed", "disabled"]) assert.match(theme, new RegExp(`^Button/styles/${state} = `, "m"));
		} finally {
			for (const made of ["themed.html", "themed.tscn", "themed.theme.tres"]) rmSync(design(made), { force: true });
		}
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
