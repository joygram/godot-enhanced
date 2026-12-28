# GE 1.8.0 C# | 셰이더 애니메이션에 쓰는 문자열 그대로

```csharp
material.SetShaderParameter("progress", progress);
sprite.SetInstanceShaderParameter("tint", color);
```

- 편집기와 템플릿은 4.8.0-1.8.0으로 통일하고 `Godot.NET.Sdk/4.8.0-ge.1.8.0` 복원 후 재빌드
- ShaderMaterial, CanvasItem, GeometryInstance3D 읽기와 쓰기에 문자열 오버로드 6개 추가
- 문자열 리터럴과 재사용하는 문자열 객체는 네이티브 이름 공유. 매번 새로 조합한 문자열은 내용이 같아도 캐시 적중 보장 없음
- 기존 StringName 호출 유지. 직접 만든 StringName의 소유권과 해제 방식도 유지

## Shader parameters on Windows

Rebuild against the matching SDK to select the new overloads. The same engine ran both clients on an RTX 4080 with OpenGL compatibility. Each row shows the median of 36 warmed samples of 5,000 calls. Allocation is per calling thread. These timings cover CPU calls, not GPU frame time.

| Call | Previous | New | Managed bytes before → after |
|---|---:|---:|---:|
| Write literal | 1.994 ms | 0.620 ms | 320,000 → 0 |
| Write reused string | 1.989 ms | 0.620 ms | 320,000 → 0 |
| Read literal | 1.435 ms | 0.674 ms | 320,000 → 0 |
| Write explicit StringName | 0.587 ms | 0.590 ms | 0 → 0 |

## Variant.AsString on Windows

Median of 36 warmed samples of 100,000 conversions using the default JIT. Each comparison used the development builds immediately before and after the change. The earlier [Mono Web measurements](ge-1.7.7-node-batches.csv) cover a separate workload.

| Input | Previous | New | Managed bytes per call before → after |
|---|---:|---:|---:|
| 123456789 | 18.919 ms | 1.339 ms | 184 → 40 |
| true | 8.450 ms | 0.614 ms | 176 → 0 |
| 일반 문자열 | 5.391 ms | 1.872 ms | 184 → 40 |
| 🌙달빛 | 4.103 ms | 1.700 ms | 176 → 32 |
| 128 Korean characters | 72.310 ms | 11.258 ms | 424 → 280 |
| Empty string | 0.546 ms | 0.665 ms | 0 → 0 |

## Startup and batches

- Optional [editor ReadyToRun build](../modules/mono/README.md) reduced the four-conversion first-call median across ten launches per build from 451 to 356 µs. The Windows x64 API DLL grew from 7.1 to 20.8 MB.
- Without precompilation the same first-use test in a separate comparison rose from 402 to 572 µs. Exported games retain portable assemblies.
- For 1,024 nodes over 500 passes, repeated native types reduced median Modulate read time by 6.1% and same-value write time by 3.2% over 44 samples. Each node ID is still checked before access.
