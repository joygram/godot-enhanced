"""Create a scratch Mono frame test pack from the local GE SDK and API."""
import argparse
from pathlib import Path
import shutil
import subprocess
import tempfile
from xml.etree import ElementTree as ET

ROOT = Path(__file__).resolve().parents[2]
TESTS = Path(__file__).resolve().parent / "agent_tests"


def build(args, work):
    # SDK resolution precedes project restore. Scope the local feed to this fixture.
    feed = ROOT / "bin/nuget"
    if (feed / f"Godot.NET.Sdk.{args.sdk}.nupkg").is_file():
        config = ET.Element("configuration")
        sources = ET.SubElement(config, "packageSources")
        ET.SubElement(sources, "add", key="ge-fixture", value=str(feed))
        ET.ElementTree(config).write(work / "NuGet.Config", encoding="utf-8")

    for name in ("FrameTest.cs", "MatrixChecks.cs", "WebCompare.cs", "NodeBatchProbe.cs", "pack_mono_frame.gd"):
        shutil.copy(TESTS / name, work)
    (work / "FrameTest.csproj").write_text(f"""<Project Sdk="Godot.NET.Sdk/{args.sdk}">
<PropertyGroup>
  <TargetFramework>net11.0</TargetFramework>
  <AllowUnsafeBlocks>true</AllowUnsafeBlocks>
  <OutputType>Exe</OutputType>
  <EnableDynamicLoading>true</EnableDynamicLoading>
  <InvariantGlobalization>true</InvariantGlobalization>
  <PublishTrimmed>false</PublishTrimmed>
</PropertyGroup>
</Project>
""")
    (work / "Program.cs").write_text("{}\n")
    (work / "main.tscn").write_text("""[gd_scene load_steps=2 format=3]
[ext_resource type="Script" path="res://FrameTest.cs" id="1"]
[node name="Probe" type="Node"]
script = ExtResource("1")
""")
    settings = """config_version=5
_custom_features="dotnet"
[application]
config/name="FrameTest"
run/main_scene="res://main.tscn"
config/features=PackedStringArray("4.8", "C#")
[dotnet]
project/assembly_name="FrameTest"
[rendering]
renderer/rendering_method="gl_compatibility"
"""
    if args.benchmark:
        shutil.copy(TESTS / "web_compare.gd", work)
    if args.missing_feature:
        settings = settings.replace('_custom_features="dotnet"\n', "")
    (work / "project.godot").write_text(settings)
    subprocess.run([
        "dotnet", "publish", "FrameTest.csproj", "-c", "ExportRelease", "-r", "browser-wasm",
        "--self-contained", "true", "-p:UseMonoRuntime=true", "-p:GodotTargetPlatform=web",
        f"-p:GodotWebThreads={str(args.threads).lower()}", "-o", "publish",
    ], cwd=work, check=True)
    # Test the assembly actually resolved by the SDK. Replacing it here hides stale packages.
    if not (work / "publish/godotEnhancedSharp.dll").is_file():
        raise RuntimeError("The SDK did not publish the GE API")
    # Fresh Chrome profile per run. Only cache identity matters for this fixture.
    (work / "publish/.dotnet-publish-manifest").write_text(work.name)
    if args.generic_node_pack:
        if args.generic_node_pack.resolve() == args.output.resolve():
            raise ValueError("Comparison packs need distinct output paths")
        (work / "project.godot").write_text(settings + "\n[probe]\ngeneric_node_ptrcall=true\n")
        subprocess.run([
            args.editor.resolve(), "--headless", "--path", work, "--script", "res://pack_mono_frame.gd",
            "--", "res://publish", args.generic_node_pack.resolve(),
        ], check=True)
        (work / "project.godot").write_text(settings)
    subprocess.run([
        args.editor.resolve(), "--headless", "--path", work, "--script", "res://pack_mono_frame.gd",
        "--", "res://publish", args.output.resolve(),
    ], check=True)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("editor", type=Path)
    parser.add_argument("sdk")
    parser.add_argument("output", type=Path)
    parser.add_argument("--generic-node-pack", type=Path, help="Also pack the same assemblies with generic node dispatch")
    parser.add_argument("--benchmark", action="store_true")
    parser.add_argument("--threads", action="store_true")
    parser.add_argument("--missing-feature", action="store_true")
    with tempfile.TemporaryDirectory(dir=ROOT / "bin", prefix="mono-frame-") as tmp:
        build(parser.parse_args(), Path(tmp))
