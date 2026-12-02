# 부트 씬 (application/boot_splash/scene)

## 문제

- 창이 뜬 뒤 autoload 와 메인 씬 로드가 끝날 때까지 메인 스레드 정지 → 정지 화면, 창 무응답
- rpg2d 실측: 스플래시 17.4초 중 autoload 로드 16.5초, 메인 씬 0.9초
- 프로젝트 창 아이콘도 메인 씬 로드 뒤에 적용 → 그동안 엔진 아이콘

## 동작

- `application/boot_splash/scene` = 프로젝트의 첫 화면 씬
- `Main::start` 가 부트 씬만 트리에 넣고 반환 → 메인 루프가 스플래시 이미지 다음 프레임부터 그림
- autoload, 메인 씬 = 로더 스레드에서 로드, `Main::iteration` 머리의 `_boot_scene_step` 이 프레임마다 한 걸음
- 순서, 전역 등록, 트리 추가 시점 = 기존과 같음 (`_instantiate_autoload` 공용)
- 프로젝트 아이콘 = 부트 스플래시 직후 적용 (`_apply_project_icon`)

## 부트 씬 규약

- autoload 에 기대지 않음
- 루트 노드 선택 메서드: `_boot_progress(fraction)`, `_boot_finished()`
- 인자 3개 꼴 `_boot_progress(fraction, step, name)` = 지금 읽는 것 (step `autoload` 또는 `main_scene`, name = autoload 이름 또는 씬 이름)
- `_boot_finished` 있음 → 메인 씬 위에 남고 스스로 해제. 없음 → 엔진이 해제

## 엔진 기본 화면

- `application/boot_splash/show_progress` = 씬 없이 엔진 기본 부트 화면 (`BootScreen`, main.cpp)
- 구성: 스플래시 이미지(같은 배치, 필터, 배경색) + 진행 막대 + 막대 안 단계 글자(영문)
- 글자 크기 = 막대 폭에 맞춰 14에서 7까지 줄임
- `boot_splash/scene` 지정 시 = 앱 씬이 기본 화면을 덮어씀

## 진행 비율

- 읽은 리소스 수 / 지난 실행의 수 (`user://boot_scene.cfg`)
- 첫 실행 = 95% 로 수렴하는 곡선
- 까닭: autoload 하나가 프로젝트 대부분을 끌어와 항목 수 기준은 한 값에 멈춤

## 부트 화면을 못 쓰는 실행 (--script)

- 스크립트는 전부 읽힌 뒤 돌아야 함 → 로드는 전처럼 메인 스레드, 순서 그대로
- 대신 읽는 동안 창 유지: 리소스 하나, 스크립트 하나마다 `ResourceLoader::load_tick` → OS 이벤트 처리 + 스플래시에 진행 막대 다시 그림 (66ms 간격)
- 조건: 창 실행 + `boot_splash/scene` 또는 `show_progress` 지정
- 글자 없음 (막대만), Linux 는 이벤트 처리 없이 다시 그리기만
- rpg2d 검사 실행: 무응답 최장 17초 → 0.5초

## 적용 안 됨

- 편집기, 프로젝트 매니저, headless
- PackedScene autoload = 메인 스레드 로드 (순환 참조 처리 유지)
- 스레드 없는 웹 빌드 = 항목 하나를 읽는 동안 정지 (항목 사이에만 그림)

## 확인 (rpg2d, Windows 편집기 빌드)

- 창 무응답 최장 17초 → 1.2초
- 로드 중 부트 씬 연출과 진행 막대 표시, 게임 로딩 화면으로 넘어감
