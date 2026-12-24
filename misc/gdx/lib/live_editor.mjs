import { randomUUID } from "node:crypto";
import { readFileSync, realpathSync, writeFileSync, renameSync, unlinkSync, statSync } from "node:fs";
import { join, relative, isAbsolute } from "node:path";

const allowed =
	/^(width|height|font_size|margin_(left|right|top|bottom)|([hv]_)?separation|(horizontal_|vertical_)?alignment)$/;
function requireEdit(ok, msg) {
	if (!ok) throw Error(msg);
}

// Only plain, directly owned Control blocks have an unambiguous text source.
function source(project, node) {
	if (!node.sourceNode || !/^res:\/\/[^:]+\.tscn$/.test(node.scene)) return null;
	const file = realpathSync(join(project, node.scene.slice(6)));
	const rel = relative(realpathSync(project), file);
	if (isAbsolute(rel) || rel.startsWith("..") || !file.endsWith(".tscn")) return null;
	const text = readFileSync(file, "utf8");
	const blocks = [...text.matchAll(/^\[node [^\r\n]+\]$/gm)].filter(([header]) => {
		const attr = (k) => header.match(new RegExp(" " + k + '="([^"]+)"'))?.[1];
		const parent = attr("parent"),
			name = attr("name");
		return (
			attr("type") === node.class &&
			(parent === undefined ? "." : parent === "." ? name : parent + "/" + name) === node.sourceNode
		);
	});
	if (blocks.length !== 1) return null;
	return { file, text, index: blocks[0].index + blocks[0][0].length };
}

function patch(src, edit) {
	const newline = src.text.includes("\r\n") ? "\r\n" : "\n";
	const start = src.index + newline.length;
	const tail = src.text.slice(start);
	const block = tail.split(/^\[/m)[0];
	let next = block;
	const changes = [];
	const props = new Map();
	for (const [key, value] of edit) {
		if (key === "width" || key === "height") {
			// Retain the other axis from the file, even if game code resized it at runtime.
			const old = block.match(/^custom_minimum_size\s*=\s*Vector2\(([^,]+),\s*([^)]+)\)/m);
			const width = edit.get("width") ?? old?.[1] ?? 0;
			const height = edit.get("height") ?? old?.[2] ?? 0;
			props.set("custom_minimum_size", "Vector2(" + width + ", " + height + ")");
		} else
			props.set(
				key === "font_size"
					? "theme_override_font_sizes/font_size"
					: key.endsWith("alignment")
						? key
						: "theme_override_constants/" + key,
				String(value),
			);
	}
	for (const [key, value] of props) {
		const lines = next.split(newline);
		const matches = lines.filter(
			(line) => line.trimStart().startsWith(key + " ") || line.trimStart().startsWith(key + "="),
		);
		const old = matches[0];
		if (key === "custom_minimum_size" && old)
			requireEdit(/^custom_minimum_size\s*=\s*Vector2\(/.test(old), "지원하지 않는 최소 크기 형식이에요.");
		requireEdit(
			matches.length <= 1 && (!old || /^\s*[\w/]+\s*=\s*(?:-?\d+|Vector2\([\d., +eE-]+\))\s*$/.test(old)),
			"직접 편집할 수 없는 속성이에요.",
		);
		const line = key + " = " + value;
		if (line === old) continue;
		changes.push({ before: old ?? null, after: line });
		if (old) lines[lines.indexOf(old)] = line;
		else lines.unshift(line);
		next = lines.join(newline);
	}
	return { changes, text: src.text.slice(0, src.index) + newline + next + tail.slice(block.length) };
}

export function liveEditor(project, ask) {
	const sessions = new Map();
	function state(node) {
		return sessions.get(node.instance);
	}
	function describe(node) {
		const s = state(node);
		return { dirty: s ? [...s.edits.keys()] : [], saveable: !!s?.src };
	}
	async function run(node, d) {
		requireEdit(node?.instance && node.editable, "실시간 편집을 지원하는 빌드에서 요소를 선택하세요.");
		const command = (op, params = {}) =>
			ask("component", { target: { path: node.path }, instance: node.instance, op, ...params });
		let current = await command("read");
		let s = state(node);
		if (!s) {
			requireEdit(d.op === "set", "편집할 속성을 선택하세요.");
			s = {
				base: current.editable,
				edits: new Map(),
				src: source(project, current),
				scene: current.scene,
				sourceNode: current.sourceNode,
			};
		}
		requireEdit(current.scene === s.scene && current.sourceNode === s.sourceNode, "원본 노드가 바뀌었어요.");
		for (const [key, value] of s.edits)
			requireEdit(
				current.editable[key] === value && current.editable[key + "_local"] !== false,
				"게임에서 편집값이 바뀌었어요. 트리를 갱신하세요.",
			);
		if (d.op === "set") {
			const { field, value } = d;
			requireEdit(
				typeof field === "string" &&
					allowed.test(field) &&
					Object.hasOwn(s.base, field) &&
					Number.isFinite(value),
				"지원하지 않는 속성 또는 값이에요.",
			);
			current = await command("edit", { field, value });
			requireEdit(
				Math.abs(current.editable[field] - value) <= Math.max(0.00001, Math.abs(value) * 1e-6),
				"게임이 요청한 값을 적용하지 못했어요.",
			);
			s.edits.set(field, current.editable[field]);
			s.token = null;
			sessions.set(node.instance, s);
		} else if (d.op === "undo") {
			for (const field of [...s.edits.keys()].reverse()) {
				current = await command("edit", {
					field,
					value: s.base[field],
					inherit: s.base[field + "_local"] === false,
				});
				s.edits.delete(field);
			}
			sessions.delete(node.instance);
		} else {
			requireEdit(s.src && ["review", "save"].includes(d.op), "원본이 확인되는 씬 노드만 저장할 수 있어요.");
			const now = source(project, current);
			requireEdit(now?.file === s.src.file && now.text === s.src.text, "원본 파일이 변경되어 저장을 중단했어요.");
			const result = patch(now, s.edits);
			if (d.op === "review") {
				s.token = randomUUID();
				return {
					token: s.token,
					changes: result.changes,
					scene: current.scene,
					sourceNode: current.sourceNode,
				};
			}
			requireEdit(s.token && s.token === d.token && d.confirm === true, "변경 내역을 다시 확인하세요.");
			const tmp = now.file + "." + randomUUID() + ".tmp";
			writeFileSync(tmp, result.text, { flag: "wx", mode: statSync(now.file).mode });
			try {
				requireEdit(readFileSync(now.file, "utf8") === now.text, "원본 파일이 변경됐어요.");
				renameSync(tmp, now.file);
			} catch (e) {
				unlinkSync(tmp);
				throw e;
			}
			sessions.delete(node.instance);
		}
		Object.assign(node, current, describe(current));
		return node;
	}
	return { run, describe };
}
