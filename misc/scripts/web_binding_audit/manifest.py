"""Extract the exact class, method and compatibility hash requested by GE's generated C# wrappers."""
import argparse
from pathlib import Path
import re

root = Path(__file__).resolve().parents[3]
parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument("output", type=Path, help="TSV to embed in the test game")
parser.add_argument("--generated", type=Path, default=root / "modules/mono/glue/GodotSharp/GodotSharp/Generated/GodotObjects")
args = parser.parse_args()
rows = set()
declarations = 0
for path in sorted(args.generated.glob("*.cs")):
    source = path.read_text(encoding="utf-8-sig")
    count = source.count("ClassDB_get_method_with_compatibility(")
    if not count:
        continue
    types = re.findall(r'NativeName = "([^"]+)";', source)
    names = dict(re.findall(r'StringName (@?\w+) = "([^"]+)";', source))
    binds = re.findall(r'ClassDB_get_method_with_compatibility\(NativeName, MethodName\.(@?\w+), (\d+)ul\)', source)
    if len(types) != 1 or len(binds) != count:
        raise ValueError(f"Unrecognized generated binding in {path}")
    declarations += count
    for field, signature in binds:
        rows.add((types[0], names[field], signature))
if not rows:
    raise SystemExit("Generate the C# glue first")
args.output.write_text("".join("\t".join(row) + "\n" for row in sorted(rows)), encoding="utf-8")
print(f"{declarations} generated lookups, {len(rows)} distinct signatures")
