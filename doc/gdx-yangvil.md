# GDX UI 1.3.0 · YangVil C# 실습

[English](#english) · [게임 소스](https://github.com/joygram/yangvil-godot-csharp) · [검증한 예제 ZIP](https://github.com/joygram/yangvil-godot-csharp/archive/0b420b486afc6cb86ae3792307927423bb4eeb80.zip) · [게임 쪽 실습](https://github.com/joygram/yangvil-godot-csharp/blob/main/docs/gdx-tutorial.md) · [GDX UI 설명서](gdx-ui.md)

마을에서 상점 버튼을 누르면 구매 창이 열립니다. 이 과정을 실행 중인 Godot 컨트롤에서 측정하고, 메뉴 높이를 바꾼 결과를 검증합니다.

<img src="https://raw.githubusercontent.com/joygram/yangvil-godot-csharp/main/docs/gdx-shop.png" alt="냥빌의 상점 팝업과 하단 메뉴" width="270">

## 실행 환경

| 구성 | 역할 |
|---|---|
| [Editor 1.3.0](https://github.com/joygram/godot-enhanced/releases/tag/editor-4.8.0-1.3.0) | 프로젝트 실행기가 이 배포본에서 GDX CLI, 레이아웃 측정, 부품 분석 도구를 추출합니다. |
| [C# kit 1.2.0](https://github.com/joygram/godot-enhanced/releases/tag/dotnet-web-4.8.0-1.2.0) | Godot 4.8.0 .NET 에디터와 C# 웹 템플릿입니다. 실제 C# 게임은 이 키트로 실행합니다. |

그래픽 환경에서 Git, Node.js 22 이상, .NET 11 SDK를 준비합니다. 첫 실행에는 네트워크가 필요합니다. 다음 명령은 **게임 저장소**에서 실행합니다.

```sh
git clone https://github.com/joygram/yangvil-godot-csharp.git
cd yangvil-godot-csharp
npm run setup
npm run build
npm run import
npm run gdx -- ui inventory
npm run ui:lesson
```

## 한 화면에서 개선하기

1. 정적 목록에 `boot.tscn` 하나가 보입니다. [App.Go](https://github.com/joygram/yangvil-godot-csharp/blob/main/game/scripts/ui/App.cs)가 실행 중에 각 화면을 생성합니다. [검사 경로](https://github.com/joygram/yangvil-godot-csharp/blob/main/game/scripts/ui/Boot.cs)는 실제 화면 5개를 열고 마을 버튼의 Pressed 신호로 팝업 3개를 추가로 확인합니다. 검사용 실행은 플레이 저장을 건드리지 않습니다.
2. 출력된 `GDX review` 폴더의 `village.json`에서 `ui_menu_shop`을 찾습니다. 540×960 기준 상점 버튼의 측정 높이는 104입니다. `lesson.json`은 측정값 사본에서 43으로 줄였을 때 최소 크기 44를 위반하는지 기록합니다. 이 값은 예제 프로젝트의 규칙입니다.
3. [Village.cs](https://github.com/joygram/yangvil-godot-csharp/blob/main/game/scripts/ui/Village.cs)의 `MenuHeight`를 112로 바꾸고 `npm run ui:verify`를 실행합니다. 새 `village.json`의 높이와 `village.png`, `village_shop.png`를 비교합니다. 상점이 열린 상태에서 문구와 아이콘이 여전히 보이는지 살펴봅니다. 실습이 끝나면 원래 높이로 돌리고 다시 확인합니다.
4. `components.json`에서 부품의 상태, 여백과 사용 화면을 확인합니다. `buttons.txt`에는 버튼별 규격이 있습니다. 아래 경로의 마지막 폴더 이름은 콘솔에 출력된 이름으로 바꿉니다.

```sh
npm run gdx -- ui prompt parts --from .godot/gdx-1.3.0/review-XXXXXX/components.json --match Button
```

## 에이전트에게 맡길 때

> 냥빌의 ui:verify로 기준 화면을 저장해 줘. 상점 버튼의 gdx_id와 실제 사용처를 찾아 버튼 높이를 8 늘려 줘. 같은 데이터와 크기에서 마을과 상점 팝업을 다시 열어 이전·이후 좌표와 PNG를 비교해 줘. 검사 기준은 유지하고, 바뀐 코드와 남은 문제를 보고해 줘.

다른 프로젝트에 적용할 때는 [예제의 화면 등록](https://github.com/joygram/yangvil-godot-csharp/blob/main/game/gdx.design.json), [C#과 측정기의 연결](https://github.com/joygram/yangvil-godot-csharp/blob/main/scripts/gdx_review.gd), [분석 실행기](https://github.com/joygram/yangvil-godot-csharp/blob/main/scripts/gdx.mjs)를 함께 참고하세요. 대상 게임의 실제 화면 전환과 저장 격리 방식을 먼저 확인합니다. 실습은 한국어, 한 화면 크기의 레이아웃을 검사합니다. 포인터 입력, 트윈 완료, 웹 성능은 별도 검사 대상입니다.

<a id="english"></a>
## English

Use the commands above with Git, Node.js 22+, .NET 11 and a graphical desktop. The [public C# game](https://github.com/joygram/yangvil-godot-csharp) pairs GDX 1.3.0 with the Enhanced 1.2.0 .NET kit for Godot 4.8.0. The game builds five screens in C# under one boot scene. Review mode also opens three village popups without reading or writing player saves.

Inspect `ui_menu_shop` in `village.json`. The lesson checks a copy at 43 against a 44-unit minimum, then restores 104. Change `MenuHeight` to 112 in `Village.cs`, run `npm run ui:verify` and compare both the village and shop captures. Restore the value and rerun. Use the measured `components.json` with the parts command above. This is a project-side integration of the shipped layout probe and audit tools. [Follow the complete exercise](https://github.com/joygram/yangvil-godot-csharp/blob/main/docs/gdx-tutorial.md#english).
