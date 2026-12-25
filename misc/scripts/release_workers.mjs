import { spawn, spawnSync } from "node:child_process";
import { fileURLToPath } from "node:url";

const client = fileURLToPath(new URL("./remote_build.mjs", import.meta.url));

// One queue per release. Reserve the first job for each worker so a fast editor build
// cannot claim every template before the other workers finish generating glue.
export async function distribute(hosts, jobs, prepare, build) {
	const workers = [...new Set(hosts)].slice(0, Math.max(1, jobs.length));
	const pending = jobs.slice(workers.length);
	const failed = [];
	const ready = [];
	await Promise.all(workers.map(async (host, i) => {
		try {
			if (!await prepare(host)) return;
			ready.push(host);
			if (i < jobs.length && !await build(host, jobs[i])) failed.push(jobs[i]);
			while (pending.length) {
				const job = pending.shift();
				if (!await build(host, job)) failed.push(job);
			}
		} catch (err) {
			console.error("[release] " + host, err);
			throw err;
		}
	}));
	const unavailable = workers.flatMap((host, i) => !ready.includes(host) && i < jobs.length ? [jobs[i]] : []);
	if (!ready.length) return null;
	for (const job of unavailable) if (!await build(ready[0], job)) failed.push(job);
	return failed.length ? null : ready[0];
}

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
