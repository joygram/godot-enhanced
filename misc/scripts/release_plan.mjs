import { execFileSync } from "node:child_process";

// Compare each product to its own tag. Tags from a single release can have different commits.
export const products = { editor: "editor", web: "web-template", csharp: "dotnet-web" };

export function affected(path) {
	if (path === "deuk-builder.json") return [];
	if (/^(?:misc\/gdx\/test\/|tests\/|doc\/|\.github\/|ENHANCED_VERSION$|(?:README|BUILDING|GDX|ENHANCED_HISTORY|PROJECT_RULE)\.md$|patches\/[^/]+\.md$|enhanced\/[^/]+\.png$)/.test(path)) return [];
	if (["misc/scripts/build_editors.mjs", "misc/scripts/agent_tests/macos-universal.sh", "misc/scripts/zip_gdx.sh"].includes(path)) return ["editor"];
	if (path.startsWith("misc/gdx/")) return ["editor"];
	if (/^(?:modules\/mono\/|patches\/dotnet-web-kit\/|misc\/scripts\/(?:web_signatures\.cs|dotnet_kit\.sh)$)/.test(path)) return ["csharp"];
	if (path.startsWith("editor/")) return ["editor", "csharp"];
	if (path.startsWith("platform/web/")) return ["web", "csharp"];
	if (/^(?:install\.(?:sh|ps1)|misc\/scripts\/(?:release(?:_all|_name|_plan|_workers)?\.mjs|deuk-build-agent\/[^/]+|godot_build\.mjs|build_agent\.mjs|remote_build\.mjs|dashboard\.mjs|agent_registry(?:\.test)?\.mjs|pair_agent(?:\.test)?\.mjs|agent_release\.sh|agent_tests\/(?:repair-supervisor|dotnet-template)\.sh|release_(?:plan|workers)\.test\.mjs))$/.test(path)) return [];
	return Object.keys(products);
}

export function plan(root, version, base) {
	if (!/^\d+\.\d+\.\d+-\d+\.\d+\.\d+$/.test(base) || base === version) throw Error("Provide a different base release, e.g. 4.8.0-1.0.1");
	const git = (...args) => execFileSync("git", args, { cwd: root, encoding: "utf8" }).trimEnd();
	const result = {};
	for (const [key, prefix] of Object.entries(products)) {
		const tag = prefix + "-" + base;
		git("merge-base", "--is-ancestor", "refs/tags/" + tag, "HEAD");
		const paths = git("diff", "--name-only", "--no-renames", "-z", "refs/tags/" + tag, "HEAD").split("\0").filter(Boolean);
		const changed = paths.filter(path => affected(path).includes(key));
		result[key] = { tag, changed, build: changed.length > 0 || base.split("-")[0] !== version.split("-")[0] };
	}
	return result;
}
