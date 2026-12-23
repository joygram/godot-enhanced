#!/usr/bin/env bash
# 에이전트 릴리스 업로드: JOB_DIR 의 빌드 산출물 → GitHub 릴리스 <kind>-<Godot>-<ENHANCED_VERSION>
# 사용: JOB_DIR=<작업 폴더> bash misc/scripts/agent_release.sh <editor|web-template|dotnet-web>
# 필요: gh auth login
set -euo pipefail
kind="$1"
cd "$(dirname "$0")/../.."
godot=$(python3 -c "import version as v; print(f'{v.major}.{v.minor}.{v.patch}')")
version="$godot-$(tr -d '[:space:]' < ENHANCED_VERSION)"
tag="$kind-$version"
sha=$(git rev-parse HEAD)
host=$(hostname -s)

# 업로드 대상: 실행 파일·zip 을 플랫폼 이름 붙인 zip 으로 묶음
out="$JOB_DIR/upload"; rm -rf "$out"; mkdir -p "$out"
for f in "$JOB_DIR"/*; do
	name=$(basename "$f")
	case "$name" in
		*.zip) cp "$f" "$out/" ;;
		godot.web.*|godot.side.web.*) continue ;; # 웹은 템플릿 zip 만 (js·wasm 낱개 제외)
		godot.*editor*|godot.*template*)
			case "$name" in *.o|*.a|*.lib|*.exp|*.pdb|*.console.exe) continue ;; esac
			# CI 와 같은 이름: godot-<버전>-enhanced.<platform>.<target>.<arch>.zip (Windows 는 .console.exe 도 함께)
			base="${name%.exe}"; base="${base#godot.}"
			files=("$name"); [ -f "$JOB_DIR/${name%.exe}.console.exe" ] && files+=("${name%.exe}.console.exe")
			archive="$out/godot-$version-enhanced.$base.zip"
			(cd "$JOB_DIR" && zip -q -9 "$archive" "${files[@]}")
			if [[ "$name" == *editor* ]]; then bash misc/scripts/zip_gdx.sh "$archive"; fi ;;
	esac
done
ls "$out"/* >/dev/null 2>&1 || { echo "[release] 올릴 산출물 없음"; exit 1; }

# origin 저장소로 고정 (gh 가 포크를 상위 저장소로 해석하는 것 방지)
repo="$(git remote get-url origin | sed -E 's#(\.git)?$##; s#.*github\.com[:/]##')"
gh release view "$tag" -R "$repo" >/dev/null 2>&1 || gh release create "$tag" --draft -R "$repo" --target "$sha" \
	--title "$(node misc/scripts/release_name.mjs "$kind" title)" --notes "$(node misc/scripts/release_name.mjs "$kind" notes)" || true
# GitHub 접속이 간헐적으로 시간 초과 → 업로드는 여러 번 시도 (--clobber 라 다시 올려도 같음)
upload_retry() { local i; for i in 1 2 3 4 5 6; do gh release upload "$@" --clobber && return 0; echo "[release] 업로드 실패 ($i/6)" >&2; sleep 5; done; return 1; }
assets=()
for file in "$out"/*; do
	assets+=("$(node misc/scripts/release_name.mjs "$kind" asset "$file")")
done
upload_retry "$tag" -R "$repo" "${assets[@]}"
echo "[release] ✔ $tag ← $(ls "$out" | tr '\n' ' ') ($host, ${sha:0:10})"
