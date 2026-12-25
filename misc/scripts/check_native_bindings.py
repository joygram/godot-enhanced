"""Exercise the generated bindings with an editor and its local NuGet packages."""
import os
from pathlib import Path
import shutil
import subprocess
import sys
from tempfile import TemporaryDirectory
from xml.etree import ElementTree as ET

ROOT = Path(__file__).resolve().parents[2]
TESTS = ROOT / "misc/scripts/agent_tests"


def run(editor):
    props = ET.parse(ROOT / "modules/mono/SdkPackageVersions.props")
    version = props.findtext("PropertyGroup/PackageVersion_Godot_NET_Sdk")
    with TemporaryDirectory(dir=ROOT / "bin", prefix="binding-check-") as work:
        project = Path(work)
        env = dict(os.environ, NUGET_PACKAGES=str(project / ".packages"))
        (project / "project.godot").write_text(
            'config_version=5\n[application]\nconfig/name="BindingCheck"\n[dotnet]\nproject/assembly_name="BindingCheck"\n'
        )
        (project / "BindingCheck.csproj").write_text(
            f'<Project Sdk="Godot.NET.Sdk/{version}"><PropertyGroup><TargetFramework>net11.0</TargetFramework>'
            '<EnableDynamicLoading>true</EnableDynamicLoading><DefineConstants>$(DefineConstants);GE_FULL_AUDIT</DefineConstants>'
            '</PropertyGroup><ItemGroup><EmbeddedResource Include="bindings.tsv" LogicalName="bindings.tsv"/>'
            '</ItemGroup></Project>'
        )
        (project / "nuget.config").write_text(
            '<configuration><packageSources><clear/><add key="ge" value="../nuget"/></packageSources></configuration>'
        )
        audit = ROOT / "misc/scripts/web_binding_audit"
        shutil.copy(audit / "WebBindingAudit.cs", project)
        signatures = set()
        for api in ("GodotSharp", "GodotSharpEditor"):
            generated = ROOT / "modules/mono/glue/GodotSharp" / api / "Generated/GodotObjects"
            manifest = project / "bindings.tsv"
            subprocess.run([sys.executable, audit / "manifest.py", manifest, "--generated", generated], check=True)
            signatures.update(manifest.read_text(encoding="utf-8").splitlines())
        manifest.write_text("\n".join(sorted(signatures)), encoding="utf-8")
        checks = {"NativeBindingProbe.cs": "NATIVE_BINDINGS_OK", "NativeTextProbe.cs": "NATIVE_TEXT_OK",
                  "native_binding_probe.gd": "GD_BINDINGS_OK"}
        for name in ["BindingTarget.cs", *checks]:
            shutil.copy(TESTS / name, project)
        subprocess.run(["dotnet", "build", "-clp:ErrorsOnly"], cwd=project, env=env, check=True)
        for name, marker in checks.items():
            result = subprocess.run(
                [editor, "--headless", "--path", project, "--script", "res://" + name, "--quit-after", "90"],
                cwd=project, env=env, stdout=subprocess.PIPE, stderr=subprocess.STDOUT, timeout=120,
            )
            output = result.stdout.decode(errors="replace")
            print(output)
            if name == "NativeBindingProbe.cs":
                if f"BIND totals {len(signatures)} 0 0 0" not in output or "BIND values OK" not in output:
                    raise SystemExit("Generated signatures or marshaling failed")
            if result.returncode or marker not in output or "ERROR:" in output:
                raise SystemExit(f"Failed {name}")


if __name__ == "__main__":
    run(Path(sys.argv[1]).resolve(strict=True))
