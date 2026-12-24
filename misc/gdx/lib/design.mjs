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
		const metrics = {};
		for (const group of ["fonts", "pad_step"]) {
			metrics[group] = {};
			for (const key of Object.keys(contract[group] ?? {})) {
				const value = option[group]?.[key] ?? doc[group]?.[key];
				if (!validMetric(contract, group, key, value)) missing.push(group + "." + key);
				metrics[group][key] = value;
			}
		}
		return { id: option.id, name: option.design_name ?? option.id, colors, metrics, missing };
	});
	return { contract, options, localStyles };
}

function validMetric(contract, group, key, value) {
	if (!["fonts", "pad_step"].includes(group) || !Object.hasOwn(contract[group] ?? {}, key)) return false;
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
		check(["fonts", "pad_step"].includes(group), "Unknown group");
		for (const [key, value] of Object.entries(entries)) {
			check(validMetric(schema.contract ?? {}, group, key, value), "Invalid metric " + key);
			overrides[group] ??= { ...base[group] };
			overrides[group][key] = value;
		}
	}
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
		check(start >= 0 && end > start, "Unsupported theme document format");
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
	return { id, result };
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
export function designStudio(project, ask, screenshot, rules = {}) {
	const cfg = config(project);
	if (!cfg.theme) return null;
	const file = inside(project, cfg.theme);
	check(file.endsWith(".json"), "Expected theme JSON");
	const original = read(file);
	const schema = themeContract(project);
	const approved = new Map();
	const undo = join(project, ".godot", "gdx-design", "undo.json");
	return async (op, d = {}) => {
		if (op === "list")
			return {
				current: JSON.parse(read(file)).appearance.default,
				screens: cfg.screens,
				concepts: cfg.concepts,
				...schema,
				canUndo: existsSync(undo),
			};
		if (op === "preview") {
			check(read(file) === original, "테마 원본이 변경됐어요. 디자인 세션을 다시 열어 주세요.");
			check(Object.hasOwn(cfg.screens, d.screen) && ["kr", "en"].includes(d.locale), "Invalid screen or locale");
			const { id, result } = proposal(original, d, schema);
			const response = await ask("state", {
				name: "ui.design",
				args: { metrics: d.metrics ?? {}, base: d.base, colors: d.colors ?? {}, screen: d.screen, locale: d.locale },
			});
			check(
				response?.screen === d.screen && response.locale === d.locale,
				response?.error ?? "Design preview not available",
			);
			const layout = await ask("probe", { name: "ui.layout", args: {} });
			const report = auditLayout(layout, rules);
			const image = await screenshot();
			const token = report.issues.length ? null : randomUUID();
			if (token) approved.set(token, { id, result });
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
