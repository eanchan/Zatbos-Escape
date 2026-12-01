using System;
using System.Collections.Generic;
using LetterPlatformer.Audio;
using LetterPlatformer.Core;
using LetterPlatformer.Sim;
using TMPro;
using UnityEngine;

namespace LetterPlatformer.Game
{
    /// <summary>
    /// Runs a <see cref="World"/> at its fixed step and draws it in prototype style: tinted quads for terrain, TMP glyphs
    /// for letters, digits and punctuation. Turns sim events into sound, shake and debris. No gameplay rules live here.
    /// </summary>
    public sealed class LevelView : MonoBehaviour
    {
        public World World { get; private set; }
        /// <summary>When false the world is drawn but not stepped (title backdrop, pause, level-complete card).</summary>
        /// <summary>Hide the level's notes (behind a menu, where they'd clash with the menu's own text).</summary>
        public bool NotesHidden;

        public bool Running
        {
            get => _running;
            set
            {
                if (value && !_running) _resumedFrame = Time.frameCount;
                _running = value;
            }
        }

        private bool _running;
        private int _resumedFrame = -1;
        public event Action<World> Completed;
        public event Action<SimEvent> SimEvent;
        /// <summary>Called with each step's input just before the world steps (the level editor records runs with it).</summary>
        public Action<PlayerInput> BeforeStep;
        /// <summary>Sim speed (the level editor's slow motion). 1 = real time.</summary>
        public float TimeScale = 1f;
        /// <summary>Hold the sim still while Running (frame stepping with <see cref="StepOnce"/>).</summary>
        public bool Frozen;
        public bool Visible
        {
            get => _root != null && _root.gameObject.activeSelf;
            set { if (_root != null) _root.gameObject.SetActive(value); }
        }
        /// <summary>Where the level is drawn (shaken). Editor overlays parent here to shake along.</summary>
        public Transform Root => _root;
        /// <summary>The level's cut-scenes (start, exit and area triggers are checked here).</summary>
        public CutscenePlayer Scenes => _scenes;

        private CutscenePlayer _scenes;
        private bool _completePending;

        private TMP_FontAsset _font;
        private Material _mat;
        private CameraRig _rig;
        private GameInput _input;

        private Transform _root, _cellsRoot, _dynRoot, _fxRoot;
        private GameObject[] _cells = Array.Empty<GameObject>();
        private TileType[] _shown = Array.Empty<TileType>();

        private Transform _player;
        /// <summary>Seconds to slide into the exit once the level's done (the complete screen waits 0.5 s).</summary>
        private const float ExitSeconds = 0.35f;
        private float _exitT = -1f;
        private Vector2 _exitFrom, _exitTo;
        private SpriteRenderer _playerBox;
        private TextMeshPro _playerGlyph;
        private ArtRig _playerArt;
        private LetterForm _playerShownForm;
        private int _playerFacing = 1;
        private char _playerShownGlyph;
        private float _punch, _flash, _shake;
        private float _boing = -1f; // seconds since a spring snapped (-1: none)
        private Transform _springBar;
        private TextMeshPro _springText;
        private readonly List<Transform> _crates = new List<Transform>();
        private readonly List<Transform> _hazards = new List<Transform>();
        private readonly List<(Vector2Int cell, Transform t)> _plates = new List<(Vector2Int, Transform)>();
        private readonly List<Transform> _exits = new List<Transform>();
        private readonly List<Transform> _ghosts = new List<Transform>();
        private readonly List<ArtRig> _pickupArt = new List<ArtRig>();
        private readonly Dictionary<Vector2Int, (Transform coil, float t)> _coils = new Dictionary<Vector2Int, (Transform, float)>();
        private readonly List<TextMeshPro> _alerts = new List<TextMeshPro>();
        private readonly List<float> _alertT = new List<float>();
        private readonly List<int> _hazardDir = new List<int>();
        private float _morph = -1f;
        private readonly List<(Vector2Int cell, Component caret)> _carets = new List<(Vector2Int, Component)>();
        private float _spin, _lastSpinX;
        private readonly List<SpriteRenderer> _shots = new List<SpriteRenderer>();
        private readonly List<(TextMeshPro text, int after, bool reach)> _notes = new List<(TextMeshPro, int, bool)>();
        private readonly List<float> _noteFade = new List<float>();
        private readonly List<SpriteRenderer[]> _noteBacks = new List<SpriteRenderer[]>();
        private int _playerShownTilt;
        private Vector2 _prevPlayer;
        private Vector2[] _prevCrates = Array.Empty<Vector2>(), _prevHazards = Array.Empty<Vector2>();
        private float _acc;
        private bool _completedRaised;

        public void Init(TMP_FontAsset font, Material spriteMaterial, CameraRig rig, GameInput input)
        {
            _font = font;
            _mat = spriteMaterial;
            _rig = rig;
            _input = input;
            _scenes = new GameObject("Cutscenes").AddComponent<CutscenePlayer>();
            _scenes.transform.SetParent(transform, false);
            _scenes.Init(this, rig, font);
        }

