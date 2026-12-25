# GE 개발 TODO

## GE 4.8.0-1.5.0 통합 배포

[통합 변경 목록](ENHANCED_HISTORY.md#480-150--2026-12-25) · [빌드와 공개 순서](BUILDING.md#5-릴리스-관리자)

- [x] 이전 태그와 초안을 대조했다. 1.2.0 이후 에디터와 C# 1.3.0의 커밋이 다르고 일반 템플릿은 1.2.0에 남았다. C# 1.3.1 초안은 macOS 키트가 빠졌다. 미공개 1.4.0 변경을 1.5.0에 포함한다.
- [x] 최적화 검증 후 DeukBuilder로 에디터 5개, 웹 템플릿 4개, C# 템플릿 4개와 키트 3개를 같은 버전으로 빌드한다.
- [x] 설치와 내보내기, 웹 시작, SQLite, 저장 복원, GDX C# 비동기 미리보기를 검사하고 공개 후 태그와 커밋을 다시 확인한다.

## GE 1.6.0 C# 바인딩 잔여 작업

기준 커밋은 `10a56645a0`이다. `python misc/scripts/audit_dotnet_bindings.py`가 생성하는 `bin/interop-audit/bindings.tsv`와 `patterns.tsv`에서 호출 위치를 확인한다. 아래 숫자는 정적 호출 위치 수다. 실행 빈도와 처리 시간은 아직 확인하지 않았다. 변환 종류별 집계는 중복될 수 있다.

### 수명과 메모리

- [x] `Array.Dispose()`를 두 번 호출해 등록 해제 예외를 재현했다. Array, Dictionary, StringName, NodePath, Variant의 공유 해제 객체에 일회성 해제 처리를 적용했다. 회귀 검사는 `NativeBindingProbe.CheckRepeatedDispose`에 있다.
- [ ] `Variant.Disposer`를 공유하는 구조체 복사본이 원본 해제 뒤에도 네이티브 주소를 갖는 경우를 검토한다. 중복 해제 검사와 해제 후 접근 검사를 분리한다.
- [ ] `DisposablesTracker`에서 래퍼별 WeakReference 생성과 ConcurrentDictionary 등록을 줄일 수 있는 내부 임시값을 분리한다. 종료 시 GodotObject 우선 해제 순서와 사용자 코드가 보관하는 값의 수명을 보존한다.
- [ ] `CustomGCHandle`에서 리로드가 켜진 경우의 Owners 잠금, 등록 중 실패, 언로드와 Free가 겹치는 경우를 확인한다. `GodotObject.Dispose`와 네이티브 콜백의 동시 접근도 포함한다.
- [ ] `Memory::alloc_static`과 `realloc_static`의 패딩 덧셈 경계, 실패 시 기존 버퍼와 통계 보존을 비정렬 경로에서도 검사한다.

### 반복 호출과 데이터 변환

- [ ] 변경 가능한 Dictionary 순회는 키를 복사하고 항목마다 값을 조회한다. 읽기 전용 경로와 달리 순회 중 삭제와 값 갱신을 반영해야 한다. 중첩 순회와 조기 종료도 확인한다.
- [ ] `bindings_generator.cpp`의 인자 2~14개 ptrcall 4,805곳에서 포인터 준비 비용을 검토한다. 스택 배열은 관리 힙 할당에 포함하지 않는다. 가변 인자 36곳은 별도로 보고 Callable의 두 임시 버퍼와 재진입 수명을 대조한다.
- [ ] 생성 코드에서 배열 입력 변환 706곳, 문자열 입력 변환 1,268곳, 객체 복원 914곳을 확인했다. 반환 배열 복사와 입력 변환을 분리하고, 소유권 이전이 없는 경로부터 기존 PackedArray 뷰와 StringName 재사용을 검토한다.
- [ ] `ScriptManagerBridge` 생성자 캐시는 값 형식 인수를 object 슬롯에 넣는다. 생성 코드에서 지원 가능한 직접 호출과 호환 경로를 분리하고 구조체·열거형 인수 및 예외 처리를 검사한다.
- [ ] `DelegateUtils` 복원 시 매개변수 Type 배열, GetMethod, Activator, 어셈블리 목록이 남는다. 등록·재로드 경로와 프레임 콜백을 분리하고 서로 다른 로드 컨텍스트에서 같은 이름의 타입을 검사한다.
- [ ] `CSharpInstanceBridge`의 동적 _Get/_Set은 이름과 값을 복사한다. 사용자 코드가 저장한 인수와 반환값을 조기 해제하지 않는 범위에서 생성된 접근자 사용처를 확대한다.
- [ ] `ScriptManagerBridge.UpdateScriptClassInfo`의 메서드·인수·시그널별 임시 컨테이너와 레거시 기본값 변환을 검토한다. 등록 시에만 필요한 작업은 프레임 경로와 별도로 관리한다.

기능 검사 명령은 `python misc/scripts/check_native_bindings.py bin/godot.windows.editor.x86_64.mono.console.exe --correctness-only`이다. 네이티브 테이블 231개와 일치하는 에디터 및 C# 어셈블리가 필요하다. 이전 템플릿과의 혼용을 피한다.

<!-- release-optimizations:start -->
## C# 웹 런타임 성능

[측정 방법과 판정 기준](patches/dotnet-web-runtimes.md#runtime-isolation) · [실행별 결과](patches/dotnet-web-runtime-trials.csv)

### 확인 완료

- [x] GE와 게임을 제외하고 같은 DLL로 Mono와 CoreCLR의 문자열, 제네릭, 사전 조회, 호출 비용을 비교했다.
- [x] Mono MT의 트레이스를 끈 대조군과 각 런타임의 Vector128 가속 지원 상태를 확인했다.

- [x] 문자열 길이·불일치 위치·해싱, 사전 충돌, 호출 형태 및 제네릭 최초·반복 비용을 [추가 측정](patches/dotnet-web-runtimes.md#binding-probe)했다.
- [x] 독립 호스트와 GE의 전투 결과를 대조하고 GC 정지 시간을 기록했다. StringName과 NodePath 반복 변환의 관리 할당을 제거했다.


### GE 4.8.0-1.6.0 Mono 웹 검증

- [ ] 전투 중 C++ 경계 호출을 단계별로 추가하고 바인딩 변경 전후의 프레임 간격과 할당량을 비교한다. 단독 측정으로 전투 개선 폭을 추정하지 않는다.
- [x] [aa58164687 웹 8개 구성 검증](patches/dotnet-binding-audit.md#browser-matrix)에서 시작 시간, 전투 시간, 유휴 프레임 간격, 메모리와 GC를 기록했다. 전투 중 프레임 검증은 별도 항목이다.
<!-- release-optimizations:end -->

### CoreCLR 웹 연구 보류

GE 1.6.0 웹 빌드, 내보내기, 배포 및 필수 검증에서 제외한다. 과거 비교 자료는 유지한다.

- [ ] .NET 12 WebAssembly 인터프리터에서 벡터 연산을 실제 SIMD 경로로 최적화한다. 스칼라 대조군과 결과 및 경계값을 검증한다. 지원하지 않는 연산의 가속 플래그를 켜지 않는다.
- [ ] 인터프리터의 반복 호출과 분기 비용을 줄이고, 동일 DLL과 입력에서 변경 전후 명령 수와 실행 시간을 비교한다.
- [ ] CoreCLR 인터프리터를 계측해 실제 SIMD 명령, 인라이닝과 호출 스텁의 명령 수, 제네릭 캐시 적중을 확인한다. 가속 구현 변경 시 스칼라 경로와 대조한다.
