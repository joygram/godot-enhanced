"""Check ordered GE callback tables before building either side of the ABI."""

import re
from itertools import zip_longest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2] / "modules/mono"
CORE = ROOT / "glue/GodotSharp/GodotSharp/Core"


def arity(args):
    # Ignore commas in function pointers and nested generic parameters.
    while "<" in args:
        reduced = re.sub(r"<[^<>]*>", "", args)
        if reduced == args:
            raise ValueError(f"Unbalanced signature {args}")
        args = reduced
    return 0 if not args.strip() else args.count(",") + 1


def audit(label, native, managed):
    if not native or len(dict(native)) != len(native):
        raise ValueError(f"{label} has an empty or duplicate callback table")
    for index, (left, right) in enumerate(zip_longest(native, managed)):
        if left != right:
            raise ValueError(f"{label} slot {index} C++ {left} vs C# {right}")
    print(f"{label} {len(native)} slots match by name, order and parameter count")


def check_return(name, native, managed):
    # The generated managed Error enum is long. The C++ enum uses an i32
    # return on wasm, unlike existing wrapper functions returning int64_t.
    aliases = {
        "Error": ("int",), "int": ("int",), "int32_t": ("int",), "uint32_t": ("uint",),
        "int64_t": ("long", "Int64", "Error"), "bool": ("godot_bool", "bool"),
        "const char *": ("IntPtr",), "GCHandleIntPtr": ("IntPtr",), "Object *": ("IntPtr",), "const MethodBind *": ("IntPtr",),
        "Variant::PTRBuiltInMethod": ("IntPtr",), "String *": ("godot_string*",),
        "godot_variant *": ("godot_variant*",),
        "ge_node_accessor_func": ("delegate* unmanaged<IntPtr, void*, void>",),
        "godotsharp_class_creation_func": ("delegate* unmanaged<godot_bool, IntPtr>",),
    }
    if native in aliases:
        matched = managed in aliases[native]
    elif native == "godot_packed_array":
        matched = bool(re.fullmatch(r"godot_packed_\w+_array", managed))
    else:
        matched = native == managed or (native.startswith("godot_") and native[6:] == managed.lower())
    if not matched:
        raise ValueError(f"{name} return ABI mismatch: C++ {native} vs C# {managed}")


def check_native(cpp, cs):
    text = (ROOT / cpp).read_text()
    table = text.split("unmanaged_callbacks[]{")[1].split("};")[0]
    slots = re.findall(r"\(void \*\)(\w+)", table)
    signatures = re.findall(r"static (?:unsafe )?partial ([^;{}()]*?) (godot\w+)\(([^;{}]*)\);", cs.read_text())
    methods = [(name, args) for _, name, args in signatures]
    returns = {name: result.strip() for result, name, _ in signatures}
    native = []
    for name in slots:
        match = re.search(r"^\w[^;{}()]*?\b" + name + r"\(([^;{}]*)\)\s*\{", text, re.M)
        if not match:
            raise ValueError(f"Missing definition of {name}")
        check_return(name, match[0].split(name, 1)[0].strip(), returns.get(name, "<missing>"))
        if name == "godotsharp_initialize_marshaling_information":
            if match[1].count("uint64_t *") != 4 or dict(methods)[name].count("out ulong") != 4:
                raise ValueError("CowData offsets require four 64-bit outputs on both wasm32 and desktop")
        native.append((name, arity(match[1])))
    audit(cpp, native, [(name, arity(args)) for name, args in methods])


def check_managed():
    header = (ROOT / "mono_gd/gd_mono_cache.h").read_text()
    source = (CORE / "Bridge/ManagedCallbacks.cs").read_text()
    declarations = dict(re.findall(r"using Func(\w+) = [^(]+\(GD_CLR_STDCALL \*\)\(([^;]*)\);", header))
    slots = re.findall(r"^\s*Func(\w+) (\w+);", header, re.M)
    methods = re.findall(r"public delegate\* unmanaged<([^;]+)> (\w+);", source)
    audit("ManagedCallbacks", [(name, arity(declarations[t])) for t, name in slots],
          [(name, arity(args) - 1) for args, name in methods])
    bound = re.findall(r"^\s*(\w+) = &", source, re.M)
    if sorted(bound) != sorted(name for _, name in slots):
        raise ValueError("Incomplete ManagedCallbacks initializer")


if __name__ == "__main__":
    check_native("glue/runtime_interop.cpp", CORE / "NativeInterop/NativeFuncs.cs")
    check_native("editor/editor_internal_calls.cpp", ROOT / "editor/GodotTools/GodotTools/Internals/Internal.cs")
    check_managed()
