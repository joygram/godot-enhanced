// 말 한 줄 또는 부품판 한 장 → 부품, 공용 스타일, 견본 화면, 고도 테마. 설계 = patches/gdx-ui.md.
import { copyFileSync, existsSync, mkdirSync, writeFileSync } from "node:fs";
import { basename, join, relative, resolve } from "node:path";
import { makeParts } from "./art.mjs";
import { makeConcept } from "./concept.mjs";
import { portable, resFile, resPath, UI } from "./paths.mjs";
import { KIT } from "./prompt.mjs";
import { GdxError } from "./session.mjs";
import { importUi } from "./ui.mjs";

const wide = ([, , width, height]) => width / height;
const square = (spot) => wide(spot) > 0.7 && wide(spot) < 1.4, long = (spot) => wide(spot) > 1.6;
// 부품판의 순서가 부탁한 순서와 같은지 모양으로 확인한다.
const SHAPES = { slot: square, "slot-on": square, ring: square, button: long, "button-down": long, "button-off": long, gauge: (spot) => wide(spot) > 3, line: (spot) => wide(spot) > 6 };
// 화면에서 쓰는 높이. 장식까지 포함한 그림 전체의 높이다. 창과 판은 정해진 배율.
const HEIGHTS = { title: 48, button: 48, "button-down": 48, "button-off": 48, slot: 56, "slot-on": 56, tab: 44, "tab-on": 44, gauge: 22, ring: 72, line: 18 };
const TOUCH = 40, PAIR = 130; // 누를 수 있는 높이, 나란히 놓일 때의 폭.
const SCALE = 0.38;
const AIR = { window: 6, panel: 6 }; // 테두리와 내용 사이에 더 두는 폭.

const inkOn = ([r, g, b]) => (r * 0.3 + g * 0.59 + b * 0.11 > 118 ? "#1c1510" : "#f1e7d3");

const near = (value, step) => Math.round(value / step) * step;
const resized = (part, zoom) => {
	const density = Number(near(part.density / zoom, 0.001).toFixed(3));
	return { ...part, density, padding: part.padding.map((value) => near(value * zoom, 0.5)), least: part.least.map((value) => Math.ceil(value * zoom)),
		natural: part.natural.map((value) => near(value * zoom, 0.5)), look: part.look.replace(/--patch-density: [\d.]+/, `--patch-density: ${density}`) };
};

function styles(parts, heights) {
	const look = (name) => `${parts[name].look.replace('url("', 'url("parts/')}; color: ${inkOn(parts[name].inside)};`;
	const rule = (name) => `${look(name)} padding: ${parts[name].padding.map((value) => `${value + (AIR[name] ?? 0)}px`).join(" ")};`;
	// 짝이 되는 모양은 크기가 같은 자리에 들어가므로 여백을 바꾸지 않는다.
	return `/* gdx ui theme 가 만듦. 모양을 바꿀 때 = 부품판을 바꾸고 다시 실행. 화면은 이 파일을 link 로, patch.js 를 script 로 쓴다. */
* { box-sizing: border-box; margin: 0; flex-shrink: 0; }
h1, h2, p { font-weight: normal; }
button { font: inherit; border: 0; background: none; }
.window { ${rule("window")} }
.panel { ${rule("panel")} }
.title { ${rule("title")} height: ${HEIGHTS.title}px; display: flex; align-items: center; justify-content: center; }
.button { ${rule("button")} height: ${heights.button}px; text-align: center; transition: transform 140ms cubic-bezier(0.16, 1, 0.3, 1); }
.button:active { ${look("button-down")} transform: scale(0.97); }
.button:disabled { ${look("button-off")} }
.slot { ${rule("slot")} width: ${HEIGHTS.slot}px; height: ${HEIGHTS.slot}px; transition: transform 140ms cubic-bezier(0.16, 1, 0.3, 1); }
.slot:active { transform: scale(0.94); }
.slot.on { ${look("slot-on")} }
.tab { ${rule("tab")} height: ${heights.tab}px; text-align: center; }
.tab.on { ${look("tab-on")} }
.gauge { ${rule("gauge")} height: ${HEIGHTS.gauge}px; display: flex; }
.line { ${look("line")} width: 100%; height: ${HEIGHTS.line}px; }
.ring { width: ${parts.ring.natural[0]}px; height: ${parts.ring.natural[1]}px; }
`;
}

