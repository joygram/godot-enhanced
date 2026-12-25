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
