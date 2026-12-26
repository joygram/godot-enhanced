# Shared engine dispatch review for GE 1.7.0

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

## Native frame lifecycle and Mono matrix checks

The review found that SceneTree dropped detached process group pointers during compaction. Its destructor could only free the groups still present. ProcessGroup now uses the existing page allocator and shared call queue allocator. Retirement clears queued references outside the allocator lock before reclaiming a group. Idle and physics dispatch check current membership. A queued deletion is removed before user destructors run. Cancelling deletion permits a new request.

Frame callbacks now belong to the next render submission after registration. The renderer hands the submission ID back to the main queue, detaches its callbacks under a lock and invokes them without the lock. A callback that registers itself cannot run again from the same batch. A prior frame's delayed post-draw notification may still arrive after a material change. The pixel check waits for the requested submission. The rendering worker returns the device to the main thread before display teardown.

The viewport retains timestamp keys while capture is enabled and removes them at disable or RID destruction. The renderer publishes profile data and its frame ID under one lock. Timestamp subtraction guards against reversed pairs. Canvas parent lookup, canvas updates, window blit aggregation and visibility mask reads avoid repeated hash lookups.

Run correctness checks from the GE root.

```powershell
python misc/scripts/check_native_frame.py bin/godot.windows.editor.x86_64.console.exe
python misc/scripts/check_mono_matrix.py
```

The first check uses a native-only GE build. Vulkan safe and separate modes cover callback ordering and re-registration, release of 130 retired groups' queued payloads, cancellation and repeated deletion, process group migration, shortcut removal and disable, viewport destruction and 2D/3D pixel output. The separate mode is experimental. The second check runs the managed math assembly under .NET 11 Mono browser-wasm in Node. It checks SIMD matrix results and standalone span fallbacks without an initialized engine. It cannot verify the native WASM callback table or renderer. These are correctness checks only.

### Integrated Mono Web frame check

A pack containing C# resources but missing the export feature `dotnet` previously reached the uninitialized `ScriptManagerBridge_AddScriptBridge` pointer. The browser reported a null function in `CSharpScript::reload`. Engine commit `999c30761d` returns `ERR_UNCONFIGURED` before clearing the reload flag. The script cannot run until the runtime is available. The negative test expects a diagnostic and no managed execution.

Use the local GE SDK package feed, the matching Release API in `bin/GodotSharp/Api/Release`, .NET 11 WASM tools, a native GE editor, Python Playwright and installed Chrome. The fixture builds an ExportRelease game for both debug and release **engine** templates. It packages the API selected by the SDK without replacing the DLL, bypasses editor export and uses a fresh browser profile. It does not check SDK distribution, editor export or cache upgrades.

```powershell
$editor = "bin/godot.windows.editor.x86_64.console.exe"
$sdk = "4.8.0-ge.1.7.0"
python misc/scripts/build_mono_frame.py $editor $sdk bin/st.pck
python misc/scripts/build_mono_frame.py $editor $sdk bin/mt.pck --threads
python misc/scripts/build_mono_frame.py $editor $sdk bin/no-runtime.pck --missing-feature
# Set $template to the matching Mono template ZIP and $sha to its embedded engine revision.
python misc/scripts/check_mono_frame.py $template bin/st.pck $sha
# For threaded templates use bin/mt.pck in the previous command.
python misc/scripts/check_mono_frame.py $template bin/no-runtime.pck $sha --missing-feature
python misc/scripts/check_mono_frame.py $template bin/st.pck $sha --wrong-binding
# Use a real earlier GE pack and API as negative controls.
python misc/scripts/check_mono_frame.py $template $oldPack $sha --stale-api
python misc/scripts/check_ge_sdk_version.py $oldApiDll
```

The scene checks the Mono runtime, matrix transforms, native Vector3 dot product, one-shot signal removal, three distinct draw callbacks, queued node disposal and red canvas readback at (16, 16). A 3D box must render red on the first submitted frame and blue on both subsequent frames after the callback changes the shader uniform. The negative pack deliberately omits the feature, so the engine never loads its assemblies. WebGL in headless Chrome is a correctness check. Hardware GPU performance, sustained memory use and production gameplay are outside this fixture.

2026-12-26 at engine revision `999c30761d`, DeukBuilder verified all four Mono templates. Single-thread debug, single-thread release, multithread debug and multithread release each passed both browser cases (8/8). Each valid pack printed `MONO_NATIVE_MATRIX_OK` and `MONO_WEB_FRAME_OK`. Each missing-feature pack reported the initialization failure and completed scene loading without executing managed code.

2026-12-26 rerun using the 239-slot NativeFuncs table and corrected managed return type with native templates bfcdfdf29a passed 8/8. DeukBuilder verified four Mono templates. Each normal pack logged MONO_COLLECTIONS_OK, MONO_MATH_BATCH_OK, MONO_INTEROP_OK, MONO_DISPATCH_OK, MONO_NATIVE_MATRIX_OK and MONO_WEB_FRAME_OK. Each missing-feature pack completed scene loading after the expected diagnostic. See [binding compatibility](dotnet-binding-audit.md#native-math-writes-and-mono-dispatch).

2026-12-26 GE 1.7.0 at 99166b6103 passed 16/16 browser checks on the 240-slot bridge. Each Mono thread mode and template configuration accepted a matching pack and rejected a missing feature, a real 239-slot 1.6 assembly and a simulated same-size binding mismatch. The SDK also rejected a renamed old DLL. [Web timing and allocation measurements](ge-1.7-web.md).