        public void Load(LevelData level) => Load(new World(level));

        /// <summary>Show and run <paramref name="world"/> (which may already be mid-play: the level editor resumes runs).</summary>
        public void Load(World world)
        {
            LevelData level = world.Level;
            if (_root != null) Destroy(_root.gameObject);
            _root = new GameObject("Level " + level.Id).transform;
            _root.SetParent(transform, false);
            _cellsRoot = new GameObject("Cells").transform;
            _cellsRoot.SetParent(_root, false);
            _dynRoot = new GameObject("Dynamic").transform;
            _dynRoot.SetParent(_root, false);
            _fxRoot = new GameObject("Fx").transform;
            _fxRoot.SetParent(_root, false);
            _crates.Clear();
            _hazards.Clear();
            _plates.Clear();
            _exits.Clear();
            _ghosts.Clear();
            _pickupArt.Clear();
            _coils.Clear();
            _alerts.Clear();
            _alertT.Clear();
            _hazardDir.Clear();
            _carets.Clear();
            _shots.Clear();

            World = world;
            _scenes?.Clear();
            _completePending = false;
            _completedRaised = world.Completed;
            _acc = 0f;
            _cells = new GameObject[level.Width * level.Height];
            _shown = new TileType[level.Width * level.Height];
            for (int i = 0; i < _shown.Length; i++) _shown[i] = (TileType)255;
            RefreshAllCells();

            // The play field: plain white screens (crossword paper) against the letterbox.
            for (int sy = 0; sy < level.ScreensY; sy++)
            for (int sx = 0; sx < level.ScreensX; sx++)
                TileArt.Paper(_cellsRoot, level.ScreenCenter(sx, sy), new Vector2(level.ScreenW, level.ScreenH), _mat);

            foreach (Crate c in World.Crates)
            {
                var t = new GameObject("Crate " + c.Id).transform;
                t.SetParent(_dynRoot, false);
                TileArt.Crate(t, _font, _mat);
                _crates.Add(t);
            }
            foreach (Hazard h in World.Hazards)
            {
                var t = new GameObject("Hazard " + h.Digit).transform;
                t.SetParent(_dynRoot, false);
                TileArt.Hazard(t, h.Digit, _font, _mat);
                _hazards.Add(t);
            }
            _notes.Clear();
            _noteFade.Clear();
            _noteBacks.Clear();
            foreach (LevelNote n in level.Notes)
            {
                // Sized to the screen (0.75 tiles on a big 32×18 screen), shrunk and nudged to stay inside it.
                float h = 0.75f * level.ScreenH / LevelData.BigScreenHeight;
                TextMeshPro t = Glyphs.Text(_cellsRoot, "Note", n.Text, n.Position, h, UI.Crossword.Ink, _font, 3);
                t.characterSpacing = 2f;
                t.ForceMeshUpdate();
                float maxW = level.ScreenW - 1f, w = t.preferredWidth;
                if (w > maxW) { t.fontSize *= maxW / w; w = maxW; }
                float left = Mathf.Floor(n.Position.x / level.ScreenW) * level.ScreenW;
                var p = (Vector2)t.transform.localPosition;
                p.x = Mathf.Clamp(p.x, left + 0.5f + w * 0.5f, left + level.ScreenW - 0.5f - w * 0.5f);
                t.transform.localPosition = p;
                // A clue strip: white paper with an ink edge behind the words, so they read over anything.
                var size = new Vector2(w + 0.5f, h * 1.4f * t.fontSize / (h * 10f));
                _noteBacks.Add(new[]
                {
                    Glyphs.Quad(t.transform, "Edge", Vector2.zero, size + new Vector2(0.08f, 0.08f), UI.Crossword.Ink, _mat, 1),
                    Glyphs.Quad(t.transform, "Paper", Vector2.zero, size, Color.white, _mat, 2),
                });
                _notes.Add((t, n.AfterShifts, n.HasReach));
                _noteFade.Add(n.HasReach ? 0f : 1f);
            }

            _player = new GameObject("Player").transform;
            _player.SetParent(_dynRoot, false);
            _playerBox = Glyphs.Quad(_player, "Box", Vector2.zero, Vector2.one, Color.white, _mat, 7);
            _playerGlyph = Glyphs.Text(_player, "Glyph", "a", Vector2.zero, 1f, Color.white, _font, 8);
            _playerArt = null;
            _playerShownForm = null;
            _playerFacing = 1;
            _playerShownGlyph = '\0';
            _playerShownTilt = 0;
            _springBar = new GameObject("Spring timer").transform;
            _springBar.SetParent(_dynRoot, false);
            _springText = Glyphs.Text(_springBar, "Ready", "↑", Vector2.zero, 0.7f, Palette.Accent, _font, 22);
            _springBar.gameObject.SetActive(false);
            _boing = -1f;
            SnapInterpolation();
            Render(1f);
            if (_rig != null) _rig.Build(level, World.Screen);
        }

        private void SetNoteAlpha(int i, float a)
        {
            _notes[i].text.alpha = a;
            foreach (SpriteRenderer sr in _noteBacks[i]) sr.color = Palette.WithAlpha(sr.color, a);
        }

