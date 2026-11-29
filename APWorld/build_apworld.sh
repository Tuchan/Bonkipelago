#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")"

if command -v python3 >/dev/null 2>&1; then
  python=python3
else
  python=python
fi

stage_dir=$(mktemp -d "${TMPDIR:-/tmp}/bonkipelago-apworld.XXXXXX")
trap 'rm -rf "$stage_dir"' EXIT
cp -R megabonk "$stage_dir/megabonk"
cp ../shared/game_data.json "$stage_dir/megabonk/game_data.json"
"$python" - "$stage_dir/megabonk/archipelago.json" <<'PY'
import json
import sys

path = sys.argv[1]
with open(path, encoding="utf-8") as handle:
    manifest = json.load(handle)
manifest["version"] = 7
manifest["compatible_version"] = 7
with open(path, "w", encoding="utf-8") as handle:
    json.dump(manifest, handle, indent=2)
    handle.write("\n")
PY
(
  cd "$stage_dir"
  zip -r megabonk.apworld megabonk/ -x 'megabonk/__pycache__/*' 'megabonk/**/__pycache__/*' 'megabonk/.DS_Store' 'megabonk/**/.DS_Store'
)
mv "$stage_dir/megabonk.apworld" megabonk.apworld
echo "Built $(pwd)/megabonk.apworld"

if ! unzip -p megabonk.apworld megabonk/generation/early.py | grep -q 'Item - '; then
  echo "error: built apworld is missing starting Item precollect" >&2
  exit 1
fi

install_world() {
  local dir="$1"
  if [[ -d "$dir" ]]; then
    cp -f megabonk.apworld "$dir/megabonk.apworld"
    echo "Installed $dir/megabonk.apworld"
    installed=1
  fi
}

installed=0
if [[ -n "${ARCHIPELAGO_WORLDS_DIR:-}" ]]; then
  IFS=';:' read -ra extra_dirs <<< "$ARCHIPELAGO_WORLDS_DIR"
  for dir in "${extra_dirs[@]}"; do
    if [[ -n "$dir" ]]; then
      mkdir -p "$dir"
      install_world "$dir"
    fi
  done
else
  case "$(uname -s)" in
    Darwin)
      install_world "$HOME/Library/Application Support/Archipelago/worlds"
      ;;
    Linux)
      install_world "${XDG_DATA_HOME:-$HOME/.local/share}/Archipelago/worlds"
      ;;
    *)
      install_world "${LOCALAPPDATA:-${USERPROFILE:-$HOME}/AppData/Local}/Archipelago/worlds"
      ;;
  esac

  repo_root=$(cd .. && pwd)
  shopt -s nullglob
  for dir in \
    "$(dirname "$repo_root")/Archipelago"/build/archipelago-*.app/Contents/Resources/lib/worlds \
    "$(dirname "$repo_root")/Archipelago"/build/archipelago-*.app/Contents/MacOS/lib/worlds
  do
    install_world "$dir"
  done
fi

if [[ "$installed" -eq 0 ]]; then
  echo "No Archipelago worlds folder was found. Set ARCHIPELAGO_WORLDS_DIR to install the apworld."
fi