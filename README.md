<p align="center"><strong><a href="#왜-godot-enhanced인가">한국어</a></strong>　·　<a href="#why-godot-enhanced">English</a></p>

<p align="center">
  <img src="enhanced/deuki.png" width="96" alt="Deuki · 득이">
  &nbsp;&nbsp;&nbsp;
  <img src="misc/logo/icon.svg" width="96" alt="Godot Engine">
</p>

<h1 align="center">Godot Enhanced</h1>

<p align="center"><strong>The Godot you know. More power to build, playtest, and ship.</strong><br>
<strong>Godot의 강점은 그대로. 게임 제작부터 출시까지 더 강력하게.</strong></p>

## GE 1.8.0 | C# 셰이더 이름을 한 번만 변환하세요

`material.SetShaderParameter("progress", value)`를 그대로 쓰고 새 SDK로 다시 빌드하세요. Windows에서 같은 이름으로 5,000회 쓸 때 관리 메모리 할당이 **320,000바이트에서 0바이트**로 줄었어요. 한글 128자를 읽는 시간도 **84.4%** 줄었어요.

**Keep your shader literals.** Rebuild with GE 1.8.0 to reuse the native name across calls. In a Windows test, 5,000 writes took **0.62 ms** with zero managed allocation after warm-up. [Benchmarks and migration guide](patches/ge-1.8.0-csharp.md) / [C# kit](https://github.com/joygram/godot-enhanced/releases/tag/dotnet-web-4.8.0-1.8.0)

## 1. GDX로 게임을 직접 실행하고 화면까지 검사하세요

**GDX를 편집기에 담았습니다.** 게임을 실행한 뒤 **Ctrl + Shift + F12**로 GDX UI를 열어 보세요. 마을의 상점 버튼을 선택하면 실제 크기와 위치를 확인할 수 있습니다. AI 에이전트도 같은 화면을 열어 버튼을 누르고, 바뀐 상태를 확인하고, PNG와 검사 결과를 남길 수 있습니다.

**GDX comes first.** Inspect live controls in the editor, let an agent play through a scene and review the resulting screenshots and measurements. [GDX guide](doc/gdx-ui.md#english) · [GDX 사용법](doc/gdx-ui.md#korean) · [편집기 받기](https://github.com/joygram/godot-enhanced/releases/tag/editor-4.8.0-1.8.0)

<p align="center"><a href="https://yangvil-godot-csharp.deuklab.workers.dev"><strong>▶ Play YangVil in your browser · 브라우저에서 바로 플레이</strong></a></p>
<p align="center"><a href="ENHANCED_HISTORY.md#installers">Install · 설치</a> · <a href="GDX.md">GDX</a> · <a href="BUILDING.md">Build</a> · <a href="https://github.com/joygram/godot-enhanced/releases">Downloads · 다운로드</a></p>

<p align="center">
  <a href="doc/gdx-ui.md"><img src="enhanced/gdx-ui-deuki.png" width="29%" alt="Deuki introduces GDX UI by DeukLab · 득랩의 GDX UI를 소개하는 득이"></a>
  &nbsp;&nbsp;
  <a href="doc/gdx-yangvil.md"><img src="enhanced/gdx-yangvil-inspect.png" width="54.5%" alt="YangVil UI inspection illustration · 냥빌의 상점 버튼을 114 × 104로 측정한 예시"></a>
</p>

<p align="center"><a href="doc/gdx-yangvil.md">냥빌 C#으로 GDX 실습</a> · <a href="doc/gdx-yangvil.md#english">Hands-on GDX with YangVil</a> · <a href="https://github.com/joygram/yangvil-godot-csharp">Game source · 게임 소스</a></p>

## 2. GE C# 본격 튜닝, 무엇이 달라졌나?

**적 1,024마리를 매 프레임 움직인다면?** 노드마다 위치를 읽고 쓰면 C#과 C++ 사이를 한 프레임에 2,048번 오갑니다. Godot Enhanced 1.7.7에서는 위치를 한 번에 읽고 한 번에 씁니다. 같은 작업을 20회 반복한 **Mono 웹 테스트에서 개별 호출보다 6.96~18.56배 빨랐습니다.**

[**C# 키트 다운로드**](https://github.com/joygram/godot-enhanced/releases/tag/dotnet-web-4.8.0-1.8.0) · [**냥빌로 시작하기**](https://github.com/joygram/yangvil-godot-csharp#readme) · [실측표](#csharp-ko) · [다음 개선 과제](TODO.md#ge177-next) · [English](#csharp-en)

| 게임에서 하는 일 | GE에서 바로 쓸 기능 | 적용 방법 |
|---|---|---|
| 캐릭터 한 명 이동 | Node2D 위치 변경 시 회전·크기·기울기 재계산 생략 | 기존 `Position` 코드 그대로 |
| 적과 투사체 수백 개 이동 | `NodeTransformBatch`로 2D·3D 위치와 변환 일괄 처리 | ID와 좌표 배열을 한 번 만들고 재사용 |
| 파티 전체에 피격 색상 적용 | `CanvasItem.SetModulateBatch` 등 209개 타입의 일괄 접근 함수 2,960개 | 메인 스레드에서 노드 ID 순서대로 값 전달 |
| 프레임마다 수치 배열 복사 | `CopyPackedArrayTo`로 기존 버퍼 재사용 | [정수 1,024개를 1만 회 복사한 실험](patches/ge-packed-check.csv)에서 관리 할당 41.2MB → 0B |
| C# 게임을 브라우저에 출시 | .NET 11·SQLite·Mono 웹 템플릿 4종 | 단일·멀티스레드와 Debug·Release 조합 선택 |
| 코드로 만든 UI 확인 | GDX가 실행 중인 화면을 측정하고 PNG와 검사 결과 저장 | [냥빌의 상점 버튼 실습](https://github.com/joygram/yangvil-godot-csharp/blob/main/docs/gdx-tutorial.md)에서 `npm run ui:lesson` 실행 |

### 한 번에 읽고, C#에서 계산하고, 한 번에 쓰기

```csharp
using Godot;

static class Formation
{
    // ids와 positions는 같은 길이로 준비합니다. 노드 구성이 바뀌면 ids를 갱신하세요.
    public static void Move(ulong[] ids, Vector2[] positions, Vector2 offset)
    {
        NodeTransformBatch.GetPositions(ids, positions);
        for (int i = 0; i < positions.Length; i++)
            positions[i] += offset;
        NodeTransformBatch.SetPositions(ids, positions);
    }
}
```

**어디에 쓰면 좋을까요?** 같은 시점의 좌표를 읽어 한꺼번에 갱신하는 편대 이동에 잘 맞습니다. 앞 노드의 이동 결과를 다음 노드가 즉시 읽어야 한다면 개별 호출 순서를 유지하세요. 위 수치는 장면 트리 밖의 노드 위치 처리 시간입니다. [실제 냥빌 전투](patches/yangvil-177.md)에서는 GE의 그리기 처리량과 메모리 사용량에 개선 여지가 남았습니다.

### C# in Godot Enhanced 1.8.0

**Build with .NET 11, inspect live screens with GDX and ship to browsers with Mono Web.** Batched C# position updates for 1,024 nodes ran 6.96–18.56× faster than individual calls in single- and multithreaded 2D and 3D tests. Reuse ID and value buffers for group updates. Keep individual calls when the next node depends on the previous write. [432 samples](patches/ge-1.7.7-node-batches.csv) · [Results and open work](#csharp-en)

<a id="english"></a>

## Why Godot Enhanced?

### 1. GDX for building and playtesting

**GDX UI · Extract measured component specs, review CSS usage and verify text fit and tween samples across screens and languages.** Open GDX UI with **Ctrl + Shift + F12**. [Open the GDX UI manual](doc/gdx-ui.md#english)

### 2. C# development and runtime optimization

**Keep your C# gameplay code and ship it to browsers.** The [YangVil port](https://github.com/joygram/yangvil-godot-csharp#readme) changed nine of 702 lines of game rules when moving from Unity and reused the art and data tables. Its screens use Godot nodes. [Play the C# game](https://yangvil-godot-csharp.deuklab.workers.dev).

- **Update groups of nodes efficiently.** Read and write positions in batches and reuse packed-array buffers. [C# measurements](#csharp-en)
- **Test runtime UI.** Use [GDX with YangVil](https://github.com/joygram/yangvil-godot-csharp/blob/main/docs/gdx-tutorial.md#english) to find clipped text and undersized controls in screens created from C#.
- **Export the same .NET 11 project.** Use SQLite with single- or multithreaded Mono Web templates. [Get the C# kit](https://github.com/joygram/godot-enhanced/releases/tag/dotnet-web-4.8.0-1.8.0)

We work on generated C++ bindings, callbacks, object lifetime and allocations. Follow the [raw results](patches/ge-1.7.7-node-batches.csv) and [open performance work](TODO.md#ge177-next).

**Start with what makes Godot great.** Compose a game from reusable scenes and nodes. Write gameplay in GDScript or C#. Open the [engine source](BUILDING.md) and change how it works.

**Godot Enhanced extends Godot 4.8 with built-in tools for game development, playtesting and publishing.** The editor ships with GDX, and the improvements reach into the runtime and export templates.

- **Give your AI agent a playable build.** Codex and Claude Code can turn a design into native Godot controls, play the scene and check game data after each action.
- **Spend less time restarting.** Reuse compiled GDScript between runs. Give players an animated loading scene while the engine prepares the game.

[Build and test gameplay](#gdx-cli-for-gameplay-testing) · [Ship on the web](#c-games-in-the-browser) · [Improve startup](#engine-features) · [Make native UI](#gdx-ui) · [Polish platform builds](#graphics-and-platforms)

### GDX CLI for gameplay testing

**You and the boss both fall on the same frame. Who wins?**

You decide. Then give your coding agent a rule to build and a tricky case to play through.

> “Give the player the win. Drop the sword once. Reload the save and check that there’s still exactly one sword in the bag.”

Godot Enhanced pairs **Godot 4.8** with **GDX**, a toolkit that lets Codex and Claude Code run your game, send player input and inspect the results. Give the game a way to set up the final exchange and report the inventory count. Your agent can now test that ending without grinding through the dungeon every time.

**What if a second sword appears after a reload?** With [play-godot-game](misc/gdx/skills/play-godot-game/SKILL.md), the agent can run two desktop debug sessions side by side. Keep the save in one and start fresh in the other. Each session has its own user directory.

1. **Set up** · Discover the states, probes, commands and events registered by the game. The project supplies the combat and inventory hooks.
2. **Play** · Send actions, keys, drags or taps. Wait for a result and capture the scene tree or a screenshot.
3. **Diagnose and retry** · Compare inventory values and events, trace failures to a source line or blocking node, edit the project and repeat the same inputs.

**In the [bundled sample](misc/gdx/test/project/main.gd)** a press changes the counter from **7 to 8**. A save probe writes a file. A deliberate null access returns a stack trace pointing to **`_broken (res://main.gd:46)`**. [Try GDX](GDX.md#play)

[Godot CLI](https://docs.godotengine.org/en/stable/tutorials/editor/command_line_tutorial.html) launches scenes and scripts. [Unity CLI with Pipeline](https://unity.com/blog/meet-the-unity-cli) drives a live Editor or development Player and evaluates C#. Enhanced bundles game-defined checks, native UI production and two agent skills in the editor distribution. The same commands run in a shell without an MCP server.

<a id="csharp-en"></a>

### C# bindings in GE 1.8.0

The generator now emits **2,960 batch accessors across 209 types**. For example, pass reusable instance ID and value buffers to `CanvasItem.SetVisibleBatch(ids, flags)` or `CanvasItem.GetModulateBatch(ids, colors)`. Keep the IDs in the same order as the values. Run on the main thread. A setter can trigger callbacks and an error leaves earlier writes in place.

Both Mono Web Release variants passed three runs each with representative property tests and rejected a 1.7.6 assembly in separate checks. The timings below cover **GE 1.7.7 position reads and writes**. They do not measure the new property accessors.

[NodeTransformBatch example from 1.7.6](patches/ge-1.7.6-node-batches.md) · Read or write a span of positions or transforms with one native call. Individual Node2D position updates also preserve the existing basis without recomputing it. These measurements cover 1,024 detached nodes over 20 passes, with setup excluded. The separate immediate write/read test still favors GD.

| Template | Nodes | GD ms | C# individual ms | C# batch ms | Speedup vs individual | Speedup vs GD | Batch managed B median / max |
|---|---|---:|---:|---:|---:|---:|---:|
| ST | 2D | 2.5075 | 2.3650 | 0.2350 | 10.06× | 10.67× | 0 / 0 |
| ST | 3D | 2.3750 | 2.2275 | 0.1200 | 18.56× | 19.79× | 0 / 456 |
| MT | 2D | 2.4685 | 3.3530 | 0.4820 | 6.96× | 5.12× | 0 / 0 |
| MT | 3D | 1.8420 | 3.1930 | 0.3830 | 8.34× | 4.81× | 0 / 456 |

#### C# support and open work

- **Available today** — Use the matching editor, SDK and Mono Web templates. Set up a single or multithreaded Debug or Release export, and inspect runtime C# screens with [YangVil and GDX](https://github.com/joygram/yangvil-godot-csharp#readme).
- **Under the hood** — Generated direct calls at 13,288 sites, cached native accessors for 34 Node2D and Node3D operations, reusable packed-array buffers, and checks for stale DLLs and nodes freed by callbacks. [Binding audit](patches/dotnet-binding-audit.md) · [Lifecycle checks](patches/engine-dispatch-review.md)
- **Next** — Reduce the cost of individual property calls. Separate browser, Wasm and GPU memory in YangVil. Profile battle frame time across scripts, scene updates and rendering. [Public checklist](TODO.md#ge177-next)

[YangVil measurements](patches/yangvil-177.md) · In three local runs, GE reached the village in 2.30 s versus 3.80 s for Unity. The loading overlay disappeared later on GE (1.22 vs 0.52 s). Chrome private memory was 814.7 vs 655.8 MiB. GE recorded 33.9% fewer animation intervals with WebGL draw submissions per second in battle. This is an uncapped browser test of two game ports. It does not measure display FPS or isolate the C# runtime.

#### GE 1.7.4 single-node calls

[Mono Web node dispatch comparison](patches/ge-1.7.4-node.md) · Same engine and DLLs, 20,000 position writes and reads. Direct calls use cached C++ accessors. GD remains faster in these loops.

| Template | Operation | GD ms | Generic C# ms | Direct C# ms | Time saved | Direct / GD time | Managed B |
|---|---|---:|---:|---:|---:|---:|---:|
| ST | Node2D | 1.6750 | 2.8750 | 2.3900 | 16.9% | 1.43× | 0 |
| ST | Node3D | 1.6800 | 2.7525 | 2.2200 | 19.3% | 1.32× | 0 |
| MT | Node2D | 1.6450 | 3.6015 | 3.2055 | 11.0% | 1.95× | 0 |
| MT | Node3D | 1.6155 | 3.3330 | 2.9705 | 10.9% | 1.84× | 0 |

Use `Godot.NET.Sdk/4.8.0-ge.1.8.0` with the 1.8.0 editor and 1.8.0 Mono templates. Restore the packages and rebuild the game. The loader checks the version and binding identity inside `godotEnhancedSharp.dll`. Renaming a 1.6 DLL cannot make it compatible.

#### GE 1.7.3 generated calls

[Generated API dispatch and Web Mono results](patches/ge-1.7.3-dispatch.md) · 13,288 generated call sites now skip the shared C# forwarding stub. Node position timings fell 9.3–10.5% from the earlier measurements. Typed GDScript remained faster.

| 20k position writes and reads | GD ms | C# Mono ms | Earlier C# ms |
|---|---:|---:|---:|
| Node2D single | 1.605 | 2.965 | 3.270 |
| Node3D single | 1.598 | 2.750 | 3.063 |
| Node2D threaded | 1.643 | 3.642 | 4.020 |
| Node3D threaded | 1.678 | 3.360 | 3.755 |

[Web Mono vector and position measurements](patches/ge-web-vector-ab.md) · The managed candidate reduced elapsed time by 34–35% for Vector2 addition and 21–22% for Vector3 addition on fixed 1.7.0 templates. Typed GDScript remained faster in both tests.

[2D, 3D, shaders, lights and particles](patches/ge-render-comparison.md) · [2,048-node process loops and signal lifetime](patches/dotnet-binding-audit.md#current-ge-desktop-verification)

**GE 1.7.0 Web Release · typed GDScript vs C# Mono** · [Method, memory and throughput](patches/ge-1.7-web.md) · [Raw CSV](patches/ge-1.7-web.csv)

| Workload | Single GD / C# (ms) | C# throughput vs GD | Threaded GD / C# (ms) | C# throughput vs GD |
|---|---:|---:|---:|---:|
| Integer sum · 500k | 6.303 / 3.728 | 1.69× | 6.091 / 4.027 | 1.51× |
| Vector2 addition · 200k | 3.310 / 7.568 | 0.44× | 3.380 / 8.280 | 0.41× |
| Node2D position write + read · 20k | 1.510 / 3.745 | 0.40× | 1.648 / 4.572 | 0.36× |
| Allocate, fill and sum · 100k int32 | 2.530 / 1.250 | 2.02× | 2.493 / 1.643 | 1.52× |
| Reuse, fill and sum · 100k int32 | 2.493 / 1.175 | 2.12× | 2.464 / 1.586 | 1.55× |

C# led on integers and arrays. GDScript led on vectors and node access. Reusing the C# array cut median managed allocation from 400,016 B to 0 B per batch. These are single-worker loops in both templates. Whole-game FPS depends on the workload.

웹에서 정수 합산과 배열 처리는 C#이, 벡터 덧셈과 노드 위치 접근은 GDScript가 빨랐습니다. 같은 배열을 재사용하면 C#의 배치당 관리 힙 할당량이 400,016바이트에서 0으로 줄었습니다.

#### Earlier desktop results

The following measurements are from the GE 1.6 development snapshot. The published kits are GE 1.8.0.

Existing C# `foreach` loops and array joins benefit from the updated engine bindings. Typed arrays read native slots directly and dictionaries reuse key buffers. Both traversal tests recorded **zero managed bytes** on the calling thread.

| Workload | GE 1.5 C# | GE 1.6 C# | GE 1.6 GDScript | C# speedup |
|---|---:|---:|---:|---:|
| Dictionary traversal × 50 | 104.642 | 2.5065 | 2.6625 | 41.75× |
| Array traversal × 50 | 2.0115 | 0.337 | 0.7735 | 5.97× |
| Array concatenation × 500 | 35.7135 | 4.211 | 4.310 | 8.48× |
| Position writes, calls and dictionary scans | 10.8095 | 7.195 | 7.4785 | 1.50× |

Times are medians in milliseconds on Windows x64 headless with optimized .NET 11 callers. Each version and language ran in four processes with three timed passes each after warm-up. These speedups apply to the listed operations. See [combat frame logs and Mono Web results](patches/dotnet-binding-audit.md) for game workloads.

**Signals and callbacks.** In a separate [GE 1.6 comparison](patches/ge-callbacks.csv), 10,000 integer signal emissions paired with managed calls went from 1.28 MB of managed allocations to zero after recompilation. Connecting and completing 512 simultaneous waits on one signal went from 1.409 to 0.270 ms. GE caches frame callbacks at script load and refreshes them on reload.

For repeated copies of a `PackedInt32Array`, allocate a large enough `int[]` once and call `variant.CopyPackedArrayTo(buffer.AsSpan())`. Reusing the buffer reduced managed allocations from 41.2 MB to zero across 10,000 copies of 1,024 integers. [Raw data](patches/ge-packed-check.csv) · [Export C# to Web](patches/dotnet-web-export.md)

### C# games in the browser

[Standard Godot 4 web export](https://docs.godotengine.org/en/stable/tutorials/export/exporting_for_web.html) excludes C# projects. Enhanced offers an [experimental .NET 11 WebAssembly path](patches/dotnet-web-export.md).

**[YangVil](https://github.com/joygram/yangvil-godot-csharp)** moved from Unity to Enhanced with changes to **9 of 702 lines** of C# game rules for save serialization. All 28 images and 26 data tables carried over. [Play the port](https://yangvil-godot-csharp.deuklab.workers.dev)

In the [0.3.0 comparison](ENHANCED_HISTORY.md), Enhanced C# transferred **12.2 MB** versus **21.8 MB** for Unity WebGL. Unity reached the first screen sooner, **3.10 s** versus **4.44 s**. These are medians of three uncached runs of this game.

**GE 1.8.0 C# Web uses Mono only.** The 1.7.7 tests cover single-threaded and multithreaded Release templates. CoreCLR Web work is paused. [Binding benchmarks and runtime comparison](patches/dotnet-binding-audit.md)

Standalone browser tests reproduced a gap in string comparison and hashing without Godot. [Runtime measurements](patches/dotnet-web-runtimes.md#runtime-isolation) · [Research TODO](TODO.md)


For GDScript, choose [built-in SQLite](patches/sqlite-module.md) or dynamic linking for GDExtension. Both offer single-threaded and multi-threaded builds. [Choose a template](#export-a-web-game)

## Engine features

### Open the dungeon doors as the game loads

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

### Measure a real C# game in six commands

Use Git, Node.js 22+, .NET 11 and a desktop with graphics. [YangVil](https://github.com/joygram/yangvil-godot-csharp) creates its UI in C# under one boot scene. Run the exercise from a directory where you want to keep the example.

```sh
git clone https://github.com/joygram/yangvil-godot-csharp.git
cd yangvil-godot-csharp
npm run setup
npm run build
npm run import
npm run ui:lesson
```

The lesson measures **five screens and three popups**. Find `ui_menu_shop` in `village.json` under the printed review directory. The exercise temporarily changes the measured height in a copy from 104 to 43, checks the 44-unit minimum, then restores 104. It leaves player saves untouched.

[Edit the menu and verify the change](doc/gdx-yangvil.md#english) · [Download the tested example](https://github.com/joygram/yangvil-godot-csharp/archive/0b420b486afc6cb86ae3792307927423bb4eeb80.zip)

### One theme change. Every registered screen.

What happens to a long item name when the frame gets thicker? Pick the control with **Ctrl + Shift + F11**, trace its theme role, and compare real game renders before changing the default.

- **Design in context.** Sample a reference image locally. Adjust type, spacing, compatible frame groups and animation timing.
- **Keep alternatives side by side.** Save drafts in the project library or share a proposal with an agent. The preview runs separately from your play session.
- **Review before applying.** A project adapter supplies the screens and locales. The same proposal must pass every configured layout check before you can confirm it. Restore the previous default if needed.

[Set up your first preview and review a proposal](doc/gdx-ui.md#english)


**Design one loot panel and try it in portrait and landscape.**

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

**GE 1.8.0** ships Mono on .NET 11 with SQLite and four C# web templates. Choose Release for performance tests. Use the single-thread build for hosts without cross-origin isolation. Use the multithread build for workloads that can run in parallel. The SDK is `Godot.NET.Sdk/4.8.0-ge.1.8.0`. [Browser benchmarks and memory](patches/mono-1.5.0.csv) · [Runtime research](patches/dotnet-web-runtimes.md)

[Download the C# kit](https://github.com/joygram/godot-enhanced/releases/tag/dotnet-web-4.8.0-1.8.0)

This guide follows `main`. [Build from source](BUILDING.md) for the latest UI tools. Release packages vary by version.

Node.js 22+ · Desktop debug builds for gameplay control · Chrome or Edge for UI conversion

> **Godot 4.8 stable · Editor, GDX, web templates and C# kit 1.8.0**
> [Web templates](https://github.com/joygram/godot-enhanced/releases/tag/web-template-4.8.0-1.8.0) · [Desktop editors + GDX](https://github.com/joygram/godot-enhanced/releases/tag/editor-4.8.0-1.8.0)

- **For GDX on main** — clone the repository and follow the [toolchain guide](BUILDING.md). Run the following commands in the source directory. Installation adds the GDX command and agent skills.
- **For a published editor** — choose a [release](https://github.com/joygram/godot-enhanced/releases) or use the [platform installers](ENHANCED_HISTORY.md#installers). Use matching 1.8.0 editors and templates. For C# projects, use the [1.8.0 .NET kit](https://github.com/joygram/godot-enhanced/releases/tag/dotnet-web-4.8.0-1.8.0). [Release policy](BUILDING.md#버전-기준)

```sh
npm run doctor
npm run build
npm run install:local
gdx --help
```

If the shell cannot find `gdx`, add the installer’s bin directory to `PATH` and reopen the terminal.

For web exports, use `npm run local` to build and install the editor with all four web templates.

## Export a web game

All four variants are available in [Web templates 1.8.0](https://github.com/joygram/godot-enhanced/releases/tag/web-template-4.8.0-1.8.0).

Install the matching editor and web templates, add a Web preset, then choose the template that matches your project. The default static build includes [SQLite](patches/sqlite-module.md).

| Web preset | Threads on | Threads off |
| --- | --- | --- |
| SQLite (built-in) | `wasm32.zip` | `wasm32.nothreads.zip` |
| GDExtension support | `wasm32.dlink.zip` | `wasm32.nothreads.dlink.zip` |

Release labels describe each variant. The table shows the downloaded filename suffixes. Use the single-threaded option when the host cannot provide cross-origin isolation. Re-export the game pack with the matching editor when changing versions.

<a id="한국어-안내"></a>

## 왜 Godot Enhanced인가?

### 1. GDX로 제작과 플레이 검증을 함께

**GDX UI · 실사용 부품 규격과 CSS 사용처를 추출하고 화면과 언어별로 글자 잘림과 트윈 재생을 검증해요.** 게임에서 **Ctrl + Shift + F12**로 GDX UI를 열어요. [GDX UI 사용 가이드](doc/gdx-ui.md#korean)

### 2. C# 본격 지원과 런타임 최적화

**C#으로 만든 게임을 웹까지 가져갈 수 있어요.** [냥빌](https://github.com/joygram/yangvil-godot-csharp#readme)은 Unity에서 옮긴 게임 규칙 702줄 중 9줄을 바꾸고, 그림과 데이터 표를 그대로 가져왔어요. 화면은 Godot 노드로 구성하고 C#으로 만든 마을과 전투 화면을 GDX로 검사해요. [브라우저에서 냥빌 플레이](https://yangvil-godot-csharp.deuklab.workers.dev)

| C# 개발자가 얻는 것 | GE에서 실제로 하는 일 |
|---|---|
| 반복 호출 비용 절감 | 노드 위치를 한꺼번에 읽고 쓰고, 배열 복사에는 같은 버퍼를 재사용해요. [코드와 성능표](#csharp-ko) |
| 화면을 보면서 검증 | GDX로 실행 중인 상점의 버튼 크기와 글자 잘림을 측정해요. [실습 따라 하기](https://github.com/joygram/yangvil-godot-csharp/blob/main/docs/gdx-tutorial.md) |
| 브라우저 배포 | 같은 .NET 11 프로젝트에서 SQLite를 사용하고 호스팅 환경에 맞춰 Mono 웹 단일·멀티스레드를 선택해요. [C# 키트 받기](https://github.com/joygram/godot-enhanced/releases/tag/dotnet-web-4.8.0-1.8.0) |

**엔진 안쪽까지 계속 개선하고 있어요.** C#과 C++을 연결하는 코드 생성기, 콜백과 객체 수명, 메모리 할당을 직접 점검해요. [측정 원본](patches/ge-1.7.7-node-batches.csv)과 [남은 과제](TODO.md#ge177-next)를 공개해 어떤 작업이 빨라졌고 어디에 추가 개선이 필요한지 확인할 수 있어요.

**Godot의 매력은 작은 씬을 조립해 큰 게임을 만드는 자유에 있어요.** 노드와 씬을 재사용하고, GDScript나 C#으로 게임 규칙을 짜고, 필요하면 [엔진 소스](BUILDING.md)까지 직접 바꿀 수 있어요.

**Godot Enhanced는 Godot 4.8을 기반으로 제작·테스트·배포 기능을 확장한 게임 엔진이에요.** 편집기에 GDX를 통합하고 런타임과 내보내기 템플릿도 개선했어요.

- **AI 에이전트가 직접 플레이해요.** Codex와 Claude Code가 시안을 Godot 컨트롤로 만들고, 씬을 실행해 조작한 뒤 게임 데이터가 어떻게 바뀌었는지 확인해요.
- **고친 게임을 더 빨리 다시 실행해요.** 컴파일한 GDScript를 재사용해 반복 실행 시간을 줄여요. 플레이어에게는 게임을 불러오는 동안에도 움직이는 로딩 씬을 보여줄 수 있어요.

[게임 기능 추가와 검증](#gdx-cli로-게임-규칙-검증하기) · [웹으로 출시](#c-게임을-브라우저로) · [재실행과 첫 화면 개선](#엔진-기능) · [네이티브 UI 제작](#gdx-ui-제작) · [플랫폼별 대응](#그래픽과-플랫폼)

### GDX CLI로 게임 규칙 검증하기

**보스와 내가 동시에 쓰러졌다. 이 판은 누가 이긴 걸까?**

승패는 만드는 사람이 정해요. 까다로운 건 그 순간을 다시 만들어서 내가 정한 규칙대로 게임이 끝나는지 확인하는 일이죠. 이럴 때 코딩 에이전트에게 이렇게 맡겨 보세요.

> “동시에 쓰러지면 플레이어가 이긴 걸로 해 줘. 보상으로 검을 한 자루 주고, 저장한 게임을 다시 불러와도 가방에 딱 한 자루만 있는지 확인해 줘.”

Godot Enhanced는 **Godot 4.8**에 게임 제작과 플레이 검증 도구 **GDX**를 통합했어요. 프로젝트에 마지막 공격 직전의 상황을 불러오는 기능과 가방 속 아이템 수량을 읽는 함수를 연결하면, Codex나 Claude Code가 던전 입구부터 매번 다시 돌지 않고도 마지막 한 수를 시험할 수 있어요.

**다시 불러왔더니 검이 두 자루라면?** [play-godot-game](misc/gdx/skills/play-godot-game/SKILL.md)으로 데스크톱 디버그 빌드를 두 개 띄워 보세요. 세션별로 저장 폴더가 따로 있어서 한쪽은 이어 하기로, 다른 쪽은 새 게임으로 시작해 차이가 생기는 지점을 찾을 수 있어요.

1. **상황 준비** · 게임이 공개한 상태 설정·명령·조회 함수와 이벤트를 찾아요. 전투 상황을 설정하고 인벤토리 수량을 읽는 함수는 프로젝트 코드에 등록해요.
2. **플레이** · 액션·키·드래그·탭을 보내고 원하는 화면이 나타나면 씬 트리와 화면을 캡처해요.
3. **원인 추적과 재검사** · 보상 전후의 수량과 이벤트를 대조해요. 오류가 난 코드나 입력을 가로챈 노드를 찾아 수정하고 같은 절차를 반복해요.

**[동봉한 예제 게임](misc/gdx/test/project/main.gd)에서 확인한 결과** · 버튼을 누르자 카운터가 **7에서 8로** 바뀌었어요. 저장 검사로 세션 폴더에 파일을 썼고, 의도적으로 일으킨 오류는 **`_broken (res://main.gd:46)`**까지 추적했어요. [직접 실행하기](GDX.md#한국어-실습)

[Godot CLI](https://docs.godotengine.org/en/stable/tutorials/editor/command_line_tutorial.html)는 씬과 스크립트를 실행해요. [Unity CLI와 Pipeline](https://unity.com/blog/meet-the-unity-cli)은 실행 중인 에디터와 개발용 플레이어를 조작하고 C# 코드를 실행해요. Enhanced는 게임이 직접 정의하는 검증 기능과 네이티브 UI 제작 도구, 에이전트 스킬 두 개를 편집기에 함께 담았어요. 별도 MCP 서버 없이 개발자도 같은 명령을 실행할 수 있어요.

<a id="csharp-ko"></a>

### GE 1.8.0 C# 바인딩

**209개 타입에 일괄 접근 함수 2,960개**를 생성해요. 예를 들어 여러 노드의 표시 상태를 바꿀 때는 `CanvasItem.SetVisibleBatch(ids, flags)`, 색상을 읽을 때는 `CanvasItem.GetModulateBatch(ids, colors)`를 호출하세요. 인스턴스 ID와 값 버퍼는 같은 순서로 관리하고 재사용하세요. 메인 스레드에서 호출해야 해요. 쓰기 도중 콜백이 실행될 수 있고, 오류가 발생하면 앞에서 적용한 값은 유지돼요.

Mono 웹 Release 두 구성에서 대표 속성 검사를 각각 3회 통과했고, 별도 검사에서 1.7.6 DLL을 모두 거부했어요. 아래 시간은 **GE 1.7.7 위치 읽기·쓰기 테스트** 결과예요. 신규 속성별 속도는 측정하지 않았어요.

[1.7.6에서 소개한 일괄 호출 예제](patches/ge-1.7.6-node-batches.md) · Node2D의 위치만 바뀔 때 회전·크기·기울기를 다시 계산하지 않아요. C#에서 여러 노드를 다룰 때는 `NodeTransformBatch`로 위치와 변환을 한꺼번에 읽거나 쓸 수 있어요. 장면 트리 밖의 노드 1,024개를 20회 처리하는 테스트에서 네이티브 호출이 40,960회에서 40회로 줄었어요. 노드 하나에 쓰고 곧바로 읽는 테스트에서는 GD가 여전히 빨랐어요.

| Mono 웹 | 노드 | GD ms | C# 개별 ms | C# 일괄 ms | 개별 대비 | GD 대비 | 관리 할당 B 중앙값 / 최대 |
|---|---|---:|---:|---:|---:|---:|---:|
| 단일 | 2D | 2.5075 | 2.3650 | 0.2350 | 10.06× | 10.67× | 0 / 0 |
| 단일 | 3D | 2.3750 | 2.2275 | 0.1200 | 18.56× | 19.79× | 0 / 456 |
| 멀티 | 2D | 2.4685 | 3.3530 | 0.4820 | 6.96× | 5.12× | 0 / 0 |
| 멀티 | 3D | 1.8420 | 3.1930 | 0.3830 | 8.34× | 4.81× | 0 / 456 |

#### 지금 쓸 수 있는 C# 기능과 다음 과제

- **게임 제작과 배포** — .NET 11 프로젝트를 Mono 웹 단일·멀티스레드의 Debug와 Release로 내보낼 수 있어요. [냥빌 실습](https://github.com/joygram/yangvil-godot-csharp#readme)에서 GDX로 C# 화면 5개와 팝업 3개를 확인하고 상점 버튼의 터치 영역을 검사해 보세요.
- **엔진 내부 개선** — 13,288개 호출 지점에서 중간 함수를 제거하고 Node2D·Node3D 접근자 34개를 네이티브 함수에 연결했어요. 배열 복사 버퍼를 재사용하고 콜백 도중 삭제된 노드와 호환되지 않는 DLL도 검사해요. [바인딩 검사](patches/dotnet-binding-audit.md) · [객체 수명과 렌더링 검사](patches/engine-dispatch-review.md)
- **다음 과제** — 개별 속성 호출 비용을 낮추고, 브라우저·Wasm·GPU별 메모리를 구분해 측정할 계획이에요. 전투 중에는 스크립트·장면 갱신·렌더링에 각각 걸리는 시간을 추적해요. [공개 TODO](TODO.md#ge177-next) · [짧은 개발 이야기](patches/ge-1.7.7-blog.ko.md)

**[냥빌 실측](patches/yangvil-177.md)** · 로컬 3회 중앙값에서 GE는 마을에 2.30초 만에 진입했고 Unity는 3.80초 걸렸어요. 로딩 덮개는 GE 1.22초, Unity 0.52초에 사라졌어요. Chrome 전용 메모리는 GE 814.7MiB, Unity 655.8MiB였고 전투 중 초당 WebGL 그리기 제출 구간 수는 GE가 33.9% 적었어요. 두 게임 구현을 프레임 제한 없이 비교한 결과라 실제 표시 FPS나 C# 런타임 단독 성능과는 차이가 있어요.

#### GE 1.7.4 개별 호출

[같은 빌드에서 비교한 노드 호출 시간](patches/ge-1.7.4-node.md) · Node2D 10개와 Node3D 24개 접근자가 C++ 함수를 직접 호출해요. 위치를 2만 번 쓰고 읽는 작업을 측정했고, GD가 여전히 빨랐어요.

편집기와 Mono 템플릿을 모두 1.8.0으로 맞추고 프로젝트에서 `Godot.NET.Sdk/4.8.0-ge.1.8.0`을 사용하세요. 패키지를 복원한 뒤 게임을 다시 빌드하세요. 런타임은 `godotEnhancedSharp.dll` 내부의 버전과 바인딩 식별자를 검사해요. 1.6 DLL의 파일명만 바꿔서는 사용할 수 없어요.

#### GE 1.7.3 생성 코드

[생성 코드 적용 범위와 웹 측정 결과](patches/ge-1.7.3-dispatch.md) · 13,288개 호출 지점에서 C# 중간 함수를 제거했어요. Node2D와 Node3D의 위치를 2만 회 쓰고 읽는 시간은 이전 측정보다 9.3~10.5% 줄었고, 같은 조건에서 GD가 여전히 빨랐어요. GPU 렌더링은 이 수치에 포함되지 않아요.

[Mono 웹 벡터·노드 비교표](patches/ge-web-vector-ab.md) · 1.7.0 템플릿을 고정하고 관리 코드 변경을 비교했어요. Vector2 덧셈 시간은 34~35%, Vector3 덧셈 시간은 약 21% 줄었어요. 두 항목 모두 타입을 지정한 GDScript가 여전히 빨랐어요.

[2D·3D 셰이더·조명·파티클 비교](patches/ge-render-comparison.md) · [노드 2,048개 처리와 시그널 수명 검사](patches/dotnet-binding-audit.md#current-ge-desktop-verification)

아래 수치는 GE 1.6 개발 빌드의 측정 기록이에요. 현재 공개된 키트는 GE 1.8.0이에요.

기존 C# 코드에서 쓰던 `foreach`와 배열 결합에 개선된 엔진 바인딩이 적용돼요. 정수 배열을 순회할 때 네이티브 저장소를 직접 읽고, 사전은 키 버퍼를 재사용해요. 이번 측정에서 두 순회 모두 호출 스레드의 관리 힙 할당이 **0바이트**였어요.

| 작업 | GE 1.5 C# | GE 1.6 C# | GE 1.6 GDScript | C# 속도 향상 |
|---|---:|---:|---:|---:|
| 사전 순회 × 50 | 104.642 | 2.5065 | 2.6625 | 41.75× |
| 배열 순회 × 50 | 2.0115 | 0.337 | 0.7735 | 5.97× |
| 배열 결합 × 500 | 35.7135 | 4.211 | 4.310 | 8.48× |
| 좌표 갱신·호출·사전 순회 | 10.8095 | 7.195 | 7.4785 | 1.50× |

Windows x64 헤드리스에서 최적화한 .NET 11 코드로 측정한 중앙값(ms)이에요. 각 언어와 버전마다 4개 프로세스에서 예열 후 3회씩 측정했어요. 이 수치는 개별 작업의 속도예요. 실제 전투 프레임과 Mono 웹은 [별도 측정 기록](patches/dotnet-binding-audit.md)에서 확인하세요.

**시그널과 콜백**도 개선했어요. [GE 1.6 내부 비교](patches/ge-callbacks.csv)에서 정수 시그널과 관리 콜백을 각각 1만 번 호출했을 때 다시 컴파일한 코드의 관리 할당이 1.28MB에서 0으로 줄었어요. 같은 시그널을 동시에 기다리는 512개 요청의 연결과 완료는 1.409ms에서 0.270ms로 단축됐어요. 프레임 콜백은 스크립트 로드 시 한 번 찾고 핫 리로드 시 갱신해요.

`PackedInt32Array`를 반복해서 복사할 때는 충분히 큰 `int[]`를 한 번 준비하고 `variant.CopyPackedArrayTo(buffer.AsSpan())`를 호출하세요. 1,024개 정수를 10,000번 복사한 실험에서 관리 할당이 41.2MB에서 0으로 줄었어요. [측정 원본](patches/ge-packed-check.csv) · [C# 웹 내보내기](patches/dotnet-web-export.md)

### C# 게임을 브라우저로

[기본 Godot 4의 웹 내보내기](https://docs.godotengine.org/en/stable/tutorials/export/exporting_for_web.html)는 C# 프로젝트를 지원하지 않아요. Enhanced는 [.NET 11 기반 WebAssembly 내보내기](patches/dotnet-web-export.md)를 실험 기능으로 제공해요.

**[YangVil](https://github.com/joygram/yangvil-godot-csharp)**을 Unity에서 Enhanced로 옮길 때 C# 게임 규칙 702줄 중 저장 직렬화 관련 **9줄**을 수정했어요. 이미지 28개와 데이터 테이블 26개는 그대로 썼어요. [브라우저에서 플레이](https://yangvil-godot-csharp.deuklab.workers.dev)

[0.3.0 당시 측정](ENHANCED_HISTORY.md)에서 전송량은 Enhanced C# **12.2 MB**, Unity WebGL **21.8 MB**였어요. 첫 화면까지는 각각 **4.44초**, **3.10초**로 Unity가 빨랐어요. 같은 게임을 캐시 없이 세 번 실행한 중앙값이에요.

**GE 1.8.0 C# 웹 빌드는 Mono만 사용해요.** 1.7.7에서는 단일·멀티스레드 Release 템플릿을 검증했어요. CoreCLR 웹은 개발과 배포를 보류했어요. [바인딩 최적화와 런타임 비교 결과](patches/dotnet-binding-audit.md)

Godot 없이 같은 DLL을 브라우저에서 실행해도 문자열 비교와 해싱에서 성능 차이가 나타났어요. [런타임 단독 측정](patches/dotnet-web-runtimes.md#runtime-isolation) · [연구 TODO](TODO.md)


## 엔진 기능

### 게임을 불러오는 동안 던전 문이 열린다면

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

### 냥빌 C# 게임으로 첫 화면 검사하기

Git, Node.js 22 이상, .NET 11 SDK와 그래픽 환경을 준비하세요. [공개 냥빌](https://github.com/joygram/yangvil-godot-csharp)은 부트 씬 하나에서 C#으로 화면을 만들어요. 예제를 내려받을 폴더에서 다음 명령을 실행하세요.

```sh
git clone https://github.com/joygram/yangvil-godot-csharp.git
cd yangvil-godot-csharp
npm run setup
npm run build
npm run import
npm run ui:lesson
```

**화면 5개와 팝업 3개**를 검사해요. 콘솔에 표시된 검토 폴더의 `village.json`에서 `ui_menu_shop`을 찾아보세요. 실습은 측정값 사본에서 버튼 높이를 104에서 43으로 줄여 최소 크기 44 위반을 확인하고 104로 복구해요. 플레이 저장 파일은 읽거나 쓰지 않아요.

[메뉴 높이를 직접 바꾸고 재검증하기](doc/gdx-yangvil.md) · [검증한 예제 ZIP](https://github.com/joygram/yangvil-godot-csharp/archive/0b420b486afc6cb86ae3792307927423bb4eeb80.zip)

### 테마 하나를 바꾸면 어떤 화면까지 달라질까요?

창틀을 두껍게 바꿨을 때 긴 아이템 이름도 끝까지 보일까요? **Ctrl + Shift + F11**로 게임에서 요소를 선택하고, 연결된 테마 역할을 찾은 뒤 실제 화면으로 비교해요.

- **화면을 보면서 설계해요.** 로컬 이미지에서 색을 고르고 글자 크기, 여백, 호환되는 프레임 묶음과 트윈 시간을 조정해요.
- **여러 시안을 보관해요.** 프로젝트 보관함에 저장하거나 에이전트와 공유해요. 실행 중인 게임은 유지하고 별도 미리보기에서 비교해요.
- **적용 전에 검증해요.** 프로젝트가 등록한 모든 화면과 언어에서 같은 시안이 레이아웃 검사를 통과해야 기본값으로 선택할 수 있어요. 직전 기본값으로 복원할 수도 있어요.

[미리보기 연결부터 시안 적용까지 따라 하기](doc/gdx-ui.md#korean)


**전리품 창 하나를 그려서 세로와 가로 화면에 모두 띄워 보세요.**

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

**GE 1.8.0**은 .NET 11 Mono, SQLite와 C# 웹 템플릿 4종을 제공해요. 성능은 Release로 측정하세요. 교차 출처 격리를 지원하지 않는 호스트에는 단일 스레드가 적합해요. 병렬 작업이 많은 게임은 멀티스레드로 비교하세요. SDK는 `Godot.NET.Sdk/4.8.0-ge.1.8.0`이에요. [브라우저 성능과 메모리 측정](patches/mono-1.5.0.csv) · [런타임 연구](patches/dotnet-web-runtimes.md)

[C# 웹 키트 다운로드](https://github.com/joygram/godot-enhanced/releases/tag/dotnet-web-4.8.0-1.8.0)

[편집기와 GDX](https://github.com/joygram/godot-enhanced/releases/tag/editor-4.8.0-1.8.0) · [웹 템플릿](https://github.com/joygram/godot-enhanced/releases/tag/web-template-4.8.0-1.8.0) · [최신 소스 빌드](BUILDING.md) · [템플릿 선택](#웹-내보내기)

최신 UI 제작 기능은 `main` 소스를 기준으로 설명해요. GE 1.8.0의 편집기, GDX, 웹 템플릿과 C# 키트는 같은 커밋에서 빌드했어요. [배포 버전 기준](BUILDING.md#버전-기준) GDX에는 Node.js 22 이상, 플레이 제어에는 데스크톱 디버그 빌드, HTML 변환에는 Chrome 또는 Edge가 필요해요.

[빌드 도구 설정](BUILDING.md)을 마친 뒤 저장소 루트에서 실행하세요. [플랫폼별 설치 프로그램](ENHANCED_HISTORY.md#installers)도 제공해요.

```sh
npm run doctor
npm run build
npm run install:local
gdx --help
```

명령을 찾지 못하면 설치한 bin 폴더를 `PATH`에 추가하고 터미널을 다시 여세요. `npm run local`은 편집기와 웹 템플릿 네 가지를 함께 빌드하고 설치해요.

## 웹 내보내기

[웹 템플릿 1.8.0](https://github.com/joygram/godot-enhanced/releases/tag/web-template-4.8.0-1.8.0)에서 네 종류 모두 받을 수 있어요.

배포 페이지에서 기능과 스레드 방식을 고른 뒤, 아래 표의 파일명 끝부분으로 다운로드한 ZIP을 확인하세요.

| 웹 프리셋 | 멀티 스레드 (multi-threaded) | 단일 스레드 (single-threaded) |
| --- | --- | --- |
| SQLite 내장 | `wasm32.zip` | `wasm32.nothreads.zip` |
| GDExtension 지원 | `wasm32.dlink.zip` | `wasm32.nothreads.dlink.zip` |

호스팅 환경이 교차 출처 격리를 지원하지 않으면 단일 스레드 템플릿을 선택하세요. 버전을 바꿀 때는 같은 버전의 편집기로 게임 팩을 다시 내보내세요.

---

**Enhanced & GDX** — [Enhanced history](https://github.com/joygram/godot-enhanced/commits/main/) · [Preserved engine history](https://github.com/joygram/godot-enhanced/tree/archive/godot-history)

**Upstream reference engine** — [Godot Engine](https://github.com/godotengine/godot/commit/6b1d9928daae3867beddb1110a99468b4b09cf34) · [License](LICENSE.txt) · [Third-party notices](COPYRIGHT.txt)

<p align="center">Developed by <a href="https://github.com/joygram">joygram</a> &amp; AI Agent<br>
Godot Enhanced는 AI와 함께 개발합니다.</p>
