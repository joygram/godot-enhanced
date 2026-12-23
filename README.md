<p align="center">
  <img src="enhanced/deuki.png" width="108" alt="Deuki · 득이">
  &nbsp;&nbsp;&nbsp;
  <img src="misc/logo/icon.svg" width="108" alt="Godot Engine">
</p>

<h1 align="center">Godot Enhanced</h1>

<p align="center"><b>Godot with GDX built into the engine</b><br>
Design native UI, play the game and verify game state from the same CLI.<br>
GDX를 엔진에 내장한 Godot 배포판<br>
UI 제작부터 실제 플레이와 게임 내부 상태 검증까지 하나의 CLI로 연결해요.</p>

<h1 align="center">Godot Enhanced</h1>

<p align="center"><b>Build native Godot UI from HTML. Playtest the running game from your terminal.</b><br>
HTML 시안을 Godot 씬으로 만들고, 터미널에서 실제 게임을 조작해 보세요.</p>

<p align="center"><a href="#why-godot-enhanced">English</a> · <a href="#한국어-안내">한국어</a> · <a href="GDX.md">GDX manual</a> · <a href="#install">Install</a> · <a href="BUILDING.md">Build from source</a> · <a href="ENHANCED_HISTORY.md">Release history</a></p>

## Why Godot Enhanced?

**Godot Enhanced ships the engine, the GDX CLI and two agent skills together.** The [native GDX module](enhanced/modules/gdx/register_types.cpp) starts on request when Godot initializes the scene system. In a desktop debug session, the [CLI](misc/gdx/gdx.mjs) can read live nodes, send player input and call checks that your game exposes.

Imagine testing a quest reward. A screenshot shows the reward panel. A game-defined probe can also tell you whether the inventory received the item. Developers, Claude Code and Codex can repeat both checks in the same session.

