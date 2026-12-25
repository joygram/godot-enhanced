import test from "node:test";
import assert from "node:assert/strict";
import { createServer } from "node:http";
import { once } from "node:events";
import { randomBytes } from "node:crypto";
import { mkdtempSync, writeFileSync, readFileSync, rmSync, mkdirSync } from "node:fs";
import { join } from "node:path";
import { receiveAgent } from "./pair_agent.mjs";

test("one-shot pairing requires a matching authenticated Linux worker and preserves unrelated settings", async t => {
	mkdirSync("bin", { recursive: true });
	const dir = mkdtempSync("bin/test-pair-");
	const file = join(dir, ".env");
	const initial = "KEEP=yes\r\nBUILD_AGENT_LINUX_TEST_HOST=old\r\n";
	writeFileSync(file, initial);
	const local = "127.0.0.1";
	const token = randomBytes(24).toString("hex");
	const agent = createServer((req, res) => {
		if (req.url !== "/info" || req.headers.authorization !== "Bearer " + token) return res.writeHead(401).end();
		res.end(JSON.stringify({ host: "worker", platform: "linux", arch: "x64" }));
	}).listen(0, local);
	t.after(() => { agent.close(); rmSync(dir, { recursive: true }); });
	await once(agent, "listening");
	const ready = Promise.withResolvers();
	const done = receiveAgent({ local, peer: local, port: agent.address().port, path: "/register",
		hostname: "worker", file, alias: "linux_test" }, ready.resolve);
	const server = await ready.promise;
	t.after(() => server.close());
	const send = (path, body) => fetch(`http://${local}:${server.address().port}${path}`, { method: "POST", body });
	assert.equal((await send("/wrong", token)).status, 403);
	assert.equal((await send("/register", "bad")).status, 400);
	assert.equal((await send("/register", "0".repeat(48))).status, 401);
	assert.equal(readFileSync(file, "utf8"), initial);
	assert.equal((await send("/register", token + "\n")).status, 200);
	await done;
	assert.equal(server.listening, false);
	assert.equal(readFileSync(file, "utf8"), `KEEP=yes\r\nBUILD_AGENT_LINUX_TEST_HOST=${local}\r\nBUILD_AGENT_LINUX_TEST_TOKEN=${token}\r\n`);
});
