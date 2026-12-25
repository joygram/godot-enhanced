# GDScript syntax tree export

- Class = `GDScriptAst`, editor builds only
- `GDScriptAst.dump("res://path.gd")` = JSON text, empty string on analysis errors
- Files = `modules/gdscript/gdscript_ast.h`, `gdscript_ast.cpp`
- Input for GDScript translation and inspection tools

## Content

- `class` = members, functions, statements, expressions with source lines
- `types` = resolved type table, `type` fields are indexes into it
- `comments` = `[line, own line, text]`
- `constant` = folded value of constant expressions

## Use

- Cyclic preloads: `load()` every script first, then dump
- Run = `godot --headless --path <project> --script <tool.gd>`
- Checked = 1,540 project scripts, 6 processes, 36 s
