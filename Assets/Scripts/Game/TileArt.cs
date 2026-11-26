using LetterPlatformer.Core;
using LetterPlatformer.Sim;
using TMPro;
using UnityEngine;

namespace LetterPlatformer.Game
{
    /// <summary>
    /// Prototype visuals for one cell, shared by the game (<see cref="LevelView"/>) and the level editor so both look
    /// the same. Also the editor-only markers for things that move in play (start, crates, hazards).
    /// </summary>
    public static class TileArt
    {
        public struct Built
        {
            public GameObject Root;
            public Transform Plate;   // animated by LevelView (pressed / up)
            public TextMeshPro Exit;  // pulses
            public TextMeshPro Caret; // updraft: drifts upwards
        }

        public static Built Build(Transform parent, TileType t, char glyph, int x, int y, bool waterSurface, bool doorsOpen,
            TMP_FontAsset font, Material mat, int channel = 0)
        {
            var built = new Built();
            if (t == TileType.Empty) return built;
            var go = new GameObject($"{t} {x},{y}");
            go.transform.SetParent(parent, false);
            built.Root = go;
            Transform tr = go.transform;
            var center = new Vector2(x + 0.5f, y + 0.5f);
            switch (t)
            {
                case TileType.Solid:
                    Glyphs.Quad(tr, "Wall", center, Vector2.one, Palette.Wall, mat);
                    break;
                case TileType.Overhang:
                    Glyphs.Quad(tr, "Low ceiling", new Vector2(center.x, y + 0.7f), new Vector2(1f, 0.6f), Palette.Wall, mat);
                    Glyphs.Quad(tr, "Edge", new Vector2(center.x, y + 0.42f), new Vector2(1f, 0.04f), Palette.WithAlpha(Palette.Accent, 0.5f), mat, 1);
                    break;
                case TileType.Cracked:
                    Glyphs.Quad(tr, "Cracked", center, Vector2.one * 0.92f, Palette.Cracked, mat);
                    Glyphs.Text(tr, "Glyph", "+", center, 0.9f, Palette.WithAlpha(Palette.Background, 0.8f), font, 1);
                    break;
                case TileType.Bridge:
                    Glyphs.Quad(tr, "Bridge", new Vector2(center.x, y + 0.9f), new Vector2(1f, 0.2f), Palette.Bridge, mat);
                    break;
                case TileType.Spring:
                    Glyphs.Quad(tr, "Base", new Vector2(center.x, y + 0.12f), new Vector2(0.8f, 0.24f), Palette.WithAlpha(Palette.Spring, 0.6f), mat);
                    Glyphs.Text(tr, "Glyph", "\"", new Vector2(center.x, y + 0.45f), 1.1f, Palette.Spring, font, 4);
                    break;
                case TileType.Updraft:
                    Glyphs.Quad(tr, "Air", center, Vector2.one, Palette.WithAlpha(Palette.Updraft, 0.08f), mat, -1);
                    built.Caret = Glyphs.Text(tr, "Glyph", "^", center, 0.8f, Palette.WithAlpha(Palette.Updraft, 0.35f), font, 0);
                    break;
                case TileType.Water:
                    Glyphs.Quad(tr, "Water", center, Vector2.one, Palette.WithAlpha(Palette.Water, 0.3f), mat, 9);
                    if (waterSurface)
                        Glyphs.Quad(tr, "Surface", new Vector2(center.x, y + 0.97f), new Vector2(1f, 0.06f), Palette.WithAlpha(Palette.Updraft, 0.6f), mat, 9);
                    break;
                case TileType.Plate:
                    built.Plate = Glyphs.Quad(tr, "Plate", new Vector2(center.x, y + 0.1f), new Vector2(0.9f, 0.2f), Palette.ForChannel(channel), mat, 1).transform;
                    break;
                case TileType.Door:
                    Color dc = Palette.ForChannel(channel); // same colour as the plates that open it
                    Glyphs.Quad(tr, "Door", center, new Vector2(0.5f, 1f), Palette.WithAlpha(dc, doorsOpen ? 0.15f : 0.9f), mat, 1);
                    if (channel != 0) Glyphs.Quad(tr, "Wire", new Vector2(center.x, y + 0.05f), new Vector2(0.9f, 0.1f), Palette.ForChannel(channel), mat, 2);
                    break;
                case TileType.Exit:
                    built.Exit = Glyphs.Text(tr, "Glyph", ">", center, 1.2f, Palette.Exit, font, 4);
                    break;
                case TileType.Pickup:
                    ArtRig key = CharacterArt.Build(tr, CharacterArt.ShiftKey, mat, 4);
                    if (key != null)
                    {
                        key.Fit(center, Vector2.one * 0.8f);
                        break;
                    }
                    Glyphs.Quad(tr, "Key", center, Vector2.one * 0.7f, Palette.WithAlpha(Palette.Accent, 0.25f), mat, 2);
                    Glyphs.Text(tr, "Glyph", "↑", center, 0.8f, Palette.Accent, font, 4);
                    break;
                case TileType.Station:
                    Glyphs.Quad(tr, "Halo", center, Vector2.one * 0.9f, Palette.WithAlpha(Palette.Station, 0.12f), mat, 0);
                    Glyphs.Text(tr, "Glyph", glyph.ToString(), center, 1f, Palette.WithAlpha(Palette.ForLetter(glyph), 0.7f), font, 4);
                    break;
            }
            return built;
        }

