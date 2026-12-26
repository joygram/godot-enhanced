# Godot Enhanced 1.7.7에서 C#으로 노드 1,024개를 움직여 봤습니다

캐릭터와 이펙트가 많아지면 좌표 하나를 읽고 쓰는 코드도 한 프레임에 수천 번 실행됩니다. 이번 Godot Enhanced에서는 C#과 C++ 사이를 오가는 횟수부터 줄였습니다.

예를 들어, 노드 1,024개의 위치를 읽고 쓰는 작업을 20번 반복하면 개별 접근은 40,960번 호출됩니다. GE의 `NodeTransformBatch`를 사용하면 같은 작업을 40번의 네이티브 호출로 처리할 수 있습니다.

```csharp
// ids와 positions는 미리 할당하고 프레임마다 재사용합니다.
NodeTransformBatch.GetPositions(ids, positions);
for (int i = 0; i < positions.Length; i++)
    positions[i] += offset;
NodeTransformBatch.SetPositions(ids, positions);
```

## Mono 웹에서 얼마나 빨라졌을까요?

| 위치 읽기·쓰기 | C# 개별 호출 | C# 일괄 호출 | 속도 비율 |
|---|---:|---:|---:|
| 단일 스레드 2D | 2.365 ms | 0.235 ms | 10.06배 |
| 단일 스레드 3D | 2.228 ms | 0.120 ms | 18.56배 |
| 멀티스레드 2D | 3.353 ms | 0.482 ms | 6.96배 |
| 멀티스레드 3D | 3.193 ms | 0.383 ms | 8.34배 |

GE 1.7.7 Mono 웹 Release에서 장면 트리 밖 노드 1,024개로 측정한 중앙값입니다. 일괄 호출의 관리 메모리 할당 중앙값은 네 조건 모두 0바이트였습니다. 3D에서는 최대 456바이트가 관측됐습니다. 게임 전체 FPS는 렌더링과 물리, 스크립트에 쓰는 시간까지 감안해야 합니다.

## 기존 프로젝트에도 적용되는 개선

Node2D의 위치만 바뀌면 기존 회전·크기·기울기를 유지하고 변환 행렬의 위치 성분만 갱신합니다. 이 경로는 GDScript와 C# 모두 자동으로 사용합니다.

C#에서는 일괄 처리할 수 있는 범위도 넓혔습니다. GE 1.7.7은 209개 타입에서 2,960개의 일괄 접근 함수를 생성합니다. 예를 들어 여러 캐릭터를 동시에 숨길 때는 `CanvasItem.SetVisibleBatch(ids, flags)`를 호출하면 됩니다. 메인 스레드에서 사용하며, 중간에 노드가 삭제되면 오류가 난 지점에서 멈추고 앞선 변경은 유지합니다.

## 양빌에서는 얼마나 달라질까요?

양빌 웹 버전의 마을과 자동 전투도 비교했습니다. 전투에서 GE가 그리기 명령을 제출한 프레임의 간격은 95백분위에서 1.50ms, Unity는 1.12ms였습니다. 마을에서 측정한 Chrome 전용 메모리는 GE가 약 159MiB 더 컸습니다. 다음 개선 대상은 실제 게임의 프레임 처리와 메모리 사용량입니다.

[소스와 사용법](https://github.com/joygram/godot-enhanced) · [C# 편집기와 Mono 웹 템플릿](https://github.com/joygram/godot-enhanced/releases/tag/dotnet-web-4.8.0-1.7.7)