const sample = ({ title, font, fontUrl, titleWidth }) => `<!DOCTYPE html>
<html>
<head>
<meta charset="utf-8">
<title>${title}</title>
<meta name="gdx-font" content="Kit=${font}">
<!-- gdx ui theme 가 만든 견본. data-theme = 고도 테마에 올릴 이름 -->
<link rel="stylesheet" href="kit.css">
<script src="patch.js"></script>
<style>
@font-face { font-family: Kit; src: url("${fontUrl}"); }
.screen { width: 100vw; height: 100vh; padding: 10px; font-family: Kit; font-size: 14px; background: #15181d; display: flex; flex-direction: column; }
.window { flex: 1; min-height: 0; display: flex; flex-direction: column; gap: 12px; align-items: center; }
.window > .title { width: ${titleWidth}px; font-size: 16px; }
.body { width: 100%; flex: 1; min-height: 0; overflow-y: auto; display: flex; flex-direction: column; gap: 12px; align-items: center; }
.row { width: 100%; display: flex; gap: 8px; justify-content: center; align-items: center; }
.row .button, .row .tab { flex: 1; }
.panel { width: 100%; display: flex; flex-direction: column; gap: 6px; }
.gauge { width: 100%; }
.gauge i { flex: 62; border-radius: 3px; background: linear-gradient(180deg, #e2695a 0%, #832823 100%); }
.gauge b { flex: 38; }
</style>
</head>
<body>
<main class="screen" id="kit">
	<section class="window" id="kit.window" data-theme="WindowPanel">
		<h1 class="title" id="kit.title" data-theme="TitlePlate"><span>Title</span></h1>
		<div class="body">
		<div class="row"><button class="tab on" id="kit.tab.on" data-theme="TabButtonActive">Tab</button><button class="tab" id="kit.tab" data-theme="TabButton">Tab</button></div>
		<div class="row"><img class="ring" src="parts/ring.png"></div>
		<div class="panel" id="kit.panel" data-theme="PanelContainer"><p>Panel text</p><div class="gauge" id="kit.gauge" data-theme="GaugePanel"><i></i><b></b></div></div>
		<div class="row"><button class="slot on" id="kit.slot.on" data-theme="SlotButtonActive"></button><button class="slot" id="kit.slot" data-theme="SlotButton"></button><button class="slot"></button><button class="slot"></button></div>
		<div class="line" id="kit.line" data-theme="LinePanel"></div>
		<div class="row"><button class="button" id="kit.button" data-theme="Button">Button</button><button class="button" id="kit.button.off" disabled>Locked</button></div>
		</div>
	</section>
</main>
</body>
</html>
`;

