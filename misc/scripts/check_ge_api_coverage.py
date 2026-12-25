"""Check current GE native methods against generated C# lookups, including reverse coverage."""
import argparse
from collections import Counter, defaultdict
import csv
import json
from pathlib import Path
import re
import subprocess
import sys
import tempfile

ROOT = Path(__file__).resolve().parents[2]


def check_math(api):
    """Match generated ptrcall signatures, including scalar width and receiver placement."""
    aliases = {"float": "double", "int": "long", "String": "string", "AABB": "Aabb",
               "Vector2i": "Vector2I", "Vector3i": "Vector3I", "Vector4i": "Vector4I", "Rect2i": "Rect2I"}
    owners = "Vector2 Vector2i Rect2 Rect2i Vector3 Vector3i Transform2D Vector4 Vector4i Plane Quaternion AABB Basis Transform3D Projection Color".split()
    ids = {v["name"]: v["value"] for enum in api["global_enums"] if enum["name"] == "Variant.Type"
           for v in enum["values"]}
    expected = {}
    for cls in api["builtin_classes"]:
        owner = cls["name"]
        if owner not in owners:
            continue
        index = ids["TYPE_" + owner.upper()]
        for method in cls["methods"]:
            params = [] if method["is_static"] else [owner]
            params.extend(a["type"] for a in method.get("arguments", []))
            types = [method["return_type"], *params]
            expected[index, method["name"], method["hash"]] = [aliases.get(t, t) for t in types]
    generated = ROOT / "modules/mono/glue/GodotSharp/GodotSharp/Generated/NativeMath.cs"
    actual = {}
    pattern = r'public static (\w+) \w+\(([^)]*)\)\s*\{\s*var fn = [^;]+Resolve\(ref _\w+, (\d+), "(\w+)", (\d+)u\);'
    for ret, args, index, name, signature in re.findall(pattern, generated.read_text(encoding="utf-8-sig")):
        actual[int(index), name, int(signature)] = [ret] + [a.split()[0] for a in args.split(",") if a]
    if expected != actual or len({key[0] for key in expected}) != len(owners):
        raise ValueError([(k, expected.get(k), actual.get(k)) for k in expected.keys() | actual.keys()
                          if expected.get(k) != actual.get(k)][:10])
    print(f"Native math signatures {len(actual)} across {len(owners)} built-ins")


def audit(editor, temp, output):
    subprocess.run([editor, "--headless", "--dump-extension-api"], cwd=temp, timeout=90, check=True)
    api = json.loads((temp / "extension_api.json").read_text(encoding="utf8"))
    check_math(api)
    classes = api["classes"]
    lookups = set()
    names = defaultdict(set)
    for api in ("GodotSharp", "GodotSharpEditor"):
        source = ROOT / "modules/mono/glue/GodotSharp" / api / "Generated/GodotObjects"
        manifest = temp / "lookup.tsv"
        subprocess.run([sys.executable, ROOT / "misc/scripts/web_binding_audit/manifest.py",
                        manifest, "--generated", source], check=True)
        lookups.update(tuple(line.split("\t")) for line in manifest.read_text().splitlines())
        for file in source.glob("*.cs"):
            text = file.read_text(encoding="utf-8-sig")
            owner = re.search(r'NativeName = "([^"]+)";', text)
            if not owner:
                continue
            for group in ("SignalName", "MethodName"):
                parts = text.split("class " + group, 1)
                if len(parts) == 2:
                    block = parts[1].split("\n    }", 1)[0]
                    names[owner[1], group].update(re.findall(r'StringName @?\w+ = "([^"]+)";', block))
    counts = Counter()
    exceptions = []
    for cls in classes:
        owner = cls["name"]
        for group in ("methods", "signals"):
            for item in cls.get(group, []):
                name = item["name"]
                kind = "signal" if group == "signals" else "virtual" if item["is_virtual"] else "method"
                if kind == "method":
                    found = (owner, name, str(item["hash"])) in lookups
                else:
                    found = name in names[owner, "SignalName" if kind == "signal" else "MethodName"]
                if found:
                    counts[kind, "mapped"] += 1
                    continue
                types = [a["type"] for a in item.get("arguments", [])] + [item.get("return_value", {}).get("type", "")]
                reason = "unexplained"
                if any("*" in t for t in types):
                    reason = "pointer"
                elif owner == "Object" and name in ("to_string", "_to_string"):
                    reason = "ToString"
                exceptions.append((owner, kind, name, item.get("hash", ""), reason))
                counts[kind, reason] += 1
    with output.open("w", newline="", encoding="utf8") as f:
        writer = csv.writer(f, lineterminator="\n")
        writer.writerow(("class", "kind", "name", "hash", "reason"))
        writer.writerows(exceptions)
    print(counts)
    unknown = [row for row in exceptions if row[-1] == "unexplained"]
    if unknown:
        raise ValueError(unknown)


if __name__ == "__main__":
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument("editor", type=Path)
    cli.add_argument("--out", type=Path, default=ROOT / "bin/native-api-exceptions.csv")
    args = cli.parse_args()
    with tempfile.TemporaryDirectory(dir=ROOT / "bin") as work:
        audit(args.editor.resolve(strict=True), Path(work), args.out)
