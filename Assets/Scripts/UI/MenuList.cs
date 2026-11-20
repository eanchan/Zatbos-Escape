using System;
using System.Collections.Generic;
using LetterPlatformer.Audio;
using LetterPlatformer.Core;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace LetterPlatformer.UI
{
    /// <summary>
    /// A vertical text menu: W/S or arrows (or mouse hover) to move, Enter/Space/click to choose, A/D or arrows to
    /// adjust sliders/toggles, Esc to go back. Built at runtime from <see cref="Item"/>s; works while paused.
    /// </summary>
    public sealed class MenuList : MonoBehaviour
    {
        public sealed class Item
        {
            public Func<string> Label;
            public Action Confirm;
            /// <summary>Left/right adjust (-1 / +1). Null for plain buttons.</summary>
            public Action<int> Adjust;
        }

        [SerializeField] private TMP_FontAsset font;
        [SerializeField] private float fontSize = 44f;
        [SerializeField] private float spacing = 66f;
        [SerializeField] private float width = 900f;

        private readonly List<Item> _items = new List<Item>();
        private readonly List<TMP_Text> _texts = new List<TMP_Text>();
        private InputAction _up, _down, _left, _right, _confirm, _back, _click;
        private int _index;
        private float _shownAt;

        public void Configure(TMP_FontAsset f, float size, float lineSpacing, float lineWidth = 900f)
        {
            font = f;
            fontSize = size;
            spacing = lineSpacing;
            width = lineWidth;
            foreach (var t in _texts) if (t != null) Destroy(t.gameObject);
            _texts.Clear();
        }

        public bool Visible { get; private set; }
        public int SelectedIndex => _index;
        public int Count => _items.Count;
        public Action OnBack;
        /// <summary>Item selected the next time the menu is shown (then resets to 0).</summary>
        public int StartIndex;
        public string LabelAt(int i) => _items[i].Label();

        private void Awake()
        {
            _up = Make("<Keyboard>/w", "<Keyboard>/upArrow", "<Gamepad>/dpad/up");
            _down = Make("<Keyboard>/s", "<Keyboard>/downArrow", "<Gamepad>/dpad/down");
            _left = Make("<Keyboard>/a", "<Keyboard>/leftArrow", "<Gamepad>/dpad/left");
            _right = Make("<Keyboard>/d", "<Keyboard>/rightArrow", "<Gamepad>/dpad/right");
            _confirm = Make("<Keyboard>/enter", "<Keyboard>/space", "<Gamepad>/buttonSouth");
            _back = Make("<Keyboard>/escape", "<Gamepad>/buttonEast");
            _click = Make("<Mouse>/leftButton");
            Show(false);
        }

        private static InputAction Make(params string[] paths)
        {
            var a = new InputAction(type: InputActionType.Button);
            foreach (string p in paths) a.AddBinding(p);
            return a;
        }

        private IEnumerable<InputAction> All() => new[] { _up, _down, _left, _right, _confirm, _back, _click };

        private void OnEnable() { foreach (var a in All()) a.Enable(); }
        private void OnDisable() { foreach (var a in All()) a.Disable(); }
        private void OnDestroy() { foreach (var a in All()) a.Dispose(); }

        public void SetItems(IEnumerable<Item> items)
        {
            _items.Clear();
            _items.AddRange(items);
            while (_texts.Count < _items.Count) _texts.Add(MakeText(_texts.Count));
            for (int i = 0; i < _texts.Count; i++) _texts[i].gameObject.SetActive(i < _items.Count);
            _index = Mathf.Clamp(_index, 0, Mathf.Max(0, _items.Count - 1));
            Refresh();
        }

        public void Show(bool visible)
        {
            Visible = visible;
            gameObject.SetActive(true);
            foreach (var t in _texts) t.enabled = visible;
            if (visible)
            {
                _shownAt = Time.unscaledTime;
                _index = Mathf.Clamp(StartIndex, 0, Mathf.Max(0, _items.Count - 1));
                StartIndex = 0;
                Refresh();
            }
        }

        public void Select(int index)
        {
            if (index < 0 || index >= _items.Count) return;
            if (index != _index) AudioService.Play(SfxId.UiClick, 0.4f, 0f);
            _index = index;
            Refresh();
        }

        /// <summary>Choose the selected item (Enter / click).</summary>
        public void Activate()
        {
            if (_items.Count == 0) return;
            AudioService.Play(SfxId.UiClick, 0.8f, 0f);
            Item it = _items[_index];
            if (it.Confirm != null) it.Confirm();
            else it.Adjust?.Invoke(1);
            Refresh();
        }

        public void Adjust(int dir)
        {
            if (_items.Count == 0 || _items[_index].Adjust == null) return;
            _items[_index].Adjust(dir);
            AudioService.Play(SfxId.UiClick, 0.6f, 0f);
            Refresh();
        }

        private void Update()
        {
            if (!Visible || _items.Count == 0) return;
            if (_up.WasPressedThisFrame()) Select((_index - 1 + _items.Count) % _items.Count);
            if (_down.WasPressedThisFrame()) Select((_index + 1) % _items.Count);
            if (_left.WasPressedThisFrame()) Adjust(-1);
            if (_right.WasPressedThisFrame()) Adjust(1);

            // Ignore the press that opened this menu.
            bool armed = Time.unscaledTime - _shownAt > 0.15f;
            Mouse mouse = Mouse.current;
            int hovered = -1;
            if (mouse != null)
            {
                Vector2 pos = mouse.position.ReadValue();
                for (int i = 0; i < _items.Count; i++)
                    if (RectTransformUtility.RectangleContainsScreenPoint(_texts[i].rectTransform, pos, null)) hovered = i;
                if (hovered >= 0 && hovered != _index) Select(hovered);
            }

            if (!armed) return;
            if (_confirm.WasPressedThisFrame()) Activate();
            else if (_click.WasPressedThisFrame() && hovered >= 0)
            {
                // Clicking a slider's left half turns it down, right half up.
                if (_items[hovered].Adjust != null && mouse != null)
                {
                    RectTransformUtility.ScreenPointToLocalPointInRectangle(_texts[hovered].rectTransform, mouse.position.ReadValue(), null, out Vector2 local);
                    Adjust(local.x < 0f ? -1 : 1);
                }
                else Activate();
            }
            else if (_back.WasPressedThisFrame()) OnBack?.Invoke();

            // Pulse the selection.
            if (_index < _texts.Count)
                _texts[_index].transform.localScale = Vector3.one * (1.04f + 0.02f * Mathf.Sin(Time.unscaledTime * 6f));
        }

        private void Refresh()
        {
            for (int i = 0; i < _items.Count; i++)
            {
                bool on = i == _index;
                string label = _items[i].Label();
                _texts[i].text = on ? $"<color=#{ColorUtility.ToHtmlStringRGB(Palette.Accent)}>></color>  {label}  <color=#{ColorUtility.ToHtmlStringRGB(Palette.Accent)}><</color>" : label;
                _texts[i].color = on ? Palette.Text : new Color(Palette.Text.r, Palette.Text.g, Palette.Text.b, 0.55f);
                _texts[i].transform.localScale = Vector3.one;
            }
        }

        private TMP_Text MakeText(int i)
        {
            var go = new GameObject($"Item{i}", typeof(RectTransform));
            go.transform.SetParent(transform, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.sizeDelta = new Vector2(width, spacing);
            rt.anchoredPosition = new Vector2(0f, -i * spacing);
            var t = go.AddComponent<TextMeshProUGUI>();
            t.font = font;
            t.fontSize = fontSize;
            t.alignment = TextAlignmentOptions.Center;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.raycastTarget = false;
            t.characterSpacing = 4f;
            t.enabled = Visible;
            return t;
        }
    }
}
