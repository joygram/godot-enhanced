"""Compare desktop process startup and deterministic GDScript update cost."""
import json
import statistics
import subprocess
import sys
import time
from pathlib import Path

root, old, new = (Path(arg).resolve() for arg in sys.argv[1:])
root.mkdir(exist_ok=True, parents=True)
(root / "project.godot").write_text('config_version=5\n[application]\nconfig/name="EnhancedPerf"\n')
(root / "update.gd").write_text("""extends SceneTree
func _initialize():
    var actors := PackedVector2Array()
    for i in range(4096):
        actors.append(Vector2(i % 64, i / 64))
    var started := Time.get_ticks_usec()
    for frame in range(500):
        var target := Vector2(frame % 64, (frame * 7) % 64)
        for i in range(actors.size()):
            actors[i] = actors[i].move_toward(target, 0.125)
    print("PERF ", Time.get_ticks_usec() - started, " ", actors[1024])
    quit()
""")
samples = {"old": [], "new": []}
for label in ("old", "new") * 4:
    exe = old if label == "old" else new
    start = time.perf_counter()
    out = subprocess.check_output([str(exe), "--headless", "--path", str(root), "--script", "res://update.gd"],
                                  cwd=root, timeout=120, stderr=subprocess.STDOUT).decode("utf8", "replace")
    wall = round((time.perf_counter() - start) * 1000, 2)
    if "ERROR:" in out or "PERF " not in out or ("enhanced-0.3.10" if label == "old" else "enhanced-1.0.0") not in out:
        raise RuntimeError(out[:800])
    elapsed, pos = out.split("PERF ", 1)[1].splitlines()[0].split(" ", 1)
    if not samples["old"]:
        expected = pos
    if pos != expected:
        raise RuntimeError("simulation results differ")
    samples[label].append([wall, int(elapsed) / 1000])
for label, runs in samples.items():
    print("PERF_RESULT", label, json.dumps({"wall_ms_update_ms": runs, "median_excluding_warmup": list(map(statistics.median, zip(*runs[1:])))}))
