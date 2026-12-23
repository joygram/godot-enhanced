// 그림 부품: 그림에서 만들기, 화면 크기로 굽기, 시안과 나란히 놓기. 화면 안에서 하는 일 = ui/art.js, 설계 = patches/gdx-ui.md.
import { createHash } from "node:crypto";
import { existsSync, mkdirSync, readFileSync, writeFileSync } from "node:fs";
import { basename, dirname, join, resolve } from "node:path";
import { fileURLToPath, pathToFileURL } from "node:url";
import { openPage } from "./browser.mjs";
import { sessionsDir, UI } from "./paths.mjs";
import { GdxError } from "./session.mjs";

export const ART_SCALE = 2; // 화면 1px 에 그림 2px.

async function withStudio(work, use) {
	mkdirSync(work, { recursive: true });
	const page = await openPage(join(work, "browser"));
	try {
		const blank = join(work, "studio.html");
		writeFileSync(blank, `<!doctype html><meta charset="utf-8"><style>body{margin:0}</style>`);
		await page.send("Page.enable");
		await page.send("Emulation.setDeviceMetricsOverride", { width: 1200, height: 1200, deviceScaleFactor: ART_SCALE, mobile: false });
		await page.send("Emulation.setDefaultBackgroundColorOverride", { color: { r: 0, g: 0, b: 0, a: 0 } });
		await page.open(pathToFileURL(blank).href);
		for (const file of ["patch.js", "art.js"]) await page.evaluate(readFileSync(join(UI, file), "utf8"));
		const call = (name, ...args) => page.evaluate(`${name}(${args.map((item) => JSON.stringify(item)).join(",")})`);
		const shoot = async ([width, height], file, scale = 1) => {
			const { data } = await page.send("Page.captureScreenshot", { format: "png", captureBeyondViewport: true, clip: { x: 0, y: 0, width, height, scale } });
			writeFileSync(file, Buffer.from(data, "base64"));
		};
		return await use(call, shoot);
	} finally {
		await page.close();
	}
}

// 같은 그림을 같은 크기로 쓰는 자리는 자원 하나를 함께 쓴다.
export function artOf(item) {
	const id = createHash("sha256").update(JSON.stringify([basename(item.url), item.kind, item.slice, item.width, item.size, ...(item.fit ? [item.fit] : [])])).digest("hex").slice(0, 8);
	const source = item.url.startsWith("file:") ? fileURLToPath(item.url) : "";
	return { ...item, id, source, target: `${source}.${id}.res` };
}

export function pictureSize(file) {
	const bytes = readFileSync(file);
	if (bytes.toString("latin1", 1, 4) !== "PNG") throw new GdxError("failed", `${file}: a part needs a PNG picture`);
	return [bytes.readUInt32BE(16), bytes.readUInt32BE(20)];
}

export async function bakeArt(items, work) {
	const folder = join(work, "art");
	mkdirSync(folder, { recursive: true });
	// 띠로 나눈 부품은 그림의 px 로 자리를 말하므로 원본 그대로 쓴다.
	const drawn = items.filter((item) => item.kind !== "patch");
	if (drawn.length) await withStudio(work, async (call, shoot) => {
		for (const item of drawn) {
			item.png = join(folder, `${item.id}.png`);
			await shoot(await call("gdxBake", item), item.png);
		}
	});
	for (const item of items) {
		item.png ??= item.source;
		item.digest = createHash("sha256").update(readFileSync(item.png)).digest("hex");
	}
}

const half = (value) => Math.round(value * 2) / 2;
const pictureOf = (path) => {
	const file = resolve(path);
	if (!existsSync(file)) throw new GdxError("usage", `picture not found: ${path}`);
	return file;
};

// 부품 하나의 CSS. url = 그림의 주소를 쓰는 방법.
const lookOf = (part, url) => [`border-image-source: url("${url}")`, `--patch-columns: ${part.columns.join(" ") || "none"}`, `--patch-rows: ${part.rows.join(" ") || "none"}`, `--patch-density: ${part.density}`].join("; ");

// 그림의 한 자리 → 부품. 늘어나는 띠와 글자 자리는 그림에서 잰다.
async function cutPart(call, file, { at, target, scale, cut, holes, fill, whole }) {
	const { png, natural, size, columns, rows, inside, inset } = await call("gdxPart", pathToFileURL(file).href, { at, cut, holes, fill, whole });
	writeFileSync(`${target}.png`, Buffer.from(png, "base64"));
	const density = Math.round(1000 / scale) / 1000;
	const fixed = [columns, rows].map((bands, axis) => size[axis] - bands.reduce((sum, value, i) => sum + (i % 2 ? value : -value), 0));
	const part = {
		picture: `${target}.png`, spot: at, natural: natural.map((value) => half(value / density)), density, columns, rows, inside,
		padding: [inset[1], inset[2], inset[3], inset[0]].map((value) => half(value / density)),
		// 이보다 작으면 고정된 모양이 눌린다. 띠가 없는 방향은 그 크기 그대로 쓴다.
		least: [columns, rows].map((bands, axis) => (bands.length ? Math.ceil((fixed[axis] + LEAST_BAND) / density) : half(natural[axis] / density))),
		notes: [],
	};
	if (!columns.length && !rows.length) { part.whole = true; if (!whole) part.notes.push("nothing repeats, so this part never stretches. Use it at its natural size"); }
	else if (!columns.length) part.notes.push(`does not stretch sideways. Keep the width of ${part.natural[0]} px`);
	else if (!rows.length) part.notes.push(`does not stretch downwards. Keep the height of ${part.natural[1]} px`);
	part.look = lookOf(part, basename(part.picture));
	return part;
}
const LEAST_BAND = 8; // 그림 px

