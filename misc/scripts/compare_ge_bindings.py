"""Compare the same GDScript and optimized C# workloads on two GE editor kits."""
import argparse
import csv
import os
from pathlib import Path
import shutil
import statistics
import subprocess
import tempfile
from xml.sax.saxutils import escape

ROOT = Path(__file__).resolve().parents[2]
TESTS = ROOT / "misc/scripts/agent_tests"
CASES = {"array": 50, "concat": 500, "dict": 50, "mixed": 100}
LANGUAGES = {"gd": ("native_binding_probe.gd", "GD_BIND"), "cs": ("NativeBindingProbe.cs", "BIND")}


def prepare(editor, work, candidate_api=False, *, files=None):
    banner = subprocess.check_output([editor, "--version"], text=True).strip()
    if ".mono.enhanced-" not in banner:
        raise ValueError(f"Expected a GE .NET editor, got {banner}")
    engine, revision = banner.split(".mono.enhanced-", 1)
    version = ".".join(revision.split(".")[:3])
    sdk = engine.split(".stable")[0] + ".0-ge." + version
    feed = editor.parent / "nuget"
    if not (feed / f"Godot.NET.Sdk.{sdk}.nupkg").is_file():
        raise FileNotFoundError(f"Missing GE SDK {sdk} in {feed}")
    work.mkdir()
    if files is None:
        files = ("BindingTarget.cs", "NativeBindingProbe.cs", "native_binding_probe.gd")
    for name in files:
        shutil.copy(TESTS / name, work)
    (work / "project.godot").write_text(
        'config_version=5\n[application]\nconfig/name="NativeCheck"\n[dotnet]\nproject/assembly_name="NativeCheck"\n'
    )
    constants = "" if candidate_api else ";GE_BASELINE"
    (work / "NativeCheck.csproj").write_text(
        f'<Project Sdk="Godot.NET.Sdk/{sdk}"><PropertyGroup><TargetFramework>net11.0</TargetFramework>'
        f'<EnableDynamicLoading>true</EnableDynamicLoading><DefineConstants>$(DefineConstants){constants}</DefineConstants>'
        '<Optimize>true</Optimize></PropertyGroup></Project>'
    )
    (work / "nuget.config").write_text(
        f'<configuration><packageSources><clear/><add key="ge" value="{escape(str(feed))}"/></packageSources></configuration>'
    )
    env = dict(os.environ, NUGET_PACKAGES=str(work / ".packages"))
    env.pop("GE_CHECK_CORRECTNESS_ONLY", None)
    subprocess.run(["dotnet", "build", "-clp:ErrorsOnly"], cwd=work, env=env, check=True, timeout=180)
    return editor, work, env, banner


def measure(job, language, run):
    editor, work, env, version = job
    name, prefix = LANGUAGES[language]
    result = subprocess.run(
        [editor, "--headless", "--path", work, "--script", "res://" + name, "--quit-after", "90"],
        env=env, text=True, encoding="utf8", errors="replace", stdout=subprocess.PIPE,
        stderr=subprocess.STDOUT, timeout=120,
    )
    if result.returncode or "BINDINGS_OK" not in result.stdout or "ERROR:" in result.stdout:
        raise RuntimeError(result.stdout[-2500:])
    counts = dict.fromkeys(CASES, 0)
    for line in result.stdout.splitlines():
        if not line.startswith(prefix + " "):
            continue
        _, case, iterations, ms, *allocated = line.split()
        if case in CASES:
            if int(iterations) != CASES[case]:
                raise ValueError(line)
            counts[case] += 1
        yield version, language, run, case, int(iterations), float(ms), int(allocated[0]) if allocated else None
    if set(counts.values()) != {3}:
        raise RuntimeError(f"Incomplete samples {counts}")


def main():
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument("previous", type=Path)
    cli.add_argument("current", type=Path)
    cli.add_argument("--out", type=Path, default=ROOT / "bin/ge-binding-comparison.csv")
    cli.add_argument("--candidate-api", action="store_true", help="Exercise current-only packed buffer APIs on the second editor")
    args = cli.parse_args()
    rows = []
    with tempfile.TemporaryDirectory(dir=ROOT / "bin", prefix="compare-") as temp:
        jobs = [prepare(p.resolve(), Path(temp) / str(i), i == 1 and args.candidate_api) for i, p in enumerate((args.previous, args.current))]
        for run in range(4):
            for job in jobs[::1 if run % 2 == 0 else -1]:
                for language in LANGUAGES:
                    batch = list(measure(job, language, run))
                    if args.candidate_api and job is jobs[1] and language == "cs":
                        for case in ("packed", "view", "reuse"):
                            selected = [r for r in batch if r[3] == case]
                            if len(selected) != 3 or any(r[4] != 10000 for r in selected):
                                raise RuntimeError(f"Incomplete {case} samples")
                            if case != "packed" and any(r[6] != 0 for r in selected):
                                raise RuntimeError(f"Managed allocation in {case}")
                    rows.extend(batch)
    with args.out.open("w", newline="", encoding="utf8") as stream:
        writer = csv.writer(stream)
        writer.writerow(("engine", "language", "run", "case", "iterations", "ms", "managed_bytes"))
        writer.writerows(rows)
    for case in CASES:
        for job in jobs:
            for lang in LANGUAGES:
                samples = [r[5] for r in rows if r[0] == job[3] and r[1] == lang and r[3] == case]
                print(case, job[3], lang, statistics.median(samples))


if __name__ == "__main__":
    main()
