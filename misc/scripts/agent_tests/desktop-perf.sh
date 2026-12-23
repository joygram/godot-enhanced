#!/usr/bin/env bash
# Compare the two native desktop editors on one host without launching a display.
set -euo pipefail
cd "$(dirname "$0")/../../.."
case "$(uname -s)-$(uname -m)" in
    Darwin-arm64) platform=macos.editor.universal; current=bin/godot.macos.editor.arm64; previous=Godot.app/Contents/MacOS/Godot ;;
    Linux-x86_64) platform=linuxbsd.editor.x86_64; current=bin/godot.linuxbsd.editor.x86_64; previous=godot.linuxbsd.editor.x86_64 ;;
    *) echo "Unsupported benchmark host"; exit 1 ;;
esac
work="$JOB_DIR/desktop-perf"
mkdir -p "$work"
gh release download editor-4.7.2-0.3.10 --repo joygram/godot-enhanced --pattern "godot-4.7.2-0.3.10-enhanced.$platform.zip" -D "$work"
unzip -qo "$work"/*.zip -d "$work"
chmod +x "$work/$previous"
python3 misc/scripts/desktop_perf.py "$work" "$work/$previous" "$current"
