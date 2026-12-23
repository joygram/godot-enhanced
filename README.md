<p align="center"><strong><a href="#한국어-안내">한국어</a></strong>　·　<a href="#english">English</a></p>

<p align="center">
  <img src="enhanced/deuki.png" width="96" alt="Deuki · 득이">
  &nbsp;&nbsp;&nbsp;
  <img src="misc/logo/icon.svg" width="96" alt="Godot Engine">
</p>

<h1 align="center">Godot Enhanced</h1>

<p align="center"><b>Give your AI agent a feature to build and a game it can play.</b><br>
<b>AI 에이전트가 시안을 만들고, 기능을 붙이고, 직접 플레이하며 고치는 Godot 4.8</b></p>

<p align="center"><a href="https://github.com/joygram/godot-enhanced/releases/tag/editor-4.8.0-1.0.1">Download</a> · <a href="#한국어-안내">한국어 소개</a> · <a href="GDX.md">GDX Manual</a> · <a href="BUILDING.md">Build</a> · <a href="ENHANCED_HISTORY.md">Releases</a></p>

## English

**The button your agent draws is the button it can test.** Godot Enhanced ships two skills for Codex and Claude Code. With GDX, an agent can turn a reference into native UI, wire up game logic in your project, then play the scene and inspect what changed.

> “Add a Collect All button. Match the existing inventory. Show me the phone layout, then check that a second tap doesn't grant the loot twice.”

### What does Enhanced add to Godot and Unity CLI workflows?

