"""Run with the enhanced .NET editor and its threaded interpreter release template."""
import functools
import http.server
import json
import pathlib
import subprocess
import sys
import tempfile
import threading
import time
import xml.etree.ElementTree as ET
import zipfile

from playwright.sync_api import sync_playwright

editor, template = [pathlib.Path(arg).resolve() for arg in sys.argv[1:]]
with zipfile.ZipFile(template) as archive:
    sdk_version = ET.fromstring(archive.read("godotEnhancedSharp.props")).findtext("PropertyGroup/PackageVersion_Godot_NET_Sdk")
if not sdk_version:
    raise ValueError("The template does not specify the Godot.NET.Sdk version")
scratch = tempfile.TemporaryDirectory(dir="bin", prefix="web-protection-")
root = pathlib.Path(scratch.name).resolve()
game = root / "game"
web = root / "web"
for folder in (game, web):
    folder.mkdir(parents=True, exist_ok=True)


def write(name, content):
    (game / name).write_text(content, encoding="utf-8")


write("project.godot", '''config_version=5
[application]
config/name="ProtectTest"
run/main_scene="res://main.tscn"
config/features=PackedStringArray("4.8", "C#")
[dotnet]
project/assembly_name="ProtectTest"
[rendering]
renderer/rendering_method="gl_compatibility"
''')
write("main.tscn", '''[gd_scene load_steps=2 format=3]
[ext_resource type="Script" path="res://Main.cs" id="1"]
[node name="Main" type="Node"]
script = ExtResource("1")
''')
write("Program.cs", "{}")
write("Main.cs", '''using Godot;
// SOURCE_ONLY_MARKER
public sealed class Stats {
    public int Points;
    public int Version { get; set; }
}
public class Calculator {
    public int PublicCalculation(int x) => InternalCalculation(x);
    internal int InternalCalculation(int x) => x * 7;
    [System.Reflection.Obfuscation(Exclude = true)]
    public int PluginHook() => 1;
}
static class Logic {
    private static int HiddenCalculation(int x) => new Calculator().PublicCalculation(x);
    private static int ByName() => 1;
    public static int Run(int x) => HiddenCalculation(x) +
        (int)typeof(Logic).GetMethod("ByName", System.Reflection.BindingFlags.NonPublic |
            System.Reflection.BindingFlags.Static).Invoke(null, null);
}
public partial class Main : Node {
    [Export] public int Value { get; set; } = 6;
    [Signal] public delegate void ResultEventHandler(int answer);
    private void Receive(int answer) => GD.Print("PROTECTED_RESULT=", answer);
    public override void _Ready() {
        const string path = "user://fixture.json";
        var options = new System.Text.Json.JsonSerializerOptions { IncludeFields = true };
        var stats = FileAccess.FileExists(path)
            ? System.Text.Json.JsonSerializer.Deserialize<Stats>(FileAccess.GetFileAsString(path), options)
            : new Stats { Points = 40, Version = 1 };
        if (stats.Version != 1 || new Calculator().PluginHook() != 1)
            throw new System.InvalidOperationException();
        stats.Points++;
        var json = System.Text.Json.JsonSerializer.Serialize(stats, options);
        using (var file = FileAccess.Open(path, FileAccess.ModeFlags.Write)) file.StoreString(json);
        GD.Print("SAVE=", json);
        Connect(SignalName.Result, new Callable(this, "Receive"));
        EmitSignal(SignalName.Result, Logic.Run(Value));
    }
}
''')
write("ProtectTest.csproj", f'''<Project Sdk="Godot.NET.Sdk/{sdk_version}">
<PropertyGroup>
<TargetFramework>net11.0</TargetFramework>
<JsonSerializerIsReflectionEnabledByDefault>true</JsonSerializerIsReflectionEnabledByDefault>
<EnableDynamicLoading>true</EnableDynamicLoading>
<OutputType Condition="'$(GodotTargetPlatform)' == 'web'">Exe</OutputType>
</PropertyGroup>
<ItemGroup Condition="'$(GodotTargetPlatform)' != 'web'"><Compile Remove="Program.cs" /></ItemGroup>
</Project>''')
if not (game / "ProtectTest.sln").exists():
    subprocess.run(["dotnet", "new", "sln", "--format", "sln", "-n", "ProtectTest"], cwd=game, check=True)
    subprocess.run(["dotnet", "sln", "ProtectTest.sln", "add", "ProtectTest.csproj"], cwd=game, check=True)
