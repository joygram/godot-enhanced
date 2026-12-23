// 브라우저가 계산한 시안 → 고도 노드 설명. 규칙 = patches/gdx-ui.md. 못 옮기는 것은 problems 에 전부 모은다.
import { existsSync } from "node:fs";
import { fileURLToPath } from "node:url";
import { isIgnored, resPath } from "./paths.mjs";

const FILL = 1, EXPAND = 2, CENTER = 4, END = 8, BEGIN = 0;
const IGNORE = 2, PASS = 1, STOP = 0;
const DEADZONE = 8; // px. 손끝이 이만큼 떨려도 밀기가 아니라 누름으로 본다.
const SIDES = ["Left", "Top", "Right", "Bottom"];
const px = (text) => Number(/^(-?[\d.e+-]+)px$/.exec(text)?.[1] ?? NaN);
const round = (value) => Math.round(value * 1e4) / 1e4;
// 브라우저 판마다 끝 정렬의 이름이 다르다 (flex-end, flow-end, end). 줄의 방향을 뒤집지 않으므로 뜻은 같다.
const sideOf = (text) => ({ "flex-end": "end", "flow-end": "end", "flex-start": "start", "flow-start": "start", "safe center": "center" }[text] ?? text);

function splitTop(text, separator = ",") {
	const out = [""];
	let depth = 0;
	for (const char of text) {
		if (char === "(") depth++;
		if (char === ")") depth--;
		if (char === separator && !depth) out.push("");
		else out[out.length - 1] += char;
	}
	return out.map((part) => part.trim()).filter(Boolean);
}

export function parseColor(text) {
	let match = /^rgba?\((.+)\)$/.exec(text);
	if (match) {
		const [r, g, b, a = "1"] = match[1].split(/[\s,/]+/);
		return [r / 255, g / 255, b / 255, Number(a)].map(round);
	}
	match = /^color\(srgb (.+)\)$/.exec(text);
	if (match) {
		const [r, g, b, a = "1"] = match[1].split(/[\s/]+/).map((part) => (part === "none" ? "0" : part));
		return [r, g, b, a].map((part) => round(Number(part)));
	}
	return null;
}

export function parseEasing(text) {
	const named = { linear: [0, 0, 1, 1], ease: [0.25, 0.1, 0.25, 1], "ease-in": [0.42, 0, 1, 1], "ease-out": [0, 0, 0.58, 1], "ease-in-out": [0.42, 0, 0.58, 1] };
	if (named[text]) return { bezier: named[text] };
	const bezier = /^cubic-bezier\((.+)\)$/.exec(text);
	if (bezier) return { bezier: bezier[1].split(",").map(Number) };
	const linear = /^linear\((.+)\)$/.exec(text);
	if (!linear) return null;
	const points = splitTop(linear[1]).flatMap((part) => {
		const [value, ...at] = part.split(/\s+/);
		return at.length ? at.map((item) => [parseFloat(item) / 100, Number(value)]) : [[null, Number(value)]];
	});
	points[0][0] ??= 0;
	points.at(-1)[0] ??= 1;
	for (let i = 1; i < points.length; i++) {
		if (points[i][0] !== null) continue;
		const next = points.findIndex((point, j) => j > i && point[0] !== null);
		points[i][0] = points[i - 1][0] + (points[next][0] - points[i - 1][0]) / (next - i + 1);
	}
	return { points };
}

// 이동은 px 와 요소 크기 비율을 따로 둔다. 비율은 크기가 바뀌어도 맞다.
export function parseTransform(text) {
	const out = { x: 0, y: 0, rx: 0, ry: 0, sx: 1, sy: 1, rot: 0 };
	if (text === "none") return out;
	const move = (axis, value) => {
		if (value === undefined) return true;
		if (value.endsWith("%")) out[`r${axis}`] = parseFloat(value) / 100;
		else if (Number.isFinite(px(value))) out[axis] = px(value);
		else return value === "0";
		return true;
	};
	const matrix = /^matrix\((.+)\)$/.exec(text);
	if (matrix) {
		const [a, b, c, d, x, y] = matrix[1].split(",").map(Number);
		const sx = Math.hypot(a, b), sy = (a * d - b * c) / (sx || 1);
		if (Math.abs(a * c + b * d) > 1e-4) return null;
		return { ...out, x, y, sx: round(sx), sy: round(sy), rot: round(Math.atan2(b, a)) };
	}
	// 고도의 순서(이동 → 회전 → 크기)와 같은 순서만 받는다.
	const order = { translate: 0, translateX: 0, translateY: 0, translate3d: 0, rotate: 1, scale: 2, scaleX: 2, scaleY: 2 };
	let last = 0;
	for (const [, name, body] of text.matchAll(/([\w]+)\(([^)]*)\)/g)) {
		const args = body.split(/\s*,\s*/);
		if (order[name] === undefined || order[name] < last) return null;
		last = order[name];
		if (name === "translate" || name === "translate3d") { if (!move("x", args[0]) || !move("y", args[1])) return null; }
		else if (name === "translateX") { if (!move("x", args[0])) return null; }
		else if (name === "translateY") { if (!move("y", args[0])) return null; }
		else if (name === "scale") { out.sx = Number(args[0]); out.sy = Number(args[1] ?? args[0]); }
		else if (name === "scaleX") out.sx = Number(args[0]);
		else if (name === "scaleY") out.sy = Number(args[0]);
		else {
			const [, value, unit] = /^(-?[\d.]+)(deg|rad|turn)$/.exec(args[0]) ?? [];
			if (!unit) return null;
			out.rot = Number(value) * { deg: Math.PI / 180, rad: 1, turn: 2 * Math.PI }[unit];
		}
	}
	return out;
}

