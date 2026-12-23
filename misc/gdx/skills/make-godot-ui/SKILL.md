---
name: make-godot-ui
description: Make a Godot UI theme or game screen from a sentence, a picture or an HTML design
---

# gdx ui

- Needs a godot-enhanced editor build, Node 22 or later, and Chrome or Edge
- One HTML file per screen = the only source. The scene is made from it, never edited by hand
- The design file must be inside the Godot project

## Which way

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

## Layout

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

## Before switching an existing theme

- Run `gdx ui check DESIGN.html --fit visible --session NAME`. Inspect missing roles and lost image frames before applying a design.
- For an existing design, install `gdx ui frames ui/frames.gd` and use `Frames.compose(original_theme, null)` at the theme owner. Compare the converted count in `gdx_frames` with source texture states. Check pixel output before changing geometry. Preserve local overrides. Use `Frames.texture(box)` for artwork inspection.
- Capture visible embedded windows too. Assign stable gdx_id metadata to required icons and list the IDs in the rules file under `requiredImages`. Verify their artwork separately.
- Install `gdx ui metrics tests/layout_probe.gd` once. In the test scene call `preload("res://tests/layout_probe.gd").install(get_tree(), locale, touch_min)`. Capture `gdx ui audit --session NAME --out base.json`, then repeat the same state and viewport in the other language with `--compare base.json --out next.json`. Inspect issues even on nonzero exit. Review variations, unmatched paths, font widths, padding and sibling gaps alongside screenshots. Do not resize all controls to fix one locale.
- For opt-in press motion use `gdx ui motion ui/theme_motion.gd` and call its static `bind(button, imported_theme)` for existing buttons.
