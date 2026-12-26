#!/usr/bin/env bash
# C# 키트 만들기·올리기 (로컬·빌드 에이전트)
#   전제: 이 OS 의 C# 편집기 빌드 완료 (scons target=editor module_mono_enabled=yes)
#   순서: glue 생성 → C# 어셈블리·NuGet → 웹 템플릿(릴리스 dotnet-web-<버전> 에서) → 키트 zip → 릴리스 업로드
#   결과: godot-<버전>-enhanced.dotnet-web.<windows|linux|macos>-<arch>.zip
# 사용: bash misc/scripts/dotnet_kit.sh   (NO_UPLOAD=1 → 업로드 생략)
set -euo pipefail
cd "$(dirname "$0")/../.."
godot=$(python3 -c "import version as v; print(f'{v.major}.{v.minor}.{v.patch}')" 2>/dev/null || python -c "import version as v; print(f'{v.major}.{v.minor}.{v.patch}')")
version="$godot-$(tr -d '[:space:]' < ENHANCED_VERSION)"
tag="dotnet-web-$version"
repo="$(git remote get-url origin | sed -E 's#(\.git)?$##; s#.*github\.com[:/]##')"
# build_assemblies.py = Python 3.10+. macOS 는 시스템 3.9 가 PATH 앞에 올 수 있음 → PATH 전체에서 맞는 버전 고름
py=""
while IFS= read -r c; do
	if "$c" -c 'import sys; sys.exit(sys.version_info < (3, 10))' >/dev/null 2>&1; then py="$c"; break; fi
done < <(type -ap python3 python || true; [ ! -x "$HOME/.local/bin/mise" ] || "$HOME/.local/bin/mise" which python 2>/dev/null)
[ -n "$py" ] || { echo "✘ Python 3.10 이상 없음"; exit 1; }

case "$(uname -s)" in
	MINGW*|MSYS*|CYGWIN*) os=windows ;;
	Darwin) os=macos ;;
	*) os=linux ;;
esac
case "$(uname -m)" in arm64|aarch64) arch=arm64 ;; *) arch=x86_64 ;; esac
plat=$([ "$os" = linux ] && echo linuxbsd || echo "$os")
exe=$(ls bin/godot.$plat.editor.$arch.mono$([ "$os" = windows ] && echo .console.exe) 2>/dev/null | head -1)
[ -n "$exe" ] || { echo "✘ C# 편집기 없음: bin/godot.$plat.editor.$arch.mono*"; exit 1; }
banner=$("$exe" --headless --version | tail -1 | tr -d '\r')
echo "$banner"
if [[ "$banner." != *".enhanced-${version#*-}."* ]]; then
    echo "Mismatched editor: $banner (expected $version)" >&2
    exit 1
fi