        private void Update()
        {
            if (World == null) return;
            bool inScene = _scenes != null && _scenes.Active;
            if (Running && inScene)
            {
                // Presses during a scene belong to the scene, not the next jump.
                _input?.ClearLatches();
                if (!Frozen) _scenes.Tick(World, Mathf.Min(Time.unscaledDeltaTime, 0.1f) * TimeScale);
                _acc = 0f;
            }
            else if (Running && !World.Completed)
            {
                // The key that confirmed a menu this frame isn't a jump.
                if (Time.frameCount != _resumedFrame) _input?.Poll();
                else _input?.ClearLatches();
                if (!Frozen) _acc += Mathf.Min(Time.unscaledDeltaTime, 0.1f) * TimeScale;
                if (!CheckSceneTriggers())
                    while (_acc >= World.Dt)
                    {
                        StepNow();
                        _acc -= World.Dt;
                        if (World.Completed) break;
                        if (CheckSceneTriggers()) { _acc = 0f; break; }
                    }
            }
            else _input?.ClearLatches();
            ProcessEvents();
            if (_completePending && (_scenes == null || !_scenes.Active))
            {
                _completePending = false;
                Completed?.Invoke(World);
            }
            Render(Running && !inScene ? Mathf.Clamp01(_acc / World.Dt) : 1f);
        }

        /// <summary>Advance exactly one step with the current input (frame stepping while <see cref="Frozen"/>).</summary>
        public void StepOnce()
        {
            if (World == null || World.Completed) return;
            _input?.Poll();
            StepNow();
            _acc = 0f;
        }

        private void StepNow()
        {
            SavePrevious();
            PlayerInput input = _input != null ? _input.Consume() : default;
            BeforeStep?.Invoke(input);
            World.Step(input);
        }

        /// <summary>A step with a cut-scene's input (walk / jump). Recorded like any other step.</summary>
        public void StepScripted(PlayerInput input)
        {
            if (World == null || World.Completed) return;
            SavePrevious();
            BeforeStep?.Invoke(input);
            World.Step(input);
            ProcessEvents();
        }

        /// <summary>Start a scene if its trigger is met (level start, or the player inside its area). True if one began.</summary>
        private bool CheckSceneTriggers()
        {
            if (_scenes == null || World.Level.Scenes.Count == 0 || World.Dead) return false;
            Vector2 c = World.Player.Center;
            foreach (SceneDef s in World.Level.Scenes)
            {
                if (World.FiredScenes.Contains(s.Name)) continue;
                bool hit = s.Trigger == SceneTrigger.Start
                    || (s.Trigger == SceneTrigger.Enter && c.x >= s.Area.xMin && c.x < s.Area.xMax && c.y >= s.Area.yMin && c.y < s.Area.yMax);
                if (!hit) continue;
                if (_scenes.Begin(World, s)) return true;
            }
            return false;
        }

        /// <summary>Process pending sim events now (tests that step the world directly call this).</summary>
        public void ProcessEvents()
        {
            if (World == null || World.PendingEvents.Count == 0) return;
            foreach (SimEvent e in World.DrainEvents()) Handle(e);
        }

