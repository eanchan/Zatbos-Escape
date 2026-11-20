using LetterPlatformer.Core;
using LetterPlatformer.Sim;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using PlayerInput = LetterPlatformer.Sim.PlayerInput;

namespace LetterPlatformer.Game
{
    /// <summary>
    /// Plays a level's small cut-scenes (<see cref="SceneDef"/>) for <see cref="LevelView"/>: dialogue boxes, title
    /// cards, camera looks and pauses while the sim waits, and scripted walks/jumps fed into the sim as ordinary inputs
    /// (so a recorded run includes them and replays the same). Space / Enter / click advances; holding it skips.
    /// </summary>
    public sealed class CutscenePlayer : MonoBehaviour
    {
        private const float RevealPerSecond = 45f;
        private const float SkipHoldSeconds = 0.8f;

        /// <summary>False: scenes are skipped as they trigger (walks and jumps still happen, instantly).</summary>
        public bool Enabled = true;
        public bool Active => _scene != null;
        public SceneDef Current => _scene;

        private LevelView _view;
        private CameraRig _rig;
        private Canvas _canvas;
        private Image _box;
        private TextMeshProUGUI _who, _text, _card, _hint;

        private SceneDef _scene;
        private int _index;
        private bool _stepStarted;
        private float _t;
        private float _reveal;
        private float _holdTime;
        private bool _holdConsumed;
        private int _steps;
        private float _startX;
        private float _lastX;
        private int _stuck;
        private float _acc;

