# GE 1.6.0 candidate C# binding checks

After generating both glue projects and building the editor and local packages in bin/nuget, run from the repository root:

    python misc/scripts/audit_dotnet_bindings.py --compare c40d2ee218 --run bin/godot.windows.editor.x86_64.mono.console.exe

The static pass checks callback order and arity in both directions, generated method links, dispatch and known allocation regressions. bin/interop-audit/patterns.tsv includes candidates in tooling and tests. Its line-based matches can miss multiline expressions and include comments or strings. The context column is an approximate declaration. bindings.tsv maps call sites to shared stubs. The runtime pass checks ClassDB signatures and exercises representative values, lifetime, collection and call paths. Signature lookup alone does not execute each API.

## Windows x64 desktop sample

Headless .NET 11 debug projects, GE 1.5.0 and candidate editors. Four fresh processes per build in alternating order, three samples per process. Median milliseconds and managed bytes on the calling thread. Native allocations are excluded. The baseline probe uses GE_BASELINE to omit new APIs.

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
