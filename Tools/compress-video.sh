#!/usr/bin/env bash
# Shrink a screen recording for sharing (GitHub, Discord, Slack).
#   Tools/compress-video.sh ~/Desktop/clip.mov              -> ~/Desktop/clip.small.mp4 (1280 wide, 30 fps, with sound)
#   Tools/compress-video.sh clip.mov 960                    -> narrower, smaller file
#   MUTE=1 Tools/compress-video.sh clip.mov                 -> drop the sound
#   GIF=1 Tools/compress-video.sh clip.mov 640              -> also make clip.gif (keep clips short: GIFs are big)
# A 1-minute Retina capture typically goes from ~100 MB to ~5-10 MB.
set -euo pipefail
in="${1:?usage: compress-video.sh <video> [width]}"
width="${2:-1280}"
out="${in%.*}.small.mp4"

audio=(-c:a aac -b:a 96k)
[ "${MUTE:-0}" = "1" ] && audio=(-an)

# Even width/height (-2), 30 fps, H.264 at CRF 28 (raise to ~32 for smaller, lower to ~23 for sharper).
ffmpeg -hide_banner -loglevel error -y -i "$in" \
  -vf "scale=${width}:-2:flags=lanczos,fps=30" \
  -c:v libx264 -preset slow -crf "${CRF:-28}" -pix_fmt yuv420p -movflags +faststart \
  "${audio[@]}" "$out"

if [ "${GIF:-0}" = "1" ]; then
  gif="${in%.*}.gif"
  ffmpeg -hide_banner -loglevel error -y -i "$in" \
    -vf "fps=15,scale=${width}:-2:flags=lanczos,split[a][b];[a]palettegen=max_colors=96[p];[b][p]paletteuse=dither=bayer" \
    "$gif"
  echo "gif:  $gif ($(du -h "$gif" | cut -f1))"
fi

echo "in:   $in ($(du -h "$in" | cut -f1))"
echo "out:  $out ($(du -h "$out" | cut -f1))"
