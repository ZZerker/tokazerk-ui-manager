#!/usr/bin/env bash
# Usage: build.sh <linux binary> <output AppImage>
set -euo pipefail

TOOL_URL="https://github.com/AppImage/appimagetool/releases/download/1.9.1/appimagetool-x86_64.AppImage"
TOOL_SHA="ed4ce84f0d9caff66f50bcca6ff6f35aae54ce8135408b3fa33abfc3cb384eb0"
RUNTIME_URL="https://github.com/AppImage/type2-runtime/releases/download/20251108/runtime-x86_64"
RUNTIME_SHA="2fca8b443c92510f1483a883f60061ad09b46b978b2631c807cd873a47ec260d"

BIN="$(realpath "$1")"
OUT="$(realpath -m "$2")"
HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
WORK="$(mktemp -d)"
trap 'rm -rf "$WORK"' EXIT

fetch() {
  curl -fsSL --retry 3 -o "$2" "$1"
  echo "$3  $2" | sha256sum --check --quiet
}

fetch "$TOOL_URL" "$WORK/appimagetool" "$TOOL_SHA"
fetch "$RUNTIME_URL" "$WORK/runtime" "$RUNTIME_SHA"
chmod +x "$WORK/appimagetool"

APPDIR="$WORK/AppDir"
install -Dm755 "$BIN" "$APPDIR/usr/bin/TokaZerkUIManager"
install -m644 "$HERE/TokaZerkUIManager.desktop" "$HERE/TokaZerkUIManager.svg" "$APPDIR/"
ln -s TokaZerkUIManager.svg "$APPDIR/.DirIcon"
ln -s usr/bin/TokaZerkUIManager "$APPDIR/AppRun"

ARCH=x86_64 APPIMAGE_EXTRACT_AND_RUN=1 "$WORK/appimagetool" --no-appstream --runtime-file "$WORK/runtime" "$APPDIR" "$OUT"
