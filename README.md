<p align="center"><strong><a href="#왜-godot-enhanced인가">한국어</a></strong>　·　<a href="#why-godot-enhanced">English</a></p>

<p align="center">
  <img src="enhanced/deuki.png" width="96" alt="Deuki · 득이">
  &nbsp;&nbsp;&nbsp;
  <img src="misc/logo/icon.svg" width="96" alt="Godot Engine">
</p>

<h1 align="center">Godot Enhanced</h1>

<p align="center"><strong>Keep your C#. Make the engine yours.</strong><br>
<strong>C#은 그대로, 엔진은 내 게임에 맞게.</strong></p>

<p align="center"><a href="#c-games-in-the-browser"><b>YangVil · Unity WebGL 21.8 MB → Godot Enhanced 12.2 MB</b></a><br>
44% less data transferred for the same game · <a href="#c-게임을-브라우저로">같은 게임의 웹 전송량 44% 감소</a></p>

<p align="center"><a href="https://github.com/joygram/godot-enhanced/releases/tag/editor-4.8.0-1.0.1">Editor + GDX</a> · <a href="https://github.com/joygram/godot-enhanced/releases/tag/web-template-4.8.0-1.0.1">Web templates</a> · <a href="https://github.com/joygram/godot-enhanced/releases/tag/dotnet-web-4.8.0-1.0.1">C# Web (experimental)</a></p>
<p align="center"><a href="ENHANCED_HISTORY.md#installers">Install</a> · <a href="GDX.md">GDX manual</a> · <a href="BUILDING.md">Build</a> · <a href="ENHANCED_HISTORY.md">Release history</a> · <a href="#왜-godot-enhanced인가">한국어</a></p>

<a id="english"></a>

## Why Godot Enhanced?