function parseStops(parts, fail) {
	const stops = [];
	for (const part of parts) {
		const [colorText, ...at] = splitTop(part, " ");
		const color = parseColor(colorText);
		if (!color) return fail(`gradient color ${colorText}`);
		if (at.some((item) => !item.endsWith("%"))) return fail(`gradient stop "${part}". Use percent`);
		if (at.length) for (const item of at) stops.push([parseFloat(item) / 100, color]);
		else stops.push([null, color]);
	}
	stops[0][0] ??= 0;
	stops.at(-1)[0] ??= 1;
	for (let i = 1; i < stops.length; i++) {
		if (stops[i][0] !== null) { stops[i][0] = Math.max(stops[i][0], stops[i - 1][0]); continue; }
		const next = stops.findIndex((stop, j) => j > i && stop[0] !== null);
		stops[i][0] = stops[i - 1][0] + (stops[next][0] - stops[i - 1][0]) / (next - i + 1);
	}
	// 브라우저는 투명도를 곱한 색으로 섞는다. 완전히 투명한 자리는 옆 색을 빌려 같은 결과를 낸다.
	return stops.flatMap(([at, color], i) => {
		if (color[3] > 0) return [[round(at), color]];
		const sides = [stops[i - 1], stops[i + 1]].filter(Boolean).map((side) => [round(at), [...side[1].slice(0, 3), 0]]);
		return sides.length ? sides : [[round(at), color]];
	});
}

function parseGradient(text, fail) {
	const match = /^(linear|radial)-gradient\((.+)\)$/s.exec(text);
	if (!match) return fail(`background ${text.slice(0, 60)}. A picture belongs in <img>, never behind other elements`);
	const parts = splitTop(match[2]);
	const head = parseColor(splitTop(parts[0], " ")[0]) ? "" : parts.shift();
	if (match[1] === "linear") {
		const named = { "": 180, "to bottom": 180, "to top": 0, "to right": 90, "to left": 270 };
		const angle = named[head] ?? (/^-?[\d.]+deg$/.test(head) ? parseFloat(head) : null);
		if (angle === null) return fail(`gradient direction "${head}". Use degrees`);
		const stops = parseStops(parts, fail);
		return stops && { type: "linear", angle, stops };
	}
	const [shape = "", place = "50% 50%"] = head.includes("at ") ? head.split(/\s*at\s+/) : [head];
	const center = place.replace(/center/g, "50%").replace(/left|top/g, "0%").replace(/right|bottom/g, "100%").split(/\s+/).map((item) => parseFloat(item) / 100);
	const size = shape.replace("ellipse", "").trim();
	const far = center.map((value) => Math.max(value, 1 - value));
	let radius;
	if (size === "" || size === "farthest-corner") radius = far.map((value) => value * Math.SQRT2);
	else if (size === "farthest-side") radius = far;
	else if (/^[\d.]+% [\d.]+%$/.test(size)) radius = size.split(" ").map((item) => parseFloat(item) / 100);
	else return fail(`radial gradient size "${size}". Use an ellipse in percent`);
	const stops = parseStops(parts, fail);
	return stops && { type: "radial", center: center.map(round), radius: radius.map(round), stops };
}

const urlOf = (text) => /^url\("?(file:.+?)"?\)$/.exec(text)?.[1] ?? null;
// CSS 의 위, 오른쪽, 아래, 왼쪽 → 고도의 왼쪽, 위, 오른쪽, 아래.
const sides = (text) => {
	const [top, right = top, bottom = top, left = right] = text.split(" ");
	return [left, top, right, bottom];
};

// 늘어나는 테두리 그림. 두께와 튀어나온 길이는 화면의 px 로 바꿔 둔다.
function parseFrame(css, widths, fail) {
	const url = urlOf(css.borderImageSource);
	if (!url) return fail("border-image needs a picture file");
	const sizes = (text) => sides(text).map((word, i) => (word.endsWith("px") ? px(word) : Number(word) * widths[i]));
	const width = sizes(css.borderImageWidth), outset = sizes(css.borderImageOutset);
	if (width.some((value) => !Number.isFinite(value) || Math.abs(value * 2 - Math.round(value * 2)) > 0.01)) return fail(`border-image-width ${css.borderImageWidth}. Use px, whole or half`);
	if (!width.some(Boolean)) return fail("border-image-width is 0");
	const repeat = new Set(css.borderImageRepeat.split(" "));
	if (repeat.size > 1 || !["stretch", "round"].includes([...repeat][0])) return fail(`border-image-repeat ${css.borderImageRepeat}. Use stretch or round`);
	return { art: { kind: "frame", url, slice: css.borderImageSlice, width }, width, outset, center: css.borderImageSlice.includes("fill"), tiled: repeat.has("round") };
}

// 띠가 여러 개인 부품. 모양과 상관없이 되풀이되는 구간만 늘어난다. 만드는 쪽 = gdx ui parts, 그리는 쪽 = ui/patch.js 와 엔진.
function parsePatch(source, { columns, rows, density }, fail) {
	const url = urlOf(source);
	if (!url) return fail("--patch-density needs border-image-source with a picture file");
	const bands = (text) => (text === "none" ? "" : text).split(/\s+/).filter(Boolean).map(Number);
	const [across, down] = [bands(columns), bands(rows)];
	for (const list of [across, down]) if (list.length % 2 || list.some((value, i) => !Number.isFinite(value) || value < 0 || i && value < list[i - 1])) return fail("--patch-columns and --patch-rows need pairs of numbers in rising order");
	if (!(Number(density) > 0)) return fail("--patch-density needs a number");
	return { art: { kind: "patch", url }, columns: across, rows: down, density: Number(density), outset: [0, 0, 0, 0], center: true, tiled: true };
}

