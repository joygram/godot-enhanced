"""Validate Chromium MATRIX trial logs and summarize all GE web configurations."""
import argparse
import csv
import json
from pathlib import Path
from statistics import median
import sys


def summarize(folder, commit):
    info = json.loads((folder / "info.json").read_text())
    if info["sha"] != commit or info["key"] != folder.name:
        raise ValueError(f"Wrong build in {folder}")
    samples = []
    for i in range(1, 4):
        path = folder / f"trial-{i}.json"
        trial = json.loads(path.read_text())
        if trial.get("failure") or any(line.lstrip().lower().startswith(("error ", "error:", "unhandled exception"))
                                       for line in trial["logs"]):
            raise ValueError(f"Browser error in {path}")
        shared = "true" if "-mt-" in folder.name else "false"
        if (trial["key"] != folder.name or trial["trial"] != i or trial["rss"] <= 0
                or trial["done"][-2] != shared or not trial["sqlite"]):
            raise ValueError(f"Invalid runtime or missing SQLite check in {path}")
        rows = [line.split() for line in trial["logs"] if line.startswith("CACHE ")]
        if len(rows) != 6 or any(len(r) != 7 or r[1] != str(n) or r[-2:] != ["15000", "500"]
                                 for n, r in enumerate(rows)):
            raise ValueError(f"Unexpected battle results in {path}")
        for n in (1, 2, 4, 5):
            samples.append([int(trial["start"][-1]), float(trial["frame"][0]), float(rows[n][2]),
                            int(rows[n][3]), int(rows[n][4]), int(trial["done"][-3]) / 2**20,
                            trial["rss"] / 2**20])
    return [folder.name, *(round(median(values), 2) for values in zip(*samples))]


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("directory", type=Path)
    parser.add_argument("commit")
    parser.add_argument("--historical", action="store_true", help="Include existing archived CoreCLR logs")
    args = parser.parse_args()
    runtimes = ("mono-st", "mono-mt")
    if args.historical:
        runtimes += ("coreclr-st", "coreclr12-mt")
    rows = [summarize(args.directory / f"{runtime}-{mode}", args.commit)
            for runtime in runtimes
            for mode in ("release", "debug")]
    writer = csv.writer(sys.stdout, lineterminator="\n")
    writer.writerow(["configuration", "start_ms", "idle_max_ms", "battle_ms", "gen0",
                     "allocated_bytes", "wasm_mib", "peak_renderer_mib"])
    writer.writerows(rows)


if __name__ == "__main__":
    main()
