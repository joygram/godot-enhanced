# GE 1.6.0 candidate C# binding checks

[Shared engine dispatch review and Vulkan correctness checks](engine-dispatch-review.md)

After generating both glue projects and building the editor and local packages in bin/nuget, run from the repository root:

    python misc/scripts/audit_dotnet_bindings.py --compare c40d2ee218 --run bin/godot.windows.editor.x86_64.mono.console.exe

The static pass checks callback order and arity in both directions, generated method links, dispatch and known allocation regressions. bin/interop-audit/patterns.tsv includes candidates in tooling and tests. Its line-based matches can miss multiline expressions and include comments or strings. The context column is an approximate declaration. bindings.tsv maps call sites to shared stubs. The runtime pass checks ClassDB signatures and exercises representative values, lifetime, collection and call paths. Signature lookup alone does not execute each API.

## GE language comparison

Use two GE .NET editor paths with matching local NuGet packages in each editor's sibling nuget directory.

    python misc/scripts/compare_ge_bindings.py <previous-editor> <current-editor>

[Windows samples](ge-binding-comparison.csv) cover GE 4.8.0-1.5.0 and the GE 4.8.0-1.6.0 candidate. The candidate editor was compiled before the native source commit 50d490e562, so its banner retains the parent hash d0cb2e67d. The C# API includes the subsequent SearchValues fast path. Each test ran headless in four fresh processes per version and language, alternating version order. Each process contributed three timed passes after warm-up. Times are medians in ms. C# callers used .NET 11 with Optimize enabled. Both editors used their own generated bindings. This is a Windows editor comparison. Browser and shipping build performance requires separate measurements.

| Work per sample | GE 1.5 GD | GE 1.5 C# | GE 1.6 GD | GE 1.6 C# | C# managed bytes, old → new |
| --- | ---: | ---: | ---: | ---: | ---: |
| 50 traversals of 1,024 typed dictionary entries | 2.7425 | 101.4535 | 2.6530 | 2.6675 | 2,000 → 0 |
| 500 concatenations of two 1,024-element arrays | 4.1290 | 35.9985 | 4.1855 | 4.1780 | 60,000 → 28,000 |
| 50 traversals of 1,024 typed array elements | 0.7025 | 2.2425 | 0.7740 | 1.0065 | 2,000 → 0 |
| 100 batches of 300 position writes and calls, with 19 dictionary scans per batch | 7.1310 | 10.7440 | 7.3735 | 7.3090 | 76,000 → 0 |

Dictionary and array traversal check the same sums. The mixed test reads each position through a native Callable and sums 32 values every 16 steps. In the initial run the two languages finished within 1% of one another on three tests. Before the follow-up below, typed array traversal took C# 30% longer. Allocation counters cover the calling managed thread only. Owned packed int array conversions still allocated 41.2 MB per 10,000 conversions. A separate unoptimized C# debug probe took 26.172 ms for the mixed case. Do not apply optimized results to ordinary debug sessions.

On the separate C# combat fixture, 240 frames per version at the highest workload gave median work of 0.4051 → 0.3856 ms and managed bytes of 490,152 → 489,392 per frame. Median frame intervals stayed near 6.90 ms. The 95th percentile interval rose from 6.95 to 11.23 ms, so these samples do not establish smoother frame pacing. There is no GDScript port of this fixture in the comparison.

### Typed array follow-up on Windows