        /// <summary>A crate's look, as children of <paramref name="t"/> (origin = bottom-left of the crate).</summary>
        public static void Crate(Transform t, TMP_FontAsset font, Material mat, int order = 2)
        {
            Glyphs.Quad(t, "Box", new Vector2(0.5f, 0.5f), Vector2.one * 0.96f, Palette.WithAlpha(Palette.Crate, 0.85f), mat, order);
            Glyphs.Text(t, "Glyph", "&", new Vector2(0.5f, 0.5f), 0.9f, Palette.Background, font, order + 1);
        }

        /// <summary>A hazard digit, as children of <paramref name="t"/> (origin = bottom-left of its box).</summary>
        public static void Hazard(Transform t, char digit, TMP_FontAsset font, Material mat = null, int order = 5)
        {
            float size = Sim.Hazard.Size;
            ArtRig art = CharacterArt.Build(t, CharacterArt.KeyFor(digit), mat, order);
            if (art != null)
            {
                art.Fit(new Vector2(size * 0.5f, size * 0.5f), new Vector2(size, size));
                return;
            }
            TextMeshPro g = Glyphs.Text(t, "Glyph", digit.ToString(), Vector2.zero, 1f, Palette.ForDigit(digit - '0'), font, order);
            float s = Sim.Hazard.Size;
            Glyphs.FitInk(g, new Vector2(s * 0.5f, s * 0.5f), new Vector2(s, s));
        }

        /// <summary>Fit letter art to its form's box (origin = bottom centre). A wound-up form (z) is its letter's art
        /// squashed down to the wound height, not a smaller copy.</summary>
        public static void FitLetter(ArtRig art, LetterForm form)
        {
            LetterForm full = form.Wound ? LetterForms.Get(form.Glyph) ?? form : form;
            var size = new Vector2(full.Width, full.Height);
            art.Fit(new Vector2(0f, size.y * 0.5f), size, squashY: form.Height / full.Height);
        }

        /// <summary>A letter's look (faint box + glyph filling it), as children of <paramref name="t"/> (origin = bottom centre).</summary>
        public static (SpriteRenderer box, TextMeshPro glyph) Letter(Transform t, LetterForm form, TMP_FontAsset font, Material mat,
            float alpha = 1f, int order = 7)
        {
            var size = new Vector2(form.Width, form.Height);
            Color c = Palette.ForLetter(form.Glyph);
            ArtRig art = CharacterArt.Build(t, CharacterArt.KeyFor(form.Glyph), mat, order);
            if (art != null)
            {
                FitLetter(art, form);
                art.SetColor(new Color(1f, 1f, 1f, alpha));
                return (null, null);
            }
            SpriteRenderer box = Glyphs.Quad(t, "Box", new Vector2(0f, size.y * 0.5f), size, Palette.WithAlpha(c, 0.16f * alpha), mat, order);
            TextMeshPro glyph = Glyphs.Text(t, "Glyph", form.Glyph.ToString(), Vector2.zero, 1f, Palette.WithAlpha(c, alpha), font, order + 1);
            Glyphs.FitInk(glyph, new Vector2(0f, size.y * 0.5f), size);
            return (box, glyph);
        }

        /// <summary>
        /// Editor view of one glyph: the tile's art, or a static marker for things that move in play (start letter,
        /// crate, hazard). Null for empty cells.
        /// </summary>
        public static GameObject ForGlyph(Transform parent, char g, int x, int y, bool waterSurface, char startLetter,
            TMP_FontAsset font, Material mat, int channel = 0)
        {
            if (g == '.') return null;
            TileType t = Legend.TileOf(g);
            if (t != TileType.Empty) return Build(parent, t, g, x, y, waterSurface, false, font, mat, channel).Root;
            var go = new GameObject($"'{g}' {x},{y}");
            go.transform.SetParent(parent, false);
            Transform tr = go.transform;
            if (g == '&')
            {
                tr.localPosition = new Vector2(x, y);
                Crate(tr, font, mat);
            }
            else if (g >= '0' && g <= '9')
            {
                bool grounded = g == '7' || g == '0';
                float inset = (1f - Sim.Hazard.Size) * 0.5f;
                tr.localPosition = new Vector2(x + inset, y + (grounded ? 0f : inset));
                Hazard(tr, g, font, mat);
            }
            else if (g == '*')
            {
                tr.localPosition = new Vector2(x + 0.5f, y);
                LetterForm f = LetterForms.Get(startLetter) ?? LetterForms.Get('a');
                Letter(tr, f, font, mat, 0.8f);
                Glyphs.Quad(tr, "Marker", new Vector2(0f, 0.04f), new Vector2(0.9f, 0.08f), Palette.WithAlpha(Palette.Accent, 0.9f), mat, 9);
            }
            else
            {
                // Unknown glyph: show it loudly so it gets fixed.
                tr.localPosition = new Vector2(x + 0.5f, y + 0.5f);
                Glyphs.Quad(tr, "Bad", Vector2.zero, Vector2.one, Palette.WithAlpha(Palette.Danger, 0.5f), mat, 1);
                Glyphs.Text(tr, "Glyph", g.ToString(), Vector2.zero, 1f, Palette.Text, font, 2);
            }
            return go;
        }
    }
}
