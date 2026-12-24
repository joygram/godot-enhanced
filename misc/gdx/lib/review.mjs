import { mkdirSync, writeFileSync, readFileSync } from "node:fs";
import { join } from "node:path";
import { auditLayout } from "./audit.mjs";
import { GdxError } from "./session.mjs";

const stable = (n) => (n.id ? "id:" + n.id : n.layoutPath || n.path);
const clean = (v) =>
	String(v ?? "")
		.replaceAll("\u2060", "")
		.replaceAll("<", "&lt;")
		.replaceAll(">", "&gt;")
		.replace(/[\r\n|]/g, " ")
		.slice(0, 160);
const identity = (n) => ({ path: n.path, scene: n.scene, sourceNode: n.sourceNode, script: n.script });
const hints = {
	"text width": "글자 폭과 좌우 패딩, 아이콘이 차지한 너비를 확인해요.",
	"clipped lines": "줄바꿈과 부모의 높이 제한을 확인해요.",
	overlap: "형제 요소의 최소 크기와 부모 컨테이너 간격을 확인해요.",
	"missing image": "텍스처와 부모 투명도를 확인해요.",
	"image count": "이미지 바인딩과 같은 ID의 중복 여부를 확인해요.",
};
function summarize(report, nodes, focus) {
	const index = new Map(nodes.map((n) => [n.path, n]));
	const matched = report.items.filter((n) => !focus || n.path.includes(focus));
	if (!matched.length) throw new GdxError("failed", "No measured controls matched " + focus);
	const controls = matched.map((n) => ({
		...identity(index.get(n.path) ?? n),
		key: stable(n),
		role: n.role,
		text: n.text,
		rect: n.rect,
		padding: n.padding,
		font: n.font,
		width: n.width,
		room: n.room,
		lines: n.lines,
		visibleLines: n.visibleLines,
		image: n.image,
		texture: n.texture,
	}));
	const issues = report.issues.map((i) => {
		const item = i.path.startsWith("id:") ? report.items.find((n) => stable(n) === i.path) : null;
		const node = index.get(item?.path ?? i.path);
		return {
			...i,
			scene: node?.scene,
			sourceNode: node?.sourceNode,
			script: node?.script,
			hint: hints[i.kind] ?? "역할별 규격과 실제 배치값을 비교해요.",
		};
	});
	return {
		locale: report.locale,
		viewport: report.viewport,
		measured: report.measured,
		controls,
		issues,
		variations: report.variations,
	};
}

// Run only registered, parameterless preview states. A bare review reads the current screen.
export async function review(ask, steps = [{}], rules = {}, trial) {
	const offers = await ask("offers");
	if (!offers.some((o) => o.kind === "probe" && o.name === "ui.layout"))
		throw new GdxError("failed", "This project must register ui.layout");
	const allowed = new Set(
		offers
			.filter((o) => o.kind === "state" && o.name.startsWith("ui.preview.") && !Object.keys(o.args ?? {}).length)
			.map((o) => o.name),
	);
	for (const step of steps)
		if (step.action && !allowed.has(step.action)) throw new GdxError("usage", "Unsupported preview " + step.action);
	const cases = [],
		before = new Map();
	const initial = await ask("status");
	for (const { action, group = "current", locale, focus, requiredImages } of steps) {
		if (action) await ask("state", { name: action, args: {} });
		const sample = await ask("probe", { name: "ui.layout", args: {} });
		if (locale && sample.locale !== locale) throw new GdxError("failed", "Unexpected locale for " + action);
		const tree = await ask("tree", { controls: true, visible: true, limit: 10000 });
		if ((await ask("status")).pid !== initial.pid) throw new GdxError("failed", "Game changed during review");
		const base = before.get(group);
		const report = auditLayout(
			sample,
			{ ...rules, requiredImages: [...new Set([...(rules.requiredImages ?? []), ...(requiredImages ?? [])])] },
			base,
		);
		const part = summarize(report, tree.nodes, focus);
		if (trial) {
			const parsed =
				/^([^:]+):(font_size|width|height|margin_left|margin_right|margin_top|margin_bottom|separation)=(\d+)$/.exec(
					trial,
				);
			if (!parsed) throw new GdxError("usage", "Use Name:font_size=14");
			const [, selector, field, raw] = parsed;
			const matches = part.controls.filter((n) => n.path.endsWith("/" + selector) || n.key === "id:" + selector);
			if (matches.length !== 1)
				throw new GdxError("usage", "Expected exactly one measured control for " + selector);
			const target = tree.nodes.find((n) => n.path === matches[0].path);
			if (!target?.instance || !Number.isFinite(target.editable?.[field]))
				throw new GdxError("failed", "Field unavailable. Use an Enhanced editor with live editing.");
			const command = (value, inherit = false) =>
				ask("component", {
					op: "edit",
					instance: target.instance,
					target: { path: target.path },
					field,
					value,
					inherit,
				});
			const old = target.editable[field];
			try {
				const updated = await command(Number(raw));
				if (updated.editable[field] !== Number(raw)) throw new GdxError("failed", "Trial value did not apply");
				await new Promise((resolve) => setTimeout(resolve, 120));
				const after = await ask("probe", { name: "ui.layout", args: {} });
				const measured = after.items.find((n) => n.path === target.path);
				if (!measured || (field === "font_size" && measured.font !== Number(raw)))
					throw new GdxError("failed", "Trial not reflected in layout");
				const result = auditLayout(
					after,
					{
						...rules,
						requiredImages: [...new Set([...(rules.requiredImages ?? []), ...(requiredImages ?? [])])],
					},
					sample,
				);
				part.trial = {
					...identity(target),
					field,
					before: old,
					after: Number(raw),
					beforeRect: matches[0].rect,
					afterRect: measured.rect,
					issues: result.issues,
					changes: result.changes,
				};
			} finally {
				const restored = await command(old, target.editable[field + "_local"] === false);
				if (restored.editable[field] !== old) throw new GdxError("failed", "Trial restoration failed");
			}
		}
		const keys = new Set(part.controls.map((n) => n.key));
		cases.push({
			action,
			group,
			...part,
			comparedWith: report.comparedWith,
			changes: report.changes.filter((c) => keys.has(c.id)),
			unmatched: report.unmatched,
			treeTruncated: tree.total > tree.nodes.length,
		});
		if (!base) before.set(group, sample);
	}
	return {
		schema: "gdx.ui.review.v1",
		cases,
		issueCount: cases.reduce((v, c) => v + c.issues.length + (c.trial?.issues.length ?? 0), 0),
	};
}

