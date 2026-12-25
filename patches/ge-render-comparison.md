# GE 1.6 desktop rendering comparison

[Raw frames](ge-render-matrix.csv) · [Root viewport pixel test](ge-render.csv) · [Binding audit](dotnet-binding-audit.md)

GE 1.5.0 and 1.6 development builds ran the same generated scenes at 640 × 360 on an RTX 4080 in a Windows desktop session. Each driver, language and version used a separate process per VSync mode for the base, shader and effect group, then another for lights and particles. The scene order was fixed. Each case warmed up for 20 frames before 60 measured frames. Each language rotates the entire group once per frame. This tests native rendering with a small script workload. The data cannot rank the languages for CPU-heavy gameplay.

The display reported 32 Hz and no engine FPS cap. Both drivers reported the requested VSync mode. The timings below run from one ProcessFrame continuation to the next. The draw column spans FramePreDraw to FramePostDraw and can include presentation waits. The GPU column uses the viewport timing query, which may lag the current frame. It excludes parts of the display pipeline. Readback and printing occurred outside timed frames. The independent red/green probe checked eight successive root viewport images per driver plus callback pairing and disconnect.

## Frame phases in GE 1.6 C#

Each row pools 600 frames across ten scenes. Times in milliseconds. Column medians need not add up.

| Driver | VSync | Median | P95 | Before draw | Draw | After draw | Viewport CPU | Viewport GPU |
|---|---|---:|---:|---:|---:|---:|---:|---:|
| vulkan | 1 | 31.2515 | 32.4890 | 0.0400 | 31.1225 | 0.0830 | 0.1290 | 0.1360 |
| vulkan | 0 | 0.2100 | 0.3270 | 0.0130 | 0.1830 | 0.0130 | 0.0410 | 0.0170 |
| opengl3 | 1 | 16.6630 | 16.7090 | 0.0380 | 16.5470 | 0.0770 | 0.4225 | 0.0910 |
| opengl3 | 0 | 0.3520 | 0.5570 | 0.0130 | 0.3305 | 0.0130 | 0.2270 | 0.0410 |

Vulkan with synchronization tracked the reported refresh period. OpenGL followed a different cadence. Most of the change between modes appeared in the draw interval. These observations do not isolate a specific driver call or justify changing the engine default. A separate native trace is needed to attribute individual waits. Headless frame delays are a distinct measurement.

## Workloads

Each scene contains 135 polygons or 135 boxes under an orthographic camera. Base uses flat color or an unshaded material. Shader uses a time-varying sine pattern. FX adds 135 larger translucent additive shapes. Light uses a directional light in 2D or a directional light, shadow map and receiving wall in 3D. Particles adds a fixed-seed GPU emitter configured for 2,048 particles. Readback checks center color on each scene and cannot certify every visual effect.

Times are frame medians in ms. The final columns show GE 1.6 C# interval P95, median reported GPU time in ms and median draw calls. Small differences within a single run should be treated as noise until replicated.

### vulkan · VSync 0

| Scene | 1.5 GD | 1.5 C# | 1.6 GD | 1.6 C# | P95 | GPU | Calls |
|---|---:|---:|---:|---:|---:|---:|---:|
| 2d_base | 0.1540 | 0.1640 | 0.1550 | 0.1610 | 0.2900 | 0.0100 | 135 |
| 2d_shader | 0.1600 | 0.1560 | 0.1560 | 0.1575 | 0.2390 | 0.0100 | 135 |
| 2d_fx | 0.2125 | 0.2090 | 0.2080 | 0.2095 | 0.3630 | 0.0160 | 270 |
| 2d_light | 0.1565 | 0.1730 | 0.1560 | 0.1650 | 0.2700 | 0.0100 | 135 |
| 2d_particles | 0.1605 | 0.1600 | 0.2125 | 0.1845 | 0.3120 | 0.0130 | 136 |
| 3d_base | 0.2050 | 0.1920 | 0.1955 | 0.1970 | 0.3260 | 0.0190 | 1 |
| 3d_shader | 0.1915 | 0.1900 | 0.2145 | 0.2060 | 0.3170 | 0.0190 | 1 |
| 3d_fx | 0.2315 | 0.2400 | 0.2355 | 0.2275 | 0.3500 | 0.0255 | 2 |
| 3d_light | 0.2505 | 0.2485 | 0.2735 | 0.2445 | 0.3600 | 0.0620 | 4 |
| 3d_particles | 0.2235 | 0.2460 | 0.2190 | 0.2195 | 0.3190 | 0.0230 | 2 |

### vulkan · VSync 1