// ::before, ::after = 상자에 얹는 장식 그림. 크기는 고정이고 자리만 상자를 따라간다.
function parsePictures(css, widths, fail) {
	if (css.display === "none" || css.backgroundImage === "none" && css.content === '""' && parseColor(css.backgroundColor)?.[3] === 0) return [];
	const plain = css.content === '""' && css.position === "absolute" && parseColor(css.backgroundColor)?.[3] === 0 && css.borderImageSource === "none" && css.boxShadow === "none"
		&& css.opacity === "1" && css.transform === "none" && css.filter === "none" && SIDES.every((side) => css[`border${side}Width`] === "0px" || !css[`border${side}Width`]);
	if (!plain) return fail("is only for pictures: content: \"\", position: absolute, inset in px, background pictures. Use an element for the rest") ?? [];
	const outset = SIDES.map((side, i) => -(px(css[side.toLowerCase()]) + widths[i]));
	const at = (name, i) => splitTop(css[name])[i % splitTop(css[name]).length];
	return splitTop(css.backgroundImage).map((text, i) => {
		const url = urlOf(text), size = at("backgroundSize", i).split(" ").map(px), spot = splitTop(at("backgroundPosition", i), " ").map((word) => {
			const [, part = 0, sign = "+", add = 0] = /^(?:calc\()?(?:(-?[\d.]+)%)?(?: ([+-]) )?(?:(-?[\d.]+)px)?\)?$/.exec(word) ?? [null, NaN];
			return [round(Number(part) / 100), Number(add) * (sign === "-" ? -1 : 1)];
		});
		if (!url) return fail(`${text.slice(0, 40)}. Only picture files`);
		if (at("backgroundRepeat", i) !== "no-repeat") return fail("background-repeat. Use no-repeat");
		if (size.length !== 2 || !size.every((value) => value > 0)) return fail("background-size. Give width and height in px");
		if (spot.length !== 2 || spot.flat().some(Number.isNaN)) return fail(`background-position ${at("backgroundPosition", i)}. Use percent, px or calc(percent + px)`);
		return { art: { kind: "picture", url, size }, size, outset, anchor: spot.map(([part]) => part), offset: spot.map(([, add]) => add) };
	}).filter(Boolean).reverse();
}

const noSurface = () => ({ fills: [], shadows: [], width: [0, 0, 0, 0], radius: [0, 0, 0, 0], border: null, frame: null, pictures: [] });

export function parseSurface(css, rect, fail) {
	const out = noSurface();
	const background = parseColor(css.backgroundColor);
	if (!background) return fail(`color ${css.backgroundColor}`);
	if (background[3] > 0) out.fills.push({ type: "color", color: background });

	const widths = SIDES.map((side) => (css[`border${side}Style`] === "none" ? 0 : px(css[`border${side}Width`])));
	const drawn = SIDES.filter((_, i) => widths[i] > 0);
	if (drawn.some((side) => css[`border${side}Style`] !== "solid")) fail("border style. Only solid");
	const colors = new Set(drawn.map((side) => css[`border${side}Color`]));
	if (colors.size > 1) fail("border colors differ by side. Use an inset box-shadow for the bright and dark edges");
	out.width = widths;
	if (drawn.length) {
		const color = parseColor([...colors][0]);
		if (!color) fail(`color ${[...colors][0]}`);
		else if (color[3] > 0) out.border = { type: "color", color };
	}

	if (css.backgroundImage !== "none") {
		if (splitTop(css.backgroundSize).some((size) => size !== "auto")) fail("background-size");
		const clips = splitTop(css.backgroundClip), origins = splitTop(css.backgroundOrigin);
		const layers = splitTop(css.backgroundImage).map((text, i) => [text, clips[i % clips.length], origins[i % origins.length]]);
		layers.reverse().forEach(([text, clip, origin]) => {
			const fill = parseGradient(text, fail);
			if (!fill) return;
			// 투명한 테두리 뒤에 border-box 로 깐 그라데이션 = 그라데이션 테두리.
			if (clip === "border-box" && origin === "border-box" && drawn.length && !out.border) out.border = fill;
			else out.fills.push(fill);
		});
	}
	if (css.patch) {
		if (drawn.length) fail("a border next to --patch-density. The part is the border, use padding");
		out.frame = parsePatch(css.borderImageSource, JSON.parse(css.patch), fail);
	} else if (css.borderImageSource !== "none") {
		out.frame = parseFrame(css, widths, fail);
		out.border = null;
	}
	out.pictures = ["::before", "::after"].flatMap((name) => (css[name] ? parsePictures(JSON.parse(css[name]), widths, (message) => fail(`${name} ${message}`)) : []));

	out.radius = ["TopLeft", "TopRight", "BottomRight", "BottomLeft"].map((corner) => {
		const text = css[`border${corner}Radius`];
		if (text === "50%" && Math.abs(rect[2] - rect[3]) < 0.5) return 9999;
		const value = px(text);
		return Number.isFinite(value) ? value : fail(`border-radius ${text}`) ?? 0;
	});

	if (css.boxShadow !== "none") {
		for (const text of splitTop(css.boxShadow).reverse()) {
			const parts = splitTop(text, " ");
			const color = parseColor(parts[0]);
			if (!color) { fail(`shadow color ${parts[0]}`); continue; }
			const [x, y, blur, spread] = parts.slice(1, 5).map(px);
			if (color[3] > 0) out.shadows.push({ color, offset: [x, y], blur, spread, inset: parts.at(-1) === "inset" });
		}
	}
	return out;
}

const isBare = (surface) => !surface.fills.length && !surface.shadows.length && !surface.border && !surface.frame && !surface.pictures.length && surface.width.every((width) => !width);