write("export_presets.cfg", f'''[preset.0]
name="Web"
platform="Web"
runnable=true
include_filter=""
exclude_filter=""
export_filter="all_resources"
[preset.0.options]
custom_template/release="{template.as_posix()}"
variant/thread_support=true
dotnet/include_scripts_content=true
dotnet/include_debug_symbols=true
dotnet/web_release_protection=true
dotnet/web_protect_game_logic=true
''')
subprocess.run(["dotnet", "build", "ProtectTest.csproj"], cwd=game, check=True)
subprocess.run([editor, "--headless", "--export-release", "Web", web / "index.html"],
               cwd=game, check=True, timeout=600)
pack = (web / "index.pck").read_bytes()
for token in (b"HiddenCalculation", b"PublicCalculation", b"InternalCalculation", b"SOURCE_ONLY_MARKER", b".pdb", b"release-maps"):
    assert token not in pack, token
for token in (b"ProtectTest.dll", b"Receive", b"PluginHook", b"ByName", b"__p0"):
    assert token in pack, token
maps = game / ".godot/mono/release-maps"
mapping = json.loads(max(maps.glob("*.json"), key=lambda p: p.stat().st_mtime).read_text())
assert "Logic" in mapping["types"].values()
assert "GodotPlugins.Game.Main" not in mapping["types"].values()
assert not any("Main::" in name for name in mapping["methods"].values())
assert any("HiddenCalculation" in name for name in mapping["methods"].values())
assert b"HiddenCalculation" not in (web / "index.wasm").read_bytes()


class Handler(http.server.SimpleHTTPRequestHandler):
    def end_headers(self):
        self.send_header("Cross-Origin-Opener-Policy", "same-origin")
        self.send_header("Cross-Origin-Embedder-Policy", "require-corp")
        super().end_headers()


# Switching off must restore normal packaging, including the original source setting.
preset = game / "export_presets.cfg"
options = preset.read_text(encoding="utf-8")
write(preset.name, options.replace("web_release_protection=true", "web_release_protection=false"))
subprocess.run([editor, "--headless", "--export-release", "Web", web / "plain.html"],
               cwd=game, check=True, timeout=600)
plain = (web / "plain.pck").read_bytes()
assert b"HiddenCalculation" in plain and b"SOURCE_ONLY_MARKER" in plain
assert b"__p0" not in plain

# Reuse one origin so each build must load the previous build's Godot user:// file.
with http.server.ThreadingHTTPServer(("127.0.0.1", 0), functools.partial(Handler, directory=web)) as server:
    threading.Thread(target=server.serve_forever, daemon=True).start()
    with sync_playwright() as play:
        browser = play.chromium.launch(args=["--enable-unsafe-swiftshader"])
        context = browser.new_context()
        for points, build in enumerate(("plain", "index", "plain"), 41):
            page = context.new_page()
            messages = []
            page.on("console", lambda msg: messages.append(msg.text))
            page.on("pageerror", lambda error: print(error))
            start = time.perf_counter()
            with page.expect_console_message(lambda msg: "PROTECTED_RESULT=43" in msg.text, timeout=60000):
                page.goto(f"http://127.0.0.1:{server.server_port}/{build}.html", wait_until="commit")
            print(build, "startup_ms", round((time.perf_counter() - start) * 1000))
            saves = [json.loads(line.split("SAVE=", 1)[1]) for line in messages if "SAVE=" in line]
            assert saves == [{"Points": points, "Version": 1}], messages
            page.wait_for_timeout(1500)  # Godot flushes IDBFS asynchronously.
            page.close()
        browser.close()
    server.shutdown()
scratch.cleanup()
print("WEB_RELEASE_PROTECTION_OK")