**How much of a Unity game can you keep when you change engines?** When we ported [YangVil](https://github.com/joygram/yangvil-godot-csharp), we kept **693 of 702 lines of C# game rules**, every image and every data table. We rebuilt the interface with Godot nodes. The browser build transferred 44% less data, though Unity reached the first screen sooner. [Compare the builds](#c-games-in-the-browser)

**The engine is part of your project.** Godot Enhanced gives you the [Godot 4.8 source](BUILDING.md) to change and rebuild, from the loading screen to the WebAssembly exporter. We used that freedom to add GDScript caching, precompressed web builds and experimental C# web export.

**Your AI agent can test the game it changes.** GDX lets Codex and Claude Code play a desktop build, inspect values the game exposes and trace failures to a script line. You can repeat the same steps in a terminal.

| Goal | What Enhanced adds |
| --- | --- |
| [Build and test gameplay](#gdx-cli-for-gameplay-testing) | Native input, runtime state, events and script errors for Codex, Claude Code and terminal users |
| [Ship on the web](#c-games-in-the-browser) | Experimental C# export, SQLite or GDExtension, precompression and four GDScript templates |
| [Improve startup](#engine-features) | Animated loading scenes, remembered windows, GDScript caching, precompilation and parser memory improvements |
| [Make native UI](#gdx-ui) | Artwork and HTML to Godot controls, animation tracks, adaptive frames and visual checks |
| [Polish platform builds](#graphics-and-platforms) | Spine, Korean IME fixes, Japanese input tests and mobile C# trimming |

### GDX CLI for gameplay testing

> “Fix the quest that pays twice after a reload. Start just before the hand-in, collect the reward, reload and try again. Show me the inventory count and events for both attempts.”

A coding agent can edit the quest logic and use [play-godot-game](misc/gdx/skills/play-godot-game/SKILL.md) to test the change in a running desktop debug build. Each session has its own save directory. Keep it across restarts to reproduce a save bug or start clean to compare a new game.

1. **Set up** · Discover the states, probes, commands and events registered by the game. The project supplies the quest and inventory hooks.
2. **Play** · Send actions, keys, drags or taps. Wait for a result and capture the scene tree or a screenshot.
3. **Diagnose and retry** · Compare inventory values and events, trace failures to a source line or blocking node, edit the project and repeat the same inputs.

**In the [bundled sample](misc/gdx/test/project/main.gd)** a press changes the counter from **7 to 8**. A save probe writes a file. A deliberate null access returns a stack trace pointing to **`_broken (res://main.gd:46)`**. [Try GDX](GDX.md#play)

[Godot CLI](https://docs.godotengine.org/en/stable/tutorials/editor/command_line_tutorial.html) launches scenes and scripts. [Unity CLI with Pipeline](https://unity.com/blog/meet-the-unity-cli) drives a live Editor or development Player and evaluates C#. Enhanced bundles game-defined checks, native UI production and two agent skills in the editor distribution. The same commands run in a shell without an MCP server.

### C# games in the browser

[Standard Godot 4 web export](https://docs.godotengine.org/en/stable/tutorials/export/exporting_for_web.html) excludes C# projects. Enhanced offers an [experimental .NET 11 WebAssembly path](patches/dotnet-web-export.md).

**[YangVil](https://github.com/joygram/yangvil-godot-csharp)** moved from Unity to Enhanced with changes to **9 of 702 lines** of C# game rules for save serialization. All 28 images and 26 data tables carried over. [Play the port](https://yangvil-godot-csharp.deuklab.workers.dev)

In the [0.3.0 comparison](ENHANCED_HISTORY.md), Enhanced C# transferred **12.2 MB** versus **21.8 MB** for Unity WebGL. Unity reached the first screen sooner, **3.10 s** versus **4.44 s**. These are medians of three uncached runs of this game.

For GDScript, choose [built-in SQLite](patches/sqlite-module.md) or dynamic linking for GDExtension. Both offer single-threaded and multi-threaded builds. [Choose a template](#export-a-web-game)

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

[GDScript to C++ AOT](patches/gdscript-aot.md) is an experiment excluded from release builds.

## GDX UI

[make-godot-ui](misc/gdx/skills/make-godot-ui/SKILL.md) builds a theme from artwork, imports supported HTML and CSS as native Godot controls and animation tracks, and compares browser and engine renders. The design ID becomes the playtest target.

<p align="center">
  <img src="enhanced/reward-design.png" width="31%" alt="HTML design · HTML 시안">
  <img src="enhanced/reward-godot.png" width="31%" alt="Native Godot controls · Godot 컨트롤">
</p>
<p align="center"><b>HTML → Godot → <code>gdx tap id:reward.take</code></b><br>
Left · HTML design　/　Right · Godot scene<br>
왼쪽은 HTML 시안, 오른쪽은 Godot에서 실행한 씬이에요.</p>

### What survived a redesign?

We moved **Take all** from right to left and renamed it **Collect**. Both versions accepted `gdx tap id:reward.take`. The HTML ID survived the rebuild. [Try the reward panel](GDX.md#try-the-reward-screen) · [Verify a state change in the separate counter sample](GDX.md#verify-game-state)

### One theme across screen sizes

<p align="center"><img src="enhanced/stone-portrait.png" width="23%" alt="360 × 640"> <img src="enhanced/stone-landscape.png" width="73%" alt="640 × 360"></p>

Four bands repeat independently around a fixed crest. The agent can show you both Godot renders before rolling the theme out to other screens. [See how the frame works](GDX.md#how-an-irregular-frame-adapts-to-its-content)

## Install

This guide follows `main`. [Build from source](BUILDING.md) for the latest UI tools. Release packages vary by version.

Node.js 22+ · Desktop debug builds for gameplay control · Chrome or Edge for UI conversion

> **Enhanced 1.0.1 · Godot 4.8 stable**
> [Web templates](https://github.com/joygram/godot-enhanced/releases/tag/web-template-4.8.0-1.0.1) · [Desktop editors + GDX](https://github.com/joygram/godot-enhanced/releases/tag/editor-4.8.0-1.0.1)

- **For GDX on main** — clone the repository and follow the [toolchain guide](BUILDING.md). Run the following commands in the source directory. Installation adds the GDX command and agent skills.
- **For a published editor** — choose a [release](https://github.com/joygram/godot-enhanced/releases) or use the [platform installers](ENHANCED_HISTORY.md#installers). The editor, templates, C# kit and bundled GDX share [one Enhanced version](BUILDING.md#버전-기준). Small fixes and refinements bump the patch version, even when only the editor, GDX CLI or bundled skills change.

```sh
npm run doctor
npm run build
npm run install:local
gdx --help
```

If the shell cannot find `gdx`, add the installer’s bin directory to `PATH` and reopen the terminal.

For web exports, use `npm run local` to build and install the editor with all four web templates.

## Export a web game

All four variants are available in [Web templates 1.0.1](https://github.com/joygram/godot-enhanced/releases/tag/web-template-4.8.0-1.0.1).

Install the matching editor and web templates, add a Web preset, then choose the template that matches your project. The default static build includes [SQLite](patches/sqlite-module.md).

| Web preset | Threads on | Threads off |
| --- | --- | --- |
| SQLite (built-in) | `wasm32.zip` | `wasm32.nothreads.zip` |
| GDExtension support | `wasm32.dlink.zip` | `wasm32.nothreads.dlink.zip` |

Release labels describe each variant. The table shows the downloaded filename suffixes. Use the single-threaded option when the host cannot provide cross-origin isolation. Re-export the game pack with the matching editor when changing versions.

<a id="한국어-안내"></a>

## 왜 Godot Enhanced인가?

**Unity에서 만든 게임을 옮길 때, 얼마나 다시 짜야 할까요?** [YangVil](https://github.com/joygram/yangvil-godot-csharp)은 C# 게임 규칙 702줄 중 **693줄**과 이미지·데이터 테이블 전부를 그대로 가져왔어요. UI는 Godot 노드로 다시 만들었어요. 웹 전송량은 44% 줄었고, 첫 화면은 Unity가 더 빨랐어요. [두 빌드의 측정 결과 보기](#c-게임을-브라우저로)

**게임에 맞춰 엔진까지 바꿀 수 있어요.** 로딩 화면부터 WebAssembly 내보내기까지 [Godot 4.8 기반 엔진 소스](BUILDING.md)를 직접 수정하고 빌드할 수 있어요. Enhanced도 이 자유를 활용해 GDScript 캐시와 웹 사전 압축, 실험용 C# 웹 내보내기를 추가했어요.

**기능을 만든 AI 에이전트가 게임 안에서 결과를 확인해요.** Codex와 Claude Code는 GDX로 데스크톱 빌드를 플레이하고, 게임이 공개한 값을 읽고, 오류가 발생한 코드까지 추적해요. 개발자도 같은 명령을 터미널에서 실행해 재현할 수 있어요.

| 하고 싶은 일 | Enhanced가 제공하는 기능 |
| --- | --- |
| [게임 기능 추가와 검증](#gdx-cli로-게임-규칙-검증하기) | Codex·Claude Code용 스킬, 실제 입력, 게임 상태 조회, 이벤트와 오류 추적 |
| [웹으로 출시](#c-게임을-브라우저로) | 실험용 C# 웹 내보내기, SQLite 내장, GDExtension, 사전 압축, GDScript 템플릿 4종 |
| [재실행과 첫 화면 개선](#엔진-기능) | 로딩 씬 연출, 창 위치 복원, GDScript 캐시·사전 컴파일, 파서 메모리 절감 |
| [네이티브 UI 제작](#gdx-ui-제작) | 원화·HTML 기반 테마와 씬, 애니메이션, 비정형 프레임, 렌더링 비교 |
| [플랫폼별 대응](#그래픽과-플랫폼) | Spine 애니메이션, 한글 입력 수정, 일본어 입력 검증, 모바일 C# 앱 용량 최적화 |

### GDX CLI로 게임 규칙 검증하기

> “저장한 게임을 불러오면 퀘스트 보상을 또 받을 수 있어. 완료 직전부터 재현해서 고쳐 줘. 처음 받을 때와 다시 시도할 때의 아이템 수량과 이벤트를 보여 줘.”

에이전트는 퀘스트 코드를 수정하고 [play-godot-game](misc/gdx/skills/play-godot-game/SKILL.md)으로 데스크톱 디버그 빌드를 직접 플레이할 수 있어요. 세션마다 저장 폴더가 분리돼요. 재실행할 때 저장 데이터를 유지해 이어 하기를 검사하거나, 빈 폴더에서 새 게임과 비교할 수 있어요.

1. **상황 준비** · 게임이 공개한 상태 설정·명령·조회 함수와 이벤트를 찾아요. 퀘스트 단계와 인벤토리 수량은 프로젝트 코드에서 등록해요.
2. **플레이** · 액션·키·드래그·탭을 보내고 원하는 화면이 나타나면 씬 트리와 화면을 캡처해요.
3. **원인 추적과 재검사** · 보상 전후의 수량과 이벤트를 대조해요. 오류가 난 코드나 입력을 가로챈 노드를 찾아 수정하고 같은 절차를 반복해요.

**[동봉한 예제 게임](misc/gdx/test/project/main.gd)에서 확인한 결과** · 버튼을 누르자 카운터가 **7에서 8로** 바뀌었어요. 저장 검사로 세션 폴더에 파일을 썼고, 의도적으로 일으킨 오류는 **`_broken (res://main.gd:46)`**까지 추적했어요. [직접 실행하기](GDX.md#한국어-실습)

[Godot CLI](https://docs.godotengine.org/en/stable/tutorials/editor/command_line_tutorial.html)는 씬과 스크립트를 실행해요. [Unity CLI와 Pipeline](https://unity.com/blog/meet-the-unity-cli)은 실행 중인 에디터와 개발용 플레이어를 조작하고 C# 코드를 실행해요. Enhanced는 게임이 직접 정의하는 검증 기능과 네이티브 UI 제작 도구, 에이전트 스킬 두 개를 편집기에 함께 담았어요. 별도 MCP 서버 없이 개발자도 같은 명령을 실행할 수 있어요.

### C# 게임을 브라우저로

[기본 Godot 4의 웹 내보내기](https://docs.godotengine.org/en/stable/tutorials/export/exporting_for_web.html)는 C# 프로젝트를 지원하지 않아요. Enhanced는 [.NET 11 기반 WebAssembly 내보내기](patches/dotnet-web-export.md)를 실험 기능으로 제공해요.

**[YangVil](https://github.com/joygram/yangvil-godot-csharp)**을 Unity에서 Enhanced로 옮길 때 C# 게임 규칙 702줄 중 저장 직렬화 관련 **9줄**을 수정했어요. 이미지 28개와 데이터 테이블 26개는 그대로 썼어요. [브라우저에서 플레이](https://yangvil-godot-csharp.deuklab.workers.dev)

[0.3.0 당시 측정](ENHANCED_HISTORY.md)에서 전송량은 Enhanced C# **12.2 MB**, Unity WebGL **21.8 MB**였어요. 첫 화면까지는 각각 **4.44초**, **3.10초**로 Unity가 빨랐어요. 같은 게임을 캐시 없이 세 번 실행한 중앙값이에요.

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

### Windows 한글과 Linux 일본어 입력

- **Windows 한글** · 편집기와 게임의 `LineEdit`, `TextEdit`에서 한 음절을 확정한 뒤 다음 글자를 입력할 때 커서가 멈추던 [IME 문제를 수정](patches/windows-ime-queued-key.md)했어요.
- **Linux 일본어** · X11과 Wayland에서 fcitx5와 Mozc로 [일본어 입력을 자동 검증](patches/linux-ime-japanese.md)해요.

### 그래픽과 플랫폼

- **2D** · [Spine 모듈](enhanced/modules/spine_godot)로 뼈대 애니메이션을 재생하고 [UI 모듈](enhanced/modules/ui_surface)로 여러 겹의 표면과 비정형 프레임을 그려요.
- **웹** · 정적 빌드에는 [SQLite](patches/sqlite-module.md)가 내장돼요. 외부 GDExtension이 필요하면 동적 링크 빌드를 선택하세요. 두 방식 모두 스레드 사용 여부를 선택할 수 있어요.
- **C#** · [실험용 .NET 웹 키트](ENHANCED_HISTORY.md#c-net-web-export)는 별도로 배포해요. Android와 iOS의 코드 트리밍 적용 조건은 [버전별 기록](ENHANCED_HISTORY.md#한국어-안내)에서 확인하세요.

[GDScript를 C++로 변환하는 AOT](patches/gdscript-aot.md)는 별도 실험이에요. 기본 설정에서 꺼져 있고 배포판에는 포함되지 않아요.

## GDX UI 제작

[make-godot-ui](misc/gdx/skills/make-godot-ui/SKILL.md)가 원화에서 테마를 만들고 지원하는 HTML·CSS를 Godot 컨트롤과 애니메이션으로 변환해요. 브라우저와 엔진의 렌더링을 비교한 뒤 시안의 ID로 게임을 조작해요.

<p align="center">
  <img src="enhanced/reward-design.png" width="31%" alt="HTML design · HTML 시안">
  <img src="enhanced/reward-godot.png" width="31%" alt="Native Godot controls · Godot 컨트롤">
</p>
<p align="center"><b>HTML → Godot → <code>gdx tap id:reward.take</code></b><br>
Left · HTML design　/　Right · Godot scene<br>
왼쪽은 HTML 시안, 오른쪽은 Godot에서 실행한 씬이에요.</p>

### 화면을 다시 만들면 테스트도 다시 짜야 할까요?

보상 창의 **Take all**을 오른쪽에서 왼쪽으로 옮기고 **Collect**로 바꿨어요. 시안의 ID를 유지하자 두 씬 모두 `gdx tap id:reward.take` 한 줄로 눌렸어요.

[보상 창 실습](GDX.md#보상-창-직접-실행하기)에서는 두 해상도에서 요소 19개를 검사했어요. [별도 카운터 예제](GDX.md#게임-데이터-검증)에서는 버튼을 누른 뒤 실제 값이 **7에서 8로** 바뀌었고, 가려진 버튼을 누르자 **`/root/Main/Cover`**가 입력을 막았다고 나왔어요.

### 같은 테마를 세로와 가로 화면에 적용하면

<p align="center"><img src="enhanced/stone-portrait.png" width="23%" alt="360 × 640"> <img src="enhanced/stone-landscape.png" width="73%" alt="640 × 360"></p>

두 화면 모두 Godot에서 렌더링했어요. 중앙 장식은 고정하고 석재 무늬 네 구간을 따로 늘려요. 에이전트가 다른 창에도 테마를 적용하기 전에 모서리와 장식이 잘리는지 직접 볼 수 있어요. [프레임 구조 보기](GDX.md#비정형-프레임이-화면-크기에-맞춰지는-원리)

## 설치와 배포

[편집기와 GDX](https://github.com/joygram/godot-enhanced/releases/tag/editor-4.8.0-1.0.1) · [웹 템플릿](https://github.com/joygram/godot-enhanced/releases/tag/web-template-4.8.0-1.0.1) · [최신 소스 빌드](BUILDING.md) · [템플릿 선택](#웹-내보내기)

최신 UI 제작 기능은 `main` 소스를 기준으로 설명해요. 편집기, 템플릿, C# 키트와 번들 GDX는 [Enhanced 버전 하나](BUILDING.md#버전-기준)를 함께 사용해요. 편집기, GDX CLI, 기본 스킬 중 하나만 소폭 개선해도 배포할 때 패치 버전을 올려요. GDX에는 Node.js 22 이상, 플레이 제어에는 데스크톱 디버그 빌드, HTML 변환에는 Chrome 또는 Edge가 필요해요.

[빌드 도구 설정](BUILDING.md)을 마친 뒤 저장소 루트에서 실행하세요. [플랫폼별 설치 프로그램](ENHANCED_HISTORY.md#installers)도 제공해요.

```sh
npm run doctor
npm run build
npm run install:local
gdx --help
```

명령을 찾지 못하면 설치한 bin 폴더를 `PATH`에 추가하고 터미널을 다시 여세요. `npm run local`은 편집기와 웹 템플릿 네 가지를 함께 빌드하고 설치해요.

## 웹 내보내기

[웹 템플릿 1.0.1](https://github.com/joygram/godot-enhanced/releases/tag/web-template-4.8.0-1.0.1)에서 네 종류 모두 받을 수 있어요.

배포 페이지에서 기능과 스레드 방식을 고른 뒤, 아래 표의 파일명 끝부분으로 다운로드한 ZIP을 확인하세요.

| 웹 프리셋 | 멀티 스레드 (multi-threaded) | 단일 스레드 (single-threaded) |
| --- | --- | --- |
| SQLite 내장 | `wasm32.zip` | `wasm32.nothreads.zip` |
| GDExtension 지원 | `wasm32.dlink.zip` | `wasm32.nothreads.dlink.zip` |

호스팅 환경이 교차 출처 격리를 지원하지 않으면 단일 스레드 템플릿을 선택하세요. 버전을 바꿀 때는 같은 버전의 편집기로 게임 팩을 다시 내보내세요.

---

**Enhanced & GDX** — Developed by [joygram](https://github.com/joygram). [Enhanced history](https://github.com/joygram/godot-enhanced/commits/main/) · [Preserved engine history](https://github.com/joygram/godot-enhanced/tree/archive/godot-history)

**Upstream reference engine** — [Godot Engine](https://github.com/godotengine/godot/commit/6b1d9928daae3867beddb1110a99468b4b09cf34) · [License](LICENSE.txt) · [Third-party notices](COPYRIGHT.txt)
