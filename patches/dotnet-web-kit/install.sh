#!/usr/bin/env bash
# Installs the C# web export files on macOS / Linux.
# Usage: bash install.sh   (run from the extracted folder)
set -euo pipefail

here=$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)

for file in version.txt web_mono_release.zip nuget; do
  [[ -e "$here/$file" ]] || { echo "Error: '$here/$file' not found." >&2; exit 1; }
done
command -v dotnet >/dev/null || { echo "Error: 'dotnet' not found. Install the .NET 11 SDK first." >&2; exit 1; }

case "$(uname -s)" in
  Darwin) data_dir="$HOME/Library/Application Support/Godot" ;;
  *) data_dir="${XDG_DATA_HOME:-$HOME/.local/share}/godot" ;;
esac
template_dir="$data_dir/export_templates/$(cat "$here/version.txt")"
nuget_dir="$HOME/.nuget/NuGet/nuget"

echo "Copying export templates to '$template_dir'..."
mkdir -p "$template_dir"
for file in "$here"/web_mono_*.zip "$here"/web_coreclr_*.zip "$here"/web_coreclr12_*.zip; do
  [[ -f "$file" ]] || continue
  name=$(basename "$file")
  cp -f "$file" "$template_dir/$name"
  if [[ "$name" == web_mono_* ]]; then
    cp -f "$file" "$template_dir/web_${name#web_mono_}"
  fi
done

echo "Copying NuGet packages to '$nuget_dir'..."
mkdir -p "$nuget_dir"
cp -f "$here"/nuget/* "$nuget_dir/"

# Run dotnet outside this folder so its global.json does not pick the SDK.
cd "$(mktemp -d)"
if dotnet nuget list source | grep -qF "$nuget_dir"; then
  echo "'$nuget_dir' is already a NuGet source."
else
  dotnet nuget add source "$nuget_dir" --name NugetSource || echo "Warning: could not add the NuGet source." >&2
fi

# net11.0 projects need the .NET 11 SDK and its wasm-tools workload (a newer SDK would need wasm-tools-net11).
sdk_major=$(dotnet --version | cut -d. -f1)
if (( sdk_major < 11 )); then echo "Error: .NET 11 SDK required, found $(dotnet --version)." >&2; exit 1; fi
if (( sdk_major > 11 )); then workload=wasm-tools-net11; else workload=wasm-tools; fi
echo "Installing workload $workload..."
dotnet workload install "$workload" || echo "Warning: workload install failed; try again with sudo." >&2

echo "Done. If export fails with NETSDK1147, run 'dotnet workload repair'."
