#!/usr/bin/env bash
# Token-free test run: EditMode + PlayMode.
#  - If this project is open in a Unity Editor, runs inside it (Pipeline package).
#  - Otherwise launches a batch-mode Editor with `unity test` (works in CI too).
# Exit code is non-zero if anything fails.
set -euo pipefail
cd "$(dirname "$0")/.."
PROJECT="$PWD"
OUT="${TEST_OUTPUT_DIR:-${TMPDIR:-/tmp}/letter-platformer-tests}"
mkdir -p "$OUT"

if unity status --project-path "$PROJECT" --format json 2>/dev/null | grep -q '"state": "ready"'; then
  echo "== Using the open Editor =="
  echo "-- EditMode"
  unity command test run --project-path "$PROJECT" -- --mode editor --timeout 600
  echo "-- PlayMode"
  unity command test run --project-path "$PROJECT" -- --mode playmode --async-tests true >/dev/null
  while true; do
    sleep 3
    unity status --until-ready --project-path "$PROJECT" --format json >/dev/null 2>&1 || true
    s=$(unity command test status --project-path "$PROJECT" --format json -- --detail failures 2>/dev/null || true)
    echo "$s" | grep -q '"status":"running"' && continue
    echo "$s" | grep -q '"summary"' || continue
    echo "$s" | python3 -c '
import json, sys
d = json.load(sys.stdin); s = d["summary"]
print("PlayMode: %d/%d passed, %d failed" % (s["passed"], s["total"], s["failed"]))
for r in d.get("results", []):
    print("FAILED", r["fullName"], "\n ", (r.get("message") or "").strip())
sys.exit(1 if s["failed"] else 0)'
    break
  done
else
  echo "== No open Editor: running batch-mode tests (reports in $OUT) =="
  unity test "$PROJECT" --mode EditMode --output "$OUT/editmode.xml"
  unity test "$PROJECT" --mode PlayMode --output "$OUT/playmode.xml"
fi
