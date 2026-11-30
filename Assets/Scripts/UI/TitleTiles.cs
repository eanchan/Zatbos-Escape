using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace LetterPlatformer.UI
{
    /// <summary>
    /// A word spelled out in crossword squares (the game's name on the title screen, "levels" over the level grid).
    /// Spaces become black squares. The squares drop in one after another, then sit with a faint hand-drawn wobble.
    /// </summary>
    public sealed class TitleTiles : MonoBehaviour
    {
        private readonly List<Crossword.Square> _squares = new List<Crossword.Square>();
        private TMP_FontAsset _font;
        private float _size = 96f, _shownAt;
        private string _word = "";

        public void Init(TMP_FontAsset font) => _font = font;

        public string Word => _word;

        public void Show(string word, float size)
        {
            gameObject.SetActive(true);
            _shownAt = Time.unscaledTime;
            if (word == _word && Mathf.Approximately(size, _size)) return;
            _word = word;
            _size = size;
            foreach (var s in _squares) Destroy(s.Rect.gameObject);
            _squares.Clear();
            float step = size + 4f, x0 = -(word.Length - 1) * step * 0.5f;
            int clue = 0;
            for (int i = 0; i < word.Length; i++)
            {
                Crossword.Square s = Crossword.Make(transform, "Tile " + word[i], size, _font);
                s.Rect.anchoredPosition = new Vector2(x0 + i * step, 0f);
                bool gap = word[i] == ' ';
                Crossword.SetFilled(s, gap);
                s.Letter.text = gap ? "" : word[i].ToString();
                // The letters with characters (z a t b o) are drawn as the characters themselves.
                if (!gap && (word.IndexOf(' ') < 0 || i < word.IndexOf(' ')) && word.StartsWith("zatbo") && "zatbo".IndexOf(word[i]) >= 0 && TitleParade.ArtIn(s.Rect, word[i], size * 0.62f) != null) s.Letter.text = "";
                bool wordStart = !gap && (i == 0 || word[i - 1] == ' ');
                s.Number.text = wordStart ? (++clue).ToString() : "";
                s.Rect.gameObject.AddComponent<CanvasGroup>();
                _squares.Add(s);
            }
        }

        public void Hide() => gameObject.SetActive(false);

        private void Update()
        {
            float t = Time.unscaledTime - _shownAt;
            for (int i = 0; i < _squares.Count; i++)
            {
                // Drop in (staggered), then a slow tilt so the paper feels hand-placed.
                float k = Mathf.Clamp01((t - i * 0.045f) / 0.35f);
                float ease = 1f - Mathf.Pow(1f - k, 3f);
                RectTransform r = _squares[i].Rect;
                Vector2 p = r.anchoredPosition;
                p.y = (1f - ease) * 60f;
                r.anchoredPosition = p;
                r.localScale = Vector3.one * Mathf.Lerp(0.6f, 1f, ease);
                float wob = Mathf.Sin(Time.unscaledTime * 1.3f + i * 1.7f) * 1.6f;
                r.localRotation = Quaternion.Euler(0f, 0f, wob + (1f - ease) * 12f * ((i & 1) == 0 ? 1f : -1f));
                r.GetComponent<CanvasGroup>().alpha = ease;
            }
        }
    }
}