// 원본, 그대로, 좁게, 넓게, 높게. 늘어나도 모양이 그대로인지와 글자 자리(점선)를 한 장으로 본다.
async function showParts(call, shoot, file, parts, sheet) {
	const url = pathToFileURL(file).href, wide = await call("gdxWidth", url);
	const rows = Object.entries(parts).map(([name, part]) => {
		const { natural: [w, h], least, density, spot: [x, y], padding, columns, rows: down } = part;
		const look = lookOf(part, pathToFileURL(part.picture).href).replaceAll('"', "'");
		const box = ([boxWidth, boxHeight], text) => `<div style="flex:none;box-sizing:border-box;width:${boxWidth}px;height:${boxHeight}px;padding:${padding.join("px ")}px;${look}">${text ? `<div style="box-sizing:border-box;width:100%;height:100%;border:1px dashed #0f0"></div>` : ""}</div>`;
		const sizes = [...(columns.length ? [[least[0], h], [Math.min(w * 1.7, 620), h]] : []), ...(down.length ? [[columns.length ? Math.max(least[0], w * 0.7) : w, Math.min(h * 1.5, 420)]] : [])];
		return `<div>${name}</div><div style="display:flex;gap:16px;align-items:flex-start"><div style="flex:none;width:${w}px;height:${h}px;background:url('${url}') ${(1 - x) / density}px ${(1 - y) / density}px / ${wide / density}px auto no-repeat"></div>${box([w, h], true)}${sizes.map((size) => box(size)).join("")}</div>`;
	});
	await shoot(await call("gdxShow", `<div style="display:grid;grid-template-columns:90px max-content;align-items:center;gap:16px;padding:12px;width:max-content;background:#5b6470;color:#fff;font:13px sans-serif">${rows.join("")}</div>`), sheet);
}

export async function makePart(project, picture, { at, out, scale = 0.5, cut, holes = [], fill = "", whole = false }) {
	const file = pictureOf(picture);
	if (!out) throw new GdxError("usage", "ui part needs --out FOLDER/NAME");
	const target = resolve(out.replace(/\.png$/, "")), name = basename(target);
	const work = join(sessionsDir(project), "ui-parts", name);
	mkdirSync(dirname(target), { recursive: true });
	return withStudio(work, async (call, shoot) => {
		const part = await cutPart(call, file, { at, target, scale, cut, holes, fill, whole });
		const preview = join(work, "preview.png");
		await showParts(call, shoot, file, { [name]: part }, preview);
		return { ...part, preview, css: `.${name} { ${part.look}; padding: ${part.padding.join("px ")}px; }` };
	});
}

// 부품판 한 장 → 부품 전부. names = 읽는 순서대로 붙일 이름.
export async function makeParts(project, picture, { out, names = [], scale: given = 0.5, scaleOf = () => given }) {
	const file = pictureOf(picture);
	if (!out) throw new GdxError("usage", "ui parts needs --out FOLDER");
	const folder = resolve(out), work = join(sessionsDir(project), "ui-parts", `${basename(file)}.sheet`);
	return withStudio(work, async (call, shoot) => {
		const spots = await call("gdxSplit", pathToFileURL(file).href);
		if (names.length && names.length !== spots.length) {
			throw new GdxError("failed", `${spots.length} parts found, ${names.length} names given`, spots.map((spot, i) => `${names[i] ?? "?"}: ${spot.join(" ")}`));
		}
		mkdirSync(folder, { recursive: true });
		const parts = {};
		for (const [i, spot] of spots.entries()) {
			const name = names[i] ?? `part-${i + 1}`;
			parts[name] = await cutPart(call, file, { at: spot, target: join(folder, name), scale: scaleOf(name, spot) });
		}
		const sheet = join(work, "parts.png");
		await showParts(call, shoot, file, parts, sheet);
		return { picture: file, folder, sheet, parts };
	});
}

// 시안의 한 자리를 눈금자와 함께 확대한다.
export async function zoomPicture(project, picture, at, out) {
	const file = pictureOf(picture);
	const work = join(sessionsDir(project), "ui-parts", "zoom");
	const target = out ? resolve(out) : join(work, `${basename(file)}-${at.join("-")}.png`);
	const zoom = Math.max(1, Math.min(8, Math.floor(1100 / Math.max(at[2], at[3]))));
	await withStudio(work, async (call, shoot) => shoot(await call("gdxZoom", pathToFileURL(file).href, at, zoom), target));
	return { picture: target, zoom, rulers: "picture px" };
}

// data-ref 가 붙은 요소를 시안의 그 자리와 나란히 놓은 한 장.
export async function compareParts(items, file, work) {
	const HEIGHT = 220;
	await withStudio(work, async (call, shoot) => {
		const rows = [];
		for (const { label, ref, shot, rect, scale } of items) {
			const cell = async (path, [x, y, width, height]) => {
				const zoom = Math.min(HEIGHT / height, 520 / width);
				const url = pathToFileURL(path).href;
				return `<div style="width:${width * zoom}px;height:${height * zoom}px;background:url('${url}') ${-x * zoom}px ${-y * zoom}px / ${await call("gdxWidth", url) * zoom}px auto no-repeat"></div>`;
			};
			rows.push(`<div>${label}</div>${await cell(ref.file, ref.rect)}${await cell(shot, rect.map((value) => value * scale))}`);
		}
		await shoot(await call("gdxShow", `<div style="display:grid;grid-template-columns:120px 540px 540px;gap:16px;padding:16px;background:#5b6470;color:#fff;font:13px sans-serif;width:max-content">${rows.join("")}</div>`), file);
	});
}
