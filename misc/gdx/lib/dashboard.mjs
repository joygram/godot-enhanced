import { designStudio, searchScenes } from "./design.mjs";
import { liveEditor } from "./live_editor.mjs";
import { createServer } from "node:http";
import { randomUUID } from "node:crypto";
import { existsSync, unlinkSync, readFileSync, writeFileSync, mkdirSync, realpathSync } from "node:fs";
import { join, basename, relative } from "node:path";
import { homedir } from "node:os";
import { execFile } from "node:child_process";
import { promisify } from "node:util";
import { request, sessionDir, start, stop } from "./session.mjs";
import { auditLayout } from "./audit.mjs";

const exec = promisify(execFile);
const check = (ok, msg) => {
	if (!ok) throw Error(msg);
};

export function projectAgents(raw, project) {
	const data = raw.data ?? raw;
	const rows = Array.isArray(data) ? data : data.agents;
	check(Array.isArray(rows), "Unexpected Paseo response");
	return rows
		.filter((a) => {
			if (!/^[a-zA-Z0-9][a-zA-Z0-9_-]{0,127}$/.test(a.id ?? "") || !a.cwd || a.archivedAt) return false;
			try {
				return !relative(realpathSync(project), realpathSync(a.cwd.replace(/^~(?=[/\\])/, homedir())));
			} catch {
				return false;
			}
		})
		.map(({ id, name, title, provider, status }) => ({ id, name: name || title || id, provider, status }));
}

async function paseo(cwd, args) {
	const opts = { cwd, timeout: 15000, windowsHide: true, maxBuffer: 4194304 };
	const cli = process.env.GDX_PASEO_CLI;
	try {
		if (cli) return (await exec(process.execPath, [cli, ...args], opts)).stdout;
		if (process.platform !== "win32") return (await exec("paseo", args, opts)).stdout;
		// The Windows shim receives only fixed flags, validated IDs and generated relative paths.
		check(
			args.every((a) => /^[a-zA-Z0-9_./-]+$/.test(a)),
			"Invalid argument",
		);
		return (await exec("cmd.exe", ["/d", "/c", "paseo", ...args], opts)).stdout;
	} catch (e) {
		throw Error(
			(e.stdout + e.stderr).includes("DAEMON_NOT_RUNNING")
				? "Paseo daemon is not running"
				: "Check paseo ls --json or GDX_PASEO_CLI",
		);
	}
}

// Tree rectangles are screenshot pixels. Project probes report logical viewport units.
export function screenNodes(tree, size, items = [], viewport = size) {
	const nodes = new Map(tree.map((n) => [n.path, { ...n }]));
	const scale = size.map((v, i) => v / (viewport?.[i] || v));
	for (const item of items) {
		const node = nodes.get(item.path);
		if (!node) continue;
		const { rect, visibleRect, ...metadata } = item;
		Object.assign(node, metadata);
		if (visibleRect) node.probeRect = visibleRect.map((v, i) => v * scale[i % 2]);
	}
	function intersect([x, y, w, h], [a, b, c, d]) {
		const l = Math.max(x, a),
			t = Math.max(y, b);
		return [l, t, Math.max(0, Math.min(x + w, a + c) - l), Math.max(0, Math.min(y + h, b + d) - t)];
	}
	for (const node of nodes.values()) {
		const rect = node.rect ?? [0, 0, 0, 0];
		let visible = intersect(rect, [0, 0, ...size]);
		const empty = (r) => r[2] < 0.001 || r[3] < 0.001;
		if (empty(rect)) node.outside = "크기 없음";
		else if (empty(visible)) node.outside = "화면 밖";
		for (let i = node.path.lastIndexOf("/"); i > 0; i = node.path.lastIndexOf("/", i - 1)) {
			const parent = nodes.get(node.path.slice(0, i));
			if (parent?.clip && parent.rect) visible = intersect(visible, parent.rect);
		}
		if (node.probeRect) visible = intersect(visible, node.probeRect);
		delete node.probeRect;
		if (empty(visible)) node.outside ??= "영역 밖";
		node.visibleRect = visible;
	}
	return nodes;
}

