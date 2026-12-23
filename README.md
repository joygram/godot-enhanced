<p align="center"><strong><a href="#한국어-안내">한국어</a></strong>　·　<a href="#english">English</a></p>

<p align="center">
  <img src="enhanced/deuki.png" width="96" alt="Deuki · 득이">
  &nbsp;&nbsp;&nbsp;
  <img src="misc/logo/icon.svg" width="96" alt="Godot Engine">
</p>

<h1 align="center">Godot Enhanced</h1>

<p align="center"><b>A game development framework built on Godot 4.8 and GDX</b><br>
Build native UI, playtest the running game and verify changes in game state.</p>

<p align="center"><b>Godot 4.8과 GDX를 통합한 게임 개발 프레임워크</b><br>
네이티브 UI 제작부터 실제 플레이와 게임 데이터 검증까지 한 흐름으로 연결해요.</p>

<p align="center"><a href="https://github.com/joygram/godot-enhanced/releases">Downloads</a>　·　<a href="GDX.md">GDX Manual</a>　·　<a href="BUILDING.md">Build</a>　·　<a href="ENHANCED_HISTORY.md">Release history</a></p>

<p align="center">
  <img src="enhanced/reward-design.png" width="31%" alt="HTML design · HTML 시안">
  <img src="enhanced/reward-godot.png" width="31%" alt="Native Godot controls · Godot 컨트롤">
</p>
<p align="center"><b>HTML → Godot → <code>gdx tap id:reward.take</code></b><br>
Left · HTML design　/　Right · Godot scene<br>
왼쪽은 HTML 시안, 오른쪽은 Godot에서 실행한 씬이에요.</p>

## English

### Try the reward screen

