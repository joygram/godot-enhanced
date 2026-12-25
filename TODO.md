# GE 개발 TODO

## GE 4.8.0-1.5.0 통합 배포

[통합 변경 목록](ENHANCED_HISTORY.md#480-150--2026-12-25) · [빌드와 공개 순서](BUILDING.md#5-릴리스-관리자)

- [x] 이전 태그와 초안을 대조했다. 1.2.0 이후 에디터와 C# 1.3.0의 커밋이 다르고 일반 템플릿은 1.2.0에 남았다. C# 1.3.1 초안은 macOS 키트가 빠졌다. 미공개 1.4.0 변경을 1.5.0에 포함한다.
- [x] 최적화 검증 후 DeukBuilder로 에디터 5개, 웹 템플릿 4개, C# 템플릿 4개와 키트 3개를 같은 버전으로 빌드한다.
- [x] 설치와 내보내기, 웹 시작, SQLite, 저장 복원, GDX C# 비동기 미리보기를 검사하고 공개 후 태그와 커밋을 다시 확인한다.

<!-- release-optimizations:start -->
## C# 웹 런타임 성능

[측정 방법과 판정 기준](patches/dotnet-web-runtimes.md#runtime-isolation) · [실행별 결과](patches/dotnet-web-runtime-trials.csv)

### 확인 완료

- [x] GE와 게임을 제외하고 같은 DLL로 Mono와 CoreCLR의 문자열, 제네릭, 사전 조회, 호출 비용을 비교했다.
- [x] Mono MT의 트레이스를 끈 대조군과 각 런타임의 Vector128 가속 지원 상태를 확인했다.

- [x] 문자열 길이·불일치 위치·해싱, 사전 충돌, 호출 형태 및 제네릭 최초·반복 비용을 [추가 측정](patches/dotnet-web-runtimes.md#binding-probe)했다.
- [x] 독립 호스트와 GE의 전투 결과를 대조하고 GC 정지 시간을 기록했다. StringName과 NodePath 반복 변환의 관리 할당을 제거했다.


### GE 4.8.0-1.6.0 CoreCLR 공개 전 필수 작업

- [ ] .NET 12 WebAssembly 인터프리터에서 벡터 연산을 실제 SIMD 경로로 최적화한다. 스칼라 대조군과 결과 및 경계값을 검증한다. 지원하지 않는 연산의 가속 플래그를 켜지 않는다.
- [ ] 인터프리터의 반복 호출과 분기 비용을 줄이고, 동일 DLL과 입력에서 변경 전후 명령 수와 실행 시간을 비교한다.
- [ ] CoreCLR 인터프리터를 계측해 실제 SIMD 명령, 인라이닝과 호출 스텁의 명령 수, 제네릭 캐시 적중을 확인한다. 가속 구현 변경 시 스칼라 경로와 대조한다.
- [ ] 전투 중 C++ 경계 호출을 단계별로 추가하고 바인딩 변경 전후의 프레임 간격과 할당량을 비교한다. 단독 측정으로 전투 개선 폭을 추정하지 않는다.
- [x] [aa58164687 웹 8개 구성 검증](patches/dotnet-binding-audit.md#browser-matrix)에서 시작 시간, 전투 시간, 유휴 프레임 간격, 메모리와 GC를 기록했다. 전투 중 프레임 검증은 별도 항목이다.
<!-- release-optimizations:end -->
