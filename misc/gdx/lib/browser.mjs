// 설치된 Chrome 이나 Edge 를 화면 없이 띄워 페이지 하나를 다룬다 (DevTools 프로토콜, 추가 설치물 없음).
import { spawn } from "node:child_process";
import { existsSync, mkdirSync, readFileSync, rmSync } from "node:fs";
import { join } from "node:path";
import { GdxError } from "./session.mjs";

const PLACES = {
	win32: [process.env.ProgramFiles, process.env["ProgramFiles(x86)"], process.env.LOCALAPPDATA].filter(Boolean)
		.flatMap((dir) => [join(dir, "Google/Chrome/Application/chrome.exe"), join(dir, "Microsoft/Edge/Application/msedge.exe")]),
	darwin: ["/Applications/Google Chrome.app/Contents/MacOS/Google Chrome", "/Applications/Microsoft Edge.app/Contents/MacOS/Microsoft Edge"],
	linux: ["/usr/bin/google-chrome", "/usr/bin/chromium", "/usr/bin/chromium-browser", "/usr/bin/microsoft-edge"],
};
const sleep = (ms) => new Promise((done) => setTimeout(done, ms));

export function findBrowser() {
	const found = process.env.GDX_BROWSER ?? (PLACES[process.platform] ?? []).find((file) => existsSync(file));
	if (!found || !existsSync(found)) throw new GdxError("usage", "Chrome or Edge not found. Set GDX_BROWSER to its path.");
	return found;
}

// profile = 이 실행만 쓰는 폴더. 사용자의 브라우저 설정에 닿지 않는다.
export async function openPage(profile) {
	rmSync(profile, { recursive: true, force: true });
	mkdirSync(profile, { recursive: true });
	const child = spawn(findBrowser(), [
		"--headless=new", "--remote-debugging-port=0", `--user-data-dir=${profile}`, "--no-first-run", "--no-default-browser-check",
		"--allow-file-access-from-files", "--disable-extensions", "--font-render-hinting=none", "about:blank",
	], { stdio: "ignore", windowsHide: true });
	let ended = null;
	child.on("error", (error) => { ended = error.message; });
	child.on("exit", (code) => { ended ??= `exit code ${code}`; });

	const portFile = join(profile, "DevToolsActivePort");
	for (let i = 0; !existsSync(portFile) || !readFileSync(portFile, "utf8").includes("\n"); i++) {
		if (ended !== null || i > 300) {
			child.kill();
			throw new GdxError("failed", `the browser did not start (${ended ?? "no answer"})`);
		}
		await sleep(50);
	}
	const port = readFileSync(portFile, "utf8").split("\n")[0];
	const target = (await (await fetch(`http://127.0.0.1:${port}/json/list`)).json()).find((item) => item.type === "page");
	const socket = new WebSocket(target.webSocketDebuggerUrl);
	await new Promise((done, fail) => { socket.onopen = done; socket.onerror = () => fail(new GdxError("failed", "no connection to the browser")); });

	let last = 0;
	const calls = new Map();
	const waiting = new Map();
	socket.onmessage = ({ data }) => {
		const message = JSON.parse(data);
		if (message.id) {
			const call = calls.get(message.id);
			calls.delete(message.id);
			if (message.error) call.fail(new GdxError("failed", `browser: ${message.error.message}`));
			else call.done(message.result);
		} else {
			waiting.get(message.method)?.(message.params);
			waiting.delete(message.method);
		}
	};
	const send = (method, params = {}) => new Promise((done, fail) => {
		calls.set(++last, { done, fail });
		socket.send(JSON.stringify({ id: last, method, params }));
	});

	return {
		send,
		async open(url) {
			const loaded = new Promise((done) => waiting.set("Page.loadEventFired", done));
			const { errorText } = await send("Page.navigate", { url });
			if (errorText) throw new GdxError("failed", `${url}: ${errorText}`);
			await loaded;
		},
		async evaluate(expression) {
			const { result, exceptionDetails } = await send("Runtime.evaluate", { expression, awaitPromise: true, returnByValue: true });
			if (exceptionDetails) throw new GdxError("failed", `design: ${exceptionDetails.exception?.description ?? exceptionDetails.text}`);
			return result.value;
		},
		async close() {
			const gone = new Promise((done) => (ended === null ? child.on("exit", done) : done()));
			await Promise.race([send("Browser.close").catch(() => {}), gone]);
			await Promise.race([gone, sleep(3000).then(() => child.kill())]);
			socket.close();
			rmSync(profile, { recursive: true, force: true, maxRetries: 10, retryDelay: 100 });
		},
	};
}
