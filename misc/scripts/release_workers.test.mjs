import test from "node:test";
import assert from "node:assert/strict";
import { distribute } from "./release_workers.mjs";

const jobs = ["release", "debug", "release-single", "debug-single"];

test("four templates run once on three workers, one active job per worker", async () => {
	const prepared = new Set();
	const active = new Set();
	const done = [];
	let peak = 0;
	const host = await distribute(["first", "second", "third", "third"], jobs, async worker => {
		assert(!prepared.has(worker));
		prepared.add(worker);
		return true;
	}, async (worker, job) => {
		assert(prepared.has(worker));
		assert(!active.has(worker));
		active.add(worker);
		peak = Math.max(peak, active.size);
		await new Promise(resolve => setImmediate(resolve));
		active.delete(worker);
		done.push(job);
		return true;
	});
	assert(prepared.has(host));
	assert.equal(peak, 3);
	assert.deepEqual(done.sort(), [...jobs].sort());
});

test("failed preparation moves its template to a prepared worker", async () => {
	const built = [];
	assert.equal(await distribute(["bad", "ready"], jobs, async w => w === "ready", async (w, job) => {
		assert.equal(w, "ready");
		built.push(job);
		return true;
	}), "ready");
	assert.deepEqual(built.sort(), [...jobs].sort());
});

test("no worker or failed template blocks packaging, kit-only prepares one", async () => {
	assert.equal(await distribute([], jobs), null);
	assert.equal(await distribute(["a"], jobs, async () => true, async () => false), null);
	let count = 0;
	assert.equal(await distribute(["a", "b"], [], async () => ++count), "a");
	assert.equal(count, 1);
});

test("installed Godot service entry starts and answers authenticated requests", async t => {
	const { spawn } = await import("node:child_process");
	const { once } = await import("node:events");
	const { randomUUID } = await import("node:crypto");
	const { createServer } = await import("node:net");
	const { mkdirSync, mkdtempSync, rmSync } = await import("node:fs");
	const { fileURLToPath } = await import("node:url");
	const { resolve } = await import("node:path");
	const listener = createServer().listen(0, "127.0.0.1");
	await once(listener, "listening");
	const port = listener.address().port;
	await new Promise(done => listener.close(done));
	mkdirSync("bin", { recursive: true });
	const mirror = resolve(mkdtempSync("bin/test-service-"));
	const token = randomUUID();
	const worker = spawn(process.execPath, [fileURLToPath(new URL("./build_agent.mjs", import.meta.url))], {
		env: { ...process.env, BUILD_AGENT_HOST: "127.0.0.1", BUILD_AGENT_PORT: String(port), BUILD_AGENT_TOKEN: token, BUILD_AGENT_MIRROR: mirror },
		stdio: ["ignore", "pipe", "inherit"],
	});
	t.after(async () => {
		if (worker.exitCode === null && worker.signalCode === null) {
			const closed = once(worker, "close");
			worker.kill();
			await closed;
		}
		rmSync(mirror, { recursive: true, force: true });
	});
	const signal = AbortSignal.timeout(5000);
	const [ready] = await Promise.race([once(worker.stdout, "data", { signal }), once(worker, "exit", { signal })]);
	assert.match(String(ready), /\[agent\]/);
	const response = await fetch("http://127.0.0.1:" + port + "/info", { headers: { Authorization: "Bearer " + token }, signal });
	assert.equal(response.status, 200);
	assert.equal((await response.json()).agent, "deuk-build-agent");
});
