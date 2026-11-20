#!/usr/bin/env python3
"""Annotate a level editor screenshot into docs/images/level-editor-guide.png.

Usage: python3 Tools/make_editor_guide.py [Screenshots/v2_editor_clean.png]
Take the screenshot first (editor open, 1280x720 game view):
  unity command capture game_view --project-path "$PWD" -- --source screen --output-path Screenshots/v2_editor_clean.png
Marker positions below are for that layout; adjust them if the panels move.
"""
import sys, textwrap
from PIL import Image, ImageDraw, ImageFont

shot = Image.open(sys.argv[1] if len(sys.argv) > 1 else "Screenshots/v2_editor_clean.png").convert("RGB")
W0, H0 = shot.size
F = "/System/Library/Fonts/Supplemental/Arial.ttf"; FB = "/System/Library/Fonts/Supplemental/Arial Bold.ttf"
f_title = ImageFont.truetype(FB, 30); f_head = ImageFont.truetype(FB, 18); f_text = ImageFont.truetype(F, 16)
f_badge = ImageFont.truetype(FB, 16); f_small = ImageFont.truetype(F, 15)
BG = (43, 45, 49); PANEL = (56, 59, 65); TEXT = (230, 230, 230); ACC = (232, 195, 90); BADGE = (232, 120, 60)
pad, top, legend_w = 24, 64, 600

items = [
    ("file menu", "open, new, save as, rename, export (send a level to someone), import, history (every save and every undo step), delete."),
    ("title", "the level's name. Its file name is next to it; levels play in file-name order."),
    ("undo / redo", "Ctrl+Z and Ctrl+Shift+Z."),
    ("save", "Ctrl+S. Unsaved edits also survive a crash or a closed tab."),
    ("TEST", "plays the level from the start. Tab pauses back to the editor: change things, then Tab carries on from the same moment."),
    ("help, exit", "? lists every key."),
    ("tools", "paint (right-drag erases) · box · fill · select (move, copy, flip) · wire (plates to doors) · note (hint text). Keys B R G V W N."),
    ("tiles", "drawn exactly as they look in the game, with names. Click one, then paint. Scroll for things, letter swaps and numbers."),
    ("the level", "wheel zooms; middle-drag or Space+drag pans; F frames. With 'show jumps' on, arcs show where the test letter can jump from the cursor."),
    ("test panel", "what testing does, and options (jump arcs, can't die)."),
    ("test as", "press T over any cell to drop in right there as this letter: skip straight to the bit you're working on."),
    ("level", "the letter you start as; add or remove screens (each is 32 x 18; the camera slides between them)."),
    ("solution", "reach the exit from the start and press Enter: that run is saved as proof the level can be done. 'check' replays it after edits."),
    ("status bar", "what's under the cursor, and messages."),
]
marks = [(1, (76, 20)), (2, (108, 17)), (3, (838, 20)), (4, (962, 20)), (5, (1050, 20)), (6, (1196, 20)),
         (7, (64, 58)), (8, (78, 155)), (9, (215, 215)), (10, (1056, 58)), (11, (1000, 113)), (12, (1062, 203)),
         (13, (1082, 331)), (14, (150, 709))]
boxes = [
    ("While testing", [
        "Tab / Esc   back to editing (the run pauses)",
        "Backspace   restart this test",
        "R   restart the screen (as in the game)",
        "F5 / F9   save / load the moment (even after edits)",
        "1-4   become  a  A  z  Z",
        "G   can't die     T   slow motion",
        "F   freeze,  .  one frame     Ctrl+click   teleport",
        "Enter at the exit   save the run as the solution",
    ]),
    ("Wiring plates to doors (wire tool, W)", [
        "1. click a plate: a new wire starts (its own colour)",
        "2. click the doors it should open",
        "    (and any other plates that must be held too)",
        "A door opens while every plate on its wire is pressed.",
        "Right-click a plate or door to unhook it.",
        "Unwired plates and doors work as one group.",
    ]),
    ("Getting started", [
        "file > new level: paint walls, a start, an exit (>)",
        "TEST. Tab back, change something, Tab to carry on.",
        "Stuck on one bit? Hover it, press T to try just that.",
        "Reach the exit cleanly, press Enter: it's proven.",
        "file > export to send it to someone.",
    ]),
]
wrapw, lh = 66, 19
legend_h = sum(26 + len(textwrap.wrap(b, wrapw)) * lh + 8 for _, b in items)
box_h = 34 + max(len(l) for _, l in boxes) * 21 + 14
H = max(top + H0 + pad + box_h, top + legend_h) + pad
canvas = Image.new("RGB", (pad + W0 + pad + legend_w + pad, H), BG)
d = ImageDraw.Draw(canvas)
d.text((pad, 16), "The level editor at a glance", font=f_title, fill=ACC)
ox, oy = pad, top
canvas.paste(shot, (ox, oy))

def badge(n, x, y):
    r = 13
    d.ellipse([x - r, y - r, x + r, y + r], fill=BADGE, outline=(255, 255, 255), width=2)
    s = str(n); tw = d.textlength(s, font=f_badge)
    d.text((x - tw / 2, y - 10), s, font=f_badge, fill=(255, 255, 255))

for n, (x, y) in marks: badge(n, ox + x, oy + y)
lx, ly = ox + W0 + pad, top
for i, (head, body) in enumerate(items, start=1):
    badge(i, lx + 13, ly + 11)
    d.text((lx + 34, ly), head, font=f_head, fill=ACC)
    lines = textwrap.wrap(body, wrapw)
    for k, l in enumerate(lines): d.text((lx + 34, ly + 24 + k * lh), l, font=f_text, fill=TEXT)
    ly += 26 + len(lines) * lh + 8
by = top + H0 + pad
bw = (W0 - 2 * pad) // 3
for j, (title, lines) in enumerate(boxes):
    x = ox + j * (bw + pad)
    d.rounded_rectangle([x, by, x + bw, by + box_h], radius=8, fill=PANEL)
    d.text((x + 14, by + 10), title, font=f_head, fill=ACC)
    for k, l in enumerate(lines): d.text((x + 14, by + 38 + k * 21), l, font=f_small, fill=TEXT)
canvas.save("docs/images/level-editor-guide.png")
print("wrote docs/images/level-editor-guide.png", canvas.size)
