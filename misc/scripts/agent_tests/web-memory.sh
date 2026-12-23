#!/usr/bin/env bash
# 웹 메모리 검사: 이 머신의 에디터 + GDScript 웹 템플릿으로 시험 프로젝트를 내보내 headless Chrome 에서 측정
# 시험 프로젝트 = 서로 참조하는 GDScript 200개 (파서 해제 패치 효과가 드러나는 구조)
# 필요: bin/godot.*editor*, bin/godot.web.template_release.wasm32.nothreads.zip, Chrome, node
# 결과: $JOB_DIR/web-memory.json, web-memory.png
set -euo pipefail
cd "$(dirname "$0")/../../.."
# Windows Git Bash 는 /d/... 로 답해 편집기가 템플릿을 못 찾음 → D:/... 로
root=$(pwd -W 2>/dev/null || pwd)
editor=$(ls -t bin/godot.*editor* 2>/dev/null | grep -v '\.\(zip\|o\|a\)$' | head -1 || true)
template=$(ls -t bin/godot.web.template_release.wasm32.nothreads.zip 2>/dev/null | head -1 || true)
[ -n "$editor" ] || { echo "✘ 에디터 없음 (target=editor 먼저 빌드)"; exit 1; }
[ -n "$template" ] || { echo "✘ 웹 템플릿 없음 (platform=web target=template_release threads=no 먼저 빌드)"; exit 1; }
chmod +x "$editor"
echo "에디터: $editor"; echo "템플릿: $template"

proj="$JOB_DIR/web-project"
. misc/scripts/agent_tests/lib/gdscript-project.sh
make_gdscript_project "$proj" 200
"$editor" --headless --path "$proj" --import >/dev/null 2>&1 || true

# 내보내기 + 브라우저 측정. $1 = 템플릿, $2 = extensions_support(dlink), $3 = 결과 이름,
# $4 = thread_support (기본 false), $5 = script_export_mode (기본 2 압축 토큰, 3 사전 빌드)
run_variant() {
	local tpl=$1 ext=$2 tag=$3 threads=${4:-false} mode=${5:-2} o="$JOB_DIR/web-out-$3"
	rm -rf "$o"; mkdir -p "$o"
	cat > "$proj/export_presets.cfg" <<EOF
[preset.0]
name="Web"
platform="Web"
runnable=true
export_filter="all_resources"
include_filter=""
exclude_filter=""
export_path=""
script_export_mode=$mode
[preset.0.options]
custom_template/debug=""
custom_template/release="$root/$tpl"
variant/extensions_support=$ext
variant/thread_support=$threads
vram_texture_compression/for_desktop=true
html/export_icon=false
compression/precompress=true
EOF
	"$editor" --headless --path "$proj" --export-release Web "$o/index.html" 2>&1 | grep -E '^(ERROR|WARNING: .*export)' || true
	[ -f "$o/index.wasm" ] || { echo "✘ [$tag] 내보내기 실패"; exit 1; }
	# compression/precompress: .pck·.wasm(·.side.wasm) 이 gzip 서명(1f8b)으로 시작 → 브라우저 부팅 = 로더 해제 검증
	local files="index.wasm index.pck"
	[ "$ext" = true ] && files="$files index.side.wasm"
	for f in $files; do
		[ "$(head -c2 "$o/$f" | od -An -tx1 | tr -d ' \n')" = "1f8b" ] || { echo "✘ [$tag] $f 미압축"; exit 1; }
		echo "[$tag] precompress: $f $(stat -c%s "$o/$f") B"
	done
	if ! node misc/scripts/web_memory.mjs "$o" "${WEB_MEMORY_SECONDS:-30}" "$JOB_DIR/web-memory-$tag.json"; then
		echo "✘ [$tag] 브라우저 오류:"
		node -e "const j=require(process.argv[1]);console.log(JSON.stringify(j.errors,null,1).slice(0,3000))" "$JOB_DIR/web-memory-$tag.json" || true
		exit 1
	fi
	echo "✔ [$tag] web-memory 통과"
}

# 템플릿 행렬: {static, dlink} × {싱글, 멀티 스레드} × {모드 2 토큰, 모드 3 사전 빌드}
# 칸마다 따로 판정 (한 칸 실패해도 나머지 계속), 끝에 표. 템플릿이 bin 에 없으면 그 칸 생략.
results=()
cell() {
	local tpl_name=$1 ext=$2 threads=$3 mode=$4 tag=$5
	local tpl; tpl=$(ls -t "bin/$tpl_name" 2>/dev/null | head -1 || true)
	if [ -z "$tpl" ]; then results+=("$tag: 생략 (템플릿 없음)"); return 0; fi
	if ( run_variant "$tpl" "$ext" "$tag" "$threads" "$mode" ); then results+=("$tag: ✔"); else results+=("$tag: ✘"); fail=1; fi
}
fail=0
for mode in 2 3; do
	cell godot.web.template_release.wasm32.nothreads.zip false false $mode "static-single-m$mode"
	cell godot.web.template_release.wasm32.zip false true $mode "static-multi-m$mode"
	cell godot.web.template_release.wasm32.nothreads.dlink.zip true false $mode "dlink-single-m$mode"
	cell godot.web.template_release.wasm32.dlink.zip true true $mode "dlink-multi-m$mode"
done
echo "── 행렬 결과"
printf '  %s\n' "${results[@]}"
exit $fail
