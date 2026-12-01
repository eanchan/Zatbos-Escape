using System.Collections.Generic;
using UnityEngine;

namespace LetterPlatformer.Game
{
    /// <summary>
    /// The artist's layered pixel art in <c>Resources/Art/&lt;key&gt;/&lt;index&gt;_&lt;name&gt;.png</c> (index 0 is the front
    /// layer; all layers share one 450×450 canvas). Keys are a lower-case letter, <c>upper_&lt;letter&gt;</c> for a capital,
    /// a digit, or <see cref="ShiftKey"/>. A layer can have animation frames, <c>&lt;index&gt;_&lt;name&gt;_f1.png</c>,
    /// <c>_f2.png</c>...: <see cref="ArtRig"/> plays them in <see cref="ArtRig.Rhythm"/> (a number gnashing its teeth).
    /// Each layer gets two "boiled" frames made at load (the outline wobbles by one art pixel) that <see cref="ArtRig"/>
    /// flips between, so the art jitters like a hand-drawn animation. Anything without art falls back to TMP glyphs.
    /// </summary>
    public static class CharacterArt
    {
        public const string ShiftKey = "shift";
        /// <summary>Canvas pixels per art pixel (the art is drawn on a 90×90 grid and saved ×5).</summary>
        public const int ArtPixel = 5;
        /// <summary>Boil: how big (in art pixels) the wobbly regions are, and how far an edge can move.</summary>
        private const float BoilCells = 6f, BoilAmount = 1.2f;

        public sealed class Layer
        {
            public string Name;
            /// <summary>[animation frame][boil frame].</summary>
            public Sprite[][] Frames;
        }

        public sealed class Set
        {
            /// <summary>Front first.</summary>
            public Layer[] Layers;
            /// <summary>Some layer has more than one animation frame.</summary>
            public bool Animated;
            /// <summary>The body's ink in canvas units, centred on the canvas (so -0.5..0.5).</summary>
            public Rect Body;
            /// <summary>The art faces right (pupils drawn on the right of the eyes); this many canvas units moves the
            /// pupils to the mirror spot so it looks left. 0 for art without eyes and pupils.</summary>
            public float LookLeft;
            /// <summary>How far (canvas units) the pupils can move up / down inside the eyes, keeping the margin they're
            /// drawn with on their right.</summary>
            public float LookUp, LookDown;
        }

        private static readonly Dictionary<string, Set> Sets = new Dictionary<string, Set>();

        /// <summary>The art key for a letter or digit glyph, or null. Capitals live in <c>upper_&lt;letter&gt;</c> (on a
        /// case-insensitive disk an "A" folder would clash with "a").</summary>
        public static string KeyFor(char c) =>
            (c >= '0' && c <= '9') || (c >= 'a' && c <= 'z') ? c.ToString() : c >= 'A' && c <= 'Z' ? "upper_" + char.ToLowerInvariant(c) : null;

        /// <summary>Prefix a key with this for a pencil-grey copy of the art (station ghosts).</summary>
        public const string GreyPrefix = "grey/";

        /// <summary>A pencil-grey copy: outlines mid grey, fills lighter, whites stay white.</summary>
        private static Texture2D Greyed(Texture2D src)
        {
            Color32[] px = src.GetPixels32();
            for (int i = 0; i < px.Length; i++)
            {
                Color32 c = px[i];
                float l = (0.3f * c.r + 0.59f * c.g + 0.11f * c.b) / 255f;
                byte g = (byte)(255f * Mathf.Clamp01(0.42f + 0.58f * l + (l < 0.1f ? -0.12f : 0.1f)));
                px[i] = new Color32(g, g, (byte)Mathf.Min(255, g + 6), c.a);
            }
            var t = new Texture2D(src.width, src.height, TextureFormat.RGBA32, false) { name = src.name, filterMode = src.filterMode };
            t.SetPixels32(px);
            t.Apply();
            return t;
        }

        /// <summary>The letters' ink blue, a touch lighter (it read too dark on the paper); other colours untouched.</summary>
        private static Texture2D Brighter(Texture2D src)
        {
            Color32[] px = src.GetPixels32();
            bool any = false;
            for (int i = 0; i < px.Length; i++)
            {
                Color32 c = px[i];
                if (c.a == 0 || c.b < c.r + 50 || c.b < c.g + 50) continue;
                byte Up(byte v) => (byte)Mathf.Min(255f, v * 1.25f + 0.1f * (255f - v * 1.25f));
                px[i] = new Color32(Up(c.r), Up(c.g), Up(c.b), c.a);
                any = true;
            }
            if (!any) return src;
            var t = new Texture2D(src.width, src.height, TextureFormat.RGBA32, false) { name = src.name, filterMode = src.filterMode };
            t.SetPixels32(px);
            t.Apply();
            return t;
        }

        public static bool Has(string key) => key != null && Get(key) != null;

