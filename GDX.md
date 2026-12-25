# GDX for Godot Enhanced 1.3.0

[Hands-on C# tutorial](doc/gdx-yangvil.md#english) · [냥빌 실전 가이드](doc/gdx-yangvil.md) · [YangVil source](https://github.com/joygram/yangvil-godot-csharp)

[Home](README.md) · [Reward demo](#try-the-reward-screen) · [보상 창 실습](#보상-창-직접-실행하기) · [Play](#play) · [Design](#design) · [Agents](#agents) · [한국어 실습](#한국어-실습)

Use Node.js 22+ and the [Enhanced editor built from this source](BUILDING.md). Run commands beside `project.godot` or pass `--project DIR`. Set `GDX_ENGINE` to the editor executable if you have multiple builds. Gameplay control requires a desktop debug build.

## Play

Suppose a player taps **Start** and expects **Inventory** to appear. Use labels from your own visible tree in place of these examples.

```sh
gdx run --visible --size 412x915
gdx tree --controls --visible
gdx shot --out before.png
gdx tap text:Start
gdx wait text:Inventory --timeout 10
gdx shot --out after.png
gdx events
gdx stop
```

- Check that the button appears in the first tree. For repeated labels, use a specific path such as `path:root/Main/Button` or an assigned `id:menu.start`.
- A successful wait confirms visibility. Compare the images for clipping or overlap. If the wait times out, collect the tree, screenshot and events before stopping.
- Use `gdx offers` to discover game-provided states, probes and commands. Use `gdx status` to check the active session.
- For parallel runs, pass the same `--session NAME` to every command in a given run, including `stop`.

## YangVil C# workflow · 냥빌에서 직접 검증하기

After [setup](doc/gdx-yangvil.md#english), run these project commands from the YangVil repository root. [처음 실행하는 방법](doc/gdx-yangvil.md)을 따라 준비한 뒤 냥빌 저장소 루트에서 실행하세요.

| Command | What to inspect · 확인할 내용 |
|---|---|
| `npm run gdx -- ui inventory` | The boot scene and registered examples · 부트 씬과 등록한 화면 ID |
| `npm run ui:lesson` | A deliberate touch error in a copy · 측정값 사본에서 재현한 오류와 복구 결과 |
| `npm run ui:verify` | Live captures and layout findings · 화면별 PNG와 `report.json`의 검출 항목 |

Edit `MenuHeight` in `game/scripts/ui/Village.cs` from 104 to 112. Rerun verification and compare `ui_menu_shop` in both `village.json` files. Restore the original value after the exercise.

실제 버튼 높이를 바꾼 뒤 `village.png`와 `village_shop.png`를 함께 확인하세요. 실습 후 원래 값을 복구하고 같은 검사를 반복하세요. [실측한 부품으로 시안 요청하기](doc/gdx-yangvil.md)

## UI reports for chat agents and CI

Run `gdx ui review --out .godot/review` against a live game with a registered `ui.layout` probe. This reads measurements without opening a browser or capturing pixels. With an isolated fixture, use `gdx ui review ui.preview.loot.kr ui.preview.loot.en --match ResultPopup --session preview --out .godot/review`. Only registered parameterless preview actions can run. The first state is the comparison baseline. The optional `--match` narrows the control list and changes, while issues still cover the entire measured screen. Use `--rules FILE` for project requirements and `--json` for automation.

브라우저가 없는 환경에서는 `gdx ui review`로 실제 게임의 UI 측정값을 읽어요. 결과 폴더에는 사람이 읽는 review.md와 에이전트가 분석할 review.json이 생겨요. 레이아웃 규칙 위반 시 종료 코드는 1이에요. 기존 게임은 인수 없이 조회하고, 미리보기 상태 전환은 격리된 세션에서 실행해요. 화면 없이 실행할 때는 프로젝트의 미리보기 코드가 렌더링 완료 신호만 기다리지 않도록 구성해요. 결과를 공유하기 전에 실제 사용자 문구가 들어 있는지 확인해요.

## Runtime dashboard

### Live UI editing

Ctrl+Shift+click a game control to select it without activating its button. Use the tree for mouse-ignoring nodes. On supported desktop development builds, edit custom minimum size, alignment, font size or container theme constants. Enter commits the field to the running instance. Undo restores the unsaved fields of that instance in the current dashboard session. Recreating the control discards transient changes. Fade duration and position are visual previews only.

For directly owned text-scene nodes, review the source path and proposed properties before confirming a save. This writes local overrides to the shared .tscn file. Runtime-only nodes and ambiguous sources do not offer a save. Reload a modified scene in the editor before making other changes there.

게임에서 Ctrl+Shift+클릭으로 요소를 선택하고 속성값을 입력한 뒤 Enter를 누르면 즉시 적용돼요. **이 요소 되돌리기**로 저장 전 값을 복원할 수 있어요. **씬 변경 검토**에서 원본 경로와 속성을 확인한 뒤 저장하면 같은 씬을 쓰는 다른 인스턴스에도 영향을 줘요. 실행 중 생성한 요소는 미리보기만 지원해요. 페이드의 시간과 위치는 원본 트윈을 바꾸지 않아요.


## GDX UI 1.3.0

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

**New in Enhanced 1.2.0 · Live component inspector**

The 1.1.0 scope covers automatic game sessions and the screenshot-based dashboard. The live Control tree, bidirectional selection, property and theme comparisons, and temporary font and fade previews require the 1.2.0 editor and matching GDX tools.

**Enhanced 1.2.0 신규 기능 · 실시간 컴포넌트 검사**

1.1.0의 범위는 게임 세션 자동 연결과 캡처 기반 대시보드까지예요. 실행 중인 Control 트리 탐색, 게임과 대시보드 간 양방향 선택, 속성·테마 비교, 글자 크기와 페이드 미리보기는 1.2.0에서 처음 지원해요. 편집기와 GDX 도구를 함께 업데이트해 주세요.

Run `gdx run --visible --session play` once. In another terminal run `gdx dashboard --session play` and open the printed local URL. Keep the URL private. The browser attaches to the named game process. Closing the dashboard with Ctrl+C leaves the game running. On supported Enhanced desktop builds, F5/F6 and direct GUI game launches register a local session automatically. The editor UI itself stays separate. Press **Ctrl+Shift+F12** in the game to open the browser inspector on demand (requires Node on PATH and the GDX bundle). Press again to reopen it. The shortcut's server exits with the game. No background dashboard is required.

Use `gdx status` directly. The CLI prefers main, otherwise it selects a single live session. Use `gdx list` and `--session NAME` to target a specific game. Normal launches use your real save data. Use a dedicated GDX run for isolated testing or older builds. Disable automatic registration with `GDX_AUTO=0` or project setting `debug/gdx/auto_session=false`.

Enhanced 개발 빌드에서는 게임 창에서 **Ctrl+Shift+F12**를 누르면 현재 게임에 연결돼요. 브라우저 검사 서버는 필요할 때 시작하고 게임 종료 시 함께 닫혀요. 일반 실행은 실제 저장 데이터를 사용해요.

The board loads visible Control instances without taking a screenshot. The board-wide **게임 강조** switch is off by default. Enable it to highlight hovered and selected controls. To select from the game, hover a control in the game and press **Ctrl+Shift+F11**. Save a baseline with **비교 기준 저장**, then refresh the tree to compare paths, dimensions, properties and themes. Font previews revert after three seconds. Fade previews briefly modulate opacity. Use **현재 화면도 가져오기** for an optional screenshot. Measurements and images are collected in consecutive requests. A project offering the optional `ui.layout` probe enables measurements and `--rules FILE`. Only zero-argument states named `ui.preview.*` appear as replay buttons. Register them in isolated test sessions and wait for animations to settle before returning.

**요청 파일 만들기** writes a full screenshot, selected-node JSON and prompt to `.godot/gdx-requests/<uuid>/`. Review private data before sharing. Use **복사** to copy the prompt. For Paseo, select an existing conversation in the same project directory and confirm the agent and screenshot. This uses `paseo ls --json` and `paseo send --prompt-file … --image … --behavior queue --no-wait`. Set `GDX_PASEO_CLI` to the absolute JS entry point if the CLI shim is unavailable. Use a local daemon with shared project paths. Queue acceptance does not indicate completion.

### 실행 중인 게임 연결

`gdx run --visible --session play`로 게임을 시작한 뒤 `gdx dashboard --session play`를 실행하고 표시된 로컬 주소를 열어요. 편집기와 VS Code 없이 사용할 수 있어요. 상단 **게임 강조**를 켜면 트리에서 마우스를 올리거나 선택한 요소가 게임에 표시돼요. 기본값은 꺼짐이며 트리 전체에 적용돼요. 게임에서 마우스를 올리고 **Ctrl+Shift+F11**을 누르면 대시보드에서 선택돼요. **비교 기준 저장** 후 트리를 갱신하면 추가·삭제된 경로와 속성, 테마, 크기 변화를 확인할 수 있어요. 글자 크기는 3초 뒤 복원되고 페이드는 투명도를 잠시 바꿔요. 화면 이미지는 직접 요청하거나 요청 파일을 만들 때만 가져와요. 프로젝트가 등록한 `ui.layout`과 `ui.preview.*`가 있으면 레이아웃 검사와 미리보기 버튼도 사용할 수 있어요. 파세오 전송은 같은 프로젝트 대화를 직접 선택하고 전체 화면 첨부를 확인한 뒤에만 실행해요.

## Design

Use Chrome or Edge and a local HTML design inside the project. Keep HTML as the editable source. Start with a copy of an existing design, or try the bundled example from the engine repository.

```sh
cd misc/gdx/test/project
gdx ui check ui/reward.html --size 360x640,412x915
gdx ui import ui/reward.html --out res://ui/reward_preview.tscn
gdx ui play ui/reward.html
```

- Use `check` for a comparison without saving a scene. Inspect the reported `design-*` and `godot-*` images at each size.
- Use `import` to write a native scene after the checks pass. The example writes a separate preview. Omit `--out` to use the scene beside the HTML.
- Use `play` to test input and scrolling. Edit the HTML and repeat the checks if the layout drifts.
- Consult the [UI design notes](patches/gdx-ui.md) for supported layouts and the [CLI design notes](patches/gdx-cli.md) for game integration.

## Screen workflow

For a bag screen, use a column with a header, a flexible scrolling item list and a fixed action row. Give the button an identifier that stays the same when the label changes.

```html
<button id="bag.equip" style="width: 144px; height: 48px">Equip</button>
```

- Place the button inside the existing design. Use flex rows or columns, fixed-column grids, padding and gaps. Reserve absolute positioning for overlays. Give the scroll area `min-height: 0` and `overflow-y: auto`.
- Set both button dimensions to at least 40 px. Use a project font through `<meta name="gdx-font" content="Family=res://font.ttf">` and a matching `@font-face`.
- Combine gradients, inset shadows and outer shadows for a layered surface. Animate opacity or transforms. Test the pressed state separately from the entrance animation.
- The importer maps the ID to `gdx_id`. Connect the generated button to game logic from a separate controller. After opening the bag in the game, run `gdx tap id:bag.equip`, inspect the equipped item and save a screenshot. The generated layout cannot define inventory rules.
- Resolve `place` by comparing bounds, `covered` by checking overlays, and `small button` by increasing the hit area. For `changed by hand`, reconcile the HTML and manual scene edits before importing again.

## Agents

```sh
gdx skill list
gdx skill show play-godot-game
gdx skill show make-godot-ui
```

The desktop editor package includes the CLI, UI tools and both skill sources. With Node installed, setup creates a launcher and writes user-level SKILL.md pointers for the agents it detects. A pointer loads instructions from the installed GDX version. Existing files owned by other tools are preserved.

| Agent | Detection under the home directory | User-level pointer |
| --- | --- | --- |
| Claude Code | `.claude` | `~/.claude/skills/<skill>/SKILL.md` |
| Codex | `.codex` or `.agents` | `~/.agents/skills/<skill>/SKILL.md` |

Run `gdx skill install --agent codex` to install for this repository or add `--user` for all projects. Replace `codex` with `claude` for Claude Code. Restart the agent session to discover new skills. Web template ZIPs contain runtime files only.

Give the agent an observable goal. For example, ask it to open the bag, drag the list, capture the first and last visible items, and report errors before closing the session.

## Troubleshooting

| Exit code | Next step |
| --- | --- |
| 0 | Check the expected game state or the generated scene. |
| 1 | Inspect the error and session events. For UI imports, check font paths and generated resources. |
| 2 | Compare the arguments with `gdx --help`. |
| 3 | Run `gdx list` and verify the project and session name. |
| 4 | Capture a screenshot and tree to identify which control failed to appear. |

## 한국어 실습

### 플레이 검사

- Node.js 22 이상과 Enhanced 데스크톱 편집기를 준비하세요. 여러 버전을 설치했다면 `GDX_ENGINE`에 실행 파일의 전체 경로를 지정하세요.
- `project.godot`가 있는 폴더에서 [플레이 예제](#play)를 실행하세요. `Start`와 `Inventory`는 실제 버튼과 도착 화면에 표시되는 문구로 바꾸세요.
- 같은 이름의 버튼이 여럿이면 트리에서 경로를 확인하고 `gdx tap path:root/Main/Button`처럼 지정하세요.
- 대기 시간이 지나면 세션을 닫기 전에 `gdx shot`, `gdx tree --visible`, `gdx events`로 화면과 오류를 기록하세요. 마지막에 `gdx stop`으로 종료하세요.

### HTML 시안 가져오기

- Chrome 또는 Edge를 설치하고 [시안 예제](#design)를 엔진 저장소 루트에서 시작하세요. 프로젝트 안의 HTML 파일을 원본으로 사용하세요.
- `check` 결과의 브라우저 이미지와 Godot 이미지를 크기별로 비교하세요. 글자 잘림, 버튼 간격, 그림자 위치를 확인하세요.
- 검사에 통과하면 `import`가 씬을 저장해요. 예제에서는 기존 씬을 보존하려고 출력 이름을 `reward_preview.tscn`으로 지정했어요.
- `play`로 버튼과 스크롤을 확인하세요. 수정할 때는 HTML을 고쳐 다시 가져오세요.

### 에이전트에 작업 맡기기

- [스킬 명령](#agents)으로 Claude Code와 Codex에서 사용할 수 있는 게임 조작 및 UI 제작 지침을 확인하세요.
- 요청에 동작과 확인 기준을 함께 적으세요. 예를 들어 “가방을 열고 끝까지 스크롤해서 첫 항목과 마지막 항목을 캡처해 줘. 창을 닫기 전에 오류도 확인해 줘.”

### 스킬 설치 확인

편집기 설치 전에 Node.js 22 이상을 준비하세요. 설치기는 사용자 홈의 `.claude`를 보고 Claude Code를, `.codex` 또는 `.agents`를 보고 Codex를 감지해요. 웹 템플릿만 받으면 스킬은 설치되지 않아요.

| 대상 | 사용자 홈 기준 등록 위치 | 나중에 에이전트를 설치했다면 |
| --- | --- | --- |
| Claude Code | `.claude/skills/<스킬명>/SKILL.md` | `gdx skill install --user --agent claude` |
| Codex | `.agents/skills/<스킬명>/SKILL.md` | `gdx skill install --user --agent codex` |

- 현재 저장소에만 등록하려면 `--user`를 빼세요. 같은 이름의 직접 작성한 파일이 있으면 설치기가 덮어쓰지 않아요.
- 연결 파일은 실행 시 설치된 GDX에서 지침을 읽어요. `gdx skill list`로 제공 스킬을 확인하고 등록 경로와 새 에이전트 세션에서도 확인하세요.

### UI 제작 과정

1. [가방 버튼 예시](#screen-workflow)처럼 HTML에 `id="bag.equip"`을 지정하세요. 번역에 따라 버튼 문구가 달라져도 같은 ID로 조작할 수 있어요.
2. 상단 제목과 하단 버튼 사이에 목록을 놓고 스크롤 영역에만 `overflow-y: auto`와 `min-height: 0`을 지정하세요. 버튼은 가로와 세로 모두 40px 이상으로 잡으세요.
3. 그라데이션과 안쪽·바깥쪽 그림자로 입체감을 만들고, 누름 반응은 `:active`의 `transform`으로 표현하세요. 폰트는 프로젝트 파일과 연결하세요.
4. [변환 명령](#design)에서 입력 파일을 실제 시안으로 바꾸세요. `place`는 위치 차이, `covered`는 다른 요소에 가려짐, `small button`은 터치 영역 부족을 뜻해요.
5. 생성된 씬을 게임에 넣고 별도 컨트롤러에서 장착 처리를 연결하세요. 자동 생성 씬을 직접 고치면 다음 수입이 중단될 수 있어요.
6. 실제 가방을 연 뒤 `gdx tap id:bag.equip`으로 누르고 장착 전후 상태와 화면을 비교하세요. 배치 검사와 장착 동작 검증을 각각 기록하세요.

## Try the reward screen

1. Install Node.js 22+ and Chrome or Edge, then [Enhanced with GDX](ENHANCED_HISTORY.md#installers). Check `gdx --help` in a new terminal.
2. Download and extract the [sample source](https://github.com/joygram/godot-enhanced/archive/refs/tags/editor-4.8.0-1.3.0.zip). Open a terminal at the repository root.

```sh
cd misc/gdx/test/project
gdx ui check ui/reward.html --size 360x640,412x915
```

Look for `"elements": 19` and `"defects": []`. Open the paths in `pictures` to compare both sizes. From the same directory, [run the scene and tap Take all](#from-html-id-to-live-input).

### How an irregular frame adapts to its content

1. **Separate the artwork.** [GDX](misc/gdx/ui/art.js) isolates parts on a transparent or solid background. It clears matching background pixels connected to the outside, preserving enclosed details.
2. **Trace the silhouette.** GDX compares neighboring scanlines along both axes. It measures how far the opaque edges move separately from texture variation. A small crack can remain in a band. A sloping edge stays fixed.
3. **Find the repeat bands.** The 678 × 381 window texture below has four horizontal bands and one vertical band. GDX blends the seams and measures the continuous interior surface to derive text padding.

<p align="center"><img src="enhanced/stone-window.png" width="678" alt="Stone frame · 석재 창틀"><br><img src="enhanced/stone-bands.svg" width="678" alt="X 155–173, 201–215, 463–477, 505–523"></p>

**Mint** marks the repeating columns. The vertical repeat spans Y = 166–275. Coordinates refer to the processed texture, in pixels.

4. **Distribute the available space.** [SurfaceFrame](enhanced/modules/ui_surface/surface_frame.cpp) reserves the fixed pieces, then distributes the remaining width in proportion to the four band widths, **18 ∶ 14 ∶ 14 ∶ 18**. An extra 320 pixels gives them 90, 70, 70 and 90 pixels. The center ornament stays centered.
5. **Render at the target size.** Tiled bands use whole repeats where possible. A band shorter than one tile shows its leading portion. If even the fixed pieces cannot fit, they shrink together. The [browser preview](misc/gdx/ui/patch.js) and the engine use the same band coordinates.

### From art direction to a reusable theme

`gdx ui prompt` writes the image brief. `concept` uses a signed-in Codex installation to draw a screen or a sheet of parts. Use `--ref` for visual direction, `parts` to separate a sheet and `zoom` or `part` to inspect and extract individual pieces.

Choose one command. Supply your project font. The first generates artwork with Codex, the second uses an existing sheet. [Theme output](misc/gdx/lib/theme.mjs) includes parts, `kit.css`, `patch.js`, a sample screen, a scene and a Godot theme.

```sh
gdx ui theme "Dark slate, worn brass, ruby inlays" --out ui/slate --font ui/title.ttf
gdx ui theme --from ui/parts.png --out ui/brass --font ui/title.ttf
```

### Native layout and motion

Flex rows, columns and grids become Godot containers. `StyleBoxLayered` draws gradients and inset shadows. Stagger entrances with `animation-delay` and use `:active`, `transition` and `linear(...)` easing for spring feedback. Motion import supports `opacity` and `transform`. The [reward scene](misc/gdx/test/project/ui/reward.tscn) uses `AnimationPlayer` for entrance and press effects.

### Run the bundled example

The repository includes a separate [reward panel](misc/gdx/test/project/ui/reward.html) for testing. Run these commands in `misc/gdx/test/project`. `check` compares browser and engine renders. `import` saves a scene when checks pass. `play` opens an interactive preview.

```sh
gdx ui check ui/reward.html --size 360x640,412x915
gdx ui import ui/reward.html --out res://ui/reward_preview.tscn
gdx ui play ui/reward.html
```

Edit the HTML source. Import stops if the generated scene was edited by hand.

## GDX CLI

### From HTML ID to live input

```sh
gdx ui import ui/reward.html --out res://ui/readme_demo.tscn --size 360x640,412x915
gdx run --scene res://ui/readme_demo.tscn --size 360x640
gdx wait id:reward.take --timeout 5
gdx inspect id:reward.take text
gdx tap id:reward.take
gdx stop
```

**Verified on the reward panel** · The importer checked 19 elements at two sizes and reported zero defects. `inspect` found the native **Take all** button by its original `reward.take` ID. The tap succeeded. This checks input delivery. Game rules require a separate check.

### Diagnose blocked input

```console
$ gdx run
$ gdx tap text:Covered
gdx: the control does not receive the tap
{
  "message": "the control does not receive the tap",
  "covered_by": "/root/Main/Cover"
}
$ gdx stop
```

The [test scene](misc/gdx/test/project/main.tscn) deliberately covers the button. The error identifies the exact `ColorRect` blocking it. Inspect the overlay, adjust its input settings and replay the same command.

### Verify game state

```sh
gdx run --size 412x915
gdx state count.set value=7
gdx tap id:add
gdx probe count
gdx events
gdx stop
```

**7 → 8** · The [sample](misc/gdx/test/project/main.gd) sets the counter to 7, receives a real button press and returns 8. `events` records both values. Your game can register equivalent probes for inventory, quest progress or saves.

| Task | Commands and behavior |
| --- | --- |
| Reproduce a device or locale | `run` with `--size`, `--lang` or `--scene`. Use `--session` for parallel runs and `list`, `status`, `stop` to manage them. |
| Locate a control | `tree` lists visible controls. `inspect` reads properties. `shot` captures the viewport or a target. |
| Play | `tap`, `drag`, `key`, `action` and `type` send input. `open` loads a scene. |
| Catch a failure | `wait` watches for a control to appear or disappear. `events --since` returns new events and errors. |
| Verify game rules | `offers` lists the game's registered interface. Set up with `state`, invoke a `command` and read a value with `probe`. |

## 보상 창 직접 실행하기

1. Node.js 22 이상과 Chrome 또는 Edge를 먼저 설치하세요. [GDX 포함 편집기](ENHANCED_HISTORY.md#installers)를 설치한 뒤 새 터미널에서 `gdx --help`를 확인하세요.
2. [예제 포함 소스](https://github.com/joygram/godot-enhanced/archive/refs/tags/editor-4.8.0-1.3.0.zip)를 풀고 저장소 루트에서 터미널을 여세요.

```sh
cd misc/gdx/test/project
gdx ui check ui/reward.html --size 360x640,412x915
```

예상 결과는 `"elements": 19`와 `"defects": []`예요. `pictures`에 나온 파일을 열면 두 해상도에서 시안과 실행 화면을 비교할 수 있어요. 같은 폴더에서 [씬을 실행하고 Take all 버튼을 눌러 보세요](#html의-id로-실행-중인-게임-조작).

### 비정형 프레임이 화면 크기에 맞춰지는 원리

1. **부품 분리** · [GDX](misc/gdx/ui/art.js)가 투명하거나 단색인 배경에서 부품을 분리해요. 같은 색이라도 바깥과 이어진 배경만 지워서 안쪽 무늬를 보존해요.
2. **윤곽 분석** · 두 축을 따라 주변 픽셀 줄을 비교해요. 불투명한 경계가 움직인 거리와 재질의 색 차이를 따로 계산해요. 돌에 난 잔금은 허용하되 경사진 윤곽은 고정 영역으로 남겨요.
3. **반복 구간과 여백 계산** · 아래 678 × 381 창틀 텍스처에서는 가로 네 곳과 세로 한 곳을 찾았어요. 반복 경계가 자연스럽게 이어지도록 처리하고, 안쪽 바탕이 끊기지 않는 범위를 측정해 글자 여백을 정해요.

<p align="center"><img src="enhanced/stone-window.png" width="678" alt="Stone frame · 석재 창틀"><br><img src="enhanced/stone-bands.svg" width="678" alt="X 155–173, 201–215, 463–477, 505–523"></p>

<strong>민트색</strong>이 가로 반복 구간이에요. 세로 반복 구간은 Y = 166–275예요. 좌표는 가공된 텍스처의 픽셀 기준이에요.

4. **남는 공간 배분** · [SurfaceFrame](enhanced/modules/ui_surface/surface_frame.cpp)이 고정 영역을 확보한 뒤 네 구간의 원래 너비인 **18 ∶ 14 ∶ 14 ∶ 18** 비율로 남은 폭을 나눠요. 창을 320픽셀 넓히면 각각 90, 70, 70, 90픽셀씩 늘어나 중앙 장식이 한쪽으로 밀리지 않아요.
5. **실제 크기로 렌더링** · 무늬를 온전한 단위로 반복하고 한 단위도 들어가지 않는 좁은 구간은 앞부분만 표시해요. 고정 장식까지 겹칠 만큼 좁아지면 함께 축소해요. [브라우저 미리보기](misc/gdx/ui/patch.js)와 엔진은 같은 구간 좌표를 사용해요.

### 한 문장에서 공용 테마까지

`gdx ui prompt`로 이미지 생성용 프롬프트를 만들고 `concept`으로 로그인된 Codex에서 시안이나 부품 시트를 그려요. `--ref`로 참조 이미지를 지정하고 `parts`로 시트를 분리해요. 개별 부품은 `zoom`과 `part`로 확대하거나 추출해요.

프로젝트의 글꼴 경로를 지정하고 두 명령 중 하나를 실행하세요. 첫 번째는 Codex로 원화를 생성하고 두 번째는 기존 시트를 사용해요. [생성 결과](misc/gdx/lib/theme.mjs)에는 부품, `kit.css`, `patch.js`, 견본 화면, 씬과 Godot 테마가 포함돼요.

```sh
gdx ui theme "Dark slate, worn brass, ruby inlays" --out ui/slate --font ui/title.ttf
gdx ui theme --from ui/parts.png --out ui/brass --font ui/title.ttf
```

### 네이티브 레이아웃과 모션

가로·세로 배치와 격자는 Godot 컨테이너로 변환하고 `StyleBoxLayered`로 그라데이션과 안쪽 그림자를 그려요. `animation-delay`로 등장 시점을 나누고 `:active`, `transition`, `linear(...)`로 버튼이 눌렸다 튀어 오르는 움직임을 만들어요. 모션 변환 대상은 `opacity`와 `transform`이에요. [보상 창 씬](misc/gdx/test/project/ui/reward.tscn)은 `AnimationPlayer`로 등장과 누름 효과를 재생해요.

### 기본 예제 실행

저장소에는 실습용 [보상 창](misc/gdx/test/project/ui/reward.html)이 별도로 들어 있어요. `misc/gdx/test/project` 폴더에서 실행하세요. `check`는 브라우저와 엔진 화면을 비교하고 `import`는 검사를 통과한 씬을 저장해요. `play`로 미리보기에서 직접 조작할 수 있어요.

```sh
gdx ui check ui/reward.html --size 360x640,412x915
gdx ui import ui/reward.html --out res://ui/reward_preview.tscn
gdx ui play ui/reward.html
```

수정은 HTML 원본에서 해요. 생성된 씬을 직접 수정하면 덮어쓰기를 막기 위해 가져오기가 중단돼요.

## 플레이 검증

### HTML의 ID로 실행 중인 게임 조작

```sh
gdx ui import ui/reward.html --out res://ui/readme_demo.tscn --size 360x640,412x915
gdx run --scene res://ui/readme_demo.tscn --size 360x640
gdx wait id:reward.take --timeout 5
gdx inspect id:reward.take text
gdx tap id:reward.take
gdx stop
```

**보상 창 실측 결과** · 두 해상도에서 요소 19개를 검사했고 가져오기 오류는 없었어요. `inspect`로 원본의 `reward.take` ID를 조회해 **Take all** 버튼을 찾았고 탭 입력도 성공했어요. 실제 지급 결과는 별도로 검증해요.

### 입력을 가로챈 노드 추적

```console
$ gdx run
$ gdx tap text:Covered
gdx: the control does not receive the tap
{
  "message": "the control does not receive the tap",
  "covered_by": "/root/Main/Cover"
}
$ gdx stop
```

[테스트 씬](misc/gdx/test/project/main.tscn)은 버튼을 가려 놓은 상태예요. 오류 메시지에 입력을 가로챈 `ColorRect`의 경로가 나와요. 해당 노드의 입력 설정을 수정한 뒤 같은 명령으로 재검증할 수 있어요.

### 게임 데이터 검증

```sh
gdx run --size 412x915
gdx state count.set value=7
gdx tap id:add
gdx probe count
gdx events
gdx stop
```

**7 → 8** · [예제](misc/gdx/test/project/main.gd)에서 카운터를 7로 설정하고 실제 버튼을 누르자 조회값이 8로 바뀌었어요. 두 값 모두 `events`에 기록됐어요. 같은 방식으로 인벤토리 수량, 퀘스트 진행도, 저장 결과를 조회하는 함수를 등록할 수 있어요.

| 작업 | GDX CLI |
| --- | --- |
| 기기와 언어 재현 | `run --size`, `--lang`, `--scene`으로 실행 조건을 정하고 `--session`으로 여러 실행을 분리해요. |
| 컨트롤 탐색 | `tree`로 대상을 찾고 `inspect`로 속성을 읽고 `shot`으로 화면을 캡처해요. |
| 조작 | `tap`, `drag`, `key`, `action`, `type`으로 입력하고 `open`으로 씬을 열어요. |
| 실패 추적 | `wait`로 화면 변화를 기다리고 `events --since`로 이후의 이벤트와 오류를 수집해요. |
| 게임 규칙 검증 | `offers`로 등록된 기능을 확인하고 `state`로 상황을 설정해요. `command`로 동작을 실행하고 `probe`로 결과를 읽어요. |


## Theme design

Run `gdx ui search WORDS` to find project scenes by path, node, script or theme role. Results include local overrides and configured reference links. Opening web search sends your query to the search provider. The CLI does not upload screens.

Run `gdx ui contract` in projects with `gdx.design.json`. It checks scene variations, control states, surfaces and configured color, typography and spacing roles against each resolved theme document. Inspect local overrides separately. A transparent backing or a custom nine-patch can be intentional.

The dashboard always exposes Themes & Drafts. Configure preview.script under tests/ and optionally preview.size and preview.rules in gdx.design.json. Browsing the library uses no extra game process. Rendering on a regular session opens an isolated preview on demand. Returning through the component button releases that preview. Dedicated sessions reuse their own preview by registering `ui.design` with a layout probe. Choose a screen and language, compare real renders, then edit the frame family, color roles, font sizes or spacing. Run the full review. Confirmation changes the project default only after one proposal passes every configured screen and locale. Restart the session to load the change. Restore checks for intervening edits before writing.

### Design integration

- Use `gdx ui inventory [WORDS]` for authored node settings and role consumers. Probe runtime controls separately.
- Configure locales and screens as ID-to-label maps. Register the isolated ui.design state with base, colors, metrics, screen and locale. Enable frameSwaps when the adapter accepts a validated resources map. Render the state before returning.
- GDX matches PNG dimensions, texture guides, insets and stretch mode across surfaces sharing a texture token. Inspect irregular outlines and input regions manually.
- Set motion and motionDefaults in the contract to expose open_ms, close_ms and press_percent. Use a private ThemePackage instance.
- Exchange proposal JSON with the browser. Use renderDesign from lib/design.mjs for local automation. It emits PNGs and reports without session credentials. Review the matrix and confirm in the active session. Reopen after changing scene or theme inputs.

[GDX UI 1.3.0 · 한국어 사용 가이드](doc/gdx-ui.md#korean) · [English manual](doc/gdx-ui.md#english)
