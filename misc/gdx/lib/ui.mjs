// 시안(HTML) → 고도 씬. 읽기 → 번역 → 조립과 실측 → 대조 → 저장. 설계 = patches/gdx-ui.md.
import { spawn, spawnSync } from "node:child_process";
import { createHash } from "node:crypto";
import { copyFileSync, existsSync, mkdirSync, readFileSync, rmSync, writeFileSync } from "node:fs";
import { basename, dirname, join, resolve } from "node:path";
import { pathToFileURL } from "node:url";
import { ART_SCALE, artOf, bakeArt, compareParts, pictureSize } from "./art.mjs";
import { openPage } from "./browser.mjs";
import { resFile, resPath, sessionsDir, UI } from "./paths.mjs";
import { DATA_HOME, findEngine, GdxError, importProject } from "./session.mjs";
import { translate } from "./translate.mjs";

// 폭이 좁은 전화, 큰 전화, 가로 화면. 좌표를 굳힌 화면은 셋 중 하나에서 반드시 어긋난다.
const SIZES = ["360x640", "412x915", "640x360"];
const SCALE = 2;
const TOLERANCE = 2; // px
const TEXT_TOLERANCE = 3; // 글자 폭은 두 글자 엔진의 반올림이 글자 수만큼 쌓인다.
const TOUCH = 40;
const BLANK = "0".repeat(64);

const parseSize = (text) => {
	const match = /^(\d+)x(\d+)$/.exec(text);
	if (!match) throw new GdxError("usage", `bad size: ${text}. Example: 360x640`);
	return [Number(match[1]), Number(match[2])];
};

// 크기마다 시안을 열어 읽는다. 값이 크기에 따라 달라지면 배치 규칙이 아니라 좌표이므로 알린다.
async function readDesign(file, sizes, work) {
	const page = await openPage(join(work, "browser"));
	try {
		await page.send("Page.enable");
		await page.send("DOM.enable");
		await page.send("CSS.enable");
		await page.send("Emulation.setScrollbarsHidden", { hidden: true });
		const shape = async ([width, height]) => page.send("Emulation.setDeviceMetricsOverride", { width, height, deviceScaleFactor: SCALE, mobile: false });
		await shape(sizes[0]);
		await page.open(pathToFileURL(file).href);
		const broken = await page.evaluate(readFileSync(join(UI, "extract.js"), "utf8"));
		if (broken.length) throw new GdxError("failed", `design: font not loaded: ${broken.join(", ")}`);
		const motions = await page.evaluate("gdxMotions()");
		await page.evaluate("gdxSettle()");
		const fonts = await page.evaluate("gdxFonts()");

		const reads = [];
		for (const size of sizes) {
			await shape(size);
			const nodes = await page.evaluate("gdxRead()");
			const picture = `design-${size.join("x")}.png`;
			const { data } = await page.send("Page.captureScreenshot", { format: "png" });
			writeFileSync(join(work, picture), Buffer.from(data, "base64"));
			reads.push({ size, nodes, picture, title: await page.evaluate("document.title") });
		}

		await shape(sizes[0]);
		await page.evaluate("gdxRead()");
		const states = {};
		const { root } = await page.send("DOM.getDocument");
		for (const { key } of reads[0].nodes.filter((node) => node.tag === "button")) {
			const { nodeId } = await page.send("DOM.querySelector", { nodeId: root.nodeId, selector: `[data-gdx-key="${key}"]` });
			const force = (list) => page.send("CSS.forcePseudoState", { nodeId, forcedPseudoClasses: list });
			states[key] = {};
			for (const [name, list] of [["hover", ["hover"]], ["active", ["hover", "active"]]]) {
				await force(list);
				states[key][name] = await page.evaluate(`gdxState(${key})`);
			}
			await force([]);
			await page.evaluate(`gdxDisable(${key}, true)`);
			states[key].disabled = await page.evaluate(`gdxState(${key})`);
			await page.evaluate(`gdxDisable(${key}, ${reads[0].nodes[key].disabled})`);
		}
		return { reads, motions, states, fonts };
	} finally {
		await page.close();
	}
}

