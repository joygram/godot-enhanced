"""Summarize GE combat FRAME logs without assuming a target frame interval."""
import argparse
import csv
import math
import re
from collections import Counter, defaultdict
from pathlib import Path
from statistics import median


def frames(path):
    lines = path.read_text(encoding="utf8").splitlines()
    if not any(line.startswith("MATRIX done ") for line in lines) or any("ERROR:" in line for line in lines):
        raise ValueError(f"Incomplete or failed run {path}")
    version = next(re.search(r"enhanced-([\d.]+\w*)", line)[1] for line in lines if line.startswith("Godot Engine") and "enhanced-" in line)
    settings = next((line[9:] for line in lines if line.startswith("SETTINGS ")), "unlogged")
    count = Counter()
    for line in lines:
        if not line.startswith("FRAME "):
            continue
        _, tier, work, elapsed, allocated, *gc = line.split()
        work, elapsed = float(work), float(elapsed)
        if not 0 <= work <= elapsed < math.inf or len(gc) > 1:
            raise ValueError(line)
        count[tier] += 1
        yield version, settings, path.name, int(tier), count[tier], work, elapsed, int(allocated), int(gc[0]) if gc else None
    if not count:
        raise ValueError(f"No frames in {path}")


def report(rows):
    groups = defaultdict(list)
    for row in rows:
        groups[row[:2] + (row[3],)].append(row)
    print("| GE | Logged settings | Tier | Frames | Work median / P95 ms | Interval median / P95 ms | B/frame median | GC overlap in slowest 5% |")
    print("|---|---|---:|---:|---:|---:|---:|---:|")
    for (version, settings, tier), group in sorted(groups.items()):
        def stats(index):
            values = sorted(r[index] for r in group)
            return f"{median(values):.4f} / {values[math.ceil(.95 * len(values)) - 1]:.4f}"
        tail = sorted(group, key=lambda r: -r[6])[:math.ceil(.05 * len(group))]
        overlap = "unknown" if any(r[8] is None for r in tail) else f"{sum(r[8] > 0 for r in tail)}/{len(tail)}"
        print(f"| {version} | {settings} | {tier} | {len(group)} | {stats(5)} | {stats(6)} | {median(r[7] for r in group):g} | {overlap} |")


if __name__ == "__main__":
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument("logs", type=Path, nargs="+")
    cli.add_argument("--csv", type=Path, required=True)
    args = cli.parse_args()
    if len({path.resolve() for path in args.logs}) != len(args.logs):
        cli.error("Duplicate input log")
    rows = [r for path in args.logs for r in frames(path)]
    with args.csv.open("w", newline="", encoding="utf8") as stream:
        writer = csv.writer(stream, lineterminator="\n")
        writer.writerow(("engine", "settings", "log", "tier", "sample", "work_ms", "interval_ms", "managed_bytes", "gen0_delta"))
        writer.writerows(rows)
    report(rows)