1. Install Node.js 22+ and Chrome or Edge, then [Enhanced with GDX](ENHANCED_HISTORY.md#installers). Check `gdx --help` in a new terminal.
2. Download and extract the [sample source](https://github.com/joygram/godot-enhanced/archive/refs/tags/editor-4.8.0-1.0.1.zip). Open a terminal at the repository root.

```sh
cd misc/gdx/test/project
gdx ui check ui/reward.html --size 360x640,412x915
```

Look for `"elements": 19` and `"defects": []`. Open the paths in `pictures` to compare both sizes. From the same directory, [run the scene and tap Take all](#from-html-id-to-live-input).

[Engine changes](#engine-features) · [Agent setup](#agent-skills) · [Web export](#export-a-web-game)

### Why Godot Enhanced?

**Design the screen once. Regenerate the native scene. Keep the playtest.** GDX UI turns your HTML design into Godot controls and animation tracks. GDX CLI drives those controls in the running game using the IDs you assigned in the design.

> **No MCP server to run. No MCP client to configure.** Once GDX is installed, developers, shell scripts and agents with terminal access run the same commands. Paste a command from an agent session into your terminal to replay that step.

#### Why use GDX UI and GDX CLI together?

We moved the **Take all** button from right to left in the [reward screen](misc/gdx/test/project/ui/reward.html), renamed it **Collect** and regenerated the scene. We kept the HTML ID `reward.take`. At 360 × 640, the button moved from x = 185 to x = 38.

| Godot scene | Input command | Result |
| --- | --- | --- |
| Original · Take all | `gdx tap id:reward.take` | Tap succeeded |
| Rebuilt · Collect | `gdx tap id:reward.take` | Tap succeeded |

**Two layouts, two labels, one unchanged test command.** To verify the reward itself, expose an inventory count through a [game-defined probe](#verify-game-state).

- <strong><a href="#gdx-ui">GDX UI</a></strong> builds a reusable theme from artwork and turns layouts and motion into native Godot scenes.
- <strong><a href="#gdx-cli">GDX CLI</a></strong> drives the live game, diagnoses blocked input and reads game-defined state.
- <strong><a href="#agent-skills">Agent skills</a></strong> give Claude Code and Codex repeatable workflows for both jobs.
- <strong><a href="#engine-features">Engine features</a></strong> give you control over startup, script compilation, memory and web delivery.

[Install](#install) · [Web export](#export-a-web-game) · [GDX manual](GDX.md)

## GDX UI

### One stone frame. Four independent bands of repeatable artwork.

Widen the window and the stonework extends on both sides of the crest. The crest stays centered, the stepped corners keep their proportions and the sloping tab ends keep their angle. **These are native Godot renders of the same theme.**

<p align="center"><img src="enhanced/stone-portrait.png" width="23%" alt="360 × 640"> <img src="enhanced/stone-landscape.png" width="73%" alt="640 × 360"></p>

### Beyond Unity CLI’s runtime controls · From artwork to a playable scene

[Unity CLI with Pipeline](https://unity.com/blog/meet-the-unity-cli) can drive the Editor and development Player, evaluate C# and run custom commands. **GDX also ships the production tools that build the very scene an agent will test.**

| Production stage | Built into GDX |
| --- | --- |
| Art direction | `ui concept` uses Codex to draw a concept or parts sheet. `ui theme --from` accepts your artwork. |
| Adaptive frames | `ui parts` analyzes the silhouette. The stone frame above has **four independent horizontal bands** around a fixed crest. |
| Native UI | `ui import` turns supported HTML and CSS into Godot controls, containers and animation tracks. |
| Playtesting | `ui check` compares renders. `tap` targets the original design ID. `probe` reads game-defined state. |

**One CLI covers all four stages.** This comparison covers the [documented Unity CLI commands](https://docs.unity.com/en-us/unity-cli/reference) and Pipeline. It excludes custom tools and third-party packages.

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

## Agent skills

The installer detects Claude Code and Codex. Run `gdx skill list` to check registration. [Setup](GDX.md#agents)

### [make-godot-ui](misc/gdx/skills/make-godot-ui/SKILL.md)

> Build a quest log and inventory from this reference. Show me how the frame scales before applying it to both screens.

The agent checks ornaments at narrow, wide and tall sizes, presents the sheet and sample, then compares both renderers and tests the controls.

### [play-godot-game](misc/gdx/skills/play-godot-game/SKILL.md)

> Replay the quest in Korean. If the panel stays open, identify what blocked the tap and collect script errors.

The agent targets controls by ID, path or text, waits for the expected change and collects screenshots, events and stack traces.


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

### Korean and Japanese input

- **Korean on Windows** · The [IME fix](patches/windows-ime-queued-key.md) keeps the caret advancing after Hangul composition in the editor and in-game text fields.
- **Japanese on Linux** · [Automated input tests](patches/linux-ime-japanese.md) cover fcitx5 and Mozc on X11 and Wayland.

### Graphics and platforms

- **2D rendering** · Layer fills and shadows with [StyleBoxLayered](enhanced/modules/ui_surface). Use [Spine](enhanced/modules/spine_godot) for skeletal animation.
- **C#** · Separate [experimental .NET web kits](ENHANCED_HISTORY.md#c-net-web-export) support Mono on WebAssembly. The [release archive](ENHANCED_HISTORY.md) also covers Android and iOS trimming and its platform requirements.

## Install

This guide follows `main`. [Build from source](BUILDING.md) for the latest UI tools. Release packages vary by version.

Node.js 22+ · Desktop debug builds for gameplay control · Chrome or Edge for UI conversion

> **Enhanced 1.0.1 · Godot 4.8 stable**
> [Web templates](https://github.com/joygram/godot-enhanced/releases/tag/web-template-4.8.0-1.0.1) · [Desktop editors + GDX](https://github.com/joygram/godot-enhanced/releases/tag/editor-4.8.0-1.0.1)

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

The 1.0.1 release currently lists only the threaded, built-in module template. [Build all four variants locally](BUILDING.md) with `npm run local`.

Install the matching editor and web templates, add a Web preset, then choose the template that matches your project. The default static build includes [SQLite](patches/sqlite-module.md).

| Web preset | Threads on | Threads off |
| --- | --- | --- |
| Built-in modules | `wasm32.zip` | `wasm32.nothreads.zip` |
| GDExtension support | `wasm32.dlink.zip` | `wasm32.nothreads.dlink.zip` |

The table shows the end of each filename. Use the single-threaded option when the host cannot provide cross-origin isolation. Re-export the game pack with the matching editor when changing versions.

## 한국어 안내

### 보상 창 직접 실행하기

1. Node.js 22 이상과 Chrome 또는 Edge를 먼저 설치하세요. [GDX 포함 편집기](ENHANCED_HISTORY.md#installers)를 설치한 뒤 새 터미널에서 `gdx --help`를 확인하세요.
2. [예제 포함 소스](https://github.com/joygram/godot-enhanced/archive/refs/tags/editor-4.8.0-1.0.1.zip)를 풀고 저장소 루트에서 터미널을 여세요.

```sh
cd misc/gdx/test/project
gdx ui check ui/reward.html --size 360x640,412x915
```

예상 결과는 `"elements": 19`와 `"defects": []`예요. `pictures`에 나온 파일을 열면 두 해상도에서 시안과 실행 화면을 비교할 수 있어요. 같은 폴더에서 [씬을 실행하고 Take all 버튼을 눌러 보세요](#html의-id로-실행-중인-게임-조작).

[엔진 변경점](#엔진-기능) · [에이전트 설정](#에이전트-스킬) · [웹 내보내기](#웹-내보내기)

### 왜 Godot Enhanced인가요?

**시안은 한 곳에서 수정하고, 씬은 다시 생성하고, 플레이 테스트는 그대로 써요.** GDX UI가 HTML 시안을 Godot 컨트롤과 애니메이션으로 변환해요. GDX CLI는 시안에서 지정한 ID로 실행 중인 게임을 조작해요.

> **별도 MCP 서버를 띄우거나 클라이언트를 설정할 필요가 없어요.** GDX를 설치하면 개발자와 셸 스크립트, 터미널을 사용할 수 있는 에이전트가 모두 같은 명령을 실행해요. 에이전트가 쓴 명령을 터미널에 붙여 넣으면 해당 단계를 직접 재현할 수 있어요.

#### 왜 GDX UI와 GDX CLI를 함께 쓰나요?

[보상 창](misc/gdx/test/project/ui/reward.html)에서 오른쪽에 있던 **Take all** 버튼을 왼쪽으로 옮기고 문구를 **Collect**로 바꾼 뒤 씬을 다시 생성했어요. HTML의 `reward.take` ID는 유지했어요. 360 × 640 화면에서 버튼의 시작 위치는 x = 185에서 x = 38로 이동했어요.

| Godot 씬 | 입력 명령 | 결과 |
| --- | --- | --- |
| 원본 · Take all | `gdx tap id:reward.take` | 탭 성공 |
| 재생성 · Collect | `gdx tap id:reward.take` | 탭 성공 |

**버튼 위치와 문구가 모두 바뀌어도 테스트 명령은 한 글자도 고칠 필요가 없었어요.** 실제 보상 지급까지 검증하려면 [게임에 등록한 조회 함수](#게임-데이터-검증)로 인벤토리 수량을 확인해요.

- <strong><a href="#gdx-ui-제작">GDX UI</a></strong>가 원화에서 공용 테마를 만들고 레이아웃과 움직임을 Godot 씬으로 옮겨요.
- <strong><a href="#플레이-검증">GDX CLI</a></strong>로 게임을 조작하고 입력을 가로챈 노드와 게임 내부 상태를 확인해요.
- <strong><a href="#에이전트-스킬">에이전트 스킬</a></strong> 두 개로 Claude Code와 Codex에 제작과 검증을 맡겨요.
- <strong><a href="#엔진-기능">엔진 기능</a></strong>으로 초기 로딩을 연출하고 스크립트 컴파일 비용과 메모리 사용량, 웹 전송량을 줄여요.

[설치](#설치와-배포) · [웹 내보내기](#웹-내보내기) · [GDX 실습](GDX.md#한국어-실습)

## GDX UI 제작

### 석재 창틀 하나에 가로 반복 구간만 네 곳

창이 넓어지면 석재 테두리가 중앙 장식 양쪽으로 길어져요. 계단형 모서리와 탭 끝의 기울기도 그대로예요. **같은 테마를 세로와 가로 화면에서 Godot이 직접 렌더링한 결과예요.**

<p align="center"><img src="enhanced/stone-portrait.png" width="23%" alt="360 × 640"> <img src="enhanced/stone-landscape.png" width="73%" alt="640 × 360"></p>

### Unity CLI와 GDX의 차이 · 원화 한 장에서 플레이 가능한 씬까지

[Unity CLI와 Pipeline](https://unity.com/blog/meet-the-unity-cli)은 실행 중인 에디터와 개발용 플레이어를 조작하고 C# 코드와 사용자 정의 명령을 실행할 수 있어요. **GDX는 에이전트가 테스트할 화면을 직접 만드는 제작 도구까지 갖췄어요.**

| 제작 단계 | GDX 기본 제공 기능 |
| --- | --- |
| 원화 제작 | `ui concept`으로 Codex가 시안이나 부품 시트를 그려요. 직접 만든 원화는 `ui theme --from`으로 가져와요. |
| 비정형 프레임 | `ui parts`가 윤곽을 분석해요. 위 석재 창틀은 **중앙 장식을 고정하고 가로 네 구간을 독립적으로 늘려요.** |
| 네이티브 UI | `ui import`가 지원하는 HTML과 CSS를 Godot 컨트롤과 컨테이너, 애니메이션 트랙으로 변환해요. |
| 플레이 검증 | `ui check`로 렌더링 결과를 비교해요. `tap`으로 시안의 ID를 지정해 조작하고 `probe`로 게임이 공개한 값을 읽어요. |

**네 단계가 모두 하나의 CLI에 들어 있어요.** 비교 범위는 [Unity CLI 공식 명령 목록](https://docs.unity.com/en-us/unity-cli/reference)과 Pipeline이에요. 별도로 개발한 도구와 외부 패키지는 제외했어요.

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

## 에이전트 스킬

설치 프로그램이 Claude Code와 Codex를 감지해요. `gdx skill list`로 등록 상태를 확인하세요. [설치 안내](GDX.md#스킬-설치-확인)

### [make-godot-ui](misc/gdx/skills/make-godot-ui/SKILL.md)

> 이 그림을 참고해 퀘스트 목록과 인벤토리를 만들어 줘. 두 화면에 적용하기 전에 창틀이 폭에 따라 어떻게 달라지는지 보여 줘.

에이전트가 좁고 넓고 긴 화면에서 장식을 검사하고 부품 시트와 견본을 먼저 보여 줘요. 이어서 브라우저와 엔진 화면을 비교하고 컨트롤을 조작해요.

### [play-godot-game](misc/gdx/skills/play-godot-game/SKILL.md)

> 한국어로 퀘스트를 다시 진행해 줘. 창이 닫히지 않으면 탭을 가로챈 노드를 찾고 스크립트 오류도 수집해 줘.

에이전트가 ID, 경로 또는 문구로 대상을 찾아요. 예상한 변화가 나타날 때까지 기다리고 화면과 이벤트, 오류 호출 기록을 수집해요.


## 엔진 기능

### 메인 씬이 뜨기 전부터 연출하는 로딩 화면

프로젝트 설정에서 `application/boot_splash/show_progress`를 켜면 오토로드와 메인 씬을 읽는 동안 진행률과 현재 항목을 표시해요. `application/boot_splash/scene`에 가벼운 씬을 지정하면 게임의 미술과 애니메이션으로 첫 화면을 꾸밀 수 있어요.

`_boot_progress`로 진행률을 받아 게이지를 움직이고, `_boot_finished`에서 타이틀 화면이 준비될 때까지 로딩 씬을 유지한 뒤 서서히 걷어낼 수 있어요. [로딩 씬 코드와 설정](patches/boot-startup-guide.md)

[창 크기와 위치 기억](patches/window-geometry.md)을 켜면 시작부터 지난번에 사용한 위치와 크기로 창이 열려요. 화면 비율에 맞춰 창을 조정하는 옵션도 있어요.

부트 씬은 오토로드에 의존하지 않도록 구성하세요.

```ini
[application]
boot_splash/scene="res://boot/boot_scene.tscn"
```

### 개발 중 반복 실행부터 웹 배포까지

| 구간 | 엔진 개선 |
| --- | --- |
| 개발 중 재실행 | [GDScript 캐시](patches/gdscript-dev-cache.md)를 켜면 이전에 컴파일한 결과를 재사용해요 |
| 배포판 시작 | [사전 컴파일](patches/gdscript-prebuild.md)로 지원되는 스크립트의 분석과 컴파일을 내보내기 시점에 처리해요 |
| 메모리 사용 | [파서 해제 시점 조정](patches/gdscript-parser-release.md)으로 의존 스크립트를 컴파일할 때 구문 트리가 동시에 메모리에 남는 양을 줄여요 |
| 웹 다운로드 | `compression/precompress`로 내보낼 때 미리 압축하고 브라우저에서 풀어요. 서버에 따로 압축 설정을 할 필요가 없어요 |

[0.1.6 측정 기록](ENHANCED_HISTORY.md)에서 웹 엔진의 `.side.wasm` 파일 전송량은 **42.8 MB에서 10.1 MB로** 줄었어요. 동적 링크 빌드의 해당 파일만 측정한 수치예요.

### 한글 입력 패치

- **Windows 한글** · 편집기와 게임의 `LineEdit`, `TextEdit`에서 한 음절을 확정한 뒤 다음 글자를 입력할 때 커서가 멈추던 [IME 문제를 수정](patches/windows-ime-queued-key.md)했어요.
- **Linux 일본어** · X11과 Wayland에서 fcitx5와 Mozc로 [일본어 입력을 자동 검증](patches/linux-ime-japanese.md)해요.

### 그래픽과 플랫폼

- **2D** · [Spine 모듈](enhanced/modules/spine_godot)로 뼈대 애니메이션을 재생하고 [UI 모듈](enhanced/modules/ui_surface)로 여러 겹의 표면과 비정형 프레임을 그려요.
- **웹** · 정적 빌드에는 [SQLite](patches/sqlite-module.md)가 내장돼요. 외부 GDExtension이 필요하면 동적 링크 빌드를 선택하세요. 두 방식 모두 스레드 사용 여부를 선택할 수 있어요.
- **C#** · [실험용 .NET 웹 키트](ENHANCED_HISTORY.md#c-net-web-export)는 별도로 배포해요. Android와 iOS의 코드 트리밍 적용 조건은 [버전별 기록](ENHANCED_HISTORY.md#한국어-안내)에서 확인하세요.

## 설치와 배포

[편집기와 GDX](https://github.com/joygram/godot-enhanced/releases/tag/editor-4.8.0-1.0.1) · [웹 템플릿](https://github.com/joygram/godot-enhanced/releases/tag/web-template-4.8.0-1.0.1) · [최신 소스 빌드](BUILDING.md) · [템플릿 선택](#웹-내보내기)

최신 UI 제작 기능은 `main` 소스를 기준으로 설명해요. 배포판은 편집기와 템플릿의 버전을 맞추세요. GDX에는 Node.js 22 이상, 플레이 제어에는 데스크톱 디버그 빌드, HTML 변환에는 Chrome 또는 Edge가 필요해요.

[빌드 도구 설정](BUILDING.md)을 마친 뒤 저장소 루트에서 실행하세요. [플랫폼별 설치 프로그램](ENHANCED_HISTORY.md#installers)도 제공해요.

```sh
npm run doctor
npm run build
npm run install:local
gdx --help
```

명령을 찾지 못하면 설치한 bin 폴더를 `PATH`에 추가하고 터미널을 다시 여세요. `npm run local`은 편집기와 웹 템플릿 네 가지를 함께 빌드하고 설치해요.

## 웹 내보내기

현재 1.0.1 배포 페이지에는 스레드를 사용하는 내장 모듈 템플릿만 있어요. [빌드 환경 설정](BUILDING.md) 후 `npm run local`로 네 종류를 모두 만들 수 있어요.

Web 프리셋에서 다음 파일명으로 끝나는 템플릿을 선택하세요.

| 웹 프리셋 | 스레드 사용 | 단일 스레드 |
| --- | --- | --- |
| 내장 모듈 | `wasm32.zip` | `wasm32.nothreads.zip` |
| GDExtension 지원 | `wasm32.dlink.zip` | `wasm32.nothreads.dlink.zip` |

호스팅 환경이 교차 출처 격리를 지원하지 않으면 단일 스레드 템플릿을 선택하세요. 버전을 바꿀 때는 같은 버전의 편집기로 게임 팩을 다시 내보내세요.

---

**Enhanced & GDX** — Developed by [joygram](https://github.com/joygram). [Enhanced history](https://github.com/joygram/godot-enhanced/commits/main/) · [Preserved engine history](https://github.com/joygram/godot-enhanced/tree/archive/godot-history)

**Upstream reference engine** — [Godot Engine](https://github.com/godotengine/godot/commit/6b1d9928daae3867beddb1110a99468b4b09cf34) · [License](LICENSE.txt) · [Third-party notices](COPYRIGHT.txt)

## Search terms · 검색 키워드

- **Web** — Godot Web export, WebAssembly (WASM), HTML5, SQLite, GDExtension, C# web export, 웹 내보내기, 웹 게임 로딩 최적화
- **GDX** — Godot CLI, AI game testing, Claude Code, Codex, HTML to Godot UI, 게임 자동 테스트, HTML 시안 변환
- **Input** — Godot Korean IME, Hangul input fix, 고도 엔진 한글 입력 패치, LineEdit·TextEdit 커서 오류, Linux Japanese IME, Mozc, 일본어 입력
- **Desktop** — Windows, Linux, macOS, GDScript prebuild, Spine, Godot editor, 고도 엔진 편집기
