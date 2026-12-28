# GE 개발 TODO

<a id="ge177-next"></a>

## GE 1.7.7 검증 및 다음 과제

- [x] [위치 처리 432개 표본](patches/ge-1.7.7-node-batches.csv)에서 GD·C# 개별·C# 일괄의 시간과 C# 관리 할당을 비교했다.
- [x] [냥빌 두 웹 빌드](patches/yangvil-177.md)의 마을·전투를 각각 3회 검증하고 Chrome 전용 메모리와 그리기 간격을 기록했다.
- [x] GDX로 냥빌의 C# 화면 5개와 팝업 3개를 확인하고, 43px로 줄인 상점 버튼 사본이 44px 기준에서 검출되는지 검사했다.
- [ ] 단일 노드에 즉시 쓰고 읽는 경로에서 수신자 검사, 네이티브 진입과 엔진 내부 처리 시간을 분리하고 GD와 재측정한다.
- [ ] 냥빌 전투에서 C# 업데이트, 노드 동기화, 그리기 제출 및 GPU 대기 시간을 각각 측정한다. 같은 리플레이에서 일괄 호출 적용 전후를 비교한다.
- [ ] 냥빌의 Chrome 전용 메모리 차이 158.9MiB를 브라우저 프로세스, Wasm 선형 메모리, 관리 힙과 그래픽 리소스로 구분한다. 서로 포함되는 값을 합산하지 않는다.
- [ ] 대표 속성 검사를 넘어 생성된 접근자의 타입별 읽기·쓰기, 콜백 재진입 및 해제 이후 오류 경로를 자동 검사한다.

## GE 4.8.0-1.5.0 통합 배포