function sizeProblems(reads) {
	const problems = [];
	const [first, ...others] = reads;
	for (const { size, nodes } of others) {
		if (nodes.length !== first.nodes.length) problems.push(`the elements differ at ${size.join("x")}`);
		else nodes.forEach((node, i) => {
			const base = first.nodes[i];
			for (const group of ["plain", "surface", "live"]) {
				for (const [name, value] of Object.entries(node[group])) {
					// transform 과 그 기준점은 요소 크기에서 계산된 px 로 나온다. 비교 대상이 아니다.
					if (i === 0 || ["transform", "transformOrigin"].includes(name) || value === base[group][name]) continue;
					problems.push(`${node.id ? `#${node.id}` : `<${node.tag} class="${node.classes}">`}: ${name} is ${base[group][name]} at ${first.size.join("x")} but ${value} at ${size.join("x")}. Use flex, %, or fixed px`);
				}
			}
		});
	}
	return [...new Set(problems)];
}

const stylesOf = (node) => [...Object.values(node.styles ?? {}), ...(node.children ?? []).flatMap(stylesOf)].filter(Boolean);

// 모양에 쓰인 그림을 모아 화면 크기로 굽는다. 모양에는 번호만 남긴다.
async function prepareArt(project, root, work) {
	const art = {};
	const add = (use) => {
		const item = artOf(use);
		item.path = item.source && existsSync(item.source) ? resPath(project, item.target) : null;
		if (!item.path) throw new GdxError("failed", `picture ${item.url.slice(0, 120)} is not a file of the project`);
		return art[item.id] ??= item;
	};
	for (const style of stylesOf(root)) {
		for (const use of [style.frame, ...style.pictures].filter(Boolean)) if (typeof use.art !== "string") {
			const item = add(use.art);
			if (use.columns) use.picture = pictureSize(item.source);
			use.art = item.id;
		}
	}
	const pictures = (node) => {
		if (node.art) node.props.texture = add(node.art).path;
		(node.children ?? []).forEach(pictures);
	};
	pictures(root);
	const items = Object.values(art);
	if (items.length) await bakeArt(items, work);
	return items;
}

const resourcesOf = (node) => [node.font, node.props.texture, ...(node.children ?? []).flatMap(resourcesOf)].filter(Boolean);

// data-ref="그림 x y 폭 높이" = 이 요소의 본이 된 시안의 자리.
function refsOf(nodes, folder) {
	return nodes.filter((node) => node.data.ref).map((node) => {
		const match = /^(.+?)((?:\s+[\d.]+){4})$/.exec(node.data.ref.trim());
		const file = match && resolve(folder, match[1]);
		if (!file || !existsSync(file)) throw new GdxError("failed", `data-ref="${node.data.ref}". Use: PICTURE X Y WIDTH HEIGHT`);
		return { key: node.key, label: node.id || node.classes || node.tag, ref: { file, rect: match[2].trim().split(/\s+/).map(Number) } };
	});
}

function assemble(project, engine, work) {
	const user = join(work, "user");
	mkdirSync(user, { recursive: true });
	const run = spawnSync(engine, ["--path", project, "--script", join(UI, "build.gd"), "--position", "-4000,-4000", "--resolution", "64x64", "--audio-driver", "Dummy", "--", work], {
		encoding: "utf8", windowsHide: true, timeout: 180000, env: { ...process.env, [DATA_HOME]: user },
	});
	const file = join(work, "report.json");
	const log = `${run.stdout}\n${run.stderr}`.trim().split(/\r?\n/).filter((line) => /ERROR|SCRIPT|at:|error/i.test(line)).slice(0, 20).join("\n");
	if (!existsSync(file)) throw new GdxError("failed", `the engine did not build the scene (${run.error?.message ?? `exit code ${run.status}`})\n${log}`);
	const report = JSON.parse(readFileSync(file, "utf8"));
	if (report.error) throw new GdxError("failed", `${report.error}\n${log}`);
	return report;
}

// 모서리와 가운데 장식이 겹칠 만큼 작은 상자. 고도와 브라우저가 똑같이 그려도 보기에는 깨진 것이다.
function crowded(style, size) {
	const { frame, pictures } = style;
	if (!frame) return [];
	return [0, 1].flatMap((axis) => {
		const length = size[axis] + frame.outset[axis] + frame.outset[axis + 2];
		const bands = axis ? frame.rows : frame.columns;
		if (bands) {
			const fixed = (frame.picture[axis] - bands.reduce((sum, value, i) => sum + (i % 2 ? value : -value), 0)) / frame.density;
			const name = `${axis ? "height" : "width"} ${Math.round(size[axis])}`;
			if (bands.length) return length + 0.5 < fixed ? [`${name}, the pieces of fixed size need ${Math.ceil(fixed)}`] : [];
			return Math.abs(length / fixed - 1) > 0.15 ? [`${name}, but the part does not stretch this way. Use ${Math.round(fixed)}`] : [];
		}
		const corners = frame.width[axis] + frame.width[axis + 2];
		const middle = Math.max(0, ...pictures.filter((picture) => [0, 1].includes(picture.anchor[1 - axis]) && picture.anchor[axis] > 0 && picture.anchor[axis] < 1).map((picture) => picture.size[axis]));
		return length + 0.5 < corners + middle ? [`${axis ? "height" : "width"} ${Math.round(size[axis])}, corners and decoration need ${Math.ceil(corners + middle - length + size[axis])}`] : [];
	});
}

// 한 프레임의 실제 적용 스타일과 영역을 읽는다. 보이지 않는 화면에는 적용 여부를 추정하지 않는다.
export async function liveThemeTargets(selectors, ask, parseTarget) {
	const targets = [];
	for (const arg of selectors) {
		const all = arg === "visible";
		const [, proposed, selector] = /^(?:(\w+)=)?(.+)$/.exec(arg) ?? [];
		const query = { controls: true, visible: true, look: true, limit: 500 };
		if (!all) Object.assign(query, { target: parseTarget(selector), depth: 0 });
		const { nodes, total } = await ask("tree", query);
		if (nodes.length < total) throw new GdxError("failed", `Incomplete UI snapshot (${nodes.length}/${total}). Check individual targets with --fit.`);
		const start = targets.length;
		for (const item of nodes) {
			if (!item.look) throw new GdxError("failed", "This engine does not report resolved UI styles");
			const { theme, props, rect } = item.look;
			const size = rect.slice(2);
			if (item.hidden || !size.every((n) => n > 0)) continue;
			const surface = theme.normal ?? theme.panel;
			if (all && (!surface?.class || surface.class === "StyleBoxEmpty")) continue;
			const current = props.theme_type_variation || item.class;
			const framed = Object.entries(theme).filter(([, box]) => box?.class === "StyleBoxTexture" && box.props?.texture || box?.props?.frame).map(([state]) => state);
			targets.push({ path: item.path, current, role: proposed || current, size, framed });
		}
		if (targets.length === start) throw new GdxError("failed", `No visible, laid out controls for --fit ${arg}`);
	}
	return targets;
}

export function themeFitReport(root, targets) {
	const roles = new Map();
	function visit(node) {
		for (const role of node.themeTypes ?? []) roles.set(role, node.styles ?? {});
		for (const child of node.children ?? []) visit(child);
	}
	visit(root);
	const defects = [];
	for (const item of targets) {
		const states = roles.get(item.role);
		const styles = Object.values(states ?? {}).filter(Boolean);
		if (!styles.length) {
			defects.push({ ...item, kind: "missing theme" });
			continue;
		}
		const lost = (item.framed ?? []).filter((state) => states[state] && !states[state].frame && !states[state].pictures?.length);
		if (lost.length) defects.push({ ...item, kind: "frame removed", states: lost });
		const problems = new Set();
		for (const style of styles) {
			for (const problem of crowded(style, item.size)) problems.add(problem);
			if (!style.margin) continue;
			for (const axis of [0, 1]) {
				const inset = style.margin[axis] + style.margin[axis + 2];
				if (inset >= item.size[axis]) problems.add(`no content space on ${axis ? "height" : "width"} after ${inset}px of padding`);
			}
		}
		for (const detail of problems) defects.push({ ...item, kind: "theme fit", detail });
	}
	const requested = new Set(targets.map((item) => item.role));
	const missing = [...requested].filter((role) => !roles.has(role));
	const unused = [...roles.keys()].filter((role) => !requested.has(role));
	const failed = new Set(defects.map((item) => item.path));
	return { checked: targets.length, passed: targets.filter((item) => !failed.has(item.path)).length, missing, unused, defects };
}

// 요소마다 시안의 자리와 고도의 자리를 비교하고, 시안 자체의 결손도 함께 찾는다.
function compare(reads, report) {
	const defects = [];
	reads.forEach(({ size, nodes }, i) => {
		const { rects } = report.sizes[i];
		const add = (node, kind, detail) => defects.push({ size: size.join("x"), key: node.key, element: node.id ? `#${node.id}` : `${node.tag}.${node.classes}`, owner: ownerOf(nodes, node), kind, detail });
		const scrolled = new Set();
		for (const node of nodes) {
			if (["auto", "scroll"].includes(node.live.overflowX) || ["auto", "scroll"].includes(node.live.overflowY) || scrolled.has(node.key)) node.children.forEach((key) => scrolled.add(key));
			const rect = rects[node.key];
			if (!rect) continue;
			const wanted = node.rect.map((value, axis) => value + (axis < 2 ? shiftOf(nodes, node, reads[0].nodes)[axis] : 0));
			const off = rect.map((value, axis) => value - wanted[axis]);
			if (off.some((value) => Math.abs(value) > (node.text ? TEXT_TOLERANCE : TOLERANCE))) {
				add(node, "place", { design: wanted.map((value) => Math.round(value * 10) / 10), godot: rect.map((value) => Math.round(value * 10) / 10) });
			}
			const [x, y, width, height] = wanted;
			const { styles, children } = reads[0].nodes[node.key].built ?? {};
			// 내용이 있는 버튼의 모양은 안쪽에 겹쳐 둔 이름 없는 버튼에 있다.
			const own = [styles, ...(children ?? []).filter((child) => child.type === "Button" && child.key === undefined).map((child) => child.styles)].flatMap((set) => Object.values(set ?? {})).filter(Boolean);
			for (const problem of new Set(own.flatMap((style) => crowded(style, [width, height])))) add(node, "crowded border", problem);
			const flow = nodes[0].key !== node.key && !scrolled.has(node.key);
			if (flow && (node.text || node.tag === "button") && (x < -0.5 || y < -0.5 || x + width > size[0] + 0.5 || y + height > size[1] + 0.5)) add(node, "off screen", wanted.map(Math.round));
			if (node.tag === "button") {
				if (Math.min(width, height) < TOUCH) add(node, "small button", `${Math.round(width)}x${Math.round(height)}, needs ${TOUCH}`);
			}
			// 스크롤 안에서는 바깥 요소가 덮는 것이 정상. 같은 스크롤 안의 요소가 덮으면 가린 것이다.
			if (node.covered && (!scrolled.has(node.key) || node.coveredInside)) add(node, "covered", node.covered);
		}
	});
	return defects;
}

// 이름 없는 요소의 결손도 어디인지 알 수 있게, 이름 붙은 가장 가까운 바깥 요소를 함께 알린다.
function ownerOf(nodes, node) {
	for (let at = node; at; at = nodes.find((item) => item.children.includes(at.key))) if (at.id) return at.id;
	return "";
}

// 가운데 맞춤으로 옮긴 요소의 자식까지 같은 만큼 옮긴다. 이동량은 그 크기에서의 요소 크기로 계산.
function shiftOf(nodes, node, marked) {
	let shift = [0, 0];
	for (let key = node.key; key !== undefined; key = nodes.find((item) => item.children.includes(key))?.key) {
		const own = marked[key].shift;
		if (own) shift = shift.map((value, axis) => value - (own[axis] ? nodes[key].rect[2 + axis] / 2 : 0));
	}
	return shift;
}

const digest = (text) => createHash("sha256").update(text.replace(/"hash": "[0-9a-f]{64}"/, `"hash": "${BLANK}"`)).digest("hex");

// 손으로 고친 씬은 덮어쓰지 않는다. 고칠 자리는 시안이다.
function checkTarget(target) {
	if (!existsSync(target)) return null;
	const text = readFileSync(target, "utf8");
	const hash = /"hash": "([0-9a-f]{64})"/.exec(text)?.[1];
	if (!hash) throw new GdxError("failed", `not made by gdx ui, left as it is: ${target}`);
	if (hash !== digest(text)) throw new GdxError("failed", `changed by hand since the last import: ${target}\nMove the change into the design, then delete the scene and import again`);
	return /^\[gd_(?:scene|resource).*uid="([^"]+)"/m.exec(text)?.[1] ?? null;
}