        public void Init(LevelView view, CameraRig rig, TMP_FontAsset font)
        {
            _view = view;
            _rig = rig;
            var go = new GameObject("Cutscene UI", typeof(Canvas), typeof(CanvasScaler));
            go.transform.SetParent(transform, false);
            _canvas = go.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 5;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            var boxGo = new GameObject("Box", typeof(RectTransform), typeof(Image));
            boxGo.transform.SetParent(go.transform, false);
            var brt = (RectTransform)boxGo.transform;
            brt.anchorMin = brt.anchorMax = brt.pivot = new Vector2(0.5f, 0f);
            brt.anchoredPosition = new Vector2(0f, 50f);
            brt.sizeDelta = new Vector2(1400f, 230f);
            _box = boxGo.GetComponent<Image>();
            _box.color = Palette.WithAlpha(Palette.Background, 0.94f);
            _box.raycastTarget = false;
            _who = Label(brt, "Who", new Vector2(40f, -22f), new Vector2(1320f, 50f), 34f, Palette.Accent, TextAlignmentOptions.TopLeft);
            _text = Label(brt, "Text", new Vector2(40f, -74f), new Vector2(1320f, 140f), 40f, Palette.Text, TextAlignmentOptions.TopLeft);
            _text.textWrappingMode = TextWrappingModes.Normal;
            _hint = Label(brt, "Hint", new Vector2(40f, -192f), new Vector2(1320f, 30f), 20f, Palette.WithAlpha(Palette.Text, 0.4f), TextAlignmentOptions.TopRight);
            _hint.text = "space  next      hold  skip";

            _card = Label(go.transform, "Card", Vector2.zero, new Vector2(1800f, 200f), 84f, Palette.Text, TextAlignmentOptions.Center);
            var crt = _card.rectTransform;
            crt.anchorMin = crt.anchorMax = crt.pivot = new Vector2(0.5f, 0.5f);
            crt.anchoredPosition = new Vector2(0f, 80f);
            HideUi();

            TextMeshProUGUI Label(Transform parent, string name, Vector2 pos, Vector2 size, float fontSize, Color color, TextAlignmentOptions align)
            {
                var l = new GameObject(name, typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
                l.transform.SetParent(parent, false);
                RectTransform rt = l.rectTransform;
                rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
                rt.anchoredPosition = pos;
                rt.sizeDelta = size;
                if (font != null) l.font = font;
                l.fontSize = fontSize;
                l.color = color;
                l.alignment = align;
                l.textWrappingMode = TextWrappingModes.NoWrap;
                l.raycastTarget = false;
                return l;
            }
        }

        /// <summary>Stop any scene (a new world was loaded).</summary>
        public void Clear()
        {
            _scene = null;
            HideUi();
            if (_rig != null) _rig.LookAt(null);
        }

        /// <summary>
        /// Begin <paramref name="scene"/> (marking it played). Returns false if scenes are off: then its walks/jumps run
        /// instantly and nothing is shown.
        /// </summary>
        public bool Begin(World w, SceneDef scene)
        {
            w.FiredScenes.Add(scene.Name);
            _scene = scene;
            _index = 0;
            _stepStarted = false;
            _holdTime = 0f;
            _holdConsumed = AdvanceHeld(); // a key already down (say, the jump that got you here) doesn't skip
            if (!Enabled)
            {
                Skip(w);
                return false;
            }
            return true;
        }

        /// <summary>Finish the scene now. Walks and jumps still happen (instantly) so the run stays the same.</summary>
        public void Skip(World w)
        {
            if (_scene == null) return;
            SceneDef s = _scene;
            for (int i = _index; i < s.Steps.Count && !w.Completed; i++)
            {
                SceneStep st = s.Steps[i];
                if (!st.MovesPlayer) continue;
                if (i != _index || !_stepStarted) BeginMove(w, st);
                for (int guard = 0; guard < 600 && !MoveStep(w, st); guard++) { }
                _stepStarted = false;
            }
            End();
        }

        /// <summary>Advance by real time (scaled by the editor's slow motion; not called while frozen).</summary>
        public void Tick(World w, float dt)
        {
            if (_scene == null) return;
            bool advance = AdvancePressed();
            if (AdvanceHeld())
            {
                _holdTime += dt;
                if (!_holdConsumed && _holdTime >= SkipHoldSeconds) { _holdConsumed = true; Skip(w); return; }
            }
            else { _holdTime = 0f; _holdConsumed = false; }

            for (int guard = 0; guard < 8 && _scene != null; guard++)
            {
                if (_index >= _scene.Steps.Count) { End(); return; }
                SceneStep st = _scene.Steps[_index];
                if (!_stepStarted) StartStep(w, st);
                if (!RunStep(w, st, dt, ref advance)) return; // still busy
                _index++;
                _stepStarted = false;
                dt = 0f;
            }
        }

        private void StartStep(World w, SceneStep st)
        {
            _stepStarted = true;
            _t = 0f;
            _reveal = 0f;
            HideUi();
            switch (st.Kind)
            {
                case SceneStepKind.Say:
                    _box.enabled = true;
                    _who.text = st.Who ?? "";
                    _text.text = st.Text;
                    _text.maxVisibleCharacters = 0;
                    _who.enabled = _text.enabled = _hint.enabled = true;
                    break;
                case SceneStepKind.Card:
                    _card.text = st.Text;
                    _card.enabled = true;
                    _card.alpha = 0f;
                    break;
                case SceneStepKind.Look:
                    if (_rig != null) _rig.LookAt(new Vector2(st.X, st.Y));
                    break;
                case SceneStepKind.Back:
                    if (_rig != null) _rig.LookAt(null);
                    break;
                case SceneStepKind.Walk:
                case SceneStepKind.Jump:
                    BeginMove(w, st);
                    break;
            }
        }

        /// <summary>True when the step is done.</summary>
        private bool RunStep(World w, SceneStep st, float dt, ref bool advance)
        {
            _t += dt;
            switch (st.Kind)
            {
                case SceneStepKind.Say:
                {
                    int total = st.Text.Length;
                    if (_reveal < total)
                    {
                        _reveal = Mathf.Min(total, _reveal + dt * RevealPerSecond);
                        if (advance) { _reveal = total; advance = false; }
                        _text.maxVisibleCharacters = Mathf.FloorToInt(_reveal);
                        return false;
                    }
                    _text.maxVisibleCharacters = total;
                    if (!advance) return false;
                    advance = false;
                    return true;
                }
                case SceneStepKind.Card:
                {
                    float hold = 1.4f + st.Text.Length * 0.04f;
                    if (advance && _t < 0.4f + hold) { _t = 0.4f + hold; advance = false; }
                    _card.alpha = _t < 0.4f ? _t / 0.4f : _t < 0.4f + hold ? 1f : Mathf.Clamp01(1f - (_t - 0.4f - hold) / 0.4f);
                    return _t >= hold + 0.8f;
                }
                case SceneStepKind.Look:
                    return _t >= CameraRig.SlideSeconds + 0.25f;
                case SceneStepKind.Back:
                    return _t >= CameraRig.SlideSeconds;
                case SceneStepKind.Wait:
                    return _t >= st.Amount;
                case SceneStepKind.Walk:
                case SceneStepKind.Jump:
                {
                    if (w.Completed || w.Dead) return true;
                    _acc += dt;
                    while (_acc >= World.Dt)
                    {
                        _acc -= World.Dt;
                        if (MoveStep(w, st)) return true;
                    }
                    return false;
                }
            }
            return true;
        }

        private void BeginMove(World w, SceneStep st)
        {
            _steps = 0;
            _startX = _lastX = w.Player.X;
            _stuck = 0;
            _acc = 0f;
        }

        /// <summary>One sim step of a walk/jump. True when it's done.</summary>
        private bool MoveStep(World w, SceneStep st)
        {
            if (w.Completed || w.Dead) return true;
            PlayerInput input = default;
            if (st.Kind == SceneStepKind.Walk)
            {
                if (Mathf.Abs(w.Player.X - _startX) >= Mathf.Abs(st.Amount) - 0.05f || _steps >= 600 || _stuck >= 20) return true;
                input.MoveX = Mathf.Sign(st.Amount);
            }
            else
            {
                if (_steps > 6 && w.Player.Grounded || _steps >= 180) return true;
                input.JumpPressed = _steps == 0;
                input.JumpHeld = _steps < 16;
            }
            _view.StepScripted(input);
            _steps++;
            _stuck = Mathf.Abs(w.Player.X - _lastX) < 0.001f ? _stuck + 1 : 0;
            _lastX = w.Player.X;
            return false;
        }

        private void End()
        {
            _scene = null;
            HideUi();
            if (_rig != null && _rig.Looking) _rig.LookAt(null);
        }

        private void HideUi()
        {
            if (_box == null) return;
            _box.enabled = _who.enabled = _text.enabled = _hint.enabled = false;
            _card.enabled = false;
        }

        private void LateUpdate()
        {
            if (_canvas != null) _canvas.enabled = _scene != null && _view != null && _view.Running && _view.Visible;
        }

        private static bool AdvancePressed()
        {
            Keyboard kb = Keyboard.current;
            Mouse m = Mouse.current;
            Gamepad g = Gamepad.current;
            return (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame
                                   || kb.zKey.wasPressedThisFrame))
                   || (m != null && m.leftButton.wasPressedThisFrame && !(kb != null && (kb.ctrlKey.isPressed || kb.leftCommandKey.isPressed)))
                   || (g != null && g.buttonSouth.wasPressedThisFrame);
        }

        private static bool AdvanceHeld()
        {
            Keyboard kb = Keyboard.current;
            Gamepad g = Gamepad.current;
            return (kb != null && (kb.spaceKey.isPressed || kb.enterKey.isPressed || kb.zKey.isPressed)) || (g != null && g.buttonSouth.isPressed);
        }
    }
}
