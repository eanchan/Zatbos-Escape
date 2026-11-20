using TMPro;
using UnityEngine;

namespace LetterPlatformer.Game
{
    /// <summary>Shared prototype visuals: a 1x1-unit white quad sprite and world-space TMP glyphs.</summary>
    public static class Glyphs
    {
        private static Sprite _square;

        public static Sprite Square
        {
            get
            {
                if (_square != null) return _square;
                var tex = new Texture2D(4, 4, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, name = "WhiteSquare" };
                var px = new Color32[16];
                for (int i = 0; i < px.Length; i++) px[i] = new Color32(255, 255, 255, 255);
                tex.SetPixels32(px);
                tex.Apply();
                _square = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f);
                _square.name = "WhiteSquare";
                return _square;
            }
        }

        public static SpriteRenderer Quad(Transform parent, string name, Vector2 center, Vector2 size, Color color, Material mat, int order = 0)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = center;
            go.transform.localScale = new Vector3(size.x, size.y, 1f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = Square;
            if (mat != null) sr.sharedMaterial = mat;
            sr.color = color;
            sr.sortingOrder = order;
            return sr;
        }

        /// <summary>A centred world-space glyph roughly <paramref name="height"/> units tall (line height).</summary>
        public static TextMeshPro Text(Transform parent, string name, string text, Vector2 center, float height, Color color,
            TMP_FontAsset font, int order = 5)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = center;
            var t = go.AddComponent<TextMeshPro>();
            if (font != null) t.font = font;
            t.text = text;
            t.fontSize = height * 10f;
            t.color = color;
            t.alignment = TextAlignmentOptions.Center;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.rectTransform.sizeDelta = new Vector2(40f, height * 2f);
            t.sortingOrder = order;
            return t;
        }

        /// <summary>Scale and place a single-glyph text so its visible ink fills <paramref name="box"/> (height-first).</summary>
        public static void FitInk(TextMeshPro t, Vector2 boxCenter, Vector2 boxSize)
        {
            t.transform.localScale = Vector3.one;
            t.ForceMeshUpdate();
            Bounds b = t.textBounds;
            if (b.size.y < 1e-4f) return;
            float s = Mathf.Min(boxSize.y / b.size.y, boxSize.x * 1.6f / Mathf.Max(b.size.x, 1e-4f));
            t.transform.localScale = new Vector3(s, s, 1f);
            t.transform.localPosition = (Vector3)(boxCenter - (Vector2)b.center * s);
        }
    }
}
