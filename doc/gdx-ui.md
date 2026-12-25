# GDX UI

## GDX UI 1.3.0

[실제 C# 게임으로 시작하기](gdx-yangvil.md) · [Try the YangVil tutorial](gdx-yangvil.md#english) · [Source](https://github.com/joygram/yangvil-godot-csharp)

실측한 화면에서 부품별 상태와 글자 공간을 추출해요. 프로젝트의 미리보기 세션에서 테마를 검증하고, 사용자가 승인했을 때만 같은 명령에 `--apply`를 추가해요.

Measure real screens before producing a parts sheet. Run in an isolated preview session with the project's design contract.

```sh
gdx ui components ui.preview.field --session design --out measured.json
gdx ui prompt parts --from measured.json --match Button
gdx ui verify draft.json --session design --rules rules.json --expect-motion button.press --out review.json
gdx ui styles assets/source/ui-design
```

Use a fresh output path. Offline `ui components --from snapshot.json` accepts a layout or a map of screen names to layouts. Collect all relevant states and sizes. Review text, padding, art and slice margins against the approved full-screen concept. The prompt describes measured surfaces, not a replacement theme.

Install the current metrics probe in the fixture. For custom drivers expose `ui.motion` with cumulative per-role started, sampled (value changed) and finished counters. The bundled press driver supplies these with the metrics probe. Register optional `ui.exercise(screen, locale)` returning {ok:true} to exercise the current draft after each capture when motion is required. Verification covers configured screens and locales at the session viewport. Repeat per viewport. Only explicitly required roles block on absent samples. Inspect the report for unobserved roles. Apply with `--apply` only after explicit user approval and a passing matrix. CSS analysis lists static candidates only. Check dynamic consumers and imports before editing.


[한국어](#korean) · [English](#english) · [GDX CLI](../GDX.md) · [Install](../ENHANCED_HISTORY.md#installers)

<a id="korean"></a>

## 게임에서 테마를 확인하고 적용하기

### 1. 게임에서 시작해요

Godot Enhanced 편집기에서 프로젝트를 실행해요. 게임 창에 초점을 두고 아래 단축키를 사용해요. 브라우저 보드를 열려면 Node.js가 PATH에 있어야 해요. 일반 실행에서는 GDX 서버를 미리 켤 필요가 없어요.

| 동작 | 결과 |
| --- | --- |
| Ctrl + Shift + F12 | 로컬 브라우저에서 Runtime Board를 열어요. |
| 요소에 마우스를 올리고 Ctrl + Shift + F11 | 게임에서 가리킨 요소를 트리에서 찾아요. |
| 상단 **테마 · 시안** | 등록된 테마와 보관함을 열어요. 목록을 열 때는 게임을 추가로 실행하지 않아요. |
| **컴포넌트 검사** | 일반 게임의 트리로 돌아가고 보드가 시작한 미리보기를 종료해요. |

배포된 게임에는 자동 연결하지 않아요. 보드가 열리지 않으면 Node.js, 편집기에 포함된 GDX, 프로젝트의 debug/gdx/auto_session 설정을 확인해요. GDX_AUTO=0, 헤드리스 실행과 직접 실행한 스크립트에서는 자동 연결이 꺼져요.

### 2. 시안을 만들어요

1. 씬 이름이나 역할로 검색해요. 외부 이미지 검색 링크를 누르면 검색어가 외부로 전달돼요.
2. 테마 또는 추천 시안을 선택해요. 첫 렌더링 때 격리된 게임이 데이터를 준비해요. 다음 비교에서는 같은 미리보기를 재사용해요.
3. **시안 편집**에서 이름을 정하고 본문 크기나 버튼 여백을 바꿔요. 참고 이미지의 색을 쓰려면 대상 역할을 선택한 뒤 이미지에서 한 점을 눌러요.
4. 프레임 가이드의 순서는 왼쪽, 위, 오른쪽, 아래예요. 크기와 경계가 맞는 후보만 표시해요. 한 리소스를 공유하는 표면은 함께 변경돼요. 비정형 장식과 클릭 범위는 게임에서도 확인해요.
5. **내 시안 렌더링**을 누르고 원본과 비교해요. **시안 저장**으로 프로젝트 로컬 보관함에 남겨요. 다른 컴퓨터나 채팅에서 검토할 때만 **시안 JSON**을 내려받아요.

### 3. 검토한 시안만 적용해요

가방에서 영문 이름이 잘리거나 확인 버튼이 작아지는지 살펴봐요. **전체 화면 검사**로 등록한 화면과 언어 조합을 모두 렌더링해요. 위반 항목이 있으면 경로와 실측값을 보고 수정한 뒤 다시 검사해요. 정지 화면만으로 트윈의 중간 동작이나 입력을 판정할 수 없어요.

검사 결과를 직접 확인하고 **선택한 시안을 기본 테마로 적용**을 눌러요. 다음 실행에서 기본값을 확인해요. 직전 상태는 **이전 기본값 복원**으로 되돌려요. 원본이 달라졌다면 작업을 보존하고 세션을 다시 열어요. 보관함과 복원 기록은 .godot/gdx-design 아래에 있어요. 공유할 시안은 별도로 내보내세요. 인증 정보를 포함한 보드 주소는 공유하지 마세요.

<a id="english"></a>

## Review a theme in a running game

1. Run a project from the Enhanced editor with Node.js on PATH. Focus the game and press **Ctrl + Shift + F12** to open the local Runtime Board. Hover over a control and press **Ctrl + Shift + F11** to select it. Automatic sessions exclude exported games, headless runs and standalone scripts. Check debug/gdx/auto_session and GDX_AUTO if the shortcut is unavailable.
2. Open **테마 · 시안** (Themes and Drafts). Search by scene or role. External search sends the query when you follow the link. Browsing the library starts no additional game. Selecting a theme launches an isolated preview on demand. Return through **컴포넌트 검사** to release it.
3. Choose **시안 편집** (Edit). Name the draft, adjust type and spacing, sample colors from a local reference, or change motion timing. Frame guides run left, top, right, bottom. Compatible frames sharing a resource change together. Verify irregular edges and hit regions in play.
4. Click **내 시안 렌더링** (Render) and compare against the default. **시안 저장** saves a local copy. **시안 JSON** exports a portable proposal. Keep the authenticated board URL private.
5. Run **전체 화면 검사** (Full review). Inspect long strings, touch targets and artwork for each registered screen and locale. Check motion in play. Correct any reported violations and rerun. Confirm **선택한 시안을 기본 테마로 적용** to change the default on the next launch. Use **이전 기본값 복원** to restore the previous version. Reopen if sources changed. Drafts and recovery data live in .godot/gdx-design.

## C#으로 만든 화면 측정하기 · Runtime C# controls

[YangVil](https://github.com/joygram/yangvil-godot-csharp) uses the GDX layout probe at the end of a rendered frame. Its [review driver](https://github.com/joygram/yangvil-godot-csharp/blob/main/scripts/gdx_review.gd) listens for the C# `GdxScreen` signal, records the live tree and checks popup visibility. The [runner](https://github.com/joygram/yangvil-godot-csharp/blob/main/scripts/gdx.mjs) compares captures against the registered examples and checks required menu icons.

냥빌의 `Boot.Review`는 기본 화면 5개를 열고 마을에서 버튼의 `Pressed` 신호로 팝업 3개를 열어요. 정적 목록에 부트 씬 하나만 보일 때는 아래 실측 결과를 함께 확인하세요.

| File | 용도 · Purpose |
|---|---|
| `village.json` | `gdx_id`로 지정한 `ui_menu_shop`의 좌표·크기 · Target geometry |
| `village_shop.png` | 잔액과 구매·닫기 버튼의 배치 · Popup layout |
| `report.json` | 화면별 검출 결과 · Per-screen findings |
| `components.json`, `buttons.txt` | 사용처와 실측 규격 · Component uses and dimensions |

[실습과 에이전트 요청 예시](gdx-yangvil.md) · [English walkthrough](gdx-yangvil.md#english)

## 프로젝트 연결 · Project integration

씬 검색은 프로젝트 파일에서 시작해요. 실제 테마 적용에는 프로젝트별 연결이 필요해요. 아래 예시의 경로와 역할을 게임에 맞게 바꾸고, 게임 상태를 준비하는 스크립트를 구현해요.

Scene search reads project files. For live comparison, adapt this example to your project and implement a preview fixture. The configuration alone cannot create game states.

```json
{
  "scenes": "game/scenes/ui",
  "theme": "game/theme.json",
  "preview": { "script": "tests/preview.gd", "size": "360x640" },
  "screens": { "inventory": "Bag" },
  "locales": { "kr": "한국어", "en": "English" },
  "contract": { "colors": ["text"], "fonts": { "body": "Body" } },
  "concepts": [
    { "name": "Moonlight", "base": "default", "colors": { "text": "#e3eff7" } }
  ]
}
```

| 연결 지점 · Interface | 구현할 내용 · Responsibilities |
| --- | --- |
| gdx.design.json | 프로젝트 루트에 두세요. Place the configuration at the project root. |
| theme | appearance.default와 appearance.options를 정의해요. Each option needs an id and colors. Provide the referenced base and fonts.body in the document. |
| ui.design | 격리된 게임에서만 등록해요. Accept base, metrics, colors, screen and locale. Apply in memory, prepare the scene, wait for drawing and return screen and locale. |
| ui.layout | 실측 결과를 반환해요. Return viewport, locale, touchMin and items with path, role, rect and padding. |
| frameSwaps | resources를 처리할 때만 켜요. Enable only with a profile and support for the validated resources map. |

```sh
gdx ui search inventory
gdx ui inventory inventory
gdx ui contract
```

[명령과 연결 규격 · CLI and integration details](../GDX.md#design-integration)
