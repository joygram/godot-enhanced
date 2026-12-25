#!/usr/bin/env bash
# iOS 시뮬레이터 C# 실행 검사 (Mac 에이전트)
#   iOS 템플릿(기기·시뮬레이터) → ios.zip → 표본 C# 프로젝트 내보내기
#   → xcodebuild(시뮬레이터, 서명 없음) → simctl 설치·실행 → 로그 `trim ok 3` 판정
#   GodotTrimGodotSharp = false(대조군), true 차례로
# 필요: Xcode, iOS 시뮬레이터 런타임, VulkanSDK(MoltenVK), .NET 11 SDK
set -euo pipefail
cd "$(dirname "$0")/../../.."
root=$(pwd)
work="${JOB_DIR:-/tmp}/ios-sim"; rm -rf "$work"; mkdir -p "$work"

echo "── 엔진 빌드 (캐시)"
exe=$(ls bin/godot.macos.editor.arm64.mono 2>/dev/null || true)
[ -n "$exe" ] || scons platform=macos target=editor arch=arm64 module_mono_enabled=yes >/dev/null
exe=bin/godot.macos.editor.arm64.mono
for sim in no yes; do
	scons platform=ios target=template_debug arch=arm64 simulator=$sim module_mono_enabled=yes >/dev/null
done
dev_lib=bin/libgodot.ios.template_debug.arm64.a
sim_lib=bin/libgodot.ios.template_debug.arm64.simulator.a
[ -f "$dev_lib" ] && [ -f "$sim_lib" ] || { echo "✘ iOS 템플릿 라이브러리 없음"; ls bin; exit 1; }

echo "── glue·어셈블리·NuGet"
"$exe" --headless --quit --generate-mono-glue modules/mono/glue >/dev/null 2>&1
python3 modules/mono/build_scripts/build_assemblies.py --godot-output-dir=./bin --push-nupkgs-local ./bin/nuget >"$work/assemblies.log" 2>&1 \
	|| { echo "✘ 어셈블리 빌드 실패"; grep -E 'error' "$work/assemblies.log" | head -20; exit 1; }
ver=$(sed -n 's:.*<PackageVersion_Godot_NET_Sdk>\([^<]*\)</PackageVersion_Godot_NET_Sdk>.*:\1:p' modules/mono/SdkPackageVersions.props 2>/dev/null || true)
[[ "$ver" == *-ge.* && -f "bin/nuget/Godot.NET.Sdk.$ver.nupkg" ]] || { echo "Missing matching GE SDK"; exit 1; }
export NUGET_PACKAGES="$work/ge-nuget"

