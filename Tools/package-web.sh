#!/usr/bin/env bash
# Zip Builds/WebGL for an itch.io (or any static host) upload: Builds/letter-platformer-web.zip
set -euo pipefail
cd "$(dirname "$0")/.."
[ -f Builds/WebGL/index.html ] || { echo "no Builds/WebGL/index.html: build first (LetterPlatformer/Build WebGL)"; exit 1; }
rm -f Builds/letter-platformer-web.zip
(cd Builds/WebGL && zip -qr ../letter-platformer-web.zip .)
ls -lh Builds/letter-platformer-web.zip
