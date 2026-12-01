using LetterPlatformer.Core;
using LetterPlatformer.Sim;
using TMPro;
using UnityEngine;

namespace LetterPlatformer.Game
{
    /// <summary>
    /// Visuals for one cell, shared by the game (<see cref="LevelView"/>) and the level editor so both look the same.
    /// Uses the artist's tiles in <c>Resources/Tiles</c> (one 450px canvas per cell); a tile that joins up with its
    /// neighbours has a version per open edge, named by which edges are ends: <c>water_l-t-</c> is a pool's top-left
    /// corner (l, r, t, b = this cell is the left / right / top / bottom end). Falls back to plain shapes without art.
    /// Also the editor-only markers for things that move in play (start, crates, hazards).
    /// </summary>
    public static class TileArt
    {
        public struct Built
        {
            public GameObject Root;
            public Transform Plate;   // animated by LevelView (pressed / up): see PressPlate
            public Transform Exit;    // pulses
            public Component Caret;   // updraft: a drifting caret (TextMeshPro), or the art (SpriteRenderer) dimmed when blocked
            public Transform Ghost;   // station: the ghost letter, bobbing
            public Transform Coil;    // spring: the coil, bounces when used
            public ArtRig Pickup;     // shift pickup: greyed out while you're a capital (it can't take you)
        }

        private static readonly System.Collections.Generic.Dictionary<string, Sprite> Sprites =
            new System.Collections.Generic.Dictionary<string, Sprite>();

        /// <summary>The artist's tile <paramref name="name"/>, or null.</summary>
        public static Sprite Tile(string name)
        {
            if (Sprites.TryGetValue(name, out Sprite s)) return s;
            return Sprites[name] = Resources.Load<Sprite>("Tiles/" + name);
        }

        /// <summary>A one-cell sprite (the canvas is one unit), centred.</summary>
        public static SpriteRenderer SpriteAt(Transform parent, string name, Sprite sprite, Vector2 center, Color color, Material mat,
            int order, float scale = 1f)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = center;
            go.transform.localScale = new Vector3(scale, scale, 1f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            if (mat != null) sr.sharedMaterial = mat;
            sr.color = color;
            sr.sortingOrder = order;
            return sr;
        }

        /// <summary>A sprite repeated across <paramref name="size"/> units (the paper behind a screen).</summary>
        public static SpriteRenderer Tiled(Transform parent, string name, Sprite sprite, Vector2 center, Vector2 size, Color color,
            Material mat, int order)
        {
            SpriteRenderer sr = SpriteAt(parent, name, sprite, center, color, mat, order);
            sr.drawMode = SpriteDrawMode.Tiled;
            sr.tileMode = SpriteTileMode.Continuous;
            sr.size = size;
            return sr;
        }

        /// <summary>The play field's paper behind one screen (the artist's texture, or plain white).</summary>
        public static void Paper(Transform parent, Vector2 center, Vector2 size, Material mat, int order = -10)
        {
            Sprite paper = Tile("clear");
            if (paper != null) Tiled(parent, "Paper", paper, center, size, Color.white, mat, order);
            else Glyphs.Quad(parent, "Backdrop", center, size, Palette.Field, mat, order);
        }

        /// <summary>Show a plate pressed or up (<see cref="Built.Plate"/>).</summary>
        public static void PressPlate(Transform plate, Vector2Int cell, bool down)
        {
            if (plate.name == "Button")
            {
                plate.localPosition = new Vector3(cell.x + 0.5f, cell.y + 0.5f - (down ? 0.12f : 0f), 0f);
                return;
            }
            plate.localScale = new Vector3(0.9f, down ? 0.08f : 0.2f, 1f);
            plate.localPosition = new Vector3(cell.x + 0.5f, cell.y + (down ? 0.04f : 0.1f), 0f);
        }