        private void Handle(SimEvent e)
        {
            SimEvent?.Invoke(e);
            switch (e.Type)
            {
                case SimEventType.Rev:
                    AudioService.Play(SfxId.Rev);
                    break;
                case SimEventType.Jump:
                case SimEventType.WallJump:
                    AudioService.Play(SfxId.Jump, 0.8f);
                    break;
                case SimEventType.Land:
                    if (e.Value > 7f) AudioService.Play(SfxId.Land, Mathf.Clamp01(e.Value / 20f));
                    if (World.Player.Form.Heavy && e.Value > 9f) Shake(0.12f);
                    break;
                case SimEventType.Shift:
                    AudioService.Play(e.Value > 0f ? SfxId.ShiftUp : SfxId.ShiftDown);
                    _punch = 0.3f;
                    break;
                case SimEventType.ShiftBlocked:
                    AudioService.Play(SfxId.Blocked);
                    _flash = 0.2f;
                    Shake(0.12f);
                    break;
                case SimEventType.Station:
                    AudioService.Play(SfxId.Station);
                    _morph = 0f; // a quick card-flip into the new letter
                    Debris.Burst(_fxRoot, e.Position, Palette.Station, 10, 6f, _mat);
                    break;
                case SimEventType.Break:
                    AudioService.Play(SfxId.Break, 0.8f);
                    Debris.Burst(_fxRoot, e.Position, Palette.Cracked, 6, 7f, _mat);
                    Shake(0.25f);
                    RefreshCell(Mathf.FloorToInt(e.Position.x), Mathf.FloorToInt(e.Position.y));
                    break;
                case SimEventType.Spring:
                    AudioService.Play(SfxId.Spring);
                    var sc = new Vector2Int(Mathf.FloorToInt(e.Position.x), Mathf.FloorToInt(e.Position.y));
                    if (_coils.TryGetValue(sc, out var coil)) _coils[sc] = (coil.coil, 0f);
                    break;
                case SimEventType.Bounce:
                    AudioService.Play(SfxId.Bounce, Mathf.Clamp01(e.Value / 15f));
                    break;
                case SimEventType.Die:
                    AudioService.Play(SfxId.Die);
                    Debris.Burst(_fxRoot, e.Position, Palette.ForLetter(World.Player.Form.Glyph), 14, 9f, _mat);
                    Shake(0.45f);
                    break;
                case SimEventType.Respawn:
                    AudioService.Play(SfxId.Respawn, 0.6f);
                    RefreshAllCells();
                    SnapInterpolation();
                    _punch = 0.25f;
                    if (_rig != null) _rig.Activate(World.Screen, cut: false);
                    break;
                case SimEventType.Exit:
                    AudioService.Play(SfxId.Exit);
                    _punch = 0.4f;
                    if (!_completedRaised)
                    {
                        _completedRaised = true;
                        SceneDef outro = null;
                        foreach (SceneDef s in World.Level.Scenes)
                            if (s.Trigger == SceneTrigger.Exit && !World.FiredScenes.Contains(s.Name)) { outro = s; break; }
                        if (outro != null && _scenes != null && _scenes.Begin(World, outro)) _completePending = true;
                        else Completed?.Invoke(World);
                    }
                    break;
                case SimEventType.DoorsOpened:
                case SimEventType.DoorsClosed:
                    AudioService.Play(SfxId.Door, 0.7f);
                    RefreshAllCells(doors: true);
                    break;
                case SimEventType.ScreenChanged:
                    if (_rig != null) _rig.Activate(World.Screen, cut: false);
                    break;
                case SimEventType.CrateLand:
                    AudioService.Play(SfxId.CrateLand, 0.7f);
                    Shake(0.08f);
                    break;
                case SimEventType.Splash:
                    AudioService.Play(SfxId.Splash, 0.6f);
                    break;
                case SimEventType.Pickup:
                    RefreshCell(Mathf.FloorToInt(e.Position.x), Mathf.FloorToInt(e.Position.y));
                    Debris.Burst(_fxRoot, e.Position, Palette.Accent, 8, 5f, _mat);
                    break;
                case SimEventType.Shoot:
                    AudioService.Play(SfxId.ShiftDown);
                    _punch = 0.3f;
                    break;
                case SimEventType.TipStart:
                    AudioService.Play(SfxId.ShiftDown, 0.35f);
                    break;
                case SimEventType.Tip:
                    // The thud: a heavy landing on its side.
                    AudioService.Play(SfxId.Land, 1f);
                    Shake(0.6f);
                    _punch = 0.45f;
                    Debris.Burst(_fxRoot, e.Position + new Vector2(-0.9f, 0.05f), Palette.WithAlpha(Palette.Wall, 0.9f), 5, 3.5f, _mat);
                    Debris.Burst(_fxRoot, e.Position + new Vector2(0.9f, 0.05f), Palette.WithAlpha(Palette.Wall, 0.9f), 5, 3.5f, _mat);
                    break;
                case SimEventType.SpringWound:
                    AudioService.Play(SfxId.UiClick, 0.8f);
                    break;
                case SimEventType.Sprung:
                    AudioService.Play(SfxId.Spring, 1f);
                    Shake(0.5f);
                    _boing = 0f;
                    Debris.Burst(_fxRoot, e.Position + Vector2.up, Palette.Accent, 10, 7f, _mat);
                    break;
                case SimEventType.ShotHit:
                    Debris.Burst(_fxRoot, e.Position, Palette.Accent, 4, 4f, _mat);
                    break;
                case SimEventType.Smash:
                    Shake(0.6f);
                    break;
                case SimEventType.HazardKilled:
                    AudioService.Play(SfxId.Break, 0.8f);
                    Debris.Burst(_fxRoot, e.Position, Palette.ForDigit((int)e.Value - '0'), 10, 7f, _mat);
                    break;
            }
        }

        /// <summary>Gentle on purpose: a slow puzzle game only nudges the screen.</summary>
        public void Shake(float amount)
        {
            if (GameSettings.ScreenShake) _shake = Mathf.Max(_shake, amount * 0.35f);
        }

        // ---------------------------------------------------------------- drawing

        private void SavePrevious()
        {
            _prevPlayer = new Vector2(World.Player.X, World.Player.Y);
            if (_prevCrates.Length != World.Crates.Count) _prevCrates = new Vector2[World.Crates.Count];
            for (int i = 0; i < World.Crates.Count; i++) _prevCrates[i] = new Vector2(World.Crates[i].X, World.Crates[i].Y);
            if (_prevHazards.Length != World.Hazards.Count) _prevHazards = new Vector2[World.Hazards.Count];
            for (int i = 0; i < World.Hazards.Count; i++) _prevHazards[i] = new Vector2(World.Hazards[i].X, World.Hazards[i].Y);
        }

