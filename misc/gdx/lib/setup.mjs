// 엔진 설치의 마지막 단계: gdx 명령을 만들고, 이 컴퓨터에 있는 에이전트에 스킬을 알린다. 설치기 세 곳이 함께 쓴다.
import { chmodSync, mkdirSync, rmSync, symlinkSync, writeFileSync } from "node:fs";
import { join, resolve } from "node:path";
import { fileURLToPath } from "node:url";
import { foundAgents, installSkills } from "./skills.mjs";

const COMMAND = fileURLToPath(new URL("../gdx.mjs", import.meta.url));

export function setup(bin) {
	const dir = resolve(bin);
	const command = join(dir, "gdx");
	mkdirSync(dir, { recursive: true });
	rmSync(command, { force: true });
	if (process.platform === "win32") {
		writeFileSync(`${command}.cmd`, `@node "${COMMAND}" %*\r\n`);
		writeFileSync(command, `#!/bin/sh\nexec node "${COMMAND.replaceAll("\\", "/")}" "$@"\n`); // Git Bash 는 .cmd 를 못 찾는다.
	} else {
		chmodSync(COMMAND, 0o755);
		symlinkSync(COMMAND, command);
	}
	return [command, ...installSkills(null, { user: true, agents: foundAgents(), command: COMMAND })];
}
