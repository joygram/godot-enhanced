import { execFileSync } from "node:child_process";
import { fileURLToPath } from "node:url";
import { resolve } from "node:path";
import { products } from "./release_plan.mjs";
import { releaseVersion } from "./release_name.mjs";

export function managedTemplates(version) {
	const [major, minor] = version.split("-")[1].split(".").map(Number);
	const variants = [["", "mono"], [".nothreads", "mono"]];
	if (major > 1 || (major === 1 && minor >= 6))
		variants.push([".nothreads", "coreclr"], ["", "coreclr12"]);
	return ["template_release", "template_debug"].flatMap(target =>
		variants.map(([suffix, runtime]) => ({
			target, suffix, runtime, name: `godot.web.${target}.wasm32${suffix}.${runtime}`,
		})));
}

export function assets(version) {
	return {
		editor: ["windows.editor.x86_64", "windows.editor.arm64", "linuxbsd.editor.x86_64", "linuxbsd.editor.arm64", "macos.editor.universal"]
			.map(p => `godot-${version}-enhanced.${p}.zip`),
		web: ["", ".nothreads", ".dlink", ".nothreads.dlink"].map(s => `godot.web.template_release.wasm32${s}.zip`),
		csharp: [
			...managedTemplates(version).map(({ name }) => name + ".zip"),
			...["windows-x86_64", "linux-x86_64", "macos-arm64"].map(k => `godot-${version}-enhanced.dotnet-web.${k}.zip`),
		],
	};
}

export function inspect(version, releases, tags) {
	const rows = Object.entries(assets(version)).map(([kind, files]) => {
		const tag = products[kind] + "-" + version;
		const release = releases.find(r => r.tag_name === tag);
		const present = new Set(release?.assets.filter(a => a.state === "uploaded" && a.size > 0).map(a => a.name));
		const sha = tags.get(tag) ?? (release?.draft ? release.target_commitish : null);
		const state = !release ? "missing" : release.draft ? "draft" : release.prerelease ? "prerelease" : "published";
		return { tag, state, sha, missing: files.filter(name => !present.has(name)), required: files.length };
	});
	const aligned = rows.every(r => /^[a-f0-9]{40}$/.test(r.sha) && r.sha === rows[0].sha && !r.missing.length);
	return { version, rows, aligned, publicReady: aligned && rows.every(r => r.state === "published") };
}

export function inventory() {
	const repo = "joygram/godot-enhanced";
	const run = (cmd, args) => execFileSync(cmd, args, { encoding:"utf8", maxBuffer:32 * 1024 * 1024 });
	const releases = JSON.parse(run("gh", ["api", "--paginate", "--slurp", "repos/" + repo + "/releases?per_page=100"])).flat();
	const tags = new Map();
	for (const line of run("git", ["ls-remote", "--tags", "https://github.com/" + repo + ".git"]).trim().split("\n")) {
		const [sha, name] = line.split("\trefs/tags/");
		if (name) tags.set(name.replace(/\^\{\}$/, ""), sha);
	}
	return { releases, tags };
}

if (process.argv[1] && resolve(process.argv[1]) === fileURLToPath(import.meta.url)) {
	const { releases, tags } = inventory();
	const versions = new Set([releaseVersion]);
	for (const tag of [...releases.map(r => r.tag_name), ...tags.keys()]) {
		const v = /^(?:editor|web-template|dotnet-web)-(\d+\.\d+\.\d+-\d+\.\d+\.\d+)$/.exec(tag);
		if (v) versions.add(v[1]);
	}
	const reports = [...versions].sort((a,b) => b.localeCompare(a, "en", {numeric:true})).map(v => inspect(v, releases, tags));
	if (process.argv.includes("--json")) console.log(JSON.stringify(reports, null, 2));
	else for (const r of reports) console.log(r.version, r.publicReady ? "aligned" : "incomplete", ...r.rows.map(x =>
		[x.tag.split("-")[0], x.state, (x.required-x.missing.length)+"/"+x.required, x.sha?.slice(0,10) ?? "-"].join("/")));
}
