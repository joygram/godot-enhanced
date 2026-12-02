# 창 기억과 비율 맞춤 (display/window/size/remember, follow_content_aspect)

## 문제

- 창 = 프로젝트 기본 크기로 생성, 저장된 크기와 위치는 게임 스크립트가 메인 씬 로드 뒤 적용 → 스플래시 뒤 창이 튐
- 내용 비율 고정(content_scale_aspect = keep) 시 창과 비율이 달라 띠 발생 → 스플래시와 게임 화면 배율 다름

## remember

- 메인 창 크기, 위치, 모드 → `user://window_geometry.cfg` (변경 뒤 0.5초 안정 시 저장)
- `Main::setup` 이 창 생성 전에 읽어 생성 인자로 넘김 → 스플래시부터 저장된 자리
- 화면보다 큰 저장값 = 생성 직후 비율 유지 축소 (`_window_geometry_after_create`)
- 명령줄 창 옵션(`--resolution`, `--position`, `--screen`, 창 모드) 또는 `--script` 실행 = 기억을 쓰지도 덮어쓰지도 않음
- 최대화, 전체 화면 = 모드만 갱신, 창 크기 보존

## follow_content_aspect

- 루트 창 비율 고정 중 = 창 높이를 내용 비율에 맞춤 (가로 유지, 화면 넘으면 비율 유지 축소)
- 시점: 내용 배율 변경 즉시, 수동 크기 조절 0.5초 안정 뒤

## 공통

- 런타임에 설정을 false 로 = 일시 정지 (임시 창 크기 구간)
- 대상: 데스크톱 창 모드 게임 실행. 편집기, 임베드, headless, 모바일, 웹 제외
- 구현: `main/main.cpp` `_window_geometry_*`, `Main::iteration` 6프레임마다 확인

## 확인 (rpg2d, Windows 편집기 빌드)

- 1회차: 기본 540×960 → 9:18 적용 시 540×1080, 저장
- 2회차: 생성부터 540×1080 같은 자리, 24초 동안 변화 없음, 띠 없음