// options: project, fonts = {글꼴 이름: res 경로}. 돌려주는 것 = {root, motions, problems, keys}
export function translate(nodes, motions, states, { project, fonts }) {
	const problems = [];
	const used = new Set();
	const names = new Set();
	const label = (node) => (node.id ? `#${node.id}` : `<${node.tag}${node.classes ? ` class="${node.classes}"` : ""}>`);
	const failer = (node) => (message) => { problems.push(`${label(node)}: ${message}`); return null; };

	const nameOf = (node, base) => {
		const plain = (node.id || node.classes.split(" ")[0] || base).replace(/(^|[-_. ]+)(\w)/g, (_, __, char) => char.toUpperCase()).replace(/\W/g, "") || base;
		let name = plain;
		for (let i = 2; names.has(name); i++) name = `${plain}${i}`;
		names.add(name);
		return name;
	};

	function check(node) {
		const fail = failer(node);
		const { live, plain } = node;
		if (node.mixed) fail("text next to elements. Put the text in its own <span>");
		if (["svg", "canvas", "video", "iframe", "input", "select", "textarea", "table"].includes(node.tag)) fail("this element cannot be imported yet");
		for (const [name, normal] of Object.entries({ filter: "none", backdropFilter: "none", clipPath: "none", maskImage: "none", mixBlendMode: "normal",
			cssFloat: "none", textTransform: "none", textDecorationLine: "none", writingMode: "horizontal-tb", translate: "none", rotate: "none", scale: "none",
			aspectRatio: "auto", order: "0", visibility: "visible" })) {
			if (live[name] !== undefined && live[name] !== normal) fail(`${name.replace(/[A-Z]/g, (char) => `-${char.toLowerCase()}`)}: ${live[name]}`);
		}
		if (!["static", "relative", "absolute"].includes(live.position)) fail(`position: ${live.position}`);
		if (live.position === "relative" && ["left", "top", "right", "bottom"].some((side) => plain[side] !== "auto")) fail("moved with position: relative");
		if (live.gridColumnEnd !== "auto" || live.gridRowEnd !== "auto") fail("grid span");
		for (const side of SIDES) {
			const margin = plain[`margin${side}`];
			if (margin !== "auto" && px(margin) !== 0) fail(`margin-${side.toLowerCase()}. Use gap or padding`);
		}
	}

	const flowOf = (node) => node.children.map((key) => nodes[key]).filter((child) => child.live.display !== "none" && child.live.position !== "absolute");
	const fixed = (node, axis) => px(node.plain[axis === "x" ? "width" : "height"]);
	const axisOf = (node) => (node.live.display.includes("flex") && node.live.flexDirection.startsWith("row") ? "x" : "y");

	// 부모의 배치 규칙 → 고도의 크기 규칙과 최소 크기.
	function place(node, parent, props) {
		const fail = failer(node);
		const { plain, live } = node;
		const min = [0, 0], max = [-1, -1], flags = [FILL, FILL];
		["x", "y"].forEach((axis, i) => {
			const size = plain[i ? "height" : "width"], least = plain[i ? "minHeight" : "minWidth"], most = plain[i ? "maxHeight" : "maxWidth"];
			if (Number.isFinite(px(size))) min[i] = px(size);
			else if (size !== "auto" && size !== "100%") fail(`${i ? "height" : "width"}: ${size}. Use flex, a grid or 100%`);
			if (Number.isFinite(px(least))) min[i] = Math.max(min[i], px(least));
			else if (!["auto", "0%"].includes(least)) fail(`min size ${least}`);
			if (Number.isFinite(px(most))) max[i] = px(most);
			else if (!["none", "100%"].includes(most)) fail(`max size ${most}`);
		});
		if (live.boxSizing !== "border-box" && ["Left", "Top"].some((side) => px(live[`padding${side}`]) > 0) && (min[0] || min[1])) fail("sizes need box-sizing: border-box");

		if (parent) {
			const display = parent.live.display;
			const grid = display.includes("grid");
			const main = axisOf(parent), at = main === "x" ? 0 : 1;
			if (!grid && display.includes("flex")) {
				const grow = Number(live.flexGrow);
				if (grow > 0) {
					flags[at] = FILL | EXPAND;
					if (grow !== 1) props.size_flags_stretch_ratio = grow;
					const growing = flowOf(parent).filter((child) => Number(child.live.flexGrow) > 0);
					if (growing.length > 1 && !["0%", "0px"].includes(plain.flexBasis)) fail("several growing elements need flex: 1, not flex-grow alone");
				} else if (plain[at ? "height" : "width"] === "100%") flags[at] = FILL | EXPAND;
				if (plain.flexBasis !== "auto" && Number.isFinite(px(plain.flexBasis)) && !(grow > 0)) min[at] = Math.max(min[at], px(plain.flexBasis));
			}
			const cross = grid ? 1 : 1 - at;
			const align = live.alignSelf === "auto" ? parent.live.alignItems : live.alignSelf;
			const own = Number.isFinite(px(plain[cross ? "height" : "width"]));
			const wanted = plain[cross ? "height" : "width"] === "100%" ? FILL : { normal: own ? BEGIN : FILL, stretch: own ? BEGIN : FILL, start: BEGIN, center: CENTER, end: END }[sideOf(align)];
			if (wanted === undefined) fail(`align ${align}`);
			else if (grid) flags[1] = wanted;
			else flags[cross] = display.includes("flex") ? wanted : own ? BEGIN : FILL;
			if (grid) flags[0] = Number.isFinite(px(plain.width)) ? BEGIN : FILL;
		}
		if (min[0] || min[1]) props.custom_minimum_size = min;
		if (max[0] >= 0 || max[1] >= 0) props.custom_maximum_size = max;
		props.size_flags_horizontal = flags[0];
		props.size_flags_vertical = flags[1];
	}

	// 떠 있는 요소: 부모의 안쪽 여백까지 포함한 상자를 기준으로 가장자리에 붙인다.
	function float(node, parent, props) {
		const fail = failer(node);
		const { plain, live } = node;
		const move = parseTransform(live.transform);
		["x", "y"].forEach((axis, i) => {
			const [near, far] = i ? ["top", "bottom"] : ["left", "right"];
			const [padNear, padFar] = i ? ["Top", "Bottom"] : ["Left", "Right"];
			const before = px(parent.live[`padding${padNear}`]), after = px(parent.live[`padding${padFar}`]);
			const size = fixed(node, axis), sizeText = plain[i ? "height" : "width"];
			const spot = (text) => (text.endsWith("%") ? [parseFloat(text) / 100, 0] : [0, px(text)]);
			const offset = (part, add) => part * (before + after) - before + add;
			let from, to, grow = 1;
			if (plain[near] !== "auto") {
				const [part, add] = spot(plain[near]);
				from = to = [part, offset(part, add)];
				if (plain[far] !== "auto" && !Number.isFinite(size)) {
					const [farPart, farAdd] = spot(plain[far]);
					to = [1 - farPart, offset(1 - farPart, -farAdd)];
				} else {
					const whole = /^(?:100%|calc\(100% - ([\d.]+)px\))$/.exec(sizeText);
					if (whole) to = [part + 1, offset(part + 1, add - Number(whole[1] ?? 0))];
					else if (sizeText !== "auto" && !Number.isFinite(size)) fail(`${i ? "height" : "width"}: ${sizeText}`);
				}
			} else if (plain[far] !== "auto") {
				const [part, add] = spot(plain[far]);
				from = to = [1 - part, offset(1 - part, -add)];
				grow = 0;
			} else {
				fail(`floating element needs ${near} or ${far}`);
				return;
			}
			const span = node.rect[2 + i];
			// translate(-50%) = 그 점을 가운데로 삼는다.
			if (move && span && Math.abs(move[axis] + span / 2) < 0.6) {
				grow = 2;
				node.shift = [...(node.shift ?? [0, 0])];
				node.shift[i] = -span / 2;
			}
			const [start, end] = i ? ["top", "bottom"] : ["left", "right"];
			props[`anchor_${start}`] = round(from[0]);
			props[`anchor_${end}`] = round(to[0]);
			props[`offset_${start}`] = round(from[1]);
			props[`offset_${end}`] = round(to[1]);
			props[i ? "grow_vertical" : "grow_horizontal"] = grow;
		});
		const min = [fixed(node, "x"), fixed(node, "y")].map((value) => (Number.isFinite(value) ? value : 0));
		if (min[0] || min[1]) props.custom_minimum_size = min;
	}

	function textStyle(node, parent, out) {
		const fail = failer(node);
		const { live } = node;
		const family = splitTop(live.fontFamily)[0].replace(/["']/g, "");
		if (fonts[family]) {
			out.font = fonts[family];
			used.add(family);
		} else fail(`font "${family}" has no <meta name="gdx-font" content="${family}=res://...">`);
		out.fontSize = Math.round(px(live.fontSize));
		if (Math.abs(out.fontSize - px(live.fontSize)) > 0.01) fail(`font-size ${live.fontSize}. Whole pixels only`);
		out.lineHeight = live.lineHeight === "normal" ? node.line : px(live.lineHeight);
		if (live.letterSpacing !== "normal" && px(live.letterSpacing)) out.letterSpacing = px(live.letterSpacing);
		const color = parseColor(live.color);
		if (color) out.colors.font_color = color;
		else fail(`color ${live.color}`);
		if (live.textShadow !== "none") {
			const shadows = splitTop(live.textShadow);
			const [shade, x, y, blur] = splitTop(shadows[0], " ");
			if (shadows.length > 1 || px(blur) > 0) fail("text-shadow. One shadow without blur");
			else {
				out.colors.font_shadow_color = parseColor(shade);
				out.constants.shadow_offset_x = Math.round(px(x));
				out.constants.shadow_offset_y = Math.round(px(y));
			}
		}
		if (px(live.webkitTextStrokeWidth) > 0) {
			out.colors.font_outline_color = parseColor(live.webkitTextStrokeColor);
			out.constants.outline_size = Math.round(px(live.webkitTextStrokeWidth));
		}
		const flex = live.display.includes("flex");
		const align = flex && axisOf(node) === "x" ? live.justifyContent : live.textAlign;
		out.align = { center: 1, right: 2, end: 2 }[sideOf(align)] ?? 0;
		out.valign = flex ? { center: 1, end: 2 }[sideOf(axisOf(node) === "x" ? live.alignItems : live.justifyContent)] ?? 0 : 0;
	}

	function textNode(node, parent, props, surface) {
		const out = { type: "Label", name: nameOf(node, "Text"), key: node.key, text: node.text, colors: {}, constants: {}, props };
		textStyle(node, parent, out);
		props.text = node.text;
		props.horizontal_alignment = out.align;
		props.vertical_alignment = out.valign;
		const { live, plain } = node;
		const row = parent && axisOf(parent) === "x" && parent.live.display.includes("flex");
		const align = live.alignSelf === "auto" ? parent?.live.alignItems : live.alignSelf;
		const given = live.position !== "absolute" && (row ? Number(live.flexGrow) > 0 : ["normal", "stretch"].includes(align)) || plain.width !== "auto"
			|| (plain.left !== "auto" && plain.right !== "auto" && live.position === "absolute");
		if (live.textOverflow === "ellipsis" && live.overflowX !== "visible") {
			props.text_overrun_behavior = 3;
			props.clip_text = true;
		} else if (live.textWrapMode !== "nowrap" && given) props.autowrap_mode = 3;
		out.styles = { normal: { ...surface, margin: margins(node, surface) } };
		return out;
	}

	const margins = (node, surface) => SIDES.map((side, i) => px(node.live[`padding${side}`]) + surface.width[i]);

	// 한 축만 스크롤로 적어도 브라우저는 두 축을 auto 로 알린다. 내용이 늘어나는 축만 스크롤한다.
	const scrollOf = (node) => [node.live.overflowX, node.live.overflowY].map((value, i) => value === "scroll" || value === "auto" && axisOf(node) === (i ? "y" : "x"));
	const insideScroll = (node) => {
		const holder = nodes.find((item) => item.children.includes(node.key));
		return Boolean(holder) && (scrollOf(holder).some(Boolean) || insideScroll(holder));
	};

	// 줄, 격자, 겹침. 표면이 있으면 바깥에 판을 하나 둔다.
	function boxNode(node, parent, props, surface, { bare = false } = {}) {
		const fail = failer(node);
		const { live, plain } = node;
		const flow = flowOf(node);
		const floating = node.children.map((key) => nodes[key]).filter((child) => child.live.display !== "none" && child.live.position === "absolute");
		const name = nameOf(node, "Box");
		const margin = margins(node, bare ? { width: surface.width } : surface);
		const scroll = scrollOf(node);
		const needsPanel = bare || !isBare(surface) || margin.some(Boolean) || floating.length > 0 || scroll[0] || scroll[1] || !parent || !flow.length;

		let box = null;
		if (flow.length) {
			const gaps = [live.columnGap, live.rowGap].map((gap) => Math.round(px(gap) || 0));
			const constants = {};
			let type;
			if (live.display.includes("grid")) {
				type = "GridContainer";
				const columns = expandTracks(plain.gridTemplateColumns);
				if (!columns) fail(`grid-template-columns: ${plain.gridTemplateColumns}. Use a fixed number of columns`);
				if (plain.gridTemplateRows !== "none") fail("grid-template-rows");
				if (new Set((columns ?? []).filter((track) => track.fr).map((track) => track.fr)).size > 1) fail("grid columns with different fr. Use flex");
				box = { columns: columns ?? [{}] };
				constants.h_separation = gaps[0];
				constants.v_separation = gaps[1];
			} else {
				const row = live.display.includes("flex") && axisOf(node) === "x";
				if (live.display.includes("flex") && live.flexDirection.endsWith("reverse")) fail("reversed flex-direction");
				if (!live.display.includes("flex") && !["block", "flow-root", "inline-block"].includes(live.display)) fail(`display: ${live.display}`);
				if (live.flexWrap !== "nowrap" && live.display.includes("flex")) {
					type = row ? "HFlowContainer" : "VFlowContainer";
					constants.h_separation = gaps[0];
					constants.v_separation = gaps[1];
				} else {
					type = row ? "HBoxContainer" : "VBoxContainer";
					constants.separation = live.display.includes("flex") ? gaps[row ? 0 : 1] : 0;
				}
			}
			const columns = box?.columns;
			box = { type, name: needsPanel ? nameOf(node, `${name}Content`) : name, constants, colors: {}, props: { mouse_filter: IGNORE }, children: [] };
			if (columns) box.props.columns = columns.length;
			const between = live.justifyContent === "space-between" && !flow.some((child) => Number(child.live.flexGrow) > 0); // 늘어나는 요소가 빈자리를 다 쓴다.
			const alignment = { normal: 0, start: 0, left: 0, center: 1, end: 2, right: 2, "space-between": 0 }[sideOf(live.justifyContent)];
			if (alignment === undefined) fail(`justify-content: ${live.justifyContent}`);
			else if (alignment && type !== "GridContainer") box.props.alignment = alignment;
			flow.forEach((child, i) => {
				const built = build(child, node);
				const vertical = axisOf(node) === "y";
				const auto = SIDES.filter((side) => child.plain[`margin${side}`] === "auto");
				const spacer = () => ({ type: "Control", name: nameOf({ id: "", classes: "" }, "Space"), colors: {}, constants: {},
					props: { mouse_filter: IGNORE, [vertical ? "size_flags_vertical" : "size_flags_horizontal"]: FILL | EXPAND } });
				if (between && i || auto.includes(vertical ? "Top" : "Left")) box.children.push(spacer());
				if (columns) {
					const track = columns[i % columns.length];
					if (track.fr) built.props.size_flags_horizontal |= EXPAND;
					else if (track.px) built.props.custom_minimum_size = [Math.max(track.px, built.props.custom_minimum_size?.[0] ?? 0), built.props.custom_minimum_size?.[1] ?? 0];
				}
				box.children.push(built);
				if (auto.includes(vertical ? "Bottom" : "Right")) box.children.push(spacer());
			});
		}
		if (["hidden", "clip"].includes(live.overflowX) || ["hidden", "clip"].includes(live.overflowY)) props.clip_contents = true;
		props.mouse_filter ??= IGNORE;
		if (!needsPanel) {
			Object.assign(box.props, props);
			box.key = node.key;
			return box;
		}
		const out = { type: "PanelContainer", name, key: node.key, props, colors: {}, constants: {}, children: [],
			styles: { panel: { ...(bare ? noSurface() : surface), margin } } };
		const over = floating.filter((child) => Number(child.live.zIndex) >= 0 || child.live.zIndex === "auto");
		const under = floating.filter((child) => !over.includes(child));
		const layer = (list, suffix) => list.length && out.children.push({ type: "Control", name: `${name}${suffix}`, colors: {}, constants: {},
			props: { mouse_filter: IGNORE }, children: list.map((child) => build(child, node)) });
		layer(under, "Under");
		if (box && (scroll[0] || scroll[1])) {
			box.props.size_flags_horizontal = box.props.size_flags_vertical = FILL | EXPAND; // 내용이 짧아도 칸을 채운다.
			// 안쪽 여백은 내용과 함께 움직인다. 판에는 테두리만 남긴다.
			if (floating.length) fail("floating element directly inside a scrolling one. Put it in the content");
			out.styles.panel.margin = bare ? [0, 0, 0, 0] : surface.width;
			box = { type: "PanelContainer", name: `${name}Pad`, colors: {}, constants: {}, children: [box],
				styles: { panel: { ...noSurface(), margin: margins(node, { width: [0, 0, 0, 0] }) } },
				props: { mouse_filter: IGNORE, size_flags_horizontal: FILL | EXPAND, size_flags_vertical: FILL | EXPAND } };
			box = { type: "ScrollContainer", name: `${name}Scroll`, colors: {}, constants: {}, children: [box],
				props: { horizontal_scroll_mode: scroll[0] ? 3 : 0, vertical_scroll_mode: scroll[1] ? 3 : 0, scroll_deadzone: DEADZONE } };
		}
		if (box) out.children.push(box);
		layer(over, "Over");
		return out;
	}

	function imageNode(node, parent, props) {
		const fail = failer(node);
		const file = node.src.startsWith("file:") ? fileURLToPath(node.src) : "";
		props.texture = file && existsSync(file) ? resPath(project, file) : null;
		if (!props.texture) fail(`picture ${node.src.slice(0, 80)} is not a file of the project`);
		// 엔진이 가져오지 않는 폴더의 그림은 부품. 테두리처럼 화면 크기로 구워 시안 옆에 둔다.
		const art = props.texture && isIgnored(project, file) ? { kind: "picture", url: node.src, size: node.rect.slice(2), fit: node.live.objectFit } : undefined;
		props.expand_mode = 1;
		props.stretch_mode = { fill: 0, contain: 5, cover: 6 }[node.live.objectFit] ?? fail(`object-fit: ${node.live.objectFit}`);
		props.texture_filter = node.live.imageRendering === "pixelated" ? 1 : 2;
		props.mouse_filter = IGNORE;
		if (!Number.isFinite(fixed(node, "x")) && !Number.isFinite(fixed(node, "y")) && node.live.position !== "absolute" && !(Number(node.live.flexGrow) > 0)) {
			fail("picture needs a width and a height");
		}
		return { type: "TextureRect", name: nameOf(node, "Picture"), key: node.key, props, art, colors: {}, constants: {} };
	}

	function buttonNode(node, parent, props, surface) {
		const fail = failer(node);
		const state = states[node.key];
		const look = (name) => parseSurface(state[name].surface, node.rect, fail);
		const looks = { normal: surface, hover: look("hover"), pressed: look("active"), disabled: look("disabled") };
		if (Object.values(looks).some((item) => !item)) return fail("button states");
		// 스크롤 안의 버튼을 잡고 밀어도 목록이 움직여야 한다. 밀기 시작하면 엔진이 누름을 취소한다.
		const button = { type: "Button", key: node.key, colors: {}, constants: {}, props: { mouse_filter: insideScroll(node) ? PASS : STOP }, styles: {} };
		const margin = margins(node, surface);
		for (const [name, item] of Object.entries(looks)) button.styles[name] = { ...item, margin };
		button.styles.hover_pressed = button.styles.pressed;
		button.emptyFocus = true;
		if (node.disabled) button.props.disabled = true;
		let outer = button;
		if (node.text) {
			button.name = nameOf(node, "Button");
			textStyle(node, parent, button);
			button.props.text = node.text;
			button.props.alignment = { center: 1, right: 2 }[node.live.textAlign] ?? 0;
			for (const [name, css] of [["hover", "hover"], ["pressed", "active"], ["hover_pressed", "active"], ["disabled", "disabled"]]) {
				button.colors[`font_${name}_color`] = parseColor(state[css].color);
			}
			button.colors.font_focus_color = button.colors.font_color;
			Object.assign(button.props, props);
		} else {
			// 고도의 버튼은 자식을 배치하지 않는다. 판 하나에 버튼과 내용을 겹친다.
			outer = boxNode(node, parent, props, surface, { bare: true });
			const content = { ...outer, name: `${outer.name}Content`, key: undefined, props: { mouse_filter: IGNORE } };
			button.name = `${outer.name}Button`;
			button.key = undefined;
			outer = { type: "PanelContainer", name: outer.name, key: node.key, props: { ...props, mouse_filter: IGNORE }, colors: {}, constants: {},
				styles: { panel: null }, children: [button, content] };
		}
		button.id = node.id;
		const base = parseTransform(node.motion.transform), pressed = parseTransform(state.active.motion.transform);
		if (!base || !pressed) fail("transform of the pressed state");
		else {
			const time = (css) => {
				const at = Math.max(splitTop(css.transitionProperty).findIndex((name) => ["transform", "all"].includes(name)), 0);
				const list = (name) => splitTop(css[name]);
				return { duration: parseFloat(list("transitionDuration")[at % list("transitionDuration").length]), easing: parseEasing(list("transitionTimingFunction")[at % list("transitionTimingFunction").length]) };
			};
			const changed = ["x", "y", "sx", "sy", "rot"].some((name) => Math.abs(base[name] - pressed[name]) > 1e-3);
			if (changed) outer.press = { from: base, to: pressed, down: time(state.active.motion), up: time(node.motion), button: button.name };
		}
		return outer;
	}

	function build(node, parent) {
		check(node);
		const props = {};
		const surface = parseSurface(node.surface, node.rect, failer(node)) ?? noSurface();
		if (!parent) Object.assign(props, { anchor_right: 1, anchor_bottom: 1, grow_horizontal: 2, grow_vertical: 2 });
		else if (node.live.position === "absolute") float(node, parent, props);
		else place(node, parent, props);
		const out = node.tag === "img" ? imageNode(node, parent, props)
			: node.tag === "button" ? buttonNode(node, parent, props, surface)
				: node.text ? textNode(node, parent, props, surface)
					: boxNode(node, parent, props, surface);
		if (!out) return { type: "Control", name: "Failed", props, colors: {}, constants: {} };
		if (node.id) out.id ??= node.id;
		if (node.data.theme) (node.tag === "button" && out.type !== "Button" ? out.children[0] : out).themeTypes = node.data.theme.split(/\s+/);
		if (Number(node.live.opacity) !== 1) out.props.modulate = [1, 1, 1, Number(node.live.opacity)];
		if (node.live.transform !== "none" && !node.shift) {
			const move = parseTransform(node.live.transform);
			if (!move) failer(node)("transform. Only move, turn and scale, in this order");
			else out.transform = move;
		}
		out.pivot = node.live.transformOrigin.split(" ").slice(0, 2).map((value, i) => (node.rect[2 + i] ? round(px(value) / node.rect[2 + i]) : 0.5));
		node.built = out;
		return out;
	}

	const root = build(nodes[0], null);
	return { root, motions: translateMotions(nodes, motions, problems, label), problems, families: [...used] };
}

function expandTracks(text) {
	if (/auto-fi(ll|t)/.test(text)) return null;
	const flat = text.replace(/repeat\((\d+),\s*((?:[^()]|\([^()]*\))+)\)/g, (_, count, body) => Array(Number(count)).fill(body.trim()).join(" "));
	const tracks = splitTop(flat, " ").map((track) => {
		const fr = /^(?:minmax\(0(?:px)?,\s*)?([\d.]+)fr\)?$/.exec(track);
		return fr ? { fr: Number(fr[1]) } : Number.isFinite(px(track)) ? { px: px(track) } : track === "auto" ? {} : null;
	});
	return tracks.length && tracks.every(Boolean) ? tracks : null;
}

// 여러 요소의 등장은 애니메이션 하나로 모으고, 반복은 요소마다 하나씩 둔다.
function translateMotions(nodes, motions, problems, label) {
	const enter = { length: 0, tracks: [] };
	const loops = [];
	for (const motion of motions) {
		const node = nodes[motion.key];
		const fail = (message) => problems.push(`${label(node)}: animation ${motion.name}: ${message}`);
		if (motion.pseudo) { fail(`on ${motion.pseudo}`); continue; }
		const loop = motion.iterations === "infinite";
		if (!loop && motion.iterations !== 1) { fail("animation-iteration-count. Use 1 or infinite"); continue; }
		if (!["normal", ...(loop ? ["alternate"] : [])].includes(motion.direction)) { fail(`animation-direction: ${motion.direction}`); continue; }
		const channels = {};
		const frames = motion.direction === "alternate" ? 2 : 1;
		const start = loop ? 0 : motion.delay / 1000;
		const length = motion.duration / 1000;
		let bad = false;
		motion.keyframes.forEach((frame) => {
			const easing = parseEasing(frame.easing);
			if (!easing) { fail(`easing ${frame.easing}`); bad = true; return; }
			const values = {};
			for (const [name, value] of Object.entries(frame.props)) {
				if (name === "opacity") values.alpha = Number(value);
				else if (name === "transform") {
					const move = parseTransform(value);
					if (!move) { fail(`transform ${value}`); bad = true; } else Object.assign(values, move);
				} else { fail(`${name} cannot move. Use transform and opacity`); bad = true; }
			}
			for (const [name, value] of Object.entries(values)) (channels[name] ??= []).push({ at: start + frame.offset * length, value, easing });
		});
		if (bad) continue;
		const tracks = Object.entries(channels).filter(([, keys]) => keys.some((key) => Math.abs(key.value - keys[0].value) > 1e-6 || keys.length === 1)).map(([channel, keys]) => {
			if (frames === 2) keys = [...keys, ...mirror(keys, length)];
			if (keys[0].at > 0) keys = [{ ...keys[0], at: 0, easing: { bezier: [0, 0, 1, 1] } }, ...keys];
			return { key: motion.key, channel, keys };
		});
		if (loop) loops.push({ name: motion.name, length: length * frames, tracks });
		else {
			enter.length = Math.max(enter.length, start + length);
			enter.tracks.push(...tracks);
		}
	}
	return { enter: enter.tracks.length ? enter : null, loops };
}

// 되돌아오는 구간: 곡선을 뒤집어 같은 길로 돌아온다.
function mirror(keys, length) {
	const back = keys.slice(0, -1).reverse();
	// 키의 곡선은 다음 키까지의 구간. 앞 구간의 곡선이 돌아올 때는 뒤 키의 것이 된다.
	keys.at(-1).easing = flip(back[0].easing);
	return back.map((key, i) => ({ at: 2 * length - key.at, value: key.value, easing: flip((back[i + 1] ?? key).easing) }));
}

function flip(easing) {
	if (easing.bezier) {
		const [x1, y1, x2, y2] = easing.bezier;
		return { bezier: [1 - x2, 1 - y2, 1 - x1, 1 - y1].map(round) };
	}
	return { points: easing.points.map(([at, value]) => [1 - at, 1 - value]).reverse() };
}
