#!/usr/bin/env bash

set -euo pipefail

project_root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
unity_editor="${UNITY_EDITOR:-unity}"
target="${SPIDERBRO_NATIVE_TARGET:-Linux64}"
development="${SPIDERBRO_DEVELOPMENT_BUILD:-0}"

case "$target" in
  Linux64) default_output="$project_root/Builds/Native/Linux/Spiderbro.x86_64" ;;
  Windows64) default_output="$project_root/Builds/Native/Windows/Spiderbro.exe" ;;
  macOS) default_output="$project_root/Builds/Native/macOS/Spiderbro.app" ;;
  *)
    echo "SPIDERBRO_NATIVE_TARGET must be Linux64, Windows64, or macOS." >&2
    exit 2
    ;;
esac

output_path="${1:-$default_output}"
if [[ "$output_path" != /* ]]; then
  output_path="$project_root/$output_path"
fi

if [[ "$development" != "0" && "$development" != "1" ]]; then
  echo "SPIDERBRO_DEVELOPMENT_BUILD must be 0 or 1." >&2
  exit 2
fi

"$unity_editor" \
  -batchmode \
  -nographics \
  -quit \
  -projectPath "$project_root" \
  -executeMethod Spiderbro.Editor.Shipping.WebGLBuild.BuildNative \
  -buildTarget "$target" \
  -buildOutput "$output_path" \
  -buildDevelopment "$development" \
  -logFile -