// 엔진은 노드와 외부 자원의 번호를 매번 새로 뽑는다. 순서로 고정해 다시 만들어도 바뀐 줄만 차이로 남긴다.
function save(made, target, uid) {
	let id = 0;
	let text = readFileSync(made, "utf8").replace(/^(\[node .*unique_id=)\d+/gm, (_, head) => `${head}${++id}`)
		.replace(/^(\[ext_resource .* id="\d+)_\w+"/gm, '$1"').replace(/ExtResource\("(\d+)_\w+"\)/g, 'ExtResource("$1")');
	if (uid) text = text.replace(/^(\[gd_(?:scene|resource).*uid=")[^"]+"/m, `$1${uid}"`);
	mkdirSync(dirname(target), { recursive: true });
	writeFileSync(target, text.replace(`"hash": "${BLANK}"`, `"hash": "${digest(text)}"`));
}

// 저장된 화면들을 창 하나에서 켠다. 등장과 누름까지 직접 확인하는 용도.
export function playUi(project, designs, options = {}) {
	const items = designs.map((design) => {
		const file = join(sessionsDir(project), "ui", basename(design).replace(/\.html?$/, ""), "result.json");
		const result = existsSync(file) ? JSON.parse(readFileSync(file, "utf8")) : null;
		if (!result?.scene || !existsSync(resFile(project, result.scene))) throw new GdxError("usage", `not imported yet: ${design}. Run: gdx ui import ${design}`);
		return result;
	});
	const work = join(sessionsDir(project), "ui");
	const list = join(work, "play.json");
	writeFileSync(list, JSON.stringify(items));
	const user = join(work, "user");
	mkdirSync(user, { recursive: true });
	const child = spawn(findEngine(options.engine), ["--path", project, "--script", join(UI, "play.gd"), "--resolution", options.size ?? "900x900", "--", list], {
		detached: true, stdio: "ignore", env: { ...process.env, [DATA_HOME]: user },
	});
	child.unref();
	return { pid: child.pid, screens: items.map((item) => item.scene) };
}

// options: out = res 경로, sizes, engine, check = 저장하지 않음
export async function importUi(project, design, options = {}) {
	const file = resolve(design);
	if (!existsSync(file)) throw new GdxError("usage", `design not found: ${design}`);
	const source = resPath(project, file);
	if (!source) throw new GdxError("usage", "the design must be inside the project");
	const name = basename(file).replace(/\.html?$/, "");
	const target = resFile(project, options.out ?? source.replace(/\.html?$/, ".tscn"));
	const themeTarget = target.replace(/\.tscn$/, ".theme.tres");
	const [uid, themeUid] = options.check ? [] : [target, themeTarget].map(checkTarget);
	const sizes = (options.sizes ?? SIZES).map(parseSize);

	const work = join(sessionsDir(project), "ui", options.check ? `${name}.check` : name); // 검사가 저장 기록을 지우지 않는다.
	rmSync(work, { recursive: true, force: true });
	mkdirSync(work, { recursive: true });

	const { reads, motions, states, fonts } = await readDesign(file, sizes, work);
	const nodes = reads[0].nodes;
	const translated = translate(nodes, motions, states, { project, fonts });
	const problems = [...sizeProblems(reads), ...translated.problems];
	if (problems.length) throw new GdxError("failed", "the design cannot be imported", [...new Set(problems)]);

	const engine = findEngine(options.engine);
	const art = await prepareArt(project, translated.root, work);
	importProject(project, engine, resourcesOf(translated.root).map((path) => resFile(project, path)));
	writeFileSync(join(work, "spec.json"), JSON.stringify({ root: translated.root, art, art_scale: ART_SCALE, motions: translated.motions, sizes, scale: SCALE, source, blank_hash: BLANK }));
	const report = assemble(project, engine, work);
	const defects = compare(reads, report);
	const result = { title: reads[0].title || name, design: source, work, elements: nodes.length, defects, pictures: reads.map((read, i) => ({ size: read.size.join("x"), design: join(work, read.picture), godot: join(work, report.sizes[i].picture) })) };
	if (options.fit?.length) {
		result.fit = options.fit;
		const { defects: failures, ...summary } = themeFitReport(translated.root, options.fit);
		result.coverage = summary;
		defects.push(...failures);
	}
	const refs = refsOf(nodes, dirname(file));
	if (refs.length) {
		result.parts = join(work, "parts.png"); // 시안의 자리와 고도의 그림을 나란히. 사람과 에이전트가 눈으로 비교한다.
		await compareParts(refs.map((ref) => ({ ...ref, shot: join(work, report.sizes[0].picture), rect: report.sizes[0].rects[ref.key], scale: SCALE })), result.parts, work);
	}
	const themed = nodes.some((node) => node.data.theme);
	if (!defects.length && !options.check) Object.assign(result, { scene: resPath(project, target) }, themed && { theme: resPath(project, themeTarget) });
	writeFileSync(join(work, "result.json"), JSON.stringify(result, null, "\t"));
	if (defects.length) throw new GdxError("failed", `${defects.length} defects, nothing saved. Pictures: ${work}`, result.coverage ? { ...result.coverage, defects } : defects);
	if (options.check) return result;

	// 같은 그림이면 파일을 건드리지 않는다. 엔진은 저장할 때마다 다른 번호를 넣는다.
	for (const { id, target: file, digest: made } of art) if (!existsSync(file) || !readFileSync(file).includes(made)) copyFileSync(join(work, "art", `${id}.res`), file);
	save(join(work, "scene.tscn"), target, uid);
	if (themed) save(join(work, "theme.tres"), themeTarget, themeUid);
	return result;
}
