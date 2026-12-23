#!/usr/bin/env node
// 켜진 게임을 명령줄로 다룬다. 설계 = patches/gdx-cli.md, 쓰는 법 = skills/play-godot-game/SKILL.md
import { copyFileSync } from "node:fs";
import { resolve } from "node:path";
import { parseArgs } from "node:util";
import { findProject, GdxError, list, request, start, stop } from "./lib/session.mjs";
import { setup } from "./lib/setup.mjs";
import { installSkills, listSkills, readSkill } from "./lib/skills.mjs";
import { importUi, playUi } from "./lib/ui.mjs";

const HELP = `gdx <command> [options]

Session
  run                       start the game and wait until a scene is open
      --size 360x640  --lang ko  --scene res://x.tscn  --visible  --sound  --headless
      --keep-user  --env NAME=VALUE  --engine PATH  --timeout SECONDS  [-- engine args]
  stop | list | status

Read
  tree [TARGET]             nodes. --controls --visible --match TEXT --depth N --limit N --json
  inspect TARGET [PROP...]  properties
  shot [TARGET]             picture. --out FILE
  events                    game events and errors. --since ID
  wait TARGET               until visible. --gone --timeout SECONDS
  offers                    states, probes, commands and events of the game
  probe NAME [ARG=VALUE...]

Act
  tap TARGET | tap X Y      real mouse press. --frames N
  drag X Y TO_X TO_Y        --frames N
  key NAME | action NAME | type TEXT
  open SCENE                res://x.tscn
  state NAME [ARG=VALUE...]
  command NAME [ARG=VALUE...]

Make UI
  ui import DESIGN.html     design to Godot scene: layout, surfaces, text, motion. Saves only without defects
      --out res://x.tscn  --size 360x640,412x915
  ui check DESIGN.html      the same without saving
  ui play DESIGN.html...    window to try imported screens: entrance, buttons, sizes, design on hold

AI agents: start with "gdx skill show play-godot-game", for screens "gdx skill show make-godot-ui"
  skill list | skill show NAME
  skill install             into this repository. --user = all projects  --agent claude|codex
  setup --bin DIR           make the gdx command and tell Claude Code and Codex about it.
                            The engine installer runs this

TARGET = id:NAME | path:root/Main/Button | text:TEXT (add --class Button)
Coordinates = pixels of the picture from "shot"
Everywhere: --project DIR  --session NAME
Exit codes: 0 ok, 1 failed, 2 usage, 3 no session, 4 timeout`;

const EXIT = { failed: 1, usage: 2, no_session: 3, timeout: 4 };
const usage = (message) => { throw new GdxError("usage", message); };

function number(text, name) {
	const value = Number(text);
	if (text === undefined || text === "" || !Number.isFinite(value)) usage(`${name} needs a number, got: ${text}`);
	return value;
}

function target(text, options) {
	const match = /^(id|path|text):(.+)$/s.exec(text ?? "");
	if (!match) usage(`target needed: id:NAME, path:root/... or text:TEXT. Got: ${text}`);
	const [, kind, value] = match;
	// 앞의 / 는 Git Bash 가 윈도우 경로로 바꾸므로 없어도 받는다.
	const out = { [kind]: kind === "path" && /^root(\/|$)/.test(value) ? `/${value}` : value };
	if (options.class) out.class = options.class;
	return out;
}

function pairs(items) {
	return Object.fromEntries(items.map((item) => {
		const at = item.indexOf("=");
		if (at < 1) usage(`argument needs NAME=VALUE: ${item}`);
		const text = item.slice(at + 1);
		let value = text;
		try { value = JSON.parse(text); } catch { /* 글자 그대로 */ }
		return [item.slice(0, at), value];
	}));
}

function line(node) {
	const parts = [`${"  ".repeat(node.depth)}${node.path.split("/").pop()} [${node.class}]`];
	if (node.id) parts.push(`id:${node.id}`);
	if (node.rect) parts.push(node.rect.map(Math.round).join(","));
	if (node.text) parts.push(JSON.stringify(node.text));
	if (node.hidden) parts.push(`hidden:${node.hidden}`);
	if (node.disabled) parts.push("disabled");
	return parts.join(" ");
}