        /// <param name="near">the tile at a cell (for joining up with neighbours); null draws the cell on its own.</param>
        public static Built Build(Transform parent, TileType t, char glyph, int x, int y, System.Func<int, int, TileType> near,
            bool doorsOpen, TMP_FontAsset font, Material mat, int channel = 0)
        {
            var built = new Built();
            if (t == TileType.Empty) return built;
            var go = new GameObject($"{t} {x},{y}");
            go.transform.SetParent(parent, false);
            built.Root = go;
            Transform tr = go.transform;
            var center = new Vector2(x + 0.5f, y + 0.5f);
            bool Same(int dx, int dy) => near != null && near(x + dx, y + dy) == t;
            string lr = (Same(-1, 0) ? "-" : "l") + (Same(1, 0) ? "-" : "r");
            string tb = (Same(0, 1) ? "-" : "t") + (Same(0, -1) ? "-" : "b");
            bool waterSurface = !Same(0, 1);
            Sprite art;
            switch (t)
            {
                case TileType.Solid when (art = Tile("solid")) != null:
                    SpriteAt(tr, "Wall", art, center, Color.white, mat, 0);
                    break;
                case TileType.Overhang when (art = Tile("lowceiling_" + lr)) != null:
                    Flipbook.Add(SpriteAt(tr, "Low ceiling", art, center, Color.white, mat, 0), new[] { art, Tile("lowceiling_" + lr + "_f2") ?? art });
                    break;
                case TileType.Cracked when (art = Tile("cracked_f1")) != null:
                    Flipbook.Add(SpriteAt(tr, "Cracked", art, center, Color.white, mat, 0), new[] { art, Tile("cracked_f2") ?? art });
                    Cracks(tr, x, y, mat);
                    break;
                case TileType.Bridge when (art = Tile("bridge_" + lr)) != null:
                    Jitter.Add(SpriteAt(tr, "Bridge", art, center, Color.white, mat, 0), new Vector2(0f, 0.006f), 0f, 0f); // all in step, so the joins stay lined up
                    break;
                case TileType.Spring when (art = Tile("spring_base")) != null:
                    SpriteAt(tr, "Base", art, center, Color.white, mat, 1);
                    if (Tile("spring_coil") != null) built.Coil = SpriteAt(tr, "Coil", Tile("spring_coil"), center, Color.white, mat, 2).transform;
                    break;
                case TileType.Updraft when (art = Tile("updraft_" + tb)) != null:
                    built.Caret = SpriteAt(tr, "Updraft", art, center, Color.white, mat, -1);
                    Flipbook.Add((SpriteRenderer)built.Caret, new[] { art, Tile("updraft_" + tb + "_f2") ?? art });
                    break;
                case TileType.Water when (art = Tile("water_" + lr + tb)) != null:
                    Glyphs.Quad(tr, "Water", center, Vector2.one, Palette.WithAlpha(Palette.Water, 0.15f), mat, 9);
                    SpriteAt(tr, "Waves", art, center, new Color(1f, 1f, 1f, 0.6f), mat, 9);
                    break;
                case TileType.Plate when (art = Tile("switch_base")) != null:
                {
                    // A chunky button in its wire's colour with a soft aura, so you can see what it'll unlock.
                    Color pc = Palette.ForChannel(channel);
                    if (Tile("glow") != null)
                        SpriteAt(tr, "Aura", Tile("glow"), center + new Vector2(0f, -0.28f), Palette.WithAlpha(pc, 0.9f), mat, 0, 1.4f);
                    SpriteAt(tr, "Base", art, center, Color.Lerp(pc, Color.black, 0.25f), mat, 1);
                    if (Tile("switch_button") != null)
                    {
                        var button = new GameObject("Button").transform;
                        button.SetParent(tr, false);
                        button.localPosition = center;
                        // The art's button is a thin strip (0.10..0.20 up the cell): stretch it taller from its bottom.
                        const float tall = 2.2f;
                        // A solid block of the wire's colour under the drawn outline, so the colour really reads.
                        Glyphs.Quad(button, "Fill", new Vector2(-0.006f, -0.29f), new Vector2(0.74f, 0.2f), pc, mat, 2);
                        SpriteRenderer b = SpriteAt(button, "Art", Tile("switch_button"), new Vector2(0f, 0.398f * (tall - 1f)), Color.Lerp(pc, Color.black, 0.5f), mat, 3);
                        b.transform.localScale = new Vector3(1f, tall, 1f);
                        built.Plate = button;
                    }
                    break;
                }
                case TileType.Door when (art = Tile("door_open_" + tb)) != null:
                    {
                        // Same colour as the plates that open it. Shut: the whole door drawn solid on a tint of that
                        // colour, with a padlock; open: just a see-through ghost of it.
                        Color wire = Palette.ForChannel(channel);
                        if (doorsOpen)
                        {
                            SpriteAt(tr, "Door", art, center, Palette.WithAlpha(wire, 0.22f), mat, 1);
                            break;
                        }
                        Glyphs.Quad(tr, "Fill", center, Vector2.one, Palette.WithAlpha(Color.Lerp(wire, Color.white, 0.35f), 0.55f), mat, 0);
                        SpriteAt(tr, "Door", art, center, Color.Lerp(wire, Color.black, 0.35f), mat, 1);
                        bool bottom = !Same(0, -1);
                        if (bottom && Tile("lock") != null)
                        {
                            SpriteAt(tr, "Lock plate", Tile("lock"), center + new Vector2(0f, 0.02f), Color.white, mat, 2, 0.62f);
                            SpriteAt(tr, "Lock", Tile("lock"), center + new Vector2(0f, 0.02f), Color.Lerp(wire, Color.black, 0.5f), mat, 3, 0.5f);
                        }
                        break;
                    }
                case TileType.Exit when (art = Tile("exit")) != null:
                    built.Exit = SpriteAt(tr, "Exit", art, center, Color.white, mat, 4).transform;
                    break;
                case TileType.Station when CharacterArt.Has(CharacterArt.KeyFor(glyph)):
                    // A ghost of the letter you'd become: see-through, bobbing; used up when you take it.
                    var holder = new GameObject("Ghost").transform;
                    holder.SetParent(tr, false);
                    ArtRig ghost = CharacterArt.Build(holder, CharacterArt.GreyPrefix + CharacterArt.KeyFor(glyph), mat, 4);
                    ghost.Fit(center + new Vector2(0f, -0.08f), Vector2.one * 0.62f);
                    ghost.SetColor(new Color(1f, 1f, 1f, 0.85f));
                    built.Ghost = holder;
                    break;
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
                    built.Caret = Glyphs.Text(tr, "Caret", "^", center, 0.8f, Palette.WithAlpha(Palette.Updraft, 0.35f), font, 0);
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
                    Glyphs.Quad(tr, "Door", center, doorsOpen ? new Vector2(0.5f, 1f) : Vector2.one, Palette.WithAlpha(dc, doorsOpen ? 0.15f : 1f), mat, 1);
                    if (channel != 0) Glyphs.Quad(tr, "Wire", new Vector2(center.x, y + 0.05f), new Vector2(0.9f, 0.1f), Palette.ForChannel(channel), mat, 2);
                    break;
                case TileType.Exit:
                    built.Exit = Glyphs.Text(tr, "Glyph", ">", center, 1.2f, Palette.Exit, font, 4).transform;
                    break;
                case TileType.Pickup:
                    ArtRig key = CharacterArt.Build(tr, CharacterArt.ShiftKey, mat, 4);
                    if (key != null)
                    {
                        key.Fit(center, Vector2.one * 0.8f);
                        built.Pickup = key;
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

        // One crack pattern for every cracked cell, in cell units (it may repeat from cell to cell): a long squiggle top
        // to bottom with a branch out each side, and short ones just coming in from the edges.
        private static Vector2[][] _crackLines;

        private static Vector2[][] CrackLines => _crackLines ??= MakeCracks();

        private static Vector2[][] MakeCracks()
        {
            var rng = new System.Random(7);
            float J(float a) => ((float)rng.NextDouble() - 0.5f) * 2f * a;
            Vector2[] Squiggle(Vector2 from, Vector2 to, int n, float wobble)
            {
                var pts = new Vector2[n + 1];
                Vector2 d = to - from, side = new Vector2(-d.y, d.x).normalized;
                for (int i = 0; i <= n; i++)
                {
                    float k = i / (float)n;
                    pts[i] = from + d * k + (i == 0 || i == n ? Vector2.zero : side * J(wobble));
                }
                return pts;
            }
            Vector2[] main = Squiggle(new Vector2(0.42f, 1f), new Vector2(0.52f, 0f), 9, 0.07f);
            return new[]
            {
                main,
                Squiggle(main[3], new Vector2(1f, 0.55f), 5, 0.05f),
                Squiggle(main[6], new Vector2(0f, 0.3f), 5, 0.05f),
                Squiggle(main[5], new Vector2(0.72f, 0.36f), 3, 0.03f),
                // Short ones from the edges.
                Squiggle(new Vector2(0f, 0.82f), new Vector2(0.2f, 0.74f), 3, 0.03f),
                Squiggle(new Vector2(1f, 0.9f), new Vector2(0.84f, 0.8f), 3, 0.03f),
                Squiggle(new Vector2(0.15f, 0f), new Vector2(0.24f, 0.17f), 3, 0.03f),
                Squiggle(new Vector2(0.86f, 1f), new Vector2(0.78f, 0.86f), 2, 0.02f),
                Squiggle(new Vector2(1f, 0.16f), new Vector2(0.86f, 0.1f), 3, 0.03f),
                Squiggle(new Vector2(0.08f, 1f), new Vector2(0.14f, 0.88f), 2, 0.02f),
            };
        }

        /// <summary>Light crack lines right across a cracked cell.</summary>
        private static void Cracks(Transform tr, int x, int y, Material mat)
        {
            var ink = new Color(0.13f, 0.13f, 0.15f, 0.4f);
            var o = new Vector2(x, y);
            foreach (Vector2[] line in CrackLines)
                for (int i = 0; i + 1 < line.Length; i++)
                {
                    Vector2 p = o + line[i], q = o + line[i + 1], d = q - p;
                    SpriteRenderer seg = Glyphs.Quad(tr, "Crack", (p + q) * 0.5f, new Vector2(0.03f, d.magnitude + 0.015f), ink, mat, 1);
                    seg.transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg - 90f);
                }
        }

        /// <summary>The start spot's squiggle, centred on its cell at <paramref name="cellCenter"/>.</summary>
        public static void StartMark(Transform t, Vector2 cellCenter, Material mat, int order = 9)
        {
            Sprite art = Tile("start");
            if (art != null) SpriteAt(t, "Start", art, cellCenter, Color.white, mat, order);
            else Glyphs.Quad(t, "Marker", new Vector2(cellCenter.x, cellCenter.y - 0.46f), new Vector2(0.9f, 0.08f), Palette.WithAlpha(Palette.Accent, 0.9f), mat, order);
        }

        /// <summary>A crate's look, as children of <paramref name="t"/> (origin = bottom-left of the crate).</summary>
        public static void Crate(Transform t, TMP_FontAsset font, Material mat, int order = 2)
        {
            Sprite art = Tile("crate_f1");
            if (art != null)
            {
                Flipbook.Add(SpriteAt(t, "Crate", art, new Vector2(0.5f, 0.5f), Color.white, mat, order), new[] { art, Tile("crate_f2") ?? art });
                return;
            }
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
        public static GameObject ForGlyph(Transform parent, char g, int x, int y, System.Func<int, int, TileType> near, char startLetter,
            TMP_FontAsset font, Material mat, int channel = 0)
        {
            if (g == '.') return null;
            TileType t = Legend.TileOf(g);
            if (t != TileType.Empty) return Build(parent, t, g, x, y, near, false, font, mat, channel).Root;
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
                StartMark(tr, new Vector2(0f, 0.5f), mat);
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
