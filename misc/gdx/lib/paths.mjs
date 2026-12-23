// gdx 의 경로는 전부 여기서 만든다. 다른 파일에서 구분자를 바꾸지 않는다.
import { existsSync } from "node:fs";
import { dirname, isAbsolute, join, posix, relative, resolve, sep } from "node:path";
import { fileURLToPath } from "node:url";

export const GDX = resolve(fileURLToPath(new URL("..", import.meta.url)));
export const COMMAND = join(GDX, "gdx.mjs");
export const SKILLS = join(GDX, "skills");
export const UI = join(GDX, "ui");
// 설치본과 배포 묶음에 함께 넣는 것. dev.mjs 와 release.mjs 가 읽는다.
export const BUNDLE = ["gdx.mjs", "lib", "skills", "ui"];

// 셸, 고도, 웹 주소가 함께 읽는 표기.
export const portable = (path) => path.split(sep).join(posix.sep);

export function resPath(project, file) {
	const inside = relative(project, file);
	return isAbsolute(inside) || inside.split(sep)[0] === ".." ? null : `res://${portable(inside)}`;
}

// .gdignore 가 있는 폴더 아래의 그림은 엔진이 가져오지 않는다.
export function isIgnored(project, file) {
	for (let folder = dirname(file); relative(project, folder); folder = dirname(folder)) if (existsSync(join(folder, ".gdignore"))) return true;
	return false;
}

export const resFile = (project, path) => join(project, path.slice("res://".length));

export const sessionsDir = (project) => join(project, ".godot", "gdx");
