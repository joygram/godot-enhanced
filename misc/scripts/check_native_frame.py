"""Exercise native render submission and object lifetime without loading a desktop .NET host."""
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile

ROOT = Path(__file__).resolve().parents[2]


def run(editor):
    with tempfile.TemporaryDirectory(dir=ROOT / "bin", prefix="native-frame-") as work:
        project = Path(work)
        (project / "project.godot").write_text('config_version=5\n[application]\nconfig/name="NativeFrame"\n')
        for probe, marker in (("engine_dispatch_probe", "ENGINE_DISPATCH_OK"),
                              ("frame_lifetime_probe", "FRAME_LIFETIME_OK"),
                              ("material_uniform_probe", "MATERIAL_UNIFORMS_OK")):
            shutil.copy(ROOT / "misc/scripts/agent_tests" / (probe + ".gd"), project)
            for mode in (("headless",) if probe == "engine_dispatch_probe" else ("safe", "separate")):
                flags = ["--headless"] if mode == "headless" else [
                    "--render-thread", mode, "--rendering-method", "forward_plus",
                    "--rendering-driver", "vulkan", "--resolution", "160x120"]
                result = subprocess.run([editor, "--path", project, *flags, "--script", "res://" + probe + ".gd",
                                         "--quit-after", "90"], stdout=subprocess.PIPE, stderr=subprocess.STDOUT, timeout=60)
                output = result.stdout.decode(errors="replace")
                if result.returncode or marker not in output or "ERROR:" in output or "leaked" in output:
                    raise SystemExit(f"{probe} {mode}\n{output}")
                print(mode, marker)


if __name__ == "__main__":
    run(Path(sys.argv[1]).resolve(strict=True))