[Godot CLI](https://docs.godotengine.org/en/stable/tutorials/editor/command_line_tutorial.html) launches scenes and runs scripts. [Unity CLI with Pipeline](https://unity.com/blog/meet-the-unity-cli) drives a live Editor or development Player and evaluates C#. **Neither CLI documents a built-in path from an HTML design to native controls that remain addressable by their design IDs during play.** GDX ships that path, including browser-to-engine render checks, without an MCP server.

<p align="center">
  <img src="enhanced/reward-design.png" width="31%" alt="HTML design · HTML 시안">
  <img src="enhanced/reward-godot.png" width="31%" alt="Native Godot controls · Godot 컨트롤">
</p>
<p align="center"><b>HTML → Godot → <code>gdx tap id:reward.take</code></b><br>
Left · HTML design　/　Right · Godot scene<br>
왼쪽은 HTML 시안, 오른쪽은 Godot에서 실행한 씬이에요.</p>

| What you delegate | What the agent can show you |
| --- | --- |
| Design the panel | [make-godot-ui](misc/gdx/skills/make-godot-ui/SKILL.md) reuses the project theme or builds one from a reference. Review the parts and sample before applying them. |
| Implement collection | The coding agent connects the native button to your inventory logic and exposes a count through a game-defined probe. |
| Test the change | [play-godot-game](misc/gdx/skills/play-godot-game/SKILL.md) can tap twice, read the count after each tap and capture events. |
| Fix a failure | If an overlay intercepts input, GDX names the blocking node. The agent can edit the source and replay the same input. |

### What survived a redesign?

We moved **Take all** from right to left and renamed it **Collect**. Both versions accepted `gdx tap id:reward.take`. The HTML ID survived the rebuild. [Try the reward panel](GDX.md#try-the-reward-screen) · [Verify a state change in the separate counter sample](GDX.md#verify-game-state)

### One theme across screen sizes

<p align="center"><img src="enhanced/stone-portrait.png" width="23%" alt="360 × 640"> <img src="enhanced/stone-landscape.png" width="73%" alt="640 × 360"></p>

Four bands repeat independently around a fixed crest. The agent can show you both Godot renders before rolling the theme out to other screens. [See how the frame works](GDX.md#how-an-irregular-frame-adapts-to-its-content)

## Engine features

<details>
<summary>Engine details, installation and web export</summary>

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

All four variants are available in [Web templates 1.0.1](https://github.com/joygram/godot-enhanced/releases/tag/web-template-4.8.0-1.0.1).

Install the matching editor and web templates, add a Web preset, then choose the template that matches your project. The default static build includes [SQLite](patches/sqlite-module.md).

| Web preset | Threads on | Threads off |
| --- | --- | --- |
| SQLite (built-in) | `wasm32.zip` | `wasm32.nothreads.zip` |
| GDExtension support | `wasm32.dlink.zip` | `wasm32.nothreads.dlink.zip` |

Release labels describe each variant. The table shows the downloaded filename suffixes. Use the single-threaded option when the host cannot provide cross-origin isolation. Re-export the game pack with the matching editor when changing versions.

</details>

## 한국어 안내

**에이전트가 시안에 그린 버튼을 게임 안에서 찾아 직접 누를 수 있어요.** Godot Enhanced는 Godot 4.8에 GDX와 Codex·Claude Code용 스킬 두 개를 담았어요. 기능을 맡기면 에이전트가 프로젝트 코드를 수정하고, 실행 화면과 게임 데이터로 결과를 확인할 수 있어요.

> “인벤토리랑 같은 디자인으로 ‘모두 받기’를 추가해 줘. 휴대폰 시안부터 보여 주고, 두 번 눌러도 아이템이 한 번만 들어오는지 확인해 줘.”

### 기본 Godot과 Unity CLI에서 한 걸음 더

[Godot CLI](https://docs.godotengine.org/en/stable/tutorials/editor/command_line_tutorial.html)는 씬과 스크립트를 실행해요. [Unity CLI와 Pipeline](https://unity.com/blog/meet-the-unity-cli)은 실행 중인 에디터와 개발용 플레이어를 조작하고 C# 코드도 실행해요.

**HTML 시안을 네이티브 컨트롤로 변환하고, 브라우저와 엔진의 렌더링을 대조하고, 시안의 ID로 플레이 테스트까지 이어 가는 과정**은 두 CLI의 공식 문서에 기본 기능으로 제시돼 있지 않아요. Enhanced는 이 과정을 GDX에 담았어요. 별도 MCP 서버 없이 에이전트가 쓴 명령을 개발자도 그대로 실행할 수 있어요.

<p align="center">
  <img src="enhanced/reward-design.png" width="31%" alt="HTML design · HTML 시안">
  <img src="enhanced/reward-godot.png" width="31%" alt="Native Godot controls · Godot 컨트롤">
</p>
<p align="center"><b>HTML → Godot → <code>gdx tap id:reward.take</code></b><br>
Left · HTML design　/　Right · Godot scene<br>
왼쪽은 HTML 시안, 오른쪽은 Godot에서 실행한 씬이에요.</p>

### ‘모두 받기’를 맡기면 에이전트가 하는 일

| 단계 | 에이전트가 만드는 결과 |
| --- | --- |
| 시안 제작 | [make-godot-ui](misc/gdx/skills/make-godot-ui/SKILL.md)가 기존 테마를 재사용하거나 참고 그림에서 테마를 만들어요. 적용 전에 부품과 샘플 화면을 보여 줘요. |
| 기능 추가 | 코딩 에이전트가 Godot 버튼에 프로젝트의 보상 지급 코드를 연결하고 인벤토리 수량을 읽는 함수를 등록해요. |
| 플레이 테스트 | [play-godot-game](misc/gdx/skills/play-godot-game/SKILL.md)으로 두 번 누르고 각 입력 직후의 수량과 이벤트를 대조해요. |
| 오류 수정 | 버튼을 가린 노드가 있으면 GDX가 경로를 알려 줘요. 에이전트는 해당 노드를 고친 뒤 같은 입력으로 재검사할 수 있어요. |

### 화면을 다시 만들면 테스트도 다시 짜야 할까요?

보상 창의 **Take all**을 오른쪽에서 왼쪽으로 옮기고 **Collect**로 바꿨어요. 시안의 ID를 유지하자 두 씬 모두 `gdx tap id:reward.take` 한 줄로 눌렸어요.

[보상 창 실습](GDX.md#보상-창-직접-실행하기)에서는 두 해상도에서 요소 19개를 검사했어요. [별도 카운터 예제](GDX.md#게임-데이터-검증)에서는 버튼을 누른 뒤 실제 값이 **7에서 8로** 바뀌었고, 가려진 버튼을 누르자 **`/root/Main/Cover`**가 입력을 막았다고 나왔어요.

### 같은 테마를 세로와 가로 화면에 적용하면

<p align="center"><img src="enhanced/stone-portrait.png" width="23%" alt="360 × 640"> <img src="enhanced/stone-landscape.png" width="73%" alt="640 × 360"></p>

두 화면 모두 Godot에서 렌더링했어요. 중앙 장식은 고정하고 석재 무늬 네 구간을 따로 늘려요. 에이전트가 다른 창에도 테마를 적용하기 전에 모서리와 장식이 잘리는지 직접 볼 수 있어요. [프레임 구조 보기](GDX.md#비정형-프레임이-화면-크기에-맞춰지는-원리)

## 엔진 기능

<details>
<summary>엔진 개선 사항과 설치·웹 배포 안내</summary>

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

[웹 템플릿 1.0.1](https://github.com/joygram/godot-enhanced/releases/tag/web-template-4.8.0-1.0.1)에서 네 종류 모두 받을 수 있어요.

배포 페이지에서 기능과 스레드 방식을 고른 뒤, 아래 표의 파일명 끝부분으로 다운로드한 ZIP을 확인하세요.

| 웹 프리셋 | 멀티 스레드 (multi-threaded) | 단일 스레드 (single-threaded) |
| --- | --- | --- |
| SQLite 내장 | `wasm32.zip` | `wasm32.nothreads.zip` |
| GDExtension 지원 | `wasm32.dlink.zip` | `wasm32.nothreads.dlink.zip` |

호스팅 환경이 교차 출처 격리를 지원하지 않으면 단일 스레드 템플릿을 선택하세요. 버전을 바꿀 때는 같은 버전의 편집기로 게임 팩을 다시 내보내세요.

</details>

---

**Enhanced & GDX** — Developed by [joygram](https://github.com/joygram). [Enhanced history](https://github.com/joygram/godot-enhanced/commits/main/) · [Preserved engine history](https://github.com/joygram/godot-enhanced/tree/archive/godot-history)

**Upstream reference engine** — [Godot Engine](https://github.com/godotengine/godot/commit/6b1d9928daae3867beddb1110a99468b4b09cf34) · [License](LICENSE.txt) · [Third-party notices](COPYRIGHT.txt)
