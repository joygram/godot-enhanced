"""Compare ABI-compatible GE math assemblies in isolated editor processes."""
import csv
import os
from pathlib import Path
import shutil
import statistics
import subprocess
import sys
import tempfile
from xml.etree import ElementTree

ROOT = Path(__file__).resolve().parents[2]
BIN = ROOT / "bin"


def run(baseline, automatic, output):
    dll = "godotEnhancedSharp.dll"
    variants = {"baseline": baseline, "automatic": automatic, "fixed": BIN / "GodotSharp/Api/Debug" / dll}
    props = ElementTree.parse(ROOT / "modules/mono/SdkPackageVersions.props")
    version = props.findtext("PropertyGroup/PackageVersion_Godot_NET_Sdk")
    rows = []
    expected = (ROOT / "misc/scripts/agent_tests/MathTiming.cs").read_text().count('Measure("') * 9
    with tempfile.TemporaryDirectory(dir=BIN, prefix="math-timing-") as tmp:
        work = Path(tmp)
        project = work / "project"
        project.mkdir()
        shutil.copy(ROOT / "misc/scripts/agent_tests/MathTiming.cs", project)
        (project / "project.godot").write_text(
            'config_version=5\n[application]\nconfig/name="Timing"\n[dotnet]\nproject/assembly_name="Timing"\n'
        )
        (project / "Timing.csproj").write_text(
            f'<Project Sdk="Godot.NET.Sdk/{version}"><PropertyGroup><TargetFramework>net11.0</TargetFramework>'
            '<Optimize>true</Optimize><EnableDynamicLoading>true</EnableDynamicLoading></PropertyGroup></Project>'
        )
        (project / "nuget.config").write_text(
            '<configuration><packageSources><clear/><add key="local" value="../../nuget"/></packageSources></configuration>'
        )
        env = dict(os.environ, NUGET_PACKAGES=str(work / "packages"))
        subprocess.run(["dotnet", "build", "-clp:ErrorsOnly"], cwd=project, env=env, check=True)
        exe = "godot.windows.editor.x86_64.mono"
        for suffix in (".exe", ".console.exe"):
            shutil.copy(BIN / (exe + suffix), work)
        shutil.copytree(BIN / "GodotSharp", work / "GodotSharp")
        order = list(variants)
        for mode in ("default", "tiering_off"):
            if mode == "default":
                env.pop("DOTNET_TieredCompilation", None)
            else:
                env["DOTNET_TieredCompilation"] = "0"
            for cycle in range(3):
                for variant in order[cycle:] + order[:cycle]:
                    for dest in [work / "GodotSharp/Api/Debug" / dll, *project.rglob(dll)]:
                        shutil.copyfile(variants[variant], dest)
                    result = subprocess.run(
                        [work / (exe + ".console.exe"), "--headless", "--path", project,
                         "--script", "res://MathTiming.cs", "--quit-after", "10"],
                        env=env, capture_output=True, timeout=60, check=True)
                    log = (result.stdout + result.stderr).decode(errors="replace")
                    route = "native" if variant == "automatic" else "managed"
                    if "VM Mono" not in log or "ROUTE " + route not in log or log.count("TIME,") != expected or "ERROR:" in log:
                        raise RuntimeError(log)
                    for line in log.splitlines():
                        if line.startswith("TIME,"):
                            rows.append([mode, cycle, variant, *line.split(",")[1:]])
    with output.open("w", newline="") as f:
        writer = csv.writer(f, lineterminator="\n")
        writer.writerow("jit cycle variant operation sample ns_per_item thread_allocated_bytes checksum".split())
        writer.writerows(rows)
    for mode in ("default", "tiering_off"):
        for op in sorted({row[3] for row in rows}):
            values = [row for row in rows if row[0] == mode and row[3] == op]
            groups = [[r for r in values if r[2] == key] for key in variants]
            if any(len(g) != 27 for g in groups) or any(int(r[6]) for r in values):
                raise ValueError((mode, op, "sample count or allocation"))
            if {r[7] for r in groups[0]} != {r[7] for r in groups[2]}:
                raise ValueError((mode, op, "checksum"))
            medians = [statistics.median(float(r[5]) for r in g) for g in groups]
            print(mode, op, *medians, round(medians[1] / medians[2], 2))


if __name__ == "__main__":
    run(*(Path(arg).resolve() for arg in sys.argv[1:]))
