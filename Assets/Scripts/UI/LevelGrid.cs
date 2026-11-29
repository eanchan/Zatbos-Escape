using System;
using System.Collections.Generic;
using LetterPlatformer.Audio;
using LetterPlatformer.Core;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace LetterPlatformer.UI
{
    /// <summary>
    /// Level select as a crossword: one square per level with its number in the corner and its starting letter in the
    /// middle. Locked levels are black squares; finished ones are inked in (dark letters), unfinished ones pencilled
    /// (grey). Like a crossword app, the selected square is yellow and its row pale blue. Arrows/WASD (or the mouse) move,
    /// Enter/click plays, Esc goes back. The selected level's title and best run show underneath, like a clue.
    /// </summary>
    public sealed class LevelGrid : MonoBehaviour
    {
        public sealed class Entry
        {
            public string Title;
            public char Letter;
            public bool Unlocked, Done;
            /// <summary>"2 shifts  0:10", or "" if not finished.</summary>
            public string Best;
        }

        public Action<int> OnPlay;
        public Action OnBack;
        public int Selected { get; private set; }
        public bool Visible => gameObject.activeSelf;

        private const int Columns = 8;
        private const float Size = 104f, Gap = 6f;
        private static readonly Color SelectedCell = new Color(1f, 0.86f, 0.42f);
        private static readonly Color SelectedRow = new Color(0.8f, 0.88f, 1f);
        private static readonly Color InkedIn = new Color(0.12f, 0.16f, 0.42f);
        private static readonly Color Pencil = new Color(0.55f, 0.56f, 0.6f);

        private readonly List<Crossword.Square> _squares = new List<Crossword.Square>();
        private List<Entry> _entries = new List<Entry>();
        private TMP_FontAsset _font;
        private TextMeshProUGUI _clue, _back;
        private float _shownAt;

        public void Init(TMP_FontAsset font)
        {
            _font = font;
            _clue = Label("Clue", 40f, Palette.Text);
            _back = Label("Back", 30f, Palette.WithAlpha(Palette.Text, 0.55f));
            _back.text = "back  (esc)";
            ((RectTransform)_back.transform).sizeDelta = new Vector2(320f, 48f);
            gameObject.SetActive(false);
        }

        private TextMeshProUGUI Label(string name, float size, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(transform, false);
            var t = go.AddComponent<TextMeshProUGUI>();
            t.font = _font;
            t.fontSize = size;
            t.color = color;
            t.alignment = TextAlignmentOptions.Center;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.raycastTarget = false;
            ((RectTransform)go.transform).sizeDelta = new Vector2(1400f, size * 1.6f);
            return t;
        }

        public void Show(List<Entry> entries, int selected)
        {
            _entries = entries;
            gameObject.SetActive(true);
            _shownAt = Time.unscaledTime;
            while (_squares.Count < entries.Count)
            {
                Crossword.Square s = Crossword.Make(transform, "Level " + (_squares.Count + 1), Size, _font);
                _squares.Add(s);
            }
            int rows = Mathf.CeilToInt(entries.Count / (float)Columns);
            float step = Size + Gap;
            float x0 = -(Columns - 1) * step * 0.5f, y0 = (rows - 1) * step * 0.5f;
            for (int i = 0; i < _squares.Count; i++)
            {
                Crossword.Square s = _squares[i];
                bool on = i < entries.Count;
                s.Rect.gameObject.SetActive(on);
                if (!on) continue;
                s.Rect.anchoredPosition = new Vector2(x0 + (i % Columns) * step, y0 - (i / Columns) * step);
                Entry e = entries[i];
                Crossword.SetFilled(s, !e.Unlocked);
                s.Number.text = (i + 1).ToString();
                s.Number.color = e.Unlocked ? Crossword.Ink : new Color(0.95f, 0.95f, 0.95f, 0.8f);
                s.Number.enabled = true;
                s.Letter.text = e.Unlocked ? e.Letter.ToString() : "";
                s.Letter.color = e.Done ? InkedIn : Pencil;
            }
            float bottom = y0 - (rows - 1) * step - Size * 0.5f;
            ((RectTransform)_clue.transform).anchoredPosition = new Vector2(0f, bottom - 60f);
            ((RectTransform)_back.transform).anchoredPosition = new Vector2(0f, bottom - 125f);
            Select(Mathf.Clamp(selected, 0, entries.Count - 1), false);
        }

        public void Hide() => gameObject.SetActive(false);

        private void Select(int i, bool sound = true)
        {
            if (i < 0 || i >= _entries.Count) return;
            if (sound && i != Selected) AudioService.Play(SfxId.UiClick, 0.4f, 0f);
            Selected = i;
            Entry e = _entries[i];
            string accent = ColorUtility.ToHtmlStringRGB(Palette.Accent);
            _clue.text = e.Unlocked
                ? $"<color=#{accent}>{i + 1} across</color>   {e.Title}" + (e.Best.Length > 0 ? $"   <alpha=#88><size=70%>{e.Best}</size>" : "")
                : $"<alpha=#88>{i + 1}   locked: finish {i} first";
            for (int j = 0; j < _entries.Count; j++)
            {
                if (!_entries[j].Unlocked) continue;
                _squares[j].Paper.color = j == i ? SelectedCell : j / Columns == i / Columns ? SelectedRow : Color.white;
            }
        }

        private void Update()
        {
            if (_entries.Count == 0) return;
            Keyboard kb = Keyboard.current;
            Gamepad pad = Gamepad.current;
            bool P(Key a, Key b) => kb != null && (kb[a].wasPressedThisFrame || kb[b].wasPressedThisFrame);
            int n = _entries.Count;
            if (P(Key.LeftArrow, Key.A) || (pad != null && pad.dpad.left.wasPressedThisFrame)) Select((Selected - 1 + n) % n);
            if (P(Key.RightArrow, Key.D) || (pad != null && pad.dpad.right.wasPressedThisFrame)) Select((Selected + 1) % n);
            if (P(Key.UpArrow, Key.W) || (pad != null && pad.dpad.up.wasPressedThisFrame)) Select(Selected - Columns >= 0 ? Selected - Columns : Selected);
            if (P(Key.DownArrow, Key.S) || (pad != null && pad.dpad.down.wasPressedThisFrame)) Select(Mathf.Min(n - 1, Selected + Columns));

            int hovered = -1;
            bool overBack = false;
            Mouse mouse = Mouse.current;
            if (mouse != null)
            {
                Vector2 pos = mouse.position.ReadValue();
                for (int i = 0; i < n; i++)
                    if (RectTransformUtility.RectangleContainsScreenPoint(_squares[i].Rect, pos, null)) hovered = i;
                overBack = RectTransformUtility.RectangleContainsScreenPoint((RectTransform)_back.transform, pos, null);
                if (hovered >= 0 && hovered != Selected && mouse.delta.ReadValue().sqrMagnitude > 0f) Select(hovered);
            }
            _back.color = Palette.WithAlpha(Palette.Text, overBack ? 1f : 0.55f);

            for (int i = 0; i < n; i++)
            {
                // Squares fill in row by row when the grid opens.
                float k = Mathf.Clamp01((Time.unscaledTime - _shownAt - (i % Columns + i / Columns) * 0.025f) / 0.25f);
                float sc = Mathf.Lerp(0.5f, 1f, 1f - (1f - k) * (1f - k)) * (i == Selected ? 1.06f : 1f);
                _squares[i].Rect.localScale = new Vector3(sc, sc, 1f);
            }

            if (Time.unscaledTime - _shownAt < 0.15f) return; // ignore the press that opened the grid
            bool click = mouse != null && mouse.leftButton.wasPressedThisFrame;
            if (P(Key.Enter, Key.Space) || (pad != null && pad.buttonSouth.wasPressedThisFrame) || (click && hovered >= 0))
            {
                if (click && hovered >= 0) Selected = hovered;
                if (_entries[Selected].Unlocked)
                {
                    AudioService.Play(SfxId.UiClick, 0.8f, 0f);
                    OnPlay?.Invoke(Selected);
                }
            }
            else if ((kb != null && kb.escapeKey.wasPressedThisFrame) || (pad != null && pad.buttonEast.wasPressedThisFrame) || (click && overBack))
                OnBack?.Invoke();
        }
    }
}
