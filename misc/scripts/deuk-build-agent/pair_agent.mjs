import { dirname } from "node:path";
import { mkdirSync } from "node:fs";
import { once } from "node:events";
import { createServer } from "node:http";
import { execFileSync } from "node:child_process";
import { existsSync, readFileSync, renameSync, rmSync, writeFileSync } from "node:fs";
import { isIPv4 } from "node:net";
import { randomUUID } from "node:crypto";

export function saveAgent(file, alias, address, token) {
	if (!/^linux_[a-z0-9_]+$/.test(alias) || !isIPv4(address) || !/^[a-f0-9]{48}$/i.test(token))
		throw Error("Invalid Linux agent registration");
	const prefix = "BUILD_AGENT_" + alias.toUpperCase();
	const original = existsSync(file) ? readFileSync(file, "utf8") : "";
	const newline = original.includes("\r\n") ? "\r\n" : "\n";
	let next = original;
	for (const [suffix, value] of [["HOST", address], ["TOKEN", token]]) {
		const key = prefix + "_" + suffix;
		const entry = new RegExp(`^[ \\t]*${key}[ \\t]*=[^\\r\\n]*`, "gm");
		if (next.match(entry)?.length > 1) throw Error("Duplicate key " + key);
		if (entry.test(next)) next = next.replace(entry, key + "=" + value);
		else next += (next && !next.endsWith("\n") ? newline : "") + key + "=" + value + newline;
	}
	if (file.endsWith(".json")) {
		const entries = original ? JSON.parse(original) : {};
		entries[alias] = { host: address, token };
		next = JSON.stringify(entries, null, 2) + "\n";
	}
	mkdirSync(dirname(file), { recursive: true, mode: 0o700 });
	const tmp = file + "." + randomUUID() + ".tmp";
	try {
		writeFileSync(tmp, next, { mode: 0o600, flag: "wx" });
		renameSync(tmp, file);
	} finally {
		rmSync(tmp, { force: true });
	}
}

export async function pairLinux(file, alias, hostname, port = 8790) {
	if (!/^linux_[a-z0-9_]+$/.test(alias) || !/^[a-z0-9-]+$/i.test(hostname)) throw Error("Use --pair linux_NAME HOST");
	const net = JSON.parse(execFileSync("tailscale", ["status", "--json"], { encoding: "utf8" }));
	const matches = Object.values(net.Peer).filter(p => p.HostName.toLowerCase() === hostname.toLowerCase());
	if (matches.length !== 1 || !matches[0].Online) throw Error("Expected one online Tailscale peer");
	const local = net.Self.TailscaleIPs.find(isIPv4);
	const peer = matches[0].TailscaleIPs.find(isIPv4);
	if (!local || !peer) throw Error("Tailscale IPv4 required");
	const path = "/pair/" + randomUUID();
	await receiveAgent({ local, peer, path, port, hostname, file, alias });
}

export async function receiveAgent({ local, peer, path, port, hostname, file, alias }, onReady) {
	let active = false;
	const server = createServer({ requestTimeout: 10000, headersTimeout: 5000 }, async (req, res) => {
		res.setHeader("Connection", "close");
		if (req.socket.remoteAddress !== peer || req.method !== "POST" || req.url !== path)
			return res.writeHead(403).end();
		if (active) return res.writeHead(409).end();
		active = true;
		try {
			let token = "";
			for await (const chunk of req) {
				token += chunk;
				if (token.length > 128) return res.writeHead(413).end();
			}
			token = token.trim();
			if (!/^[a-f0-9]{48}$/i.test(token)) return res.writeHead(400).end("Expected an agent-generated token\n");
			const reply = await fetch(`http://${peer}:${port}/info`, {
				headers: { Authorization: "Bearer " + token }, redirect: "error", signal: AbortSignal.timeout(5000)
			});
			if (!reply.ok) return res.writeHead(401).end("Agent authentication failed\n");
			const info = await reply.json();
			if (info.platform !== "linux" || info.arch !== "x64" || info.host.split(".")[0].toLowerCase() !== hostname.toLowerCase())
				return res.writeHead(422).end("Agent identity mismatch\n");
			saveAgent(file, alias, peer, token);
			console.log("Registered " + alias + " (" + hostname + ")");
			res.end("Registered " + hostname + "\n");
			server.close();
			clearTimeout(expire);
		} catch {
			res.writeHead(503).end("Check agent service and local configuration, then retry\n");
		} finally {
			active = false;
		}
	});
	const expire = setTimeout(() => { server.close(); process.exitCode = 1; }, 30 * 60 * 1000);
	server.listen(0, local, () => {
		if (onReady) return onReady(server);
		console.log(`sed -n 's/^BUILD_AGENT_TOKEN=//p' "$(if test -f ~/.config/deuk-build-agent/agent.env; then echo ~/.config/deuk-build-agent/agent.env; else echo ~/.config/godot-enhanced/agent.env; fi)" | curl --noproxy '*' --fail-with-body --data-binary @- http://${local}:${server.address().port}${path}`);
	});
	try {
		await once(server, "close");
	} finally {
		clearTimeout(expire);
	}
}
