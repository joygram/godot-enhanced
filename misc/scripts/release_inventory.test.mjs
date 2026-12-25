import assert from "node:assert/strict";
import test from "node:test";
import { assets, inspect } from "./release_inventory.mjs";
import { products } from "./release_plan.mjs";
const version = "4.8.0-1.5.0";
const sha = "a".repeat(40);
const releases = Object.entries(assets(version)).map(([kind, files]) => ({
	tag_name: products[kind] + "-" + version,
	target_commitish:sha, draft:false, assets:files.map(name => ({name, size:1, state:"uploaded"})),
}));
const tags = new Map(releases.map(r=>[r.tag_name,sha]));
test("16 uploaded archives on one public revision", () => {
	assert.equal(releases.flatMap(r=>r.assets).length,16);
	assert.ok(inspect(version, releases, tags).publicReady);
	assert.ok(!inspect(version, releases.slice(1), tags).publicReady);
	assert.ok(!inspect(version, releases, new Map(tags).set(releases[0].tag_name,"b".repeat(40))).aligned);
});
test("drafts, incomplete uploads and prereleases do not pass publication", () => {
	const draft = releases.map(r=>({...r,draft:true}));
	assert.ok(inspect(version,draft,new Map()).aligned);
	assert.ok(!inspect(version,draft,new Map()).publicReady);
	for(const state of [{size:0},{state:"starter"}]) {
		const copy=structuredClone(releases);
		Object.assign(copy[2].assets[0],state);
		assert.ok(!inspect(version,copy,tags).aligned);
	}
	assert.ok(!inspect(version,releases.map(r=>({...r,prerelease:true})),tags).publicReady);
});

test("GE 1.6 ships only Mono for Web in both configurations", () => {
    const names = assets("4.8.0-1.6.0").csharp;
    assert.equal(new Set(names).size, 7);
    assert.ok(!names.some(name => /coreclr/i.test(name)));
    for (const mode of ["debug", "release"])
        for (const suffix of ["", ".nothreads"])
            assert.ok(names.includes('godot.web.template_' + mode + '.wasm32' + suffix + '.mono.zip'));
});

test("stale CoreCLR archives block publishing a Mono-only kit", () => {
    const stale = structuredClone(releases);
    stale.find(r => r.tag_name.startsWith("dotnet-web-")).assets.push({
        name: "godot.web.template_release.wasm32.coreclr12.zip", size: 1, state: "uploaded",
    });
    assert.equal(inspect(version, stale, tags).publicReady, false);
});
