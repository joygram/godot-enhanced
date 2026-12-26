"""Build a matching GE project and prove that an old API cannot be selected by HintPath."""
import argparse
import json
import os
from pathlib import Path
import shutil
import subprocess
import tempfile
from xml.etree import ElementTree as ET

ROOT = Path(__file__).resolve().parents[2]
MONO = ROOT / "modules/mono"


def check(stale, work):
    props = ET.parse(MONO / "SdkPackageVersions.props").getroot().find("PropertyGroup")
    version = props.findtext("PackageVersion_Godot_NET_Sdk")
    identity = props.findtext("GodotEnhancedIdentity")
    revision = json.loads((MONO / "binding_versions.json").read_text(encoding="utf-8"))[identity]
    if props.findtext("GodotEnhancedBinding") != f"{identity}-abi-{revision}":
        raise RuntimeError("SDK binding does not match the registered GE version")
    sources = ET.Element("configuration")
    feeds = ET.SubElement(sources, "packageSources")
    ET.SubElement(feeds, "clear")
    ET.SubElement(feeds, "add", key="ge", value=str(ROOT / "bin/nuget"))
    ET.ElementTree(sources).write(work / "NuGet.Config", encoding="utf-8")
    env = dict(os.environ, NUGET_PACKAGES=str(work / "packages"))
    for name in ("matching", "godotEnhancedSharp.dll", "renamed.dll"):
        project = work / name.replace(".", "_")
        project.mkdir()
        reference = ""
        if name != "matching":
            shutil.copyfile(stale, project / name)
            reference = f"""<PropertyGroup><DisableImplicitGodotSharpReferences>true</DisableImplicitGodotSharpReferences></PropertyGroup>
<ItemGroup><Reference Include="godotEnhancedSharp"><HintPath>{name}</HintPath></Reference></ItemGroup>"""
        (project / "Probe.csproj").write_text(f"""<Project Sdk="Godot.NET.Sdk/{version}">
<PropertyGroup><TargetFramework>net11.0</TargetFramework></PropertyGroup>
{reference}
</Project>""", encoding="utf-8")
        (project / "Probe.cs").write_text("public class Probe { public Godot.Node Node; }")
        run = subprocess.run(["dotnet", "build", "-c", "ExportRelease"], env=env, cwd=project,
                             stdout=subprocess.PIPE, stderr=subprocess.STDOUT)
        if name == "matching":
            passed = run.returncode == 0
        else:
            passed = run.returncode != 0 and b"GE binding mismatch" in run.stdout
        if not passed:
            raise RuntimeError(f"{name}: {run.stdout.decode('utf-8', errors='replace')}")
        print(identity, name, "PASS")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("stale_api", type=Path)
    with tempfile.TemporaryDirectory(dir=ROOT / "bin", prefix="ge-sdk-check-") as tmp:
        check(parser.parse_args().stale_api.resolve(), Path(tmp))