        /// <summary>Bottom-centre of the exit cell nearest the player (a little up off its floor).</summary>
        private Vector2 NearestExit(Vector2 center, Vector2 fallback)
        {
            int cx = Mathf.FloorToInt(center.x), cy = Mathf.FloorToInt(center.y);
            float best = float.MaxValue;
            Vector2 at = fallback;
            for (int y = cy - 2; y <= cy + 2; y++)
            for (int x = cx - 2; x <= cx + 2; x++)
            {
                if (World.Tile(x, y) != TileType.Exit) continue;
                var c = new Vector2(x + 0.5f, y + 0.5f);
                float d = (c - center).sqrMagnitude;
                if (d < best) { best = d; at = new Vector2(x + 0.5f, y + 0.07f); } // the doorway's own floor line
            }
            return at;
        }

        private void SnapInterpolation()
        {
            SavePrevious();
            _acc = 0f;
        }

        private void Render(float alpha)
        {
            float dt = Time.unscaledDeltaTime;
            Player p = World.Player;

            // Player.
            if (_playerShownForm != p.Form || _playerShownTilt != p.Tilt)
            {
                _playerShownForm = p.Form;
                _playerShownGlyph = p.Form.Glyph;
                _playerShownTilt = p.Tilt;
                var size = new Vector2(p.Form.Width, p.Form.Height);
                _playerBox.transform.localPosition = new Vector3(0f, size.y * 0.5f, 0f);
                _playerBox.transform.localScale = new Vector3(size.x, size.y, 1f);
                _playerGlyph.text = p.Form.Glyph.ToString();
                Glyphs.FitInk(_playerGlyph, new Vector2(0f, size.y * 0.5f), size);
                if (p.Tilt != 0)
                {
                    // Lying on its side: the box swaps, the glyph turns so the tip points the way it fell.
                    var lying = new Vector2(p.BoxWidth, p.BoxHeight);
                    _playerBox.transform.localPosition = new Vector3(0f, lying.y * 0.5f, 0f);
                    _playerBox.transform.localScale = new Vector3(lying.x, lying.y, 1f);
                    Glyphs.FitInk(_playerGlyph, new Vector2(0f, lying.x * 0.5f), new Vector2(lying.y, lying.x));
                    Vector3 local = _playerGlyph.transform.localPosition;
                    var lyingCenter = new Vector3(0f, lying.y * 0.5f, 0f);
                    Quaternion turn = Quaternion.Euler(0f, 0f, -90f * p.Tilt);
                    // Rotate about the lying box's centre.
                    Vector3 fromCenter = local - new Vector3(0f, lying.x * 0.5f, 0f);
                    _playerGlyph.transform.localPosition = lyingCenter + turn * fromCenter;
                    _playerGlyph.transform.localRotation = turn;
                }
                else _playerGlyph.transform.localRotation = Quaternion.identity;

                // The artist's sprite, where there is one. Lying down (a fallen A), it turns like the glyph.
                if (_playerArt != null) Destroy(_playerArt.gameObject);
                _playerArt = CharacterArt.Build(_player, CharacterArt.KeyFor(p.Form.Glyph), _mat, 6);
                _spin = 0f;
                if (_playerArt != null)
                {
                    TileArt.FitLetter(_playerArt, p.Form);
                    if (p.Tilt != 0)
                        _playerArt.Pose(new Vector2(0f, size.y * 0.5f), -90f * p.Tilt, new Vector2(0f, p.BoxHeight * 0.5f));
                }
                _playerGlyph.gameObject.SetActive(_playerArt == null);
                _playerBox.gameObject.SetActive(_playerArt == null);
            }
            Vector2 pos = Vector2.Lerp(_prevPlayer, new Vector2(p.X, p.Y), alpha);
            _punch = Mathf.MoveTowards(_punch, 0f, dt * 2f);
            float squash = 1f + _punch * Mathf.Sin(_punch * 30f) * 0.5f;
            float stretchX = 1f;
            Quaternion rot = Quaternion.identity;
            int pivotDir = p.TipDir != 0 ? p.TipDir : p.Lean > 0f ? 1 : -1;
            float angle = p.TipDir != 0
                ? TipAngle(Mathf.Clamp01((p.TipTime + (Running ? alpha * World.Dt : 0f)) / World.TipSeconds))
                : Mathf.Abs(p.Lean) * LeanDegrees + (Mathf.Abs(p.Lean) > 0.6f ? Mathf.Sin(Time.unscaledTime * 45f) * 1.2f : 0f);
            if (angle > 0.01f && World.IsTurret(p.Form) && p.Tilt == 0)
            {
                // Leaning / falling over: rotate about the foot it pivots on.
                rot = Quaternion.Euler(0f, 0f, -pivotDir * angle);
                var pivot = new Vector2(pos.x + pivotDir * p.Form.Width * 0.5f, pos.y);
                pos = pivot + (Vector2)(rot * (pos - pivot));
            }
            if (p.Form.Wound)
            {
                // Wound up: a tense little quiver, ready to go.
                float q = Mathf.Sin(Time.unscaledTime * 40f) * 0.03f;
                squash *= 1f + q;
                stretchX = 1f - q;
            }
            if (_boing >= 0f)
            {
                // Just sprung: a big overshoot that wobbles out...
                _boing += dt;
                squash *= 1f + 0.18f * Mathf.Exp(-6f * _boing) * Mathf.Sin(_boing * 26f);
                if (_boing > 1.2f) _boing = -1f;
            }
            float shrinkX = 1f, shrinkY = 1f;
            if (p.SpringHold > 0f)
            {
                // ...then shrinks slowly down to exactly z's size before it really is z again.
                float settle = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.2f, 1f, 1f - p.SpringHold / World.SpringHoldSeconds));
                LetterForm small = LetterForms.Get(char.ToLowerInvariant(p.Form.Glyph));
                if (small != null)
                {
                    shrinkX = Mathf.Lerp(1f, small.Width / p.Form.Width, settle);
                    shrinkY = Mathf.Lerp(1f, small.Height / p.Form.Height, settle);
                }
            }
            float inExit = 1f;
            if (World.Completed)
            {
                // Through the door: slide into the exit's cell and shrink to fit inside it.
                if (_exitT < 0f)
                {
                    _exitT = 0f;
                    _exitFrom = pos;
                    _exitTo = NearestExit(p.Center, pos);
                }
                _exitT += dt;
                float k = Mathf.SmoothStep(0f, 1f, _exitT / ExitSeconds);
                pos = Vector2.Lerp(_exitFrom, _exitTo, k);
                inExit = Mathf.Lerp(1f, Mathf.Min(1f, 0.75f / Mathf.Max(p.BoxWidth, p.BoxHeight)), k);
            }
            else _exitT = -1f;
            _player.localPosition = pos;
            _player.localRotation = rot;
            if (_morph >= 0f)
            {
                // Station: flip like a card into the new letter, with a little overshoot.
                _morph += dt;
                float k = Mathf.Clamp01(_morph / 0.35f);
                stretchX *= Mathf.Abs(Mathf.Cos(k * Mathf.PI)) * (1f + 0.15f * Mathf.Sin(k * Mathf.PI));
                squash *= 1f + 0.15f * Mathf.Sin(k * Mathf.PI);
                if (k >= 1f) _morph = -1f;
            }
            _player.localScale = new Vector3(stretchX / squash * shrinkX * inExit, squash * shrinkY * inExit, 1f);
            UpdateSpringBar(p, pos);
            _flash = Mathf.MoveTowards(_flash, 0f, dt);
            Color c = _flash > 0f ? Palette.Danger : Palette.ForLetter(p.Form.Glyph);
            _playerGlyph.color = c;
            _playerBox.color = Palette.WithAlpha(c, 0.16f);
            if (_playerArt != null)
            {
                _playerArt.SetColor(_flash > 0f ? Color.Lerp(Color.white, Palette.Danger, 0.7f) : Color.white);
                if (p.VX > 0.5f) _playerFacing = 1;
                else if (p.VX < -0.5f) _playerFacing = -1;
                _playerArt.Look(_playerFacing, p.Grounded || p.InWater ? 0f : p.VY > 1f ? 1f : p.VY < -1f ? -1f : 0f);
                if (p.Form.Family == 'o' && p.Tilt == 0)
                {
                    // o rolls: it turns about its middle as far as it went (drawn from where it's shown, so it never jumps).
                    float moved = pos.x - _lastSpinX;
                    if (Mathf.Abs(moved) < 1f) _spin -= moved / (p.Form.Height * 0.5f) * Mathf.Rad2Deg;
                    if (p.RollCharge > 0f)
                    {
                        // Revving: wheel-spin on the spot, faster and faster, with a shudder.
                        float rev = 1f - p.RollCharge / World.RollChargeSeconds;
                        _spin -= p.RollDir * Mathf.Lerp(300f, 1600f, rev) * dt;
                        _player.localPosition += new Vector3(Mathf.Sin(Time.unscaledTime * 90f) * 0.04f * rev, 0f, 0f);
                    }
                    var mid = new Vector2(0f, p.Form.Height * 0.5f);
                    _playerArt.Pose(mid, _spin, mid);
                }
                _lastSpinX = pos.x;
            }
            _player.gameObject.SetActive(!World.Dead);

