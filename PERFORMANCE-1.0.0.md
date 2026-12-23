# Enhanced 1.0.0 performance checks

Compare Godot 4.7.2 / Enhanced 0.3.10 against Godot 4.8 / Enhanced 1.0.0. Both the upstream engine and Enhanced changed. These measurements cannot attribute a difference to GDX alone.

## RPG2D startup

Use the same game snapshot, runtime tables and asset index. Import the project separately with each editor. Export with its matching threaded static SQLite template. Alternate the two versions for three runs each and compare medians. A negative time or size change means a reduction.

| Metric | 0.3.10 | 1.0.0 | Change |
| --- | ---: | ---: | ---: |
| Web navigation to boot settle (s) | 7.230 | 6.893 | -4.7% |
| Windows editor launch to boot settle (s) | 22.284 | 19.652 | -11.8% |
| Windows rendered frames per second | 31.999 | 32.001 | +0.0% |

| Web artifact | 0.3.10 bytes | 1.0.0 bytes |
| --- | ---: | ---: |
| Raw WASM | 39,206,511 | 32,383,757 |
| Brotli WASM chunk | 8,224,294 | 7,967,746 |
| Raw PCK | 143,024,060 | 143,308,812 |

- Web — headless Chrome 159, SwiftShader, localhost, fresh profile per run. Measure navigation to the first `[boot] settle` log with boot tracing enabled. Browser animation callbacks averaged about 32/s on both builds.
- Windows — Core i7-13700K, RTX 4080, Vulkan, 412×915. Start the game through a deferred SceneTree launcher. Direct scene launches can hit JSON preload errors on both versions. Sample drawn frames over five seconds after a six-second delay.
- The comparison covers editor-run game startup and a local web package. Network latency, standalone desktop exports and sustained combat under GPU load require separate measurements.
- Small sample sizes and different cache states limit precision. Both imports reported missing legacy FBX textures.

### Startup samples in milliseconds

| Target | 0.3.10 | 1.0.0 |
| --- | --- | --- |
| Chrome | 7230, 6351, 7297 | 7093, 6893, 6809 |
| Windows | 21347, 22284, 22517 | 22893, 19446, 19652 |

## Desktop GDScript

Run [desktop_perf.py](misc/scripts/desktop_perf.py) with a scratch directory and the two editor executables. The headless test updates 4,096 positions for 500 steps and checks a sample position. Discard one warm-up per version, then compare three alternating samples on each host. Compare versions within each row.

| Median update time (ms) | 0.3.10 | 1.0.0 | Change |
| --- | ---: | ---: | ---: |
| Windows x64 | 57.390 | 56.544 | -1.5% |
| Linux x64 | 59.345 | 60.847 | +2.5% |
| macOS ARM64 | 61.058 | 49.328 | -19.2% |
