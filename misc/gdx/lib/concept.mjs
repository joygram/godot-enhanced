// 시안 그림 만들기. 그림은 이 컴퓨터에 로그인된 Codex 의 그림 도구가 그린다. 문장은 lib/prompt.mjs.
import { spawn } from "node:child_process";
import { copyFileSync, existsSync, mkdirSync, readdirSync, statSync } from "node:fs";
import { homedir } from "node:os";
import { delimiter, dirname, join, resolve } from "node:path";
import { conceptPrompt } from "./prompt.mjs";
import { GdxError } from "./session.mjs";
import { sessionsDir } from "./paths.mjs";

const EXE = process.platform === "win32" ? "codex.exe" : "codex";
const HOME = process.env.CODEX_HOME ?? join(homedir(), ".codex");
const LIMIT = 10 * 60 * 1000;

// 명령으로 설치된 것, 없으면 편집기 확장에 든 것 중 가장 새것.
export function findCodex() {
	if (process.env.GDX_CODEX) return existsSync(process.env.GDX_CODEX) ? process.env.GDX_CODEX : null;
	const found = (process.env.PATH ?? "").split(delimiter).filter(Boolean).map((folder) => join(folder, EXE)).find((file) => existsSync(file));
	if (found) return found;
	const inside = [".vscode", ".vscode-insiders", ".cursor", ".antigravity"].map((name) => join(homedir(), name, "extensions")).filter((folder) => existsSync(folder))
		.flatMap((folder) => readdirSync(folder).filter((name) => name.startsWith("openai.chatgpt-")).map((name) => join(folder, name, "bin")))
		.filter((folder) => existsSync(folder)).flatMap((folder) => readdirSync(folder).map((name) => join(folder, name, EXE))).filter((file) => existsSync(file));
	return inside.sort((a, b) => statSync(b).mtimeMs - statSync(a).mtimeMs)[0] ?? null;
}

function ask(codex, args, text, cwd) {
	return new Promise((done, fail) => {
		const child = spawn(codex, args, { cwd, windowsHide: true, stdio: ["pipe", "pipe", "pipe"] });
		const timer = setTimeout(() => { child.kill(); fail(new GdxError("timeout", "no picture after 10 minutes")); }, LIMIT);
		let out = "", err = "";
		child.stdout.on("data", (data) => { out += data; });
		child.stderr.on("data", (data) => { err += data; });
		child.on("error", (error) => { clearTimeout(timer); fail(new GdxError("failed", `Codex did not start: ${error.message}`)); });
		child.on("close", (code) => { clearTimeout(timer); done({ code, out, err }); });
		child.stdin.end(text);
	});
}

export async function makeConcept(project, kind, about, options) {
	const { prompt, attach, next } = conceptPrompt(kind, about, options);
	if (!options.out) throw new GdxError("usage", "ui concept needs --out FILE.png");
	const target = resolve(options.out.replace(/\.png$/, "") + ".png");
	if (existsSync(target)) throw new GdxError("usage", `already exists: ${target}. Give another --out, so that approved pictures are not lost`);
	const codex = findCodex();
	if (!codex) throw new GdxError("failed", "no image generator found. Install Codex and sign in, or give this text to any image generator and go on with its picture", { prompt, attach });

	const cwd = join(sessionsDir(project), "ui-concept");
	mkdirSync(cwd, { recursive: true });
	const text = `Use the built-in image_gen tool exactly once with the text below as its prompt${attach.length ? " and the attached pictures as references" : ""}. Do not change the text. Do not run commands, do not edit files. Then answer: done.\n\n${prompt}`;
	const args = ["exec", "--json", "--skip-git-repo-check", "--sandbox", "read-only", ...attach.flatMap((file) => ["--image", file]), "-"];
	const { code, out, err } = await ask(codex, args, text, cwd);
	const events = out.split(/\r?\n/).filter((row) => row.startsWith("{")).map((row) => JSON.parse(row));
	const thread = events.find((event) => event.thread_id)?.thread_id;
	const folder = thread && join(HOME, "generated_images", thread);
	const made = folder && existsSync(folder) ? readdirSync(folder).filter((name) => /\.(png|webp|jpe?g)$/.test(name)).map((name) => join(folder, name)).sort((a, b) => statSync(b).mtimeMs - statSync(a).mtimeMs)[0] : null;
	if (!made) {
		const said = events.map((event) => event.item?.text ?? event.message ?? event.error?.message).filter(Boolean).slice(-3).join("\n");
		throw new GdxError("failed", `Codex made no picture (exit ${code})\n${said || err.slice(-800)}`, { prompt, attach });
	}
	mkdirSync(dirname(target), { recursive: true });
	copyFileSync(made, target);
	return { picture: target, prompt, attach, next };
}
