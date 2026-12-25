"""Compare GE idle and physics traversal plus signal wait allocations."""
import argparse
import csv
from pathlib import Path
import statistics
import subprocess
import tempfile

from compare_ge_bindings import ROOT, prepare


def measure(job, run, candidate):
    editor, work, env, version = job
    result = subprocess.run(
        [editor, "--headless", "--path", work, "--script", "res://FrameSignalProbe.cs", "--quit-after", "180"],
        stdout=subprocess.PIPE, stderr=subprocess.STDOUT, env=env, timeout=90, text=True, encoding="utf8", errors="replace")
    if result.returncode or "FRAME_SIGNALS_OK" not in result.stdout or "ERROR:" in result.stdout:
        raise RuntimeError(result.stdout[-1500:])
    loops = []
    waits = []
    for line in result.stdout.splitlines():
        if line.startswith("LOOP "):
            count, idle, idle_bytes, physics, physics_bytes, hz = map(int, line.split()[1:])
            if count != 2048 or min(idle, physics, hz) <= 0:
                raise ValueError(line)
            loops.append((version, run, len(loops), count, idle * 1000 / hz, idle_bytes, physics * 1000 / hz, physics_bytes))
        elif line.startswith("FANOUT "):
            _, capture, registration, completion = line.split()
            waits.append((version, run, capture, int(registration), int(completion)))
    if len(loops) != 16 or (candidate and sorted(w[2] for w in waits) != ["False"] * 3 + ["True"] * 3):
        raise RuntimeError("Missing samples")
    return loops, waits


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("previous", type=Path)
    parser.add_argument("current", type=Path)
    parser.add_argument("--output", type=Path, default=ROOT / "bin")
    args = parser.parse_args()
    loops, waits = [], []
    with tempfile.TemporaryDirectory(dir=ROOT / "bin") as tmp:
        jobs = [prepare(p.resolve(), Path(tmp) / str(i), bool(i), files=("FrameReceiver.cs", "FrameSignalProbe.cs", "RemovingReceiver.cs"))
                for i, p in enumerate([args.previous, args.current])]
        for run in range(4):
            for i in ([0, 1] if run % 2 == 0 else [1, 0]):
                frames, fanout = measure(jobs[i], run, bool(i))
                loops.extend(frames)
                waits.extend(fanout)
    for name, header, rows in [
        ("ge-node-loop", "engine run sample nodes idle_ms idle_bytes physics_ms physics_bytes", loops),
        ("ge-signal-waits", "engine run capture registration_bytes completion_bytes", waits),
    ]:
        with (args.output / (name + ".csv")).open("w", newline="", encoding="utf8") as stream:
            writer = csv.writer(stream, lineterminator="\n")
            writer.writerow(header.split())
            writer.writerows(rows)
    for version in dict.fromkeys(row[0] for row in loops):
        print(version, *[statistics.median(r[k] for r in loops if r[0] == version) for k in range(4, 8)])
    for capture in ("True", "False"):
        print(capture, *[statistics.median(r[k] for r in waits if r[2] == capture) for k in (3, 4)])


if __name__ == "__main__":
    main()
