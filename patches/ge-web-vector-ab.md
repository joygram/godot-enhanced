# Mono Web vector and node access measurements

2026-12-26 · [1,680 raw samples](ge-web-vector-ab.csv) · [initial setup](ge-1.7-web.md)

The 1.7.1 source changes add inline hints to Vector2 and Vector3 constructors, addition, object pointer retrieval and native call guards. Addition constructs the result directly. The native call table, lifetime checks and method availability checks remain intact. The experiment measures the combined change.

| Template | Operation | GD reference (ms) | C# before (ms) | C# after (ms) | C# elapsed reduction |
|---|---|---:|---:|---:|---:|
| ST | Vector2 + | 3.5300 | 7.5950 | 4.9350 | 35.0% |
| ST | Vector3 + | 2.2500 | 8.8875 | 6.9900 | 21.4% |
| ST | Node2D position | 1.6000 | 3.7225 | 3.2700 | 12.2% |
| ST | Node3D position | 1.6425 | 3.4400 | 3.0625 | 11.0% |
| MT | Vector2 + | 3.4745 | 8.2820 | 5.4635 | 34.0% |
| MT | Vector3 + | 2.1655 | 9.4155 | 7.3920 | 21.5% |
| MT | Node2D position | 1.6345 | 4.6150 | 4.0195 | 12.9% |
| MT | Node3D position | 1.6600 | 4.2475 | 3.7550 | 11.6% |

The controlled experiment used the same 99166b6103 Release templates and pre-bump API identity for both variants. The baseline used the 1.7.0 package. The test pack substituted a locally compiled Release API with the changes above in an isolated staging directory. No distributed package was overwritten. The 1.7.1.0 assembly was subsequently built separately. These timings do not validate a packaged 1.7.1 engine.

Three browser sessions per variant and template, ten timed pairs after two warmups per case. The second session reversed variant order. ST and MT refer to template threading support. All loops use one worker. Tables use medians, with GD measured in the candidate sessions. Samples include browser scheduling variation and concurrent build activity. Cases 5 and 6 add 200,000 Vector3 additions and 20,000 detached Node3D position writes and reads to the original cases. Checksums matched across all 12 sessions.

Vector addition executes managed component arithmetic. Position access uses generated NativeCalls and method_bind_ptrcall. The scripts do not render a mesh during these loops. The native scene path sends transforms through VisualInstance3D to RenderingServer. This test cannot establish GPU or shader speed, or isolate which inline hints Mono honored.
