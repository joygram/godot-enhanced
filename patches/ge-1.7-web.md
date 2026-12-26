# GE 1.7.0 Web Mono and typed GDScript

2026-12-26 · engine 99166b6103 · SDK 4.8.0-ge.1.7.0 · .NET 11 browser-wasm Mono · Windows x64 i7-13700K · headless Chrome with SwiftShader · [800 samples](ge-1.7-web.csv)

| Workload | Single GD / C# (ms) | C# throughput vs GD | Threaded GD / C# (ms) | C# throughput vs GD |
|---|---:|---:|---:|---:|
| Integer sum · 500k | 6.303 / 3.728 | 1.69× | 6.091 / 4.027 | 1.51× |
| Vector2 addition · 200k | 3.310 / 7.568 | 0.44× | 3.380 / 8.280 | 0.41× |
| Node2D position write + read · 20k | 1.510 / 3.745 | 0.40× | 1.648 / 4.572 | 0.36× |
| Allocate, fill and sum · 100k int32 | 2.530 / 1.250 | 2.02× | 2.493 / 1.643 | 1.52× |
| Reuse, fill and sum · 100k int32 | 2.493 / 1.175 | 2.12× | 2.464 / 1.586 | 1.55× |

## Throughput and memory

Rates are millions of workload iterations per second from Release medians. One array iteration includes one write and one read in separate loops. Each position iteration sets and reads a detached Node2D. Array results use PackedInt32Array and int[].

| Case ID | Single GD / C# | Threaded GD / C# | GD engine delta B (Debug) | C# allocated B (Release) |
|---|---:|---:|---:|---:|
| 0 Integer | 79.33 / 134.14 | 82.10 / 124.18 | 0 | 0 |
| 1 Vector2 | 60.42 / 26.43 | 59.18 / 24.15 | 0 | 0 |
| 2 Position | 13.25 / 5.34 | 12.14 / 4.37 | 0 | 0 |
| 3 New | 39.53 / 80.00 | 40.11 / 60.88 | 400024 | 400016 |
| 4 Reused | 40.12 / 85.11 | 40.59 / 63.05 | 0 | 0 |

Both template modes gave the same median memory counters. GD measures net engine memory change while the array is live using OS.get_static_memory_usage in Debug. Release returned zero even with a new array, so those cells are blank in the CSV. C# measures cumulative managed bytes on the calling thread via GC.GetAllocatedBytesForCurrentThread. These counters have different scopes. The eight-byte difference cannot establish a memory winner. Zero net change can hide temporary allocations. Browser RSS, startup, GC pauses and frame rates remain unmeasured.

## Reproduction

Build the local SDK and [Mono frame fixture](engine-dispatch-review.md) with the matching GE packages in the NuGet feed. Use a fresh browser per invocation.

```sh
python misc/scripts/build_mono_frame.py "$EDITOR" 4.8.0-ge.1.7.0 single.pck --benchmark
python misc/scripts/build_mono_frame.py "$EDITOR" 4.8.0-ge.1.7.0 threaded.pck --benchmark --threads
python misc/scripts/check_mono_frame.py "$TEMPLATE" single.pck 99166b6103
```

Pair each pack with the corresponding template. Run three Release sessions and one Debug session per mode. Each case warms up twice, then alternates language order for ten pairs per session. The harness checks matching sums and Mono runtime identity. Use the median of 30 Release times in microseconds per language and case, then divide GD time by C# time. Debug memory uses ten samples. Both scripts share a running engine. Timing excludes the call into the GD test and result packaging. Neither loop dispatches worker jobs. The threaded template enables threads without parallelizing this workload. Differences include language implementation and runtime costs. This test cannot isolate a specific cause for slower vector or node access.
