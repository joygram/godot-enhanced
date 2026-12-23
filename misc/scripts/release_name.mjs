// 릴리스 제목과 설명의 정본. release.mjs, agent_release.sh, dotnet_kit.sh, GitHub 워크플로가 함께 쓴다.
// 사용: node misc/scripts/release_name.mjs <editor|web-template|dotnet-web> <title|notes>
import { readFileSync } from "node:fs";
import { dirname, join, resolve } from "node:path";
import { fileURLToPath } from "node:url";

const here = fileURLToPath(import.meta.url);
const root = resolve(dirname(here), "..", "..");
const source = readFileSync(join(root, "version.py"), "utf8");
const pick = (key) => source.match(new RegExp(`^${key}\\s*=\\s*(\\d+)`, "m"))[1];
const enhanced = readFileSync(join(root, "ENHANCED_VERSION"), "utf8").trim();
const godot = [pick("major"), pick("minor"), ...(pick("patch") === "0" ? [] : [pick("patch")])].join(".");
const INSTALL = "https://github.com/joygram/godot-enhanced#install";

const KINDS = {
	"editor": ["Editors and GDX", "Desktop editors with the GDX CLI and agent skills. One download per computer."],
	"web-template": ["Web templates", "GDScript web export templates: static SQLite or GDExtension (dlink), with or without threads."],
	"dotnet-web": ["C# editors and web templates", "C# (.NET 11) editor, GodotSharp, NuGet packages and web templates in one kit per platform."],
};

// 설치기는 파일명으로 다운로드하므로 GitHub 표시 이름만 지정.
export function releaseAsset(kind, file) {
	if (kind !== "web-template") return file;
	const match = file.match(/(?:^|[\\/])godot\.web\.template_release\.wasm32(\.nothreads)?(\.dlink)?\.zip$/);
	if (!match) throw new Error(`Unknown web template: ${file}`);
	const runtime = match[2] ? "GDExtension" : "SQLite";
	const threads = match[1] ? "single-threaded" : "multi-threaded";
	return `${file}#Godot Enhanced ${enhanced} - Web - ${runtime} - ${threads}.zip`;
}

export function releaseName(kind) {
	if (!KINDS[kind]) throw new Error(`알 수 없는 릴리스 종류: ${kind} (가능: ${Object.keys(KINDS).join(", ")})`);
	const [what, about] = KINDS[kind];
	return {
		title: `Godot Enhanced ${enhanced} • ${what} for Godot ${godot}`,
		notes: `${about}\n\nThe installer picks the right files for this computer: ${INSTALL}`,
	};
}

if (process.argv[1] && resolve(process.argv[1]) === here) {
	const [kind, field = "title"] = process.argv.slice(2);
	console.log(field === "asset" ? releaseAsset(kind, process.argv[4]) : releaseName(kind)[field]);
}