| Scene | 1.5 GD | 1.5 C# | 1.6 GD | 1.6 C# | P95 | GPU | Calls |
|---|---:|---:|---:|---:|---:|---:|---:|
| 2d_base | 31.2420 | 31.2160 | 31.1840 | 31.2270 | 31.6690 | 0.0100 | 135 |
| 2d_shader | 31.2415 | 31.2710 | 31.3350 | 31.3000 | 31.8620 | 0.0220 | 135 |
| 2d_fx | 31.1875 | 31.2385 | 31.2420 | 31.2425 | 31.9170 | 0.0620 | 270 |
| 2d_light | 31.2265 | 31.2170 | 31.2275 | 31.2445 | 31.9710 | 0.0100 | 135 |
| 2d_particles | 31.2945 | 31.2865 | 31.2770 | 31.2850 | 33.1780 | 0.0360 | 136 |
| 3d_base | 31.3120 | 31.2695 | 31.2205 | 31.2175 | 32.1200 | 0.1400 | 1 |
| 3d_shader | 31.1915 | 31.2135 | 31.1735 | 31.3050 | 32.9690 | 0.1410 | 1 |
| 3d_fx | 31.2355 | 31.2285 | 31.2670 | 31.2225 | 32.3260 | 0.2040 | 2 |
| 3d_light | 31.2840 | 31.2345 | 31.2380 | 31.2555 | 33.8230 | 0.5795 | 4 |
| 3d_particles | 31.1980 | 31.2565 | 31.2070 | 31.3280 | 32.4260 | 0.1755 | 2 |

### opengl3 · VSync 0

| Scene | 1.5 GD | 1.5 C# | 1.6 GD | 1.6 C# | P95 | GPU | Calls |
|---|---:|---:|---:|---:|---:|---:|---:|
| 2d_base | 0.3770 | 0.3630 | 0.3615 | 0.3520 | 0.4240 | 0.0390 | 135 |
| 2d_shader | 0.3830 | 0.3700 | 0.3540 | 0.3420 | 0.4180 | 0.0400 | 135 |
| 2d_fx | 0.5745 | 0.5520 | 0.5585 | 0.5500 | 0.6630 | 0.0440 | 270 |
| 2d_light | 0.3905 | 0.3840 | 0.3875 | 0.3815 | 0.5390 | 0.0400 | 135 |
| 2d_particles | 0.3745 | 0.3775 | 0.3740 | 0.3825 | 0.5440 | 0.0280 | 136 |
| 3d_base | 0.3250 | 0.2680 | 0.2705 | 0.2610 | 0.3240 | 0.0430 | 135 |
| 3d_shader | 0.2705 | 0.2815 | 0.2670 | 0.2605 | 0.3460 | 0.0430 | 135 |
| 3d_fx | 0.3300 | 0.3320 | 0.3515 | 0.3235 | 0.3470 | 0.0450 | 270 |
| 3d_light | 0.3680 | 0.3665 | 0.3765 | 0.3725 | 0.5150 | 0.0710 | 272 |
| 3d_particles | 0.2880 | 0.2845 | 0.3030 | 0.2870 | 0.4170 | 0.0300 | 136 |

### opengl3 · VSync 1

| Scene | 1.5 GD | 1.5 C# | 1.6 GD | 1.6 C# | P95 | GPU | Calls |
|---|---:|---:|---:|---:|---:|---:|---:|
| 2d_base | 16.6590 | 16.6620 | 16.6605 | 16.6605 | 16.7100 | 0.1260 | 135 |
| 2d_shader | 16.6600 | 16.6650 | 16.6675 | 16.6635 | 16.7030 | 0.0795 | 135 |
| 2d_fx | 16.6595 | 16.6665 | 16.6605 | 16.6680 | 16.7660 | 0.0735 | 270 |
| 2d_light | 16.6590 | 16.6685 | 16.6650 | 16.6620 | 16.7100 | 0.0630 | 135 |
| 2d_particles | 16.6580 | 16.6625 | 16.6595 | 16.6630 | 16.7090 | 0.0520 | 136 |
| 3d_base | 16.6615 | 16.6605 | 16.6625 | 16.6640 | 16.6970 | 0.0750 | 135 |
| 3d_shader | 16.6610 | 16.6575 | 16.6595 | 16.6630 | 16.7030 | 0.0680 | 135 |
| 3d_fx | 16.6610 | 16.6660 | 16.6585 | 16.6635 | 16.6990 | 0.1180 | 270 |
| 3d_light | 16.6610 | 16.6610 | 16.6565 | 16.6635 | 16.6940 | 0.3245 | 272 |
| 3d_particles | 16.6585 | 16.6650 | 16.6640 | 16.6610 | 16.7060 | 0.0980 | 136 |

## Reproduce

Run with GE console editors and their matching local NuGet feeds on an interactive desktop. The current editor needs the new signal API for the pixel probe. Both kits use the standard signal API for the comparison.

    python misc/scripts/check_ge_rendering.py CURRENT vulkan opengl3
    python misc/scripts/compare_ge_rendering.py PREVIOUS CURRENT --stages base shader fx --out base.csv
    python misc/scripts/compare_ge_rendering.py PREVIOUS CURRENT --stages light particles --out lights.csv

The CSV combines the last two outputs with one header. The development editor banner retains 996da4da7, the parent of the changes tested here.
