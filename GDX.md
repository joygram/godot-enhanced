# GDX for Godot Enhanced 1.0.0

[Home](README.md) · [Play](#play) · [Design](#design) · [Agents](#agents) · [한국어 실습](#한국어-실습)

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

## Agents

```sh
gdx skill list
gdx skill show play-godot-game
gdx skill show make-godot-ui
```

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
