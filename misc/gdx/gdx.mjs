#!/usr/bin/env node
// 켜진 게임을 명령줄로 다룬다. 설계 = patches/gdx-cli.md, 쓰는 법 = skills/play-godot-game/SKILL.md
import { constants, readFileSync, copyFileSync, mkdirSync, unlinkSync, rmdirSync } from "node:fs";
import { join, resolve } from "node:path";
import { parseArgs } from "node:util";
import { resPath, UI } from "./lib/paths.mjs";
import { runAudit } from "./lib/audit.mjs";
import { makePart, makeParts, zoomPicture } from "./lib/art.mjs";
import { makeConcept } from "./lib/concept.mjs";
import { conceptPrompt } from "./lib/prompt.mjs";
import { activeSession, findProject, GdxError, list, request, start, stop } from "./lib/session.mjs";
import { setup } from "./lib/setup.mjs";
import { installSkills, listSkills, readSkill } from "./lib/skills.mjs";
import { makeTheme } from "./lib/theme.mjs";
import { liveThemeTargets, importUi, playUi } from "./lib/ui.mjs";

const HELP = `gdx <command> [options]

Session
  run                       start the game and wait until a scene is open
      --size 360x640  --lang ko  --scene res://x.tscn  --visible  --sound  --headless
      --keep-user  --env NAME=VALUE  --engine PATH  --timeout SECONDS  [-- engine args]
  F5/F6 game window         Ctrl+Shift+F12 opens the inspector on supported Enhanced builds
  dashboard                 local browser inspector and Paseo handoff [--session NAME] [--rules FILE]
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
  ui prompt screen "WHAT IT SHOWS"
                            text for an image generator: concept picture whose borders can become parts
  ui prompt parts ["PART; PART"]
                            the same for a sheet of empty parts on a plain background, easiest to take apart
      --style TEXT          material, mood, colors   --size 360x640   shape of the screen
      --ref PICTURE         picture to attach, any number of times
      --back "#00b140"      for generators that cannot draw a transparent background
  ui import DESIGN.html     design to Godot scene: layout, surfaces, text, motion. Saves only without defects
      --out res://x.tscn  --size 360x640,412x915
  ui check DESIGN.html      the same without saving
      --fit visible         audit all visible controls with a nonempty panel or button style
      --fit [TYPE=]TARGET   check a theme against a live control (repeatable)
  ui play DESIGN.html...    window to try imported screens: entrance, buttons, sizes, design on hold
  ui metrics FILE.gd        install the optional ui.layout probe in the project
  ui styles DIRECTORY       scan static CSS links, class names and custom properties for cleanup candidates
  ui components [ui.preview.* ...]    measured roles, states and text budgets. --from SNAPSHOT.json or --session NAME --out NEW.json
  ui verify DRAFT.json       render configured screens and locales. --expect-motion ROLE (repeatable) --apply only on explicit approval
  ui prompt parts --from REPORT.json   plan parts from measured controls. --match ROLE --ref CONCEPT.png
  ui inventory [WORDS]      map role consumers, scene overrides and frame guides\n  ui contract               check resolved theme roles across skins
  ui search [WORDS]         search project UI scenes, roles and design references
  ui review [ui.preview.A ui.preview.B]   agent report [--match PATH] [--rules FILE] [--out DIR] [--json]
  ui audit                  measure the live UI. --rules FILE.json --compare BASE.json --out FILE.json
  ui package FOLDER         create an editable theme package in a new project folder
  ui frames FILE.gd         install the scene-preserving GDX frame converter
  ui motion FILE.gd         install the optional theme press Tween helper in the project
  ui theme "STYLE" --out FOLDER --font FONT.ttf
                            the whole way in one step: sheet of parts, parts, styles, sample screen, Godot theme.
                            Codex draws the sheet with the account signed in on this computer
      --from SHEET.png      use this sheet instead, drawn by you or by the user
      --names A,B,...       names of its parts in reading order   --ref PICTURE   look to follow
      --font-res res://F    font resource of the game, when it is not the file itself
  ui concept screen|parts ["TEXT"] --out FILE.png
                            the picture for a prompt, drawn by Codex. Options as for ui prompt
  ui parts SHEET.png --out FOLDER
                            every part of a sheet, with the CSS to use it. --names A,B,...  --scale 0.5
  ui part PICTURE X Y WIDTH HEIGHT --out FOLDER/NAME
                            one part. Any shape: only the pieces that repeat stretch, slanted ends, steps and
                            decorations keep their size. Best from a sheet, there nothing lies over the part
      --scale 0.5           screen px per picture px
      --cut "X,Y X,Y ..."   outline of the part in picture px, for a part on a busy background
      --hole "X,Y X,Y ..."  opening inside of the part, any number of times
      --fill "#201d1b"      paint the openings in this color, which removes the icons and text in them
      --whole               one picture that never stretches, such as a medal or an ornate ring
  ui zoom PICTURE X Y WIDTH HEIGHT
                            enlarged piece with rulers in picture px, to read places from. --out FILE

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

function outline(text, name) {
	const points = text.trim().split(/\s+/).map((point) => point.split(",").map((item) => number(item, name)));
	if (points.length < 3 || points.some((point) => point.length !== 2))usage(`${name} needs 3 or more points "X,Y X,Y X,Y"`);
	return points;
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
			project: { type: "string" }, session: { type: "string" }, follow: { type: "string" }, help: { type: "boolean", short: "h" },
			engine: { type: "string" }, scene: { type: "string" }, size: { type: "string" }, lang: { type: "string" },
			visible: { type: "boolean" }, sound: { type: "boolean" }, headless: { type: "boolean" }, "keep-user": { type: "boolean" },
			env: { type: "string", multiple: true, default: [] }, timeout: { type: "string" }, class: { type: "string" },
			controls: { type: "boolean" }, match: { type: "string" }, depth: { type: "string" }, limit: { type: "string" },
			json: { type: "boolean" }, out: { type: "string" }, since: { type: "string" }, gone: { type: "boolean" }, frames: { type: "string" },
			scale: { type: "string" }, cut: { type: "string" }, hole: { type: "string", multiple: true, default: [] }, whole: { type: "boolean" }, fill: { type: "string" },
			rules: { type: "string" }, compare: { type: "string" },
			apply: { type:"boolean" }, "expect-motion": { type:"string", multiple:true, default:[] },
			fit: { type: "string", multiple: true, default: [] }, names: { type: "string" }, from: { type: "string" }, font: { type: "string" }, "font-res": { type: "string" }, style: { type: "string" }, back: { type: "string" }, ref: { type: "string", multiple: true, default: [] },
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
	const live = ["dashboard", "status", "offers", "tree", "inspect", "shot", "events", "wait", "probe", "state", "command", "tap", "drag", "key", "action", "type", "open"];
	const name = live.includes(cmd) || (cmd === "ui" && (["audit","review","verify"].includes(rest[0]) || (rest[0] === "components" && !options.from)))
		? await activeSession(project, options.session) : options.session ?? "main";
	const seconds = options.timeout === undefined ? undefined : number(options.timeout, "--timeout");
	const ask = (command, args, timeoutMs) => request(project, name, command, args, timeoutMs);
	const show = (value) => console.log(typeof value === "string" ? value : JSON.stringify(value, null, 2));
	const frames = options.frames === undefined ? {} : { frames: number(options.frames, "--frames") };

	switch (cmd) {
		case "dashboard": {
			const { dashboard, followGame } = await import("./lib/dashboard.mjs");
			const rules = options.rules ? JSON.parse(readFileSync(options.rules, "utf8")) : {};
			const board = await dashboard(project, name, { rules });
			if (!options.follow) return console.log(board.url);
			try {
				await followGame(board, project, name, Number(options.follow));
			} catch (error) {
				board.server.close();
				throw error;
			}
			return;
		}
		case "ui":
			if (options.fit.length && rest[0] !== "check") usage("--fit requires ui check");
			if (rest[0] === "components" || rest[0] === "verify") {
				if (rest[0] !== "verify" && (options.apply || options["expect-motion"].length)) usage("Use --apply and --expect-motion with ui verify only");
				return show(await (await import("./lib/components.mjs")).command(project,name,ask,rest,options));
			}
			if (rest[0] === "styles") {
				if (rest.length !== 2) usage("ui styles DIRECTORY");
				return show((await import("./lib/styles.mjs")).styles(rest[1]));
			}
			if (rest[0] === "inventory")
				return show((await import("./lib/design.mjs")).designInventory(project, rest.slice(1).join(" ")));
			if (rest[0] === "contract") {
				const { options, localStyles } = (await import("./lib/design.mjs")).themeContract(project);
				if (options.some((o) => o.missing.length)) process.exitCode = 1;
				return show({ localStyles, themes: options.map(({ id, missing, metrics, frames }) => ({ id, missing, metrics, frames })) });
			}
			if (rest[0] === "search") return show((await import("./lib/design.mjs")).searchScenes(project,rest.slice(1).join(" ")));
			if (rest[0] === "review") return (await import("./lib/review.mjs")).runReview(ask,rest.slice(1),options);
			if (rest[0] === "audit") return show(await runAudit(ask, options));
			if (rest[0] === "package") {
				const folder = resolve(rest[1] ?? usage("provide a new project folder"));
				if (!resPath(project, folder) || folder === project || rest.length !== 2) usage("provide one new folder in the project");
				const files = [];
				mkdirSync(folder);
				try {
					for (const [source, name] of [["theme_frames.gd", "gdx_frames.gd"], ["theme_motion.gd", "theme_motion.gd"],
						["theme_package.gd", "theme_package.gd"], ["package.tres", "package.tres"]]) {
						const file = join(folder, name);
						copyFileSync(join(UI, source), file, constants.COPYFILE_EXCL);
						files.push(file);
					}
				} catch (error) {
					for (const file of files) unlinkSync(file);
					rmdirSync(folder);
					throw error;
				}
				return show(resPath(project, join(folder, "package.tres")));
			}
			if (["motion", "metrics", "frames"].includes(rest[0])) {
				const file = resolve(rest[1] ?? usage("provide a new .gd file"));
				if (!file.endsWith(".gd") || !resPath(project, file)) usage("provide a .gd file in the project");
				copyFileSync(join(UI, rest[0] === "metrics" ? "layout_probe.gd" : "theme_" + rest[0] + ".gd"), file, constants.COPYFILE_EXCL);
				return show(resPath(project, file));
			}
			if (!["import", "check", "play", "part", "parts", "zoom", "prompt", "concept", "theme"].includes(rest[0]) || !rest[1] && rest[0] !== "theme") usage("ui needs theme and a text; prompt or concept and screen or parts; or parts, part, zoom, import, check or play and a file");
			if (rest[0] === "prompt" || rest[0] === "concept") {
				if (options.from) {
					if (rest[1] !== "parts" || rest[2]) usage("Use ui prompt parts --from REPORT.json without a manual list");
					rest[2] = (await import("./lib/components.mjs")).partsFrom(options.from, options.match);
				}
				const wish = { style: options.style, size: options.size, back: options.back, refs: options.ref, out: options.out };
				return show(rest[0] === "prompt" ? conceptPrompt(rest[1], rest[2], wish) : await makeConcept(project, rest[1], rest[2], wish));
			}
			const names = options.names?.split(",").map((item) => item.trim());
			if (rest[0] === "theme") {
				return show(await makeTheme(project, rest[1], { out: options.out, from: options.from, names, refs: options.ref, font: options.font, fontRes: options["font-res"], engine: options.engine }));
			}
			const scale = options.scale === undefined ? {} : { scale: number(options.scale, "--scale") };
			if (rest[0] === "parts") return show(await makeParts(project, rest[1], { out: options.out, names, ...scale }));
			if (rest[0] === "part" || rest[0] === "zoom") {
				const at = ["X", "Y", "WIDTH", "HEIGHT"].map((label, i) => Math.round(number(rest[2 + i], label)));
				if (at[2] < 1 || at[3] < 1) usage("WIDTH and HEIGHT must be 1 or more");
				if (rest[0] === "zoom") return show(await zoomPicture(project, rest[1], at, options.out));
				return show(await makePart(project, rest[1], {
					at, out: options.out, whole: options.whole, fill: options.fill, ...scale,
					cut: options.cut === undefined ? undefined : outline(options.cut, "--cut"),
					holes: options.hole.map((text) => outline(text, "--hole")),
				}));
			}
			if (rest[0] === "play") return show(playUi(project, rest.slice(1), { engine: options.engine, size: options.size }));
			return show(await importUi(project, rest[1], {
				fit: await liveThemeTargets(options.fit, ask, (arg) => target(arg, options)),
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
