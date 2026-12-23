<p align="center"><strong><a href="#한국어-안내">한국어</a></strong>　·　<a href="#english">English</a></p>

<p align="center">
  <img src="enhanced/deuki.png" width="96" alt="Deuki · 득이">
  &nbsp;&nbsp;&nbsp;
  <img src="misc/logo/icon.svg" width="96" alt="Godot Engine">
</p>

<h1 align="center">Godot Enhanced</h1>

<p align="center"><b>Godot 4.8 with GDX built in</b><br>
Design the UI. Run the game. Let your agent test what players can actually do.</p>

<p align="center"><b>GDX를 내장한 Godot 4.8</b><br>
화면을 만든 에이전트가 게임을 실행하고, 플레이어처럼 조작해 결과를 확인해요.</p>

<p align="center"><a href="https://github.com/joygram/godot-enhanced/releases">Downloads</a>　·　<a href="GDX.md">GDX Manual</a>　·　<a href="BUILDING.md">Build</a>　·　<a href="ENHANCED_HISTORY.md">Release history</a></p>

## English

**Godot Enhanced brings UI design and playtesting into the engine through GDX.** Give Claude Code or Codex a visual brief, then have it build the screen, launch the game and test the controls. Every step is also available from your terminal.

[GDX UI](#gdx-ui) · [GDX CLI](#gdx-cli) · [Agent skills](#agent-skills) · [Engine](#engine-features) · [Install](#install) · [Web export](#export-a-web-game)

### “The button is there. Why can’t I click it?”

The game can see the button in its scene tree. The player can’t reach it. Ask GDX to click it, and the engine tells you exactly which node got in the way.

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

In the [sample scene](misc/gdx/test/project/main.tscn), a `ColorRect` named `Cover` sits over the button. With the node path in hand, an agent can inspect the overlay, change the scene and replay the same input to verify the fix.

**Try it yourself** · [Install GDX](#install), open `misc/gdx/test/project` in a terminal and run the commands above. The failed tap is intentional. [See a successful input and state check](#first-session).

## GDX UI

### “Build a reward screen that feels like part of the game.”

The left image shows the [browser design](misc/gdx/test/project/ui/reward.html). The right shows the [Godot scene](misc/gdx/test/project/ui/reward.tscn) GDX generated from it. Open the scene and you’ll find a `GridContainer` for the loot, `Button` nodes for the actions and `AnimationPlayer` nodes for the entrance and press effects. **The game runs the entire screen without a browser.**

| Browser · HTML/CSS | Godot · Native scene |
| :---: | :---: |
| <img src="enhanced/reward-design.png" width="280" alt="Reward screen rendered in the browser"> | <img src="enhanced/reward-godot.png" width="280" alt="Reward screen rendered by Godot"> |

### From art direction to a reusable Godot theme

Start with a brief like *“dark slate panels, worn brass edges, ruby inlays on selected tabs.”* Add a reference image, or supply a sheet drawn by your artist. [GDX UI](patches/gdx-ui.md) turns the sheet into reusable parts, shared styles, a sample screen and a Godot theme.

A carved frame needs to fit both a short inventory label and a long quest title. GDX finds the sections of the artwork that can repeat. As the frame grows, the border repeats while the corners and center ornament keep their shape.

| Creative task | GDX UI tools |
| --- | --- |
| Explore a look | `prompt` prepares an art brief for a screen or a parts sheet. `concept` uses Codex to draw it. |
| Build a library | `parts` separates a sheet. `zoom` and `part` let you inspect and extract a specific region. |
| Apply the look across screens | `theme` builds the parts, `kit.css`, `patch.js`, a sample HTML screen, a native scene and a Godot theme. |

<details>
<summary>Build a theme from a description or an existing sheet</summary>

Run one of these in your project with your own font and output directory. The first uses a signed-in Codex installation for image generation. The second uses your artwork.

```sh
gdx ui theme "Dark slate, worn brass, ruby inlays" --out ui/slate --font ui/title.ttf
gdx ui theme --from ui/parts.png --out ui/brass --font ui/title.ttf
```

[Theme implementation](misc/gdx/lib/theme.mjs) · [Artwork and sizing guide](misc/gdx/skills/make-godot-ui/SKILL.md)

</details>

### Motion that survives the import

Stagger item reveals with `animation-delay`, fade a panel in with `opacity` and give a button a spring return using `:active`, `transition` and `linear(...)` easing. GDX imports motion on `transform` and `opacity`. The reward example uses native `AnimationPlayer` nodes for both entrance and press feedback.

### Preview and playtest the reward screen

The two captures above come from `gdx ui check` at 360 × 640. Try the [bundled example](GDX.md#design) from `misc/gdx/test/project`.

```sh
gdx ui check ui/reward.html --size 360x640,412x915
gdx ui import ui/reward.html --out res://ui/reward_preview.tscn
gdx ui play ui/reward.html
```

**Check** compares both renderers at each size. **Import** writes a scene when checks pass. **Play** opens an interactive preview for testing motion, scrolling and button feedback.

Keep editing the HTML. GDX carries IDs such as `reward.take` into the scene as `gdx_id`, so scripts and tests can keep targeting the same control as the layout changes. Import stops if someone has edited the generated scene by hand.

## GDX CLI

The same ID connects the design to a live playtest. In the sample project, follow `reward.take` from the [HTML source](misc/gdx/test/project/ui/reward.html) to the running scene.

```sh
gdx run --scene res://ui/reward.tscn --size 360x640
gdx wait id:reward.take --timeout 5
gdx inspect id:reward.take text
gdx tap id:reward.take
gdx stop
```

Here, `inspect` finds a native `Button` labeled **Take all**. This sample exercises the UI. The next example shows how to verify a change in game data.

### Test the outcome of a player action

Did the reward panel close? Did the inventory change? Did the game grant the reward twice? Each question needs different evidence. The [GDX engine module](enhanced/modules/gdx) gives the CLI access to the live scene tree, player input and events. Your game can expose its own checks for rules such as inventory counts.

| Task | Commands and behavior |
| --- | --- |
| Reproduce a device or locale | `run` with `--size`, `--lang` or `--scene`. Use `--session` for parallel runs and `list`, `status`, `stop` to manage them. |
| Locate a control | `tree` lists visible controls. `inspect` reads properties. `shot` captures the viewport or a target. |
| Play | `tap`, `drag`, `key`, `action` and `type` send input. `open` loads a scene. |
| Catch a failure | `wait` watches for a control to appear or disappear. `events --since` returns new events and errors. |
| Verify game rules | `offers` lists the game's registered interface. Set up with `state`, invoke a `command` and read a value with `probe`. |

### First session

In the [sample project](misc/gdx/test/project/main.gd), set the counter to 7, click **Add** through the game's input system, then read the value back.

```sh
gdx run --size 412x915
gdx state count.set value=7
gdx tap id:add
gdx probe count
gdx events
gdx stop
```

The probe returns **8**. The event log records `count.changed` first at 7 and then at 8. The sample registers the counter operations. Run `gdx offers` in your own game to discover what it exposes.

[Playtest walkthrough](GDX.md#play) · [CLI reference](misc/gdx/gdx.mjs) · [Game integration](patches/gdx-cli.md)

## Agent skills

The installer registers two skills for detected **Claude Code** and **Codex** installations. Each teaches the agent how to review its work. Run `gdx skill list` to see what is available.

### [make-godot-ui](misc/gdx/skills/make-godot-ui/SKILL.md)

> Use this reference to design a quest log and inventory. Keep the action row visible on small phones. Show me how the frame looks at its narrowest and widest.

The agent checks the artwork at several proportions, presents the sheet and sample for review, then reuses the same styles across screens. It compares browser and engine captures and tests the imported controls.

### [play-godot-game](misc/gdx/skills/play-godot-game/SKILL.md)

> Replay the quest in Korean. If the reward panel stays open, show me what blocked the tap and include the script errors.

The agent examines the live controls, targets by ID, path or label, waits for the expected UI change and collects screenshots and events. A covered button is a finding. The skill directs the agent to investigate the obstruction before retrying.

[Install or inspect the skills](GDX.md#agents)

## Engine features

### A loading screen you can direct

Show progress while Godot loads autoloads and the main scene. Turn on `application/boot_splash/show_progress` for the built-in display, or set [your own boot scene](patches/boot-startup-guide.md) in `project.godot`.

```ini
[application]
boot_splash/scene="res://boot/boot_scene.tscn"
```

Use `_boot_progress(fraction, step, what)` to animate a gauge or name the item being loaded. With `_boot_finished()`, the scene stays on top until you free it, giving you time to fade into the title screen. Keep it independent of autoloads.

[Window memory](patches/window-geometry.md) can restore size, position and mode at launch. An optional aspect setting fits the window to the content from the first frame.

### Performance from development to delivery

| Where time or memory goes | What changes |
| --- | --- |
| Repeated test runs | The optional [GDScript cache](patches/gdscript-dev-cache.md) reuses compiled scripts across source runs. |
| Startup in exported games | [Prebuilt GDScript](patches/gdscript-prebuild.md) moves eligible compilation to export. Incompatible scripts fall back to tokens. |
| Peak memory during compilation | [Earlier parser release](patches/gdscript-parser-release.md) limits how many syntax trees stay alive while dependencies compile. This matters on WebAssembly, where the heap retains its high-water mark. |
| Web downloads | `compression/precompress` gzips game and engine files at export. The browser decompresses them even on a static host. |

One [0.1.6 test](ENHANCED_HISTORY.md) reduced the engine’s `.side.wasm` transfer from **42.8 MB to 10.1 MB**. This measures a single file in a dynamic web build.

### Input, animation and platform support

- **Korean on Windows** · The [IME fix](patches/windows-ime-queued-key.md) keeps the caret advancing after Hangul composition in the editor and in-game text fields.
- **Japanese on Linux** · [Automated input tests](patches/linux-ime-japanese.md) cover fcitx5 and Mozc on X11 and Wayland.
- **2D rendering** · Layer fills and shadows with [StyleBoxLayered](enhanced/modules/ui_surface). Use [Spine](enhanced/modules/spine_godot) for skeletal animation.
- **C#** · Separate [experimental .NET web kits](ENHANCED_HISTORY.md#c-net-web-export) support Mono on WebAssembly. The [release archive](ENHANCED_HISTORY.md) also covers Android and iOS trimming and its platform requirements.

## Install

This guide follows `main`. [Build from source](BUILDING.md) for the latest UI tools. Release packages vary by version.

Node.js 22+ · Desktop debug builds for gameplay control · Chrome or Edge for UI conversion

> **Enhanced 1.0.0 · Godot 4.8 stable**
> [Web templates](https://github.com/joygram/godot-enhanced/releases/tag/web-template-4.8.0-1.0.0) · [Desktop editors + GDX](https://github.com/joygram/godot-enhanced/releases/tag/editor-4.8.0-1.0.0)

- **For GDX on main** — clone the repository and follow the [toolchain guide](BUILDING.md). Run the following commands in the source directory. Installation adds the GDX command and agent skills.
- **For a published editor** — choose a [release](https://github.com/joygram/godot-enhanced/releases) or use the [platform installers](ENHANCED_HISTORY.md#installers). Keep the editor and templates on the same version.

```sh
npm run doctor
npm run build
npm run install:local
gdx --help
```

If the shell cannot find `gdx`, add the installer’s bin directory to `PATH` and reopen the terminal.

For web exports, use `npm run local` to build and install the editor with all four web templates.

## Export a web game

Install the matching editor and web templates, add a Web preset, then choose the template that matches your project. The default static build includes SQLite.

| Web preset | Threads on | Threads off |
| --- | --- | --- |
| Built-in modules | `wasm32.zip` | `wasm32.nothreads.zip` |
| GDExtension support | `wasm32.dlink.zip` | `wasm32.nothreads.dlink.zip` |

The table shows the end of each filename. Use the single-threaded option when the host cannot provide cross-origin isolation. Re-export the game pack with the matching editor when changing versions.

## 한국어 안내

**Godot Enhanced는 화면을 만드는 일과 완성된 게임을 테스트하는 일을 GDX로 연결해요.** Claude Code나 Codex에 원하는 화면을 설명하면 에이전트가 시안을 만들고, Godot 씬으로 변환한 뒤, 게임을 실행해 직접 조작할 수 있어요. 개발자도 터미널에서 같은 과정을 재현할 수 있어요.

[UI 제작](#시안에서-게임까지) · [플레이 검증](#플레이-검증) · [에이전트 스킬](#claude-code와-codex에-맡기는-작업) · [엔진 기능](#엔진-기능) · [설치](#설치와-배포) · [한국어 실습](GDX.md#한국어-실습)

### “버튼이 씬에 있는데 왜 안 눌리죠?”

씬 트리에는 버튼이 있어요. 그런데 플레이어가 누른 곳에 다른 노드가 겹쳐 있다면 어떨까요? GDX로 버튼을 눌러 보면 입력을 가로챈 노드의 경로까지 알 수 있어요.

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

[예제 씬](misc/gdx/test/project/main.tscn)에서 버튼을 가린 건 `Cover`라는 이름의 `ColorRect`였어요. 에이전트는 이 경로로 해당 노드의 위치와 입력 설정을 살펴보고, 씬을 수정한 뒤 같은 명령으로 다시 확인할 수 있어요.

**직접 재현하기** · [GDX 설치](#설치와-배포) 후 `misc/gdx/test/project` 폴더에서 위 명령을 실행하세요. 이 예제에서는 일부러 버튼을 가려 뒀어요. 오류 메시지에서 어느 노드가 입력을 가로챘는지 확인해 보세요.

### 시안에서 게임까지

**“보상 창이 열리면 아이템이 차례로 떠오르고, 버튼은 누르는 순간 살짝 들어가게 해 주세요.”**

왼쪽은 [브라우저에서 본 시안](misc/gdx/test/project/ui/reward.html), 오른쪽은 [Godot이 실행한 씬](misc/gdx/test/project/ui/reward.tscn)이에요. 보상 칸은 `GridContainer`, 버튼은 `Button`, 창이 열리고 버튼이 눌리는 동작은 `AnimationPlayer`가 맡아요. 게임은 브라우저 없이 실행돼요.

| 브라우저 시안 | Godot 실행 화면 |
| :---: | :---: |
| <img src="enhanced/reward-design.png" width="280" alt="브라우저의 보상 창"> | <img src="enhanced/reward-godot.png" width="280" alt="Godot의 보상 창"> |

**1. 한 문장으로 화면의 분위기를 잡아요.**

`gdx ui prompt screen`은 화면 구성과 화풍을 이미지 도구에 전달할 프롬프트로 정리해요. `gdx ui concept screen`을 쓰면 로그인된 Codex로 시안까지 그릴 수 있어요. 원하는 그림이 있다면 `--ref`로 색감과 재질, 정보 배치를 참고하게 해요.

**2. 창 하나를 그리면 상점과 인벤토리에도 같은 디자인을 쓸 수 있어요.**

`gdx ui theme`은 버튼과 탭, 슬롯, 창틀을 그린 부품 시트에서 공용 스타일과 견본 화면, Godot 테마를 만들어요. 직접 그린 시트는 `--from`으로 가져와요. `parts`로 시트를 나누거나 `zoom`과 `part`로 특정 부품을 따로 살펴보고 추출할 수도 있어요.

비스듬한 끝단이나 중앙 문양이 있는 **비정형 프레임**도 화면 폭에 맞춰 늘어나요. [SurfaceFrame](enhanced/modules/ui_surface/surface_frame.cpp)은 반복할 수 있는 구간만 이어 붙여요. 제목이 길어져도 양끝 장식과 가운데 보석은 원래 모양을 유지해요.

**3. 시안의 움직임까지 Godot 씬으로 옮겨요.**

GDX가 시안의 레이아웃과 움직임을 Godot에서 어떻게 구현하는지 살펴볼까요?

| 시안에서 설계한 요소 | 게임에서 구현되는 방식 |
| --- | --- |
| 행과 열, 아이템 격자, 스크롤 목록 | Godot 컨테이너와 컨트롤로 배치해요 |
| 겹친 그라데이션, 안쪽 그림자, 테두리 | `StyleBoxLayered`와 테마 리소스로 표현해요 |
| 창이 떠오르고 아이템이 차례로 등장하는 연출 | `opacity`와 `transform` 키프레임, 시작 지연을 네이티브 애니메이션으로 변환해요 |
| 누르면 작아졌다가 튀어 오르는 버튼 | `:active`와 `transition`으로 누름과 복귀를 구분하고 `linear(...)`로 탄성 곡선을 지정해요 |

[지원하는 CSS 범위](misc/gdx/skills/make-godot-ui/SKILL.md)에 맞춰 HTML 원본을 수정해요. `check`로 여러 해상도의 브라우저와 Godot 화면을 비교하고, `import`로 씬을 저장한 뒤 `play`에서 스크롤과 버튼 반응을 시험해요. 생성된 씬을 손으로 수정했다면 가져오기가 멈춰 변경 내용을 보호해요.

### 플레이 검증

[보상 창 실행 예제](#gdx-cli)에서 HTML의 `reward.take`를 그대로 지정하면 GDX가 실행 중인 씬에서 해당 버튼을 찾아 눌러요.

보상 창이 닫힌 장면만 보면 아이템이 몇 개 지급됐는지 알기 어려워요. GDX CLI에서는 **플레이어가 본 화면, 입력 직후의 이벤트, 게임이 기록한 값**을 한 세션에서 대조할 수 있어요.

| 확인할 내용 | GDX CLI |
| --- | --- |
| 특정 기기 크기와 언어에서만 생기는 문제 | `run --size`와 `--lang`으로 재현하고 `--session`으로 세션을 나눠요 |
| 버튼의 위치와 상태 | `tree`로 찾고 `inspect`로 속성을 읽고 `shot`으로 해당 영역을 캡처해요 |
| 실제 조작과 화면 전환 | `tap`, `drag`, `key`, `type`, `action`으로 입력하고 `wait`로 대상이 나타나거나 사라질 때까지 기다려요 |
| 게임 규칙과 오류 | `offers`로 등록된 기능을 조회하고 `state`로 상황을 설정해요. `command`로 동작을 실행하고 `probe`와 `events`로 결과를 확인해요 |

[직접 실행할 수 있는 예제](#first-session)에서는 카운터를 7로 맞추고 `id:add` 버튼을 눌러요. 조회값은 8이고 이벤트에는 7과 8이 차례로 남아요. 인벤토리 수량처럼 게임마다 의미가 다른 값은 [게임 코드에서 조회 함수를 등록](misc/gdx/test/project/main.gd)해 검사해요.

### Claude Code와 Codex에 맡기는 작업

**[make-godot-ui](misc/gdx/skills/make-godot-ui/SKILL.md)**는 부품을 좁게, 넓게, 길게 늘려 장식이 잘리거나 겹치지 않는지 살펴봐요. 부품 시트와 견본을 먼저 보여 주고, 같은 스타일로 화면을 만든 뒤 해상도별 렌더링을 비교해요.

**[play-godot-game](misc/gdx/skills/play-godot-game/SKILL.md)**은 게임을 실행하고 조작할 대상을 찾아요. 예를 들어 버튼이 눌리지 않으면 다른 패널에 가렸는지, 비활성 상태인지 확인해요. 다음 화면이 나타날 때까지 기다리고 오류와 스크립트 호출 기록을 수집해요.

두 스킬은 `reward.take` 같은 ID를 공유해요. 버튼 문구를 번역하거나 위치를 바꿔도 같은 ID로 플레이 검사를 반복할 수 있어요. [스킬 설치와 확인](GDX.md#스킬-설치-확인)

### 엔진 기능

#### 메인 씬이 뜨기 전부터 연출하는 로딩 화면

프로젝트 설정에서 `application/boot_splash/show_progress`를 켜면 오토로드와 메인 씬을 읽는 동안 진행률과 현재 항목을 표시해요. `application/boot_splash/scene`에 가벼운 씬을 지정하면 게임의 미술과 애니메이션으로 첫 화면을 꾸밀 수 있어요.

`_boot_progress`로 진행률을 받아 게이지를 움직이고, `_boot_finished`에서 타이틀 화면이 준비될 때까지 로딩 씬을 유지한 뒤 서서히 걷어낼 수 있어요. [로딩 씬 코드와 설정](patches/boot-startup-guide.md)

[창 크기와 위치 기억](patches/window-geometry.md)을 켜면 시작부터 지난번에 사용한 위치와 크기로 창이 열려요. 화면 비율에 맞춰 창을 조정하는 옵션도 있어요.

#### 개발 중 반복 실행부터 웹 배포까지

| 구간 | 엔진 개선 |
| --- | --- |
| 개발 중 재실행 | [GDScript 캐시](patches/gdscript-dev-cache.md)를 켜면 이전에 컴파일한 결과를 재사용해요 |
| 배포판 시작 | [사전 컴파일](patches/gdscript-prebuild.md)로 지원되는 스크립트의 분석과 컴파일을 내보내기 시점에 처리해요 |
| 메모리 사용 | [파서 해제 시점 조정](patches/gdscript-parser-release.md)으로 의존 스크립트를 컴파일할 때 구문 트리가 동시에 메모리에 남는 양을 줄여요 |
| 웹 다운로드 | `compression/precompress`로 내보낼 때 미리 압축하고 브라우저에서 풀어요. 서버에 따로 압축 설정을 할 필요가 없어요 |

[0.1.6 측정 기록](ENHANCED_HISTORY.md)에서 웹 엔진의 `.side.wasm` 파일 전송량은 **42.8 MB에서 10.1 MB로** 줄었어요. 동적 링크 빌드의 해당 파일만 측정한 수치예요.

#### 한글 입력 패치

- **Windows 한글** · 편집기와 게임의 `LineEdit`, `TextEdit`에서 한 음절을 확정한 뒤 다음 글자를 입력할 때 커서가 멈추던 [IME 문제를 수정](patches/windows-ime-queued-key.md)했어요.
- **Linux 일본어** · X11과 Wayland에서 fcitx5와 Mozc로 [일본어 입력을 자동 검증](patches/linux-ime-japanese.md)해요.

#### 그래픽과 플랫폼

- **2D** · [Spine 모듈](enhanced/modules/spine_godot)로 뼈대 애니메이션을 재생하고 [UI 모듈](enhanced/modules/ui_surface)로 여러 겹의 표면과 비정형 프레임을 그려요.
- **웹** · 정적 빌드에는 [SQLite](patches/sqlite-module.md)가 내장돼요. 외부 GDExtension이 필요하면 동적 링크 빌드를 선택하세요. 두 방식 모두 스레드 사용 여부를 선택할 수 있어요.
- **C#** · [실험용 .NET 웹 키트](ENHANCED_HISTORY.md#c-net-web-export)는 별도로 배포해요. Android와 iOS의 코드 트리밍 적용 조건은 [버전별 기록](ENHANCED_HISTORY.md#한국어-안내)에서 확인하세요.

### 설치와 배포

[편집기와 GDX](https://github.com/joygram/godot-enhanced/releases/tag/editor-4.8.0-1.0.0) · [웹 템플릿](https://github.com/joygram/godot-enhanced/releases/tag/web-template-4.8.0-1.0.0) · [최신 소스 빌드](BUILDING.md) · [템플릿 선택](#export-a-web-game)

최신 UI 제작 기능은 `main` 소스를 기준으로 설명해요. 배포판은 편집기와 템플릿의 버전을 맞추세요. GDX에는 Node.js 22 이상, 플레이 제어에는 데스크톱 디버그 빌드, HTML 변환에는 Chrome 또는 Edge가 필요해요.

---

**Enhanced & GDX** — Developed by [joygram](https://github.com/joygram). [Enhanced history](https://github.com/joygram/godot-enhanced/commits/main/) · [Preserved engine history](https://github.com/joygram/godot-enhanced/tree/archive/godot-history)

**Upstream reference engine** — [Godot Engine](https://github.com/godotengine/godot/commit/6b1d9928daae3867beddb1110a99468b4b09cf34) · [License](LICENSE.txt) · [Third-party notices](COPYRIGHT.txt)

## Search terms · 검색 키워드

- **Web** — Godot Web export, WebAssembly (WASM), HTML5, SQLite, GDExtension, C# web export, 웹 내보내기, 웹 게임 로딩 최적화
- **GDX** — Godot CLI, AI game testing, Claude Code, Codex, HTML to Godot UI, 게임 자동 테스트, HTML 시안 변환
- **Input** — Godot Korean IME, Hangul input fix, 고도 엔진 한글 입력 패치, LineEdit·TextEdit 커서 오류, Linux Japanese IME, Mozc, 일본어 입력
- **Desktop** — Windows, Linux, macOS, GDScript prebuild, Spine, Godot editor, 고도 엔진 편집기
