"""Verify a pending signal cannot resume a stale C# continuation after editor reload."""
import argparse
import os
from pathlib import Path
import subprocess
import tempfile
import time
from xml.sax.saxutils import escape

ROOT = Path(__file__).resolve().parents[2]

PLUGIN = """@tool
extends EditorPlugin
var live
func _process(_delta):
    if not live:
        live = load("res://Live.cs").new()
        live.Value = 73
        live.Arm()
        print("RELOAD_START ", live.Revision(), " ", live.Value)
    elif live.has_method("Revision") and live.Revision() == 2:
        live.Fire()
        live.Arm()
        live.Fire()
        print("RELOAD_DONE ", live.Revision(), " ", live.Value)
        set_process(false)
        get_tree().quit()
"""

SCRIPT = """using Godot;
[Tool] public partial class Live : RefCounted
{
    [Export] public int Value { get; set; } = 7;
    [Signal] public delegate void ChangedEventHandler(int n);
    public int Revision() => REVISION;
    public void Arm() => ToSignalWithoutArgs(this, SignalName.Changed)
        .OnCompleted(() => GD.Print("RESUMED_REVISION_", Revision()));
    public void Fire() => EmitSignal(SignalName.Changed, 77);
}
"""


def check(editor, project):
    env = dict(os.environ, NUGET_PACKAGES=str(project / ".packages"))
    version = subprocess.check_output([editor, "--version"], text=True).strip()
    engine, revision = version.split(".mono.enhanced-", 1)
    sdk = engine.split(".stable")[0] + ".0-ge." + ".".join(revision.split(".")[:3])
    (project / "Reload.csproj").write_text(
        f'<Project Sdk="Godot.NET.Sdk/{sdk}"><PropertyGroup><TargetFramework>net11.0</TargetFramework>'
        '<EnableDynamicLoading>true</EnableDynamicLoading></PropertyGroup></Project>')
    (project / "nuget.config").write_text(
        f'<configuration><packageSources><clear/><add key="ge" value="{escape(str(editor.parent / "nuget"))}"/>'
        '</packageSources></configuration>')
    (project / "project.godot").write_text(
        'config_version=5\n[application]\nconfig/name="Reload"\n[dotnet]\nproject/assembly_name="Reload"\n'
        '[editor_plugins]\nenabled=PackedStringArray("res://addons/check/plugin.cfg")\n')
    plugin = project / "addons/check"
    plugin.mkdir(parents=True)
    (plugin / "plugin.cfg").write_text(
        '[plugin]\nname="Check"\ndescription="Check"\nauthor="GE"\nversion="1.0"\nscript="plugin.gd"\n')
    (plugin / "plugin.gd").write_text(PLUGIN)

    def build(number):
        (project / "Live.cs").write_text(SCRIPT.replace("=> REVISION;", f"=> {number};"))
        subprocess.run(["dotnet", "build", "-clp:ErrorsOnly"], cwd=project, env=env, check=True, timeout=120)

    build(1)
    command = [editor, "--headless", "--path", project]
    subprocess.run(command + ["--import"], env=env, check=True, timeout=90, stdout=subprocess.DEVNULL)
    log = project / "reload.log"
    with log.open("w") as output:
        proc = subprocess.Popen(command + ["--editor", "--quit-after", "3800"], env=env,
                                stdout=output, stderr=subprocess.STDOUT)
        try:
            deadline = time.monotonic() + 30
            while "RELOAD_START 1 73" not in log.read_text(errors="replace"):
                if proc.poll() is not None or time.monotonic() > deadline:
                    raise RuntimeError(log.read_text(errors="replace")[-1000:])
                time.sleep(.2)
            time.sleep(1.2)
            build(2)
            proc.wait(timeout=70)
        finally:
            if proc.poll() is None:
                proc.kill()
                proc.wait()
    text = log.read_text(errors="replace")
    if (proc.returncode or "RELOAD_DONE 2 73" not in text or "RESUMED_REVISION_1" in text
            or text.count("RESUMED_REVISION_2") != 1 or "ERROR:" in text):
        raise RuntimeError(text[-1500:])
    print("SIGNAL_RELOAD_OK")


if __name__ == "__main__":
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument("editor", type=Path)
    args = cli.parse_args()
    with tempfile.TemporaryDirectory(dir=ROOT / "bin") as work:
        check(args.editor.resolve(strict=True), Path(work))
