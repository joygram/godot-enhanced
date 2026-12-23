// 그림 생성 도구에 줄 문장. 부품으로 나누기 쉬운 시안이 나오게 하는 규칙이 여기 한 벌만 있다. 그림을 만들거나 보내지는 않는다.
import { existsSync } from "node:fs";
import { resolve } from "node:path";
import { GdxError } from "./session.mjs";

// 테마 한 벌의 부품. 부품판에 그리는 순서이자 이름을 붙이는 순서.
export const KIT = [
	{ name: "window", text: "large window frame" }, { name: "panel", text: "small panel frame" }, { name: "title", text: "wide title plate" },
	{ name: "button", text: "button, normal" }, { name: "button-down", text: "button, pressed" }, { name: "button-off", text: "button, disabled" },
	{ name: "slot", text: "square item slot, empty" }, { name: "slot-on", text: "square item slot, selected" }, { name: "tab-on", text: "tab, active" }, { name: "tab", text: "tab, inactive" },
	{ name: "gauge", text: "long thin gauge frame, empty" }, { name: "line", text: "divider line" }, { name: "ring", text: "round portrait ring" },
];

// 부품이 늘어날 수 있는 조건. 모양은 자유이고, 되풀이되는 구간만 있으면 된다.
const BORDERS = [
	"Seen straight from the front. No perspective, no tilt, no camera blur.",
	"Outlines are free: slanted ends, notches, arches and steps are welcome where they fit the style. The left half mirrors the right half.",
	"Ornaments sit at the corners, at the ends or at the middle of a side. Between them the sides run straight, level and plain, together for at least a third of the length.",
	"Every border is complete.",
	"Nothing lies over a border: no icon, badge, text, plant or hand.",
	"The inside of a frame is one calm dark or light surface, clearly different from the border.",
];

const KINDS = {
	screen: ({ about, width, height }) => [
		`User interface concept of one game screen, flat front view, aspect ratio ${width}:${height}.`,
		`Content: ${about}`,
		"Rules:",
		...BORDERS,
		"Panels do not overlap. Each panel has clear space around it.",
		"Behind the panels the picture is darker, softer and of another color than the borders.",
		"Things of one kind (slots, tabs, buttons) look the same and have the same size. At least one slot is empty.",
		"Text is short, large and level. It never touches a border.",
	],
	parts: ({ about, back }) => [
		"Sheet of separate game user interface parts, flat front view.",
		`Parts, one of each: ${about || KIT.map(({ text }) => text).join("; ")}`,
		"Rules:",
		...BORDERS,
		back === "none" ? "The background is fully transparent. The parts themselves are opaque, their insides too." : `The background is one flat color ${back} without texture, light or gradient. This color appears in no part.`,
		"Parts stand in level rows, in the order of the list, left to right and top to bottom. They never touch: the gap around each part is at least as wide as a corner of its border.",
		"No shadow, glow or reflection on the background.",
		"Everything is empty: no text, no numbers, no icons, no characters, no logo.",
		"All parts share one material, one light from the top left and one level of detail. Every part is drawn large and sharp.",
	],
};

export function conceptPrompt(kind, about = "", { style = "", size = "360x640", back = "none", refs = [] } = {}) {
	const make = KINDS[kind];
	if (!make) throw new GdxError("usage", "ui prompt needs screen or parts");
	if (kind === "screen" && !about) throw new GdxError("usage", "ui prompt screen needs a text: what the screen is for and what it shows");
	const [, width, height] = /^(\d+)x(\d+)$/.exec(size) ?? [];
	if (!width) throw new GdxError("usage", `--size needs WIDTHxHEIGHT, got: ${size}`);
	if (back !== "none" && !/^#[0-9a-f]{6}$/i.test(back)) throw new GdxError("usage", `--back needs none or a color such as #00b140, got: ${back}`);
	const attach = refs.map((ref) => {
		const file = resolve(ref);
		if (!existsSync(file)) throw new GdxError("usage", `picture not found: ${ref}`);
		return file;
	});
	const lines = make({ about, width, height, back });
	if (style) lines.splice(2, 0, `Style: ${style}`);
	if (attach.length) lines.splice(2, 0, `The attached ${attach.length > 1 ? "pictures are" : "picture is"} the reference for material, colors, ornaments and light. Follow ${attach.length > 1 ? "them" : "it"} closely.`);
	return {
		prompt: lines.join("\n"), attach,
		next: kind === "screen"
			? "Show the picture to the user. Then: gdx ui prompt parts --ref PICTURE, or gdx ui part directly when its borders are clean"
			: "Check that every border is empty and complete. Then: gdx ui zoom and gdx ui part for each part",
	};
}
