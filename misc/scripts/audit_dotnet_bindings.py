"""Inventory generated calls and report allocation, reflection and lifetime patterns.

Run after --generate-mono-glue. Patterns are review candidates, not measured costs.
"""
import argparse
import csv
from collections import Counter
from pathlib import Path
import re
import subprocess
import sys

ROOT = Path(__file__).resolve().parents[2]
MONO = ROOT / "modules/mono"
GLUE = MONO / "glue/GodotSharp"
# Keep the broad inventory informational. Only fail on known regressions in the runtime.
NATIVE_REGRESSIONS = {
    "binding_tree": r"RBMap<Object \*, CSharpScriptBinding>",
    "constructor_roundtrip": r"managed_callbacks\.ScriptManagerBridge_GetScriptNativeName\(",
    "instance_set": r"HashSet<Object \*> instances;",
    "manual_metadata_destroy": r"(?:methods_array|signals_dict|rpc_functions_dict)\.~",
    "unpooled_callback": r"\bmemnew\((?:ManagedCallable|SignalAwaiterCallable|EventSignalCallable)\(",
    "reload_property_lookup": r"\bproperties\.next\(",
    "event_name_conversion": r"\bString signal_name = signal\.name;",
}
REGRESSIONS = {
    "per_object_name_conversion": r"\bnativeTypeNameStr = stringName\.ToString\(",
    "task_queue_nodes": r"LinkedList<Task> _tasks",
    "blocking_frame_queue": r"BlockingCollection<\(SendOrPostCallback",
    "callback_buffer_copy": r"\bTryDeserializeSingleDelegate\(element\.AsByteArray\(",
    "snapshot_discard": r"snapshot\.Keys\.NativeValue\.DangerousSelfRef\.Dispose\(",
    "count_suffix_copy": r"\bstr = str\.Substring\(idx \+ slen\)",
    "bigram_string_arrays": r"\b(?:instance|text)\.Bigrams\(\)",
    "late_token_publication": r"_registration = DisposablesTracker\.Register",
    "handle_owner_from_target": r"GetLoadContext\(target\.GetType\(\)\.Assembly\)",
    "unload_strong_key": r"ConcurrentDictionary<AssemblyLoadContext,",
    "hex_concat": r"\+=\s*(?:ToHex32\(|\w+\.HexEncode\()",
    "zero_concat": r'(?:instance\s*\+=\s*"0"|s\s*=\s*s\.Insert\(begin,\s*"0"\))',
    "builder_allocation": r"\bvar \w+ = new StringBuilder\((?:instance)?\);",
    "implicit_variant_return": r"\bpartial\s+godot_variant\s+godotsharp_\w+\(",
    "reflection_arguments": r"\bnew object\??\[(?:paramCount|argc)\]",
    "metadata_invoke": r"\bgetGodot\w+\.Invoke\(null,",
    "delegate_list": r"\.GetInvocationList\s*\(",
    "stream_copy": r"\bstream\.ToArray\s*\(",
    "reflection_dispatch": r"\.DynamicInvoke\s*\(",
    "indexed_iteration": r"\bNativeFuncs\.godotsharp_dictionary_key_value_pair_at\s*\(",
    "argument_array": r"\bnew (?:godot_variant\.movable|IntPtr)\[(?:argc|\w*(?:[Cc]ount|[Ll]ength))\]",
}
RULES = {
    **REGRESSIONS,
    **NATIVE_REGRESSIONS,
    "allocator": r"\b(?:malloc|calloc|realloc|free|(?:re)?alloc_aligned_static|free_aligned_static)\(",
    "pool": r"\b(?:ArrayPool<|NativeCallBuffer<|ThreadStatic|stackalloc|NativeMemory\.Free\()",
    "lifetime": r"\b(?:GCHandleType\.\w+|AssemblyLoadContext\.GetLoadContext|ConditionalWeakTable<|WeakReference<|Unloading\s*\+=|GC\.KeepAlive\()",
    "string_concat": r'(?:\+=\s*"|"\s*\+\s*\w|\b(?:string|String)\.(?:Concat|Join|Format)\s*\()',
    "string_slice": r'\.(?:Substring|Insert|Replace|Split)\(',
    "scratch_object": r'\bnew (?:StringBuilder|MemoryStream|BinaryReader|BinaryWriter|List<[^>]+>|Dictionary<[^>]+>)\(',
    "reflection": r"\.(?:GetMethods?|GetConstructors?|GetFields?|GetProperties|GetCustomAttributes?|GetParameters|GetNestedType|CreateDelegate)\b|Activator\.CreateInstance",
    "object_dispatch": r"\b(?:DynamicInvoke|[\w.]+\.Invoke\(null,|new object\??\[|object boxed\w*)",
    "enumeration": r"\.(?:ToArray|ToList|Where|Select|OfType|OrderBy|FirstOrDefault)\b",
    "managed_array": r"\bnew [\w.<>?]+\[[^\]]*\]",
    "native_alloc": r"\b(?:NativeMemory\.Alloc\w*|memnew|memalloc|memrealloc|alloca)\(",
    "handle": r"\b(?:CustomGCHandle|GCHandle)\.(?:Alloc\w*|Free|FromIntPtr)\(",
    "unsafe_address": r"\b(?:GetUnsafeAddress|Unsafe\.AsPointer|DangerousGetHandle)\(",
    "copy": r"\b(?:Buffer\.MemoryCopy|memcpy|memmove|godotsharp_\w+_new_copy|CreateCopyingBorrowed)\(",
    "native_call": r"NativeFuncs\.godotsharp_\w+\(",
    "indexed_dictionary": r"\bgodotsharp_dictionary_key_value_pair_at\(",
    "constructor_scan": r"\.GetConstructors\(",
    # Review ownership transfers separately from borrowed variants. A raw local may
    # be intentional when ownership moves into an array slot or a native return.
    "variant_owner_review": r"^(?:var|godot_variant) \w+ = VariantUtils\.CreateFrom\w*\(",
    "variant_copy_review": r"^(?:var|godot_variant) \w+ = .+\.CopyNativeVariant\(",
    "temporary_variant": r"\b(?:Variant\.From|Variant\.CreateFrom)\(",
}
PATTERN = re.compile("|".join(f"(?P<{name}>{expr})" for name, expr in RULES.items()))


