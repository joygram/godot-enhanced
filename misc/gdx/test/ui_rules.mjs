// 시안 수입 규칙 전수 대조: 배치 조합을 전부 만들어 브라우저와 고도의 자리를 비교한다.
// 사용 = node misc/gdx/test/ui_rules.mjs [이름 일부]
import { mkdirSync, writeFileSync } from "node:fs";
import { join } from "node:path";
import { fileURLToPath } from "node:url";
import { sessionsDir } from "../lib/paths.mjs";
import { importUi } from "../lib/ui.mjs";

const project = fileURLToPath(new URL("project", import.meta.url));
const wanted = process.argv[2] ?? "";
const cases = {};
const add = (group, name, html) => { if (`${group} ${name}`.includes(wanted)) (cases[group] ??= []).push([name, html]); };
const cross = (...lists) => lists.reduce((all, list) => all.flatMap((head) => list.map((item) => [...head, item])), [[]]);
const box = (style = "", body = "") => `<div class="b" style="${style}">${body}</div>`;
const text = (body, style = "") => `<span style="${style}">${body}</span>`;

for (const [dir, justify, align] of cross(["row", "column"], ["flex-start", "center", "flex-end", "space-between"], ["stretch", "flex-start", "center", "flex-end"])) {
	const holder = (body) => `<div class="h" style="display:flex;flex-direction:${dir};justify-content:${justify};align-items:${align};gap:4px">${body}</div>`;
	const name = `${dir} ${justify} ${align}`;
	add("line", `${name}: sizes`, holder(box("width:20px;height:14px") + box("width:14px;height:20px")));
	add("line", `${name}: text`, holder(text("Ab") + text("Cde", "padding:2px 5px;background:#345")));
	add("line", `${name}: grow`, holder(box("width:14px;height:14px") + box(`flex:1;${dir === "row" ? "height" : "width"}:16px`)));
	add("line", `${name}: self`, holder(box("width:14px;height:14px;align-self:flex-end") + box("width:14px;height:14px;align-self:center")));
}
for (const [dir, first, second] of cross(["row", "column"], ["1", "2"], ["1", "3"])) {
	add("share", `${dir} ${first}:${second}`, `<div class="h" style="display:flex;flex-direction:${dir};gap:6px">${box(`flex:${first}`)}${box(`flex:${second}`)}</div>`);
}
for (const [dir, side] of cross(["row", "column"], ["left", "right", "top", "bottom"])) {
	if ((dir === "row") !== ["left", "right"].includes(side)) continue;
	add("push", `${dir} margin-${side}:auto`, `<div class="h" style="display:flex;flex-direction:${dir};gap:4px">${box("width:14px;height:14px")}${box(`width:14px;height:14px;margin-${side}:auto`)}${box("width:14px;height:14px")}</div>`);
}
for (const [columns, align, gap] of cross(["repeat(3, 1fr)", "40px 1fr", "repeat(2, 30px)", "1fr 24px 1fr"], ["stretch", "start", "center", "end"], ["0", "6px 3px"])) {
	add("grid", `${columns} ${align} gap ${gap}`, `<div class="h" style="display:grid;align-content:start;align-items:${align};grid-template-columns:${columns};gap:${gap}">${box("height:12px").repeat(2)}${box("height:18px").repeat(3)}</div>`);
}
const near = ["left:5px;width:20px", "right:5px;width:20px", "left:5px;right:9px", "left:25%;width:20px", "left:0;width:100%", "left:4px;width:calc(100% - 10px)", "left:50%;width:30px;transform:translateX(-50%)"];
const down = ["top:5px;height:12px", "bottom:5px;height:12px", "top:5px;bottom:9px", "top:50%;height:12px;transform:translateY(-50%)"];
for (const [x, y] of cross(near, down)) {
	if (x.includes("transform") && y.includes("transform")) continue;
	add("float", `${x} / ${y}`, `<div class="h" style="padding:4px 8px 10px 3px;border:2px solid #789">${box(`position:absolute;${x};${y}`)}</div>`);
}
add("float", "both centers", `<div class="h">${box("position:absolute;left:50%;top:50%;width:30px;height:12px;transform:translate(-50%, -50%)")}</div>`);
for (const [padding, border, inner] of cross(["0", "3px 5px 7px 9px"], ["0", "3px"], ["block", "flex"])) {
	add("frame", `padding ${padding} border ${border} ${inner}`, `<div class="h" style="display:${inner};padding:${padding};border:${border} solid #789">${box("height:12px;min-width:30px")}</div>`);
}
const words = "Lamps are lit again below the old mine";
for (const [size, line, where, padding] of cross(["11px", "13px", "17px"], ["normal", "20px", "26px"], ["left", "center", "right"], ["0", "3px 6px"])) {
	const style = `font-size:${size};line-height:${line};text-align:${where};padding:${padding}`;
	add("text", `one line ${style}`, `<div class="h" style="display:flex;flex-direction:column">${text("Old mine", style)}</div>`);
	add("text", `wrapped ${style}`, `<div class="h tall" style="display:flex;flex-direction:column">${text(words, style)}${box("height:6px")}</div>`);
}
for (const [cut, grow] of cross(["", "overflow:hidden;text-overflow:ellipsis;white-space:nowrap;min-width:0"], ["flex:1", "width:60px"])) {
	add("text", `in a row ${cut} ${grow}`, `<div class="h tall" style="display:flex">${text(cut ? words : "Old mine lamps", `${grow};${cut}`)}${box("width:12px;height:12px")}</div>`);
}
for (const [padding, tall, gap] of cross(["0", "6px 8px"], [1, 8], ["0", "4px"])) {
	add("scroll", `padding ${padding} ${tall} rows gap ${gap}`, `<div class="h" style="overflow-y:auto;display:flex;flex-direction:column;padding:${padding};gap:${gap}">${box("height:16px;flex-shrink:0").repeat(tall)}</div>`);
	add("scroll", `sideways padding ${padding} ${tall} gap ${gap}`, `<div class="h" style="overflow-x:auto;display:flex;padding:${padding};gap:${gap}">${box("width:24px;flex-shrink:0").repeat(tall)}</div>`);
}
for (const [padding, content] of cross(["0", "4px 10px"], ["text", "icon and text", "column"])) {
	const body = { text: "Go", "icon and text": box("width:12px;height:12px") + text("Go"), column: box("width:20px;height:8px") + text("Go") }[content];
	const style = content === "text" ? "" : `display:flex;gap:5px;align-items:center;justify-content:center;flex-direction:${content === "column" ? "column" : "row"}`;
	add("button", `${content} padding ${padding}`, `<div class="h" style="display:flex;align-items:flex-start"><button style="min-height:40px;min-width:48px;padding:${padding};${style}">${body}</button></div>`);
}
for (const [limit, align] of cross(["min-width:50px", "max-width:40px", "min-height:30px", "max-height:20px"], ["stretch", "center"])) {
	add("limit", `${limit} ${align}`, `<div class="h" style="display:flex;flex-direction:column;align-items:${align}">${box(`${limit};${limit.includes("height") ? "width:20px;flex:1" : "height:12px"}`)}</div>`);
}