[통합 변경 목록](ENHANCED_HISTORY.md#480-150--2026-12-25) · [빌드와 공개 순서](BUILDING.md#5-릴리스-관리자)

- [x] 이전 태그와 초안을 대조했다. 1.2.0 이후 에디터와 C# 1.3.0의 커밋이 다르고 일반 템플릿은 1.2.0에 남았다. C# 1.3.1 초안은 macOS 키트가 빠졌다. 미공개 1.4.0 변경을 1.5.0에 포함한다.
- [x] 최적화 검증 후 DeukBuilder로 에디터 5개, 웹 템플릿 4개, C# 템플릿 4개와 키트 3개를 같은 버전으로 빌드한다.
- [x] 설치와 내보내기, 웹 시작, SQLite, 저장 복원, GDX C# 비동기 미리보기를 검사하고 공개 후 태그와 커밋을 다시 확인한다.

## GE 1.7.7 속성 일괄 처리

- [x] 값 타입 속성 2,960개 접근 함수 생성 및 바인딩 서명 16,773개 검사. Mono 웹 Release 단일·멀티 각각 3회 대표 속성, 잘못된 타입, 콜백 중 해제 검사 통과. 두 구성에서 이전 DLL 거부 확인.

## GE 1.7.6 노드 일괄 처리

- [x] 2D·3D 위치와 변환의 일괄 처리, 재진입에 의한 노드 해제 검사, Node2D 이동 시 행렬 보존 및 Mono 웹 Release 검증. [사용법과 실측](patches/ge-1.7.6-node-batches.md)

## GE 1.7.4 노드 접근

- [x] Node2D 10개·Node3D 24개 접근자에 캐시된 C++ 호출을 연결하고 Mono 웹 Release 두 종류에서 직접 호출과 일반 경로를 교차 검증했다. [동일 빌드 비교](patches/ge-1.7.4-node.md)

## GE 1.7.3 API 호출 경로

- [x] 값 형식·열거형·RID 호출 13,288개에 직접 ptrcall 생성. 공통 호출의 중복 수신자 검사 제거.
- [x] Windows 편집기 서명 16,773개 및 Mono 웹 Release 두 종류 검증. [비교표 및 적용 범위](patches/ge-1.7.3-dispatch.md)

## GE 1.7.0 C# 버전 분리

- [x] Mono 웹 4종에서 정상 실행과 잘못된 패키지 3종 차단을 검증했다(16/16). [GD와 C# 비교](patches/ge-1.7-web.md)

- [x] 편집기, SDK, NuGet 패키지와 API DLL 버전을 함께 올리고 1.6.0 DLL의 일반 참조와 이름을 바꾼 참조를 차단했다.
- [x] 1.7.0으로 등록한 .NET 브리지 지문을 다른 규격에 재사용하면 버전 생성 단계에서 거부한다.

## GE 1.6.0 C# 바인딩 개선 및 검증 기록

`python misc/scripts/audit_dotnet_bindings.py` 실행 후 `bin/interop-audit/bindings.tsv`에서 생성 호출 위치를, `patterns.tsv`에서 추가 검토 후보를 확인한다. 성능과 관리 할당은 [Windows 측정 기록](patches/dotnet-binding-audit.md#integrated-windows-check)에서 확인한다.

### 현재 프레임 및 객체 수명 검증

[검사 범위와 재현 명령](patches/engine-dispatch-review.md#native-frame-lifecycle-and-mono-matrix-checks). 아래 과거 버전의 완료 표시와 현재 변경분의 검증은 별도로 관리한다.

- [x] 처리 그룹과 지연 호출 인자 회수, 그룹 이동, 중복 삭제와 삭제 취소 후 재등록, 입력 도중 제거·비활성화 검사
- [x] 렌더 제출 번호별 콜백, 재등록, 분리 렌더 스레드 장치 반환, Vulkan 일반·분리 모드 2D 및 3D 픽셀 검사
- [x] 뷰포트 타임스탬프 수명, 캔버스 조회, 화면 전송 목록, 3D 가시성 마스크 조회 경로 수정
- [x] Mono browser-wasm 독립 실행에서 2D·3D 변환과 투영 행렬 성분, 동일 버퍼, 역방향 곱셈 검사
- [x] Mono 웹 엔진 bfcdfdf29a와 반환형 수정 DLL(239개 호출) 단일·멀티 스레드 × 디버그·릴리즈 4종에서 C# 연동, 2D·3D 픽셀, 객체 해제 및 런타임 초기화 누락 검사 통과. [검증 조건](patches/engine-dispatch-review.md#integrated-mono-web-frame-check)
- [ ] 렌더 및 객체 수명 검토가 끝난 뒤 Mono만 대상으로 성능과 메모리 측정. Windows 에디터의 CoreCLR 기록은 적용하지 않는다.

### 이번 소스 변경 · [GE 버전별 GDScript 및 C# 비교](patches/dotnet-binding-audit.md#ge-language-comparison)

- 인스턴스 추적은 GDScript의 SelfList, 바인딩 보관은 WorkerThreadPool의 페이지 할당 HashMap을 적용했다. 생성 실패 시 삭제된 인스턴스에 접근하지 않고 재진입으로 교체된 인스턴스를 보존한다.
- 네이티브 클래스 이름과 생성자를 재사용한다. 메서드·신호 키는 소유 테이블의 StringName 식별자를 빌려 쓰며, 재로드할 때 호출 테이블을 먼저 비운다. 자주 쓰는 훅 7개를 등록할 때 찾는다.
- 메타데이터는 C++ 소유 컨테이너에 직접 기록한다. 재로드 중 속성 사전을 유지하며, 프로퍼티 검증이 없으면 사전 변환을 생략한다.
- 네이티브 콜백 3종, 사전 순회·복사 버퍼, 작업 큐의 저장소를 재사용한다. 신호 완료와 대기 등록이 겹치거나 종료 중 Send가 대기하는 경로를 수정했다.
- 클로저 필드·생성자 타입·상속 RPC 정보를 재사용한다. 콜백 바이트 배열 복사와 문자열 검색·이스케이프·유사도 계산의 중간 문자열을 제거했다.

아래 완료 표시는 이전 소스에 대한 기록이다. 현재 변경의 검증 상태는 하단 배포 조건을 따른다.

### 수명과 메모리

- [x] Array, Dictionary, StringName, NodePath, Variant 중복 해제 예외를 재현하고 한 번만 등록을 해제하도록 수정했다.
- [x] 소유권을 공유하는 Variant 복사본은 원본 해제 후 Nil을 읽는다. 캐시된 Obj와 네이티브 복사도 검사했다.
- [x] 등록 토큰을 종류별 최대 256개까지 재사용한다. 종료 시 GodotObject부터 해제하고, 잠금 밖에서 Dispose를 호출한다. 512개 배열을 중복 해제한 뒤 토큰 재사용을 검사했다.
- [x] CustomGCHandle 등록 실패 시 핸들을 반환한다. 추적 대상이 없으면 해제 잠금을 건너뛴다. 언로드와 핸들 해제가 겹치는 경우를 검사했다. GodotObject의 중복 해제 진입도 차단했다.
- [x] CowData에서 용량을 바이트로 환산하기 전에 넘침을 확인한다. 패딩 유무에 따른 0바이트 재할당과 실패 시 기존 버퍼 보존을 네이티브 검사기로 확인했다.

### 반복 호출과 데이터 변환

- [x] 변경 가능한 사전은 기존 foreach의 실시간 갱신 규칙을 유지한다. 일괄 처리 시 CopyTo(Span)으로 스냅샷을 받아 재사용한다. 읽기 전용 사전은 한 번의 순회로 키와 값을 확보한다.
- [x] 인자 2~14개인 고정 호출 4,805곳은 크기가 고정된 인라인 포인터 테이블을 사용한다. 가변 호출 36곳과 Callable은 인자와 포인터를 한 버퍼에 넣는다. 0~65개 인자, 중첩 호출, 잘못된 인덱스를 검사했다.
- [x] 배열 입력 변환 706곳, 문자열 입력 1,268곳, 객체 복원 914곳의 공통 진입점을 점검했다. 참조 배열 네 종류의 중간 래퍼를 제거하고 빈 문자열 변환을 생략했다. 소유 배열을 반환하는 기존 API는 복사를 유지한다.
- [x] 생성자 인수가 없으면 변환 준비를 생략한다. 값으로 전달하는 bool과 -1~255 범위의 int만 박싱 결과를 공유한다. 다른 타입은 호환 경로를 유지한다.
- [x] 콜백 복원은 호출 목록 단위로 어셈블리 목록을 공유하고 선언 타입별 마지막 메서드의 이름·플래그·반환형·매개변수를 대조한다. 클로저 생성자도 약한 키로 캐싱한다.
- [x] C++에서 프로퍼티 조회 실패 후 메서드·신호 이름을 선형 탐색하던 경로를 인덱스로 교체했다. 동적 _Set 인수는 게임 코드가 저장할 수 있어 소유 복사본을 유지한다.
- [x] 메서드·시그널·RPC 등록은 네이티브 임시 컨테이너를 직접 사용한다. 레거시 기본값은 중간 사전을 만들지 않고 변환한 값만 해제한다.

기능 검사 명령은 `python misc/scripts/check_native_bindings.py bin/godot.windows.editor.x86_64.mono.console.exe --correctness-only`이다. 네이티브 테이블 232개와 일치하는 에디터 및 C# 어셈블리가 필요하다. 이전 템플릿과의 혼용을 피한다.

<!-- release-optimizations:start -->
## GE 1.8.0 C# 바인딩

- [x] [Windows 성능 비교](patches/ge-1.8.0-csharp.md)에서 셰이더 이름 재사용과 문자열 변환의 시간 및 관리 할당 확인
- [x] 유니코드 512건, 스칼라 경계값, 동적 이름 회수, 노드 삭제 후 중단 및 SDK 버전 불일치 검증

## C# 웹 런타임 성능

[측정 방법과 판정 기준](patches/dotnet-web-runtimes.md#runtime-isolation) · [실행별 결과](patches/dotnet-web-runtime-trials.csv)

### 확인 완료

- [x] GE와 게임을 제외하고 같은 DLL로 Mono와 CoreCLR의 문자열, 제네릭, 사전 조회, 호출 비용을 비교했다.
- [x] Mono MT의 트레이스를 끈 대조군과 각 런타임의 Vector128 가속 지원 상태를 확인했다.

- [x] 문자열 길이·불일치 위치·해싱, 사전 충돌, 호출 형태 및 제네릭 최초·반복 비용을 [추가 측정](patches/dotnet-web-runtimes.md#binding-probe)했다.
- [x] 독립 호스트와 GE의 전투 결과를 대조하고 GC 정지 시간을 기록했다. StringName과 NodePath 반복 변환의 관리 할당을 제거했다.


### GE 4.8.0-1.6.0 통합 검증

- [x] 에디터와 글루, SDK 재생성 후 바인딩 16,773개와 생성기 테스트 43개를 통과했다. 핸들·신호·큐·메모리 회귀, 생성자 실패 후 재생성 및 에디터 재로드 시 속성 보존을 확인했다.

- [x] Windows 헤드리스 전투에서 위치 쓰기, 콜백, 사전 순회를 차례로 추가했다. 최종 단계에서 프레임당 관리 할당은 760바이트 감소했고 프레임 간격은 약 6.90ms로 유지됐다.
- [x] 232개 슬롯 적용 후 Mono 웹 MT/ST × Debug/Release 각 3회 통과. SQLite 복원, 전투 2,880프레임과 메모리 측정 결과는 [검증 기록](patches/dotnet-binding-audit.md#mono-web-validation-after-the-binding-changes) 참조.
- [x] [aa58164687 웹 8개 구성 검증](patches/dotnet-binding-audit.md#browser-matrix)에서 시작 시간, 전투 시간, 유휴 프레임 간격, 메모리와 GC를 기록했다. 전투 중 프레임 검증은 별도 항목이다.
- [x] [프레임 대기와 할당](patches/dotnet-binding-audit.md#native-frame-scheduling-and-allocation-attribution)을 구간별로 기록하고, Windows 대기 초과 보정과 공통 지연 단위·기한 계산을 수정했다. 개별 프레임 지연은 여전히 발생할 수 있다.
- [x] [프레임 콜백과 시그널](patches/dotnet-binding-audit.md#frame-callbacks-and-signal-fan-out) 실행·중지, 구독 해제와 동시 대기 512개를 검증했다.
- [x] [노드 2,048개 순회](patches/ge-node-loop.csv)와 내부 처리 중 제거·추가, 비활성화, 신호 재진입을 검증했다.
- [x] [시그널 대기 할당](patches/ge-signal-waits.csv)을 연결과 완료로 분리했다. 발신자 해제 시 회수, 리로드 시 이전 대기 무효화와 신규 콜백 실행을 확인했다.
- [x] [전투 1,920프레임](patches/ge-final-frames.csv)과 별도 대기 진단에서 콜백 단계 P95와 대기 초과를 재검증했다. 일시적인 지연은 남는다.
- [x] [렌더링 9,600프레임](patches/ge-render-comparison.md)과 최신 GE 네이티브 API 역방향 매핑을 확인했다.
- [x] f7c920ba1e의 [Mono 웹 4종](patches/dotnet-binding-audit.md#mono-web-recheck-after-frame-and-signal-changes)에서 브라우저 12회, 신호 결과와 전투 2,880프레임을 검증했다. 멀티스레드 Debug 처리 시간과 단일 스레드 Release 최종 선형 메모리 증가도 기록했다.
<!-- release-optimizations:end -->

[보류한 CoreCLR 연구](patches/dotnet-binding-audit.md#deferred-coreclr-work)는 1.7.0의 빌드·배포 범위에서 제외한다.
