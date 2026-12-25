# SQLite engine module (0.3.2) — design

- Goal: SQLite on web without dlink side module (iOS Safari stalled loading `side.wasm`)
- Module: `enhanced/modules/sqlite` = [godot-sqlite](https://github.com/2shady4u/godot-sqlite) sources linked into the engine
- API: same `SQLite` class as the GDExtension → game code unchanged
- Default off (`is_enabled() = False`) → editors / desktop keep the GDExtension (same class name would clash)
- On: `module_sqlite_enabled=yes`, used only for web static templates (threads + nothreads), C# (`.mono`) templates included
- C#: no typed wrapper in GodotSharp → `ClassDB.Instantiate("SQLite")` + `Call` / `Get` / `Set`
- dlink templates: unchanged, GDExtension as before

## Project side

- Export preset `variant/extensions_support=false` → `index.wasm` only, no `side.wasm` / `libgdsqlite`
- Nothing else: since 0.3.10 the export leaves out `.gdextension` files by itself when extensions are off (`EditorExportPlatform::export_project_files`)

## Needs 0.3.10

- Before 0.3.10 the built-in module stopped with `RuntimeError: unreachable` on the first database open: `gdsqlite_vfs_access` / `gdsqlite_vfs_open` called `file_exists` on an empty `Ref<FileAccess>` (static in godot-cpp, instance method in the engine)
- Fix: static `FileAccess::exists`
- Checked: rpg2d static export in headless Chrome, boot settle log at 9.2 to 9.4 s, no script errors

## Needs 0.3.3

- 0.3.2 static templates: `Module.FS` / `Module.GL` not exported → custom loaders crash
- 0.3.3: `FS`, `GL` in `EXPORTED_RUNTIME_METHODS` for static builds
