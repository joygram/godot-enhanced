import test from "node:test";
import assert from "node:assert/strict";
import { review, markdown } from "../lib/review.mjs";

function fake() {
	const path = "/root/Popup/Name";
	let locale = "kr",
		font = 10;
	const actions = ["kr", "en"].map((l) => "ui.preview.loot." + l);
	const ask = async (cmd, a) => {
		switch (cmd) {
			case "status":
				return { pid: 55 };
			case "offers":
				return [{ kind: "probe", name: "ui.layout" }, ...actions.map((name) => ({ kind: "state", name }))];
			case "state":
				locale = a.name.split(".").at(-1);
				return;
			case "probe":
				return {
					locale,
					viewport: [360, 640],
					touchMin: 36,
					items: [
						{
							path,
							role: "Label",
							font,
							width: font * 5,
							room: 64,
							text: locale === "kr" ? "획득" : "Obtained",
							rect: [0, 0, 64, 32],
							padding: [0, 0, 0, 0],
						},
					],
				};
			case "tree":
				return {
					total: 1,
					nodes: [
						{
							path,
							instance: "42",
							scene: "res://label.tscn",
							editable: { font_size: font, font_size_local: false },
						},
					],
				};
			case "component":
				font = a.inherit ? 10 : a.value;
				return { editable: { font_size: font } };
			default:
				throw Error(cmd);
		}
	};
	return { ask, font: () => font, steps: actions.map((action) => ({ action, focus: "Popup" })) };
}
test("review compares translated controls, reports source, and restores trials", async () => {
	const f = fake();
	const result = await review(f.ask, f.steps, {}, "Name:font_size=16");
	assert.equal(result.issueCount, 2);
	assert.equal(result.cases[1].changes[0].after.text, "Obtained");
	assert.equal(result.cases[0].trial.issues[0].kind, "text width");
	assert.match(markdown(result), /res:\/\/label.tscn/);
	assert.equal(f.font(), 10);
});
test("forbidden actions, empty focus and wrong locale cannot pass", async () => {
	const f = fake();
	await assert.rejects(review(f.ask, [{ action: "reset" }]), /Unsupported preview/);
	await assert.rejects(review(f.ask, [{ focus: "missing" }]), /No measured/);
	await assert.rejects(review(f.ask, [{ locale: "en" }]), /Unexpected locale/);
});
test("restore trial when the second measurement fails", async () => {
	const f = fake();
	let probes = 0;
	await assert.rejects(
		review(
			async (...args) => {
				if (args[0] === "probe" && ++probes === 2) throw Error("broken probe");
				return f.ask(...args);
			},
			f.steps,
			{},
			"Name:font_size=16",
		),
		/broken probe/,
	);
	assert.equal(f.font(), 10);
});
