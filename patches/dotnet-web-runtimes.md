# Godot Enhanced C# 웹 런타임

이 문서는 GE 4.8 소스 빌드 기준이다. 기본 Mono는 스레드 사용 여부를 선택할 수 있다.
기본 CoreCLR 구성은 .NET 11의 단일 스레드 브라우저 런타임을 정적으로 연결하는 실험 기능이다.
각 템플릿은 완전한 엔진이며 게임 하나에는 한 런타임만 들어간다.

이미 편집기와 해당 버전의 웹 템플릿을 설치했다면 [게임 내보내기](#게임-내보내기)로 이동한다.

## 어떤 구성을 선택할까?

- **웹에서 전투나 경로 탐색을 독립적인 작업으로 나눌 수 있다면 Mono 멀티스레드**를 우선 검토한다. 아래 전투 실험에서는 같은 워커 수로 비교했을 때 병렬 실행이 가장 빨랐다.
- **병렬 작업이 없거나 메모리와 호스팅 제약이 크다면 Mono 단일 스레드**가 적합하다. 이 구성은 Wasm 용량이 가장 작고 교차 출처 격리 헤더가 필요 없다.
- **CoreCLR 12 멀티스레드는 호환성 시험용**으로 유지한다. GE 안에서 관리 스레드를 사용할 수 있고 이 전투의 관리 힙 관측값도 작았다. 전체 메모리와 실행 시간은 Mono가 유리했다. 게임 배포 기본값을 바꿀 근거는 없다.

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
| Mono | godot.web.template_release.wasm32.mono.zip | web_release.zip |
| Mono 단일 스레드 | godot.web.template_release.wasm32.nothreads.mono.zip | web_nothreads_release.zip |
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
