# GE 1.7.3 generated API dispatch

2026-12-26 · ea0ae682f2 · [840 samples](ge-1.7.3-dispatch.csv) · [previous measurements](ge-web-vector-ab.md)

The generator now emits a direct call to NativeFuncs.godotsharp_method_bind_ptrcall for signatures containing only fixed-layout values, including enums, math structs and RID. It keeps the compatibility lookup, native MethodBind, receiver disposal checks, singleton null checks and GC.KeepAlive. Multi-argument calls use a fixed local pointer table. Shared stubs receive a validated receiver. The native thread checks and transform notifications remain in place.

The generated source audit counted 13,288 direct calls, 6,023 shared ptrcalls and 36 dynamic calls. These count generated call sites across the core and editor, including overloads. They do not measure call frequency. Shared code still handles ownership, conversion and variable arguments.

| Class | Direct / total |
|---|---:|
| Node | 65 / 127 |
| Node2D | 32 / 33 |
| Node3D | 64 / 71 |
| CanvasItem | 68 / 113 |
| Control | 125 / 198 |
| Camera3D | 42 / 49 |
| RenderingServer | 460 / 568 |
| PhysicsServer2D | 105 / 120 |
| PhysicsServer3D | 159 / 177 |

## Mono Web Release

| Template | Operation | GD ms | C# ms | Earlier C# ms | C# time reduction | Managed B |
|---|---|---:|---:|---:|---:|---:|
| ST | Node2D position | 1.6050 | 2.9650 | 3.2700 | 9.3% | 0 |
| ST | Node3D position | 1.5975 | 2.7500 | 3.0625 | 10.2% | 0 |
| ST | Vector2 add | 3.7400 | 4.9800 | 4.9350 | -0.9% | 0 |
| ST | Vector3 add | 3.0425 | 7.2275 | 6.9900 | -3.4% | 0 |
| ST | Integer sum | 8.5475 | 3.9450 | 3.7375 | -5.6% | 0 |
| ST | New int array | 2.5825 | 1.3300 | 1.2575 | -5.8% | 400016 |
| ST | Reuse int array | 2.6150 | 1.2300 | 1.1975 | -2.7% | 0 |
| MT | Node2D position | 1.6430 | 3.6420 | 4.0195 | 9.4% | 0 |
| MT | Node3D position | 1.6780 | 3.3595 | 3.7550 | 10.5% | 0 |
| MT | Vector2 add | 3.4725 | 5.4310 | 5.4635 | 0.6% | 0 |
| MT | Vector3 add | 2.1695 | 7.4405 | 7.3920 | -0.7% | 0 |
| MT | Integer sum | 7.5425 | 4.0330 | 4.0395 | 0.2% | 0 |
| MT | New int array | 2.5350 | 1.6995 | 1.6975 | -0.1% | 400016 |
| MT | Reuse int array | 2.5050 | 1.6200 | 1.6095 | -0.7% | 0 |

The current columns use matching 1.7.3 packages and templates. Earlier C# refers to the managed candidate in the previous report on 1.7.0 templates. These are separate runs. Negative reductions mean longer times. Runtime variation and changes in both build and test environment prevent attributing the full difference to dispatch. GD remains faster on node access and vector addition.

For each thread configuration, three fresh headless Chrome sessions ran two warmup pairs and ten timed pairs per case. Each cell is the median of 30 measurements. Both templates run these loops on one worker. Node cases set and read a detached node position 20,000 times. Vector cases add 200,000 times, integer sums process 500,000 values, and arrays hold 100,000 int32 values. Managed B is the median calling-thread allocation during the C# loop. It excludes the browser and native engine. No GPU or game FPS conclusion follows.

## Verification

Run the [Web fixture](ge-1.7-web.md#reproduction) with SDK 4.8.0-ge.1.7.3, commit ea0ae682f2 and the matching thread mode. The two Release templates passed six browser sessions, including RID creation, transform, visibility and release, enum and signed priority round trips, disposed node rejection, and all expected checksums. Both rejected a 1.7.2 pack. Windows x64 editor probes validated 16,773 signatures. The source audit covered 1,169 files and 1,012 shared stubs.

```sh
python misc/scripts/audit_dotnet_bindings.py
python misc/scripts/check_native_bindings.py "$EDITOR" --correctness-only
```
