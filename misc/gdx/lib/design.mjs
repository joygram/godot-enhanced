import { createHash, randomUUID } from "node:crypto";
import {
	existsSync,
	readFileSync,
	readdirSync,
	realpathSync,
	writeFileSync,
	renameSync,
	mkdirSync,
	unlinkSync,
} from "node:fs";
import { join, relative, isAbsolute, dirname } from "node:path";
import { resPath } from "./paths.mjs";
import { auditLayout } from "./audit.mjs";
import { GdxError } from "./session.mjs";

// Collect authored local exceptions separately from inherited theme properties.
function authored(text) {
	const resources = new Map();
	const nodes = [];
	for (const block of text.split(/(?=^\[)/m)) {
		const header = block.split("\n", 1)[0];
		const attr = (key) => header.match(new RegExp('\\b' + key + '="([^"]+)"'))?.[1];
		const properties = Object.fromEntries([...block.matchAll(/^([\w./]+) = (.+)$/gm)].map((m) => [m[1], m[2].trim()]));
		const resolve = (value) => resources.get(value?.match(/^(?:Ext|Sub)Resource\("([^"]+)"\)$/)?.[1]) ?? value;
		if (header.startsWith("[ext_resource ")) resources.set(attr("id"), attr("path"));
		if (header.startsWith("[sub_resource ")) {
			const style = { type: attr("type") };
			for (const [key, value] of Object.entries(properties))
				if (/^(texture|content_margin|expand_margin|region_rect|axis_stretch|draw_center|corner_radius|border_width|bg_color)/.test(key))
					style[key] = resolve(value);
			resources.set(attr("id"), style);
		}
		if (!header.startsWith("[node ")) continue;
		const settings = {};
		for (const [key, value] of Object.entries(properties))
			if (/^(theme_override|custom_minimum_size|size_flags_|horizontal_alignment|vertical_alignment|patch_margin|texture$|icon$|mouse_filter|clip_contents|anchor_|offset_|autowrap_mode|text_overrun_behavior|animation$)/.test(key))
				settings[key] = resolve(value);
		nodes.push({
			node: [attr("parent"), attr("name")].filter(Boolean).join("/"),
			type: attr("type") ?? resolve(header.match(/instance=(ExtResource\("[^"]+"\))/)?.[1]),
			role: properties.theme_type_variation?.replace(/^&?"|"$/g, ""),
			settings,
		});
	}
	return nodes;
}

export function designInventory(project, query = "") {
	const result = searchScenes(project, query);
	const roles = new Map();
	for (const scene of result.scenes) {
		scene.nodes = authored(read(inside(project, scene.path.slice(6))));
		for (const node of scene.nodes) {
			if (!node.role) continue;
			if (!roles.has(node.role)) roles.set(node.role, []);
			roles.get(node.role).push({ scene: scene.path, node: node.node, type: node.type });
		}
	}
	return { ...result, roles: Object.fromEntries(roles) };
}

function check(ok, message) {
	if (!ok) throw new GdxError("failed", message);
}
function inside(project, path) {
	const file = realpathSync(join(project, path));
	const rel = relative(realpathSync(project), file);
	check(!rel.startsWith("..") && !isAbsolute(rel), "Path outside project");
	return file;
}
const read = (file) => readFileSync(file, "utf8");
const config = (project) =>
	existsSync(join(project, "gdx.design.json")) ? JSON.parse(read(inside(project, "gdx.design.json"))) : {};
const hash = (text) => createHash("sha256").update(text).digest("hex");
const norm = (s) => s.toLowerCase().replace(/[ _-]/g, "");
export function searchScenes(project, query = "") {
	const cfg = config(project),
		rows = [];
	function walk(dir) {
		if (existsSync(join(dir, ".gdignore"))) return;
		for (const entry of readdirSync(dir, { withFileTypes: true })) {
			const file = join(dir, entry.name);
			if (entry.name.startsWith(".") || entry.isSymbolicLink()) continue;
			if (entry.isDirectory()) {
				walk(file);
				continue;
			}
			if (!file.endsWith(".tscn")) continue;
			const text = read(file),
				path = resPath(project, file);
			const roles = [
				...new Set([...text.matchAll(/^theme_type_variation\s*=\s*&?"([^"]+)"/gm)].map((m) => m[1])),
			];
			const names = [...text.matchAll(/^\[node name="([^"]+)"/gm)].map((m) => m[1]);
			const scripts = [...text.matchAll(/path="(res:\/\/[^"]+\.gd)"/g)].map((m) => m[1]);
			const overrides = [...text.matchAll(/^theme_override_([^\s=]+)/gm)].map((m) => m[1]);
			const tags = Object.entries(cfg.aliases ?? {})
				.filter(([k]) => norm(path).includes(norm(k)))
				.flatMap(([k, a]) => [k, ...a]);
			const q = norm(query),
				haystack = norm([path, ...overrides, ...names, ...roles, ...scripts, ...tags].join(" "));
			if (!haystack.includes(q)) continue;
			rows.push({
				path,
				root: names[0],
				examples: cfg.examples?.[entry.name] ?? [],
				overrides,
				roles,
				scripts,
				count: names.length,
				rank: norm(entry.name).includes(q) ? 0 : tags.some((t) => norm(t) === q) ? 1 : 2,
			});
		}
	}
	walk(inside(project, cfg.scenes ?? "."));
	rows.sort((a, b) => a.rank - b.rank || a.path.localeCompare(b.path));
	const references = (cfg.references ?? []).filter(
		(r) => r.url.startsWith("https://") && norm(r.name + " " + r.keywords + " " + r.note).includes(norm(query)),
	);
	const terms = Object.entries(cfg.aliases ?? {})
		.filter(([, tags]) => tags.some((t) => norm(t) === norm(query)))
		.map(([key]) => key);
	return {
		query,
		scenes: rows,
		references,
		external:
			"https://www.google.com/search?tbm=isch&q=" +
			encodeURIComponent(["game UI design", ...terms, query].join(" ")),
	};
}

// Resolve the same document and registry fallbacks as the game before comparing roles.
export function themeContract(project) {
	const cfg = config(project);
	const root = JSON.parse(read(inside(project, cfg.theme)));
	const profile = cfg.profile ? JSON.parse(read(inside(project, cfg.profile))) : {};
	const contract = cfg.contract ?? {};
	const scenes = cfg.scenes ? searchScenes(project).scenes : [];
	const localStyles = scenes.filter((s) => s.overrides.length).map(({path, overrides}) => ({path, overrides}));
	const images = new Map();
	const options = root.appearance.options.map((option) => {
		const doc = option.document ? JSON.parse(read(inside(project, option.document.replace(/^res:\/\//, "")))) : root;
		const missing = [];
		for (const scene of scenes)
			for (const role of scene.roles)
				if (!doc.variations?.[role]) missing.push(scene.path + " → " + role);
		for (const group of ["controls", "surfaces", "variations", "fonts", "pad_step"]) {
			for (const key of Object.keys(root[group] ?? {})) {
				const value = doc[group]?.[key];
				if (value == null) missing.push(group + "." + key);
				else if (group === "controls") {
					for (const state of ["normal", "hover", "pressed", "disabled"])
						if (!value[state]) missing.push(group + "." + key + "." + state);
				}
			}
		}
		const colors = { ...profile.colors, ...option.colors };
		for (const key of contract.colors ?? [])
			if (!/^#[a-f0-9]{6}$/i.test(colors[key])) missing.push("colors." + key);
		const frames = {};
		for (const [key, surface] of Object.entries(doc.surfaces ?? {})) {
			const spec = { ...surface, ...option.surfaces?.[key] };
			const source = profile.resources?.[spec.texture];
			const prefix = root.appearance.texture_root;
			const path = option.resources?.[spec.texture] ??
				(prefix && option.texture_root && source?.startsWith(prefix) ? option.texture_root + source.slice(prefix.length) : source);
			if (path?.startsWith("res://") && /\.png$/i.test(path) && !images.has(path)) {
				const bytes = readFileSync(inside(project, path.slice(6)));
				check(bytes.length >= 24 && bytes.toString("ascii", 1, 4) === "PNG", "Invalid frame " + path);
				images.set(path, { size: [bytes.readUInt32BE(16), bytes.readUInt32BE(20)], digest: hash(bytes) });
			}
			frames[key] = { ...images.get(path), path, token: spec.texture, textureSlice: spec.texture_slice, inset: spec.slice, pad: spec.pad_role, stretch: spec.stretch };
		}
		const metrics = {};
		for (const group of ["fonts", "pad_step", "motion"]) {
			metrics[group] = {};
			for (const key of Object.keys(contract[group] ?? {})) {
				const value = option[group]?.[key] ?? doc[group]?.[key] ?? contract.motionDefaults?.[key];
				if (!validMetric(contract, group, key, value)) missing.push(group + "." + key);
				metrics[group][key] = value;
			}
		}
		return { id: option.id, name: option.design_name ?? option.id, colors, metrics, frames, missing };
	});
	// A texture token may drive several surfaces. Replace it only as a complete group.
	const edges = (s) => ["left","top","right","bottom"].map((k) => s?.[k] ?? 0);
	const guide = (f) => JSON.stringify([f.size, edges(f.textureSlice), edges(f.inset), f.stretch]);
	for (const option of options) {
		option.swaps = [];
		for (const token of new Set(Object.values(option.frames).map((f) => f.token))) {
			const keys = Object.keys(option.frames).filter((k) => option.frames[k].token === token);
			const first = option.frames[keys[0]];
			if (!first.size || !token) continue;
			const matches = options.filter((other) => keys.every((k) =>
				other.frames[k]?.path === other.frames[keys[0]]?.path &&
				other.frames[k]?.size && guide(other.frames[k]) === guide(option.frames[k])));
			const choices = matches.map((o) => ({ id: o.id, path: o.frames[keys[0]].path }))
				.filter((choice) => choice.path !== first.path);
			if (cfg.frameSwaps && choices.length) option.swaps.push({ token, keys, choices });
		}
	}
	const sceneDigest = hash(JSON.stringify(scenes.map((s) => [s.path, hash(read(inside(project, s.path.slice(6))))])));
	return { contract, options, localStyles, sceneDigest };
}

function validMetric(contract, group, key, value) {
	if (!["fonts", "pad_step", "motion"].includes(group) || !Object.hasOwn(contract[group] ?? {}, key)) return false;
	if (group === "motion") {
		const press = key === "press_percent";
		return Number.isInteger(value) && value >= (press ? 25 : 0) && value <= (press ? 250 : 500);
	}
	return group === "fonts" ? Number.isInteger(value) && value >= 8 && value <= 24 : contract.steps.includes(value);
}

export function proposal(text, draft, schema = {}) {
	const appearance = JSON.parse(text).appearance;
	const base = appearance.options.find((o) => o.id === draft.base);
	check(base, "Unknown theme");
	const resolved = schema.options?.find((o) => o.id === base.id);
	check(!resolved?.missing.length, "Missing roles " + resolved?.missing.join(", "));
	const metrics = draft.metrics ?? {};
	const overrides = {};
	for (const [group, entries] of Object.entries(metrics)) {
		check(["fonts", "pad_step", "motion"].includes(group), "Unknown group");
		for (const [key, value] of Object.entries(entries)) {
			check(validMetric(schema.contract ?? {}, group, key, value), "Invalid metric " + key);
			overrides[group] ??= { ...base[group] };
			overrides[group][key] = value;
		}
	}
	const resources = {};
	for (const [token, source] of Object.entries(draft.frames ?? {})) {
		const group = resolved?.swaps.find((s) => s.token === token);
		const choice = group?.choices.find((c) => c.id === source);
		check(choice, "Incompatible frame " + token);
		resources[token] = choice.path;
	}
	if (Object.keys(resources).length) overrides.resources = { ...base.resources, ...resources };
	const colors = draft.colors ?? {};
	check(
		Object.entries(colors).every(
			([k, v]) => Object.hasOwn(resolved?.colors ?? base.colors, k) && (!schema.contract?.colors || schema.contract.colors.includes(k)) && typeof v === "string" && /^#[0-9a-f]{6}$/i.test(v),
		),
		"Unknown color token or invalid RGB value",
	);
	const name = String(draft.name ?? "").trim();
	const custom = Object.keys(colors).length > 0 || Object.keys(overrides).length > 0;
	check(!custom || (name.length > 0 && name.length <= 48 && !/[\r\n]/.test(name)), "시안 이름을 입력하세요.");
	const id = custom
		? "design_" + hash(JSON.stringify([base.id, name, Object.entries(colors).sort(), overrides, base])).slice(0, 14)
		: base.id;
	const option = { ...base, ...overrides, id, design_name: name, colors: { ...base.colors, ...colors } };
	let result = text.replace(
		/("appearance"\s*:\s*\{\s*"default"\s*:\s*)"[^"]+"/,
		(_, prefix) => prefix + JSON.stringify(id),
	);
	if (!appearance.options.some((o) => o.id === id)) {
		const start = result.indexOf('"options"', result.indexOf('"appearance"'));
		const end = result.indexOf("\n    ]", start);
		if (start < 0 || end <= start || !/("appearance"\s*:\s*\{\s*"default"\s*:)/.test(text)) {
			const document = JSON.parse(text);
			document.appearance.default = id;
			document.appearance.options.push(option);
			return { id, result: JSON.stringify(document, null, 2) + "\n", resources };
		}
		const nl = text.includes("\r\n") ? "\r\n" : "\n";
		const at = nl.length === 2 ? end - 1 : end;
		result =
			result.slice(0, at) +
			"," +
			nl +
			"      " +
			JSON.stringify(option, null, 2).replaceAll("\n", nl + "      ") +
			result.slice(at);
		appearance.options.push(option);
	}
	appearance.default = id;
	check(
		JSON.stringify(JSON.parse(result).appearance) === JSON.stringify(appearance),
		"Theme document format changed",
	);
	return { id, result, resources };
}

function atomic(file, text) {
	const temp = file + "." + randomUUID() + ".tmp";
	writeFileSync(temp, text, { flag: "wx" });
	try {
		renameSync(temp, file);
	} catch (e) {
		unlinkSync(temp);
		throw e;
	}
}
export function designStudio(project, ask, screenshot, rules = {}, onLayout) {
	const cfg = config(project);
	if (!cfg.theme) return null;
	const file = inside(project, cfg.theme);
	check(file.endsWith(".json"), "Expected theme JSON");
	const original = read(file);
	const schema = themeContract(project);
	const approved = new Map();
	const locales = cfg.locales ?? { kr: "한국어", en: "English" };
	const matrix = Object.keys(cfg.screens).flatMap((screen) =>
		Object.keys(locales).map((locale) => JSON.stringify([screen, locale])));
	const passed = new Map();
	const inputs = () => hash(JSON.stringify([config(project), themeContract(project)]));
	const initial = inputs();
	const library = join(project, ".godot", "gdx-design", "drafts.json");
	const drafts = () => existsSync(library) ? JSON.parse(read(library)) : [];
	const undo = join(project, ".godot", "gdx-design", "undo.json");
	return async (op, d = {}) => {
		if (op === "saveDraft" || op === "deleteDraft") {
			const items = drafts();
			if (op === "saveDraft") {
				const { base, name, colors = {}, metrics = {}, frames = {} } = d.draft;
				const draft = { base, name, colors, metrics, frames };
				const { id } = proposal(original, draft, schema);
				check(!schema.options.some((o) => o.id === id), "기존 테마에서 편집한 시안만 저장할 수 있어요.");
				if (!items.some((item) => item.id === id)) items.unshift({ id, draft });
			} else {
				check(d.confirm === true, "삭제를 확인해 주세요.");
				const index = items.findIndex((item) => item.id === d.id);
				check(index !== -1, "저장된 시안을 찾을 수 없어요.");
				items.splice(index, 1);
			}
			mkdirSync(dirname(library), { recursive: true });
			atomic(library, JSON.stringify(items, null, 2));
			return items;
		}
		if (op === "list")
			return {
				current: JSON.parse(read(file)).appearance.default,
				drafts: drafts(),
				screens: cfg.screens,
				locales,
				concepts: cfg.concepts,
				...schema,
				canUndo: existsSync(undo),
			};
		if (op === "preview") {
			check(read(file) === original, "테마 원본이 변경됐어요. 디자인 세션을 다시 열어 주세요.");
			check(Object.hasOwn(cfg.screens, d.screen) && Object.hasOwn(locales, d.locale), "Invalid screen or locale");
			const { id, result, resources } = proposal(original, d, schema);
			const cell = JSON.stringify([d.screen, d.locale]);
			if (!passed.has(id)) passed.set(id, new Set());
			if (passed.size > 60) passed.delete(passed.keys().next().value);
			passed.get(id).delete(cell);
			const response = await ask("state", {
				name: "ui.design",
				args: { ...(cfg.frameSwaps ? { resources } : {}), metrics: d.metrics ?? {}, base: d.base, colors: d.colors ?? {}, screen: d.screen, locale: d.locale },
			});
			check(
				response?.screen === d.screen && response.locale === d.locale,
				response?.error ?? "Design preview not available",
			);
			const layout = await ask("probe", { name: "ui.layout", args: {} });
			check(!layout.locale || layout.locale === d.locale, "Layout locale does not match preview");
			const report = auditLayout(layout, rules);
			onLayout?.(d.screen, layout);
			const image = await screenshot();
			const token = report.issues.length ? null : randomUUID();
			if (token) {
				passed.get(id).add(cell);
				approved.set(token, { id, result });
			}
			if (approved.size > 60) approved.delete(approved.keys().next().value);
			return {
				id,
				token,
				image: "data:image/png;base64," + image.toString("base64"),
				measured: report.measured,
				issues: report.issues,
			};
		}
		check(d.confirm === true, "Confirm the chosen theme first");
		if (op === "apply") {
			const chosen = approved.get(d.token);
			check(chosen && chosen.id === d.id, "현재 세션에서 렌더링한 시안을 선택하세요.");
			check(read(file) === original, "원본 변경을 감지해 중단했어요.");
			check(matrix.length && matrix.every((key) => passed.get(chosen.id)?.has(key)),
				"모든 화면과 언어를 검사하고 위반 항목을 해결해 주세요.");
			check(inputs() === initial, "테마 입력이 변경됐어요. 세션을 다시 열어 주세요.");
			check(chosen.result !== original, "이미 기본 테마예요.");
			mkdirSync(dirname(undo), { recursive: true });
			atomic(undo, JSON.stringify({ file: cfg.theme, original, after: hash(chosen.result) }));
			atomic(file, chosen.result);
			return { current: chosen.id };
		}
		if (op === "restore" && existsSync(undo)) {
			const saved = JSON.parse(read(undo));
			check(saved.file === cfg.theme && hash(read(file)) === saved.after, "다른 변경이 있어 복원할 수 없어요.");
			const current = JSON.parse(saved.original).appearance.default;
			atomic(file, saved.original);
			unlinkSync(undo);
			return { current };
		}
		throw Error("Unknown design operation");
	};
}

// Export portable review evidence, never session credentials or apply tokens.
export async function renderDesign(project, url, target, locale, draft = null) {
	const reports = [];
	const { origin, hash } = new URL(url);
	async function post(body) {
		const response = await fetch(origin + "/design", {
			method: "POST", headers: { origin, authorization: "Bearer " + hash.slice(1), "content-type": "application/json" },
			body: JSON.stringify(body),
		});
		const data = await response.json();
		if (!response.ok) throw Error(data.error);
		return data;
	}
	const cfg = await post({ op: "list" });
	if (!Object.hasOwn(cfg.locales, locale) || !/^[a-z0-9_-]+$/i.test(locale)) throw Error("Unknown locale");
	for (const screen of target === "all" ? Object.keys(cfg.screens) : [target]) {
		if (!Object.hasOwn(cfg.screens, screen) || !/^[a-z0-9_-]+$/i.test(screen)) throw Error("Unknown screen");
		const out = join(project, ".godot/gdx-design", screen + "-" + locale);
		mkdirSync(out, { recursive: true });
		const report = [];
		for (const concept of [{ base: cfg.current, name: "default" }, ...(draft ? [draft] : cfg.concepts)]) {
			const { image, id, measured, issues } = await post({ ...concept, screen, locale, op: "preview" });
			const file = report.length + ".png";
			writeFileSync(join(out, file), Buffer.from(image.split(",")[1], "base64"));
			report.push({ file, id, concept, measured, issues });
		}
		writeFileSync(join(out, "report.json"), JSON.stringify(report, null, 2));
		reports.push({ out, counts: report.map((r) => r.issues.length) });
	}
	return reports;
}