            for (int i = 0; i < _crates.Count; i++)
            {
                Crate cr = World.Crates[i];
                Vector2 prev = i < _prevCrates.Length ? _prevCrates[i] : new Vector2(cr.X, cr.Y);
                _crates[i].localPosition = Vector2.Lerp(prev, new Vector2(cr.X, cr.Y), alpha);
                _crates[i].gameObject.SetActive(cr.Active);
            }
            for (int i = 0; i < _hazards.Count; i++)
            {
                Hazard h = World.Hazards[i];
                Vector2 prev = i < _prevHazards.Length ? _prevHazards[i] : new Vector2(h.X, h.Y);
                var hp = new Vector2(h.X, h.Y);
                Vector2 at = Vector2.Lerp(prev, hp, alpha);
                if ((hp - prev).sqrMagnitude < 1e-6f && h.Y > -50f)
                {
                    // Standing still, a number twitches inside its box: side to side, up and down, itching to go.
                    int tick = Mathf.FloorToInt(Time.unscaledTime * 11f);
                    float jx = Mathf.Sin(tick * 12.9898f + i * 78.233f) * 43758.5453f, jy = Mathf.Sin(tick * 39.346f + i * 11.135f) * 24634.6345f;
                    at += new Vector2(jx - Mathf.Floor(jx) - 0.5f, jy - Mathf.Floor(jy) - 0.5f) * 0.07f;
                }
                _hazards[i].localPosition = at;
                UpdateAlert(i, h, _hazards[i].localPosition);
            }
            foreach (var (cell, t) in _plates) TileArt.PressPlate(t, cell, World.PlatePressed(cell));
            while (_shots.Count < World.Shots.Count)
                _shots.Add(Glyphs.Quad(_dynRoot, "Shot", Vector2.zero, Vector2.one * Shot.Size, Palette.Accent, _mat, 9));
            for (int i = 0; i < _shots.Count; i++)
            {
                bool on = i < World.Shots.Count;
                _shots[i].gameObject.SetActive(on);
                if (!on) continue;
                Shot s = World.Shots[i];
                _shots[i].transform.localPosition = new Vector2(s.X, s.Y);
                _shots[i].transform.localScale = s.Dir.x != 0f ? new Vector3(Shot.Size * 1.6f, Shot.Size * 0.6f, 1f) : new Vector3(Shot.Size * 0.6f, Shot.Size * 1.6f, 1f);
            }
            // Only the latest stage of notes shows: notes for 2 shifts replace the ones for 1, and so on.
            // Notes with an "at" area are separate: each fades in once you've reached its spot (and has its shifts), and stays.
            int stage = int.MinValue;
            foreach (var (_, after, reach) in _notes)
                if (!reach && after <= World.Shifts && after > stage) stage = after;
            for (int i = 0; i < _notes.Count; i++)
            {
                var (text, after, reach) = _notes[i];
                if (text == null) continue;
                if (NotesHidden) { text.gameObject.SetActive(false); continue; }
                if (!reach) { text.gameObject.SetActive(after == stage); SetNoteAlpha(i, 1f); continue; }
                bool on = after <= World.Shifts && World.NoteReached(i);
                _noteFade[i] = Mathf.MoveTowards(_noteFade[i], on ? 1f : 0f, Time.unscaledDeltaTime * 2.5f);
                text.gameObject.SetActive(_noteFade[i] > 0f);
                SetNoteAlpha(i, _noteFade[i]);
                float pop = 1f + 0.15f * (1f - _noteFade[i]);
                text.transform.localScale = new Vector3(pop, pop, 1f);
            }
            // Updrafts: carets drift up through the column (still where a crate blocks the air).
            float drift = Mathf.Repeat(Time.unscaledTime * 1.2f, 1f);
            foreach (var (cell, caret) in _carets)
            {
                if (caret == null) continue;
                bool on = World.UpdraftActive(cell.x, cell.y);
                if (caret is SpriteRenderer art)
                {
                    art.color = new Color(1f, 1f, 1f, on ? 1f : 0.3f);
                    continue;
                }
                var text = (TextMeshPro)caret;
                float k = on ? drift : 0.5f;
                text.transform.localPosition = new Vector3(cell.x + 0.5f, cell.y + k, 0f);
                text.alpha = on ? 0.55f * Mathf.Sin(k * Mathf.PI) : 0.12f;
            }
            // Station ghosts bob; pickups grey out while you're a capital (they only take lowercase letters).
            for (int i = 0; i < _ghosts.Count; i++)
                if (_ghosts[i] != null)
                    _ghosts[i].localPosition = new Vector3(0f, 0.06f * Mathf.Sin(Time.unscaledTime * 2.5f + i), 0f);
            bool capital = World.Player.Form.IsUpper || World.Player.Form.Wound;
            foreach (ArtRig pk in _pickupArt)
                if (pk != null) pk.SetColor(capital ? new Color(0.6f, 0.6f, 0.6f, 0.35f) : Color.white);
            // Springs: the coil boings when something is fired off it.
            foreach (Vector2Int cc in new List<Vector2Int>(_coils.Keys))
            {
                var (coilT, t) = _coils[cc];
                if (coilT == null || t < 0f) continue;
                t += Time.unscaledDeltaTime;
                float y = t < 0.08f ? Mathf.Lerp(1f, 0.45f, t / 0.08f) : 1f + 0.45f * Mathf.Exp(-7f * (t - 0.08f)) * Mathf.Sin((t - 0.08f) * 28f);
                coilT.localScale = new Vector3(1f / Mathf.Sqrt(Mathf.Max(0.3f, y)), y, 1f);
                _coils[cc] = (coilT, t > 1f ? -1f : t);
                if (t > 1f) coilT.localScale = Vector3.one;
            }
            float pulse = 1f + 0.08f * Mathf.Sin(Time.unscaledTime * 4f);
            foreach (Transform e in _exits) if (e != null) e.localScale = new Vector3(pulse, pulse, 1f);