export function markdown(report) {
	const lines = [
		"# GDX UI 검사",
		"",
		report.cases.length + "개 화면 · 규칙 위반 " + report.issueCount + "건",
		"레이아웃 실측 결과예요. 이미지 품질과 다른 창에 의한 가림은 별도로 확인해요.",
	];
	for (const c of report.cases) {
		lines.push(
			"",
			"## " + clean(c.action || "현재 화면") + " · " + clean(c.locale) + " · " + c.viewport.join("×"),
			"전체 " + c.measured + "개 실측 · 대상 " + c.controls.length + "개 · 위반 " + c.issues.length + "건",
		);
		if (c.trial) {
			const t = c.trial;
			lines.push(
				"시험 적용 후 복원 · " +
					clean(t.path.split("/").pop()) +
					" · " +
					t.field +
					" " +
					t.before +
					" → " +
					t.after +
					" · 영향 " +
					t.changes.length +
					"개 · 위반 " +
					t.issues.length +
					"건",
			);
			for (const i of t.issues)
				lines.push(
					"- 시험 적용 · " +
						clean(i.path.split("/").pop()) +
						" · " +
						clean(i.kind) +
						" · 실측 " +
						clean(i.actual) +
						" / 기준 " +
						clean(i.expected),
				);
		}
		for (const i of c.issues)
			lines.push(
				"- " +
					clean(i.kind) +
					" · " +
					clean(i.path) +
					" · 실측 " +
					clean(i.actual) +
					" / 기준 " +
					clean(i.expected) +
					" · " +
					clean(i.scene || i.script || "런타임 노드") +
					" · " +
					i.hint,
			);
		if (c.comparedWith)
			lines.push(
				"",
				"비교 " +
					clean(c.comparedWith) +
					" → " +
					clean(c.locale) +
					" · 대상 변화 " +
					c.changes.length +
					"개 · 전체 경로 매칭 불가 " +
					c.unmatched.length +
					"개",
			);
		for (const change of c.changes.slice(0, 12))
			lines.push(
				"- " +
					clean(change.id) +
					" · " +
					clean(change.before.text) +
					" → " +
					clean(change.after.text) +
					" · " +
					(change.changed.join(", ") || "문구 또는 글자 폭"),
			);
		lines.push("", "|요소|문구|실측 폭 / 가용 폭|크기|씬 또는 스크립트|", "|---|---|---|---|---|");
		for (const n of c.controls.slice(0, 30))
			lines.push(
				"|" +
					[
						n.key.split("/").pop(),
						n.text,
						n.width === undefined ? "" : n.width + " / " + n.room,
						n.rect.slice(2).join("×"),
						n.scene || n.script || "런타임",
					]
						.map(clean)
						.join("|") +
					"|",
			);
		if (c.controls.length > 30) lines.push("전체 목록은 review.json에서 확인해요.");
	}
	return lines.join("\n") + "\n";
}

export function publish(report, out, json) {
	const text = markdown(report);
	if (out) {
		mkdirSync(out, { recursive: true });
		writeFileSync(join(out, "review.json"), JSON.stringify(report, null, 2) + "\n");
		writeFileSync(join(out, "review.md"), text);
	}
	console.log(json ? JSON.stringify(report) : text);
	if (report.issueCount) process.exitCode = 1;
}

export async function runReview(ask, actions, options) {
	const rules = options.rules ? JSON.parse(readFileSync(options.rules, "utf8").replace(/^\uFEFF/, "")) : {};
	const steps = (actions.length ? actions : [null]).map((action) => ({ action, focus: options.match }));
	publish(await review(ask, steps, rules), options.out, options.json);
}