def scan_sources():
    files = subprocess.check_output(["git", "ls-files", "-co", "--exclude-standard", "-z", "modules/mono"], cwd=ROOT)
    paths = {ROOT / name for name in files.decode().split("\0") if name.endswith((".cs", ".cpp", ".h", ".inc"))}
    paths.update(ROOT / rel for rel in ("core/os/memory.cpp", "drivers/vulkan/rendering_context_driver_vulkan.cpp"))
    for project in ("GodotSharp", "GodotSharpEditor"):
        paths.update((GLUE / project / "Generated").rglob("*.cs"))
    for path in sorted(paths):
        if not path.is_file():
            continue
        rel = path.relative_to(ROOT).as_posix()
        owner = ""
        for n, line in enumerate(path.read_text(encoding="utf-8-sig").splitlines(), 1):
            line = line.strip()
            if not line or line.startswith(("//", "/*", "*", "#")):
                continue
            declaration = re.match(r"(?:public|private|internal|protected|static|[\w:*]+) [\w<>,:.*? ]+? (\w+)\(", line)
            if declaration:
                owner = declaration[1]
            for match in PATTERN.finditer(line):
                yield match.lastgroup, rel, n, owner, line


def generated():
    bodies = {}
    classes = []
    for project, group in (("GodotSharp", "NativeCalls"), ("GodotSharpEditor", "EditorNativeCalls")):
        folder = GLUE / project / "Generated"
        code = (folder / (group + ".cs")).read_text(encoding="utf-8-sig")
        blocks = re.findall(r"internal static unsafe [^\n]+? (godot_icall_\w+)\([^\n]*\)\s*\{(.*?)\n    \}", code, re.S)
        if not blocks or len(blocks) != code.count("internal static unsafe "):
            raise ValueError(f"Unparsed generated stub in {group}")
        for name, body in blocks:
            calls = re.findall(r"NativeFuncs\.godotsharp_method_bind_(ptrcall|call)\(", body)
            if len(calls) != 1 or "ThrowIfMethodUnavailable" not in body:
                raise ValueError(f"Invalid native dispatch {name}")
            if "ThrowIfNullPtr(ptr)" in body:
                raise ValueError(f"Duplicate receiver guard in {name}")
            if calls == ["ptrcall"] and name.startswith("godot_icall_1_") and "&call_arg," not in body:
                raise ValueError(f"Single argument pointer missing in {name}")
            if calls == ["ptrcall"]:
                arity = int(name.split("_")[2])
                if arity >= 2:
                    indices = [int(i) for i in re.findall(r"call_args\[(\d+)\] =", body)]
                    if f"CallArgs{arity} arguments;" not in body or indices != list(range(arity)):
                        raise ValueError(f"Incomplete native pointer table in {name}")
            if calls == ["call"] and body.count("new NativeArgumentBuffer.Owners(") != 1:
                raise ValueError(f"Missing borrowed argument lifetime guard in {name}")
            if calls == ["call"] and body.count("new NativeCallBuffer<long>") != 1:
                raise ValueError(f"Expected one shared argument buffer in {name}")
            if calls == ["call"] and ("new IntPtr[" in body or "new godot_variant.movable[" in body):
                raise ValueError(f"Unpooled argument buffer in {name}")
            bodies[group + "." + name] = (calls[0], body.count("ConvertSystemArrayToNative"),
                                          body.count("ConvertStringToNative"), body.count("InteropUtils.UnmanagedGetManaged"))
        classes.extend(sorted((folder / "GodotObjects").glob("*.cs")))
    seen = set()
    batch_types = Counter()
    batch_classes = set()
    expected_direct = {
        (kind, method)
        for kind in ("Node2D", "Node3D")
        for method in ("GetPosition", "SetPosition")
    }
    expected_direct.update(("RenderingServer", name) for name in (
        "CanvasItemCreate", "CanvasItemSetTransform", "CanvasItemSetVisible", "FreeRid",
    ))
    for path in classes:
        code = path.read_text(encoding="utf-8-sig")
        fields = dict(re.findall(r"(MethodBind\d+) = (?:GodotObject\.)?ClassDB_get_method_with_compatibility\(NativeName, MethodName\.(@?\w+),", code))
        calls = re.findall(r"((?:Editor)?NativeCalls\.godot_icall_\w+)\((MethodBind\d+)", code)
        # Shared stubs accept prevalidated pointers. Nullable object arguments
        # may still use GetPtr, but the receiver must always be checked.
        if re.search(r"NativeCalls\.godot_icall_\w+\(MethodBind\d+, GodotObject\.GetPtr\(Singleton\)", code):
            raise ValueError(f"Unchecked singleton receiver in {path}")
        if len(fields) != code.count("ClassDB_get_method_with_compatibility("):
            raise ValueError(f"Unparsed method binding in {path}")
        for stub, field in calls:
            seen.add(stub)
            yield path.stem, fields[field], stub, *bodies[stub]
        direct = set()
        for body in re.findall(r"^    [^\n]*unsafe [^\n]+\n    \{(.*?)^    \}", code, re.M | re.S):
            match = re.search(r"NativeFuncs\.godotsharp_method_bind_ptrcall\((MethodBind\d+), (__self|IntPtr.Zero), (null|&__arg|__args), (null|&__result)\);", body)
            if not match:
                continue
            field, receiver, args, result = match.groups()
            if f"ThrowIfMethodUnavailable({field});" not in body or field in direct:
                raise ValueError(f"Invalid direct method guard in {path} {field}")
            if receiver == "__self":
                if "GetPtr(this)" in body:
                    if "GC.KeepAlive(this);" not in body.split(match.group())[1]:
                        raise ValueError(f"Missing receiver lifetime guard in {path} {field}")
                elif "GetPtr(Singleton)" not in body or "ThrowIfNullPtr(__self)" not in body:
                    raise ValueError(f"Missing singleton guard in {path} {field}")
            if args == "&__arg" and "void* __arg = &" not in body:
                raise ValueError(f"Missing direct argument in {path} {field}")
            if args == "__args":
                storage = re.search(r"CallArgs(\d+) __storage;", body)
                indices = [int(i) for i in re.findall(r"__args\[(\d+)\] = &", body)]
                if not storage or indices != list(range(int(storage[1]))):
                    raise ValueError(f"Incomplete direct arguments in {path} {field}")
            if path.stem in ("Node2D", "Node3D") and fields[field] in ("GetPosition", "SetPosition"):
                operand = "&__result" if fields[field] == "GetPosition" else "__arg"
                if (f"{field}Accessor = NativeFuncs.ResolveNodeAccessor({field});" not in code or
                        f"{field}Accessor)(__self, {operand});" not in body or
                        f"if ({field}Accessor != IntPtr.Zero)" not in body):
                    raise ValueError(f"Missing cached native position accessor in {path} {field}")
            direct.add(field)
            expected_direct.discard((path.stem, fields[field]))
            yield path.stem, fields[field], "direct", "direct_ptrcall", 0, 0, 0
        batches = re.findall(
            r"public static void (\w+)Batch\(ReadOnlySpan<ulong> ids, (ReadOnlySpan|Span)<(\w+)> values\)"
            r" => NodeTransformBatch\.(Read|Write)\((MethodBind\d+), ids, values\);", code)
        if len(batches) != code.count("=> NodeTransformBatch."):
            raise ValueError(f"Unparsed generated node batch in {path}")
        for method, span, value, mode, field in batches:
            if (field not in direct or fields[field] != method or
                    (span == "Span") != (mode == "Read") or
                    method.startswith("Set") != (mode == "Write")):
                raise ValueError(f"Invalid generated batch in {path} {method}")
            batch_classes.add(path.stem)
            batch_types[value] += 1
        if len(direct) != code.count("NativeFuncs.godotsharp_method_bind_ptrcall("):
            raise ValueError(f"Unparsed direct binding in {path}")
        if fields.keys() != direct | {field for _, field in calls}:
            raise ValueError(f"Unlinked method bindings in {path}")
    print(f"{len(classes)} generated files, {len(seen)}/{len(bodies)} stubs referenced")
    print(f"{sum(batch_types.values())} generated batches on {len(batch_classes)} classes: {dict(batch_types)}")
    if not {"Node2D", "Node3D", "CanvasItem", "AudioStreamPlayer", "CharacterBody2D"} <= batch_classes:
        raise ValueError("Missing generated batch classes")
    if expected_direct:
        raise ValueError(f"Missing direct ptrcalls {sorted(expected_direct)}")
    if seen != bodies.keys():
        raise ValueError(f"Unlinked stubs {sorted(bodies.keys() - seen)}")


