#!/usr/bin/env bash
# Install Godot 4.8's compressor into the Python environment used by SCons.
set -euo pipefail
py=$(head -n 1 "$(command -v scons)")
py=${py#\#!}
[[ "$py" == /* && -x "$py" ]] || { echo "Expected a Python interpreter in the SCons shebang"; exit 1; }
if ! "$py" -c 'import zstandard' 2>/dev/null; then
    dest=$("$py" -c 'import site,sys,sysconfig; print(sysconfig.get_path("purelib") if sys.prefix != sys.base_prefix else site.getusersitepackages())')
    uv pip install --python "$py" --target "$dest" zstandard
fi
"$py" -c 'import sys,zstandard; print(sys.executable, "zstandard", zstandard.__version__)'
