#!/usr/bin/env bash
# Start the PlayMode suite in the open Editor and wait for the verdict (prints summary + failures).
cd "$(dirname "$0")/.."
unity command test run --project-path "$PWD" -- --mode playmode --async-tests true >/dev/null 2>&1
for i in $(seq 1 150); do
  sleep 4
  unity status --until-ready --project-path "$PWD" --format json >/dev/null 2>&1
  out=$(unity command test status --project-path "$PWD" --format json -- --detail failures 2>/dev/null | head -1)
  echo "$out" | grep -q '"status":"running"' && continue
  echo "$out" | grep -q '"summary"' && break
done
echo "$out" | python3 -c '
import json, sys
d = json.loads(sys.stdin.read(), strict=False)
s = d.get("summary", {})
print("PlayMode: %s/%s passed, %s failed" % (s.get("passed"), s.get("total"), s.get("failed")))
for r in d.get("results", []):
    print("FAILED", r["fullName"].split(".")[-1], "|", " ".join((r.get("message") or "").split())[:400])
sys.exit(1 if s.get("failed") else 0)'
