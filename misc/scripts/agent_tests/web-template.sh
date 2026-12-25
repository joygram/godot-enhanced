#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/../../.."
name=godot.web.template_release.wasm32
if [[ " $SCONS_ARGS " == *" threads=no "* ]]; then name+=.nothreads; fi
if [[ " $SCONS_ARGS " == *" dlink_enabled=yes "* ]]; then name+=.dlink; fi
python3 - "bin/$name.zip" "$(git rev-parse HEAD)" <<'PY'
import sys
from zipfile import ZipFile

with ZipFile(sys.argv[1]) as archive:
    engine = "godot.side.wasm" if ".dlink." in sys.argv[1] else "godot.wasm"
    if archive.testzip() or not archive.read("godot.js") or sys.argv[2].encode() not in archive.read(engine):
        sys.exit("Invalid or stale web template")
PY
if [[ ! -s "$JOB_DIR/$name.zip" ]]; then cp "bin/$name.zip" "$JOB_DIR/"; fi