        public static Set Get(string key)
        {
            if (key == null) return null;
            if (Sets.TryGetValue(key, out Set set)) return set;
            bool grey = key.StartsWith(GreyPrefix, System.StringComparison.Ordinal);
            Texture2D[] texs = Resources.LoadAll<Texture2D>("Art/" + (grey ? key.Substring(GreyPrefix.Length) : key));
            if (texs.Length == 0) return Sets[key] = null;
            if (grey) texs = System.Array.ConvertAll(texs, Greyed);
            else if (!char.IsDigit(key[0]) && key != "shift") texs = System.Array.ConvertAll(texs, Brighter);
            System.Array.Sort(texs, (a, b) => string.CompareOrdinal(a.name, b.name));
            // Group animation frames ("1_main_f1", "1_main_f2") into one layer.
            var groups = new List<List<Texture2D>>();
            var names = new List<string>();
            foreach (Texture2D t in texs)
            {
                string stem = t.name;
                int f = stem.LastIndexOf("_f", System.StringComparison.Ordinal);
                if (f > 0 && f + 2 < stem.Length && char.IsDigit(stem[f + 2])) stem = stem.Substring(0, f);
                if (names.Count == 0 || names[names.Count - 1] != stem) { names.Add(stem); groups.Add(new List<Texture2D>()); }
                groups[groups.Count - 1].Add(t);
            }
            set = new Set { Layers = new Layer[groups.Count] };
            RectInt body = default;
            bool haveBody = false;
            for (int i = 0; i < groups.Count; i++)
            {
                string stem = names[i];
                string name = stem.Contains("_") ? stem.Substring(stem.IndexOf('_') + 1) : stem;
                List<Texture2D> g = groups[i];
                var frames = new Sprite[g.Count][];
                for (int k = 0; k < g.Count; k++) frames[k] = new[] { Boiled(g[k], 11 + i * 7 + k * 3), Boiled(g[k], 23 + i * 7 + k * 3) };
                set.Layers[i] = new Layer { Name = name, Frames = frames };
                if (g.Count > 1) set.Animated = true;
                if (name == "body" || name == "main" || (!haveBody && i == groups.Count - 1))
                {
                    body = InkRect(g[0]);
                    haveBody = true;
                }
            }
            float w = texs[0].width, h = texs[0].height;
            Texture2D eyes = System.Array.Find(texs, t => t.name.EndsWith("_eyes"));
            Texture2D pupils = System.Array.Find(texs, t => t.name.EndsWith("_pupils"));
            if (eyes != null && pupils != null)
            {
                // Mirror the pupils inside the eyes: their new left edge is as far from the eyes' left edge as their
                // right edge is now from the eyes' right edge.
                RectInt e = InkRect(eyes), pu = InkRect(pupils);
                set.LookLeft = (e.xMin + e.xMax - pu.xMin - pu.xMax) / w;
                int margin = e.xMax - pu.xMax;
                set.LookUp = Mathf.Max(0, e.yMax - pu.yMax - margin) / h;
                set.LookDown = Mathf.Max(0, pu.yMin - e.yMin - margin) / h;
            }
            set.Body = new Rect(body.x / w - 0.5f, body.y / h - 0.5f, body.width / w, body.height / h);
            return Sets[key] = set;
        }

        /// <summary>Build <paramref name="key"/>'s layers under <paramref name="parent"/>; null if it has no art.</summary>
        public static ArtRig Build(Transform parent, string key, Material mat, int order)
        {
            Set set = Get(key);
            if (set == null) return null;
            var go = new GameObject("Art " + key);
            go.transform.SetParent(parent, false);
            var rig = go.AddComponent<ArtRig>();
            rig.Init(set, mat, order);
            return rig;
        }

        private static RectInt InkRect(Texture2D t)
        {
            Color32[] px = t.GetPixels32();
            int w = t.width, h = t.height, x0 = w, y0 = h, x1 = -1, y1 = -1;
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                if (px[y * w + x].a < 8) continue;
                if (x < x0) x0 = x;
                if (x > x1) x1 = x;
                if (y < y0) y0 = y;
                if (y > y1) y1 = y;
            }
            return x1 < 0 ? new RectInt(0, 0, w, h) : new RectInt(x0, y0, x1 - x0 + 1, y1 - y0 + 1);
        }

        /// <summary>A copy of <paramref name="src"/> with each art pixel pulled from a neighbour by a smooth noise field,
        /// so outlines wobble a pixel here and there but the art stays crisp.</summary>
        private static Sprite Boiled(Texture2D src, int seed)
        {
            int w = src.width, h = src.height, cw = w / ArtPixel, ch = h / ArtPixel;
            Color32[] from = src.GetPixels32();
            var to = new Color32[from.Length];
            var shift = new Vector2Int[cw * ch];
            for (int cy = 0; cy < ch; cy++)
            for (int cx = 0; cx < cw; cx++)
                shift[cy * cw + cx] = new Vector2Int(
                    Mathf.RoundToInt(Noise(cx / BoilCells, cy / BoilCells, seed) * BoilAmount),
                    Mathf.RoundToInt(Noise(cx / BoilCells, cy / BoilCells, seed + 101) * BoilAmount));
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int cx = Mathf.Min(x / ArtPixel, cw - 1), cy = Mathf.Min(y / ArtPixel, ch - 1);
                Vector2Int s = shift[cy * cw + cx];
                int sx = x + s.x * ArtPixel, sy = y + s.y * ArtPixel;
                to[y * w + x] = sx < 0 || sy < 0 || sx >= w || sy >= h ? default : from[sy * w + sx];
            }
            // Smooth filtering + mipmaps: on screen the art is smaller than its pixels, and point sampling would speckle it.
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, true) { filterMode = FilterMode.Trilinear, anisoLevel = 0, wrapMode = TextureWrapMode.Clamp, name = src.name + " boil" };
            tex.SetPixels32(to);
            tex.Apply(true, true);
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), w, 0, SpriteMeshType.FullRect);
        }

        /// <summary>Unity's Perlin noise, re-centred to about -1..1; each seed reads a different patch of it.</summary>
        private static float Noise(float x, float y, int seed) => Mathf.PerlinNoise(x + seed * 17.31f, y + seed * 7.13f) * 2f - 1f;
    }
}
