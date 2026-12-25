---
name: make-godot-ui
description: Migrate existing Godot scenes to GDX UI, audit themes and layouts, or create screens from HTML, pictures or prompts
---

# gdx ui

Use the project’s Godot Enhanced build and Node 22+. HTML design workflows also need Chrome or Edge.

## Runtime-built C# screens

For a working example, see the [YangVil tutorial](https://github.com/joygram/godot-enhanced/blob/main/doc/gdx-yangvil.md) and [project](https://github.com/joygram/yangvil-godot-csharp). In YangVil, use `npm run ui:lesson` for the exercise and `npm run ui:verify` for a clean measurement. These are project commands. In other games, discover the actual entry points and use their own save isolation and screen owners. Trace dynamic controls from the C# factory to the rendered tree, including popups. Compare the same state, viewport and language before and after edits. Use measured components for parts prompts and verify the original thresholds again.

## Inspect a running session

Use `gdx list` and reuse the requested live session with `gdx dashboard --session NAME`. Keep its private local URL out of logs and shared reports. Check for automatically registered desktop games (F5/F6 or direct launch) before starting another game. Ctrl+Shift+F12 opens the inspector in the running game on demand. Enable the board-wide 게임 강조 switch (off by default) to highlight a selected Control, or hover it in the game and press Ctrl+Shift+F11. Ctrl+Shift+click selects a control in a desktop game. Save a baseline before changing live sizing, margins, alignment or font overrides. Revert unsaved edits per instance. Review the exact .tscn path and shared-instance impact before saving. Runtime-created nodes are preview-only. Refresh the tree to compare geometry, theme and properties by path. Verify the instance and scene before making changes. Normal runs use real saves. Use a dedicated isolated run for state-changing tests or older builds. Check `gdx offers` for layout and safe preview states. A dashboard handoff includes request.md, screen.png and context.json. Verify the current PID and node path before editing, then recapture and audit the result. Never send a screenshot to another agent without explicit user authorization.

## Default theme structure for every UI task

Apply this structure automatically when creating, migrating or changing UI. Start by mapping the project's existing owners. For new work, establish missing responsibilities in the project's own theme and test files as needed. Reuse equivalents and keep unrelated screens untouched.

| Owner | What belongs there |
| --- | --- |
| Design tokens | Shared colors, font families and sizes, spacing and dimensions, including locale-specific values |
| Component roles | Map each component and its normal, focused, hovered, pressed and disabled states to tokens, artwork and motion |
| Frames | Source texture, region, stretch bands, repeat modes, tint, outsets and content margins |
| Motion | Reusable press curves and scene-owned transitions, with cancellation, restoration and existing animation ownership |
| Scene integration | Theme creation and refresh, dynamic controls, local overrides, layout, data bindings, focus and input |
| Validation | Representative states, reference captures, locales, viewport sizes, required image IDs and touch rules |

Keep a single owner for each value. For a new theme, define shared roles before composing individual screens. For an existing game, preserve its appearance and behavior unless a redesign was requested. Never apply a sample kit globally or resize all controls to silence warnings. Finish every workflow with **Verify in game**.

## Install and switch a theme package

- From the project root run `gdx ui package ui/my_theme` in an existing parent directory. The new folder contains an editable `package.tres`, the package script, frame converter and motion driver. Preserve existing helpers on upgrades. Reuse these scripts for other package resources.
- Keep an unmodified theme from the project's registry. Call `preload("res://ui/my_theme/package.tres").apply(host, original)` after the host enters the tree. Reapply a different package with the **same original** to switch. A package with empty overrides restores the original design.
- Leave `overrides` empty during migration. For an approved redesign assign a sparse Godot Theme with just the requested roles, states, fonts, icons and constants. Inspect the resulting margins and typography. Keep motion-only themes in `press_curves`. Set `fallback_press_role` only if a common curve is wanted.
- Set `open_seconds` and `close_seconds` explicitly for opt-in fades. Set initial alpha to zero for a hidden panel, show it, and call `Package.transition(panel, host.theme, true)`. Close with `Package.transition(panel, host.theme, false, panel.hide)`. The caller controls input and focus. A reversal cancels the previous completion callback.
- Use the individual helper commands below when extending an existing integration. Do not install duplicate drivers or converters alongside a package.

## Choose the source before editing

- Existing Godot scenes, theme integration, or a request to "convert to GDX UI" → **Migrate an existing game**. Preserve the current appearance by default. If regressions already exist, use the last accepted revision and inspect the Git diff.
- New HTML-authored screen → **Screen**. Only for this workflow, keep one project-local HTML source per screen and regenerate the scene from it.
- Intentional redesign → **Theme** and then **Switch a theme**. Keep migration and visual changes independently reviewable.

## Migrate an existing game

1. Inventory the theme owner, resource registry, scene-local themes, overrides, CanvasLayers, embedded Windows, and dynamically created controls. Keep authored scenes, data bindings, signals, animation tracks and input regions. Never regenerate an existing game scene from an HTML sample.
2. Capture the accepted UI before editing. Record viewport, scale, locale, data, focus, scroll and animation state. Include narrow layouts, long translations, pressed/disabled controls and populated popups before and after expansion. Keep the same fixtures for verification.
3. Run `gdx ui frames ui/frames.gd` once in an existing project directory. If the project already has a helper, compare it with the current bundle and merge updates in place, preserving project edits. With `const Frames := preload("res://ui/frames.gd")`, assign `host.theme = Frames.compose(original, null)` where the original theme is constructed or refreshed. Always start from the original. Use `Frames.texture(box)` for image inspection. Rebind cached surfaces after a switch. Inspect independent theme owners separately.
4. Reapply the theme twice and switch back to the original. Check cached surfaces, dynamically added buttons and popup owners for stale resources or duplicate motion bindings.
5. Inspect `Frames.audit(original, host.theme)`. Report preserved native states separately. Compare rendered frame pixels at actual sizes, including small and partially tiled cases. For differences, correct the converter and rerun. Never substitute sample art, silently drop unsupported states or force a global minimum size.
6. Run **Verify in game**. Compare screenshots of complete scenes with the baseline, including glyph size, baseline, icon alignment, cropping, spacing and popup visibility. Exercise taps, focus, scrolling, dismissal and theme switching. Report frame coverage, visual differences and unresolved issues separately. A frame count alone cannot establish visual equivalence.

## New design inputs

- "Make a stone RPG UI theme" = Theme
- A theme like this picture = Theme with `--ref PICTURE`
- A screen in a look that exists = Screen, reuse its `kit.css`
- A screen like this picture = Theme with `--ref`, then Screen

## Theme

- You have an image tool: `gdx ui prompt parts --style "..."` prints the text for it
  - Draw with exactly that text, save the sheet into the project
  - `gdx ui theme --from SHEET.png --out FOLDER --font FONT.ttf`
- You have none: `gdx ui theme "STYLE" --out FOLDER --font FONT.ttf`, Codex draws the sheet
- A generator without transparent background: add `--back "#00b140"` to `ui prompt`
- Result = `parts/`, `kit.css`, `patch.js`, a sample screen, its scene and a Godot theme
- Look at the `parts` picture of the result: each part at its size, narrow, wide and tall
- Ornament cut, doubled or smeared = draw the sheet again, do not retouch the parts
- Wrong order of parts = `--names` in reading order
- Show the user the sheet and the sample before you go on

## Screen

1. Read the art guide and theme of the game, take colors, fonts and icons from there
2. Look at an existing design in the project and reuse its shared stylesheet
3. Write the design HTML
4. `gdx ui import DESIGN.html` = scene next to the design, only when nothing is wrong
5. Look at the pictures listed in the result, `design-*` and `godot-*`, at every size
6. Something is wrong = change the HTML, then import again
7. `gdx ui play DESIGN.html...` = window for the user to press, scroll and compare

## Reference pictures

- Take mood, material, order of information and proportions from a reference picture
- Never use it as a background, never put a screen together from its pieces
- Attach it with `--ref` and have clean, empty parts drawn. Nothing has to be repaired
- New concept = `gdx ui concept screen "WHAT IT SHOWS" --out FILE.png`, or `ui prompt screen`
- Last resort = one part from the concept: `ui zoom` to read places, `ui part` with `--cut` and `--hole`
- Text is always text. Icons, portraits and illustrations = assets of the game
- Missing asset = leave its place empty and tell the user what has to be made

## Parts in a design

- Link `kit.css`, load `<script src="patch.js"></script>`, then use the classes of the kit
- A part has any shape. Only its repeating bands stretch, slanted ends and ornaments keep their size
- The element box = the whole picture with its ornaments. `padding` of the part = where text fits
- No `border` on a part, the part is the border
- A part without bands in one direction keeps that size. The notes of `ui theme` name them

## HTML layout

- Rows and columns (`flex`), grids with a fixed number of columns
- `position: absolute` = overlays only
- Space = `gap` and `padding`. No margins, except `auto` to push
- Sizes = `flex`, `%`, or fixed px. No values that depend on the window size
- Long content = one `overflow-y: auto` part with `min-height: 0`
- Button = `<button>`, at least 40 px on each side
- Fixed name for scripts = `id="screen.part"`, becomes the node meta `gdx_id`

## Surfaces and text

- Depth = several gradients and several `box-shadow`, also `inset`
- Gradient border = transparent border with `padding-box` and `border-box` backgrounds
- Font = `<meta name="gdx-font" content="Family=res://font.ttf">` and a matching `@font-face`
- `::before`, `::after` = only pictures of fixed size on top of a box. No filters
- Shared look = `data-theme="TypeName"`, becomes a style of the Godot theme

## Check a theme against a running game

- Before transferring a theme, run `gdx ui check DESIGN.html --fit id:menu.start` in the live session. Repeat `--fit` for other controls.
- Match the control’s theme variation by default. To test a proposed mapping, use `--fit Button=id:menu.start`.
- Missing roles, crowded borders or padding that consumes the control require review. Check a screenshot after applying the theme. The size check cannot judge the artwork or child layout.

## Motion

- Entrance = `animation` with `both` that ends in the resting look
- Several items = small steps of `animation-delay`
- Endless emphasis = `animation-iteration-count: infinite`, one per screen
- Press = `transform` in `:active`, with `transition`
- Spring = `linear(...)` easing. Only `opacity` and `transform` are carried over

## When the import fails

- Every line names the element and the rule. Fix the design, do not work around the rule
- `place` = position differs between design and engine
- `off screen`, `small button`, `covered` = the design does not fit that size
- `crowded border` = the box is too small for its part, or stretched where the part cannot
- `changed by hand` = move the change of the scene into the design first

## Afterwards

- Open the screen in the real game and press it = skill `play-godot-game`
- Passing the check is not an art approval. Show the user the window or the pictures

## Switch a theme

- With a proposed HTML design, run `gdx ui check DESIGN.html --fit visible --session NAME`. Map roles and states explicitly. Preview missing roles, unsupported frames and changed measurements before applying the requested changes. Keep the original theme available for switching back.
- For opt-in motion install `gdx ui motion ui/theme_motion.gd`. Pass the motion theme as the second argument to `Frames.compose` to copy press metadata. Bind matching buttons with `bind(button, host.theme)` once, including new instances. Test cancellation and existing AnimationPlayer ownership. Window transitions need their own implementation.

## Verify in game

- Capture visible embedded windows too. Assign stable gdx_id metadata to required icons and list the IDs in the rules file under `requiredImages`. Verify their artwork separately.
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

- Install `gdx ui metrics tests/layout_probe.gd` once. In the test scene call `preload("res://tests/layout_probe.gd").install(get_tree(), locale, touch_min)`. Capture `gdx ui audit --session NAME --out base.json`, then repeat the same state and viewport in the other language with `--compare base.json --out next.json`. Inspect issues even on nonzero exit. Review variations, unmatched paths, font widths, padding and sibling gaps alongside screenshots. Do not resize all controls to fix one locale.


### Chat and headless UI review

For a layout request in Paseo, Claude Code, VS Code or a cloud shell, check the project's documented UI review script first. If present, prefer its isolated fixture and language pairs. Otherwise use `gdx offers` and `gdx ui review --out .godot/review --json` for a live session offering ui.layout. Use only explicitly registered ui.preview.* actions in an isolated preview session. Report locale, measured and available dimensions, affected scene or runtime path, and reproduction steps. Distinguish rule violations from ordinary text changes. When only a prior review.json or review.md is available, label it as recorded evidence. Never report visual approval based solely on metrics. Do not send reports, screenshots or prompts to another chat unless requested.


## Project-wide design changes

When gdx.design.json exists, start with `gdx ui search WORDS` and `gdx ui contract`. Inspect the actual node class and role before editing. Resolve document defaults and profile tokens before reporting missing styles. Preserve intentional overrides, icon positions, nine-patch slices, focus states and motion. Treat external references as composition guidance and keep project assets.

Render the same data in each language with the project's isolated design fixture. Review long labels, hit areas, state changes and images. Report the screens actually rendered and any remaining exceptions. Leave the default intact until the user selects a rendered proposal. Never put dashboard credentials in a handoff.

Use `gdx ui inventory` to trace local settings and role consumers before replacing frames. Keep texture guides, content insets, alpha edges and click regions distinct. Exchange proposal JSON containing base, name, colors, frames and metrics. Use registered donor IDs for frames and preserve motion curves. Run the complete screen × locale review for the chosen proposal. Check missing states, animation timing and visual approval separately. Recheck after any scene change.