| GDX integration | What you can do |
| --- | --- |
| [Native UI authoring](GDX.md#design) | Compare HTML and Godot at multiple sizes, import an editable `.tscn` and try its interactions. |
| [Live scene inspection](GDX.md#play) | Find controls with `tree`, read properties with `inspect` and capture the viewport with `shot`. |
| [Gameplay automation](GDX.md#play) | Tap, drag or press a key, wait for a control and collect events. Use named sessions for parallel runs. |
| [Game-defined checks](misc/gdx/test/project/main.gd) | Discover registered states, probes, commands and events with `offers`. Set up a scenario with `state` and read the result with `probe`. |
| [Agent skills](#gdx-skills-for-claude-code-and-codex) | Use `make-godot-ui` for design and import, then `play-godot-game` for runtime checks. |

Beyond GDX, Enhanced adds [four web export options](#export-a-web-game), built-in SQLite in static web builds, [GDScript precompilation and input fixes](#engine-features).

**RPG2D median startup time** fell **11.8% on Windows** and **4.7% in Chrome** from Enhanced 0.3.10 to 1.0.0. The [benchmark](PERFORMANCE-1.0.0.md) also spans a Godot upgrade from 4.7.2 to 4.8.

> **Enhanced 1.0.0 · Godot 4.8 stable**
> [Web templates](https://github.com/joygram/godot-enhanced/releases/tag/web-template-4.8.0-1.0.0) · [Desktop editors + GDX](https://github.com/joygram/godot-enhanced/releases/tag/editor-4.8.0-1.0.0)

## Check a game value from the terminal

The [sample project](misc/gdx/test/project/main.gd) registers a counter setter and a probe in GDScript. With [GDX installed](#install), run this from `misc/gdx/test/project`. The probe should return `7`.

```sh
gdx run --visible
gdx offers
gdx state count.set value=7
gdx probe count
gdx stop
```

## From a screen design to a playable test

1. Design the screen in a project-local HTML file. Name interactive elements with stable IDs.
2. Compare browser and Godot layouts at multiple sizes with `gdx ui check`. Inspect text wrapping and hit areas.
3. Generate a native scene with `gdx ui import`. Preview scrolling, presses and transitions with `gdx ui play`.
4. Connect game logic and repeat the player journey with `gdx tap`, `wait` and `shot`. [Follow the UI walkthrough](GDX.md#screen-workflow).

## GDX skills for Claude Code and Codex

The editor installer registers two skills for detected agents. Run `gdx skill list` to check availability. [Registration paths and manual setup](GDX.md#agents)

| Skill | Example request |
| --- | --- |
| `play-godot-game` | “Open the quest log, tap Accept and capture the screen and errors if the log stays open.” |
| `make-godot-ui` | “Compare this HTML quest panel at two phone widths, import it as a scene and check scrolling.” |

## First session

Use Node.js 22+ and a matching Enhanced desktop editor. Run these commands in a project with a main scene after [installing GDX](#install).

```sh
gdx run --visible --size 412x915
gdx tree --controls --visible
gdx shot --out first-screen.png
gdx stop
```

The tree identifies controls in the game. Use a target from that tree to test a click and capture the result. [Try the complete interaction](GDX.md#play).

## Install

- **For GDX on main** — clone the repository and follow the [toolchain guide](BUILDING.md). Run the following commands in the source directory. Installation adds the GDX command and agent skills.
- **For a published editor** — choose a [release](https://github.com/joygram/godot-enhanced/releases) or use the [platform installers](ENHANCED_HISTORY.md#installers). Keep the editor and templates on the same version.

```sh
npm run doctor
npm run build
npm run install:local
gdx --help
```

If the shell cannot find `gdx`, add the installer’s bin directory to `PATH` and reopen the terminal.

For web exports, use `npm run local` to build and install the editor with all four web templates. GDX gameplay control runs in desktop debug builds. UI conversion also needs Chrome or Edge.

## Performance on one RPG2D project

| Median startup | Enhanced 0.3.10 | Enhanced 1.0.0 | Change |
| --- | ---: | ---: | ---: |
| Local Chrome web build | 7.230 s | 6.893 s | **−4.7%** |
| Windows editor running the game | 22.284 s | 19.652 s | **−11.8%** |

Each version ran three times per target. Windows rendering held near 32 FPS. The headless script test varied by platform, including a 2.5% increase in update time on Linux x64. [See the workload, raw startup samples and limitations](PERFORMANCE-1.0.0.md).

## Engine features

| Area | What changes for your project |
| --- | --- |
| Startup | Keep the loading window responsive and precompile eligible GDScript during export. |
| WebAssembly | Choose single-threaded or threaded templates, each available with static linking or GDExtension support. |
| SQLite | Use the built-in database in static web builds without loading a separate WASM extension. |
| Rendering | Combine fills and shadows with `StyleBoxLayered`. Use the integrated Spine module for skeletal animation. |
| Input | [Windows Korean IME fix](patches/windows-ime-queued-key.md) for Hangul caret movement and [Linux Japanese input tests](patches/linux-ime-japanese.md) for Mozc on X11 and Wayland. |
| C# | Use the dedicated [.NET export instructions](ENHANCED_HISTORY.md#c-net-web-export) for the matching release. |

**Release scope** — The 1.0.0 editor and GDScript web templates ship separately from the .NET kits. Historical measurements apply to the versions listed in the archive.

## Export a web game

Install the matching editor and web templates, add a Web preset, then choose the template that matches your project. The default static build includes SQLite.

| Web preset | Threads on | Threads off |
| --- | --- | --- |
| Built-in modules | `wasm32.zip` | `wasm32.nothreads.zip` |
| GDExtension support | `wasm32.dlink.zip` | `wasm32.nothreads.dlink.zip` |

The table shows the end of each filename. Use the single-threaded option when the host cannot provide cross-origin isolation. Re-export the game pack with the matching editor when changing versions.

## 한국어 안내

**Godot Enhanced는 GDX를 엔진에 내장하고 CLI와 에이전트 스킬 두 개를 함께 제공하는 Godot 배포판이에요.** Godot이 씬 시스템을 초기화할 때 요청에 따라 [GDX 모듈](enhanced/modules/gdx/register_types.cpp)을 시작해요. 데스크톱 디버그 세션에서 개발자와 에이전트가 같은 명령으로 게임을 조작하고 결과를 확인할 수 있어요.

퀘스트 보상을 예로 들면, 화면 캡처로 보상 창이 떴는지 확인하고 게임에 등록한 조회 함수로 인벤토리에 아이템이 실제로 들어왔는지까지 검사할 수 있어요.

| GDX 지원 범위 | 사용 방법 |
| --- | --- |
| [UI 제작](GDX.md#ui-제작-과정) | HTML 시안을 여러 해상도에서 비교하고 편집 가능한 Godot 씬으로 변환해요. |
| [실행 중인 씬 검사](GDX.md#플레이-검사) | `tree`로 버튼을 찾고 `inspect`로 속성을 읽은 뒤 `shot`으로 화면을 저장해요. |
| 플레이 자동화 | 탭·드래그·키 입력을 보내고 `wait`로 다음 화면을 기다려요. 세션에 이름을 붙여 여러 실행을 병렬로 검사할 수 있어요. |
| [게임 내부 상태 검증](misc/gdx/test/project/main.gd) | `offers`로 게임이 등록한 상태·조회 함수·명령·이벤트를 확인하고 `state`로 상황을 설정한 뒤 `probe`로 결과를 읽어요. |
| [Claude Code·Codex 연동](#설치되는-에이전트-스킬) | `make-godot-ui`로 화면을 만들고 `play-godot-game`으로 플레이를 검증해요. |

[카운터 예제](#check-a-game-value-from-the-terminal)에서는 게임이 등록한 `count.set`으로 값을 7로 설정한 뒤 `gdx probe count`로 같은 값이 나오는지 확인해요.

### RPG2D에서 측정한 시작 시간

| 실행 환경 | Enhanced 0.3.10 | Enhanced 1.0.0 | 단축률 |
| --- | ---: | ---: | ---: |
| Windows 편집기에서 게임 실행 | 22.284초 | 19.652초 | **11.8%** |
| 로컬 Chrome 웹 빌드 | 7.230초 | 6.893초 | **4.7%** |

한 프로젝트에서 환경별로 세 번씩 실행한 중앙값이에요. Godot도 4.7.2에서 4.8로 바뀌어 GDX만의 효과는 분리할 수 없어요. Windows 렌더링은 약 32 FPS로 비슷했고 Linux x64 헤드리스 테스트의 스크립트 업데이트 시간은 2.5% 늘었어요. [측정 조건과 원본 기록](PERFORMANCE-1.0.0.md)

### 엔진 기능과 GDX 활용

내보낼 때 지원되는 GDScript를 미리 컴파일하고, 로딩 중에도 창이 입력에 반응하도록 해요. UI에는 `StyleBoxLayered`로 채움과 그림자를 겹치고, 캐릭터에는 내장 Spine 모듈로 뼈대 애니메이션을 적용할 수 있어요. [한글 입력 패치](#한글-입력-패치)도 포함돼요.

[한글 실습 매뉴얼](GDX.md#한국어-실습) · [플랫폼별 성능 비교](PERFORMANCE-1.0.0.md) · [소스 빌드](BUILDING.md) · [기존 설치법과 변경 이력](ENHANCED_HISTORY.md#한국어-안내)

웹 배포에는 SQLite를 내장한 정적 빌드와 GDExtension을 지원하는 dlink 빌드가 있어요. 각각 스레드 사용 여부에 따라 [네 가지 템플릿](#export-a-web-game) 중 하나를 선택하세요.

### 설치되는 에이전트 스킬

편집기 설치 시 감지된 Claude Code와 Codex에 두 스킬의 연결 파일을 등록해요. [등록 위치와 수동 설치](GDX.md#스킬-설치-확인)를 확인하세요.

- **play-godot-game** — 게임 실행, 노드 탐색, 입력 재현, 화면 캡처, 오류 확인
- **make-godot-ui** — HTML 시안 제작, 해상도별 비교, Godot 씬 생성, 실제 조작 검수

[버튼 하나로 배우는 UI 제작 과정](GDX.md#ui-제작-과정)에서 화면 설계부터 게임 연결까지 따라 할 수 있어요.

### 첫 실행

Node.js 22 이상과 [GDX 포함 편집기](#install)를 설치하고 메인 씬이 있는 프로젝트 폴더에서 [첫 실행 예제](#first-session)를 따라 하세요. 데스크톱 디버그 빌드에서 게임을 조작할 수 있고, HTML 변환에는 Chrome이나 Edge가 필요해요.

### 한글 입력 패치

Windows에서 Godot 편집기나 게임의 `LineEdit`·`TextEdit`에 한글을 입력할 때, 음절을 확정한 뒤 다음 글자를 쳐도 커서가 움직이지 않나요? [Godot 한글 IME 패치](patches/windows-ime-queued-key.md)에서 이 증상의 원인과 수정 내용을 확인하세요.

Linux에서 일본어 입력을 확인하려면 [Mozc와 fcitx5 검증 안내](patches/linux-ime-japanese.md)를 참고하세요. X11과 Wayland의 검사 방법을 각각 설명해요.

**Enhanced 1.0.0**의 [웹 템플릿](https://github.com/joygram/godot-enhanced/releases/tag/web-template-4.8.0-1.0.0)과 [GDX 포함 편집기](https://github.com/joygram/godot-enhanced/releases/tag/editor-4.8.0-1.0.0)를 같은 버전으로 사용하세요. 웹 템플릿 선택은 [내보내기 표](#export-a-web-game)를 참고하세요.

---

**Enhanced & GDX** — Developed by [joygram](https://github.com/joygram). [Enhanced history](https://github.com/joygram/godot-enhanced/commits/main/) · [Preserved engine history](https://github.com/joygram/godot-enhanced/tree/archive/godot-history)

**Upstream reference engine** — [Godot Engine](https://github.com/godotengine/godot/commit/6b1d9928daae3867beddb1110a99468b4b09cf34) · [License](LICENSE.txt) · [Third-party notices](COPYRIGHT.txt)

## Search terms · 검색 키워드

- **Web** — Godot Web export, WebAssembly (WASM), HTML5, SQLite, GDExtension, C# web export, 웹 내보내기, 웹 게임 로딩 최적화
- **GDX** — Godot CLI, AI game testing, Claude Code, Codex, HTML to Godot UI, 게임 자동 테스트, HTML 시안 변환
- **Input** — Godot Korean IME, Hangul input fix, 고도 엔진 한글 입력 패치, LineEdit·TextEdit 커서 오류, Linux Japanese IME, Mozc, 일본어 입력
- **Desktop** — Windows, Linux, macOS, GDScript prebuild, Spine, Godot editor, 고도 엔진 편집기
