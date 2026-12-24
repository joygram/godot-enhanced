---
name: play-godot-game
description: Run a Godot game, take pictures, press buttons and read values from the command line
---

# gdx

- Needs a godot-enhanced editor build and Node 18 or later
- Run inside the project folder, or add `--project DIR`
- `gdx --help` = all commands

## Inspect a running session

Use `gdx list` and reuse the requested live session with `gdx dashboard --session NAME`. Keep its private local URL out of logs and shared reports. Check for automatically registered desktop games (F5/F6 or direct launch) before starting another game. Ctrl+Shift+F12 opens the inspector in the running game on demand. Enable the board-wide 게임 강조 switch (off by default) to highlight a selected Control, or hover it in the game and press Ctrl+Shift+F11. Ctrl+Shift+click selects a control in a desktop game. Save a baseline before changing live sizing, margins, alignment or font overrides. Revert unsaved edits per instance. Review the exact .tscn path and shared-instance impact before saving. Runtime-created nodes are preview-only. Refresh the tree to compare geometry, theme and properties by path. Verify the instance and scene before making changes. Normal runs use real saves. Use a dedicated isolated run for state-changing tests or older builds. Check `gdx offers` for layout and safe preview states. A dashboard handoff includes request.md, screen.png and context.json. Verify the current PID and node path before editing, then recapture and audit the result. Never send a screenshot to another agent without explicit user authorization.

## Work order

1. `gdx run --size 412x915` = start, returns when a scene is open
2. `gdx shot` = picture file, look at it
3. `gdx tree --controls --visible` = names, texts and rects on the screen
4. `gdx tap text:Start` = real mouse press
5. `gdx wait text:Inventory` = wait for the result, never sleep
6. `gdx events` = errors with script stack, pass the last number as `--since`
7. `gdx stop`

## Targets

- `id:NAME` (node meta `gdx_id`), then `path:root/Main/Button`, then `text:TEXT --class Button`
- More than one match = failure with the list of candidates
- Tap fails = control hidden, disabled, off screen or covered
- Fix the cause of a failed tap, do not press by coordinates
- Coordinates = pixels of the picture

## What the game offers

- `gdx offers` = states, probes, commands and events with their arguments
- `gdx state bag.fill cid=53100 count=5` = set up a situation
- `gdx probe bag.count cid=53100` = read a value

## Rules

- Own user folder per session, empty at start, `--keep-user` keeps it
- Two sessions at once = `--session NAME`
- Exit codes: 0 ok, 1 failed, 2 usage, 3 no session, 4 timeout


### Chat and headless UI review

For a layout request in Paseo, Claude Code, VS Code or a cloud shell, check the project's documented UI review script first. If present, prefer its isolated fixture and language pairs. Otherwise use `gdx offers` and `gdx ui review --out .godot/review --json` for a live session offering ui.layout. Use only explicitly registered ui.preview.* actions in an isolated preview session. Report locale, measured and available dimensions, affected scene or runtime path, and reproduction steps. Distinguish rule violations from ordinary text changes. When only a prior review.json or review.md is available, label it as recorded evidence. Never report visual approval based solely on metrics. Do not send reports, screenshots or prompts to another chat unless requested.
