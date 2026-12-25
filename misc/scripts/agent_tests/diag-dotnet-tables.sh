#!/usr/bin/env bash
# 진단: C# 웹 템플릿의 콜백 표 (생성된 표 ↔ 컴파일된 객체 ↔ 템플릿)
cd "$(dirname "$0")/../../.."
pack=modules/mono/runtime/GetRuntimePack
echo "── 생성된 표 (flavor: $(cat $pack/obj/Release/flavor.txt 2>/dev/null))"
find $pack/obj $pack/bin -name 'pinvoke-table.h' -o -name 'wasm_m2n_invoke.g.h' | while read -r f; do
	echo "$(stat -c '%y %s' "$f") TimerHandler=$(grep -c TimerHandler "$f") ExecuteTimer=$(grep -c SystemJS_ExecuteTimerCallback "$f") $f"
done
echo "── 생성된 내보내기"
find $pack/obj -name 'pinvoke-table.h' -exec grep -n -A3 'TimerHandler\|SystemJS_Execute' {} + | head -40
echo "── 객체"
find bin/obj -name '*pinvoke*.o' | while read -r f; do
	echo "$(stat -c '%y %s' "$f") TimerHandler=$(grep -a -c TimerHandler "$f") $f"
done
echo "── 템플릿"
for f in bin/godot.web.*.mono.wasm; do
	echo "$(stat -c '%y %s' "$f") TimerHandler=$(grep -a -c TimerHandler "$f") $f"
done
echo "── SCons 의존 기록"
python3 - <<'PY'
import glob, SCons.SConsign as s
for path in glob.glob(".sconsign*.dblite"):
    db = s.dblite.open(path[:-7], "r") if hasattr(s, "dblite") else None
    if db is None:
        continue
    import pickle
    for key in db.keys():
        for name, entry in pickle.loads(db[key]).items():
            if "pinvoke." in str(name) and str(name).endswith(".o"):
                info = entry.binfo
                print(key, name)
                for dep, sig in zip(info.bimplicit, info.bimplicitsigs):
                    print("   ", dep, vars(sig) if hasattr(sig, "__dict__") else [getattr(sig, k, None) for k in ("csig", "timestamp", "size")])
PY
exit 0
