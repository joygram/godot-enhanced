"""Exercise the generated bindings with an editor and its local NuGet packages."""
import os
import re
from pathlib import Path
import shutil
import subprocess
import sys
from tempfile import TemporaryDirectory
from xml.etree import ElementTree as ET

ROOT = Path(__file__).resolve().parents[2]
TESTS = ROOT / "misc/scripts/agent_tests"


def run(editor, *, correctness_only=False, vulkan=False):
    # A separate process enables editor reload semantics without changing the running game's GC policy.
    with TemporaryDirectory(dir=ROOT / "bin", prefix="handle-check-") as work:
        project = Path(work)
        shutil.copy(TESTS / "HandleLifetimeProbe.cs", project)
        (project / "Handles.csproj").write_text(
            '<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net11.0</TargetFramework>'
            '<OutputType>Exe</OutputType></PropertyGroup><ItemGroup><Reference Include="godotEnhancedSharp">'
            '<HintPath>../GodotSharp/Api/Release/godotEnhancedSharp.dll</HintPath></Reference></ItemGroup></Project>'
        )
        subprocess.run(["dotnet", "run", "-c", "Release"], cwd=project, check=True, timeout=120)
    props = ET.parse(ROOT / "modules/mono/SdkPackageVersions.props")
    version = props.findtext("PropertyGroup/PackageVersion_Godot_NET_Sdk")
    with TemporaryDirectory(dir=ROOT / "bin", prefix="binding-check-") as work:
        project = Path(work)
        env = dict(os.environ, NUGET_PACKAGES=str(project / ".packages"),
                   GE_PROBE_API=str(editor.parent / "GodotSharp/Api/Debug/godotEnhancedSharp.dll"))
        (project / "project.godot").write_text(
            'config_version=5\n[application]\nconfig/name="BindingCheck"\n[dotnet]\nproject/assembly_name="BindingCheck"\n'
        )
        (project / "BindingCheck.csproj").write_text(
            f'<Project Sdk="Godot.NET.Sdk/{version}"><PropertyGroup><TargetFramework>net11.0</TargetFramework>'
            '<AllowUnsafeBlocks>true</AllowUnsafeBlocks><EnableDynamicLoading>true</EnableDynamicLoading><DefineConstants>$(DefineConstants);GE_FULL_AUDIT</DefineConstants>'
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
        checks = {"FrameSignalProbe.cs": "FRAME_SIGNALS_OK", "NativeBindingProbe.cs": "NATIVE_BINDINGS_OK", "NativeTextProbe.cs": "NATIVE_TEXT_OK",
                  "native_binding_probe.gd": "GD_BINDINGS_OK"}
        if correctness_only:
            checks = {"NativeBindingProbe.cs": "NATIVE_BINDINGS_OK"}
            env["GE_CHECK_CORRECTNESS_ONLY"] = "1"
        checks.update({"ObjectFilterProbe.cs": "OBJECT_FILTER_OK", "engine_dispatch_probe.gd": "ENGINE_DISPATCH_OK"})
        math_source = ROOT / "modules/mono/glue/GodotSharp/GodotSharp/Generated/NativeMath.cs"
        methods = re.findall(r'Resolve\(ref _\w+, (\d+), "(\w+)", (\d+)u\);',
                             math_source.read_text(encoding="utf-8-sig"))
        if not methods:
            raise ValueError("Native math glue is missing")
        (project / "MathManifest.cs").write_text(
            "internal static class MathManifest { internal static readonly (int, string, uint)[] Methods = {\n"
            + "".join(f'({index}, "{method}", {signature}u),\n' for index, method, signature in methods)
            + "}; }\n")
        checks["NativeMathProbe.cs"] = "NATIVE_MATH_SIGNAL_OK"
        if vulkan:
            checks["material_uniform_probe.gd"] = "MATERIAL_UNIFORMS_OK"
        for name in ["MatrixChecks.cs", "BindingTarget.cs", "FrameReceiver.cs", "RemovingReceiver.cs", *checks]:
            shutil.copy(TESTS / name, project)
        # Exercise both metadata callbacks above the 2 KiB stack limit.
        (project / "ExtraExports.cs").write_text(
            "using Godot; public partial class BindingTarget {\n"
            + 'private Variant _stored;\n'
            + 'public override bool _Set(StringName name, Variant value) { if (name.ToString() != "custom_probe") return false; _stored = value; return true; }\n'
            + 'public override Variant _Get(StringName name) => name.ToString() == "custom_probe" ? _stored : default;\n'
            + "[Signal] public delegate void ProbeUpdatedEventHandler(int number);\n"
            + "public BindingTarget(bool enabled, int value) { Number = enabled ? value : -1; }\n"
            + "".join(f"[Export] public int Extra{i} {{ get; set; }} = {i};\n" for i in range(96))
            + "}\n"
        )
        subprocess.run(["dotnet", "build", "-clp:ErrorsOnly"], cwd=project, env=env, check=True)
        for name, marker in checks.items():
            display = ["--headless"]
            if name == "material_uniform_probe.gd":
                display = ["--rendering-method", "forward_plus", "--rendering-driver", "vulkan", "--resolution", "160x120"]
            result = subprocess.run(
                [editor, *display, "--path", project, "--script", "res://" + name, "--quit-after", "90"],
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
    run(Path(sys.argv[1]).resolve(strict=True), correctness_only="--correctness-only" in sys.argv[2:],
        vulkan="--vulkan" in sys.argv[2:])