async function main() {
	const { values: options, positionals, tokens } = parseArgs({
		allowPositionals: true, tokens: true,
		options: {
			project: { type: "string" }, session: { type: "string", default: "main" }, help: { type: "boolean", short: "h" },
			engine: { type: "string" }, scene: { type: "string" }, size: { type: "string" }, lang: { type: "string" },
			visible: { type: "boolean" }, sound: { type: "boolean" }, headless: { type: "boolean" }, "keep-user": { type: "boolean" },
			env: { type: "string", multiple: true, default: [] }, timeout: { type: "string" }, class: { type: "string" },
			controls: { type: "boolean" }, match: { type: "string" }, depth: { type: "string" }, limit: { type: "string" },
			json: { type: "boolean" }, out: { type: "string" }, since: { type: "string" }, gone: { type: "boolean" }, frames: { type: "string" },
			bin: { type: "string" }, user: { type: "boolean" }, agent: { type: "string", multiple: true },
		},
	});
	const terminator = tokens.find((token) => token.kind === "option-terminator");
	const passed = terminator ? process.argv.slice(2).slice(terminator.index + 1) : [];
	const [cmd, ...rest] = passed.length ? positionals.slice(0, -passed.length) : positionals;
	if (options.help || !cmd) return console.log(HELP);

	if (cmd === "setup") return console.log(setup(options.bin ?? usage("setup needs --bin DIR")).join("\n"));
	if (cmd === "skill") {
		if (rest[0] === "list") return console.log(listSkills().map((skill) => `${skill.name}: ${skill.description}`).join("\n"));
		if (rest[0] === "show") return console.log(readSkill(rest[1]));
		if (rest[0] === "install") {
			const project = options.user ? null : findProject(options.project);
			return console.log(installSkills(project, { user: options.user, agents: options.agent }).join("\n"));
		}
		usage("skill needs list, show or install");
	}

	const project = findProject(options.project);
	const name = options.session;
	const seconds = options.timeout === undefined ? undefined : number(options.timeout, "--timeout");
	const ask = (command, args, timeoutMs) => request(project, name, command, args, timeoutMs);
	const show = (value) => console.log(typeof value === "string" ? value : JSON.stringify(value, null, 2));
	const frames = options.frames === undefined ? {} : { frames: number(options.frames, "--frames") };

	switch (cmd) {
		case "ui":
			if (!["import", "check", "play"].includes(rest[0]) || !rest[1]) usage("ui needs import, check or play, and a design file");
			if (rest[0] === "play") return show(playUi(project, rest.slice(1), { engine: options.engine, size: options.size }));
			return show(await importUi(project, rest[1], {
				check: rest[0] === "check", out: options.out, engine: options.engine, sizes: options.size?.split(","),
			}));
		case "run":
			return show(await start(project, {
				name, engine: options.engine, scene: options.scene, size: options.size, lang: options.lang, visible: options.visible,
				sound: options.sound, headless: options.headless, keepUser: options["keep-user"], timeout: seconds, args: passed,
				env: Object.fromEntries(options.env.map((item) => {
					const at = item.indexOf("=");
					return at < 1 ? usage(`--env needs NAME=VALUE: ${item}`) : [item.slice(0, at), item.slice(at + 1)];
				})),
			}));
		case "stop":
			return stop(project, name);
		case "list":
			return show(await list(project));
		case "status":
		case "offers":
			return show(await ask(cmd));
		case "tree": {
			const args = { controls: !!options.controls, visible: !!options.visible };
			if (rest[0]) args.target = target(rest[0], options);
			if (options.match) args.match = options.match;
			if (options.depth) args.depth = number(options.depth, "--depth");
			if (options.limit) args.limit = number(options.limit, "--limit");
			const result = await ask(cmd, args);
			if (options.json) return show(result);
			console.log(result.nodes.map(line).join("\n"));
			if (result.total > result.nodes.length) console.log(`... ${result.nodes.length} of ${result.total}. Use --limit, --match or a target.`);
			return;
		}
		case "inspect":
			return show(await ask(cmd, { target: target(rest[0], options), props: rest.slice(1) }));
		case "shot": {
			const result = await ask(cmd, rest[0] ? { target: target(rest[0], options) } : {});
			if (options.out) {
				copyFileSync(result.file, resolve(options.out));
				result.file = resolve(options.out);
			}
			return show(result);
		}
		case "events":
			return show(await ask(cmd, { since: options.since === undefined ? 0 : number(options.since, "--since") }));
		case "wait": {
			const limit = seconds ?? 30;
			return show(await ask(cmd, { target: target(rest[0], options), gone: !!options.gone, timeout: limit }, limit * 1000 + 5000));
		}
		case "probe":
		case "state":
		case "command":
			if (!rest[0]) usage(`${cmd} needs a name. See: gdx offers`);
			return show(await ask(cmd, { name: rest[0], args: pairs(rest.slice(1)) }, (seconds ?? 60) * 1000));
		case "tap":
			return show(await ask("input", rest.length === 2
				? { kind: "tap", x: number(rest[0], "X"), y: number(rest[1], "Y"), ...frames }
				: { kind: "tap", target: target(rest[0], options), ...frames }));
		case "drag":
			return show(await ask("input", {
				kind: "drag", x: number(rest[0], "X"), y: number(rest[1], "Y"), to_x: number(rest[2], "TO_X"), to_y: number(rest[3], "TO_Y"),
				frames: 10, ...frames,
			}));
		case "key":
		case "action":
			return show(await ask("input", { kind: cmd, name: rest[0] ?? usage(`${cmd} needs a name`), ...frames }));
		case "type":
			return show(await ask("input", { kind: "text", text: rest[0] ?? usage("type needs a text") }));
		case "open":
			return show(await ask(cmd, { scene: rest[0] ?? usage("open needs a scene") }));
		default:
			usage(`unknown command: ${cmd}. See: gdx --help`);
	}
}

main().catch((error) => {
	const code = error instanceof GdxError ? error.code : String(error.code).startsWith("ERR_PARSE_ARGS") ? "usage" : "failed";
	console.error(`gdx: ${error.message}`);
	if (error.detail) console.error(JSON.stringify(error.detail, null, 2));
	process.exitCode = EXIT[code];
});
