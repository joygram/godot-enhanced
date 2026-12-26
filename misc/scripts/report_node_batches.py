"""Summarize three check_mono_frame.py sessions using benchmark packs per Web thread mode."""
import argparse
import csv
from pathlib import Path
from statistics import median


def collect(folder, prefix):
    rows = []
    routes = ("gd", "individual", "batch")
    for mode in ("st", "mt"):
        for session in range(1, 4):
            path = folder / f"{prefix}-{mode}-{session}.log"
            log = path.read_text(encoding="utf-8")
            for marker in ("MONO_NODE_BATCH_OK", "MONO_WEB_FRAME_OK", "NODE_ROUTE Node2D 10", "NODE_ROUTE Node3D 24"):
                if marker not in log:
                    raise ValueError(f"{path} lacks {marker}")
            expected = {(dim, route, sample) for dim in (2, 3) for route in range(3) for sample in range(12)}
            for line in log.splitlines():
                if not line.startswith("NODE_BATCH "):
                    continue
                dim, route, sample, elapsed, allocated = map(int, line.split()[1:])
                if elapsed <= 0 or (dim, route, sample) not in expected:
                    raise ValueError(f"{path} invalid measurement {line}")
                expected.remove((dim, route, sample))
                rows.append((mode, session, dim, routes[route], sample, elapsed, allocated if route else ""))
            if expected:
                raise ValueError(f"{path} missing {len(expected)} measurements")
    return rows


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("folder", type=Path)
    parser.add_argument("prefix")
    parser.add_argument("output", type=Path)
    args = parser.parse_args()
    rows = collect(args.folder, args.prefix)
    with args.output.open("w", newline="", encoding="utf-8") as stream:
        writer = csv.writer(stream, lineterminator="\n")
        writer.writerow(("template", "session", "dimension", "route", "round", "usec", "managed_bytes"))
        writer.writerows(rows)
    print("| Template | Nodes | GD ms | C# individual ms | C# batch ms | Speedup vs individual | Speedup vs GD | Batch managed B median / max |")
    print("|---|---|---:|---:|---:|---:|---:|---:|")
    for mode in ("st", "mt"):
        for dim in (2, 3):
            group = [r for r in rows if r[0] == mode and r[2] == dim]
            gd, individual, batch = [median(r[5] for r in group if r[3] == route) / 1000
                                     for route in ("gd", "individual", "batch")]
            alloc = [r[6] for r in group if r[3] == "batch"]
            print(f"| {mode.upper()} | {dim}D | {gd:.4f} | {individual:.4f} | {batch:.4f} | "
                  f"{individual / batch:.2f}× | {gd / batch:.2f}× | {median(alloc):g} / {max(alloc)} |")


if __name__ == "__main__":
    main()
