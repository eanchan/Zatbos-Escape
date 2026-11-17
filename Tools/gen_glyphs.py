#!/usr/bin/env python3
"""Render glyph sprites (player letters, enemy digits) and simple shapes from the project font.

Re-run after changing the font or adding characters:  python3 Tools/gen_glyphs.py
Output: Assets/Art/Glyphs/*.png (white, so SpriteRenderer.color tints them).
File names are case-safe (macOS/Windows file systems are case-insensitive): glyph_lower_a / glyph_upper_a.
"""
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont

ROOT = Path(__file__).resolve().parent.parent
FONT = ROOT / "Assets/Fonts/SpaceMono-Bold.ttf"
OUT = ROOT / "Assets/Art/Glyphs"
SIZE = 200  # font px; sprites import at 160 PPU -> cap height ~0.9 units
PAD = 6

SYMBOL_NAMES = {
    "!": "excl", "@": "at", "#": "hash", "$": "dollar", "%": "percent",
    "^": "caret", "&": "amp", "*": "star", "(": "lparen", ")": "rparen", "?": "question", "¢": "cent",
}

def name_for(ch: str) -> str:
    if ch in SYMBOL_NAMES:
        return f"glyph_sym_{SYMBOL_NAMES[ch]}"
    if ch.isdigit():
        return f"glyph_digit_{ch}"
    if ch.isalpha():
        return f"glyph_{'upper' if ch.isupper() else 'lower'}_{ch.lower()}"
    raise ValueError(ch)

# Some symbols read better from a different typeface or as a drawn shape than from Space Mono:
#  & — a plain, bold sans ampersand (AMP_FONT; candidates were compared on a sheet — swap the file to change it);
#  * — a hand-drawn 6-arm asterisk whose arms line up with the * enemy's 6 shot directions.
AMP_FONT = ROOT / "Assets/Fonts/Glyphs/Poppins-Bold.ttf"

def ampersand():
    f = ImageFont.truetype(str(AMP_FONT), 175)
    return render_glyph(f, "&")

def asterisk(size=150, arm=58, width=26):
    k = 4
    s = size * k
    big = Image.new("L", (s, s), 0)
    d = ImageDraw.Draw(big)
    import math
    c = s / 2
    for i in range(3):  # three strokes through the centre: vertical and two diagonals = 6 arms
        a = math.radians(90 + i * 60)
        dx, dy = math.cos(a) * arm * k, math.sin(a) * arm * k
        d.line((c - dx, c - dy, c + dx, c + dy), fill=255, width=width * k)
        for sx, sy in ((c - dx, c - dy), (c + dx, c + dy)):  # rounded ends
            r = width * k / 2
            d.ellipse((sx - r, sy - r, sx + r, sy + r), fill=255)
    a = big.resize((size, size), Image.LANCZOS)
    img = Image.new("RGBA", (size, size), (255, 255, 255, 0))
    img.putalpha(a)
    return img

def render_glyph(font, ch):
    l, t, r, b = font.getbbox(ch)
    img = Image.new("RGBA", (r - l + PAD * 2, b - t + PAD * 2), (255, 255, 255, 0))
    ImageDraw.Draw(img).text((PAD - l, PAD - t), ch, font=font, fill=(255, 255, 255, 255))
    return img

def circle(size, soft=False):
    scale = 4
    big = Image.new("L", (size * scale, size * scale), 0)
    ImageDraw.Draw(big).ellipse((0, 0, size * scale - 1, size * scale - 1), fill=255)
    a = big.resize((size, size), Image.LANCZOS)
    img = Image.new("RGBA", (size, size), (255, 255, 255, 0))
    img.putalpha(a)
    return img

def supersampled_shapes():
    """Shift-key power-up icon, indicator arrow and aura ring (drawn 4x, downsampled for smooth edges)."""
    k = 4

    def finish(big, size, name):
        a = big.resize((size, size), Image.LANCZOS)
        img = Image.new("RGBA", (size, size), (255, 255, 255, 0))
        img.putalpha(a)
        img.save(OUT / f"{name}.png")

    # Shift key: outlined up-arrow (the "⇧" keycap symbol), 128 px.
    s = 128 * k
    big = Image.new("L", (s, s), 0)
    pts = [(0.5, 0.06), (0.94, 0.5), (0.7, 0.5), (0.7, 0.94), (0.3, 0.94), (0.3, 0.5), (0.06, 0.5)]
    ImageDraw.Draw(big).polygon([(x * s, y * s) for x, y in pts], outline=255, width=11 * k)
    finish(big, 128, "shape_shift")

    # Indicator arrow: filled triangle pointing up, 64 px.
    s = 64 * k
    big = Image.new("L", (s, s), 0)
    ImageDraw.Draw(big).polygon([(0.5 * s, 0.08 * s), (0.92 * s, 0.9 * s), (0.5 * s, 0.7 * s), (0.08 * s, 0.9 * s)], fill=255)
    finish(big, 64, "shape_arrow")

    # Shield arc: a 120-degree band on the right side (+x), 128 px; rotated in game to face the travel direction.
    s = 128 * k
    big = Image.new("L", (s, s), 0)
    ImageDraw.Draw(big).arc((6 * k, 6 * k, s - 6 * k, s - 6 * k), start=-60, end=60, fill=255, width=12 * k)
    finish(big, 128, "shape_arc")

    # Vortex swirl: three spiral arms, opaque at the core fading to nothing at the rim (256 px = 1 unit).
    import math
    s = 256 * k
    big = Image.new("L", (s, s), 0)
    px = big.load()
    c = s / 2
    for y in range(0, s, 1):
        for x in range(0, s, 1):
            dx, dy = x - c, y - c
            r = math.hypot(dx, dy) / c
            if r > 1:
                continue
            a = math.atan2(dy, dx)
            arm = 0.5 + 0.5 * math.cos(3 * (a + r * 4.0))   # 3 arms twisting with radius
            fade = (1 - r) ** 1.3
            px[x, y] = int(255 * fade * (0.25 + 0.75 * arm ** 3))
    finish(big, 256, "shape_swirl")

    # Aura ring: 256 px outline (imports at 256 PPU = 1 unit diameter).
    s = 256 * k
    big = Image.new("L", (s, s), 0)
    ImageDraw.Draw(big).ellipse((4 * k, 4 * k, s - 4 * k, s - 4 * k), outline=255, width=5 * k)
    finish(big, 256, "shape_ring")

def main():
    OUT.mkdir(parents=True, exist_ok=True)
    font = ImageFont.truetype(str(FONT), SIZE)
    for ch in "aAoO0123456789!@#$%^&*()?¢":
        if ch == "&":
            img = ampersand()
        elif ch == "*":
            img = asterisk()
        else:
            img = render_glyph(font, ch)
        img.save(OUT / f"{name_for(ch)}.png")
    circle(28).save(OUT / "shape_bolt.png")
    circle(14).save(OUT / "shape_dot.png")
    Image.new("RGBA", (4, 4), (255, 255, 255, 255)).save(OUT / "shape_pixel.png")
    # 64px grid cell: faint lines on the edges, tiled across the arena floor.
    grid = Image.new("RGBA", (64, 64), (255, 255, 255, 0))
    d = ImageDraw.Draw(grid)
    d.line((0, 0, 63, 0), fill=(255, 255, 255, 255))
    d.line((0, 0, 0, 63), fill=(255, 255, 255, 255))
    grid.save(OUT / "shape_grid.png")
    supersampled_shapes()
    print("wrote", sorted(p.name for p in OUT.glob("*.png")))

if __name__ == "__main__":
    main()