def main():
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument("--out", type=Path, default=ROOT / "bin/interop-audit")
    cli.add_argument("--run", type=Path, help="Also run the probes with this C# editor")
    cli.add_argument("--compare", metavar="REV", help="Count regression patterns removed and added since REV")
    args = cli.parse_args()
    if args.compare:
        ref = subprocess.check_output(["git", "rev-parse", "--verify", "--end-of-options", args.compare + "^{commit}"],
                                      cwd=ROOT, text=True).strip()
        diff = subprocess.check_output(["git", "diff", "--no-color", "--no-ext-diff", "-U0", ref, "--",
                                       "modules/mono/glue/GodotSharp/GodotSharp/Core", "modules/mono/*.cpp", "modules/mono/csharp_script.h"], cwd=ROOT, encoding="utf-8")
        for name, expr in (REGRESSIONS | NATIVE_REGRESSIONS).items():
            rule = re.compile(expr)
            hits = Counter(line[0] for line in diff.splitlines() if line.startswith(("+", "-")) and rule.search(line))
            print(f"{name}: {hits['-']} removed, {hits['+']} added")
    args.out.mkdir(exist_ok=True, parents=True)
    subprocess.run([sys.executable, ROOT / "misc/scripts/check_dotnet_interop.py"], check=True)
    failures = []
    for name, columns, rows in [
        ("patterns", ["rule", "path", "line", "context", "source"], scan_sources()),
        ("bindings", ["class", "method", "stub", "dispatch", "arrays", "strings", "objects"], generated()),
    ]:
        counts = Counter()
        with (args.out / (name + ".tsv")).open("w", newline="", encoding="utf-8") as stream:
            writer = csv.writer(stream, delimiter="\t")
            writer.writerow(columns)
            for row in rows:
                counts[row[0 if name == "patterns" else 3]] += 1
                writer.writerow(row)
                if ((row[0] in REGRESSIONS and "/GodotSharp/Core/" in row[1]) or
                        (row[0] in NATIVE_REGRESSIONS and row[1].startswith("modules/mono/") and row[1].endswith((".cpp", "/csharp_script.h")))):
                    failures.append(f"{row[1]}:{row[2]} {row[0]}")
        print(name, dict(counts), flush=True)
    if failures:
        raise SystemExit("\n".join(failures))
    if args.run:
        subprocess.run([sys.executable, ROOT / "misc/scripts/check_native_bindings.py", args.run], check=True)


if __name__ == "__main__":
    main()
