#!/usr/bin/env bash
# SCons can reuse an unchanged ZIP. The agent normally returns only files newer than the job.
set -euo pipefail
cd "$(dirname "$0")/../../.."
case " $SCONS_ARGS " in
  *" target=template_release "*) target=template_release ;;
  *" target=template_debug "*) target=template_debug ;;
  *) echo "Missing web template target" >&2; exit 2 ;;
esac
suffix=""
if [[ " $SCONS_ARGS " == *" threads=no "* ]]; then suffix=".nothreads"; fi
runtime=mono
name="godot.web.$target.wasm32$suffix.$runtime"
python3 - "bin/$name.zip" "$(git rev-parse HEAD)" "$SCONS_ARGS" <<'PY'
import sys
from zipfile import ZipFile
from xml.etree import ElementTree

with ZipFile(sys.argv[1]) as archive:
    if archive.read("godotEnhancedSharp.props") != open("modules/mono/SdkPackageVersions.props", "rb").read():
        sys.exit("GE template package identity mismatch")
    binding = ElementTree.fromstring(archive.read("godotEnhancedSharp.props")).findtext("PropertyGroup/GodotEnhancedBinding")
    wasm = archive.read("godot.wasm")
    if not binding or not any((binding + precision).encode() in wasm for precision in ("-f32", "-f64")):
        sys.exit("GE template binary binding mismatch")
    if sys.argv[2].encode() not in wasm:
        sys.exit("Web template does not match the requested commit")
    if "module_sqlite_enabled=yes" in sys.argv[3].split():
        for symbol in (b"e_sqlite3", b"sqlite3_open_v2", b"sqlite3_prepare_v2", b"sqlite3_step"):
            if symbol not in wasm:
                sys.exit(f"Missing managed SQLite import in Web template: {symbol.decode()}")
    if not archive.read("godot.js"):
        sys.exit("Missing Godot web loader")
PY
if [[ ! -s "$JOB_DIR/$name.zip" ]]; then cp "bin/$name.zip" "$JOB_DIR/"; fi
if [[ $target == template_release ]]; then
    test -s "bin/$name.js.symbols"
    # Existing agents return text files from tests. Keep their usual name for fresh builds.
    if [[ ! -s "$JOB_DIR/$name.js.symbols" ]]; then
        cp "bin/$name.js.symbols" "$JOB_DIR/$name.js.symbols.txt"
    fi
fi
