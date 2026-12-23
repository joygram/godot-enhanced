---
name: make-godot-ui
description: Make or change a Godot game screen from an HTML design and check it at several sizes
---

# gdx ui

- Needs a godot-enhanced editor build, Node 22 or later, and Chrome or Edge
- One HTML file per screen = the only source. The scene is made from it, never edited by hand
- The design file must be inside the Godot project

## Work order

1. Read the art guide and theme of the game, take colors, fonts and icons from there
2. Look at an existing design in the project and reuse its shared stylesheet
3. Write the design HTML
4. `gdx ui import DESIGN.html` = scene next to the design, only when nothing is wrong
5. Look at the pictures listed in the result, `design-*` and `godot-*`, at every size
6. Something is wrong = change the HTML, then import again
7. `gdx ui play DESIGN.html...` = window for the user to press, scroll and compare

## Reference pictures

- Take only mood, order of information and proportions from a reference picture
- Never cut pieces out of it, never use it as a background
- Text is always text, a panel is always CSS
- Allowed pictures = game assets that stand alone (icon, portrait, illustration)
- Missing asset = leave its place empty and tell the user what has to be made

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
- No pseudo elements, filters or background pictures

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
- `changed by hand` = move the change of the scene into the design first

## Afterwards

- Open the screen in the real game and press it = skill `play-godot-game`
- Passing the check is not an art approval. Show the user the window or the pictures
