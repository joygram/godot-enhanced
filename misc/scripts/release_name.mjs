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
if (!/^\d+\.\d+\.\d+$/.test(enhanced)) throw Error("Invalid ENHANCED_VERSION");
export const releaseVersion = ["major", "minor", "patch"].map(pick).join(".") + "-" + enhanced;
const godot = [pick("major"), pick("minor"), ...(pick("patch") === "0" ? [] : [pick("patch")])].join(".");
const INSTALL = "https://github.com/joygram/godot-enhanced#install";

const KINDS = {
	"editor": ["Editors and GDX", "Desktop editors with the GDX CLI and agent skills. One download per computer."],
	"web-template": ["Web templates", "GDScript web export templates: static SQLite or GDExtension (dlink), with or without threads."],
	"dotnet-web": ["C# editors and web templates", "C# editor, godotEnhancedSharp, NuGet packages, Mono Web templates for single-threaded and multithreaded Debug and Release builds. [C# performance and usage](https://github.com/joygram/godot-enhanced#csharp-en) · [C# 성능과 사용법](https://github.com/joygram/godot-enhanced#csharp-ko)"],
};

// 설치기는 파일명으로 다운로드하므로 GitHub 표시 이름만 지정.
export function releaseAsset(kind, file) {
	const label = (text) => `${file}#${text} - Godot Enhanced ${enhanced}.${name.split(".").pop()}`;
	const name = file.split(/[\\/]/).pop();
	const platforms = { windows: "Windows", linuxbsd: "Linux", linux: "Linux", macos: "macOS" };
	const architectures = { x86_64: "x64", arm64: "ARM64", universal: "Universal" };
	if (kind === "editor" && name.endsWith(".export_templates.tpz")) return label("Export Templates");
	const desktop = kind === "editor"
		? name.match(/-enhanced\.(windows|linuxbsd|macos)\.editor\.(x86_64|arm64|universal)\.zip$/)
		: kind === "dotnet-web" && name.match(/-enhanced\.dotnet-web\.(windows|linux|macos)-(x86_64|arm64|universal)\.zip$/);
	if (desktop) {
		const product = kind === "editor" ? "Editor" : "C# Kit";
		return label(`${product} - ${platforms[desktop[1]]} ${architectures[desktop[2]]}`);
	}
	const threads = name.includes(".nothreads.") ? "single-threaded" : "multi-threaded";
	const managed = name.match(/^godot\.web\.template_(release|debug)\.wasm32(?:\.nothreads)?\.(mono|coreclr|coreclr12)\.zip$/);
	if (kind === "dotnet-web" && managed) {
		return label(`C# Web - ${managed[2]} - ${managed[1] === "debug" ? "Debug" : "Release"} - ${threads}`);
	}
	if (kind === "web-template" && /^godot\.web\.template_release\.wasm32(?:\.nothreads)?(?:\.dlink)?\.zip$/.test(name)) {
		return label(`Web - ${name.includes(".dlink.") ? "GDExtension" : "SQLite"} - ${threads}`);
	}
	return file;
}

export function releaseName(kind) {
	if (!KINDS[kind]) throw new Error(`알 수 없는 릴리스 종류: ${kind} (가능: ${Object.keys(KINDS).join(", ")})`);
	const [what, about] = KINDS[kind];
	return {
		title: `${what} • Godot Enhanced ${enhanced} (Godot ${godot})`,
		notes: `${about}\n\n[Changes](https://github.com/joygram/godot-enhanced/blob/${kind}-${releaseVersion}/ENHANCED_HISTORY.md) · [Install](${INSTALL})`,
	};
}

if (process.argv[1] && resolve(process.argv[1]) === here) {
	const [kind, field = "title"] = process.argv.slice(2);
	console.log(field === "asset" ? releaseAsset(kind, process.argv[4]) : releaseName(kind)[field]);
}