            // Shake.
            _shake = Mathf.MoveTowards(_shake, 0f, dt * 1.5f);
            _root.localPosition = _shake > 0f ? (Vector3)(UnityEngine.Random.insideUnitCircle * _shake * 0.6f) : Vector3.zero;
        }

        /// <summary>A 9 that has just spotted you: a small "!" pops up over it for a moment.</summary>
        private void UpdateAlert(int i, Hazard h, Vector3 at)
        {
            if (h.Kind != HazardKind.Charger) return;
            while (_hazardDir.Count <= i) { _hazardDir.Add(0); _alerts.Add(null); _alertT.Add(-1f); }
            if (_hazardDir[i] == 0 && h.Dir != 0) _alertT[i] = 0f;
            _hazardDir[i] = h.Dir;
            if (_alertT[i] < 0f) { if (_alerts[i] != null) _alerts[i].gameObject.SetActive(false); return; }
            if (_alerts[i] == null)
                _alerts[i] = Glyphs.Text(_fxRoot, "Alert", "!", Vector2.zero, 0.6f, Palette.Danger, _font, 12);
            _alertT[i] += Time.unscaledDeltaTime;
            float t = _alertT[i];
            TextMeshPro a = _alerts[i];
            a.gameObject.SetActive(true);
            float pop = t < 0.12f ? Mathf.Lerp(0.3f, 1.25f, t / 0.12f) : Mathf.Lerp(1.25f, 1f, Mathf.Clamp01((t - 0.12f) / 0.1f));
            a.transform.localScale = new Vector3(pop, pop, 1f);
            a.transform.localPosition = at + new Vector3(Hazard.Size * 0.5f, Hazard.Size + 0.35f, 0f);
            a.alpha = Mathf.Clamp01((1.1f - t) / 0.3f);
            if (t > 1.1f) _alertT[i] = -1f;
        }

        /// <summary>How far A leans (degrees) at full lean, just before it goes.</summary>
        private const float LeanDegrees = 14f;

        /// <summary>A's fall from full lean: slow at first, speeding up like it's really falling.</summary>
        private static float TipAngle(float k) => Mathf.Lerp(LeanDegrees, 90f, Mathf.Pow(k, 2.2f));

        /// <summary>Over a wound-up z: a bobbing ↑ that says "Shift releases me".</summary>
        private void UpdateSpringBar(Player p, Vector2 pos)
        {
            bool on = p.Form.Wound && !World.Dead;
            _springBar.gameObject.SetActive(on);
            if (!on) return;
            float bob = Mathf.Abs(Mathf.Sin(Time.unscaledTime * 5f)) * 0.15f;
            _springBar.localPosition = new Vector3(pos.x, pos.y + p.BoxHeight + 0.45f + bob, 0f);
            _springText.color = Palette.WithAlpha(Palette.Accent, 0.6f + 0.4f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 5f)));
        }

        private void RefreshAllCells(bool doors = true)
        {
            if (World == null) return;
            bool doorsChanged = doors;
            for (int y = 0; y < World.Height; y++)
            for (int x = 0; x < World.Width; x++)
            {
                int i = y * World.Width + x;
                if (_shown[i] != World.Tile(x, y) || (doorsChanged && _shown[i] == TileType.Door)) RefreshCell(x, y);
            }
        }

        private void RefreshCell(int x, int y)
        {
            int i = y * World.Width + x;
            if (_cells[i] != null)
            {
                _plates.RemoveAll(pt => pt.cell.x == x && pt.cell.y == y);
                _exits.RemoveAll(e => e == null || e.transform.parent == _cells[i].transform);
                _ghosts.RemoveAll(g => g == null || g.parent == _cells[i].transform);
                _pickupArt.RemoveAll(g => g == null || g.transform.parent == _cells[i].transform);
                _coils.Remove(new Vector2Int(x, y));
                _carets.RemoveAll(c => c.caret == null || c.caret.transform.parent == _cells[i].transform);
                Destroy(_cells[i]);
                _cells[i] = null;
            }
            TileType t = World.Tile(x, y);
            _shown[i] = t;
            if (t == TileType.Empty) return;
            TileArt.Built b = TileArt.Build(_cellsRoot, t, World.Level.GlyphAt(x, y), x, y, World.Tile, World.DoorOpenAt(x, y), _font, _mat,
                World.Level.ChannelOf(x, y));
            _cells[i] = b.Root;
            if (b.Plate != null) _plates.Add((new Vector2Int(x, y), b.Plate));
            if (b.Exit != null) _exits.Add(b.Exit);
            if (b.Ghost != null) _ghosts.Add(b.Ghost);
            if (b.Pickup != null) _pickupArt.Add(b.Pickup);
            if (b.Coil != null) _coils[new Vector2Int(x, y)] = (b.Coil, -1f);
            if (b.Caret != null) _carets.Add((new Vector2Int(x, y), b.Caret));
        }
    }
}
