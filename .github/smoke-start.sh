#!/usr/bin/env bash
set -euo pipefail

BIN="$(realpath "$1")"
WORK="$(mktemp -d)"
LOG="$WORK/home/.config/TokaZerkUIConfig/log.txt"
mkdir -p "$WORK/home"
chmod +x "$BIN"

set +e
HOME="$WORK/home" timeout 25 xvfb-run --auto-servernum "$BIN" > "$WORK/output.txt" 2>&1 < /dev/null
STATUS=$?
set -e

cat "$WORK/output.txt"
cat "$LOG" 2>/dev/null || true

if [ "$STATUS" -ne 124 ]; then
  echo "::error::The program ended by itself with exit code $STATUS"
  exit 1
fi

if ! grep -q "Started " "$LOG"; then
  echo "::error::The window never opened"
  exit 1
fi

echo "The program started and kept running."