[Repeated comparison](ge-array-recheck.csv) with the same workloads and an additional resize and mutation check. Medians in ms for 50 passes over 1,024 integers were 0.7300 (GE 1.5 GD), 1.8755 (GE 1.5 C#), 0.7775 (GE 1.6 GD) and 0.3680 (GE 1.6 C#). All 12 current C# traversal samples allocated zero managed bytes on the calling thread.

The typed indexer checks the live vector size and reads the native slot by reference without retaining a pointer across iterations. The indexer and MoveNext request optimized JIT compilation. A separate integer specialization measured 0.357 ms and was dropped to keep the generic conversion rules. The GD iteration opcode and native array implementation were unchanged between these builds. The reason for the GD timing difference remains unconfirmed. The browser and combat results below predate this follow-up.

### Windows frame logs and packed buffers

[Frame data](ge-combat-frames.csv) from eight optimized C# headless runs (four per GE version, alternating order). The harness read the running engine settings without changing them. Each tier has 60 sampled frames per process after warm-up. Tier 0 runs ten battles, tier 1 adds 300 position updates, tier 2 adds a Callable read after each write, and tier 3 also traverses a dictionary every 16 steps. The fixture checks 300 steps and ten wins. Work covers the batch. Interval extends to the next ProcessFrame signal and includes scheduling. P95 is nearest rank. The GC column counts samples with a generation-zero collection between batch start and the next signal among the longest intervals.

| GE | Logged settings | Tier | Frames | Work median / P95 ms | Interval median / P95 ms | B/frame median | GC overlap in slowest 5% |
|---|---|---:|---:|---:|---:|---:|---:|
| 1.5.0.635eda5ff | sleep_usec=6900 max_fps=0 low_power=False | 0 | 240 | 0.2770 / 1.3555 | 6.8998 / 6.9239 | 489392 | 0/12 |
| 1.5.0.635eda5ff | sleep_usec=6900 max_fps=0 low_power=False | 1 | 240 | 0.2775 / 1.4009 | 6.8998 / 6.9186 | 489392 | 1/12 |
| 1.5.0.635eda5ff | sleep_usec=6900 max_fps=0 low_power=False | 2 | 240 | 0.3510 / 1.3536 | 6.8992 / 6.9304 | 489392 | 0/12 |
| 1.5.0.635eda5ff | sleep_usec=6900 max_fps=0 low_power=False | 3 | 240 | 0.3751 / 1.6627 | 6.9000 / 6.9226 | 490152 | 0/12 |
| 1.6.0.d0cb2e67d | sleep_usec=6900 max_fps=0 low_power=False | 0 | 240 | 0.2787 / 1.4118 | 6.8985 / 6.9441 | 489392 | 0/12 |
| 1.6.0.d0cb2e67d | sleep_usec=6900 max_fps=0 low_power=False | 1 | 240 | 0.3114 / 1.4224 | 6.9002 / 12.6098 | 489392 | 1/12 |
| 1.6.0.d0cb2e67d | sleep_usec=6900 max_fps=0 low_power=False | 2 | 240 | 0.3427 / 1.2351 | 6.8998 / 7.8614 | 489392 | 1/12 |
| 1.6.0.d0cb2e67d | sleep_usec=6900 max_fps=0 low_power=False | 3 | 240 | 0.3556 / 1.5087 | 6.8997 / 6.9258 | 489392 | 1/12 |

The earlier tier 3 interval spike did not recur at that tier. All 12 longest intervals at each of tiers 1 and 2 came from the same GE 1.6 process. Their median work times were 0.3952 and 0.3432 ms respectively. Tier 1 also had a 20.1874 ms work outlier. Frame pacing remains unresolved. Tier 0 already allocates 489,392 bytes per batch at the median on both versions. Tier 3 adds no median allocation on GE 1.6. This comparison cannot attribute the baseline allocations to specific constructors.

Use the following commands to preserve raw samples and append the generated table to this history after each comparison. Supply complete engine logs with FRAME rows containing tier, work ms, interval ms, bytes and optional Gen0 delta. SETTINGS rows are metadata only.

    python misc/scripts/summarize_ge_frames.py --csv frames.csv <run1.log> <run2.log>
    python misc/scripts/compare_ge_bindings.py <previous-editor> <current-editor> --candidate-api --out bindings.csv

[Packed array measurements](ge-packed-check.csv) cover 12 samples of 10,000 operations each on 1,024 integers in the candidate. AsInt32Array produced a new owned array in 2.194 ms and allocated 41,200,000 bytes per sample. CopyPackedArrayTo(buffer.AsSpan()) used a reusable destination in 0.702 ms with zero measured managed allocation. ReadPackedArray inspected a borrowed view in 0.413 ms with zero measured allocation. Reuse requires callers to opt in. These operations are separate from the combat workload.

The GE GDScript VM uses Dictionary::next to advance by key. The C# mutable enumerator captures initial keys and reads live values, preserving deletion and update behavior. Replacing this with a raw iterator across calls would need mutation handling. The packed copy reuses the existing native packed-array owner and span reader.

### Native frame scheduling and allocation attribution

[Instrumented Windows waits](ge-frame-waits.csv) link each sampled ProcessFrame to the following native frame counter. The loop increments that counter before add_frame_delay. The independent timestamps bracket batch work, the rest of the loop before waiting, the requested wait, the return from the OS, spinning and the next signal. GC pause deltas may overlap those spans. No frame interval was supplied by the test.

With the original scheduler, run 2 frame 385 took 11,278 µs. Work took 363 µs, pre-wait 66 µs, a requested 5,000 µs sleep took 10,731 µs, and the next signal took 118 µs. GC pause was zero. A high-resolution waitable timer experiment (after in the waits CSV) still recorded a 22,258 µs interval with a 16,307 µs wait overrun. That implementation was discarded. These logs identify the delay boundary but cannot distinguish OS scheduling from other causes inside the wait.

GE now uses observed wake error to reserve at most one extra timer quantum on Windows, decaying the extra margin each frame. Normal desktop and low-power paths retain their own waiting strategies. Shared scheduling drops stale deadlines after a full missed interval. Event wake-up calculations convert the fixed millisecond delay to microseconds before combining it with the dynamic period on Windows and macOS. The unit bug is independent of the headless measurements.

[Adaptive pacing check](ge-frame-pacing.csv) compares four alternating Windows runs per build on the same C# project. Across 960 samples per build, interval P95 was 6.9475 → 6.9378 ms and P99 was 14.4069 → 13.6726 ms. The shortest interval was 0.325 → 0.509 ms. Tier 2 P95 increased from 6.9416 to 10.9816 ms. Scheduling jitter remains possible. These samples cover the initial adaptive patch before extracting the shared helper and adding margin decay on frames without a sleep.

[Allocation breakdown](ge-battle-allocations.csv) uses calling-thread allocation deltas around each batch stage. In the highest tier, median bytes were 1,984 for game construction, 69,168 for ten BuildBattle calls, 158,560 for wave and command logic, 259,680 for Step and zero for the position, Callable and dictionary block. These game costs are included in the 489,392-byte batch total. They are separate from the native wait issue.

## Mono Web recheck after frame and signal changes

Native and managed code from f7c920ba1e. [All 2,880 frames](ge-mono-web-recheck.csv) include 60 samples per load and four loads per launch. Three fresh Chromium 159.0.8154.6 launches per template with SwiftShader passed the expected shared memory mode, SQLite restore, paired signal waits (one returned the child node, the other an empty array) and six batches of 500 victories in 15,000 steps each. Each template passed its file digest and embedded native commit checks. The test used local exports without public release uploads.

| Template | Mixed work ms | Frame interval ms | Managed B/frame | Final Wasm MiB | Peak renderer RSS MiB |
|---|---:|---:|---:|---:|---:|
| MT Release | 9.170 | 16.873 | 431816 | 191.188 | 593.348 |
| ST Release | 8.860 | 16.703 | 431816 | 189.625 | 460.609 |
| MT Debug | 25.427 | 33.352 | 449848 | 191.750 | 683.500 |
| ST Debug | 22.558 | 29.608 | 449848 | 191.750 | 566.938 |

Values are medians of per-launch medians for the mixed tier. Final linear memory and peak renderer RSS are per-launch measurements. Relative to the earlier run below, MT Debug work rose from 22.997 to 25.427 ms and ST Release final linear memory rose from 158 to 189.625 MiB. These separate runs cannot establish causality. The browser fixture measures combat and bindings. The GPU matrix used Windows desktop drivers.

## Mono web validation after the binding changes

Native GE 50d490e562 with the updated managed package. Chromium 159.0.8154.6 ran three times per configuration with SwiftShader and cross-origin isolation. All 12 runs passed SQLite restore, shared memory mode and six 500-battle batches each. Four loads of 60 measured frames per run yielded 2,880 frames. The mixed load below uses medians across runs, with frame metrics reduced to a median within each run. Linear memory and renderer RSS measure different scopes.

| Mono | Work ms | Frame interval ms | Managed B/frame | Final Wasm MiB | Peak renderer RSS MiB |
|---|---:|---:|---:|---:|---:|
| MT Release | 9.258 | 16.820 | 431816 | 191.188 | 552.723 |
| ST Release | 8.782 | 16.535 | 431816 | 158.000 | 456.312 |
| MT Debug | 22.997 | 29.965 | 449848 | 191.750 | 653.871 |
| ST Debug | 22.375 | 29.335 | 449848 | 191.750 | 567.449 |

## Current GE desktop verification

The development editor was built on 996da4da7 with the changes in this revision. [Rendering comparison](ge-render-comparison.md) covers 9,600 timed frames in 160 combinations. Both Godot Enhanced versions used their own compiled C# API. The desktop checks below are separate from the [final Mono Web recheck](#mono-web-recheck-after-frame-and-signal-changes).

### Native API coverage

The reverse check dumps the running GE extension API, compares nonvirtual method names and hashes to the generated local core and editor bindings, then checks virtual and signal names. Of 16,479 nonvirtual methods, 16,475 have exact lookups. Object.to_string uses GodotObject.ToString and godotsharp_object_to_string. Three nonvirtual pointer APIs are intentionally unsupported by the generator (two OpenXR functions and GDExtensionManager.load_extension_from_function). Of 1,449 virtual methods, 1,390 have generated names and 59 use pointer signatures. All 539 signal names were found. [Exceptions](ge-api-exceptions.csv) list the unsupported entries and manual mapping. Names alone cannot verify virtual argument conversions.

Exact matches include 542 RenderingServer, 136 RenderingDevice, 130 Viewport, 12 SubViewport, 290 DisplayServer, 93 CanvasItem and 12 VisualInstance3D methods. The opposite direction checks 16,773 generated lookups including compatibility hashes against ClassDB. The GPU probe pairs pre/post-draw signals, reads alternating colors from the root viewport and verifies disconnect. It exercises a subset of the API.

### Processing and signal lifecycle

[Node samples](ge-node-loop.csv) cover 2,048 C# nodes in each GE version with 16 samples per loop in each of four fresh processes. The interval starts in the first node callback and ends in the last. It excludes most of the rest of the frame. Idle medians were 0.13465 → 0.08240 ms and physics medians were 0.19795 → 0.08690 ms. Both versions measured zero managed bytes in those windows. Version comparisons include all intervening changes.

The native scene traversal checks removals again after internal notifications before dereferencing the node for public processing. Regression tests cover node removal and replacement in both loops, disabled processing, nested one-shot emission and collection of an abandoned awaiter after sender destruction. On reload the handle table clears pending awaiter targets without freeing the native token prematurely. The editor probe arms a wait on the old revision, reloads, fires the signal, then arms and fires a new wait. Only the new continuation ran and the exported value remained 73.

[Signal allocation samples](ge-signal-waits.csv) separate registration from completion. With 512 simultaneous waiters on an integer signal, both modes allocated 20,480 managed bytes during registration. Completion allocated 32,768 bytes with ToSignal and zero with ToSignalWithoutArgs. Use the latter when the caller only needs a notification. It returns an empty result. Sender destruction releases the connection without resuming the abandoned wait.

    python misc/scripts/check_ge_api_coverage.py CURRENT
    python misc/scripts/compare_ge_frames.py PREVIOUS CURRENT
    python misc/scripts/check_ge_signal_reload.py CURRENT

### Latest headless combat recheck

[1,920 frame samples](ge-final-frames.csv) use the final managed API and native scene changes before the optional trace was added. The same optimized combat fixture ran in alternating order with the logged project settings. Median tier 3 work went from 0.3836 to 0.3459 ms, work P95 from 1.5582 to 1.2528 ms and interval P95 from 6.9337 to 6.9236 ms. Tier 2 interval P95 was 6.9228 versus 6.9271 ms. The earlier tier 2 spike did not recur at P95. One candidate interval reached 19.9479 ms with 0.314 ms of batch work and no observed Gen0 collection. That specific interval cannot be attributed to a single cause from the batch log.

On Windows set GE_FRAME_WAIT_TRACE=1 before startup to log missed dynamic wait deadlines. GE_FRAME_WAIT fields are the process frame counter at wait entry, entry time, target deadline, requested sleep duration, wake time and finish time. Times are microseconds. Match a ProcessFrame sample to the next native counter because the engine increments it before waiting. [Separate diagnostic run](ge-wait-diagnostics.csv) lists misses joined to timed batches, excluding warm-up. Run 0, frame 555 spent 0.427 ms in the batch. A requested 5 ms sleep took 10.126 ms. The trace is off by default because printing may affect subsequent frames. These Windows headless results and the VSync display measurements cover different paths.

## Frame callbacks and signal fan-out

[Callback samples](ge-callbacks.csv) compare Windows GE 1.6 development builds with their matching managed APIs, before and after the callback work. Four processes per build ran three passes each after warm-up, alternating order. The comparison includes scheduling changes between builds. Timings measure synchronous operations inside a frame.

| Work | Earlier median ms | Updated median ms | Calling-thread bytes |
|---|---:|---:|---:|
| 10,000 integer signal emissions paired with 10,000 managed calls | 3.6910 | 3.2523 | 1,280,000 → 0 |
| Connect and complete 512 waits on one signal | 1.40905 | 0.26955 | Unmeasured |

The params span overloads avoid temporary arrays on recompilation with a supporting C# compiler. Existing array signatures remain available. Awaiter hashing uses the handle identity used by equality. Event callables retain an ObjectID and resolve it at dispatch. Delegate hash and arity caches reset on handle release. Script registration caches process and physics trampolines. The regression probe exercises real callbacks, disabling processing, disconnect, fan-out and result values. Hot reload preserved 73 across revisions and returned 75 from the updated method. One-shot waits still own their result arrays.

## Binding integration

The Windows checks resolved 16,773 signatures and passed the value, lifetime, scheduler and callback probes. All 43 generator tests passed. A throwing constructor followed by successful recreation recovered four times. An editor assembly reload changed a live script's revision from 1 to 2 and retained its exported value of 73.

The current source adds slot 232 for refilling a private dictionary snapshot. The managed metadata callback now borrows initialized C++ containers. Rebuild the engine, export templates, generated glue, managed libraries and consuming projects together. The earlier Windows and browser measurements do not establish performance for this revision.

| Engine reference | GE use | Invariant to verify |
| --- | --- | --- |
| GDScript instance list | Intrusive SelfList for native C# script instances | Constructor failure and replacement unlink exactly once |
| WorkerThreadPool binding storage | PagedAllocator with 256-entry HashMap pages | Object bindings retain their addresses across growth and reuse |
| StringName identity | Borrowed dispatch keys and retained wrapper constructor names | Clear keys before unloading their owners |
| Variant move assignment | Transfer property return values | No extra reference retained on either side |
| LocalVector | Connected event signals | Disconnect every live connection before reuse |

The callable pools hold at most 256 raw slots per native type. Release runs the destructor before returning storage. Shutdown disables retention and frees idle slots. Dictionary traversal retains up to 1,024 cleared Variant slots per thread. Mutable enumeration still reads current values. CopyTo and frozen traversal use pairs.

The managed signal awaiter now reports failed connections immediately and rejects a second outstanding continuation. Pending synchronous sends receive ObjectDisposedException on shutdown. SplitFloats rejects an empty separator instead of looping without advancing.

## Integrated Windows check

GE 1.6 candidate after the native dispatch and registry changes. Windows x64, .NET 11, headless editor. Both C# callers used an optimized Debug project. Four alternating processes per version ran three samples each. The table reports medians, with managed bytes on the calling thread. Native allocation and other threads are outside these counters.

| Work per sample | GE 1.5 ms | GE 1.6 ms | GE 1.5 bytes | GE 1.6 bytes |
|---|---:|---:|---:|---:|
| Typed dictionary, 50 × 1,024 entries | 99.379 | 2.529 | 2,000 | 0 |
| Untyped dictionary, 50 × 1,024 entries | 104.582 | 10.175 | 5,600 | 0 |
| Array concatenation, 500 pairs | 35.789 | 4.034 | 60,000 | 28,000 |
| Managed callback, 10,000 calls | 2.634 | 0.539 | 0 | 0 |
| Object.Call, 12 arguments × 10,000 | 1.838 | 1.698 | 4,400,000 | 0 |
| Script construction, 1,000 instances | 1.577 | 1.143 | 408,000 | 96,000 |
| Owned packed int array, 10,000 copies | 1.757 | 1.799 | 41,200,000 | 41,200,000 |
| Borrowed packed int view, 10,000 reads | — | 0.410 | — | 0 |

In a separate unoptimized Debug probe with 96 additional exports, typed dictionary iteration took 6.712 ms versus 2.699 ms in GDScript. Array concatenation took 3.913 ms versus 4.386 ms in GDScript. The optimized C# results above use a different caller configuration. For read-only access to a packed array use `Variant.ReadPackedArray` within its callback. An owned array still requires a copy. Use `CopyTo(Span<KeyValuePair<TKey, TValue>>)` for a point-in-time dictionary snapshot. Mutable foreach preserves updates and skips deleted keys.

The desktop battle fixture used ten battles and 300 simulation steps per frame with SQLite initialization excluded. Each tier had 240 sampled frames per version across four runs, with 90 warmup frames per process. Each row adds the indicated operation to the preceding row.

| Tier | Work ms 1.5 → 1.6 | Interval ms 1.5 → 1.6 | Managed bytes/frame 1.5 → 1.6 |
|---|---:|---:|---:|
| Simulation | 0.3872 → 0.3590 | 6.8998 → 6.8999 | 496,352 → 496,352 |
| Write Node2D.Position | 0.3820 → 0.3785 | 6.9004 → 6.8998 | 496,352 → 496,352 |
| Call get_position | 0.4525 → 0.4372 | 6.9005 → 6.9006 | 496,352 → 496,352 |
| Iterate 32 entries every 16 steps | 0.5484 → 0.5197 | 6.9006 → 6.8994 | 497,112 → 496,352 |

The last tier had an identical p95 frame interval of 6.9205 ms. These runs show no material frame-rate change. They do not cover browser execution, rendering, or full game memory use.

Rebuild C# consumers of the concrete array and dictionary enumerators. The Windows measurements below used 231 runtime slots at d0cb2e67dc. Keep the editor, managed API, templates and NuGet packages together. The earlier browser matrix predates this ABI.

## Windows x64 desktop sample

Initial candidate 3e1a8a0ee6. Headless .NET 11 debug projects, GE 1.5.0 and candidate editors. Four fresh processes per build in alternating order, three samples per process. Median milliseconds and managed bytes on the calling thread. Native allocations are excluded. The baseline probe uses GE_BASELINE to omit new APIs.

| Probe | 1.5 ms | Candidate ms | 1.5 bytes | Candidate bytes |
|---|---:|---:|---:|---:|
| Managed callback | 2.636 | 0.529 | 0 | 0 |
| Callable with 12 arguments | 3.230 | 2.028 | 4320000 | 0 |
| Object.Call with 12 arguments | 1.950 | 1.911 | 4400000 | 0 |
| Static call | 1.058 | 1.041 | 0 | 0 |
| Construction | 1.371 | 1.296 | 408000 | 216000 |
| Typed dictionary | 100.927 | 3.272 | 2000 | 2800 |
| Dictionary | 107.064 | 10.248 | 5600 | 6400 |
| List conversion | 25.021 | 5.579 | 80000 | 60000 |
| Array concatenation | 35.036 | 2.456 | 60000 | 60000 |
| Packed int copy | 1.634 | 1.777 | 41200000 | 41200000 |
| ReadPackedArray borrowed view | unavailable | 0.403 | unavailable | 0 |

Dictionary iteration snapshots keys and reads live values. Later insertions wait for the next traversal. Removed keys are skipped. The snapshot adds managed and native overhead. The packed copy was slower in this run. Only use the borrowed view for synchronous reads within the callback.

A separate fixed-input desktop battle sample used 500 wins over 15,000 steps per batch. Four process medians per version, excluding warmup and database replacement batches, were 48.35, 49.84, 43.15, 39.29 ms and 46.88, 38.18, 39.80, 39.97 ms respectively. Neither desktop editor included SQLite. The ranges overlap. This sample cannot establish a general game or browser speedup.

## Browser matrix

Commit aa58164687. [All eight configurations](dotnet-binding-web-160.csv) ran in Chromium 159.0.8154.6 with SwiftShader and cross-origin isolation. Three fresh browser launches per configuration each verified SQLite close/reopen and Unicode round-trip, shared memory mode, then six 500-battle batches of 15,000 steps. Every batch produced 500 wins. The initial CoreCLR 11 single-threaded failure at Object.Call was resolved by passing the Variant result explicitly. Callable.Call uses the same convention.

Recompute the CSV from a directory of benchmark logs containing one folder per configuration with info.json and trial-1.json through trial-3.json:

    python misc/scripts/summarize_dotnet_trials.py --historical LOG_DIRECTORY aa58164687f97920f3f877692c438b5fd8745554

Start is navigation to first game marker. Idle maximum is measured over 60 frames before combat. Battle time, generation 0 collections and managed bytes use the median of batches 1, 2, 4 and 5 across launches. Batch 0 warms up and 3 changes the database object. Wasm memory is final linear memory capacity. Renderer memory is the median peak sampled RSS. These overlap and must not be added.

For this serial workload, Mono single-threaded Release was fastest at 363 ms. CoreCLR 12 threaded Release allocated fewer managed bytes per batch (15.5 MB versus 21.5 MB for Mono threaded), yet took 1846 ms versus 403 ms and used more renderer memory. The threaded template permits shared memory. The game runs the two batches sequentially. CoreCLR single-threaded uses .NET 11 and threaded uses .NET 12 CI, so runtime version and threading effects cannot be isolated here.

A desktop rerun after the ABI fix measured 30.9× typed dictionary throughput, 14.5× array concatenation and 4.8× managed callback throughput relative to 1.5. The packed copy took 1.889 ms versus 1.705 ms. No general game speedup is established.

## Allocation and lifetime checks

The follow-up Windows x64 run compared the aa58164687 assemblies with the updated assemblies on the same headless editor. These are managed allocations for one warmed pass, measured on the calling thread.

| Operation | Calls | Before (bytes) | After (bytes) |
|---|---:|---:|---:|
| HexEncode, 128 bytes | 1,000 | 43,488,000 | 536,000 |
| Color.ToHtml | 10,000 | 3,360,000 | 400,000 |
| PadDecimals | 10,000 | 5,360,000 | 560,000 |
| PadZeros | 10,000 | 4,960,000 | 560,000 |
| Indent | 10,000 | 1,440,000 | 400,000 |

Indent used less memory but took slightly longer in this sample. Each thread caches at most one StringBuilder with capacity up to 512 characters. Nested calls borrow separate buffers. The metadata bridge uses up to 2 KiB on the stack and rents larger aligned buffers, pinned only while building and passing metadata. Native handles and script instances retain their own lifetimes.

The automated runtime check includes 96 additional exported properties, nested formatting, concurrent formatting and exception cleanup. A separate .NET process enables editor reload behavior and uses eight collectible assembly contexts with 64 parallel registrations each. It checks cross-assembly ownership, collectible reflection metadata, weak tokens surviving unload, late registration and GC collection. Forced collections are confined to tests. This does not simulate every editor reload or native callback race.

The native OS tests cover shrinking and growing aligned buffers, size overflow and ownership on allocation failure. For native runs use a tests-enabled engine with the OS test filter. The earlier browser matrix covers aa58164687 only.

## Deferred CoreCLR work

CoreCLR Web remains outside the 1.6.0 build and release matrix. Retain the historical measurements for follow-up work.

- Compare actual .NET 12 WebAssembly interpreter SIMD execution with scalar results, including boundary cases.
- Evaluate repeated call and branch overhead using identical DLLs and inputs.
- Trace SIMD instructions, inlining, call stubs and generic cache hits before enabling acceleration claims.

## Native math and signal bindings

GE 1.6 development builds generate Godot.NativeMath from the engine's built-in method registry during --generate-mono-glue. The source of truth is modules/mono/editor/bindings_generator.cpp and the runtime lookup lives in modules/mono/glue/runtime_interop.cpp. Rebuild the editor and templates together with the managed packages. The native callback table changed. Earlier templates cannot load these assemblies.

```csharp
var dot = direction.Dot(normal);
Vector3 cross = direction.Cross(normal);
Color tint = NativeMath.ColorHtml("dd7722");
transform.TransformBatch(positions, positions);
var signal = new Signal(node, Node.SignalName.Ready);
Error status = signal.Connect(handler, GodotObject.ConnectFlags.OneShot);
```

NativeMath takes the receiver first for instance methods and requires explicit values for all arguments. Each generated method resolves its type, name and signature hash once and caches the native function address. The ptrcall ABI widens scalar floats to double and scalar integers to long. Math structs use the engine build's layout. String arguments and string or Variant results use the existing ownership helpers.

The 369 entries cover registered methods on Vector2/3/4, their integer variants, Rect2, Rect2I, Transform2D, Transform3D, Basis, Projection, Quaternion, Plane, Aabb and Color. Operators, constructors, global utility functions and rendering server APIs are separate surfaces. Scalar calls such as direction.Dot(normal) and direction.Cross(normal) use inlineable managed math. The 295 automatic routes from 59cda39b16 were removed after measuring the regression below. The four pre-existing Basis and Transform2D native helpers remain. Explicit NativeMath calls read a cached pointer and only enter the lookup helper on a cache miss. Some C# contracts require separate handling. For example, Vector2.Round retains .NET midpoint-to-even behavior and Vector3.Clamp still throws for reversed limits. Mathf and System.Math are outside this mapping. Calling a native function for a short operation adds a boundary crossing, so this mapping alone makes no speed guarantee. Prefer TransformBatch for arrays.

Transform2D and Transform3D array multiplication now uses the batch bridge in both directions. TransformBatch also accepts Basis with Vector3 and Projection with Vector4. It pins caller storage for one synchronous call, supports identical input/output and rejects partial overlap or short output. The inverse flag uses the right-multiplication convention, including transpose for Projection. Use an explicit affine inverse where required. Standalone math before engine initialization uses managed batch arithmetic.

Signal now exposes Connect, Disconnect, IsConnected, HasConnections, GetConnections, Emit, IsNull and GetObjectId. Owner and Name remain properties. An unavailable owner yields ID zero and Emit returns InvalidData.

Re-run both checks after regenerating the editor glue and local NuGet packages.

```powershell
python misc/scripts/check_ge_api_coverage.py bin/godot.windows.editor.x86_64.mono.console.exe
python misc/scripts/check_native_bindings.py bin/godot.windows.editor.x86_64.mono.console.exe --correctness-only --vulkan
```

Windows x86-64 checks matched 369 signatures to the live extension API and resolved all 369 addresses. The standalone test runs before engine initialization. The engine test checks ordinary method results and native address caches for all 16 types before direct NativeMath calls. Value tests sample scalar, vector, string, boolean, Variant intersection, batch transforms, overlap and signal lifecycle. They do not execute every possible argument combination. The web and double-precision configurations have not been verified for this ABI.

## Historical automatic dispatch timing on Windows

[Raw samples](native-math-timing.csv) · [Timing probe](../misc/scripts/agent_tests/MathTiming.cs)

The Windows GE editor loaded .NET 11.0.0 CoreCLR on an i7-13700K. Both runs used the same editor binary and optimized Debug API configuration. The baseline used the 16 math sources from 3e5a88ef6b, rebuilt against the same generated glue. The automatic route used 59cda39b16. The batch bridge was native in both builds. The probe checked the Vector3Dot address cache after ordinary Dot calls.

Median nanoseconds per item, with default JIT settings and a second pass with DOTNET_TieredCompilation=0. Ratios are automatic time divided by baseline time.

| Operation | Baseline | Automatic | Ratio | Tiering off baseline | Tiering off automatic |
|---|---:|---:|---:|---:|---:|
| Vector3.Dot | 0.7904 | 6.6277 | 8.39 | 0.6878 | 6.3377 |
| Vector3.Cross | 1.0441 | 14.7697 | 14.15 | 0.9579 | 13.0287 |
| Vector3.DistanceTo | 1.0395 | 8.2916 | 7.98 | 0.9380 | 7.2033 |
| Quaternion.Slerp | 13.7283 | 43.2682 | 3.15 | 15.5518 | 46.3043 |
| Transform3D times Vector3 | 1.5678 | 261.9984 | 167.11 | 1.5171 | 270.6802 |
| TransformBatch, 1024 vectors | 1.3744 | 1.3798 | 1.00 | 1.3424 | 1.3424 |

Run MathTiming.cs as a headless SceneTree script in an optimized net11.0 GE project. Use a fresh process for each run, alternating baseline and automatic in ABBAAB order. The probe warms each operation three times and records nine samples of 262,144 items. Each cell pools 27 samples. All timed loops recorded zero managed bytes allocated on the calling thread. Checksums matched except for Slerp, whose accumulated values differed by about 0.0072 over 262,144 items. These are hot-loop throughput figures. They cannot predict game frame rates or browser performance.

With tiering off, JIT disassembly showed a YMM copy and three native Dot calls in the single-vector transform loop. The generated wrapper sets up a P/Invoke frame, calls Resolve and then calls the function pointer. A separate diagnostic run with DOTNET_EnableAVX=0 and tiering off reduced automatic transform time to 19.78 ns per vector. This indicates sensitivity to SIMD code generation. It does not isolate a particular CPU stall. No global runtime settings changed.

Recommendation for release review: keep inline scalar math for the regressed cases and use the native batch path for contiguous transforms. The following recheck covers the implementation of that recommendation.


## Scalar and batch recheck after the dispatch fix

[Raw recheck samples](native-math-recheck.csv) · [Comparison runner](../misc/scripts/compare_math_routes.py)

The same Windows host and .NET 11 desktop runtime ran three compatible Debug API assemblies against the rebuilt GE editor. Baseline uses the 16 math files from 3e5a88ef6b, automatic uses 59cda39b16 and fixed includes the cached lookup change. Each row reports median ns per item from 27 samples per build with default JIT settings.

| Operation | Baseline | Automatic | Fixed |
|---|---:|---:|---:|
| Vector3.Dot | 0.7927 | 7.1651 | 0.8053 |
| Vector3.Cross | 1.0445 | 14.3505 | 1.0441 |
| Vector3.DistanceTo | 1.0426 | 8.2943 | 1.0456 |
| Quaternion.Slerp | 13.9164 | 42.9363 | 13.9114 |
| Transform3D times Vector3 | 1.5926 | 263.9248 | 1.5869 |
| TransformBatch per vector | 1.3836 | 1.3775 | 1.3744 |
| Explicit NativeMath.Vector3Dot | 6.9500 | 7.0446 | 6.2668 |

The direct entry runs first to give it the same warmup on all variants. The Vector3Cross cache confirms the selected scalar route. The runner rotates process order over three cycles and repeats with tiered compilation disabled. With tiering off, single-vector transforms measured 272.6074 ns automatic and 1.5167 ns fixed. The fixed checksums matched baseline for every case. All 1,134 timed samples recorded zero calling-thread managed allocations. The large transform ratio describes recovery from a regression introduced by automatic dispatch. The original managed baseline is within 2% of the fixed path for each ordinary operation under default JIT settings. No web or whole-game timing is inferred.

Historical invocation with two archived assemblies. MathTiming now rejects non-Mono runtimes before measuring. The previous Windows CoreCLR results cannot establish Mono performance. See [native frame and Mono correctness checks](engine-dispatch-review.md#native-frame-lifecycle-and-mono-matrix-checks).

```powershell
python misc/scripts/compare_math_routes.py bin/matrix/mathcompare/old/godotEnhancedSharp.dll bin/matrix/mathcompare/before/godotEnhancedSharp.dll patches/native-math-recheck.csv
```

### Collection argument and result ownership

The C# wrappers now borrow existing Variant inputs for synchronous typed array and dictionary calls. The scoped input keeps the native owner alive until the call returns. Other types continue to dispose their temporary conversions. Array slots that take ownership still get independent copies. Callers must not dispose a borrowed argument during a call.

The native dictionary lookup constructs an owned result. Typed indexers, TryGetValue and mutable enumeration transfer that result directly when TValue is Variant. Other result types convert and release it. Frozen snapshots still copy borrowed elements. Array copy into an existing managed array also reuses the count validated by the caller.

The browser probe requires MONO_COLLECTIONS_OK. It disposes the input strings, removes the native entries, releases the cursor, forces collection and checks the returned values. It also verifies a typed copy with a nonzero offset and sentinel elements. This exercises ownership and bounds, without measuring throughput or GC frequency.

### Managed dispatch and argument lifetime

The binding generator keeps the original Variant span alive through native vararg calls. The nine generated vararg stubs and the synchronous and deferred Callable wrappers copy borrowed native values, which by themselves do not keep managed disposers alive. A scoped owner guard covers nested calls and exception unwinding. Zero-argument Callable dispatch skips the argument buffer and pointer table. Calls with arguments keep independent stack or pooled leases.

The script bridge resolves parameterless constructors separately using a weak type key. The first scene instance no longer builds invokers for the parameterized overloads. Each script metadata update lazily creates up to eleven unique dictionary keys on the native side and reuses them across methods, properties, RPCs and signals. The stack-local cache releases its references on exit. Signal registration uses the existing native try-add operation to preserve the first entry.

The synchronization context synchronizes producers with shutdown and drains a concurrent FIFO without taking the producer lock per continuation. Inline Send checks disposal. Removing the head of the task scheduler queue no longer rotates all other tasks. Callback ordering is preserved, including a nested Post during the same activation.

Run the [integrated Mono check](engine-dispatch-review.md#integrated-mono-web-frame-check) with fresh fixture packs after rebuilding glue and assemblies. MONO_DISPATCH_OK covers reentrant callbacks with 2 and 40 arguments, forced collection, zero-argument invocation, captured and ignored signal arguments, scheduler ordering and disposed Send. MONO_WEB_FRAME_OK also requires completion of a deferred callback. The fixture uses the dummy audio driver. It does not test audio, concurrent producer stress, editor hot reload or unloading a script assembly. The binding audit checks for the argument owner guard on every generated vararg stub.

2026-12-26 verification paired the rebuilt Release API with unchanged Mono engine templates at 999c30761d. All four engine configurations passed the normal and missing-feature browser checks (8/8). The audit resolved 1,597 of 1,597 generated stubs and matched 237 runtime, 34 editor and 43 managed callback slots.

### Typed array math batches

Array<T>.AddRange(ReadOnlySpan<T>) and CopyTo(Span<T>) now select the converter once per batch for bool, Vector2I, Vector3I, Vector4, Vector4I, Quaternion, Rect2, Rect2I and Plane. The copy path also reads Transform2D, Basis, Transform3D, Projection and Aabb directly through their typed converters. The following native batch update replaces the earlier per-value construction path for these five types. Object conversions retain the indexer fallback because constructing a managed wrapper may reenter user code.

The Mono browser test requires MONO_MATH_BATCH_OK for all 14 types, including append to a nonempty array, default values, indexed reads and copying into a slice with sentinel elements. On 2026-12-26 the rebuilt Release API and engine templates 999c30761d passed all four positive and four missing-feature cases. These checks establish functional behavior only.

Other recurring work remains. Mutable dictionary enumeration still snapshots keys and queries live values per step so deletion and replacement during iteration remain observable. CopyTo takes a pair snapshot when live updates are unnecessary. Generated varargs still copy the argument descriptors and construct a pointer table. Neither the pattern counts nor this test establish the relative cost of those paths.


### Native math writes and Mono dispatch

Use the native engine from `bfcdfdf29a` with the corrected managed API from the subsequent binding commit. The two new callbacks bring the runtime table to 239 entries. An older 237-entry engine or DLL cannot be mixed into this build. The intermediate managed declaration at the engine commit returned a 64-bit enum for a 32-bit C++ Error and failed on WebAssembly. Build both sides from current main. The ABI checker now validates return representations in addition to order and arity for runtime and editor calls. A deliberate reversal to the old return declaration is rejected.

For Transform2D, Transform3D, Basis, Projection and Aabb, a pinned source span now crosses into C++ once. The engine checks stride, type and size before resizing. Typed arrays overwrite the default math storage allocated by resize. Untyped arrays receive owning Variants. BMP text is widened directly. Leading byte-order marks, surrogates and embedded nulls use the existing Godot decoder.

Managed-only synchronous calls pass a contiguous buffer to the trampoline, eliminating its pointer table. Native and deferred calls still use native pointers. Script bindings retain parameter converters with the cached constructor. The frame scheduler checks for pending work before polling the continuation queue. In non-reloading builds strong handles bypass the type lookup. Mutable dictionary traversal checks for live entries before allocating key wrappers. It still queries the current value because changes during enumeration are observable.

The browser fixture adds untyped math batches, mixed text, deleted and updated keys during iteration, a frozen dictionary, repeated five-argument script construction and a posted continuation on the default frame scheduler. No timing or throughput conclusions follow from these functional checks.
