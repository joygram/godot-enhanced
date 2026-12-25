"""Inventory first-party GE dispatch patterns. Report candidates separately from regressions."""
from collections import Counter
from pathlib import Path
import re
import subprocess

ROOT = Path(__file__).resolve().parents[2]
PATTERNS = {
    "const-write-view": re.compile(rb"\bconst [\w:<>]+ \*\w+ = [\w.>\-]+\.ptrw\(\);"),
    "snapshot-write-view": re.compile(rb"\b\w*(?:copy|snapshot)\.ptrw\("),
    "managed-dispatch": re.compile(rb"\.(?:DynamicInvoke|GetInvocationList|GetParameters|GetMethods|GetFields|ToArray)\("),
    "upload-write-view": re.compile(rb"buffer_update\([^;\n]+\.ptrw\("),
    "render-sync": re.compile(rb"\b(?:force_sync|sync|wait_for_completion|wait_for_frame)\("),
}
GUARDS = {
    "scene/main/scene_tree.cpp": re.compile(rb"(?:nodes_copy|E->value\.nodes)\.ptrw\("),
    "modules/mono/glue/runtime_interop.cpp": re.compile(rb"push_back\(p_input\["),
    "servers/rendering/renderer_rd/storage_rd/material_storage.cpp": re.compile(rb"const RID \*textures = texture_cache\.ptrw"),
}


def main():
    paths = subprocess.check_output(["git", "ls-files", "-z"], cwd=ROOT).decode().split("\0")
    counts = Counter()
    hits = Counter()
    rows = []
    failed = []
    checked = set()
    for path in paths:
        file = ROOT / path
        if file.suffix not in {".cpp", ".h", ".hpp", ".c", ".cc", ".mm", ".cs", ".gd"}:
            continue
        if set(path.split("/")) & {"thirdparty", "Generated", "tests"} or ".gen." in path:
            continue
        data = file.read_bytes()
        counts[file.suffix] += 1
        if path in GUARDS:
            checked.add(path)
            if GUARDS[path].search(data):
                failed.append(path)
        for label, pattern in PATTERNS.items():
            if label == "managed-dispatch" and file.suffix != ".cs":
                continue
            if label == "render-sync" and not path.startswith(("drivers/", "servers/rendering", "scene/")):
                continue
            for match in pattern.finditer(data):
                hits[label] += 1
                line = data.count(b"\n", 0, match.start()) + 1
                rows.append(f"{label}\t{path}\t{line}\t{match[0].decode()}")
    report = ROOT / "bin/interop-audit/engine-paths.tsv"
    report.parent.mkdir(parents=True, exist_ok=True)
    report.write_text("pattern\tpath\tline\tmatch\n" + "\n".join(rows) + "\n", encoding="utf-8")
    print(sum(counts.values()), dict(counts), dict(hits))
    if failed or checked != set(GUARDS):
        raise SystemExit(f"Check dispatch paths {failed}, missing {set(GUARDS) - checked}")


if __name__ == "__main__":
    main()