if [ -n "${SKIP_ASSEMBLIES:-}" ] && ls bin/nuget/*.nupkg >/dev/null 2>&1; then
	echo "── glue·어셈블리 생략 (SKIP_ASSEMBLIES, 기존 bin/nuget)"
else
	echo "── glue"
	"$exe" --headless --quit --generate-mono-glue modules/mono/glue
	echo "── C# 어셈블리·NuGet"
	rm -rf bin/nuget
	"$py" modules/mono/build_scripts/build_assemblies.py --godot-output-dir=./bin --push-nupkgs-local ./bin/nuget
fi

work="$(mktemp -d)"
name="godot-$version-enhanced.dotnet-web.$os-$arch"
d="$work/$name"; mkdir -p "$d/nuget"
ge_pkg="$godot-ge.$(tr -d '[:space:]' < ENHANCED_VERSION)"
for package in godotEnhancedSharp GodotSharpEditor Godot.NET.Sdk Godot.SourceGenerators; do
	cp "bin/nuget/$package.$ge_pkg.nupkg" "$d/nuget/"
done
cp patches/dotnet-web-kit/{Program.cs,global.json,README.txt,install.sh,install.bat} "$d/"
# 편집기가 템플릿을 찾는 폴더 이름 = 버전에서 커밋 해시를 뺀 것. 설치 스크립트가 읽는다.
printf '%s' "$("$exe" --headless --version | tail -1 | tr -d '\r' | sed -E 's/\.[0-9a-f]{7,40}$//')" > "$d/version.txt"
echo "── 템플릿 폴더 이름: $(cat "$d/version.txt")"
echo "── 웹 템플릿 ($tag)"
pairs=("godot.web.template_release.wasm32.mono.zip:web_mono_release.zip" "godot.web.template_release.wasm32.nothreads.mono.zip:web_mono_nothreads_release.zip" \
	"godot.web.template_debug.wasm32.mono.zip:web_mono_debug.zip" "godot.web.template_debug.wasm32.nothreads.mono.zip:web_mono_nothreads_debug.zip")
# The signed app can be built on a Mac that has no access to draft releases.
# Send only the signed base to the coordinator, which supplies verified templates.
base_only=0
if [[ "$os" == macos && -n "${JOB_DIR:-}" && "${GE_SIGNED_BASE:-}" == 1 ]]; then
    base_only=1
    git rev-parse HEAD > "$d/kit-commit.txt"
fi
if [[ $base_only == 0 ]]; then
for pair in "${pairs[@]}"; do
	# 이 머신이 지금 커밋으로 만든 템플릿이 있으면 그것을 씀 (엔진 버전 문자열의 커밋 해시로 확인)
	if [ -f "bin/${pair%%:*}" ] && unzip -p "bin/${pair%%:*}" godot.wasm | LC_ALL=C grep -a -c "$(git rev-parse HEAD)" >/dev/null; then
		cp "bin/${pair%%:*}" "$d/${pair##*:}"; echo "  ${pair##*:} (이 머신의 빌드)"; continue
	fi
	ok=""
	for try in 1 2 3 4; do
		if gh release download "$tag" -R "$repo" -p "${pair%%:*}" -D "$work" --clobber 2>"$work/gh.err"; then ok=1; break; fi
		# gh 로그인이 풀린 머신: 공개된 릴리스는 로그인 없이 받음
		if curl -fsSL "https://github.com/$repo/releases/download/$tag/${pair%%:*}" -o "$work/${pair%%:*}" 2>/dev/null; then ok=1; break; fi
		sleep 5 # 네트워크(TLS) 일시 오류 재시도
	done
	if [ -n "$ok" ]; then mv "$work/${pair%%:*}" "$d/${pair##*:}"; echo "  ${pair##*:}"; else echo "  (없음: ${pair%%:*}) $(head -1 "$work/gh.err")"; fi
    if [[ ! -s "$d/${pair##*:}" ]]; then
        echo "Missing requested template: ${pair%%:*}" >&2
        exit 1
    fi
done
[ -f "$d/web_mono_release.zip" ] || { echo "✘ 웹 릴리스 템플릿 없음 ($tag)"; exit 1; }
# Do not ship a template from a pre-GE binding build under a new name.
"$py" - "$d" "ge-$version" "$(git rev-parse HEAD)" <<'PY'
from pathlib import Path
import sys
import xml.etree.ElementTree as ET
import zipfile
for template in Path(sys.argv[1]).glob("web_*.zip"):
    with zipfile.ZipFile(template) as z:
        if sys.argv[3].encode() not in z.read("godot.wasm"):
            raise SystemExit(f"Wrong GE commit in {template.name}")
        props = ET.fromstring(z.read("godotEnhancedSharp.props"))
        if props.findtext("PropertyGroup/GodotEnhancedIdentity") != sys.argv[2]:
            raise SystemExit(f"Wrong GE version in {template.name}")
PY
fi

# Incremental editor builds can leave older SDK feeds and legacy API files behind.
stage_managed() {
	"$py" - "$1" "$d/nuget" <<'PY'
from pathlib import Path
import shutil
import sys

dest, feed = map(Path, sys.argv[1:])
source = Path("bin/GodotSharp")


def ignore(folder, names):
    relative = Path(folder).relative_to(source)
    if relative == Path("Tools"):
        return ["nupkgs"]
    if relative.parent == Path("Api"):
        return [name for name in names if name.startswith("GodotSharp.")]
    return []


shutil.copytree(source, dest, ignore=ignore)
shutil.copytree(feed, dest / "Tools/nupkgs")
PY
}

if [ "$os" = macos ]; then
	app="$d/Godot.app"
	cp -R misc/dist/macos_tools.app "$app"
	mkdir -p "$app/Contents/MacOS"
	cp "$exe" "$app/Contents/MacOS/Godot"; chmod +x "$app/Contents/MacOS/Godot"
	stage_managed "$app/Contents/Resources/GodotSharp"
	codesign --force --deep --sign - "$app"
	(cd "$work" && ditto -c -k --keepParent "$name" "$name.zip")
else
	cp bin/godot.$plat.editor.$arch.mono* "$d/"
	rm -f "$d"/*.pdb "$d"/*.lib "$d"/*.exp
	stage_managed "$d/GodotSharp"
	if [ "$os" = windows ]; then (cd "$work" && powershell -NoProfile -Command "Compress-Archive -Path '$name' -DestinationPath '$name.zip' -Force"); else (cd "$work" && zip -qr -9 "$name.zip" "$name"); fi
fi
ls -la "$work/$name.zip"

if [[ $base_only == 1 ]]; then
    mv "$work/$name.zip" "$JOB_DIR/$name.base.zip"
    exit 0
fi
if [ -z "${NO_UPLOAD:-}" ]; then
	gh release view "$tag" -R "$repo" >/dev/null 2>&1 || gh release create "$tag" --draft -R "$repo" --target "$(git rev-parse HEAD)" \
		--title "$(node misc/scripts/release_name.mjs dotnet-web title)" --notes "$(node misc/scripts/release_name.mjs dotnet-web notes)" || true
	# GitHub 접속이 간헐적으로 시간 초과 → 업로드는 여러 번 시도 (--clobber 라 다시 올려도 같음)
	# 로그인 만료(401)는 다시 해도 같음 → 바로 그만둠
	upload_retry() {
		local i
		for i in 1 2 3 4 5 6; do
			gh release upload "$@" --clobber && return 0
			echo "[release] 업로드 실패 ($i/6)" >&2
			gh api user --silent 2>&1 | grep -q "HTTP 401" && return 1
			sleep 5
		done
		return 1
	}
	if upload_retry "$tag" -R "$repo" "$(node misc/scripts/release_name.mjs dotnet-web asset "$work/$name.zip")"; then
		echo "✔ 올림: $tag/$name.zip"
	elif [ -n "${JOB_DIR:-}" ]; then
		# 빌드 에이전트의 GitHub 로그인이 풀렸어도 키트는 버리지 않음 → 요청한 PC 가 받아 올림 (release_all.mjs)
		mv "$work/$name.zip" "$JOB_DIR/"
		echo "⚠ 업로드 못 함 → 요청한 PC 로 돌려줌: $name.zip (원인은 위 gh 오류)"
	else
		exit 1
	fi
fi
