# GE 1.7.4 node access on Mono Web

2026-12-26 · engine 9f2055647e · SDK 4.8.0-ge.1.7.4 · [2,240 timing samples](ge-1.7.4-node.csv)

The generated methods resolve a typed C++ function pointer once per supported node accessor. The resolver uses the compatibility-checked MethodBind, verifies the owner, method name, argument count and value type, and returns null for unsupported methods. A cached pointer skips the generic MethodBind dispatch. The same C++ node methods still perform thread checks, transform propagation and notifications. The managed receiver and availability checks, GC.KeepAlive and the fallback remain.

The web fixture verifies 10 active Node2D accessors and 24 Node3D accessors. Node2D inherits the transform getters from CanvasItem. Node3D.GetGlobalTransformInterpolated still uses the standard binding. Both Release templates rejected the 240-slot GE 1.7.3 API against the new 241-slot native callback table.

## Results

| Template | Operation | GD ms | Generic C# ms | Direct C# ms | Time saved | Direct / GD time | Managed B |
|---|---|---:|---:|---:|---:|---:|---:|
| ST | Node2D | 1.6750 | 2.8750 | 2.3900 | 16.9% | 1.43× | 0 |
| ST | Node3D | 1.6800 | 2.7525 | 2.2200 | 19.3% | 1.32× | 0 |
| MT | Node2D | 1.6450 | 3.6015 | 3.2055 | 11.0% | 1.95× | 0 |
| MT | Node3D | 1.6155 | 3.3330 | 2.9705 | 10.9% | 1.84× | 0 |

Each measurement covers 20,000 writes and reads of a detached node's Position. Columns use medians of 40 measurements across four fresh headless Chrome sessions for each language, route and template on Windows x64 (i7-13700K). ST and MT are template configurations. Only one worker runs each loop. GD is measured alongside the direct route. The generic column uses the same 1.7.4 assembly with cached native accessors disabled. Both paths include the routing branch. Time saved is relative to the generic path. Managed B counts calling-thread managed allocations during the direct loop. It excludes native and browser memory.

The third generic session had higher Node3D timings in both modes. All four session medians favored the direct route for each node type and template. The result covers dispatch and argument passing together. It does not isolate virtual dispatch alone. Vector addition, GPU rendering and whole-game frame time are different workloads. Typed GDScript still completes the position loops faster. The raw data also contains the five control workloads from the [previous run](ge-1.7.3-dispatch.md).

## Reproduce

Build matching Release Mono templates and use the local SDK feed. Repeat the commands with --threads for the threaded pack and the matching template. Use distinct output paths. Run four sessions per variant, alternating the order of the direct and generic packs. Each session warms up twice and alternates the language order over ten measured pairs.

```sh
python misc/scripts/build_mono_frame.py "$EDITOR" 4.8.0-ge.1.7.4 direct.pck --benchmark --generic-node-pack generic.pck
python misc/scripts/check_mono_frame.py "$TEMPLATE" direct.pck 9f2055647e
python misc/scripts/check_mono_frame.py "$TEMPLATE" generic.pck 9f2055647e
```

The fixture changes only the project setting that selects System.AppContext switch Godot.UseGenericNodePtrcall before either node class initializes. NODE_ROUTE reports 10 and 24 for the direct pack and 0 and 0 for the generic pack. The check fails on a route mismatch, a bad checksum, or an unexpected result from the RID or disposed-receiver checks.
