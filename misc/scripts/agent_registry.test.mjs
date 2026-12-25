import test from "node:test";
import assert from "node:assert/strict";
import { mkdtempSync, writeFileSync, rmSync } from "node:fs";
import { agentRegistry } from "./agent_registry.mjs";

test("reload paired hosts, deduplicate legacy keys and respect overrides", t => {
	const dir = mkdtempSync(".registry-");
	t.after(() => rmSync(dir, { recursive: true, force: true }));
	const file = dir + "/env", legacy = dir + "/legacy", shared = dir + "/shared";
	writeFileSync(legacy, JSON.stringify({ old: "a", linux: {host:"old", token:"a"} }));
	writeFileSync(shared, JSON.stringify({ linux_two: {host:"two", token:"b"} }));
	const env = { BUILD_AGENTS_FILE:shared, BUILD_AGENT_LINUX_TOKEN:"a" };
	const read = () => agentRegistry(file, legacy, env);
	writeFileSync(file, "BUILD_AGENT_LINUX_HOST=one\nBUILD_AGENT_LINUX_TOKEN=ignored\n");
	assert.deepEqual(read().list().map(a => a.address), ["one","two"]);
	assert.equal(read().get("linux").token, "a");
	writeFileSync(file, "BUILD_AGENT_LINUX_TWO_HOST=changed\n");
	assert.equal(read().get("linux_two").token, undefined);
	writeFileSync(file, "BUILD_AGENT_LINUX_NEW_HOST=new\nBUILD_AGENT_LINUX_NEW_TOKEN=c\n");
	assert.ok(read().aliases.includes("linux_new"));
	assert.ok(read().aliases.includes("linux_two"));
	assert.equal(read().get("linux_new").token, "c");
});
