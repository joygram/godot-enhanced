# Shared engine dispatch review for GE 1.6

## Scope and references

The 2026-12-26 scan covered 4,332 tracked source files in the extensions listed in [the scanner](../misc/scripts/audit_engine_paths.py). It excludes directories named thirdparty, Generated or tests and filenames containing .gen. It includes agent probes. Manual review covered the paths below, including the GD VM, Mono glue, SceneTree, Object, Dictionary, glTF importer and RD material setup. This is a pattern inventory with selected manual review. It cannot establish that all engine code is defect-free.

[UnityEvent.PrepareInvoke](https://github.com/Unity-Technologies/UnityCsReference/blob/master/Runtime/Export/UnityEvent/UnityEvent.cs) separates listener preparation from invocation. GE needs per-emission isolation because callbacks can remove nodes and synchronously emit again. SceneTree already uses a copy-on-write snapshot in its process loop. We applied the same read access to group and input dispatch. Signal argument storage stays local to each emission.

[Unity GameObject bindings](https://github.com/Unity-Technologies/UnityCsReference/blob/master/Runtime/Export/Scripting/GameObject.bindings.cs) expose native collection operations through managed entry points. [Godot's collection guidance](https://docs.godotengine.org/en/stable/tutorials/scripting/c_sharp/c_sharp_collections.html) explains the per-operation marshaling cost. We traced GE's two object filters through the native ABI and tested their output directly. The Unity reference covers the published managed side only.

## Changes and evidence

- Group call, notification, property setting and input delivery retain a shared read snapshot until a real mutation. Group lookup reads the sorted vector without requesting write access. Sorting still takes a writable view.
- Signal snapshots above five listeners allocate one block for callbacks and flags. Ordinary emissions skip the one-shot disconnect pass. Appending the sender uses eight inline argument pointers with dynamic overflow and reuses identical layouts within one emission. Nested calls restore the prior emission state.
- Native C# object filters previously indexed the Array pointer itself when appending matches. Both now validate object identity and append the matching Variant. No direct managed production caller was found. The desktop probe invokes both internal methods, covering nil, integer, deleted node, native reference and managed script instance.
- C# dictionary set and try-add use Dictionary::set for typed validation. Read-only native indexing reuses a successful lookup. GDScript dictionary iteration checks the first key returned by next directly. Existing Variant assignment already specializes scalar copies.
- RD material setup sizes the uniform vector once and fills entries in place. The upload and texture cache use read views. glTF index validation reads the index buffer after any required winding change.
- After the changes the scan found zero matching const write views or writable buffer uploads. The remaining snapshot hit writes a D3D12 blob via memcpy. Six rendering sync hits include declarations, definitions and queue synchronization. The 49 managed matches include probes, generators, cached RPC and closure discovery and debugger enumeration. Counts are review leads. The scanner enforces narrow regression guards separately.

## Reproduce

Use a built Mono editor and matching local packages as in the [binding audit](dotnet-binding-audit.md).

```powershell
python misc/scripts/audit_engine_paths.py
python misc/scripts/check_native_bindings.py bin/godot.windows.editor.x86_64.mono.console.exe --correctness-only --vulkan
```

The scanner writes bin/interop-audit/engine-paths.tsv. Omit --vulkan on headless hosts to skip the material probe.

Windows x86-64 Mono editor passed unload, 16,773 signature checks, value marshaling and object filtering. GD passed synchronous deletion, reverse group calls, notifications, property updates, nested one-shot signals, inline and overflow arguments, deferred delivery and dictionary iteration. Vulkan Forward+ on RTX 4080 passed canvas red/green/blue pixel checks and spatial red/blue checks on a glTF round-trip mesh with 36 indices. These checks do not cover web templates, other graphics drivers, input event delivery or release packaging. No throughput claim follows from these tests.