export async function dashboard(
	project,
	session,
	{ rules = {}, call = paseo, ask = (cmd, args) => request(project, session, cmd, args, 15000) } = {},
) {
	const key = randomUUID();
	const agents = async () => projectAgents(JSON.parse(await call(project, ["ls", "--json"])), project);
	const editor = liveEditor(project, ask);
	const overlayFile = join(sessionDir(project, session), "overlay.enabled");
	const overlayEnabled = () =>
		existsSync(overlayFile) && readFileSync(overlayFile, "utf8") === String(snap?.info.pid);
	let snap,
		pending,
		busy = false;
	async function screenshot(source = ask, name = session) {
		const { file } = await source("shot");
		check(
			relative(realpathSync(sessionDir(project, name)), realpathSync(file)) === basename(file) &&
				file.endsWith(".png"),
			"Invalid screenshot",
		);
		return readFileSync(file);
	}
	let studio, preview, nativeDesign;
	const previewName = "design-" + randomUUID().slice(0, 12);
	async function releasePreview() {
		if (!preview) return;
		await stop(project, previewName);
		preview = null;
		studio = null;
	}
	async function designRequest(command, args) {
		if (nativeDesign) return ask(command, args);
		if (!preview) {
			const cfg = JSON.parse(readFileSync(join(project, "gdx.design.json"), "utf8")).preview;
			check(/^tests\/[\w/-]+\.gd$/.test(cfg?.script) && existsSync(join(project, cfg.script)),
				"프로젝트의 미리보기 스크립트를 등록해 주세요.");
			preview = await start(project, {
				name: previewName, size: cfg.size, timeout: 180, visible: false,
				args: ["--script", "res://" + cfg.script],
			});
			if (!server.listening) {
				await releasePreview();
				throw Error("Dashboard closed");
			}
		}
		return request(project, previewName, command, args, 15000);
	}
	async function capture(action, withImage = true) {
		const { pid, size, frame, ready } = await ask("status");
		check(ready, "Game session is not ready");
		const offers = await ask("offers");
		const actions = offers
			.filter((o) => o.kind === "state" && o.name.startsWith("ui.preview.") && !Object.keys(o.args ?? {}).length)
			.map((o) => o.name);
		if (action) {
			check(actions.includes(action), "Unknown UI preview");
			await ask("state", { name: action, args: {} });
		}
		const png = withImage ? await screenshot() : null;
		const tree = await ask("tree", { visible: true, controls: true, look: true, limit: 10000 });
		const layout = offers.some((o) => o.kind === "probe" && o.name === "ui.layout")
			? await ask("probe", { name: "ui.layout", args: {} })
			: null;
		const report = layout?.items?.length ? auditLayout(layout, rules) : null;
		const nodes = screenNodes(tree.nodes, size, report?.items, layout?.viewport);
		for (const node of nodes.values()) Object.assign(node, editor.describe(node));
		const end = await ask("status");
		check(pid === end.pid, "Session changed during capture");
		const info = {
			id: randomUUID(),
			design: existsSync(join(project, "gdx.design.json")),
			project: basename(project),
			session,
			pid,
			size,
			frame,
			endFrame: end.frame,
			created: new Date().toISOString(),
			actions,
			action,
			locale: report?.locale,
			measured: report?.measured,
			issues: report?.issues ?? [],
			truncated: tree.total > tree.nodes.length,
		};
		snap = { info, nodes, png };
		pending = null;
		return {
			...info,
			overlay: overlayEnabled(),
			nodes: [...nodes.values()],
			image: png && "data:image/png;base64," + png.toString("base64"),
		};
	}

	async function api(route, d) {
		if (route === "/search") return searchScenes(project, String(d.query ?? ""));
		if (route === "/design") {
			if (d.op === "release") {
				await releasePreview();
				return { released: true };
			}
			if (!studio) {
				if (!existsSync(join(project, "gdx.design.json"))) {
					check(d.op === "list", "Missing gdx.design.json");
					return { unconfigured: true };
				}
				nativeDesign = (await ask("offers")).some((o) => o.kind === "state" && o.name === "ui.design");
				const cfg = JSON.parse(readFileSync(join(project, "gdx.design.json"), "utf8"));
				const ruleFile = cfg.preview?.rules;
				const audit = /^tests\/[\w/-]+\.json$/.test(ruleFile) ? JSON.parse(readFileSync(join(project, ruleFile), "utf8")) : rules;
				studio = designStudio(project, designRequest,
					() => screenshot(designRequest, nativeDesign ? session : previewName), audit);
			}
			check(studio, "Missing gdx.design.json");
			if (d.op === "preview" && nativeDesign) {
				snap = null;
				pending = null;
			}
			const response = await studio(d.op, d);
			if (d.op === "list") {
				response.isolated = !nativeDesign;
				response.previewRunning = !!preview;
			}
			return response;
		}
		if (route === "/edit") {
			check(snap && snap.info.id === d.id, "트리를 갱신하세요.");
			const node = snap.nodes.get(d.path);
			check(node && d.instance === node.instance, "선택한 노드가 바뀌었어요.");
			pending = null;
			return editor.run(node, d);
		}
		if (route === "/overlay") {
			check(snap && typeof d.enabled === "boolean", "Invalid overlay setting");
			if (d.enabled) writeFileSync(overlayFile, String(snap.info.pid));
			else if (existsSync(overlayFile)) unlinkSync(overlayFile);
			return { overlay: overlayEnabled() };
		}
		if (route === "/components") return capture(d.action, false);
		if (route === "/component") {
			if (d.op === "selection")
				return { ...(await ask("component", { op: "selection" })), overlay: overlayEnabled() };
			if (d.op === "highlight") check(overlayEnabled(), "Game highlight is off");
			check(snap && snap.info.id === d.id, "Refresh the component tree");
			const node = snap.nodes.get(d.path);
			check(
				["read", "highlight", "clear", "font", "fade", "selection"].includes(d.op),
				"Unknown component action",
			);
			check(d.op === "selection" || node?.instance, "Select a live component");
			if (d.op === "font") check(Number.isInteger(d.size) && d.size >= 6 && d.size <= 128, "Invalid font size");
			const result = await ask("component", {
				op: d.op,
				target: { path: node?.path },
				instance: node?.instance,
				size: d.size,
				duration: Number.isInteger(d.duration) ? d.duration : 700,
				position: Number.isInteger(d.position) ? d.position : -1,
			});
			if (node && d.op !== "selection") {
				Object.assign(node, result);
				pending = null;
			}
			return result;
		}
		if (route === "/capture") return capture(d.action);
		if (route === "/agents") return agents();
		if (route === "/prepare") {
			check(snap && snap.info.id === d.id, "Capture expired");
			const selected = snap.nodes.get(d.path);
			check(selected, "Select a node");
			check(typeof d.prompt === "string" && d.prompt.trim() && d.prompt.length <= 6000, "Enter a request");
			if (selected.instance) {
				Object.assign(
					selected,
					await ask("component", {
						op: "read",
						target: { path: selected.path },
						instance: selected.instance,
					}),
				);
			}
			if (!snap.png || selected.instance) snap.png = await screenshot();
			const id = randomUUID(),
				dir = ".godot/gdx-requests/" + id;
			const prompt = [
				d.prompt.trim(),
				"",
				"GDX · " + snap.info.project + " · session " + session,
				"Node: " + selected.path,
				"Scene: " + (selected.scene || snap.info.project),
				"Capture: " + dir + "/screen.png",
				"Context: " + dir + "/context.json",
				"Inspect the live session before editing. Preserve unrelated UI and verify the result.",
			].join("\n");
			mkdirSync(join(project, dir), { recursive: true, mode: 0o700 });
			check(
				relative(realpathSync(project), realpathSync(join(project, dir))).replaceAll("\\", "/") === dir,
				"Invalid output directory",
			);
			const save = (file, data) => writeFileSync(join(project, dir, file), data, { flag: "wx", mode: 0o600 });
			save("screen.png", snap.png);
			save("context.json", JSON.stringify({ ...snap.info, selected }, null, 2));
			save("request.md", prompt);
			pending = { id, dir, prompt };
			return pending;
		}
		if (route === "/send") {
			check(pending && pending.id === d.id && d.confirm === true, "Preview the request before sending");
			check(
				(await agents()).some((a) => a.id === d.agent),
				"Select a current project agent",
			);
			const file = pending.dir + "/request.md",
				image = pending.dir + "/screen.png";
			check(
				readFileSync(join(project, file), "utf8") === pending.prompt &&
					readFileSync(join(project, image)).equals(snap.png),
				"Request changed",
			);
			pending = null;
			await call(project, [
				"send",
				d.agent,
				"--prompt-file",
				file,
				"--image",
				image,
				"--behavior",
				"queue",
				"--no-wait",
			]);
			return { queued: true };
		}
		throw Error("Unsupported operation");
	}
	const server = createServer(async (req, res) => {
		const origin = "http://127.0.0.1:" + server.address().port;
		res.setHeader("Cache-Control", "no-store");
		res.setHeader("Referrer-Policy", "no-referrer");
		res.setHeader(
			"Content-Security-Policy",
			"default-src 'none'; script-src 'unsafe-inline'; style-src 'unsafe-inline'; connect-src 'self'; img-src data:; frame-ancestors 'none'",
		);
		if ("http://" + req.headers.host !== origin) return res.writeHead(403).end();
		if (req.method === "GET" && ["/", "/design"].includes(req.url))
			return res
				.writeHead(200, { "Content-Type": "text/html; charset=utf-8" })
				.end(
					readFileSync(
						new URL(req.url === "/design" ? "./design.html" : "./dashboard.html", import.meta.url),
					),
				);
		if (req.method !== "POST" || req.headers.origin !== origin || req.headers.authorization !== "Bearer " + key)
			return res.writeHead(403).end();
		const reply = (code, data) =>
			res.writeHead(code, { "Content-Type": "application/json" }).end(JSON.stringify(data));
		if (busy) return reply(409, { error: "Busy" });
		busy = true;
		try {
			let body = "";
			req.setEncoding("utf8");
			for await (const chunk of req) {
				body += chunk;
				check(body.length <= 32768, "Request too large");
			}
			reply(200, await api(req.url, JSON.parse(body)));
		} catch (e) {
			reply(400, { error: e.message });
		} finally {
			busy = false;
		}
	});
	server.once("close", () => releasePreview().catch((e) => console.error(e.message)));
	await new Promise((done, fail) => server.once("error", fail).listen(0, "127.0.0.1", done));
	return { server, url: "http://127.0.0.1:" + server.address().port + "/#" + key };
}

// Only the engine shortcut owns this server. A manual dashboard remains independent.
export async function followGame(board, project, session, pid, open = openBrowser) {
	const status = await request(project, session, "status", {}, 10000);
	check(status.pid === pid, "Game process changed");
	const dir = sessionDir(project, session);
	const marker = join(dir, "dashboard.open");
	const manifest = join(dir, "session.json");
	const initial = readFileSync(manifest, "utf8");
	const timer = setInterval(() => {
		try {
			process.kill(pid, 0);
			if (readFileSync(manifest, "utf8") !== initial) throw Error("Session ended");
			if (existsSync(marker)) {
				unlinkSync(marker);
				open(board.url);
			}
		} catch {
			clearInterval(timer);
			board.server.close();
			board.server.closeAllConnections?.();
		}
	}, 800);
	board.server.once("close", () => clearInterval(timer));
	open(board.url);
}

function openBrowser(url) {
	const [bin, args] =
		process.platform === "win32"
			? ["rundll32.exe", ["url.dll,FileProtocolHandler", url]]
			: [process.platform === "darwin" ? "open" : "xdg-open", [url]];
	exec(bin, args, { windowsHide: true }).catch(() =>
		console.error("Cannot open browser. Run gdx dashboard manually."),
	);
}
