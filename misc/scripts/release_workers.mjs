import { spawn, spawnSync } from "node:child_process";
import { fileURLToPath } from "node:url";

const client = fileURLToPath(new URL("./remote_build.mjs", import.meta.url));

export { distribute } from "./deuk-build-agent/queue.mjs";

export function idleLinux() {
	const result = spawnSync(process.execPath, [client, "linux", "--idle"], { encoding: "utf8", stdio: ["ignore", "pipe", "inherit"] });
	if (result.status !== 0) throw Error("Could not read Linux build pool");
	const hosts = JSON.parse(result.stdout);
	if (!hosts.length) console.error("[release] No idle Linux build agent");
	return hosts;
}

export function runPinned(host, commit, ...args) {
	return new Promise((resolve) => {
		const child = spawn(process.execPath, [client, host, "--wait", "--pin", "--commit", commit, ...args], { stdio: "inherit" });
		child.once("error", err => { console.error(err); resolve(false); });
		child.once("close", code => resolve(code === 0));
	});
}
