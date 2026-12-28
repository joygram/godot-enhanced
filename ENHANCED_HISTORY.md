# godot-enhanced — Godot 4.8 with a live boot screen (no frozen splash), smaller web downloads, Web (WASM) memory patch, C# web export, Korean IME fix and verified Japanese input

Patched build of [Godot Engine](https://github.com/godotengine/godot) [`4.8-stable`](https://github.com/godotengine/godot/commit/6b1d9928daae3867beddb1110a99468b4b09cf34). See the [current guide](README.md) for the source version. The 1.3.0 editor uses the published 1.2.0 web templates. The [1.3.0 C# kit](https://github.com/joygram/godot-enhanced/releases/tag/dotnet-web-4.8.0-1.3.0) includes SQLite in its web templates.

## 4.8.0-1.8.0

- Reuse shader names in ShaderMaterial, CanvasItem and GeometryInstance3D. Rebuild with `Godot.NET.Sdk/4.8.0-ge.1.8.0`.
- Faster scalar conversions, Unicode decoding and node property batches. Optional ReadyToRun for the desktop editor. [Measurements and limits](patches/ge-1.8.0-csharp.md)
- Mono Web includes native SQLite import resolution and interpreter trampolines.

## 4.8.0-1.7.7

- The editor, GDX, web templates and C# kits share [5724fe4494](https://github.com/joygram/godot-enhanced/commit/5724fe449485fa14aec042b0120f852a127ff353). Use `Godot.NET.Sdk/4.8.0-ge.1.7.7` and rebuild C# projects.
- Batch 2D and 3D transforms and use 2,960 generated accessors across 209 types. [Measurements](patches/ge-1.7.7-node-batches.csv) · [YangVil](patches/yangvil-177.md) · [Open work](TODO.md#ge177-next)

## 4.8.0-1.7.0 (development history)

- Use Godot.NET.Sdk/4.8.0-ge.1.7.0, the 1.7.0 editor and matching Mono Web templates together. The API assembly version is 1.7.0.0. The SDK, export plugin and runtime reject stale C# bindings.
- Batch Transform2D, Transform3D, Basis, Projection and Aabb array writes. Reuse native storage and streamline managed callbacks, script construction and string conversion.

## 4.8.0-1.6.0 (development snapshot, superseded)

- [C# performance](README.md#csharp-en) · [C# 성능과 사용법](README.md#csharp-ko). Windows x64 .NET 11 medians for 50 traversals of 1,024 integers improved from 104.642 to 2.5065 ms for typed dictionaries and 2.0115 to 0.337 ms for typed arrays. [Raw GE 1.5 and 1.6 results](patches/ge-packed-check.csv)
- Use Variant.CopyPackedArrayTo with a reusable span or ReadPackedArray for synchronous reads. Both paths recorded zero managed allocation in the packed integer probe.
- Check constructor rollback, callback lifetime, script reload and generated method signatures. [Game frame logs](patches/ge-combat-frames.csv) separate work time from interval timing.

- [C# callbacks](patches/dotnet-binding-audit.md#frame-callbacks-and-signal-fan-out) avoid temporary argument arrays, resolve frame hooks at script load and distinguish concurrent signal waiters.
- [Frame scheduling](patches/dotnet-binding-audit.md#native-frame-scheduling-and-allocation-attribution) uses measured Windows wake error, resynchronizes after missed periods and fixes event-wait delay units.
- Build and package only Mono Web templates for both thread modes in Debug and Release. CoreCLR Web is on hold.
- Reuse temporary C# binding buffers, fix collectible context and aligned allocation lifetimes, and automate [binding validation](patches/dotnet-binding-audit.md).

## 4.8.0-1.5.0 — 2026-12-25

- Guard deferred script documentation loading during headless editor shutdown. Assemble the signed macOS kit and upload web templates through the release coordinator.

This release combines editor, web template and C# kit changes since the last common release, 4.8.0-1.2.0. The 1.3.1 draft and 1.4.0 development builds remain historical test inputs.

- Editor and GDX include measured UI parts, motion and layout checks, CSS inspection and analyzed GDScript tree export with precise float constants.
- C# web includes SQLite, the 64-bit enum callback fix, single-thread timer and thread pool callbacks, signature validation, optional game assembly protection and crash symbol files.
- Managed hosting fixes reference handle replacement, shutdown finalization, continuation error handling and repeated exception reporting. Script notification dispatch is cached.
- GE uses godotEnhancedSharp.dll, ge-4.8.0-1.5.0, and SDK 4.8.0-ge.1.5.0. Export paths isolate thread and runtime variants. Export rejects incompatible template identities.
- Mono remains the release default. CoreCLR 11 and the pinned experimental CoreCLR 12 worker runtime, framework selection and compact packaging are source experiments. See the [measurement scope](patches/dotnet-web-runtimes.md).
- StringName and NodePath retain their canonical managed text after the first conversion and release it on disposal. GDX now waits for asynchronous C# design and exercise previews.
- DeukBuilder coordinates a single release revision. The inventory checks all three tags and required downloads before publication.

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

## Building and testing 4.8

The Windows editor and the four GDScript web variants have local validation coverage. Linux, macOS and the .NET 11 kits require separate builds. The earlier benchmark figures describe the releases that were measured.

Run `npm run local` from the source root with the [build prerequisites](BUILDING.md). Pair the editor with its own web templates and rebuild imported resources, precompiled GDScript and the exported pack. Release tags use `4.8.0`. The engine reports `4.8.stable` and loads templates from `4.8.stable.enhanced-<version>`.

- Static web builds include SQLite. Disable GDExtension support in the Web preset and verify that the page loads without a side module.
- Use the dlink templates for projects that load WebAssembly extensions. Test threaded and single-threaded builds separately.
- The [gdx CLI](patches/gdx-cli.md) is under development. Test it with a matching debug build. Run `node misc/gdx/test/run.mjs` with `GDX_ENGINE` pointing to that editor. The module runs on desktop debug builds only.

<a id="installers"></a>

## ⚡ Install / update — one command

GDScript (editor + web export templates):

```bash
# Linux · macOS
curl -fsSL https://raw.githubusercontent.com/joygram/godot-enhanced/main/install.sh | bash
```

```powershell
# Windows (PowerShell)
irm https://raw.githubusercontent.com/joygram/godot-enhanced/main/install.ps1 | iex
```

C# / .NET 11 (C# editor + C# web templates + NuGet):

```bash
# Linux · macOS
curl -fsSL https://raw.githubusercontent.com/joygram/godot-enhanced/main/install.sh | bash -s -- csharp
```

```powershell
# Windows (PowerShell)
& ([scriptblock]::Create((irm https://raw.githubusercontent.com/joygram/godot-enhanced/main/install.ps1))) csharp
```

- Update = same command again → latest release, installed releases skipped
- Latest = newest release that has a file for your OS and arch (a platform still building stays on its previous release)
- Run: `godot-enhanced` (added to PATH)
- Location: `~/.godot-enhanced/<release>`, templates in `export_templates/4.8.stable.enhanced-<version>`
- Pin: `GODOT_ENHANCED_TAG=editor-4.8.0-1.3.0` (or `dotnet-web-…`) before the command
- C#: [.NET 11 SDK](https://dotnet.microsoft.com/download) first; project `net11.0` + kit `Program.cs`
- Project shortcut: `package.json` `"engine:update": "curl -fsSL <install.sh URL> | bash"` → `npm run engine:update`

| Platform | GDScript editor | C# kit |
|---|---|---|
| Windows | x86_64, arm64 | x86_64 |
| Linux | x86_64, arm64 | x86_64 |
| macOS | universal | arm64 |

Build from source instead: `npm run build` (checks and installs the toolchain) → [BUILDING.md](BUILDING.md)

🇰🇷 설치·업데이트
- 위 명령 한 줄. GDScript = 기본, C# = `csharp`
- 소스 빌드 = `npm run build` → [BUILDING.md](BUILDING.md)
- 다시 실행 = 최신으로 업데이트 (받은 릴리스는 건너뜀)
- 실행 = `godot-enhanced`

🇰🇷 [한국어 안내](#한국어-안내) · [Patches](#patches) · [Prebuilt Web template](#prebuilt-web-export-template) · [C# web export](#c-net-web-export) · [Releases](https://github.com/joygram/godot-enhanced/releases)

## 🐱 Showcase — a Unity game moved to godot-enhanced C#, almost untouched

Same game, two engines. YangVil (cat-raising RPG) ported from Unity to godot-enhanced C# (.NET 11).

- Unity: [joygram/YangVil](https://github.com/joygram/YangVil) · play: https://yangvil.deuklab.workers.dev
- **godot-enhanced C#**: [joygram/yangvil-godot-csharp](https://github.com/joygram/yangvil-godot-csharp) · play: https://yangvil-godot-csharp.deuklab.workers.dev
- [Current YangVil tutorial](doc/gdx-yangvil.md) · GDX 1.3.0 and the Godot 4.8.0 C# kit 1.2.0
- Historical web build used godot-enhanced `dotnet-web-4.7.2-0.3.0`

**1. Easy Unity migration**
- Game rules C#: copied as-is (9 of 702 lines changed, save JSON only)
- Art + data tables: same 28 images + 26 tables, unchanged
- UI: engine API mapped 1:1 to Godot nodes, **−25% code**

**2. No license burden**
- Engine = Godot (MIT) + godot-enhanced patches: no runtime fee, royalty or seat cost
- Game code = MIT, full engine source open

**3. Easy C# web deploy**
- C# web export that stock Godot 4 lacks
- One command: latest engine → web build → compress → Cloudflare deploy
- **−44% download** vs Unity (12.2 MB vs 21.8 MB)
- .NET 11, latest C# and standard library

**Measured side by side** (same PC, headless Chrome, no cache)

| Web build (median of 3) | Unity WebGL | C# stock template | C# AOT template |
|---|---|---|---|
| Transfer size | 21.8 MB | **12.2 MB (−44%)** | 14.6 MB |
| First screen | **3.10 s** | 4.44 s | 4.70 s |
| Memory (Chrome total) | **650 MB** | 758 MB | 788 MB |

- AOT template = game AOT output linked via `mono_wasm_aot_dir=` (agent test `dotnet-web-aot`)
- AOT gives no startup gain: startup = wasm compile + engine init; AOT helps C# run time
- Reproduce: `node scripts/web/compare.mjs 3` in yangvil-godot-csharp

## 🗄️ 0.3.10 — Static web export works: built-in SQLite no longer crashes, extensions dropped automatically

| rpg2d web (threads) | dlink 0.3.9 | **static 0.3.10** |
|---|---|---|
| Engine wasm files | `index.wasm` + `index.side.wasm` 43 MB + `libgdsqlite` | **`index.wasm` only (39 MB)** |
| Boot to the game's settle log line (headless Chrome) | 9.6 to 11.0 s | 9.2 to 9.4 s |

- Fixed: static templates stopped with `RuntimeError: unreachable` when the game opened a database (the SQLite file layer called `file_exists` on an empty object). Static SQLite never worked before this version
- New: a web export with `variant/extensions_support=false` leaves out every `.gdextension` (file, extension list entry, library). No exclude rule needed in the project
- Project side: only `variant/extensions_support=false`

## ⚡ 0.3.8 — GDScript compiled once, not at every start (source runs), more scripts prebuilt in exports

| Improved | Before | 0.3.8 |
|---|---|---|
| Unchanged rerun (rpg2d, 722 scripts) | 17.7 s | 11.5 s |
| Script work at start | 10.4 s compile | 1.9 s apply |
| After editing a function body | every script compiled | that script only |
| Scripts storable as prebuilt | 495 of 722 | all 722 |

- Released in 0.3.10 (editor, web templates, C#, one version). 0.3.8 (editor only) and 0.3.9 (static web templates stopped on the first database open) are removed: with 0.3.6 web templates the prebuilt scripts are dropped and compiled at start
- Web boot on rpg2d (headless Chrome, to the game's boot log line): 10 s with matching templates, 22 s with 0.3.6 templates
- The source-run cache stays opt-in and not recommended yet: one unexplained crash seen on rpg2d, see [known issue](patches/gdscript-dev-cache.md)
- Opt-in: `debug/gdscript/prebuilt_cache=true`. Compiled results kept in the project data folder, applied on the next run
- A dependency is compared by its declarations, not its whole source: editing a function body or a comment keeps dependents valid
- Kept per mode: release, debug, debug with a debugger attached (local variable names). Bound to the engine build
- Prebuilt format now stores engine singleton constants (`Time`, `OS`, ...), arrays and dictionaries holding objects, empty callables. Also in exports
- Debug exports keep debugger information in prebuilt scripts, release exports do not
- Fixed for exports too: applying a prebuilt script next to compiled ones made two objects for one inner class
- First run after a change pays for storing again (rpg2d, everything stored: 21 s)
- Design and limits: [patches/gdscript-dev-cache.md](patches/gdscript-dev-cache.md)
## ⛔ 0.3.7 — withdrawn (GDScript prebuilt cache for source runs)

- Withdrawn, releases removed. Latest release = 0.3.6
- Defects: one changed script invalidated every script depending on it, no debug / release distinction in the stored result
- What it tried, kept here for the record:

- Running a project from `.gd` sources compiled every script at each start. `debug/gdscript/prebuilt_cache=true` keeps the compiled result on disk and applies it next time
- rpg2d (722 scripts), unchanged rerun: autoloads + main scene 17.7 s → 13.2 s; script work 10.4 s → 1.5 s
- A stored result is used only while the script and every script it was compiled against are unchanged
- Prebuilt format now stores engine singleton constants (`Time`, `OS`, ...), arrays and dictionaries holding objects, empty callables. rpg2d: 495 → all 722 scripts storable, also in exports
- Limits and design: [patches/gdscript-dev-cache.md](patches/gdscript-dev-cache.md)

## 🔧 0.3.6 — Boot fixes: test runs keep a live window and no longer change the remembered window

- `--script` and command-line window runs (tests, tools) saved their window as the game's remembered window → the game opened at a test size, then changed. They no longer use or overwrite it
- `--script` runs skipped the boot screen and sat on a frozen window. Now the splash shows a progress bar and the window stays responsive (rpg2d check run: 17 s → 0.5 s)

## 🚪 0.3.5 — Boot improved: no frozen splash, live loading screen, window opens where it was

| Improved | Before | 0.3.5 |
|---|---|---|
| Window while loading | Frozen splash, not responding (17 s) | Live boot screen, stall about 1 s |
| Progress | None | Bar + the item being loaded |
| Window icon | Engine icon until the game is in | Project icon from the first frame |
| Window place and size | Default, then jumps after load | Created where it was |
| Aspect | Bars around the kept aspect | Window takes the game's aspect |
| Game code needed | Loader scene, window restore script | Project settings only |

- Measured on rpg2d (Windows): 17.4 s load, 16.5 s of it autoloads, all of it on a frozen window before
- Faster to feel, same load: autoloads and the main scene load on a loader thread while the screen keeps running
- Works with no code: `application/boot_splash/show_progress=true` → engine default boot screen
- Make it yours: `application/boot_splash/scene` → your own scene replaces the default
- Your scene hears what is loading (`_boot_progress(fraction, step, name)`) and when the game is in (`_boot_finished()`)
- Window: `display/window/size/remember`, `display/window/size/follow_content_aspect`
- 0.3.4 was withdrawn (editor crashed on exit): its features are in 0.3.5
- Guide: [patches/boot-startup-guide.md](patches/boot-startup-guide.md), design: [boot scene](patches/boot-scene.md), [window geometry](patches/window-geometry.md)
## 🔧 0.3.3 — Fix: static web templates expose `Module.FS` and `Module.GL`

- 0.3.2 static templates: `Module.FS` undefined → custom loaders mounting lazy files crash (`Cannot read properties of undefined (reading 'cwd')`)
- dlink builds exported them through `MAIN_MODULE`; static builds now list `FS`, `GL` in `EXPORTED_RUNTIME_METHODS`

## 🗄️ 0.3.2 — SQLite built into the web template (no dlink side module)

| rpg2d web (threads) | 0.3.1 dlink | **0.3.2 static** |
|---|---|---|
| Engine wasm files | `index.wasm` + `index.side.wasm` 42 MB + `libgdsqlite` | **`index.wasm` only** |
| `variant/extensions_support` | on | **off** |

- New module `enhanced/modules/sqlite` = [godot-sqlite](https://github.com/2shady4u/godot-sqlite) linked into the engine, same `SQLite` class and API
- Off by default; web static templates (`web_release.zip`, `web_nothreads_release.zip`) build with `module_sqlite_enabled=yes`
- dlink templates and editors unchanged (keep using the godot-sqlite GDExtension)
- Why: iOS Safari stalled at boot loading the dlink side module
- Use 0.3.3 or later (0.3.2 static templates miss `Module.FS`)
- Design: [patches/sqlite-module.md](patches/sqlite-module.md)

## 🔧 0.3.1 — Fix: GDScript prebuild crashed on web (bytecode made on 64-bit, run on wasm32)

| Prebuild (`script_export_mode=3`) on web | 0.3.0 | **0.3.1** |
|---|---|---|
| Boot | crash | **✔** |

- Error: `Index p_op = 156 is out of bounds (Variant::OP_MAX = 25)`, `RuntimeError: operation does not support unaligned accesses`
- Cause: `OPCODE_OPERATOR` cache size followed pointer size (2 slots on 64-bit editor, 1 on wasm32) → instruction length mismatch
- Fix: cache fixed at 2 slots on every platform (`GDScriptFunction::OPERATOR_CACHE_SLOTS`), prebuild format 2 (old prebuilds fall back to tokens)

## 🚀 0.3.0 — GDScript prebuild ships everywhere, all web on Emscripten 7.0.0 (C# too)

| 0.3.0 release | Contents | Status |
|---|---|---|
| `editor-4.7.2-0.3.0` | editors ×6 + export_templates.tpz | ✔ 5 runners verified |
| `web-template-4.7.2-0.3.0` | threads / nothreads × static / dlink | ✔ Emscripten 7.0.0 |
| `dotnet-web-4.7.2-0.3.0` | C# kits Linux · macOS · Windows | ✔ Emscripten 7.0.0 |

**GDScript prebuild in every release** (`script_export_mode=3`)
- Editor + templates from the same release → prebuilt bytecode loads, no parse · analyze · compile
- Template folder `4.7.2.stable.enhanced-0.3.0` keeps editor and templates paired

**C# web on Emscripten 7.0.0**

| C# web template link | 6.0.2 pin | **0.3.0 (7.0.0)** |
|---|---|---|
| release / debug × threads / nothreads | needed old toolchain | **✔ 4 of 4 linked** |

- Error: `undefined symbol: _Unwind_CallPersonality` (`libmono-wasm-eh-wasm.a`)
- Cause: .NET 11 runtime pack prebuilt by Emscripten 6; LLVM 23 renamed it `__gxx_wasm_personality_v0`
- Fix: old name forwards to the new one ([gd_mono_wasm_unwind.cpp](modules/mono/mono_gd/gd_mono_wasm_unwind.cpp))

**Cleanup**
- Removed broken releases `web-template-4.7.2-0.1.9`, `0.2.0` (threads + dlink crash at startup)

## 🔧 0.2.1 — Fix: Emscripten 7.0.0 (latest), web threads + GDExtension work again

- Fix, not a new feature: stock Godot already supports web threads + GDExtension
- Emscripten 7.0.0 (latest) supported, multithreaded web included
- Resolved: 0.2.0 threads + dlink template crashed at startup

| Web template | 0.2.0 (Emscripten 6.0.2) | **0.2.1 (7.0.0)** |
|---|---|---|
| threads + dlink (GDExtension) | ✘ crash at startup | **✔ boots** |
| real game (SQLite GDExtension, threads) | ✘ stalls 49% | **✔ boot 10 s, 0 errors** |

- Web templates (GDScript): Emscripten 6.0.2 → **7.0.0**, set in `misc/scripts/emscripten-version`
- Error: `setting 'sig'`, then GL `LinkError`
- Cause: 6.0.2 bound GL aliases to wasm exports before instantiation
- GDExtension web builds: rebuild with 7.0.0 (6.0.2 side modules → `resolved is not a function`)

## ⚡ 0.2.0 — GDScript prebuild, export templates locked to the release

**GDScript prebuild** (`script_export_mode=3`)
- Export stores compiled classes + bytecode; load skips parse · analyze · compile
- Mismatch or unsupported content → falls back to binary tokens (mode 2)
- Baseline to beat (400 scripts, mode 2): analyze 142 ms, compile 40 ms, parse 23 ms
- Check: agent test `gdscript-prebuild` runs feature scripts in mode 2 and 3, compares output
- Design: [patches/gdscript-prebuild.md](patches/gdscript-prebuild.md)

**Export templates locked**
- Template folder: `4.7.2.stable` → **`4.7.2.stable.enhanced-0.2.0`**
- Editor exports only with templates from its own release; stock Godot or another release never picked up
- Applies to: export lookup, template manager, C# export
- Install: put release templates in `export_templates/4.8.stable.enhanced-<version>/`

## ✂️ 0.1.9 — C# iOS: GodotSharp trimming works, binary −63% (opt-in)

| `ios-arm64` NativeAOT, sample C# project | Default | **`GodotTrimGodotSharp=true`** |
|---|---|---|
| `Game.dylib` | 18.6 MB | **6.8 MB (−63%)** |
| Simulator app (Debug) | 139.9 MB | **111.6 MB** |
| Simulator run | ✔ `trim ok 3` | ✔ `trim ok 3` |

- 0.1.7 trimmed build failed at runtime: `instance_create(): native_name == StringName()`
- Cause: NativeAOT removed `NativeName`, which Godot reads by reflection
- Fix: keep list [`GodotSharp.TrimRoots.xml`](modules/mono/editor/Godot.NET.Sdk/Godot.NET.Sdk/Sdk/GodotSharp.TrimRoots.xml), only those fields kept
- Turn on: `<GodotTrimGodotSharp>true</GodotTrimGodotSharp>` in the `.csproj`
- Opt-in: verified on one sample project only

## 🍎 0.1.8 — C# on iOS runs again (.NET 11), verified in the simulator

> With .NET 11, Godot C# iOS exports built but the game had no C#: "`.NET: Failed to load hostfxr`". Fixed and run-tested.

| iOS Simulator (iOS 27.2), sample C# project | Before | **0.1.8** |
|---|---|---|
| Export | "project assembly not found" | **OK** |
| App start | `.NET: Failed to load hostfxr` | **C# `_Ready` runs, `[Export]` array intact** |

- Cause: .NET 11 NativeAOT names the library `libGame.dylib`; Godot looks for `Game.dylib`
- Fix: export plugin drops the `lib` prefix after publish and sets the install name
- Test: [`ios-sim-csharp.sh`](misc/scripts/agent_tests/ios-sim-csharp.sh) — export → `xcodebuild` → `simctl` run → log `trim ok 3`
- Not verified: physical device

## 🧩 0.1.6 — GDExtension web builds pre-compressed too (side module −76%)

> Web games with GDExtensions (dlink) load a ~43 MB `.side.wasm`. 0.1.3 compression skipped it; now it's covered.

| dlink web export (`extensions_support`) | Before | **0.1.6** | |
|---|---|---|---|
| `.side.wasm` (engine side module) | 42.8 MB | **10.1 MB** | **−76%** |
| `.wasm` (main module) | 1.3 MB | **0.5 MB** | **−58%** |

- `.side.wasm` now fetched by the Godot preloader → gzip inflate + loading bar progress
- Handed to Emscripten as a blob URL; no server config
- Verified: headless Chrome, static and dlink exports, 0 errors, heap 38.4 MB both
- Test: [`web-memory.sh`](misc/scripts/agent_tests/web-memory.sh) runs both variants when a dlink template exists

## 📱 0.1.5 — C# Android: managed code −83%, trimmed by default

> Godot C# Android exports ship the whole .NET framework and `GodotSharp`. godot-enhanced trims them, same rule as the web.

| `android-arm64` publish (sample C# project) | Before | **0.1.5** | |
|---|---|---|---|
| Managed `.dll` total | 29.8 MB | **5.0 MB** | **−83%** |
| `GodotSharp.dll` | 5.9 MB | **2.8 MB** | **−52%** |
| Publish folder (with native runtime) | 100.1 MB | **74.9 MB** | **−25%** |

- `PublishTrimmed` on by default for Web and Android; game assembly kept whole (scripts found by reflection)
- One rule in `Sdk.targets` for both platforms. iOS unchanged (NativeAOT)
- Opt out: `<PublishTrimmed>false</PublishTrimmed>`, or keep more with `TrimmerRootAssembly`
- Measured: Linux agent, .NET 11, test [`dotnet-trim.sh`](misc/scripts/agent_tests/dotnet-trim.sh), 2026-11-17
- Not yet verified: running on an Android device

## 🇯🇵 0.1.4 — Japanese input on Linux, verified (日本語入力 OK)

> "Godot won't take Japanese on Linux" — tested on X11 and Wayland with fcitx5 + Mozc, now checked on every agent run.

| Session | Switch | Result |
|---|---|---|
| X11 + fcitx5 | tray / `fcitx5-remote` | `にほんご` ✔ |
| X11 + fcitx5 | `Ctrl+Space` | `にほんご` ✔ |
| Wayland (sway) + fcitx5 | tray / `fcitx5-remote` | `にほんご` ✔, preedit shown |
| Wayland (sway) + fcitx5 | `Ctrl+Space` | `にほんご` ✔, preedit shown |

- Engine unchanged: X11 (XIM) and Wayland (`text-input-v3`) both work
- `Ctrl+Space` reaches fcitx5, not swallowed
- First key right after the first Mozc use may come out Latin → Mozc start-up, same in a plain Xlib app
- Not verified: KDE KWin (headless KWin can't inject keys)
- Setup tips, method, raw results: [patches/linux-ime-japanese.md](patches/linux-ime-japanese.md)
- Tests: [`ime-linux.sh`](misc/scripts/agent_tests/ime-linux.sh), [`ime-wayland.sh`](misc/scripts/agent_tests/ime-wayland.sh)

## 🗜️ 0.1.3 — web download up to −75%, no server setup

> Godot web games are big, and most hosts (itch.io, game portals) don't let you set compression headers. godot-enhanced compresses at export and unpacks in the browser.

| Web download | Before | **Pre-compressed** | |
|---|---|---|---|
| Engine `.wasm`, GDScript template | 36.4 MB | **9.3 MB** | **−75%** |
| Engine `.wasm`, C# template | 39.3 MB | **10.4 MB** | **−73%** |
| Game `.pck` (rpg2d) | 36.5 MB | **22.9 MB** | **−38%** |
| **rpg2d total** (wasm + pck) | 72.9 MB | **32.2 MB** | **−56%** |

- Export option **`compression/precompress`** (Web preset, default off) → `.pck` and `.wasm` gzipped in place
- Loader sees the gzip signature → inflates with the browser's `DecompressionStream`. No server config
- File names unchanged → no double-decompress if the host also gzips
- Loading bar counts downloaded (compressed) bytes
- Measured: gzip -6 on existing exports, 2026-11-17
- Verified: headless Chrome boots a pre-compressed export (wasm 9.7 MB on disk), 0 errors, heap unchanged (38.4 MB)
- dlink `.side.wasm`: covered from 0.1.6. Not yet: C# runtime files (loaded outside the Godot preloader)

## 🚀 0.1.1 — C# on the web, and it's light

> Official Godot 4 **cannot** export C# to the web. godot-enhanced does — then cuts it down hard.

| C# web build (real game, .NET 11) | Before | **0.1.1** | |
|---|---|---|---|
| Download (`.pck`) | 64.0 MB | **10.7 MB** | **−83%** |
| WASM heap after boot | 160.1 MB | **95.8 MB** | **−40%** |
| Empty C# project, WASM heap | 154.1 MB | **79.8 MB** | **−48%** |
| Managed (.NET) heap under load | 4.3 MB | **1.3 MB** | **−70%** |
| Errors in browser | 0 | **0** | save/load verified |

- **PCK diet**: unused `.a`, ICU data, build metadata dropped → 64 → 30 MB
- **Zero-copy assembly load**: `need_copy=false`, no permanent copy peak → heap 160 → 115 MB
- **IL trimming**: unused framework code removed; game + `GodotSharp` kept → 30 → 10.7 MB
- **Web-tuned GC**: 1 MB SGen nursery → shorter minor GCs. Override: `MONO_GC_PARAMS`
- **.NET 11** runtime pack, Emscripten 6.0.2
- Also: Windows Hangul IME fix

### 🔍 GDScript web: a memory leak found in Godot's compiler

- Tracked: rpg2d web boot → WASM heap kept growing, never came back down
- Found: GDScript parsers of mutually dependent scripts hold each other → syntax trees never freed
- Found: compiling a script pulls its whole dependency chain → every tree in memory at once
- Fixed: parser released before dependencies compile; cached parsers cleared after the outermost reload
- Result: trees freed right after compile, lower boot peak. Script behavior unchanged
- Applies to every GDScript project, not only C#. Biggest win on web (heap never shrinks)

| rpg2d boot static memory (`autoload_first`) | Before | **After** | |
|---|---|---|---|
| Desktop run logs, 2026-11-13 | 145.8 – 165.5 MB (16 runs) | **67.4 – 68.0 MB** (13 runs) | **≈ −56%** |

- Drop starts with the first run on the patched editor (10:07, release `88690556f4`)

## 🧩 0.1.2 — GDExtensions in C# web, 3 C# web crashes fixed

> C# web games can now use GDExtensions (e.g. SQLite). Not possible with dlink: the .NET runtime is not PIC.

| C# web crash (any C# web game) | Fix |
|---|---|
| `Variant.As*()`, `Call()` → `aot-runtime-wasm.c:188` | All engine call signatures in the interpreter table |
| `await ToSignal` → `function signature mismatch` | `Error` interop returns 64-bit, matching C# |
| Single-threaded export picked the threaded runtime | Thread choice set early (`Browser.props`) |

| SQLite on the web (rpg2d DB, 80k rows, Chrome) | Heap after | DB read | Download |
|---|---|---|---|
| GDScript + GDExtension (dlink) | 198.8 MB | 386 ms | 77.7 MB |
| **GDScript + static link** | 198.8 MB | **292 ms (−24%)** | **67.8 MB (−9.8)** |
| **C# + static link** (new) | 238.5 MB | **290 ms** | 77.8 MB |
| C# + `Microsoft.Data.Sqlite` | 194.3 MB | 2,228 ms | 77.7 MB |

| 200 classes, same test (Chrome) | GDScript | C# |
|---|---|---|
| WASM heap | 38.4 MB | 55.4 MB (+17, .NET runtime) |
| Integer math | 69.6 ms | **23.2 ms (3×)** |
| Object / collections | 109.3 / 57.3 ms | 90.6 / 45.6 ms |

- `static_gdextensions=sqlite`: GDExtension linked into the web template, source unchanged
- Prebuilt `.a` (release/debug × threads/nothreads) on release `static-gdext-emsdk6.0.2`, fetched by name
- `mono_wasm_native_packages=Id/Version`: NuGet native libraries (e.g. `e_sqlite3`) in the C# template
- C# web templates: threads and **nothreads** (no COOP / COEP needed)
- Shared build cache: Mac reused 1,932 Linux-built objects, compiled 14, 1 min 18 s
- Remote build agents (Linux, macOS): build → test (web memory, Safari WebKit) → release, no SSH
- All numbers and conditions: [BENCHMARKS.md](BENCHMARKS.md)

- Measured: Windows, headless Chrome, debug = release
- Reference: official Godot empty GDScript web = 55.4 MB WASM heap
- Version `<godot>-<enhanced>` → `4.8.0-<enhanced>`, source [`ENHANCED_VERSION`](ENHANCED_VERSION)
- Engine build name: `enhanced-0.3.10`

**Keywords:**
- Godot 4 C# web export, Godot 4.7 C# HTML5, "C# projects cannot be exported to the web" fix
- Godot .NET 11 web, Godot C# WebAssembly, Mono WASM, Godot mono HTML5
- Unity to Godot C# migration, Unity alternative web export
- Godot memory optimization, Godot performance optimization, Godot web game too big
- Godot web export memory, WASM heap out of memory, GDScript parser memory leak
- Godot SQLite web, GDExtension web export, GDExtension without dlink, SharedArrayBuffer COOP COEP
- Godot web export threads crash fix, Godot web threads dlink startup error
- "Cannot set properties of undefined (setting 'sig')", "function import requires a callable" Godot
- Godot Emscripten 7, Godot Emscripten 7.0.0 web template, GDExtension rebuild Emscripten 7
- GDScript prebuild, GDScript precompile export, Godot compiled GDScript bytecode, script_export_mode
- Godot C# web Emscripten 7, "undefined symbol: _Unwind_CallPersonality", __gxx_wasm_personality_v0
- Godot web game itch.io Poki CrazyGames, Godot AdSense web, Godot Safari iOS web
- Godot ARM64 Windows Linux, Apple Silicon Godot
- Godot web export size, Godot web build too large, Godot HTML5 gzip brotli compression, itch.io Godot loading slow
- Godot Korean IME, Godot 한글 입력 버그, Godot Hangul input, CJK input, LineEdit / TextEdit caret
- Godot GDExtension web size, Godot side.wasm too big, Godot dlink web export slow loading
- Godot C# iOS export failed to load hostfxr, Godot .NET 11 iOS, Godot C# iOS simulator
- Godot C# iOS app size, Godot NativeAOT iOS binary too big, Godot mono iOS export size
- Godot C# Android APK size, Godot C# Android trimming, Godot mono Android too big, Godot .NET mobile export size
- Godot 일본어 입력, Godot 일본어 IME 리눅스, Godot Japanese input not working
- Godot Japanese IME Linux, Godot Mozc fcitx5 ibus, Godot Wayland text-input-v3 IME
- Godot 日本語入力, Godot 日本語入力 できない, Godot IME 変換 できない, Godot Linux Mozc fcitx5, Godot Wayland 日本語, Godot LineEdit 日本語

## Patches

| Patch | Platform | Fixes |
|---|---|---|
| [Linux Japanese input check](patches/linux-ime-japanese.md) | Linux X11 + Wayland | Mozc via fcitx5 verified, automated tests |
| Web pre-compression | Web | Big `.pck` / `.wasm` downloads, no server gzip |
| [GDScript prebuild](patches/gdscript-prebuild.md) | All, aimed at Web / WASM | Ships compiled bytecode, no compile at boot (0.2.0) |
| [GDScript prebuilt cache](patches/gdscript-dev-cache.md) | Desktop, source runs | Compiled scripts kept between runs, opt-in (0.3.8) |
| [SQLite engine module](patches/sqlite-module.md) | Web static templates | SQLite without dlink side module (0.3.2) |
| [Boot scene](patches/boot-scene.md) | All | Project's first screen runs while autoloads and the main scene load on a loader thread; project icon from the first splash frame (0.3.5). [Guide](patches/boot-startup-guide.md) |
| [Window geometry](patches/window-geometry.md) | Desktop | Engine remembers window size, position, mode and follows the kept content aspect (0.3.5) |
| [Windows IME queued key](patches/windows-ime-queued-key.md) | Windows editor + game | Korean (Hangul) typing loses caret advance after a syllable is committed |
| [GDScript parser release](patches/gdscript-parser-release.md) | All, aimed at Web / WASM | Syntax trees of mutually dependent scripts stay alive after compile → high peak memory at boot |
| [C# (.NET) web export](patches/dotnet-web-export.md) | Web + C# editor | Export C# projects to the web (Mono on WebAssembly). Experimental. Taken from upstream PR #106125 and ComplexRobot's rebase |

## Branches

- `main` tracks Godot `4.8-stable` with the Enhanced changes.
- Version branches (e.g. `4.7`) are cut from `main` only when an older version still needs fixes.
- Upstream Godot: add `https://github.com/godotengine/godot.git` as a remote.
- Upstream tags kept (`4.7.2-stable`, …).

## Use

Build this branch:

```sh
git clone --branch main --depth 1 https://github.com/joygram/godot-enhanced.git
cd godot-enhanced
# Windows editor (MSVC)
python -m SCons platform=windows target=editor arch=x86_64
# Web export template (Emscripten)
scons platform=web target=template_release module_sqlite_enabled=yes
```

Legacy 4.7.2 only. The following patch files do not reproduce the 4.8 source tree.

```sh
git apply patches/godot-4.7.2-windows-ime-queued-key.patch
git apply patches/godot-4.7.2-gdscript-parser-release.patch
git apply patches/godot-4.7.2-dotnet-web-export.patch
```

Apply all three (as above), or only the ones you need — each patch also applies on its own and in any order (checked with `git apply` on `4.7.2-stable`).

## Prebuilt Web export template

- `npm run release -- web` builds the Web template from this branch and publishes it on [Releases](https://github.com/joygram/godot-enhanced/releases).
- Assets: 4 zips, threads / nothreads × static / dlink (`godot.web.template_release.wasm32[.nothreads][.dlink].zip`)
- dlink = GDExtension support; threads = server must send COOP / COEP
- Use: Web export preset → Custom Template → Release → the zip.
- Emscripten 7.0.0 (`misc/scripts/emscripten-version`), GDScript and C# alike.
- With dlink, your GDExtension web builds must use the same version.
- These are the GDScript templates. C# web projects need the separate `.mono` templates below.
- GDExtension without dlink: build the template with `static_gdextensions=<name>` (list: [misc/static_gdextensions.json](misc/static_gdextensions.json)).

## C# (.NET) web export

- Targets **.NET 11** (`net11.0`); game projects must use the same framework as the templates. .NET 9 support ended on 2026-11-10.
- Needs the C# editor and `.mono` web templates built from this branch with `module_mono_enabled=yes`. How: [patches/dotnet-web-export.md](patches/dotnet-web-export.md).
- Releases: `npm run release -- csharp` publishes them to [Releases](https://github.com/joygram/godot-enhanced/releases).
- GDExtension: only statically linked (`static_gdextensions=<name>`), dlink is not possible.
- Threads follow the export preset's Thread Support. Threaded template: host with COOP / COEP headers.
- Not only C++: the patch also changes C#, MSBuild and SCons files. The build needs the .NET 11 SDK and the `wasm-tools` workload, and ships `GodotSharp` assemblies and NuGet packages next to the editor.

## Keeping up with upstream

Set `NEXT_GODOT_TAG` to the next official stable tag. With the Godot repository configured as `upstream`, preview conflicts against the current base before updating the source.

```sh
git fetch upstream --tags
git merge-tree --write-tree --merge-base=4.8-stable "${NEXT_GODOT_TAG:?Set NEXT_GODOT_TAG first}" HEAD
```

## Status

- Not an official Godot build. Not submitted upstream yet.
- Earlier measurements below refer to their listed versions. Recheck them on 4.8.
- License: MIT, same as Godot. See [LICENSE.txt](LICENSE.txt).
- Original Godot readme: [upstream README](https://github.com/godotengine/godot/blob/4.8-stable/README.md).

## Credits

- C# web export: Raul Santos ([godotengine/godot#106125](https://github.com/godotengine/godot/pull/106125)), ComplexRobot ([godot](https://github.com/ComplexRobot/godot), [godot-dotnet-web-export](https://github.com/ComplexRobot/godot-dotnet-web-export)), Dom Finn.
- Godot Engine contributors, MIT license.

---

## 한국어 안내

Godot `4.8-stable` (`6b1d9928da`) 기반 소스입니다. 현재 소스 버전은 [시작 안내](README.md)를 확인하세요. 검증 중에는 설치 명령으로 받는 공개 버전이 4.7.2일 수 있습니다.

### 4.8 빌드와 검증

로컬 검증 대상은 Windows 편집기와 GDScript 웹 템플릿 4종입니다. Linux와 macOS 편집기, .NET 11 키트는 따로 빌드합니다. 이전 릴리스의 성능 수치는 당시 측정한 버전에만 해당합니다.

[빌드 준비](BUILDING.md)를 마친 뒤 소스 루트에서 `npm run local`을 실행합니다. 편집기와 웹 템플릿은 같은 릴리스를 사용하고 임포트 결과, GDScript 사전 컴파일 데이터, 웹 내보내기 결과를 새로 만듭니다. 릴리스 태그의 엔진 버전은 `4.8.0`이며 템플릿 폴더는 `4.8.stable.enhanced-<버전>`입니다.

- SQLite 내장 정적 웹은 Web 프리셋의 GDExtension 지원을 끄고 사이드 모듈 요청 없이 DB가 열리는지 확인합니다.
- 웹 확장 모듈을 쓰는 프로젝트는 dlink 템플릿을 사용합니다. 스레드 사용 여부에 따라 각각 검사합니다.
- [gdx CLI](patches/gdx-cli.md)는 개발 중입니다. 데스크톱 디버그 빌드에서만 사용하는 모듈입니다. `GDX_ENGINE`에 해당 편집기 경로를 지정한 뒤 `node misc/gdx/test/run.mjs`를 실행합니다.

바로가기: [0.3.5 부팅 개선](#-035--부팅-개선-멈춘-스플래시-없음-살아-있는-로딩-화면-창은-있던-자리에서-열림) · [0.3.3](#-033--수정-정적-웹-템플릿이-modulefsmodulegl-내보냄) · [0.3.2 SQLite 내장](#️-032--sqlite-를-웹-템플릿에-내장-dlink-사이드-모듈-없이) · [0.3.1](#-031--수정-웹-gdscript-사전-빌드-시작-오류-64비트에서-만든-바이트코드를-wasm32-가-읽음) · [0.3.0 사전 빌드](#-030--gdscript-사전-빌드-전-릴리스-탑재-웹-전부-emscripten-700-c-포함) · [패치 목록](#patches) · [English](#godot-enhanced--godot-48-with-a-live-boot-screen-no-frozen-splash-smaller-web-downloads-web-wasm-memory-patch-c-web-export-korean-ime-fix-and-verified-japanese-input)

### 🗄️ 0.3.10 — Static web export works: built-in SQLite no longer crashes, extensions dropped automatically

| rpg2d web (threads) | dlink 0.3.9 | **static 0.3.10** |
|---|---|---|
| Engine wasm files | `index.wasm` + `index.side.wasm` 43 MB + `libgdsqlite` | **`index.wasm` only (39 MB)** |
| Boot to the game's settle log line (headless Chrome) | 9.6 to 11.0 s | 9.2 to 9.4 s |

- Fixed: static templates stopped with `RuntimeError: unreachable` when the game opened a database (the SQLite file layer called `file_exists` on an empty object). Static SQLite never worked before this version
- New: a web export with `variant/extensions_support=false` leaves out every `.gdextension` (file, extension list entry, library). No exclude rule needed in the project
- Project side: only `variant/extensions_support=false`

## ⚡ 0.3.8 — GDScript 를 뜰 때마다가 아니라 한 번만 컴파일 (소스 실행), 내보내기에서 사전 컴파일되는 스크립트 확대

| 개선 | 전 | 0.3.8 |
|---|---|---|
| 변경 없는 재실행 (rpg2d 722개) | 17.7초 | 11.5초 |
| 뜰 때 스크립트 작업 | 컴파일 10.4초 | 적용 1.9초 |
| 함수 본문을 고친 뒤 | 전 스크립트 컴파일 | 그 스크립트만 |
| 사전 컴파일로 저장 가능 | 722개 중 495개 | 722개 전부 |

- 0.3.10 에 포함 (편집기, 웹 템플릿, C# 한 버전). 0.3.8 (편집기만) 과 0.3.9 (정적 웹 템플릿이 DB 를 여는 순간 정지) 는 삭제됨: 웹 템플릿이 0.3.6 이면 사전 컴파일을 버리고 뜰 때 컴파일
- rpg2d 웹 부팅 (헤드리스 Chrome, 게임의 부팅 완료 로그까지): 템플릿이 같은 버전이면 10초, 0.3.6 이면 22초
- 소스 실행 캐시는 계속 선택 사항, 아직 권하지 않음: rpg2d 에서 원인 모를 충돌 1건, [알려진 문제](patches/gdscript-dev-cache.md) 참고
- 켜기: `debug/gdscript/prebuilt_cache=true`. 컴파일 결과를 프로젝트 데이터 폴더에 두고 다음 실행에 적용
- 의존 스크립트는 소스 전체가 아니라 선언으로 비교: 함수 본문이나 주석만 고치면 기댄 스크립트 유지
- 모드별 보관: 릴리스, 디버그, 디버거 연결(지역 변수 이름 포함). 엔진 빌드에 묶임
- 사전 컴파일 형식 확장: 엔진 싱글턴 상수(`Time`, `OS` 등), 객체를 담은 배열과 딕셔너리, 빈 Callable. 내보내기에도 적용
- 디버그 내보내기는 사전 컴파일에 디버거 정보 포함, 릴리스 내보내기는 제외
- 수정: 사전 컴파일 적용이 컴파일된 스크립트와 섞이면 내부 클래스 하나에 객체가 둘 생기던 것
- 바뀐 뒤 첫 실행은 다시 저장하는 만큼 느림 (rpg2d 전체 저장 시 21초)
- 설계와 한계: [patches/gdscript-dev-cache.md](patches/gdscript-dev-cache.md)
### ⛔ 0.3.7 — 회수 (소스 실행용 GDScript 사전 컴파일 캐시)

- 회수, 릴리스 삭제. 최신 릴리스 = 0.3.6
- 결함: 스크립트 하나가 바뀌면 그에 기댄 스크립트가 전부 무효, 저장분에 디버그와 릴리스 구분 없음
- 시도한 내용 (기록용):

- 소스(.gd) 실행은 뜰 때마다 전 스크립트를 컴파일. `debug/gdscript/prebuilt_cache=true` = 컴파일 결과를 디스크에 두고 다음 실행에 그대로 적용
- rpg2d (722개), 변경 없는 재실행: autoload + 메인 씬 17.7초 → 13.2초, 스크립트 작업 10.4초 → 1.5초
- 저장분은 그 스크립트와 컴파일이 기댄 모든 스크립트가 그대로일 때만 사용
- 사전 컴파일 형식 확장: 엔진 싱글턴 상수(`Time`, `OS` 등), 객체를 담은 배열과 딕셔너리, 빈 Callable. rpg2d 저장 가능 495개 → 722개 전부, 내보내기에도 적용
- 한계와 설계: [patches/gdscript-dev-cache.md](patches/gdscript-dev-cache.md)

### 🔧 0.3.6 — 부팅 수정: 검사 실행도 창이 살아 있고, 기억된 창을 바꾸지 않음

- `--script` 실행과 명령줄 창 옵션 실행(검사, 도구)이 자기 창을 게임의 기억된 창으로 저장 → 게임이 검사 크기로 떴다가 바뀜. 이제 쓰지도 덮어쓰지도 않음
- `--script` 실행은 부트 화면을 건너뛰어 정지 창. 이제 스플래시에 진행 막대, 창 응답 유지 (rpg2d 검사 실행 17초 → 0.5초)

### 🚪 0.3.5 — 부팅 개선: 멈춘 스플래시 없음, 살아 있는 로딩 화면, 창은 있던 자리에서 열림

| 개선 | 전 | 0.3.5 |
|---|---|---|
| 로드 중 창 | 정지 스플래시, 응답 없음 (17초) | 살아 있는 부트 화면, 멈춤 약 1초 |
| 진행 표시 | 없음 | 진행 막대 + 지금 읽는 항목 |
| 창 아이콘 | 게임이 뜰 때까지 엔진 아이콘 | 첫 프레임부터 프로젝트 아이콘 |
| 창 위치와 크기 | 기본값으로 뜬 뒤 로드 후 튐 | 있던 자리, 있던 크기로 생성 |
| 화면 비율 | 고정 비율 둘레에 띠 | 창이 게임 비율을 따름 |
| 필요한 게임 코드 | 로더 씬, 창 복원 스크립트 | 프로젝트 설정만 |

- 실측 (rpg2d, Windows): 로드 17.4초, 그중 autoload 16.5초, 전에는 그 내내 정지 창
- 로드량은 같고 체감이 달라짐: autoload 와 메인 씬을 로더 스레드에서 읽는 동안 화면은 계속 돎
- 코드 없이: `application/boot_splash/show_progress=true` → 엔진 기본 부트 화면
- 내 화면으로: `application/boot_splash/scene` → 앱 씬이 기본 화면을 덮어씀
- 앱 씬이 받는 것: 지금 읽는 항목 (`_boot_progress(fraction, step, name)`), 게임 진입 (`_boot_finished()`)
- 창: `display/window/size/remember`, `display/window/size/follow_content_aspect`
- 0.3.4 = 회수 (편집기 종료 시 충돌), 기능은 0.3.5 에 포함
- 설치 명령 = OS 와 아키텍처용 파일이 있는 가장 최신 릴리스 (빌드 중인 플랫폼은 이전 릴리스 유지)- 가이드: [patches/boot-startup-guide.md](patches/boot-startup-guide.md), 설계: [부트 씬](patches/boot-scene.md), [창 기억](patches/window-geometry.md)

### 🔧 0.3.3 — 수정: 정적 웹 템플릿이 `Module.FS`·`Module.GL` 내보냄

- 0.3.2 정적 템플릿: `Module.FS` 없음 → 지연 마운트 로더 부팅 실패 (`Cannot read properties of undefined (reading 'cwd')`)
- 정적 빌드 `EXPORTED_RUNTIME_METHODS` 에 `FS`, `GL` 추가 (dlink 는 `MAIN_MODULE` 로 이미 내보냄)

### 🗄️ 0.3.2 — SQLite 를 웹 템플릿에 내장 (dlink 사이드 모듈 없이)

| rpg2d 웹 (멀티스레드) | 0.3.1 dlink | **0.3.2 정적** |
|---|---|---|
| 엔진 wasm 파일 | `index.wasm` + `index.side.wasm` 42 MB + `libgdsqlite` | **`index.wasm` 하나** |
| `variant/extensions_support` | 켬 | **끔** |

- 새 모듈 `enhanced/modules/sqlite` = [godot-sqlite](https://github.com/2shady4u/godot-sqlite) 엔진 내장, `SQLite` 클래스·API 동일
- 기본 끔, 웹 정적 템플릿만 `module_sqlite_enabled=yes` 로 빌드
- dlink 템플릿·편집기 그대로 (godot-sqlite GDExtension 사용)
- 이유: iOS Safari 가 dlink 사이드 모듈 로딩에서 부팅 멈춤
- 0.3.3 이상 사용 (0.3.2 정적판 `Module.FS` 누락)
- 설계: [patches/sqlite-module.md](patches/sqlite-module.md)

### 🔧 0.3.1 — 수정: 웹 GDScript 사전 빌드 시작 오류 (64비트에서 만든 바이트코드를 wasm32 가 읽음)

| 웹 사전 빌드 (`script_export_mode=3`) | 0.3.0 | **0.3.1** |
|---|---|---|
| 시작 | 오류로 멈춤 | **✔** |

- 오류: `Index p_op = 156 is out of bounds (Variant::OP_MAX = 25)`, `RuntimeError: operation does not support unaligned accesses`
- 원인: `OPCODE_OPERATOR` 캐시 칸 = 포인터 크기 (64비트 편집기 2칸, wasm32 1칸) → 명령 길이 어긋남
- 수정: 캐시 칸 전 플랫폼 2칸 고정 (`GDScriptFunction::OPERATOR_CACHE_SLOTS`), 사전 빌드 포맷 2 (옛 사전 빌드는 토큰으로 대체)

### 🚀 0.3.0 — GDScript 사전 빌드 전 릴리스 탑재, 웹 전부 Emscripten 7.0.0 (C# 포함)

| 0.3.0 릴리스 | 내용 | 상태 |
|---|---|---|
| `editor-4.7.2-0.3.0` | 편집기 6종 + export_templates.tpz | ✔ 러너 5종 검증 |
| `web-template-4.7.2-0.3.0` | 스레드·스레드 없음 × 정적·dlink | ✔ Emscripten 7.0.0 |
| `dotnet-web-4.7.2-0.3.0` | C# 키트 Linux·macOS·Windows | ✔ Emscripten 7.0.0 |

**GDScript 사전 빌드 전 릴리스 탑재** (`script_export_mode=3`)
- 같은 릴리스 편집기·템플릿 → 사전 빌드 바이트코드 적용, 파싱·분석·컴파일 생략
- 템플릿 폴더 `4.7.2.stable.enhanced-0.3.0` 으로 편집기·템플릿 짝 고정

**C# 웹 Emscripten 7.0.0**

| C# 웹 템플릿 링크 | 6.0.2 고정 | **0.3.0 (7.0.0)** |
|---|---|---|
| release·debug × 스레드·스레드 없음 | 구 툴체인 필요 | **✔ 4종 모두 링크** |

- 오류: `undefined symbol: _Unwind_CallPersonality` (`libmono-wasm-eh-wasm.a`)
- 원인: .NET 11 런타임 팩 = Emscripten 6 컴파일, LLVM 23 이 이름을 `__gxx_wasm_personality_v0` 로 바꿈
- 수정: 옛 이름 → 새 함수로 넘김 ([gd_mono_wasm_unwind.cpp](modules/mono/mono_gd/gd_mono_wasm_unwind.cpp))

**정리**
- 결함 릴리스 폐기: `web-template-4.7.2-0.1.9`, `0.2.0` (멀티스레드 + dlink 시작 오류)

### 🔧 0.2.1 — 수정: Emscripten 7.0.0(최신) 지원, 웹 멀티스레드 + GDExtension 다시 동작

- 새 기능 아님: 공식 Godot 도 웹 멀티스레드 + GDExtension 지원
- 최신 Emscripten 7.0.0 지원, 웹 멀티스레드 포함
- 해소: 0.2.0 멀티스레드 + dlink 템플릿 시작 오류

| 웹 템플릿 | 0.2.0 (Emscripten 6.0.2) | **0.2.1 (7.0.0)** |
|---|---|---|
| 멀티스레드 + dlink (GDExtension) | ✘ 시작 즉시 오류 | **✔ 부팅** |
| 실제 게임 (SQLite GDExtension, 멀티스레드) | ✘ 49% 멈춤 | **✔ 10초 부팅, 오류 0** |

- 웹 템플릿 Emscripten 6.0.2 → **7.0.0**, 버전은 `misc/scripts/emscripten-version`
- 오류: `setting 'sig'`, GL `LinkError`
- 원인: 6.0.2 가 GL 별칭을 인스턴스 전에 wasm export 로 묶음
- GDExtension 웹 빌드: 7.0.0 으로 재빌드 필요 (6.0.2 모듈 → `resolved is not a function`)
- 서버: 멀티스레드 = COOP·COEP 헤더 필요 (SharedArrayBuffer)

### ⚡ 0.2.0 — GDScript 사전 빌드, 내보내기 템플릿을 릴리스에 고정

**GDScript 사전 빌드** (`script_export_mode=3`)
- 내보낼 때 컴파일된 클래스·바이트코드 저장, 실행 시 파싱·분석·컴파일 건너뜀
- 버전 불일치·미지원 내용 → 바이너리 토큰(모드 2)으로 대체
- 넘을 기준선 (스크립트 400개, 모드 2): 분석 142 ms, 컴파일 40 ms, 파싱 23 ms
- 검사: 에이전트 검사 `gdscript-prebuild` — 기능 스크립트를 모드 2·3 으로 실행해 출력 비교
- 설계: [patches/gdscript-prebuild.md](patches/gdscript-prebuild.md)

**내보내기 템플릿 고정**
- 템플릿 폴더: `4.7.2.stable` → **`4.7.2.stable.enhanced-0.2.0`**
- 편집기는 자기 릴리스 템플릿으로만 내보냄; 공식 Godot·다른 릴리스 템플릿 안 씀
- 적용: 내보내기 템플릿 찾기, 템플릿 관리자, C# 내보내기
- 설치: 릴리스 템플릿 → `export_templates/4.8.stable.enhanced-<버전>/`

### ✂️ 0.1.9 — C# iOS: GodotSharp 트리밍 동작, 바이너리 −63% (선택)

| `ios-arm64` NativeAOT, 표본 C# 프로젝트 | 기본 | **`GodotTrimGodotSharp=true`** |
|---|---|---|
| `Game.dylib` | 18.6 MB | **6.8 MB (−63%)** |
| 시뮬레이터 앱 (Debug) | 139.9 MB | **111.6 MB** |
| 시뮬레이터 실행 | ✔ `trim ok 3` | ✔ `trim ok 3` |

- 0.1.7 트리밍 빌드는 실행 시 실패: `instance_create(): native_name == StringName()`
- 원인: Godot 가 리플렉션으로 읽는 `NativeName` 을 NativeAOT 가 지움
- 수정: 보존 목록 [`GodotSharp.TrimRoots.xml`](modules/mono/editor/Godot.NET.Sdk/Godot.NET.Sdk/Sdk/GodotSharp.TrimRoots.xml), 그 필드만 남김
- 켜기: `.csproj` 에 `<GodotTrimGodotSharp>true</GodotTrimGodotSharp>`
- 선택 옵션: 표본 프로젝트 하나로만 검증

### 🍎 0.1.8 — C# iOS 다시 동작 (.NET 11), 시뮬레이터 실행 검증

| iOS 시뮬레이터 (iOS 27.2), 표본 C# 프로젝트 | 전 | **0.1.8** |
|---|---|---|
| 내보내기 | "project assembly not found" | **정상** |
| 앱 시작 | `.NET: Failed to load hostfxr` | **C# `_Ready` 실행, `[Export]` 배열 정상** |

- 원인: .NET 11 NativeAOT 가 `libGame.dylib` 로 만듦, Godot 는 `Game.dylib` 를 찾음
- 수정: 내보내기 플러그인이 publish 뒤 `lib` 접두 제거·install name 맞춤
- 검사: [`ios-sim-csharp.sh`](misc/scripts/agent_tests/ios-sim-csharp.sh) — 내보내기 → `xcodebuild` → `simctl` 실행 → 로그 `trim ok 3`
- 미검증: 실기기

### 🧩 0.1.6 — GDExtension 웹 빌드도 미리 압축 (side module −76%)

| dlink 웹 내보내기 (`extensions_support`) | 전 | **0.1.6** | |
|---|---|---|---|
| `.side.wasm` (엔진 side module) | 42.8 MB | **10.1 MB** | **−76%** |
| `.wasm` (main module) | 1.3 MB | **0.5 MB** | **−58%** |

- `.side.wasm` 을 Godot 프리로더가 받음 → gzip 해제·진행률 반영
- Emscripten 에 blob URL 로 넘김, 서버 설정 불필요
- 검증: headless Chrome, 정적·dlink 내보내기 모두 오류 0, 힙 38.4 MB
- 검사: [`web-memory.sh`](misc/scripts/agent_tests/web-memory.sh), dlink 템플릿 있으면 두 변형 모두

### 📱 0.1.5 — C# Android: 관리 코드 −83%, 기본 트리밍

| `android-arm64` publish (표본 C# 프로젝트) | 전 | **0.1.5** | |
|---|---|---|---|
| 관리 `.dll` 합계 | 29.8 MB | **5.0 MB** | **−83%** |
| `GodotSharp.dll` | 5.9 MB | **2.8 MB** | **−52%** |
| publish 폴더 (네이티브 런타임 포함) | 100.1 MB | **74.9 MB** | **−25%** |

- 웹·Android `PublishTrimmed` 기본 켬, 게임 어셈블리는 통째 유지
- 규칙 한 곳 `Sdk.targets`, 두 플랫폼 공용. iOS 그대로 (NativeAOT)
- 끄기: `<PublishTrimmed>false</PublishTrimmed>`, 더 남기기: `TrimmerRootAssembly`
- 실측: Linux 에이전트, .NET 11, 검사 [`dotnet-trim.sh`](misc/scripts/agent_tests/dotnet-trim.sh), 2026-11-17
- 미검증: Android 기기 실행

### 🇯🇵 0.1.4 — Linux 일본어 입력(Mozc) 검증, 자동 검사

| 세션 | 전환 | 결과 |
|---|---|---|
| X11 + fcitx5 | 트레이 / `fcitx5-remote` | `にほんご` ✔ |
| X11 + fcitx5 | `Ctrl+Space` | `にほんご` ✔ |
| Wayland (sway) + fcitx5 | 트레이 / `fcitx5-remote` | `にほんご` ✔, 조합 중 글자 표시 |
| Wayland (sway) + fcitx5 | `Ctrl+Space` | `にほんご` ✔, 조합 중 글자 표시 |

- 엔진 수정 없음: X11(XIM)·Wayland(`text-input-v3`) 정상
- `Ctrl+Space` 가로채기 없음 → fcitx5 로 전달
- Mozc 첫 사용 직후 첫 키 라틴 샘 → Mozc 기동 지연, Xlib 단독 앱도 같음
- 미검증: KDE KWin (headless KWin 키 주입 불가)
- 설정 팁·방법·원 결과: [patches/linux-ime-japanese.md](patches/linux-ime-japanese.md)

### 🗜️ 0.1.3 — 웹 다운로드 최대 −75%, 서버 설정 없음

| 웹 다운로드 | 전 | **미리 압축** | |
|---|---|---|---|
| 엔진 `.wasm`, GDScript 템플릿 | 36.4 MB | **9.3 MB** | **−75%** |
| 엔진 `.wasm`, C# 템플릿 | 39.3 MB | **10.4 MB** | **−73%** |
| 게임 `.pck` (rpg2d) | 36.5 MB | **22.9 MB** | **−38%** |
| **rpg2d 합계** (wasm + pck) | 72.9 MB | **32.2 MB** | **−56%** |

- 웹 프리셋 옵션 **`compression/precompress`** (기본 꺼짐) → `.pck`·`.wasm` gzip 압축
- 로더가 gzip 서명 보고 브라우저 `DecompressionStream` 으로 풂. itch.io 등 서버 설정 불필요
- 파일명 유지 → 호스트가 또 gzip 해도 이중 해제 없음
- 실측: 기존 내보내기에 gzip -6, 2026-11-17
- 검증: 미리 압축한 내보내기(디스크 wasm 9.7 MB) headless Chrome 부팅, 오류 0, 힙 변화 없음(38.4 MB)
- dlink `.side.wasm`: 0.1.6 부터 포함. 아직 안 됨: C# 런타임 파일

### 🚀 0.1.1 — C#이 웹에서 돌아가고, 가볍다

> 공식 Godot 4는 C#을 웹으로 **못 내보냅니다.** godot-enhanced는 내보내고, 확 줄였습니다.

| C# 웹 빌드 (실제 게임, .NET 11) | 이전 | **0.1.1** | |
|---|---|---|---|
| 다운로드 (`.pck`) | 64.0 MB | **10.7 MB** | **−83%** |
| 부팅 후 WASM 힙 | 160.1 MB | **95.8 MB** | **−40%** |
| 빈 C# 프로젝트 WASM 힙 | 154.1 MB | **79.8 MB** | **−48%** |
| 부하 중 .NET 관리 힙 | 4.3 MB | **1.3 MB** | **−70%** |
| 브라우저 오류 | 0 | **0** | 저장·불러오기 확인 |

- **pck 다이어트**: 런타임에 안 쓰는 `.a`·ICU 데이터·빌드 메타데이터 제외 → 64 → 30 MB
- **어셈블리 무복사 로드**: `need_copy=false`. 줄지 않는 WASM 힙에 남던 복사 최고치 제거 → 160 → 115 MB
- **IL 트리밍**: 안 쓰는 프레임워크 코드 제거, 게임·`GodotSharp`는 보존 → 30 → 10.7 MB
- **웹용 GC**: SGen nursery 1 MB → 작은 GC가 짧아져 프레임 끊김 감소. `MONO_GC_PARAMS`로 변경 가능
- **.NET 11** 런타임 팩, Emscripten 6.0.2

0.1.1에 함께: Windows 한글 IME 수정.

### 🔍 GDScript 웹: Godot 컴파일러의 메모리 누수를 찾아 막음

- 추적: rpg2d 웹 부팅 → WASM 힙이 계속 커지고 내려오지 않음
- 발견: 서로 참조하는 스크립트의 파서가 서로를 붙잡음 → 구문 트리가 해제되지 않음
- 발견: 스크립트 하나 컴파일 = 의존 사슬 전체 컴파일 → 구문 트리가 한꺼번에 메모리에 올라감
- 해결: 의존 스크립트 컴파일 전에 자기 파서 해제, 가장 바깥 reload 끝나면 파서 캐시 정리
- 결과: 컴파일 직후 구문 트리 해제, 부팅 최고치 감소. 스크립트 동작은 그대로
- C#만이 아니라 모든 GDScript 프로젝트에 적용. 힙이 줄지 않는 웹에서 효과 최대

| rpg2d 부팅 정적 메모리 (`autoload_first`) | 이전 | **이후** | |
|---|---|---|---|
| 데스크톱 실행 로그, 2026-11-13 | 145.8 – 165.5 MB (16회) | **67.4 – 68.0 MB** (13회) | **약 −56%** |

- 패치 에디터(릴리스 `88690556f4`) 첫 실행(10:07)부터 하락

### 🧩 0.1.2 — C# 웹에서 GDExtension, C# 웹 크래시 3종 수정

> 이제 C# 웹 게임도 GDExtension(예: SQLite)을 쓸 수 있습니다. .NET 런타임이 PIC가 아니라 dlink로는 불가능했습니다.

| C# 웹 크래시 (모든 C# 웹 게임) | 수정 |
|---|---|
| `Variant.As*()`, `Call()` → `aot-runtime-wasm.c:188` | 엔진 호출 서명 전부를 인터프리터 표에 |
| `await ToSignal` → `function signature mismatch` | `Error` 반환을 C#과 같은 64비트로 |
| 단일 스레드 내보내기가 멀티스레드 런타임 선택 | 스레드 선택을 앞 단계(`Browser.props`)에서 |

| 웹 SQLite (rpg2d DB, 8만 행, Chrome) | 처리 후 힙 | DB 읽기 | 다운로드 |
|---|---|---|---|
| GDScript + GDExtension (dlink) | 198.8 MB | 386 ms | 77.7 MB |
| **GDScript + 정적 링크** | 198.8 MB | **292 ms (−24%)** | **67.8 MB (−9.8)** |
| **C# + 정적 링크** (신규) | 238.5 MB | **290 ms** | 77.8 MB |
| C# + `Microsoft.Data.Sqlite` | 194.3 MB | 2,228 ms | 77.7 MB |

| 클래스 200개, 같은 테스트 (Chrome) | GDScript | C# |
|---|---|---|
| WASM 힙 | 38.4 MB | 55.4 MB (+17, .NET 런타임) |
| 정수 연산 | 69.6 ms | **23.2 ms (3배)** |
| 객체 / 컬렉션 | 109.3 / 57.3 ms | 90.6 / 45.6 ms |

- `static_gdextensions=sqlite`: GDExtension 소스 수정 없이 웹 템플릿에 정적 링크
- 미리 빌드한 `.a`(release/debug × threads/nothreads)는 릴리스 `static-gdext-emsdk6.0.2`, 이름만으로 받음
- `mono_wasm_native_packages=Id/Version`: NuGet 네이티브 라이브러리(예: `e_sqlite3`)를 C# 템플릿에
- C# 웹 템플릿: threads·**nothreads** 둘 다 (nothreads는 COOP / COEP 불필요)
- 빌드 캐시 공유: Mac이 Linux 빌드 결과 1,932개 재사용, 14개만 컴파일, 1분 18초
- 원격 빌드 에이전트(Linux, macOS): 빌드 → 검사(웹 메모리, Safari WebKit) → 릴리스, SSH 없음
- 전체 수치·조건: [BENCHMARKS.md](BENCHMARKS.md)

- 측정: Windows, headless Chrome, debug·release 템플릿 동일 결과. 참고값: 공식 Godot 빈 GDScript 웹 = WASM 힙 55.4 MB
- 버전: `<Godot>-<enhanced>` → `4.8.0-<enhanced>`. 기준 파일 [`ENHANCED_VERSION`](ENHANCED_VERSION). 엔진 빌드 이름 `enhanced-0.2.0`

| 패치 | 플랫폼 | 해결하는 문제 |
|---|---|---|
| [Windows 한글 IME 패치](patches/windows-ime-queued-key.md) | Windows 편집기·게임 | 한글 음절을 확정한 뒤 다음 글자를 입력하면 커서가 앞으로 가지 않는 문제 |
| [GDScript 파서 해제 패치](patches/gdscript-parser-release.md) | 전체 (웹/WASM에서 효과 큼) | 서로 참조하는 스크립트의 구문 트리가 컴파일 뒤에도 남아 부팅 때 메모리 최고치가 높아지는 문제 |
| [C#(.NET) 웹 내보내기 패치](patches/dotnet-web-export.md) | 웹 + C# 편집기 | C# 프로젝트를 웹으로 내보냅니다(WebAssembly 위의 Mono). 실험적 기능이며 업스트림 PR #106125와 ComplexRobot의 재적용본을 가져왔습니다 |
| [gdx 명령줄](patches/gdx-cli.md) | 데스크톱 디버그 빌드 | 켜진 게임을 명령줄에서 보고 누르고 읽음 ([쓰는 법](misc/gdx/skills/play-godot-game/SKILL.md)). 설치하면 Claude, Codex 에 스킬로 바로 보임 |

### 브랜치

- `main`은 Godot `4.8-stable`에 Enhanced 변경을 적용한 브랜치입니다.
- 버전 브랜치(예: `4.7`)는 이전 버전을 계속 고쳐야 할 때만 `main`에서 따로 만듭니다.
- 업스트림 Godot은 `https://github.com/godotengine/godot.git`을 원격으로 추가해서 받습니다.
- 업스트림 태그(`4.7.2-stable` 등)도 그대로 있습니다.

### 사용법

이 브랜치를 바로 빌드하면 됩니다.

```sh
git clone --branch main --depth 1 https://github.com/joygram/godot-enhanced.git
cd godot-enhanced
# Windows 편집기 (MSVC)
python -m SCons platform=windows target=editor arch=x86_64
# 웹 내보내기 템플릿 (Emscripten)
scons platform=web target=template_release module_sqlite_enabled=yes
```

아래 패치 파일은 구버전 4.7.2 전용입니다. 4.8은 이 저장소의 소스로 빌드합니다. 세 패치를 모두 적용해도 되고, 필요한 것만 골라 적용해도 됩니다. 적용 순서는 상관없습니다(`4.7.2-stable`에서 `git apply`로 모든 조합을 확인했습니다).

```sh
# 모두
git apply patches/godot-4.7.2-windows-ime-queued-key.patch patches/godot-4.7.2-gdscript-parser-release.patch patches/godot-4.7.2-dotnet-web-export.patch
# 하나만
git apply patches/godot-4.7.2-windows-ime-queued-key.patch
```

### 미리 빌드된 웹 템플릿

- `npm run release -- web`이 이 브랜치로 웹 내보내기 템플릿을 빌드해 [Releases](https://github.com/joygram/godot-enhanced/releases)에 올립니다.
- zip 4종: 스레드·스레드 없음 × 정적·dlink (`godot.web.template_release.wasm32[.nothreads][.dlink].zip`)
- dlink = GDExtension 사용, 스레드 = 서버 COOP·COEP 헤더 필요
- 웹 내보내기 프리셋의 Custom Template → Release에 zip 파일을 지정하면 됩니다.
- Emscripten 7.0.0 (`misc/scripts/emscripten-version`), GDScript·C# 공통. dlink 면 GDExtension 웹 빌드도 같은 버전
- 위 템플릿은 GDScript용입니다. C# 웹 프로젝트는 아래의 별도 `.mono` 템플릿이 필요합니다.
- dlink 없이 GDExtension: 템플릿을 `static_gdextensions=<이름>`으로 빌드 (목록: [misc/static_gdextensions.json](misc/static_gdextensions.json))

### C#(.NET) 웹 내보내기

- **.NET 11**(`net11.0`) 대상입니다. 게임 프로젝트도 템플릿과 같은 버전이어야 합니다. .NET 9는 2026-11-10에 지원이 끝났습니다.
- `module_mono_enabled=yes`로 이 브랜치에서 빌드한 C# 편집기와 `.mono` 웹 템플릿이 필요합니다. 방법은 [patches/dotnet-web-export.md](patches/dotnet-web-export.md)에 있습니다.
- 결과물은 `npm run release -- csharp`으로 [Releases](https://github.com/joygram/godot-enhanced/releases)에 올립니다.
- GDExtension은 정적 링크(`static_gdextensions=<이름>`)로만 쓸 수 있습니다. dlink는 불가능합니다.
- 스레드는 내보내기 프리셋의 Thread Support를 따릅니다. 스레드 템플릿은 호스팅에 COOP / COEP 헤더가 필요합니다.
- C++만 바뀌는 것이 아닙니다. C#, MSBuild, SCons 파일도 바뀌어서 빌드에 .NET 11 SDK와 `wasm-tools` 워크로드가 필요하고, 편집기와 함께 `GodotSharp` 어셈블리·NuGet 패키지가 배포됩니다.

### 새 Godot 버전으로 옮기기

공식 저장소를 `upstream`으로 등록하고 `NEXT_GODOT_TAG`에 다음 공식 안정판 태그를 지정합니다. 아래 명령으로 현재 기반 버전 이후의 변경을 비교하고 충돌을 먼저 확인합니다.

```sh
git fetch upstream --tags
git merge-tree --write-tree --merge-base=4.8-stable "${NEXT_GODOT_TAG:?Set NEXT_GODOT_TAG first}" HEAD
```

### 상태

- 공식 Godot 빌드가 아니며, 아직 업스트림에 제출하지 않았습니다.
- 이전 버전의 성능 측정값은 4.8에서 다시 확인합니다.
- 라이선스는 Godot과 같은 MIT입니다.
- C# 웹 내보내기 출처: Raul Santos([godotengine/godot#106125](https://github.com/godotengine/godot/pull/106125)), ComplexRobot, Dom Finn.

**검색어:**
- 고도 C# 웹 내보내기, 고도 4 C# 웹 빌드 안됨, 고도 엔진 C# HTML5, Godot .NET 웹 빌드
- 유니티에서 고도로 이전, 유니티 대안 웹게임
- 고도 메모리 최적화, 고도 성능 최적화, 고도 메모리 성능 최적화
- 고도 웹 빌드 메모리, Godot WASM 메모리 부족, 고도 웹게임 용량 줄이기
- 고도 SQLite 웹, GDExtension 웹 빌드, 고도 웹게임 광고 애드센스, 고도 사파리 아이폰 웹
- 고도 웹 멀티스레드 오류 해결, 고도 웹 시작 오류, 고도 웹 스레드 dlink 오류
- 고도 Emscripten 7, 고도 Emscripten 7.0.0 웹 템플릿, GDExtension Emscripten 7 재빌드
- 고도 GDScript 사전 빌드, 고도 스크립트 미리 컴파일, GDScript 바이트코드 내보내기
- 고도 C# 웹 Emscripten 7, 고도 C# 웹 링크 오류 _Unwind_CallPersonality
- 고도 ARM64, 애플 실리콘 고도
- 고도 엔진 한글 입력, Godot 한글 IME, 한글 입력 시 커서 안 움직임, 한글 씹힘, LineEdit·TextEdit 한글

---

> 본 작업은 AI와 함께함 · This work was made with AI assistance.
