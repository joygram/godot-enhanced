# Godot Enhanced C# 웹 런타임

**GE 1.6.0 웹 빌드와 배포는 Mono 전용이다.** 단일·멀티스레드의 Debug 및 Release 템플릿을 사용한다. 기존 프로젝트의 CoreCLR 사용자 지정 템플릿 경로를 비운다.

아래는 이전 실험의 기록이다. CoreCLR 빌드 명령과 내보내기 옵션은 현재 버전에서 사용할 수 없다. [현재 측정과 결정 근거](dotnet-binding-audit.md#browser-matrix)

## 과거 비교 실험

### GE 패키지 식별

GE 4.8.0 / 1.5.0의 바인딩 이름은 `godotEnhancedSharp.dll`이고 내부 식별자는 `ge-4.8.0-1.5.0`이다.
NuGet 버전은 `4.8.0-ge.1.5.0`이다. 키트의 nuget 폴더를 패키지 소스로 등록하고 GE 편집기로 프로젝트를 열면
기존 csproj를 백업한 뒤 `Godot.NET.Sdk/4.8.0-ge.1.5.0`으로 갱신한다. CI에서는 이 SDK 버전을 직접 지정한다.
이전 GodotSharp.dll을 직접 참조하는 라이브러리는 새 바인딩으로 다시 빌드한다. 전역 NuGet 캐시 삭제는 필요 없다.

Mono와 CoreCLR은 같은 C# API를 사용한다. 네이티브 콜백은 어셈블리 이름을 사용하므로 **템플릿도 함께 갱신한다**.
편집기는 ZIP의 godotEnhancedSharp.props, Wasm 런타임 문자열과 게시된 DLL의 이름·버전을 대조한다.
같은 이름으로 바꾼 구형 ZIP도 거부한다. 설치 시 Mono는 엔진의 기본 탐색 이름 web_release.zip 등으로도 복사한다.

이미 편집기와 해당 버전의 웹 템플릿을 설치했다면 [게임 내보내기](#게임-내보내기)로 이동한다.

## 어떤 구성을 선택할까?

- **웹에서 전투나 경로 탐색을 독립적인 작업으로 나눌 수 있다면 Mono 멀티스레드**를 우선 검토한다. 아래 전투 실험에서는 같은 워커 수로 비교했을 때 병렬 실행이 가장 빨랐다.
- **병렬 작업이 없거나 메모리와 호스팅 제약이 크다면 Mono 단일 스레드**가 적합하다. 이 구성은 Wasm 용량이 가장 작고 교차 출처 격리 헤더가 필요 없다.
- **CoreCLR 12 멀티스레드는 호환성 시험용**으로 유지한다. GE 안에서 관리 스레드를 사용할 수 있고 이 전투의 관리 힙 관측값도 작았다. 이 실험에서 Mono는 렌더러 최대 관측 메모리가 작고 전투 처리량이 높았다. 게임 배포 기본값을 바꿀 근거는 없다.

## 로컬에서 템플릿 빌드

[빌드 환경](../BUILDING.md)에서 C# 편집기와 웹 도구를 준비한다. .NET 11 SDK,
wasm-tools 워크로드와 활성화된 Emscripten 환경이 필요하다. 검증 조합은 .NET 11.0.100과 Emscripten 7.0.0이다.
편집기의 GodotTools도 같은 소스로 다시 빌드한다. 저장소 루트에서 워크로드를 설치한 뒤 필요한 구성의 SCons 명령 하나를 선택한다.

```sh
dotnet workload install wasm-tools
python -m SCons platform=web target=template_release module_mono_enabled=yes dotnet_web_runtime=mono threads=yes dlink_enabled=no
python -m SCons platform=web target=template_release module_mono_enabled=yes dotnet_web_runtime=mono threads=no dlink_enabled=no
python -m SCons platform=web target=template_release module_mono_enabled=yes dotnet_web_runtime=coreclr threads=no dlink_enabled=no
```

공통 중간 산출물을 사용하므로 한 작업 폴더에서는 순서대로 빌드한다.
여러 머신에서 같은 커밋의 템플릿을 나눠 빌드할 때는 [DeukBuilder (`dbuilder`)](https://github.com/joygram/deuk-builder)를 사용하면 작업을 쉽게 배분할 수 있다.

SQLite가 필요하면 선택한 명령에
`module_sqlite_enabled=yes`를 추가한다. 디버그가 필요할 때 해당 명령의 target만
`template_debug`로 바꾼다. C# 모듈 이름은 모든 구성에서 mono다.

| 런타임 | bin 산출물 | 키트 파일 |
|---|---|---|
| Mono | godot.web.template_release.wasm32.mono.zip | web_mono_release.zip |
| Mono 단일 스레드 | godot.web.template_release.wasm32.nothreads.mono.zip | web_mono_nothreads_release.zip |
| CoreCLR | godot.web.template_release.wasm32.nothreads.coreclr.zip | web_coreclr_nothreads_release.zip |

## 배포 키트 만들기 (선택)

`NO_UPLOAD=1 INCLUDE_CORECLR=1 bash misc/scripts/dotnet_kit.sh`로 양쪽을 묶는다.
CoreCLR 디버그도 필요하면 `INCLUDE_CORECLR_DEBUG=1`을 함께 설정한다.
기본 키트는 Mono다. 요청한 CoreCLR 템플릿이 없으면 패키징에 실패한다.

## 게임 내보내기

편집기와 사용할 템플릿을 준비하고 [웹 프로젝트 준비](dotnet-web-export.md)에 따라 net11.0과 Program.cs를 맞춘다.

1. Web 내보내기 프리셋을 런타임별로 복제한다. Mono는 Web Use Coreclr를 끄고 스레드에 맞는 템플릿을 선택한다.
2. CoreCLR 11은 Thread Support를 끄고 Dotnet → Web Use Coreclr를 켠다.
   Custom Template → Release에서 위 CoreCLR zip을 지정한다. 런타임 일치 검사는 파일명에 coreclr가 들어가는지 확인하므로 이름을 유지한다.
   디버그는 별도 Debug zip을 지정한다. 빌드 시 Mono AOT, 네이티브 NuGet 링크, 동적 확장을 함께 사용할 수 없다.
3. 각 프리셋을 서로 다른 디렉터리로 내보낸다. HTTPS 또는 localhost에서 실행한다.
   멀티스레드 Mono는 COOP same-origin, COEP require-corp 헤더를 설정한다.
4. 브라우저 콘솔의 버전 문자열에서 mono 또는 coreclr를 확인하고 C# 씬 진입과 입력을 확인한다.
   pack 버전 오류가 나면 편집기와 템플릿 버전을 대조한다. 템플릿만 교체하면 관리 DLL이 일치하지 않을 수 있어 다시 내보낸다.

CoreCLR 경로는 invariant globalization을 쓰며 진단 서버와 관리 Main 비동기 완료 처리는 지원하지 않는다.
프로젝트별 네이티브 호출과 구조체 반환은 별도 검증이 필요하다. 이 선택은 DLL 역컴파일 방지 기능을 제공하지 않는다.

## 실험용 CoreCLR 12 멀티스레드

Linux x64에서 아래 명령으로 실험용 템플릿을 만든다. 첫 빌드는 [런타임 개발 빌드 1746615](https://dev.azure.com/dnceng-public/cbb18261-c48f-4abb-8651-8cdcb5474649/_build/results?buildId=1746615)의
런타임 팩과 Crossgen2 패키지를 내려받아 각각의 SHA-256을 검사한다. CI 보관 기간이 지나면 원본 ZIP이 필요하다.
이 조합은 일반 배포 키트에 포함하지 않는다.

```sh
python -m SCons platform=web target=template_release module_mono_enabled=yes dotnet_web_runtime=coreclr12 threads=yes dlink_enabled=no
export GODOT_CORECLR_MT_BCL="$PWD/modules/mono/runtime/GetRuntimePack/bin/coreclr-mt12/managed"
```

- 디버그는 target을 template_debug로 바꾼다. 편집기도 위 환경 변수를 설정한 셸에서 시작한다.
- 다른 PC에서 내보낼 때는 managed 폴더 전체를 복사하고 환경 변수에 복사한 절대 경로를 지정한다.
- 실험 기능을 포함한 GodotTools를 사용한다. Web Use Coreclr와 Thread Support를 켜고 웹 보호 옵션은 끈다.
  Custom Template에서 구성별로 godot.web.template_release.wasm32.coreclr12.zip 또는 godot.web.template_debug.wasm32.coreclr12.zip을 선택한다.
- Threads에서 Emscripten Pool Size를 16, Godot Pool Size를 4로 설정한다. 기본값 8과 4에서는 두 스레드 시작 시도 후 80초 동안 완료되지 않았다.
  16은 이 게임에서 확인한 값이다. 게임의 동시 작업 수에 맞춰 다시 검증한다.
- 멀티스레드 Mono와 같은 COOP·COEP 헤더가 필요하다. 실행 시 RuntimeInformation.FrameworkDescription과 서로 다른 관리 스레드 ID를 기록한다.
- 게임과 GodotSharp은 net11.0으로 빌드한다. 내보낼 때 .NET 12 CI의 프레임워크 DLL을 트리밍 없이 포함해 PCK 크기가 커진다.
  GE가 브라우저 연동을 담당하며 별도 dotnet.js 기반 JavaScript 상호 운용은 지원하지 않는다.
- GE와 CoreCLR의 Thread 소멸자 이름이 충돌해 빌드 준비 단계에서 고정된 런타임 아카이브 사본의 심볼 두 개를 변경한다.
  런타임을 갱신할 때 패키지 해시와 심볼 구성, 호출 규약을 다시 검증해야 한다.

## 로컬에서 템플릿 검증

.NET 11.0.100에서는 CoreCLR 멀티스레드 빌드가 거부된다.
SDK에 WasmEnableThreads=true를 지정해도 CoreCLR 11.0.0의 Wasm은 공유 메모리를 선언하지 않는다.
해당 팩의 libcoreclr_static.a는 공유 메모리 링크에 필요한 기능을 갖추지 않았다.

빌드 후 bin 디렉터리의 ZIP 파일명을 위 표와 대조한다. 한 구성만 사용한다면 해당 프리셋만 검증한다.
여러 구성을 비교할 때는 동일 프로젝트로 프리셋을 바꾸며 내보내고 브라우저에서 다음 항목을 확인한다.

- 실행 중 WebAssembly.Memory.buffer가 멀티스레드에서만 SharedArrayBuffer인지 확인한다.
- 같은 시드와 입력으로 직렬 결과를 기록하고 멀티스레드에서 C# Thread 두 개의 서로 다른 ID와 결과 일치를 확인한다.
- 단일 스레드에서 Thread.Start가 거부되는 것은 예상 동작이다. 런타임 assertion이나 unreachable 오류는 별도로 실패 처리한다.
- 메모리는 Wasm 버퍼 용량, GC.GetTotalMemory로 관측한 관리 힙, 렌더러 프로세스의 RSS를 따로 기록한다. 서로 겹치므로 합산하지 않는다.

GodotTools는 mono-single, mono-threads, coreclr별로 publish 중간 파일을 분리한다.
단일 스레드 Mono에서 트리밍 시 예약 작업의 콜백 토큰을 보존하도록 Godot.NET.Sdk가 System.Private.CoreLib을 유지한다.
이 변경을 사용하려면 편집기 도구와 SDK 패키지를 함께 갱신한 후 게임을 다시 내보낸다.

<a id="ge-frame-audit"></a>

## GE 코드 검증과 측정 범위

**전투 1,000회의 합계 시간은 C# 시뮬레이션 처리량을 비교하는 지표다.** 게임 시작 시간과 실제 화면의 프레임 간격은 별도로 측정해야 한다.
YangVil의 동일 마을 씬에서 두 Release 구성을 번갈아 3회 실행했다. Chromium 159, WebGL 소프트웨어 렌더링, 960×540,
Emscripten 워커 16개와 Godot 워커 4개를 사용했다. CoreCLR 12는 전체 프레임워크를 포함했다. 이 표는 GE 1d2af2ebf1과 godotEnhancedSharp.dll로 다시 측정했다.

| 측정 구간 | Mono 11 MT | CoreCLR 12 MT |
|---|---:|---:|
| 마을 ProcessFrame 간격 중앙값 | 16.53 ms | 16.57 ms |
| 마을 ProcessFrame 간격 95백분위 | 17.68 ms | 17.73 ms |
| Node.GetChildCount() 10만 회 | 11.12 ms | 17.80 ms |
| C# 전투 1,000회 직렬 합계 | 800 ms | 3,671 ms |
| 병렬 시작 요청부터 첫 작업 진입까지 | 1.98 ms | 1.07 ms |
| 첫 작업 진입부터 두 작업 계산 종료까지 | 499.05 ms | 2,173.61 ms |
| 계산 종료부터 메인 스레드의 완료 확인까지 | 6.73 ms | 3.05 ms |

[실행별 기록](dotnet-web-engine-trials.csv)의 각 열을 독립적으로 집계했다. 항목별 중앙값을 더하면 총시간의 중앙값과 다를 수 있다.

- **마을 화면**에서는 30프레임을 예열하고 연속 120개 ProcessFrame 사이의 경과 시간을 Stopwatch로 쟀다.
  실행별로 정렬한 60번째와 114번째 값을 사용했다. 화면 갱신 주기의 영향을 받으므로 최대 FPS나 GPU 처리 여유는 알 수 없다.
- **엔진 호출**은 자식 노드가 3개인 상태에서 GetChildCount를 1,000회 예열하고 10만 회 호출한 결과 합계가 300,000인지 검사했다.
  이 값에는 C# 반복문과 네이티브 호출, 반환 처리가 포함된다. 다른 API에 이 수치를 일괄 적용할 수 없다.
- **전투**는 Game, Battle, Tables의 C# 코드로만 계산했다. DB 초기화, 로그, 씬 전환을 직렬 타이머에서 제외했다.
  병렬 실험은 두 작업에 500회씩 배분하고 Stopwatch.GetTimestamp로 진입과 종료를 기록했다. 모든 실행에서 30,000스텝과 1,000승을 확인했다.
- **결과 확인**은 매 ProcessFrame에 완료 개수를 읽는다. [CSharpLanguage::frame](../modules/mono/csharp_script.cpp#L536)은
  [ScriptManagerBridge.FrameCallback](../modules/mono/glue/GodotSharp/GodotSharp/Core/Bridge/ScriptManagerBridge.cs#L78)을 호출하고,
  [GodotTaskScheduler.Activate](../modules/mono/glue/GodotSharp/GodotSharp/Core/GodotTaskScheduler.cs#L73)는 대기 작업과 후속 처리를 실행한다.
  표의 완료 확인 시간에는 다음 프레임까지의 대기가 포함된다. 스케줄러 자체의 CPU 사용 시간은 이 수치로 알 수 없다.

### C++과 C# 바인딩 검사

GE 5f3f12d40a의 Mono 11·CoreCLR 12 멀티스레드 Release 템플릿에서 [바인딩 검사 도구](../misc/scripts/web_binding_audit)를 실행했다.
생성된 코어 C# 래퍼의 조회 18,429개에서 중복을 제거한 클래스·메서드·호환성 해시 조합은 16,231개였다.

| 항목 | 양쪽 런타임에서 각각 확인한 개수 |
|---|---:|
| 네이티브 MethodBind 조회 성공 | 15,313 |
| 클래스 자체가 없는 조합 | 916 (87개 클래스) |
| 클래스가 있으나 메서드가 없음 | 2 |
| 메서드 이름이 있으나 호환성 조회 실패 | 0 |

[미제공 목록](dotnet-web-unavailable.csv)에는 OpenXR, 렌더링 장치 관련 클래스, Gdx 등이 포함된다.
RenderingServer.get_rendering_device와 create_local_rendering_device는 C++에서 RD_ENABLED일 때만 등록된다.
기존 일반 GodotSharp 4.8.0이 섞인 테스트에서는 누락된 메서드 때문에 RenderingServer 초기화가 실패했다.
GE 바인딩에서는 같은 조건에서 RenderLoopEnabled를 정상적으로 읽고 변경했다.

조회 성공은 인수와 반환값의 메모리 배치까지 보장하지 않는다. 별도로 객체, StringName, NodePath, Vector2, Transform2D,
Color, RID, 64비트 정수 Variant, 신호와 RenderingServer 설정을 실제 호출했다.
검사 범위는 C#에서 네이티브로 요청하는 코어 메서드다. C#에 노출되지 않은 네이티브 API 전체나 모든 시그니처의 실행을 검증한 것은 아니다.

### 알림 호출 경로

[C++ 알림 처리](../modules/mono/csharp_script.cpp)에서 스크립트 등록과 재로딩 시 처리기를 저장한다.
처리기와 기존 호환 경로가 모두 없을 때는 인수 생성과 메서드 표 조회를 생략한다.
[변경 전후 측정](dotnet-web-notifications.csv)은 500회 예열 뒤 사용자 알림 50,000회를 순방향과 역방향으로 번갈아 보낸 시간이다.
처리기가 없을 때 세 실행의 중앙값은 Mono 9.41 → 8.50 ms, CoreCLR 11.41 → 10.84 ms였다.
직접 구현과 상속 모두 예열 포함 50,500회 수신했다. Mono 직접 구현은 21.25 → 22.08 ms로 늘었다.
모든 호출에서 빨라졌다는 근거는 없다.

### 전투 계산 구간별 검증

[진단용 측정](dotnet-web-battle-phases.csv)에서는 각 구성마다 브라우저를 세 번 열고 한 세션에서 두 번씩 실행했다.
아래 값은 1,000전 합계의 중앙값이다. 구간별 시계와 스레드 할당량 측정 비용이 포함되어 위의 일괄 측정과 직접 비교할 수 없다.

| 구간 | Mono 11 ms | CoreCLR 12 ms |
|---|---:|---:|
| 전투 생성 BuildBattle | 238 | 1,319 |
| 웨이브 전환 AdvanceWave | 5 | 7 |
| 자동 선택 AutoPick | 118 | 330 |
| 명령 확정 Commit | 98 | 300 |
| 행동 처리 Step | 455 | 1,736 |

진단용 게임 복사본에서 공격 대상 선택 중 임시 목록과 정렬을 한 번의 순회로 바꿨다.
우선 대상과 동률일 때의 첫 대상 규칙은 유지했다. Step 구간 중앙값이 Mono 218 ms, CoreCLR 1,297 ms로 줄었다.
같은 구간의 누적 관리 할당량은 각각 25.73 → 9.58 MB, 16.89 → 8.80 MB였다.
모든 실행에서 6,000개 명령, 30,000스텝, 1,000승을 확인했다. 유닛 수를 늘린 실험이나 모든 행동의 일치 검사는 수행하지 않았다.
이 변경은 원본 게임과 GE 배포 코드에는 포함하지 않았다. 전투 생성 비용과 두 런타임의 나머지 차이는 더 분석해야 한다.

### 렌더링과 계산의 관계

[렌더링 전환 실험](dotnet-web-render-trials.csv)에서는 바인딩 개명 전 GE 패키지의 RenderingServer.RenderLoopEnabled를
켬 → 끔 → 끔 → 켬 순서로 전환했다. 각 전환 후 두 프레임을 기다리고 전투 1,000회를 두 작업으로 나누었다.
3회 실행에서 상태별 작업 구간 6개의 중앙값은 Mono 518.93 → 436.44 ms, CoreCLR 2,254.82 → 1,883.17 ms였다.
소프트웨어 렌더링을 끄면 두 구성 모두 작업 시간이 약 16% 감소했다. 실제 GPU에서 같은 차이를 가정할 수 없다.

### 엔진 외부에서 같은 전투 코드 실행

바인딩 교체 전 CoreCLR 12의 PCK에서 YangVil.dll과 GodotSharp.dll을 추출하고 동일 CI 팩의 브라우저 호스트에서 같은 Batch 메서드를 호출했다.
GE 씬을 실행하지 않은 세 번의 직렬 합계는 7,300 / 7,003 / 6,921 ms, 병렬 합계는 1,768 / 1,773 / 1,900 ms였다.
브라우저 호스트의 실행 스레드와 네이티브 빌드, 완료 대기 방식(Thread.Join)이 달라 두 환경의 차이를 GE 오버헤드로 환산할 수 없다.

## .NET 11 전투 부하 측정

YangVil의 stage_1_1 자동 전투로 60회 예열한 뒤 시드 42와 43으로 각각 500회씩 실행했다.
매번 30,000스텝과 1,000승을 확인했다. 각 값은 프로세스를 새로 시작한 3회의 중앙값이다.
2스레드 열은 독립된 전투 묶음을 동시에 실행한 전체 시간이다. GE에서는 스레드 생성과 다음 프레임의 완료 확인까지 포함한다.

| 웹 구성 | 직렬 ms | 2스레드 ms | 관리 힙 MiB | Gen 0 횟수 | Wasm 용량 MiB | 렌더러 최대 관측 MiB | Wasm + PCK MiB |
|---|---:|---:|---:|---:|---:|---:|---:|
| Mono 단일 Release | 866 | — | 3.23 | 42 | 158.00 | 456.96 | 62.25 |
| Mono 멀티 Release | 1058 | 744 | 3.28 | 42 | 191.19 | 497.65 | 57.53 |
| CoreCLR 단일 Release | 4926 | — | 2.27 | 210 | 196.44 | 448.78 | 59.40 |
| CoreCLR 멀티 Release | 빌드 실패 | — | — | — | — | — | — |
| Mono 단일 Debug | 2013 | — | 3.24 | 43 | 191.75 | 472.14 | 79.18 |
| Mono 멀티 Debug | 2172 | 1366 | 3.28 | 43 | 191.75 | 575.01 | 73.61 |
| CoreCLR 단일 Debug | 5179 | — | 2.18 | 207 | 263.94 | 499.82 | 76.11 |
| CoreCLR 멀티 Debug | 빌드 실패 | — | — | — | — | — | — |

CoreCLR 멀티 두 구성은 GE의 .NET 11 구성 검사에서 중단됐다. 별도 네이티브 링크 실험에서도
wasm-ld가 namespaceutil.cpp.o의 atomics 또는 bulk-memory 기능 누락을 보고하며 공유 메모리 링크를 거부했다.

웹은 GE deff904404, SDK 11.0.100, Windows Chromium 159.0.8154.6, WebGL 소프트웨어 렌더링을 사용했다.
관리 힙은 직렬 종료 직후 강제 수집 없이 읽었다. Gen 0 횟수는 예열 이후 직렬 구간의 차이다.
렌더러 작업 집합은 약 70ms 간격으로 측정해 짧은 피크를 놓칠 수 있다. 파일 합계는 압축 전이며 JS는 제외했다.
Mono 단일 Release 직렬은 789~1231ms, 멀티 Release 병렬은 540~893ms로 범위가 겹친다.
실제 프레임 시간과 입력 지연은 별도로 검증해야 한다.

## CoreCLR 12 멀티스레드 실험 결과

[실험용 런타임](https://github.com/dotnet/runtime/pull/139689)을 GE 0699b80cf에 연결하고 위와 같은 게임을 실행했다.
Debug와 Release에서 .NET 12.0.0-ci, 공유 메모리, 관리 스레드 3과 4, 직렬·병렬 전투 결과 일치를 각각 3회 확인했다.
Debug 콘솔에는 브라우저 메인 스레드 차단 경고가 남았다.

| GE 구성 | 직렬 ms | 2스레드 ms | 관리 힙 MiB | Gen 0 횟수 | Wasm 용량 MiB | 렌더러 최대 관측 MiB | Wasm + PCK MiB |
|---|---:|---:|---:|---:|---:|---:|---:|
| CoreCLR 12 멀티 Release | 3700 | 2184 | 1.10 | 174 | 265.31 | 712.41 | 78.46 |
| CoreCLR 12 멀티 Debug | 3849 | 3057 | 1.23 | 172 | 288.94 | 773.86 | 94.10 |

### 동일한 워커 수로 Release 재비교

위 Mono 측정은 Emscripten 워커 8개를 사용했다. 직접 비교를 위해 양쪽 모두 Emscripten 16개와 Godot 4개로 맞추고
실행 순서를 바꿔 가며 각각 3회 다시 측정했다. [개별 측정값](dotnet-web-release-trials.csv)을 함께 제공한다.

| 구성 | 직렬 ms | 2스레드 ms | 관리 힙 MiB | 렌더러 최대 관측 MiB | Wasm 파일 MiB | PCK MiB |
|---|---:|---:|---:|---:|---:|---:|
| Mono 11 멀티 | 792 | 627 | 3.28 | 539.22 | 49.98 | 7.55 |
| CoreCLR 12 멀티 | 3786 | 3204 | 1.10 | 746.10 | 49.55 | 28.91 |

CoreCLR 12는 같은 런타임의 직렬 실행보다 병렬 시간이 15% 줄었지만 Mono 병렬 실행의 5.11배가 걸렸다.
직렬 종료 시 관리 힙은 2.18MiB 작았고 렌더러 최대 관측값은 206.88MiB 컸다. 관리 힙은 수집 시점에 따라 달라진다.
CoreCLR 12는 트리밍을 켜면 GodotSharp의 GetScheduledTasks와 CopyTo 구현이 빠져 로드에 실패했다.
그래서 실험판에서는 트리밍을 껐다. 파일 크기와 메모리에는 이 차이도 반영된다.
CoreCLR 12의 병렬 시간은 첫 측정과 재측정 사이에 차이가 컸다. 두 측정 모두 Mono 쪽이 빨랐으며 배수는 이 게임과 환경에 한정한다.

### GE 내보내기 개선 실험

실험용 CoreCLR 12에서 Web 내보내기 프리셋의 `dotnet/web_coreclr12_referenced_only`를 켜면
GE가 게임과 라이브러리의 어셈블리 참조를 따라가며 필요한 프레임워크 DLL을 찾는다.
System.Private.CoreLib은 항상 포함하며 선택한 DLL 안의 메서드는 그대로 유지한다.
기존 편집기에서는 GodotTools를 다시 빌드해야 한다. 웹 템플릿은 그대로 사용한다.

기본값은 꺼짐이다. 문자열로 Assembly.Load를 호출하거나 플러그인이 실행 중에만 요청하는 DLL은 정적 참조에서 빠질 수 있다.
이런 게임은 전체 포함을 유지하거나 해당 기능을 실제 브라우저에서 검증한 뒤 적용한다.

같은 Wasm 바이너리와 워커 설정에서 YangVil의 프레임워크 DLL은 180개에서 40개로 줄었다.
[개별 측정값](dotnet-web-compact-trials.csv)은 각 구성의 전투 1,000회 실행을 3번씩 기록한 것이다.

| 구성 | 옵션 | PCK MiB | Wasm 용량 MiB | 렌더러 최대 관측 MiB | 직렬 ms | 2스레드 ms |
|---|---|---:|---:|---:|---:|---:|
| Release | 끔 | 28.91 | 265.31 | 712.41 | 3700 | 2184 |
| Release | 켬 | 17.90 | 242.12 | 623.54 | 3657 | 2128 |
| Debug | 끔 | 28.92 | 288.94 | 773.86 | 3849 | 3057 |
| Debug | 켬 | 17.91 | 265.69 | 684.04 | 3694 | 2122 |

Release PCK는 38.1% 작아졌다. 렌더러 메모리는 실행별 편차가 있고 처리 시간 측정 범위도 겹친다.
이 옵션은 배포 크기를 줄일 때 권장한다. 전투 연산 속도가 일관되게 개선되는지는 추가 검증이 필요하다.

## Windows 로컬 참고값

| Windows x64 CoreCLR 11.0.0 | 직렬 ms | 2스레드 ms | 관리 힙 MiB | 최대 작업 집합 MiB |
|---|---:|---:|---:|---:|
| GE 편집기 헤드리스 Debug | 75 | 61 | 13.43 | 173.78 |
| 같은 Debug에서 C# 최적화 켬 | 74 | 75 | 13.38 | 174.40 |
| 전투 전용 실행 파일 Debug | 69 | 36 | 9.52 | 49.33 |
| 전투 전용 실행 파일 Release | 66 | 31 | 9.50 | 50.91 |

로컬 GE는 bf0dc70dc 편집기의 프로젝트 실행이며 coreclr.dll 로드를 확인했다.
전투 전용 실행 파일은 같은 게임 소스와 TSV 26개를 사용한 프레임워크 종속 빌드로 Thread.Join으로 완료를 기다렸다.
로컬 측정에는 Windows 내보내기 템플릿과 GPU 렌더링 비용이 빠져 있다.
브라우저 렌더러와 로컬 프로세스는 포함하는 구성 요소가 다르므로 작업 집합 차이를 런타임 고유 비용으로 해석할 수 없다.

## 웹 전투 실험에서 문자열 키와 캐시의 영향

[CoreCLR 브라우저 스레드 실험안](https://github.com/dotnet/runtime/pull/139689)은 전용 Worker에서 Emscripten을 시작하고 별도 pthread에서 관리 코드 Main을 실행한다. GE는 자체 네이티브 호스트를 쓴다. 이 비교에는 SDK 11로 컴파일한 게임과 실험안의 커밋 `9d0fe6aa`에서 가져온 CoreCLR을 사용했다. PCK의 프레임워크 DLL 180개가 CI 팩과 바이트 단위로 일치했다. 내보내기에서 교체 대상에서 제외한 JavaScript interop DLL은 검증 범위 밖이다. 실행 중 CoreLib과 LINQ 버전은 모두 12.0.0.0이었다.

YangVil 진단 복사본의 `Db.Row`에서 인덱스 키만 `table + "." + keyColumn`에서 `(table, keyColumn)`으로 바꿨다. 두 필드는 이미 문자열이다. 원본 버퍼의 일부를 키로 찾을 때는 [.NET 9부터 제공하는 GetAlternateLookup](https://learn.microsoft.com/en-us/dotnet/core/whats-new/dotnet-9/libraries)으로 부분 문자열 생성을 피할 수도 있다.

Windows Chromium 159, GE 웹 Release MT에서 각 구성마다 브라우저를 세 번 새로 열고 매번 6회 측정했다. 회당 시드 42와 43으로 각각 250전을 순차 실행했다. 첫 회와 Db 인스턴스를 교체한 네 번째 회를 제외하고 브라우저별 중앙값을 구한 뒤 세 중앙값의 중앙값을 표시했다. 할당량은 현재 관리 스레드의 누적 할당 바이트이며 상주 메모리와 구분한다.

| 런타임 | 인덱스 키 | 500전(ms) | 할당량(MB) | GC.CollectionCount(0) 변화 |
|---|---|---:|---:|---:|
| CoreCLR 12 CI | 문자열 | 1952 | 15.52 | 95 |
| CoreCLR 12 CI | 튜플 | 1918 | 11.50 | 70 |
| Mono 11 | 문자열 | 383 | 21.47 | 20.5 |
| Mono 11 | 튜플 | 375 | 17.13 | 16.5 |

72회 모두 회당 15,000스텝과 500승을 확인했다. 기존 문자열 키로 첫 회와 마지막 회의 중앙값은 CoreCLR 1962→1882ms, Mono 448→381ms였다. 튜플 키로 할당량은 감소했지만 시간 차이는 실행 간 변동 범위에 있다. 이 실험으로 제네릭 전반의 비용이나 GC 정지 시간을 추정할 수 없다. 실제 전투 장면의 프레임 시간과도 별개다.

<a id="runtime-isolation"></a>

## 엔진을 제외한 브라우저 런타임 비교

Windows Chromium 159에서 각 팩의 dotnet.js와 dotnet.native.wasm으로 같은 Probe.dll을 직접 실행했다. GE, 게임, 렌더링, DB는 포함하지 않았다. SDK 11.0.100의 Roslyn으로 net11.0 참조 어셈블리를 사용해 최적화를 켰다. DLL의 SHA-256은 `0aa7087f602aad1d71dc391ef90448f7f3de8130d8fc0e61c8b9f661a1b555c3`이다.

아래 값은 루프를 포함한 반복당 ns다. ST와 MT는 런타임 팩의 스레드 지원 구성이며 각 루프는 직렬이다. 항목별로 2만 회 예열 후 15만 회씩 5번 측정한 중앙값을 구하고 새 브라우저 3개의 중앙값을 취했다. Mono MT의 traces 끔 열은 Jiterpreter의 enableTraces가 0인 대조군이다. 기본 MT에서는 1이었고 enableInterpEntry와 enableJitCall은 두 구성 모두 0이었다.

| 연산 | Mono 11 ST | CoreCLR 11 ST | Mono 11 MT | Mono 11 MT traces 끔 | CoreCLR 12 CI MT |
|---|---:|---:|---:|---:|---:|
| 인덱스 누적 루프 | 11.9 | 36.0 | 3.6 | 3.6 | 42.5 |
| int 반환 | 19.6 | 53.1 | 8.8 | 8.6 | 58.5 |
| T 반환 (int) | 19.8 | 52.7 | 8.8 | 8.7 | 59.7 |
| string 반환 후 Length | 32.0 | 82.3 | 13.0 | 12.9 | 85.7 |
| T 반환 후 Length (string) | 32.5 | 87.0 | 12.8 | 13.0 | 85.8 |
| typeof(T) 반환 후 string 타입 비교 | 32.5 | 468.7 | 14.2 | 16.8 | 147.5 |
| 구체 클래스 호출 | 31.6 | 64.1 | 12.6 | 11.9 | 68.2 |
| 인터페이스 호출 | 29.2 | 67.1 | 15.3 | 15.1 | 71.8 |
| string.Equals ordinal | 12.2 | 1623.6 | 12.9 | 62.7 | 1542.5 |
| string.GetHashCode | 230.6 | 4142.4 | 72.4 | 73.6 | 4106.3 |
| Dictionary 정수 키 | 61.4 | 710.9 | 40.2 | 46.2 | 701.2 |
| Dictionary 문자열 키 | 190.7 | 4682.5 | 109.9 | 168.7 | 4567.2 |
| EqualityComparer&lt;string&gt;.Default.Equals | 47.2 | 1820.7 | 35.5 | 69.6 | 1702.9 |
| byte[32] 생성 후 Length | 14.3 | 47.4 | 15.5 | 15.2 | 47.1 |

입력은 i & 255로 순환했다. 문자열은 battle_enemy_000부터 battle_enemy_255까지 16자이며 비교와 조회에는 내용이 같은 별도 객체를 썼다. 조회는 모두 성공한다. 반환 메서드와 호출 비교 대상에는 NoInlining을 지정했다. 배열 생성 외 측정 구간의 현재 스레드 관리 할당량은 모두 0이었다. 문자열 해시 단독 측정과 Dictionary 내부 해시 경로는 다를 수 있다.

두 CoreCLR 팩에서 Vector128.IsHardwareAccelerated는 false, 두 Mono 팩에서는 true였다. [실험 커밋의 인터프리터](https://github.com/dotnet/runtime/blob/9d0fe6aa2fc13c3ef7a13d2b2564629e00286e92/src/coreclr/interpreter/intrinsics.cpp#L87-L105)는 이 속성을 false로 처리한다. 이 비교는 SIMD의 기여도와 GE 호스트의 추가 비용을 분리하지 않는다. [런타임 팀의 성능 추적 이슈](https://github.com/dotnet/runtime/issues/122464)도 참고할 수 있다. 단순 제네릭 호출의 추가 비용은 작았고 문자열 연산에서 큰 차이가 재현됐다. 이 비율을 전투 전체나 데스크톱 JIT 성능에 적용할 수 없다.

### 후속 검증과 판정 기준

[실행별 중앙값 CSV](dotnet-web-runtime-trials.csv)와 [GE 개발 TODO](../TODO.md)를 함께 관리한다. CSV의 각 값은 한 브라우저에서 측정한 5회 중앙값이다. 구성별 세 값의 중앙값을 위 표에 표시했다.

- **문자열** — Mono 11 MT의 트레이스를 끄면 동일 내용 비교가 12.9ns에서 62.7ns로 늘었다. CoreCLR 12 MT는 1542.5ns였다. 두 구성의 차이가 남으므로 문자열 길이, 불일치 위치, 벡터 가속을 각각 분리해 측정한다. SIMD 지원 플래그만 강제로 바꾸면 지원하지 않는 명령 경로에 진입할 수 있다.
- **제네릭** — CoreCLR 12 MT에서 int 반환은 58.5ns, 같은 값을 반환하는 제네릭 메서드는 59.7ns였다. 타입 조회가 필요한 호출과 단순 반환을 구분한다. CoreCLR 11 ST와 12 MT는 버전과 스레드 구성이 함께 달라 버전 효과를 따로 계산할 수 없다.
- **게임 영향** — 같은 입력으로 독립 실행과 GE 실행을 비교한다. 변경 전후에 전투 결과와 스텝 수를 확인하고 처리량, 프레임 간격, GC 정지 시간을 따로 기록한다. 현재 자료는 특정 연산이 전투 시간에서 차지하는 비중을 보여주지 않는다.

<a id="binding-probe"></a>
### GE 1.5.0 바인딩 변경과 런타임 대조

StringName과 NodePath는 첫 변환에서 네이티브 표기를 읽고 객체가 살아 있는 동안 결과를 보관한다. 객체마다 참조 슬롯을 하나 쓰고, 변환한 문자열의 수명이 길어질 수 있다. 해제 시 참조를 지운다. 기존 Windows 1.3.1 호스트에서 관리 DLL만 교체한 대조 실험이다. [검사 스크립트](../misc/scripts/agent_tests/NativeTextProbe.cs)로 한글과 이모지가 포함된 같은 객체를 예열 후 10만 번 읽었다. 세 번의 중앙값은 StringName 20.963 → 0.656 ms, NodePath 36.808 → 0.677 ms였다. 각 관리 할당은 20,800,000 → 0바이트였고 해제 후 빈 문자열을 확인했다.

[세부 연산](dotnet-web-runtime-detail.csv)은 Windows Chrome 159에서 Mono 11 MT와 CoreCLR 12 MT 순으로 비교했다. 브라우저 3회, 예열 3천 회, 1만 5천 회씩 3세트의 중앙값이며 단위는 ns다. 29개 연산의 검증값이 일치했고 측정 구간의 관리 할당은 0이었다.

| 연산 | Mono | CoreCLR |
|---|---:|---:|
| 16자 별도 객체 동일 내용 | 10.3 | 1521 |
| 첫 글자 불일치 | 7.7 | 474 |
| 끝 글자 불일치 | 10 | 1481.7 |
| 해시 | 73.3 | 4006.3 |
| 직접 / 인터페이스 호출 | 13.3 / 15.7 | 68.7 / 71 |
| NoInlining / AggressiveInlining | 9.3 / 4 | 57 / 58.3 |

32개 키에 해시 x & 7을 적용하고 성공과 실패 각 32회에서 두 런타임 모두 해시 64회, 비교 208회였다. typeof(T) 참조형 / 값형 최초 호출은 각각 15.104 / 4.864 µs와 25.344 / 14.592 µs, 두 번째 5만 회 구간은 10.4 / 10.1 ns와 123.5 / 130.69 ns였다. 최초 단일 호출은 편차가 크다. [런타임 소스](https://github.com/dotnet/runtime/blob/9d0fe6aa2fc13c3ef7a13d2b2564629e00286e92/src/coreclr/vm/interpexec.cpp#L1211-L1276)의 캐시 적중 횟수와 실제 인라인 여부는 측정하지 못했다.

동일 CoreCLR 팩과 게임 DLL의 독립 호스트 / GE 1.4 실험 호스트는 1천 전투 3만 단계 1천 승으로 일치했다. 직렬 7003 / 3679 ms, 작업자 둘은 1773 / 2279 ms였다. 호스트의 렌더링 조건이 달라 차이를 바인딩 비용으로 특정할 수 없다. [GC 기록](dotnet-web-gc-trials.csv)은 브라우저별 6회 중 초기화와 DB 교체 회차(0, 3)를 제외했다. 500전투 1만 5천 단계의 중앙값은 Mono 390.85 ms, CoreCLR 1987.62 ms였다. CoreCLR의 GC 정지는 8.37 ms(0.42%)였다. Mono의 API 보고값 0은 정지가 없었다는 보장이 없다. 이 대조군은 새 바인딩의 전투 성능을 측정하지 않았다.


### GE 1.5.0 Mono 웹 검증

[측정값](mono-1.5.0.csv)은 Windows의 Chromium 159에서 각 조합을 별도 브라우저로 세 번 실행한 결과다. 첫 게임 측정 지점까지의 경과 시간, 마지막 Wasm 선형 메모리 크기, 렌더러 RSS 최고값은 각각 다른 지표다. 렌더러 RSS에는 그래픽·브라우저 비용이 포함된다. 대기 상태의 60프레임 중 최대 간격과 전투 처리 시간은 따로 측정했다. 전투는 500회씩 여섯 묶음을 직렬로 실행했다. 첫 묶음과 DB를 새로 생성한 네 번째 묶음을 제외한 중앙값을 사용했다. 멀티스레드 프리셋의 Emscripten 풀 크기는 16, Godot 풀 크기는 4다.

| Mono | 시작 ms | Wasm MiB | 렌더러 최고 RSS MiB | 500전투 ms |
|---|---:|---:|---:|---:|
| mono-mt-debug | 2588.0 | 191.8 | 580.0 | 1030.6 |
| mono-mt-release | 2206.0 | 191.2 | 588.4 | 390.0 |
| mono-st-debug | 2520.0 | 191.8 | 539.7 | 1219.9 |
| mono-st-release | 2191.0 | 158.0 | 448.1 | 378.8 |

각 묶음은 15,000단계와 500승을 기록했다. SQLite는 한글과 이모지를 저장하고 연결을 닫은 뒤 다시 읽었다. 이 결과는 같은 입력을 처리하는 비용을 비교하며, 병렬 전투의 가속비나 실기기 프레임 속도를 예측하지 않는다.
