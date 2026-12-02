# Guide: boot screen and window memory (0.3.6)

- Design: [boot-scene.md](boot-scene.md), [window-geometry.md](window-geometry.md)

## What you get

- A live first screen while autoloads and the main scene load (no frozen splash)
- Engine default screen, or your own scene in its place
- Window opens at its last size and position, already in the game's aspect
- Project icon on the window from the first splash frame

## Settings at a glance

| Setting | Default | Effect |
|---|---|---|
| `application/boot_splash/show_progress` | `false` | Engine default boot screen |
| `application/boot_splash/scene` | empty | Your scene, overrides the default |
| `display/window/size/remember` | `false` | Engine keeps window size, position, mode |
| `display/window/size/follow_content_aspect` | `false` | Window takes the kept content aspect |

## 1. Engine default boot screen

- Boot splash image with the same placement, a progress bar, the item being loaded
- Text inside the bar: `Loading autoload: <name>`, `Loading scene: <name>`
- Uses `boot_splash/image`, `bg_color`, `stretch_mode`, `use_filter`
- Freed by the engine once the main scene is in the tree

```ini
[application]
boot_splash/image="res://boot/splash.png"
boot_splash/show_progress=true
```

## 2. Override with your own scene

- Set `boot_splash/scene`: the engine shows it instead of the default screen
- Small scene: background, art, progress bar
- No autoloads, no heavy script dependencies
- Keep `boot_splash/image`: shown for the first frames, before the scene tree runs
- Same art and placement in image and scene → hand-over not visible

```ini
[application]
boot_splash/image="res://boot/splash.png"
boot_splash/scene="res://boot/boot_scene.tscn"
```

## 3. Progress and hand-over in your scene

- Optional methods on the boot scene's root node
- `step` = `"autoload"` or `"main_scene"`, `what` = autoload name or scene name
- One-argument form `_boot_progress(fraction)` also works
- With `_boot_finished`: node stays above the main scene until it frees itself
- Without `_boot_finished`: the engine frees the node

```gdscript
extends Control

func _boot_progress(fraction: float, step: String, what: String) -> void:
	$Gauge.value = fraction * 100.0
	$Gauge/Step.text = "Loading %s: %s" % [step, what]

# Main scene is in the tree. Free this node when your own loading screen is up.
func _boot_finished() -> void:
	queue_free()
```

## 4. How progress is measured

- `fraction` = resources loaded so far / count of the previous run
- Count kept in `user://boot_scene.cfg`
- First run: no count yet → eases toward 95%
- Stays below 100% until the main scene is in the tree

## 5. Window memory and aspect

- `remember`: size, position, mode → `user://window_geometry.cfg`, used at window creation
- `follow_content_aspect`: with `content_scale_aspect = keep`, window takes that aspect (no bars)
- Saved window larger than the screen → scaled down, shape kept
- Remove your own boot-time window restore script: it would move the window again

```ini
[display]
window/size/remember=true
window/size/follow_content_aspect=true
```

- Pause both for a temporary window size:

```gdscript
ProjectSettings.set_setting("display/window/size/remember", false)
ProjectSettings.set_setting("display/window/size/follow_content_aspect", false)
```

## Limits

- Boot screen skipped: editor, headless driver
- `--script` runs: loading stays on the main thread; the splash shows a progress bar (no text) and the window stays responsive
- Window memory is not used or changed by `--script` runs or runs with window options on the command line
- Scene autoloads (`.tscn`) still load on the main thread
- Web builds without threads: screen updates between items, not during one
- Window memory: desktop windowed game only (not editor, embedded game, mobile, web)
- Engine without these settings ignores them → project starts the old way
