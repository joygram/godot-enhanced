import test from "node:test";
import assert from "node:assert/strict";
import { mkdirSync, mkdtempSync, readFileSync, rmSync, writeFileSync } from "node:fs";
import { fileURLToPath } from "node:url";
import { join } from "node:path";
import { designInventory, proposal, designStudio, searchScenes, themeContract } from "../lib/design.mjs";

test("theme inheritance, role validation, render consent and exact rollback", async (t) => {
	const folder = fileURLToPath(new URL("./project/.godot/", import.meta.url));
	mkdirSync(folder, { recursive: true });
	const root = mkdtempSync(join(folder, "studio-"));
	t.after(() => rmSync(root, { recursive: true, force: true }));
	mkdirSync(join(root, "ui"));
	const put = (name, value) => writeFileSync(join(root, name.endsWith(".tscn") ? "ui" : ".", name), value);
	put("gdx.design.json", JSON.stringify({
		locales: { kr: "한국어", en: "English" }, scenes: "ui", theme: "theme.json", profile: "profile.json", screens: { loot: "Loot" },
		contract: { colors: ["text"], fonts: { body: "Body" } },
		aliases: { reward: ["loot"] },
	}));
	put("reward.tscn", '[node name="Reward"]\ntheme_override_styles/panel = null');
	assert.equal(designInventory(root).scenes[0].nodes[0].node, "Reward");
	assert.deepEqual(searchScenes(root, "loot").scenes[0].overrides, ["styles/panel"]);
	put("profile.json", '{"colors":{"text":"#ffffff"}}');
	const source = JSON.stringify({
		fonts: { body: 10 }, appearance: { default: "base", options: [{ id: "base", colors: {} }] },
	}, null, 2).replaceAll("\n", "\r\n");
	put("theme.json", source);
	assert.deepEqual(themeContract(root).options[0].missing, []);
	const draft = { base: "base", name: "Blue", colors: { text: "#aaaaff" }, screen: "loot", locale: "kr",
		metrics: { fonts: { body: 11 } } };
	let locale;
	const studio = designStudio(root, async (cmd, d) => cmd === "state" ? (locale=d.args.locale, d.args) : {
		locale, viewport: [360,640], touchMin: 36,
		items: [{ role: "Label", path: "/X", rect: [0,0,100,50], padding: [0,0,0,0] }],
	}, async () => Buffer.from("image"));
	await assert.rejects(studio("preview", { ...draft, metrics: { fonts: { body: 0 } } }));
	await assert.rejects(studio("apply", { confirm: true, token: "fake" }));
	await assert.rejects(studio("preview", { ...draft, frames: { panel: "res://other.png" } }));
	const saved = await studio("saveDraft", { draft });
	assert.equal(saved.length, 1);
	assert.deepEqual((await studio("list")).drafts, saved);
	assert.equal((await studio("saveDraft", { draft })).length, 1);
	await assert.rejects(studio("deleteDraft", { id: saved[0].id }));
	assert.deepEqual(await studio("deleteDraft", { id: saved[0].id, confirm: true }), []);
	const chosen = await studio("preview", draft);
	const get = () => readFileSync(join(root, "theme.json"), "utf8");
	assert.equal(get(), source);
	await assert.rejects(studio("apply", chosen));
	const request = { ...chosen, confirm: true };
	await assert.rejects(studio("apply", request), /모든 화면/);
	await studio("preview", { ...draft, locale: "en" });
	put("theme.json", source + " ");
	await assert.rejects(studio("apply", request));
	put("theme.json", source);
	put("reward.tscn", '[node name="Changed"]');
	await assert.rejects(studio("apply", request));
	put("reward.tscn", '[node name="Reward"]\ntheme_override_styles/panel = null');
	await studio("apply", request);
	const a = JSON.parse(get()).appearance;
	assert.equal(a.default, chosen.id);
	assert.equal(a.options[1].fonts.body, 11);
	assert.deepEqual(a.options[0].colors, {});
	await studio("restore", { confirm: true });
	assert.equal(get(), source);
});

test("compatible grouped frames and motion persist without altering the base", () => {
	const source = JSON.stringify({ appearance: { default: "a", options: [{ id: "a", colors: {} }] } });
	const schema = { contract: { motion: { open_ms: "Open" } }, options: [
		{ id: "a", missing: [], swaps: [{ token: "panel", choices: [{ id: "b", path: "res://panel.png" }] }] },
	] };
	const draft = { base: "a", name: "New", frames: { panel: "b" }, metrics: { motion: { open_ms: 160 } } };
	const { result } = proposal(source, draft, schema);
	const [original, next] = JSON.parse(result).appearance.options;
	assert.equal(original.resources, undefined);
	assert.equal(next.resources.panel, "res://panel.png");
	assert.equal(next.motion.open_ms, 160);
	assert.throws(() => proposal(source, { ...draft, frames: { panel: "c" } }, schema));
	assert.throws(() => proposal(source, { ...draft, metrics: { motion: { open_ms: -1 } } }, schema));
});
