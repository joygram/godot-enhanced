"""Exercise real GE render backends and verify the pixels presented by the root viewport."""
import argparse
import csv
import statistics
from pathlib import Path
import subprocess
import tempfile

from compare_ge_bindings import ROOT, prepare


def main():
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument("editor", type=Path)
    cli.add_argument("drivers", nargs="+", choices=("vulkan", "opengl3"))
    cli.add_argument("--out", type=Path, default=ROOT / "bin/ge-render.csv")
    args = cli.parse_args()
    samples = []
    with tempfile.TemporaryDirectory(dir=ROOT / "bin") as temp:
        editor, project, env, version = prepare(args.editor.resolve(), Path(temp) / "render", True, files=("RenderingProbe.cs",))
        print(version)
        for driver in args.drivers:
            method = "gl_compatibility" if driver == "opengl3" else "forward_plus"
            command = [editor, "--path", project, "--resolution", "256x144", "--rendering-method", method,
                       "--rendering-driver", driver, "--script", "res://RenderingProbe.cs", "--quit-after", "120"]
            proc = subprocess.run(command, env=env, text=True, encoding="utf8", errors="replace",
                                  stdout=subprocess.PIPE, stderr=subprocess.STDOUT, timeout=60)
            for line in proc.stdout.splitlines():
                if line.startswith("GPU "):
                    print(line)
            rows = [list(map(int, line.split()[2:])) for line in proc.stdout.splitlines()
                    if line.startswith(f"DRAW {driver} ")]
            if len(rows) != 60 or proc.returncode or f"RENDER_OK {driver} 8" not in proc.stdout or "ERROR:" in proc.stdout:
                raise RuntimeError(f"Rendering check failed for {driver}\n{proc.stdout[-1200:]}")
            samples.extend((version, driver, i, *row) for i, row in enumerate(rows))
            print(driver, "median/P95 us", [(statistics.median(col), sorted(col)[56])
                                           for col in (*zip(*rows), list(map(sum, rows)))])
    with args.out.open("w", newline="", encoding="utf8") as stream:
        writer = csv.writer(stream, lineterminator="\n")
        writer.writerow("engine driver sample process_to_pre_us pre_to_post_us post_to_process_us".split())
        writer.writerows(samples)


if __name__ == "__main__":
    main()
