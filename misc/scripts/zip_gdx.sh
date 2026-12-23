#!/usr/bin/env bash
# Installers look for gdx/ next to the editor executable or Godot.app.
set -euo pipefail
archive=$1
cd "$(dirname "$0")/.."
parts=$(node --input-type=module -e 'import { BUNDLE } from "./gdx/lib/paths.mjs"; console.log(BUNDLE.map(x => "gdx/" + x).join(" "))')
read -r -a paths <<< "$parts"
zip -qr "$archive" "${paths[@]}"
unzip -p "$archive" gdx/gdx.mjs >/dev/null
