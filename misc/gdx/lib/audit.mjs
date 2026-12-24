// 게임이 측정한 논리 좌표와 글꼴 폭을 사용한다. 다른 화면의 항목은 이름만으로 합치지 않는다.
import { readFileSync, writeFileSync } from "node:fs";
import { resolve } from "node:path";
import { GdxError } from "./session.mjs";

const read = (file) => JSON.parse(readFileSync(file, "utf8").replace(/^\uFEFF/, ""));
const parent = (item) => item.path.slice(0, item.path.lastIndexOf("/"));
const key = (item) => item.id ? "id:" + item.id : item.layoutPath ?? item.path;
// Godot Control sizes are float32. Ignore sub-pixel roundoff only, not a full pixel of clipping.
const exceeds = (value, room) => value - room > 0.0001;
const different = (a, b, tolerance) => Math.abs(a - b) > tolerance;
const box = (item) => item.rect.slice(2);
const style = (item) => [item.role, ...item.rect, ...item.padding, item.font, item.lines];
const fields = ["role", "x", "y", "width", "height", "left", "top", "right", "bottom", "font", "lines"];

export function auditLayout(snapshot, rules = {}, before = null) {
	const { items, viewport, locale } = snapshot;
	if (!items?.length || !viewport) throw new GdxError("failed", "Empty layout probe");
	const tolerance = rules.tolerance ?? 1;
	const minTouch = rules.minTouch ?? snapshot.touchMin;
	if (![tolerance, minTouch].every((v) => Number.isFinite(v) && v >= 0)) throw new GdxError("usage", "Invalid tolerance or minTouch");
	for (const spec of Object.values(rules.roles ?? {})) {
		for (const [name, value] of Object.entries(spec)) {
			if (name === "padding" ? !Array.isArray(value) || value.length !== 4 || !value.every(Number.isFinite)
				: !["width", "height", "font", "gapX", "gapY", "minTouch"].includes(name) || !Number.isFinite(value) || value < 0)
				throw new GdxError("usage", "Invalid layout rule " + name);
		}
	}
	const issues = [], gaps = [], changes = [], groups = new Map();
	const check = (item, kind, actual, expected, other) => issues.push({ path: item.path, role: item.role, kind, actual, expected, other });
	const requiredImages = rules.requiredImages ?? [];
	if (!Array.isArray(requiredImages) || requiredImages.some(id => typeof id !== "string" || !id.length))
		throw new GdxError("usage", "requiredImages must be a list of gdx_id values");
	for (const id of requiredImages) {
		const matches = items.filter(item => item.id === id);
		if (matches.length !== 1) {
			check({ path: "id:" + id, role: "image" }, "image count", matches.length, 1);
			continue;
		}
		const item = matches[0];
		if (!item.image) check(item, "missing image", false, true);
		else if (item.visibleRect?.slice(2).some((n, i) => n + tolerance < box(item)[i]))
			check(item, "clipped image", item.visibleRect.slice(2), box(item));
	}
	for (const item of items) {
		const [w, h] = box(item);
		const spec = rules.roles?.[item.role] ?? {};
		const minimum = spec.minTouch ?? minTouch;
		if (item.button && !item.disabled && Math.min(w, h) < minimum) check(item, "touch", [w, h], minimum);
		if (item.text && !item.wrap && exceeds(item.width, item.room)) check(item, "text width", item.width, item.room);
		if (item.text && !item.wrap && item.lineHeight && !item.lines &&
			item.lineHeight > h - item.padding[1] - item.padding[3] + tolerance)
			check(item, "text height", item.lineHeight, h - item.padding[1] - item.padding[3]);
		if (item.lines > item.visibleLines) check(item, "clipped lines", item.lines, item.visibleLines);
		if (item.contentHeight && !item.scroll && exceeds(item.contentHeight, h - item.padding[1] - item.padding[3]))
			check(item, "text height", item.contentHeight, h - item.padding[1] - item.padding[3]);
		for (const [name, actual] of [["width", w], ["height", h], ["font", item.font]]) {
			if (spec[name] != null && actual != null && different(actual, spec[name], tolerance)) check(item, name, actual, spec[name]);
		}
		if (spec.padding && item.padding.some((v, i) => different(v, spec.padding[i], tolerance))) check(item, "padding", item.padding, spec.padding);
		if (!item.button) continue;
		const group = parent(item);
		if (!groups.has(group)) groups.set(group, []);
		groups.get(group).push(item);
	}
	// 각 버튼에서 오른쪽·아래쪽으로 투영이 겹치는 가장 가까운 형제만 비교한다.
	for (const group of groups.values()) for (const item of group) for (const axis of [0, 1]) {
		const a = item.rect, cross = 1 - axis;
		let next, gap = Infinity;
		for (const candidate of group) {
			const b = candidate.rect;
			if (candidate === item) continue;
			if (b[0] === a[0] && b[1] === a[1] && axis === 0 && candidate.path > item.path)
				check(item, "overlap", -Math.min(a[2], b[2]), 0, candidate.path);
			if (b[axis] <= a[axis]) continue;
			const overlap = Math.min(a[cross] + a[cross + 2], b[cross] + b[cross + 2]) - Math.max(a[cross], b[cross]);
			if (overlap < Math.min(a[cross + 2], b[cross + 2]) / 2) continue;
			const delta = b[axis] - a[axis] - a[axis + 2];
			if (delta < gap) { gap = delta; next = candidate; }
		}
		if (!next) continue;
		const name = axis ? "gapY" : "gapX";
		gaps.push({ from: key(item), to: key(next), axis: name, gap });
		const expected = rules.roles?.[item.role]?.[name];
		if (gap < -tolerance) check(item, "overlap", gap, 0, next.path);
		else if (expected != null && different(gap, expected, tolerance)) check(item, name, gap, expected, next.path);
	}
	const unmatched = [], variations = [];
	for (const [container, group] of groups) {
		for (const role of new Set(group.map((row) => row.role))) {
			const peers = group.filter((row) => row.role === role);
			const metrics = fields.filter((name, i) => {
				if (i < 3 || name === "lines") return false;
				const values = peers.map((row) => style(row)[i]).filter(Number.isFinite);
				return Math.max(...values) - Math.min(...values) > (name === "font" ? 0 : tolerance);
			});
			if (metrics.length) variations.push({ container, role, metrics, controls: peers.map(key) });
		}
	}
	if (before) {
		if (String(before.viewport) !== String(viewport)) throw new GdxError("usage", "Compare the same viewport size");
		const index = (list) => {
			const map = new Map();
			for (const row of list) map.set(key(row), map.has(key(row)) ? null : row);
			return map;
		};
		const old = index(before.items), now = index(items);
		for (const id of new Set([...old.keys(), ...now.keys()])) {
			const a = old.get(id), b = now.get(id);
			if (!a || !b) { unmatched.push(id); continue; }
			const values = style(a), current = style(b);
			const changed = fields.filter((field, i) => i === 0 || field === "lines" || field === "font" ? values[i] !== current[i] : different(values[i], current[i], tolerance));
			if (a.text !== b.text || changed.length || a.width !== b.width) {
				const summary = (n) => ({ text: n.text, font: n.font, width: n.width, room: n.room, lines: n.lines, rect: n.rect, padding: n.padding });
				changes.push({ id, changed, before: summary(a), after: summary(b) });
			}
		}
	}
	return { locale, viewport, minTouch, measured: items.length, buttons: items.filter((i) => i.button).length, issues, gaps, variations, comparedWith: before?.locale, changes, unmatched, items };
}

export async function runAudit(ask, options) {
	const rules = options.rules ? read(options.rules) : {};
	const previous = options.compare ? read(options.compare) : null;
	const snapshot = await ask("probe", { name: "ui.layout", args: {} });
	const report = auditLayout(snapshot, rules, previous);
	if (options.out) {
		if (!options.out.endsWith(".json") || [options.compare, options.rules].some((file) => file && resolve(file) === resolve(options.out))) throw new GdxError("usage", "Use a separate output .json file");
		writeFileSync(options.out, JSON.stringify(report, null, 2) + "\n");
	}
	if (report.issues.length) throw new GdxError("failed", `${report.issues.length} layout issues (${report.measured} controls, ${report.buttons} buttons)`, report.issues);
	return options.out ? { file: options.out, measured: report.measured, changes: report.changes.length } : report;
}
