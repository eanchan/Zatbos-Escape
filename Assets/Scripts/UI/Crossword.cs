using LetterPlatformer.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LetterPlatformer.UI
{
    /// <summary>
    /// Crossword squares for the menus, drawn with Nami's paper (<c>Tiles/clear</c>) and hatched (<c>Tiles/solid</c>)
    /// cells: a letter in the middle, a little clue number in the corner, or a filled black square.
    /// </summary>
    public static class Crossword
    {
        public static readonly Color Ink = new Color(0.13f, 0.13f, 0.15f);
        /// <summary>The selected square / row: crossword-app yellow.</summary>
        public static readonly Color Selected = new Color(1f, 0.86f, 0.42f);

        public sealed class Square
        {
            public RectTransform Rect;
            public Image Paper;
            public TextMeshProUGUI Letter, Number;
            public Image Outline;
        }

        private static Sprite _clear, _solid;

        public static Square Make(Transform parent, string name, float size, TMP_FontAsset font)
        {
            if (_clear == null) _clear = Resources.Load<Sprite>("Tiles/clear");
            if (_solid == null) _solid = Resources.Load<Sprite>("Tiles/solid");
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var s = new Square { Rect = (RectTransform)go.transform };
            s.Rect.sizeDelta = new Vector2(size, size);

            // A thin ink frame behind the paper, so neighbouring squares read as a grid.
            s.Outline = Child(s.Rect, "Frame", size + 6f).gameObject.AddComponent<Image>();
            s.Outline.color = Ink;
            s.Outline.raycastTarget = false;
            s.Paper = Child(s.Rect, "Paper", size).gameObject.AddComponent<Image>();
            s.Paper.sprite = _clear;
            s.Paper.color = _clear != null ? Color.white : Palette.Field;
            s.Paper.raycastTarget = false;

            s.Letter = Text(s.Rect, "Letter", font, size * 0.62f, TextAlignmentOptions.Center, size);
            s.Number = Text(s.Rect, "Number", font, size * 0.2f, TextAlignmentOptions.TopLeft, size);
            s.Number.margin = new Vector4(size * 0.07f, size * 0.04f, 0f, 0f);
            return s;
        }

        /// <summary>Paper square (false) or filled black square (true).</summary>
        public static void SetFilled(Square s, bool filled)
        {
            s.Paper.sprite = filled ? (_solid != null ? _solid : null) : _clear;
            s.Paper.color = filled ? (_solid != null ? new Color(0.55f, 0.55f, 0.58f) : Ink) : Color.white;
            s.Letter.enabled = !filled;
        }

        private static RectTransform Child(RectTransform parent, string name, float size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.sizeDelta = new Vector2(size, size);
            return rt;
        }

        private static TextMeshProUGUI Text(RectTransform parent, string name, TMP_FontAsset font, float fontSize, TextAlignmentOptions align, float box)
        {
            var t = Child(parent, name, box).gameObject.AddComponent<TextMeshProUGUI>();
            t.font = font;
            t.fontSize = fontSize;
            t.color = Ink;
            t.alignment = align;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.raycastTarget = false;
            return t;
        }
    }
}