echo "── ios.zip"
t="$work/tpl"; cp -R misc/dist/apple_embedded_xcode "$t"
cp "$dev_lib" "$t/libgodot.ios.debug.xcframework/ios-arm64/libgodot.a"
cp "$sim_lib" "$t/libgodot.ios.debug.xcframework/ios-arm64_x86_64-simulator/libgodot.a"
cp "$t/libgodot.ios.debug.xcframework/ios-arm64/libgodot.a" "$t/libgodot.ios.release.xcframework/ios-arm64/libgodot.a"
cp "$t/libgodot.ios.debug.xcframework/ios-arm64_x86_64-simulator/libgodot.a" "$t/libgodot.ios.release.xcframework/ios-arm64_x86_64-simulator/libgodot.a"
mvk=$(ls -d "$HOME"/VulkanSDK/*/macOS/lib/MoltenVK.xcframework 2>/dev/null | tail -1 || true)
[ -n "$mvk" ] || { echo "✘ MoltenVK.xcframework 없음 (~/VulkanSDK)"; exit 1; }
cp -R "$mvk" "$t/"
(cd "$t" && zip -qr -y "$work/ios.zip" .)
# 내보내기는 기본 템플릿 위치를 확인함 → 같은 파일을 거기에도
tdir="$HOME/Library/Application Support/Godot/export_templates/$(python3 -c "import version as v; print(f'{v.major}.{v.minor}.{v.patch}')").stable.mono"
mkdir -p "$tdir"; cp "$work/ios.zip" "$tdir/ios.zip"

echo "── 시뮬레이터 준비"
# 런타임이 지원하는 iPhone 기종에서 고름
read -r rt dtype < <(xcrun simctl list runtimes -j | python3 -c '
import json, sys
for r in json.load(sys.stdin)["runtimes"]:
    if r.get("platform") == "iOS" and r.get("isAvailable"):
        ts = [t["identifier"] for t in r.get("supportedDeviceTypes", []) if "iPhone" in t["identifier"]]
        if ts:
            print(r["identifier"], ts[-1]); break
')
[ -n "${rt:-}" ] || { echo "✘ 쓸 수 있는 iOS 런타임·기종 없음"; exit 1; }
echo "런타임 $rt, 기종 $dtype"
udid=$(xcrun simctl create godot-trim-test "$dtype" "$rt")
trap 'xcrun simctl shutdown "$udid" >/dev/null 2>&1; xcrun simctl delete "$udid" >/dev/null 2>&1' EXIT
xcrun simctl boot "$udid"

# $1 = GodotTrimGodotSharp 값. 성공 = 로그에 trim ok 3
run_trim() {
	local trim=$1 w="$work/trim-$1"
	local p="$w/proj"; mkdir -p "$p" "$w/out"
	echo "── 표본 C# 프로젝트 (GodotTrimGodotSharp=$trim)"
	cat > "$p/nuget.config" <<EOF
<configuration><packageSources><clear /><add key="local" value="$root/bin/nuget" /><add key="nuget.org" value="https://api.nuget.org/v3/index.json" /></packageSources></configuration>
EOF
	cat > "$p/Game.csproj" <<EOF
<Project Sdk="Godot.NET.Sdk/$ver">
  <PropertyGroup><TargetFramework>net11.0</TargetFramework><EnableDynamicLoading>true</EnableDynamicLoading>
  <GodotTrimGodotSharp>$trim</GodotTrimGodotSharp></PropertyGroup>
</Project>
EOF
	# 표본: 리플렉션·동적 경로 묶음. 모두 통과해야 `trim ok 3`, 아니면 `trim fail <항목>`
	cat > "$p/Main.cs" <<'EOF'
using System.Collections.Generic;
using Godot;
public partial class Main : Node
{
	[Signal] public delegate void PingEventHandler(int value);
	[Export] public int[] Values = { 1, 2, 3 };
	[Export] public int Speed { get; set; } = 1;
	[Export] public string Label = "a";
	private int _ping, _pingCallable;
	public int Add(int a, int b) => a + b;
	private void OnPingCallable(int v) => _pingCallable = v;

	public override async void _Ready()
	{
		var fails = new List<string>();
		void Check(string name, bool ok) { GD.Print("CHK ", name, ok ? " ok" : " FAIL"); if (!ok) fails.Add(name); }

		Check("export_array", Values.Length == 3);
		Ping += v => _ping = v;
		EmitSignal(SignalName.Ping, 5);
		Check("signal_event", _ping == 5);
		Connect(SignalName.Ping, Callable.From<int>(OnPingCallable));
		EmitSignal(SignalName.Ping, 6);
		Check("signal_callable", _pingCallable == 6);
		Check("call_by_name", Call("Add", 2, 3).AsInt32() == 5);
		Check("callable_by_name", new Callable(this, MethodName.Add).Call(4, 5).AsInt32() == 9);
		Set("Speed", 7);
		Check("set_get_property", Get("Speed").AsInt32() == 7 && Speed == 7);
		Check("get_field", Get("Label").AsString() == "a");
		var arr = new Godot.Collections.Array<int> { 1, 2 };
		var dict = new Godot.Collections.Dictionary<string, int> { ["k"] = 3 };
		Variant va = arr, vd = dict;
		Check("typed_collections", va.AsGodotArray<int>().Count == 2 && vd.AsGodotDictionary<string, int>()["k"] == 3);
		var sub = new Sub();
		AddChild(sub);
		Check("child_script", sub.Ready);
		Check("has_method", HasMethod(MethodName.Add) && HasSignal(SignalName.Ping));
		await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
		Check("await_to_signal", true);

		string result = fails.Count == 0 ? "trim ok " + Values.Length : "trim fail " + string.Join(",", fails);
		GD.Print(result);
		System.Console.WriteLine(result);
		GetTree().Quit();
	}
}
EOF
	cat > "$p/Sub.cs" <<'EOF'
using Godot;
public partial class Sub : Node
{
	public bool Ready;
	public override void _Ready() => Ready = true;
}
EOF
	# 아이콘 (없으면 iOS 아이콘 내보내기 실패): 1024×1024 단색 PNG
	python3 - "$p/icon.png" <<'PY'
import struct, sys, zlib
w = h = 1024
raw = b"".join(b"\x00" + b"\x47\x8c\xbf" * w for _ in range(h))
def chunk(t, d): return struct.pack(">I", len(d)) + t + d + struct.pack(">I", zlib.crc32(t + d) & 0xffffffff)
png = b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, 2, 0, 0, 0)) + chunk(b"IDAT", zlib.compress(raw, 9)) + chunk(b"IEND", b"")
open(sys.argv[1], "wb").write(png)
PY
	printf '[gd_scene load_steps=2 format=3]\n\n[ext_resource type="Script" path="res://Main.cs" id="1"]\n\n[node name="Main" type="Node"]\nscript = ExtResource("1")\n' > "$p/main.tscn"
	printf 'config_version=5\n\n[application]\n\nconfig/name="Game"\nrun/main_scene="res://main.tscn"\nconfig/icon="res://icon.png"\n\n[dotnet]\n\nproject/assembly_name="Game"\n\n[rendering]\n\nrenderer/rendering_method="gl_compatibility"\nrenderer/rendering_method.mobile="gl_compatibility"\ntextures/vram_compression/import_etc2_astc=true\n' > "$p/project.godot"
	cat > "$p/export_presets.cfg" <<EOF
[preset.0]
name="iOS"
platform="iOS"
runnable=true
export_filter="all_resources"
include_filter=""
exclude_filter=""
export_path=""
[preset.0.options]
custom_template/debug="$work/ios.zip"
custom_template/release="$work/ios.zip"
application/export_project_only=true
application/app_store_team_id="ABCDE12345"
application/bundle_identifier="org.godotenhanced.trim$trim"
application/min_ios_version="15.0"
EOF
	# C# 내보내기는 솔루션 파일 필요 (없으면 C# 부분이 빠진 채 내보냄)
	(cd "$p" && dotnet new sln -n Game --format sln >/dev/null && dotnet sln Game.sln add Game.csproj >/dev/null)
	"$exe" --headless --path "$p" --import >/dev/null 2>&1 || true
	"$exe" --headless --path "$p" --build-solutions --quit >/dev/null 2>&1 || true
	"$exe" --headless --path "$p" --export-debug iOS "$w/out/Game.ipa" >"$w/export.log" 2>&1 || true
	local proj; proj=$(ls -d "$w"/out/*.xcodeproj 2>/dev/null | head -1 || true)
	[ -n "$proj" ] || { echo "✘ [$trim] Xcode 프로젝트 내보내기 실패"; grep -v '^\s*$' "$w/export.log" | tail -30; return 1; }
	(cd "$p" && dotnet restore Game.csproj -r ios-arm64 -p:Configuration=ExportDebug >/dev/null 2>&1 || true)
	echo "[$trim] 평가(restore 후): $(cd "$p" && dotnet msbuild Game.csproj -p:RuntimeIdentifier=ios-arm64 -p:Configuration=ExportDebug -getProperty:UseNativeLibPrefix -getProperty:NativeBinaryPrefix -getProperty:NativeBinary -getProperty:IlcBuildTasksPath -getProperty:SharedLibraryInstallName 2>&1 | tr -d '\n ' | cut -c1-900)"
	(cd "$p" && dotnet publish Game.csproj -c ExportDebug -r ios-arm64 -o "$w/pubtest" -nologo -v q >/dev/null 2>&1 || true)
	echo "[$trim] 직접 publish: $(ls "$w/pubtest" 2>/dev/null | tr '\n' ' ')"
	echo "[$trim] Godot.NET.Sdk 출처: $(grep -o '"Godot.NET.Sdk[^"]*"' "$p"/obj/project.assets.json 2>/dev/null | head -2 | tr '\n' ' ') $(ls ~/.nuget/packages/godot.net.sdk/ 2>/dev/null | tr '\n' ' ')"
	echo "[$trim] publish 폴더:"; for d in "$p"/.godot/mono/temp/bin/godot-publish-dotnet/*/; do echo "  $(basename "$d"): $(ls "$d" | tr '\n' ' ' | cut -c1-400)"; done
	echo "[$trim] Game.xcframework:"; find "$w/out/Game.xcframework" -type f -exec ls -l {} \; | awk '{print "  " $5, $NF}' | sed "s#$w/out/##"
	echo "[$trim] 내보내기 C#·dotnet 로그:"; grep -iE 'dotnet|publish|\.net|assembl|C#|error' "$w/export.log" | grep -v first_scan | head -15 || true

	xcodebuild -project "$proj" -scheme "$(basename "$proj" .xcodeproj)" -sdk iphonesimulator -configuration Debug -derivedDataPath "$w/dd" \
		-destination 'generic/platform=iOS Simulator' ARCHS=arm64 CODE_SIGNING_ALLOWED=NO build >"$w/xcodebuild.log" 2>&1 \
		|| { echo "✘ [$trim] xcodebuild 실패"; grep -E 'error:' "$w/xcodebuild.log" | head -20; return 1; }
	local app; app=$(find "$w/dd/Build/Products" -maxdepth 3 -name '*.app' | head -1 || true)
	[ -n "$app" ] || { echo "✘ [$trim] .app 없음"; return 1; }
	echo "[$trim] app $(du -sk "$app" | cut -f1) KB, Frameworks: $(ls "$app/Frameworks" 2>/dev/null | tr '\n' ' '), dotnet: $(find "$app" -iname '*game*' -o -iname '*.dylib' | sed "s#$app/##" | tr '\n' ' ')"

	xcrun simctl install "$udid" "$app"
	local bid; bid=$(/usr/libexec/PlistBuddy -c 'Print CFBundleIdentifier' "$app/Info.plist")
	perl -e 'alarm shift; exec @ARGV' 60 xcrun simctl launch --console-pty --terminate-running-process "$udid" "$bid" >"$w/run.log" 2>&1 || true
	# 이 실행의 pid 로만 시스템 로그 모음 (앞 실행 로그 섞임 방지)
	local pid; pid=$(sed -n "s/^$bid: \([0-9]*\).*/\1/p" "$w/run.log" | head -1)
	echo "[$trim] pid ${pid:-?}"
	if [ -n "$pid" ]; then
		xcrun simctl spawn "$udid" log show --last 3m --style compact --predicate "processIdentifier == $pid" >"$w/syslog.log" 2>&1 || true
	else
		: >"$w/syslog.log"
	fi
	cat "$w/run.log" "$w/syslog.log" >"$w/all.log"
	echo "[$trim] Godot·.NET 관련 로그:"
	grep -iE 'CHK |trim fail|trim ok|godot|\.net|mono|dotnet|assembl|script|error|exception|crash|abort|fault|signal' "$w/all.log" | grep -viE 'coreaudio|gamecontroller|UIKit|FrontBoard|networkd' | head -30 || true
	grep -q 'trim ok 3' "$w/all.log"
}

fail=0
# 판정 = 기본(false). true 는 참고 (NativeAOT 가 NativeName 리플렉션 정보를 지워 스크립트가 안 붙음, 2026-11-17)
if run_trim false; then echo "✔ [GodotTrimGodotSharp=false] trim ok 3"; else echo "✘ [GodotTrimGodotSharp=false] 실행 확인 실패"; fail=1; fi
if run_trim true; then echo "ℹ [GodotTrimGodotSharp=true] trim ok 3 (참고)"; else echo "ℹ [GodotTrimGodotSharp=true] 실행 안 됨 (참고, 알려진 문제)"; fi
exit $fail