const page = (list) => `<!DOCTYPE html><html><head><meta charset="utf-8"><meta name="gdx-font" content="Inter=res://ui/Inter_Bold.woff2"><style>
@font-face { font-family: Inter; src: url(../../../ui/Inter_Bold.woff2); }
* { box-sizing: border-box; margin: 0; } body { font: 13px Inter; color: #eee; } button { font: inherit; color: inherit; border: 0; }
.screen { width: 100vw; height: 100vh; background: #111; display: flex; flex-direction: column; overflow-y: auto; padding: 6px; gap: 6px; }
.pair { display: flex; gap: 6px; flex-shrink: 0; } .cell { flex: 1; min-width: 0; display: flex; flex-direction: column; }
.h { position: relative; height: 72px; background: #233; } .tall { height: 140px; } .b { background: #a63; }
</style></head><body><main class="screen">${Array.from({ length: Math.ceil(list.length / 2) }, (_, i) => `<div class="pair">${[0, 1].map((j) => `<div class="cell">${list[i * 2 + j]?.[1].replace('class="h', `id="case-${i * 2 + j}" class="h`) ?? ""}</div>`).join("")}</div>`).join("")}</main></body></html>`;

const folder = join(sessionsDir(project), "rules");
mkdirSync(folder, { recursive: true });
let failed = 0, count = 0;
// 묶음마다 브라우저와 고도를 따로 띄우므로 셋씩 나란히 돌린다.
const groups = Object.entries(cases);
await Promise.all([0, 1, 2].map(async (lane) => {
	for (let i = lane; i < groups.length; i += 3) {
		const [group, list] = groups[i];
		const file = join(folder, `rules-${group}.html`);
		writeFileSync(file, page(list));
		count += list.length;
		const report = await importUi(project, file, { check: true }).then(() => [], (error) => (Array.isArray(error.detail) ? error.detail : [error.message]));
		const bad = new Map();
		for (const item of report) {
			const at = typeof item === "string" ? item : list[item.owner?.replace("case-", "")]?.[0] ?? item.element;
			if (!bad.has(at)) bad.set(at, typeof item === "string" ? "" : `${item.size} ${item.element} ${item.kind} ${JSON.stringify(item.detail)}`);
		}
		failed += bad.size;
		console.log(`${bad.size ? "FAIL" : "ok  "}  ${group}: ${list.length} cases${bad.size ? `, ${bad.size} differ` : ""}`);
		for (const [name, detail] of bad) console.log(`      ${name}\n        ${detail}`);
	}
}));
console.log(failed ? `${failed} of ${count} differ` : `all ${count} cases match`);
process.exitCode = failed ? 1 : 0;
