#!/usr/bin/env bash
# 진단: C# 웹 템플릿의 콜백 표 (.NET 런타임 묶음 → 다듬은 어셈블리 → 생성된 표 → 객체 → 템플릿)
cd "$(dirname "$0")/../../.."
pack=modules/mono/runtime/GetRuntimePack
row() {
	echo "$(stat -c '%y %s' "$1" | cut -c1-19,36-) TimerHandler=$(grep -a -c TimerHandler "$1") $1"
}
echo "── CoreLib"
dotnet --version
cat $pack/bin/browser-wasm/runtime-pack-dir.txt
{ ls -d "$HOME"/.dotnet/packs/*browser-wasm*/*; find "$HOME/.dotnet/packs" "$HOME/.nuget/packages" -path '*browser-wasm*' -name System.Private.CoreLib.dll; find $pack -name 'System.Private.CoreLib.*'; } 2>/dev/null | while read -r f; do
	if [ -f "$f" ]; then row "$f"; else echo "$f"; fi
done
echo "── 생성된 표 (flavor: $(cat $pack/obj/Release/flavor.txt 2>/dev/null))"
find $pack/obj $pack/bin -name 'pinvoke-table.h' -o -name 'wasm_m2n_invoke.g.h' | while read -r f; do row "$f"; done
find $pack/obj -name 'pinvoke-table.h' -exec grep -n 'wasm_native_to_interp\|UnmanagedCallersOnly\|export_name' {} + | cut -c1-220 | head -30
echo "── 객체"
find bin/obj -name '*pinvoke*.o' | while read -r f; do row "$f"; done
echo "── 템플릿"
for f in bin/godot.web.*.mono.wasm; do row "$f"; done
exit 0
