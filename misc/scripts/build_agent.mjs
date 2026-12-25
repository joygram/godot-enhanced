// Keep the installed service entry point stable across upgrades.
import { serve } from "./deuk-build-agent/server.mjs";
import { build } from "./godot_build.mjs";
import { fileURLToPath } from "node:url";

serve({
	root: fileURLToPath(new URL("../../", import.meta.url)),
	build,
	watch: [fileURLToPath(import.meta.url), new URL("./godot_build.mjs", import.meta.url)],
});