// options: out = 폴더, from = 있는 부품판, names, refs, font = 글꼴 파일, fontRes = 게임이 쓰는 글꼴 자원, engine
export async function makeTheme(project, style, options) {
	if (!options.out) throw new GdxError("usage", "ui theme needs --out FOLDER");
	if (!style && !options.from) throw new GdxError("usage", "ui theme needs a text, such as \"weathered stone, medieval\", or --from SHEET.png");
	const folder = resolve(options.out);
	if (!resPath(project, folder)) throw new GdxError("usage", "--out must be inside the project");
	if (!options.font) throw new GdxError("usage", "ui theme needs --font FILE.ttf, a font file of the project. When the game uses another resource for it, add --font-res res://font.res");
	const fontFile = resolve(options.font);
	const font = options.fontRes ?? resPath(project, fontFile);
	if (!existsSync(fontFile) || !font || !existsSync(resFile(project, font))) throw new GdxError("usage", `font not found in the project: ${options.fontRes ?? options.font}`);

	mkdirSync(folder, { recursive: true });
	const drawn = join(folder, "sheet.png");
	if (options.from && resolve(options.from) !== drawn && existsSync(drawn)) throw new GdxError("usage", `${drawn} exists. Use it with --from, or give another --out`);
	const sheet = options.from ? resolve(options.from) : existsSync(drawn) ? drawn : (await makeConcept(project, "parts", "", { style, refs: options.refs, out: drawn })).picture;

	const names = options.names ?? KIT.map(({ name }) => name);
	const missing = KIT.filter(({ name }) => !names.includes(name)).map(({ name }) => name);
	if (missing.length) throw new GdxError("usage", `--names lacks ${missing.join(", ")}`);
	const made = await makeParts(project, sheet, { out: join(folder, "parts"), names, scaleOf: (name, spot) => (HEIGHTS[name] ? HEIGHTS[name] / (spot[3] + 2) : SCALE) });
	const again = `Look at ${made.sheet} and run again with --from ${sheet}`;
	const odd = Object.entries(SHAPES).filter(([name, fits]) => !fits(made.parts[name].spot)).map(([name]) => name);
	if (odd.length) throw new GdxError("failed", `the parts are not in the expected order: ${odd.join(", ")}. ${again} --names in reading order`, Object.keys(made.parts));
	const notes = [];
	// 창과 판은 같은 재질의 틀이다. 한쪽이 장식으로 꽉 차 늘어나지 않으면 다른 쪽을 그 크기에 맞는 배율로 쓴다.
	const grows = ({ columns, rows }) => columns.length && rows.length;
	for (const [name, other, zoom] of [["panel", "window", 0.7], ["window", "panel", 1.2]]) {
		const [part, spare] = [made.parts[name], made.parts[other]];
		if (grows(part) || !grows(spare)) continue;
		made.parts[name] = { ...resized(spare, zoom), notes: [] };
		notes.push(`${name}: its drawing cannot stretch, the ${other} is used at another size`);
	}
	// 좁은 전화에서 둘이 나란히 놓인다. 장식이 넓으면 누를 수 있는 높이까지 배율을 줄인다.
	const heights = { ...HEIGHTS };
	for (const set of [["button", "button-down", "button-off"], ["tab", "tab-on"]]) {
		const zoom = Math.max(TOUCH / HEIGHTS[set[0]], Math.min(1, PAIR / Math.max(...set.map((name) => made.parts[name].least[0]))));
		for (const name of set) {
			made.parts[name] = resized(made.parts[name], zoom);
			heights[name] = Math.ceil(HEIGHTS[name] * zoom);
		}
	}
	const rigid = Object.entries(made.parts).filter(([name, part]) => !["slot", "slot-on", "ring"].includes(name) && !part.columns.length || ["window", "panel"].includes(name) && !part.rows.length).map(([name, part]) => `${name}: ${part.notes.join(" ")}`);
	if (rigid.length) throw new GdxError("failed", `these parts cannot stretch as far as a theme needs. ${again}, or draw the sheet again`, rigid);

	writeFileSync(join(folder, "kit.css"), styles(made.parts, heights));
	copyFileSync(join(UI, "patch.js"), join(folder, "patch.js"));
	const page = join(folder, `${basename(folder)}.html`);
	const titleWidth = Math.min(280, Math.max(200, Math.ceil(made.parts.title.least[0])));
	writeFileSync(page, sample({ title: (style || "kit").replace(/[<>&]/g, " "), font, fontUrl: encodeURI(portable(relative(folder, fontFile))), titleWidth }));
	const result = await importUi(project, page, { engine: options.engine });
	return { sheet, parts: made.sheet, styles: join(folder, "kit.css"), sample: page, scene: result.scene, theme: result.theme, pictures: result.pictures,
		notes: [...notes, ...Object.entries(made.parts).flatMap(([name, part]) => part.notes.map((note) => `${name}: ${note}`))],
		next: "Show the user the sheet and the sample. Then write screens that link kit.css and patch.js and import them with gdx ui import" };
}
