// 엔진에 든 에이전트 스킬. 원본은 ../skills 하나, 에이전트 폴더에는 원본을 불러오는 연결 파일만 둔다.
import { existsSync, mkdirSync, readdirSync, readFileSync, writeFileSync } from "node:fs";
import { homedir } from "node:os";
import { dirname, join, resolve } from "node:path";
import { fileURLToPath } from "node:url";
import { GdxError } from "./session.mjs";

const SOURCE = resolve(dirname(fileURLToPath(import.meta.url)), "..", "skills");
const MARK = "<!-- written by: gdx skill install -->";
// 에이전트가 스킬을 찾는 폴더. 저장소와 사용자 홈에서 같은 이름을 쓴다.
const AGENTS = { claude: join(".claude", "skills"), codex: join(".agents", "skills") };

export function listSkills() {
	return readdirSync(SOURCE).map((name) => ({ name, description: /^description: (.+)$/m.exec(readSkill(name))[1].trim() }));
}

export function readSkill(name) {
	if (!/^[\w-]+$/.test(name ?? "") || !existsSync(join(SOURCE, name, "SKILL.md"))) {
		throw new GdxError("usage", `no skill "${name}". See: gdx skill list`);
	}
	return readFileSync(join(SOURCE, name, "SKILL.md"), "utf8");
}

// 에이전트는 시작한 폴더에서 저장소 뿌리까지 찾으므로 뿌리에 둔다.
function repositoryRoot(from) {
	for (let dir = from; dirname(dir) !== dir; dir = dirname(dir)) if (existsSync(join(dir, ".git"))) return dir;
	return from;
}

export function foundAgents() {
	const homes = { claude: [".claude"], codex: [".codex", ".agents"] };
	return Object.keys(AGENTS).filter((agent) => homes[agent].some((dir) => existsSync(join(homedir(), dir))));
}

// options: user = 이 컴퓨터의 모든 프로젝트, agents = ["claude", "codex"], command = gdx.mjs 의 실제 경로.
// 쓴 파일 목록을 돌려준다.
export function installSkills(project, options = {}) {
	// 새 명령은 이미 켜진 터미널의 PATH 에 없다. 저장소에 올라가는 파일에는 이 컴퓨터의 경로를 적지 않는다.
	const fallback = options.command ? `If the \`gdx\` command is not found, use \`node "${options.command.replaceAll("\\", "/")}"\` in its place.\n` : "";
	const root = options.user ? homedir() : repositoryRoot(project);
	const files = [];
	for (const agent of options.agents ?? Object.keys(AGENTS)) {
		if (!AGENTS[agent]) throw new GdxError("usage", `unknown agent: ${agent}. Known: ${Object.keys(AGENTS).join(", ")}`);
		for (const { name, description } of listSkills()) {
			const file = join(root, AGENTS[agent], name, "SKILL.md");
			if (existsSync(file) && !readFileSync(file, "utf8").includes(MARK)) {
				throw new GdxError("failed", `not written by gdx, left as it is: ${file}`);
			}
			files.push({ file, text: `---\nname: ${name}\ndescription: ${description}\n---\n\n${MARK}\n\nRun \`gdx skill show ${name}\` and follow its output. It always matches the installed engine.\n${fallback}` });
		}
	}
	// 전부 확인한 뒤에 쓴다. 중간에 막혀 반만 설치되는 일이 없다.
	for (const { file, text } of files) {
		mkdirSync(dirname(file), { recursive: true });
		writeFileSync(file, text);
	}
	return files.map(({ file }) => file);
}
