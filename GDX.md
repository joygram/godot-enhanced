# GDX for Godot Enhanced 1.0.1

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
