import { fileURLToPath } from "node:url";
process.chdir(fileURLToPath(new URL("../../", import.meta.url)));
await import("./deuk-build-agent/dashboard.mjs");
