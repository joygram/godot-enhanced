import { existsSync, readFileSync } from "node:fs";
import { homedir } from "node:os";
import { join } from "node:path";


export const envFile = join(process.cwd(), ".env");
export const registryFile = join(homedir(), ".config", "deuk-build-agent", "agents.json");
const legacyFile = join(homedir(), ".config", "godot-enhanced", "agents.json");
const keyOf = alias => alias.toUpperCase().replace(/[^A-Z0-9]/g, "_");

// Reload on every dashboard poll so an authenticated pairing appears immediately.
export function agentRegistry(file = envFile, legacy = legacyFile, env = process.env) {
	const settings = {};
	if (existsSync(file)) for (const line of readFileSync(file, "utf8").split(/\r?\n/)) {
		const m = line.match(/^\s*(BUILD_AGENT_[A-Z0-9_]+)\s*=\s*(.*?)\s*$/);
		if (m) settings[m[1]] = m[2].replace(/^(['"])(.*)\1$/, "$2");
	}
	for (const [k, v] of Object.entries(env)) if (k.startsWith("BUILD_AGENT_")) settings[k] = v;
	// Point BUILD_AGENTS_FILE and DeukPack's DEUKPACK_AGENTS_FILE at the same private JSON.
	const path = env.BUILD_AGENTS_FILE || registryFile;
	const shared = env.BUILD_AGENTS_FILE || existsSync(path) ? JSON.parse(readFileSync(path, "utf8")) : {};
	for (const entry of Object.values(shared)) {
		if (typeof entry?.host !== "string" || !entry.host || typeof entry.token !== "string" || !entry.token) throw Error("Invalid shared agent entry");
	}
	const entries = { ...(existsSync(legacy) ? JSON.parse(readFileSync(legacy, "utf8")) : {}), ...shared };
	for (const alias of Object.keys(entries)) {
		if (!/^[a-zA-Z0-9_.-]+$/.test(alias)) throw Error("Invalid agent alias");
	}
	const aliases = Object.keys(settings).sort().flatMap(k => {
		const match = k.match(/^BUILD_AGENT_(\w+)_HOST$/);
		return match && settings[k] ? [match[1].toLowerCase()] : [];
	});
	for (const alias of Object.keys(shared).sort()) if (!aliases.includes(alias)) aliases.push(alias);
	function get(alias) {
		const key = "BUILD_AGENT_" + keyOf(alias);
		const entry = entries[alias];
		if (Object.hasOwn(shared, alias) && !env[key + "_HOST"] && !env[key + "_TOKEN"]) {
			return { alias, address: entry.host, token: entry.token };
		}
		const address = env[key + "_HOST"] || (env[key + "_TOKEN"] && shared[alias]?.host) || settings[key + "_HOST"] || entry?.host || alias;
		const saved = typeof entry === "string" ? entry : entry?.token;
		const token = env[key + "_TOKEN"] || (!shared[alias] && settings[key + "_TOKEN"]) || (address === (entry?.host || alias) && saved)
			|| settings.BUILD_AGENT_TOKEN;
		return { alias, address, token };
	}
	function list() {
		const items = [];
		for (const alias of [...aliases, ...Object.keys(entries)]) {
			const a = get(alias);
			if (a.token && !items.some(b => a.address === b.address || (a.token === b.token && !aliases.includes(alias)))) items.push(a);
		}
		return items;
	}
	return { port: settings.BUILD_AGENT_PORT || 8790, get, list, aliases };
}
