# Godot Enhanced C# 웹 런타임

이 문서는 GE 4.8 소스 빌드 기준이다. 기본 Mono는 스레드 사용 여부를 선택할 수 있다.
CoreCLR은 .NET 11의 단일 스레드 브라우저 런타임을 정적으로 연결하는 실험 기능이다.
두 템플릿은 각각 완전한 엔진이며 게임 하나에는 한 런타임만 들어간다.

## 빌드

[빌드 환경](../BUILDING.md)에서 C# 편집기와 웹 도구를 준비한다. .NET 11 SDK,
wasm-tools 워크로드와 활성화된 Emscripten 환경이 필요하다. 검증 조합은 .NET 11.0.100과 Emscripten 7.0.0이다.
편집기의 GodotTools도 같은 소스로 다시 빌드한다. 저장소 루트에서 실행한다.

```sh
dotnet workload install wasm-tools
python -m SCons platform=web target=template_release module_mono_enabled=yes dotnet_web_runtime=mono threads=yes dlink_enabled=no
python -m SCons platform=web target=template_release module_mono_enabled=yes dotnet_web_runtime=coreclr threads=no dlink_enabled=no
```

공통 중간 산출물을 사용하므로 한 작업 폴더에서는 순서대로 빌드한다.
별도 머신에서는 같은 커밋으로 나누어 빌드할 수 있다. SQLite가 필요하면 양쪽에
`module_sqlite_enabled=yes`를 추가한다. 디버그가 필요할 때 해당 명령의 target만
`template_debug`로 바꾼다. C# 모듈 이름은 두 경우 모두 mono다.

| 런타임 | bin 산출물 | 키트 파일 |
|---|---|---|
| Mono | godot.web.template_release.wasm32.mono.zip | web_release.zip |
| Mono 단일 스레드 | godot.web.template_release.wasm32.nothreads.mono.zip | web_nothreads_release.zip |
| CoreCLR | godot.web.template_release.wasm32.nothreads.coreclr.zip | web_coreclr_nothreads_release.zip |

## 패키지와 내보내기

`NO_UPLOAD=1 INCLUDE_CORECLR=1 bash misc/scripts/dotnet_kit.sh`로 양쪽을 묶는다.
CoreCLR 디버그도 필요하면 `INCLUDE_CORECLR_DEBUG=1`을 함께 설정한다.
기본 키트는 Mono다. 요청한 CoreCLR 템플릿이 없으면 패키징에 실패한다.
편집기와 키트를 설치하고 [웹 프로젝트 준비](dotnet-web-export.md)에 따라 net11.0과 Program.cs를 맞춘다.

1. Web 내보내기 프리셋을 런타임별로 복제한다. Mono는 Web Use Coreclr를 끄고 스레드에 맞는 템플릿을 선택한다.
2. CoreCLR은 Thread Support를 끄고 Dotnet → Web Use Coreclr를 켠다.
   Custom Template → Release에서 위 CoreCLR zip을 지정한다. 런타임 일치 검사는 파일명에 coreclr가 들어가는지 확인하므로 이름을 유지한다.
   디버그는 별도 Debug zip을 지정한다. 빌드 시 Mono AOT, 네이티브 NuGet 링크, 동적 확장을 함께 사용할 수 없다.
3. 각 프리셋을 서로 다른 디렉터리로 내보낸다. HTTPS 또는 localhost에서 실행한다.
   멀티스레드 Mono는 COOP same-origin, COEP require-corp 헤더를 설정한다.
4. 브라우저 콘솔의 버전 문자열에서 mono 또는 coreclr를 확인하고 C# 씬 진입과 입력을 확인한다.
   pack 버전 오류가 나면 편집기와 템플릿 버전을 대조한다. 템플릿만 교체하면 관리 DLL이 일치하지 않을 수 있어 다시 내보낸다.

CoreCLR 경로는 invariant globalization을 쓰며 진단 서버와 관리 Main 비동기 완료 처리는 지원하지 않는다.
프로젝트별 네이티브 호출과 구조체 반환은 별도 검증이 필요하다. 이 선택은 DLL 역컴파일 방지 기능을 제공하지 않는다.
