using System.Collections;
using System.Collections.Generic;
using LetterPlatformer.Audio;
using LetterPlatformer.Core;
using LetterPlatformer.Sim;
using LetterPlatformer.UI;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace LetterPlatformer.Game
{
    /// <summary>
    /// The app: title → levels in order (finishing one loads the next) → the end, plus pause, options and level select.
    /// Builds its UI, camera rig, audio and level view at runtime; the scene (made by ProjectSetup) only holds this and a
    /// camera.
    /// </summary>
    public sealed class GameRoot : MonoBehaviour
    {
        public enum State { Title, Playing, Paused, Complete, LevelSelect, Options, End, Editor, CustomLevels }

        [SerializeField] private TMP_FontAsset font;
        [SerializeField] private AudioLibrary audioLibrary;
        [SerializeField] private Material spriteMaterial;

        public static GameRoot Instance { get; private set; }
        public State Current { get; private set; } = State.Title;
        public int LevelIndex { get; private set; } = -1;
        public World World => _view != null ? _view.World : null;
        public LevelView View => _view;
        public CameraRig Rig => _rig;
        public MenuList Menu => _menu;
        /// <summary>The screen title: the crossword word when one is showing, otherwise the title text.</summary>
        public string TitleText => _titleTiles != null && _titleTiles.gameObject.activeSelf ? _titleTiles.Word : _title.text;
        public string BodyText => _body.text;
        public string HudLevelText => _hudLevel.text;
        public string HudShiftsText => _hudShifts.text;
        public LevelEditor Editor => _editor;
        /// <summary>The level editor ships in every build (the team builds levels in the web build and sends them over).</summary>
        public static bool EditorAvailable => true;
        /// <summary>Dev cheats (N finishes the level): Unity Editor and development builds only.</summary>
        public static bool CheatsAvailable => Application.isEditor || Debug.isDebugBuild;
        /// <summary>The custom level being played (LevelIndex is -1 then), or null.</summary>
        public LevelData CustomLevel => _custom;
        private LevelData _custom;

#if UNITY_EDITOR
        /// <summary>Set by the "LetterPlatformer/Level Editor" menu before entering Play mode: open this level in the editor.</summary>
        public const string OpenEditorKey = "lp.openEditorOnPlay";
#endif

        private LevelView _view;
        private CameraRig _rig;
        private GameInput _input;
        private MenuList _menu;
        private Image _dim, _fade;
        private TextMeshProUGUI _title, _subtitle, _body, _hudLevel, _hudShifts, _hudTime, _hudHint, _hudRestart;
        /// <summary>The game's name, spelled in crossword squares on the title screen (one place to change it).</summary>
        public const string GameName = "zatbo's escape";
        private const int HintLevels = 10;
        private TitleTiles _titleTiles;
        private TitleParade _parade;
        private LevelGrid _grid;
        private RectTransform _restartChip;
        private Image _restartBg;
        private static readonly Color RestartChipColor = Palette.WithAlpha(Palette.Background, 0.82f);
        /// <summary>Stand still this long and the restart chip starts nudging you.</summary>
        public const float IdleNudgeSeconds = 10f;
        private float _idleSince;
        private Vector2 _idlePos;
        private int _idleShifts;
        private GameObject _hud;
        private State _returnTo = State.Title;
        private bool _busy;
        private int _playingSince;
        private LevelEditor _editor;

        private void Awake()
        {
            Instance = this;
            Application.targetFrameRate = 120;
            _input = new GameInput();

            Camera cam = Camera.main;
            if (cam == null)
            {
                cam = new GameObject("Main Camera", typeof(Camera)).GetComponent<Camera>();
                cam.tag = "MainCamera";
            }
            cam.orthographic = true;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Palette.Background;
            _rig = new GameObject("Camera Rig").AddComponent<CameraRig>();
            _rig.transform.SetParent(transform, false);
            _rig.Init(cam);

            var audio = new GameObject("Audio").AddComponent<AudioService>();
            audio.transform.SetParent(transform, false);
            audio.Init(audioLibrary);

            _view = new GameObject("Level View").AddComponent<LevelView>();
            _view.transform.SetParent(transform, false);
            _view.Init(font, spriteMaterial, _rig, _input);
            _view.Completed += OnLevelCompleted;

            BuildUi();
            WebBridge.Ensure();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            _input?.Dispose();
        }

        private void Start()
        {
            if (LevelCatalog.Count > 0) _view.Load(LevelCatalog.Levels[0]);
#if UNITY_EDITOR
            string pending = UnityEditor.SessionState.GetString(OpenEditorKey, "");
            if (pending.Length > 0)
            {
                UnityEditor.SessionState.EraseString(OpenEditorKey);
                OpenEditor(pending == "*" ? null : pending);
                return;
            }
#endif
            ShowTitle();
            StartCoroutine(Fade(1f, 0f));
        }

        private TextWave _titleWave;

        private void Update()
        {
            if (_titleWave != null) _titleWave.enabled = Current == State.Complete || Current == State.Paused;
            switch (Current)
            {
                case State.Playing:
                    // Ignore the Esc that closed the pause menu this same frame.
                    if (_input.PausePressed && Time.frameCount > _playingSince) ShowPause();
                    else if (CheatsAvailable && Keyboard.current != null && Keyboard.current.nKey.wasPressedThisFrame)
                        DebugCompleteLevel();
                    else if (EditorAvailable && Keyboard.current != null && Keyboard.current.f1Key.wasPressedThisFrame)
                        OpenEditor(World?.Level.Id, World);
                    else if (RestartChipClicked()) World?.RestartLevel();
                    UpdateHud();
                    UpdateRestartChip();
                    break;
            }
        }

        // ---------------------------------------------------------------- flow

        public void ShowTitle()
        {
            Current = State.Title;
            MusicPlayer.Request(MusicChoice.Menu);
            _view.Running = false;
            SetOverlay(" ", "a puzzle platformer about SHIFT", "");
            ShowTitleTiles(GameName, Mathf.Min(92f, 1640f / Mathf.Max(1, GameName.Length) - 4f)); // fits any name
            ((RectTransform)_subtitle.transform).anchoredPosition = new Vector2(0f, -250f);
            _parade.Show();
            _dim.color = Palette.Background; // a clean title: no level showing through
            _hud.SetActive(false);
            var items = new List<MenuList.Item>();
            int resume = FirstUnfinished();
            if (resume > 0 && resume < LevelCatalog.Count)
                items.Add(new MenuList.Item { Label = () => $"continue  ({resume + 1:00})", Confirm = () => StartLevel(resume) });
            items.Add(new MenuList.Item { Label = () => "start", Confirm = () => StartLevel(0) });
            items.Add(new MenuList.Item { Label = () => "level select", Confirm = () => ShowLevelSelect(State.Title) });
            items.Add(new MenuList.Item { Label = () => "custom levels", Confirm = ShowCustomLevels });
            items.Add(new MenuList.Item { Label = () => "options", Confirm = () => ShowOptions(State.Title) });
            if (EditorAvailable)
                items.Add(new MenuList.Item { Label = () => "<alpha=#88>level editor", Confirm = () => OpenEditor(LevelIndex >= 0 ? LevelCatalog.Levels[LevelIndex].Id : null) });
            if (Application.platform != RuntimePlatform.WebGLPlayer)
                items.Add(new MenuList.Item { Label = () => "quit", Confirm = Application.Quit });
            ShowMenu(items, null, 44f, 66f, -40f);
        }

        public void StartLevel(int index)
        {
            if (index < 0 && _custom != null) { PlayCustom(_custom.Id); return; }
            if (index < 0 || index >= LevelCatalog.Count) { ShowTitle(); return; }
            if (_busy) return;
            StartCoroutine(StartLevelRoutine(index));
        }

        /// <summary>Load and start a level immediately (tests).</summary>
        public void StartLevelNow(int index)
        {
            _custom = null;
            LevelIndex = index;
            _view.Load(LevelCatalog.Levels[index]);
            MusicPlayer.Request(MusicChoice.ForLevel(LevelCatalog.Levels[index].Music, index));
            BeginPlay();
        }

        private IEnumerator StartLevelRoutine(int index)
        {
            _busy = true;
            _menu.Show(false);
            yield return Fade(0f, 1f, 0.2f);
            StartLevelNow(index);
            yield return Fade(1f, 0f, 0.25f);
            _busy = false;
        }

        private void BeginPlay()
        {
            Current = State.Playing;
            _playingSince = Time.frameCount;
            _menu.Show(false);
            SetOverlay("", "", "");
            _dim.enabled = false;
            _hud.SetActive(true);
            _input.ClearLatches();
            _view.Running = true;
            _idleSince = Time.unscaledTime;
            UpdateHud();
            UpdateRestartChip();
        }

        public void Resume()
        {
            if (Current != State.Paused) return;
            BeginPlay();
        }

        public void ShowPause()
        {
            Current = State.Paused;
            _view.Running = false;
            SetOverlay("paused", LevelLabel(), "");
            ShowMenu(new List<MenuList.Item>
            {
                new MenuList.Item { Label = () => "resume", Confirm = Resume },
                new MenuList.Item { Label = () => "restart level  (R)", Confirm = () => { World.RestartLevel(); BeginPlay(); } },
                _custom != null
                    ? new MenuList.Item { Label = () => "custom levels", Confirm = ShowCustomLevels }
                    : new MenuList.Item { Label = () => "level select", Confirm = () => ShowLevelSelect(State.Paused) },
                new MenuList.Item { Label = () => "options", Confirm = () => ShowOptions(State.Paused) },
                new MenuList.Item { Label = () => "main menu", Confirm = () => { LevelIndex = -1; ShowTitle(); } },
            }, Resume, 40f, 60f, -20f);
        }

        private void OnLevelCompleted(World w)
        {
            if (Current == State.Editor) return; // the editor handles its own test runs
            if (_custom != null) { StartCoroutine(ShowCustomCompleteSoon(w)); return; }
            if (LevelIndex < 0) return;
            LevelData level = LevelCatalog.Levels[LevelIndex];
            int prevShifts = Progress.BestShifts(level.Id);
            float prevTime = Progress.BestTime(level.Id);
            Progress.RecordCompletion(level.Id, w.Shifts, w.Elapsed);
            StartCoroutine(ShowCompleteSoon(level, w, prevShifts, prevTime));
        }

        private IEnumerator ShowCompleteSoon(LevelData level, World w, int prevShifts, float prevTime)
        {
            Current = State.Complete;
            yield return new WaitForSecondsRealtime(0.5f);
            _view.Running = false;
            _hud.SetActive(false);
            string accent = ColorUtility.ToHtmlStringRGB(Palette.Accent);
            string shiftsBest = prevShifts < 0 ? "" : w.Shifts < prevShifts ? $"  <color=#{accent}>new best</color>" : $"  <alpha=#88>best {prevShifts}";
            string timeBest = prevTime < 0 ? "" : w.Elapsed < prevTime ? "  new best" : $"  best {Progress.FormatTime(prevTime)}";
            SetOverlay("complete", LevelLabel(),
                $"shifts  {w.Shifts}{shiftsBest}\n<size=60%><alpha=#99>time {Progress.FormatTime(w.Elapsed)}{timeBest}   ·   deaths {w.Deaths}</size>");
            bool last = LevelIndex >= LevelCatalog.Count - 1;
            ShowMenu(new List<MenuList.Item>
            {
                new MenuList.Item { Label = () => last ? "finish" : "next level", Confirm = Next },
                new MenuList.Item { Label = () => "retry", Confirm = () => StartLevel(LevelIndex) },
                new MenuList.Item { Label = () => "level select", Confirm = () => ShowLevelSelect(State.Complete) },
                new MenuList.Item { Label = () => "main menu", Confirm = ShowTitle },
            }, null, 40f, 60f, 60f);
        }

        private IEnumerator ShowCustomCompleteSoon(World w)
        {
            Current = State.Complete;
            yield return new WaitForSecondsRealtime(0.5f);
            _view.Running = false;
            _hud.SetActive(false);
            SetOverlay("complete", _custom.Title,
                $"shifts  {w.Shifts}\n<size=60%><alpha=#99>time {Progress.FormatTime(w.Elapsed)}   ·   deaths {w.Deaths}</size>");
            string id = _custom.Id;
            ShowMenu(new List<MenuList.Item>
            {
                new MenuList.Item { Label = () => "retry", Confirm = () => PlayCustom(id) },
                new MenuList.Item { Label = () => "edit it", Confirm = () => OpenEditor(id) },
                new MenuList.Item { Label = () => "custom levels", Confirm = ShowCustomLevels },
                new MenuList.Item { Label = () => "main menu", Confirm = ShowTitle },
            }, null, 40f, 60f, 60f);
        }

        /// <summary>Levels made in the editor (or imported) on this computer / browser.</summary>
        public void ShowCustomLevels()
        {
            Current = State.CustomLevels;
            MusicPlayer.Request(MusicChoice.Menu);
            _view.Running = false;
            _hud.SetActive(false);
            SetOverlay("custom levels", "", "");
            _subtitle.text = "";
            var items = new List<MenuList.Item>();
            foreach (Authoring.LevelFiles.Entry e in Authoring.LevelFiles.List(Authoring.LevelFiles.Folder.Custom))
            {
                string id = e.Id;
                string title = id;
                try { title = LevelParser.Parse(id, Authoring.LevelFiles.Read(e), true, false).Title; }
                catch (System.Exception) { title = id + "  (broken)"; }
                items.Add(new MenuList.Item { Label = () => title, Confirm = () => PlayCustom(id) });
            }
            if (items.Count == 0) _body.text = "<size=60%><alpha=#99>none yet: make one in the level editor, or import one someone sent you</size>";
            items.Add(new MenuList.Item { Label = () => "<alpha=#88>level editor", Confirm = () => OpenEditor(null) });
            items.Add(new MenuList.Item { Label = () => "back", Confirm = ShowTitle });
            float spacing = Mathf.Min(48f, 700f / Mathf.Max(1, items.Count));
            ShowMenu(items, ShowTitle, Mathf.Min(32f, spacing * 0.7f), spacing, items.Count > 2 ? 200f : 20f, 1100f);
        }

        /// <summary>Play a custom level by id (from the custom levels menu or the editor's "in game").</summary>
        public void PlayCustom(string id)
        {
            Authoring.LevelFiles.Entry? e = Authoring.LevelFiles.Find(id);
            if (e == null) { ShowCustomLevels(); return; }
            LevelData level;
            try { level = LevelParser.Parse(id, Authoring.LevelFiles.Read(e.Value), true, false); }
            catch (System.Exception ex) { Debug.LogWarning("can't play " + id + ": " + ex.Message); ShowCustomLevels(); return; }
            if (_editor != null) _editor.gameObject.SetActive(false);
            _rig.FreeCamera = false;
            _view.Visible = true;
            _view.BeforeStep = null;
            _view.TimeScale = 1f;
            _view.Frozen = false;
            _view.Scenes.Enabled = true;
            LevelIndex = -1;
            _custom = level;
            _view.Load(level);
            MusicPlayer.Request(MusicChoice.ForLevel(level.Music, -1));
            BeginPlay();
        }

        public void Next()
        {
            if (LevelIndex >= LevelCatalog.Count - 1) ShowEnd();
            else StartLevel(LevelIndex + 1);
        }

        private void ShowEnd()
        {
            Current = State.End;
            MusicPlayer.Request(MusicChoice.Menu);
            _view.Running = false;
            int total = 0;
            float time = 0f;
            foreach (LevelData l in LevelCatalog.Levels)
            {
                total += Mathf.Max(0, Progress.BestShifts(l.Id));
                time += Mathf.Max(0f, Progress.BestTime(l.Id));
            }
            SetOverlay("the end", "thanks for playing",
                $"best shifts, all levels  {total}\n<size=60%><alpha=#99>best times add up to {Progress.FormatTime(time)}</size>");
            ShowMenu(new List<MenuList.Item> { new MenuList.Item { Label = () => "main menu", Confirm = ShowTitle } }, ShowTitle, 40f, 60f, 60f);
        }

        public void ShowLevelSelect(State returnTo)
        {
            _returnTo = returnTo;
            Current = State.LevelSelect;
            MusicPlayer.Request(MusicChoice.Menu);
            _view.Running = false;
            SetOverlay(" ", "", "");
            _menu.Show(false);
            ShowTitleTiles("levels", 76f);
            var entries = new List<LevelGrid.Entry>();
            for (int i = 0; i < LevelCatalog.Count; i++)
            {
                LevelData l = LevelCatalog.Levels[i];
                bool done = Progress.IsCompleted(l.Id);
                entries.Add(new LevelGrid.Entry
                {
                    Title = l.Title,
                    Letter = l.StartLetter,
                    Unlocked = IsUnlocked(i),
                    Done = done,
                    Best = done ? $"best  {Progress.BestShifts(l.Id)} shifts  {Progress.FormatTime(Progress.BestTime(l.Id))}" : "",
                });
            }
            _grid.OnPlay = StartLevel;
            _grid.OnBack = BackFromSubmenu;
            _grid.Show(entries, Mathf.Clamp(LevelIndex >= 0 ? LevelIndex : FirstUnfinished(), 0, LevelCatalog.Count - 1));
        }

        private void ShowTitleTiles(string word, float size)
        {
            _title.text = "";
            _titleTiles.Show(word, size);
        }

        public void ShowOptions(State returnTo)
        {
            _returnTo = returnTo;
            Current = State.Options;
            SetOverlay("options", "", "");
            ShowMenu(new List<MenuList.Item>
            {
                new MenuList.Item
                {
                    Label = () => $"sound  < {GameSettings.ToSteps(GameSettings.SfxVolume)} >",
                    Adjust = d => GameSettings.SfxVolume = GameSettings.FromSteps(GameSettings.ToSteps(GameSettings.SfxVolume) + d),
                },
                new MenuList.Item
                {
                    Label = () => $"screen shake  {(GameSettings.ScreenShake ? "on" : "off")}",
                    Adjust = _ => GameSettings.ScreenShake = !GameSettings.ScreenShake,
                },
                new MenuList.Item { Label = () => "back", Confirm = BackFromSubmenu },
            }, BackFromSubmenu, 40f, 60f, -20f);
        }

        private void BackFromSubmenu()
        {
            switch (_returnTo)
            {
                case State.Paused: ShowPause(); break;
                case State.Complete:
                    if (World != null && World.Completed) StartCoroutine(ShowCompleteSoon(LevelCatalog.Levels[LevelIndex], World,
                        Progress.BestShifts(LevelCatalog.Levels[LevelIndex].Id), Progress.BestTime(LevelCatalog.Levels[LevelIndex].Id)));
                    else ShowTitle();
                    break;
                default: ShowTitle(); break;
            }
        }

        /// <summary>Editor/dev shortcut (N): finish the current level as if the exit were reached.</summary>
        public void DebugCompleteLevel()
        {
            if (Current != State.Playing || World == null || World.Completed) return;
            LevelData level = World.Level;
            for (int y = 0; y < level.Height; y++)
            for (int x = 0; x < level.Width; x++)
                if (level.Get(x, y) == TileType.Exit)
                {
                    World.Player.X = x + 0.5f;
                    World.Player.Y = y;
                    World.Step(default);
                    return;
                }
        }

        // ---------------------------------------------------------------- level editor

        /// <summary>
        /// Open the level editor on <paramref name="levelId"/> (a level or draft id; null = the first level). Pass the
        /// running <paramref name="world"/> to carry on testing from exactly where you are (F1 mid-level).
        /// </summary>
        public void OpenEditor(string levelId, World world = null)
        {
            if (!EditorAvailable) return;
            StopAllCoroutines();
            _busy = false;
            _fade.enabled = false;
            Current = State.Editor;
            MusicPlayer.Request(MusicChoice.Editor);
            _view.Running = false;
            _menu.Show(false);
            SetOverlay("", "", "");
            _hud.SetActive(false);
            if (_editor == null)
            {
                _editor = new GameObject("Level Editor").AddComponent<LevelEditor>();
                _editor.transform.SetParent(transform, false);
                _editor.Init(this, _view, _rig, _input, font, spriteMaterial);
            }
            _editor.gameObject.SetActive(true);
            _editor.Open(levelId ?? (LevelCatalog.Count > 0 ? LevelCatalog.Levels[0].Id : null), world);
        }

        /// <summary>Leave the editor for the title screen (the catalog is reloaded so saved edits are in the game).</summary>
        public void CloseEditor()
        {
            if (_editor != null) _editor.gameObject.SetActive(false);
            _rig.FreeCamera = false;
            _view.Running = false;
            _view.Visible = true;
            _view.BeforeStep = null;
            _view.TimeScale = 1f;
            _view.Frozen = false;
            _view.Scenes.Enabled = true;
            _custom = null;
            LevelCatalog.Reload();
            LevelIndex = -1;
            if (LevelCatalog.Count > 0) _view.Load(LevelCatalog.Levels[0]);
            ShowTitle();
        }

        /// <summary>Play a level from the catalog by id as the game would (the editor's "play in game" button).</summary>
        public void PlayInGame(string levelId)
        {
            if (_editor != null) _editor.gameObject.SetActive(false);
            _rig.FreeCamera = false;
            _view.Visible = true;
            _view.BeforeStep = null;
            _view.TimeScale = 1f;
            _view.Frozen = false;
            _view.Scenes.Enabled = true;
            LevelCatalog.Reload();
            int index = LevelCatalog.IndexOf(levelId);
            if (index < 0) { PlayCustom(levelId); return; }
            StartLevelNow(index);
        }

        /// <summary>Every level is open from the start: pick any.</summary>
        public bool IsUnlocked(int index) => index >= 0 && index < LevelCatalog.Count;

        private int FirstUnfinished()
        {
            for (int i = 0; i < LevelCatalog.Count; i++)
                if (!Progress.IsCompleted(LevelCatalog.Levels[i].Id)) return i;
            return LevelCatalog.Count - 1;
        }

        private string LevelLabel() =>
            _custom != null ? $"custom  ·  {_custom.Title}" :
            LevelIndex >= 0 && LevelIndex < LevelCatalog.Count ? $"{LevelIndex + 1:00}  ·  {LevelCatalog.Levels[LevelIndex].Title}" : "";

        // ---------------------------------------------------------------- UI

        private void UpdateHud()
        {
            if (World == null) return;
            _hudLevel.text = LevelLabel();
            _hudShifts.text = $"shifts  {World.Shifts}";
            _hudTime.text = Progress.FormatTime(World.Elapsed);
            // Bare controls, only while they're new (the first ten levels); no other words in the levels.
            _hudHint.text = _custom != null || LevelIndex >= HintLevels ? ""
                : World.Player.Form.Wound ? "SHIFT  let go"
                : World.IsTurret(World.Player.Form) ? "hold ← →  tip over      SHIFT  fire"
                : "← →  move      space  jump";
        }

        /// <summary>A click or tap on the restart chip.</summary>
        private bool RestartChipClicked()
        {
            Vector2? p = null;
            if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) p = Mouse.current.position.ReadValue();
            else if (Touchscreen.current != null && Touchscreen.current.primaryTouch.press.wasPressedThisFrame)
                p = Touchscreen.current.primaryTouch.position.ReadValue();
            return p != null && _restartChip != null && RectTransformUtility.RectangleContainsScreenPoint(_restartChip, p.Value, null);
        }

        /// <summary>Seconds the player has stood still (no movement, no new shifts) this screen.</summary>
        public float IdleSeconds => Time.unscaledTime - _idleSince;

        /// <summary>
        /// The restart chip, normally calm. Stand still for <see cref="IdleNudgeSeconds"/> and it nudges you: every
        /// 3 s it gives a small rock about its middle, goes bold and asks "stuck?". Any movement calms it again.
        /// </summary>
        private void UpdateRestartChip()
        {
            if (World == null || _restartChip == null) return;
            Vector2 pos = World.Player.Center;
            if ((pos - _idlePos).sqrMagnitude > 0.0025f || World.Shifts != _idleShifts || World.Dead)
            {
                _idleSince = Time.unscaledTime;
                _idlePos = pos;
                _idleShifts = World.Shifts;
            }
            float idle = IdleSeconds - IdleNudgeSeconds;
            bool nudging = idle >= 0f;
            float beat = nudging ? Mathf.Repeat(idle, 3f) : 9f;
            float kick = Mathf.Clamp01(1f - beat / 0.6f); // 1 → 0 over the first 0.6 s of each beat
            float wobble = Mathf.Sin(beat * 24f) * 1.2f * kick;
            float scale = 1f + 0.025f * kick;
            _restartChip.localRotation = Quaternion.Euler(0f, 0f, wobble);
            _restartChip.localScale = new Vector3(scale, scale, 1f);
            _restartBg.color = nudging ? Color.Lerp(RestartChipColor, Palette.WithAlpha(Palette.Accent, 0.35f), 0.25f + 0.35f * kick) : RestartChipColor;
            string label = nudging ? "stuck? restart" : "restart";
            if (_hudRestart.text != label) _hudRestart.text = label;
        }

        private void SetOverlay(string title, string subtitle, string body)
        {
            // The crossword title and level grid belong to one screen each; whoever wants them shows them again after.
            _titleTiles?.Hide();
            _parade?.Hide();
            _grid?.Hide();
            if (_view != null) _view.NotesHidden = title.Length > 0;
            if (_subtitle != null) ((RectTransform)_subtitle.transform).anchoredPosition = new Vector2(0f, -290f);
            _title.text = title;
            _subtitle.text = subtitle;
            _body.text = body;
            _dim.enabled = title.Length > 0;
            _dim.color = Palette.WithAlpha(Palette.Background, 0.9f);
            if (title.Length > 0) StartCoroutine(Pop(_title.transform));
        }

        private void ShowMenu(List<MenuList.Item> items, System.Action onBack, float size, float spacing, float y, float width = 900f)
        {
            _menu.Configure(font, size, spacing, width);
            _menu.SetItems(items);
            _menu.OnBack = onBack;
            ((RectTransform)_menu.transform).anchoredPosition = new Vector2(0f, y);
            _menu.Show(true);
        }

        private IEnumerator Pop(Transform t)
        {
            yield return Ease.Tween(0.35f, k => t.localScale = Vector3.one * Mathf.LerpUnclamped(0.6f, 1f, k), Ease.OutBack);
        }

        private IEnumerator Fade(float from, float to, float seconds = 0.35f)
        {
            _fade.enabled = true;
            yield return Ease.Tween(seconds, k => _fade.color = new Color(0f, 0f, 0f, Mathf.Lerp(from, to, k)), Ease.OutCubic);
            _fade.enabled = to > 0f;
        }

        private void BuildUi()
        {
            var canvasGo = new GameObject("UI", typeof(Canvas), typeof(CanvasScaler));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            Transform root = canvasGo.transform;

            _dim = FullScreen(root, "Dim", Palette.WithAlpha(Palette.Background, 0.9f));

            _hud = new GameObject("HUD", typeof(RectTransform));
            _hud.transform.SetParent(root, false);
            Stretch((RectTransform)_hud.transform);
            _hudLevel = Label(_hud.transform, "Level", new Vector2(0f, 1f), new Vector2(40f, -28f), 30f, Palette.Text, TextAlignmentOptions.TopLeft);
            _hudShifts = Label(_hud.transform, "Shifts", new Vector2(0f, 1f), new Vector2(40f, -70f), 24f, Palette.Station, TextAlignmentOptions.TopLeft);
            _hudTime = Label(_hud.transform, "Time", new Vector2(0f, 1f), new Vector2(40f, -102f), 18f, Palette.WithAlpha(Palette.Text, 0.4f), TextAlignmentOptions.TopLeft);
            _hudHint = Label(_hud.transform, "Hint", new Vector2(0.5f, 0f), new Vector2(0f, 20f), 20f, Palette.WithAlpha(Palette.Text, 0.35f), TextAlignmentOptions.Bottom);
            // Restart is the one key you always need in a puzzle game: a big key-cap chip top-right (clickable too), which
            // nudges you if you stand still for a while (UpdateRestartChip).
            var chipGo = new GameObject("Restart", typeof(RectTransform), typeof(Image));
            chipGo.transform.SetParent(_hud.transform, false);
            _restartChip = (RectTransform)chipGo.transform;
            // Pivot in the middle so the stuck nudge rocks in place rather than swinging from a corner.
            _restartChip.anchorMin = _restartChip.anchorMax = new Vector2(1f, 1f);
            _restartChip.pivot = new Vector2(0.5f, 0.5f);
            _restartChip.sizeDelta = new Vector2(400f, 92f);
            _restartChip.anchoredPosition = new Vector2(-36f - 200f, -24f - 46f);
            _restartBg = chipGo.GetComponent<Image>();
            _restartBg.color = RestartChipColor;
            _restartBg.raycastTarget = false;
            var keyGo = new GameObject("Key", typeof(RectTransform), typeof(Image));
            keyGo.transform.SetParent(_restartChip, false);
            var krt = (RectTransform)keyGo.transform;
            krt.anchorMin = krt.anchorMax = krt.pivot = new Vector2(0f, 0.5f);
            krt.anchoredPosition = new Vector2(14f, 0f);
            krt.sizeDelta = new Vector2(68f, 68f);
            keyGo.GetComponent<Image>().color = Palette.Accent;
            keyGo.GetComponent<Image>().raycastTarget = false;
            TextMeshProUGUI key = Label(keyGo.transform, "R", new Vector2(0.5f, 0.5f), Vector2.zero, 48f, Palette.Background, TextAlignmentOptions.Center);
            key.rectTransform.sizeDelta = new Vector2(68f, 68f);
            key.text = "<b>R</b>";
            _hudRestart = Label(_restartChip, "Label", new Vector2(0f, 0.5f), new Vector2(100f, 0f), 42f, Palette.Accent, TextAlignmentOptions.Left);
            _hudRestart.rectTransform.sizeDelta = new Vector2(400f, 80f);
            _hudRestart.text = "restart";
            _hudHint.text = "move  arrows / A D      jump  space      SHIFT  shift / X      pause  esc";
            _hud.SetActive(false);

            _title = Label(root, "Title", new Vector2(0.5f, 1f), new Vector2(0f, -150f), 104f, Palette.Accent, TextAlignmentOptions.Top);
            _titleWave = _title.gameObject.AddComponent<TextWave>();
            _title.characterSpacing = 6f;
            _subtitle = Label(root, "Subtitle", new Vector2(0.5f, 1f), new Vector2(0f, -290f), 34f, Palette.Text, TextAlignmentOptions.Top);
            _body = Label(root, "Body", new Vector2(0.5f, 0.5f), new Vector2(0f, 150f), 46f, Palette.Text, TextAlignmentOptions.Center);

            var tilesGo = new GameObject("Title Tiles", typeof(RectTransform));
            tilesGo.transform.SetParent(root, false);
            var trt = (RectTransform)tilesGo.transform;
            trt.anchorMin = trt.anchorMax = new Vector2(0.5f, 1f);
            trt.anchoredPosition = new Vector2(0f, -140f);
            _titleTiles = tilesGo.AddComponent<TitleTiles>();
            _titleTiles.Init(font);
            _titleTiles.Hide();

            var paradeGo = new GameObject("Title Parade", typeof(RectTransform));
            paradeGo.transform.SetParent(root, false);
            ((RectTransform)paradeGo.transform).anchorMin = ((RectTransform)paradeGo.transform).anchorMax = new Vector2(0.5f, 0.5f);
            ((RectTransform)paradeGo.transform).anchoredPosition = new Vector2(0f, 30f);
            _parade = paradeGo.AddComponent<TitleParade>();
            _parade.Hide();

            var gridGo = new GameObject("Level Grid", typeof(RectTransform));
            gridGo.transform.SetParent(root, false);
            var grt = (RectTransform)gridGo.transform;
            grt.anchorMin = grt.anchorMax = new Vector2(0.5f, 0.5f);
            grt.anchoredPosition = new Vector2(0f, 30f);
            _grid = gridGo.AddComponent<LevelGrid>();
            _grid.Init(font);

            var menuGo = new GameObject("Menu", typeof(RectTransform));
            menuGo.transform.SetParent(root, false);
            var mrt = (RectTransform)menuGo.transform;
            mrt.anchorMin = mrt.anchorMax = new Vector2(0.5f, 0.5f);
            mrt.pivot = new Vector2(0.5f, 1f);
            mrt.sizeDelta = new Vector2(1100f, 800f);
            _menu = menuGo.AddComponent<MenuList>();
            _menu.Configure(font, 44f, 66f);

            _fade = FullScreen(root, "Fade", Color.black);
        }

        private static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        private static Image FullScreen(Transform parent, string name, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            Stretch((RectTransform)go.transform);
            var img = go.GetComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        private TextMeshProUGUI Label(Transform parent, string name, Vector2 anchor, Vector2 pos, float size, Color color, TextAlignmentOptions align)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = anchor;
            rt.anchoredPosition = pos;
            rt.sizeDelta = new Vector2(1800f, size * 3f);
            var t = go.AddComponent<TextMeshProUGUI>();
            t.font = font;
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.raycastTarget = false;
            return t;
        }
    }
}
