using System;
using System.Collections.Generic;
using System.IO;
using LetterPlatformer.Authoring;
using LetterPlatformer.Core;
using LetterPlatformer.Sim;
using TMPro;
using UnityEngine;

namespace LetterPlatformer.Game
{
    /// <summary>
    /// In-game level editor (every build: the team makes levels in the web build and sends them over). Paint the level with the game's own art, then Tab
    /// straight into a test run — from the start, from any cell with any letter, or carrying on a paused run after
    /// editing the room around it. Quick save/load states, slow motion, frame step, god mode and teleport make it quick
    /// to poke at one puzzle section; jump arcs show what each letter can reach; a clean run from the start can be saved
    /// as the level's solution script, which the tests then replay.
    /// Split across files: this one (document, files, testing), LevelEditorInput.cs (mouse and keys) and
    /// LevelEditorGui.cs (panels). Controls are listed in docs/LEVEL_EDITOR.md and in the editor's help (F1).
    /// </summary>
    public sealed partial class LevelEditor : MonoBehaviour
    {
        public enum Mode { Edit, Play }
        public enum Tool { Brush, Rect, Fill, Select, Note, Wire }

        /// <summary>Number keys 1..0 pick these.</summary>
        public static readonly char[] Hotbar = { '#', '+', '&', '-', '|', '^', '~', '"', '_', '>' };

        public static IReadOnlyList<char> TestForms
        {
            get
            {
                if (_testForms != null) return _testForms;
                _testForms = new List<char>();
                foreach (char f in EditorFamilies) { _testForms.Add(f); _testForms.Add(char.ToUpperInvariant(f)); }
                return _testForms;
            }
        }
        private static List<char> _testForms;

        /// <summary>Letters kept in the game but not offered in the editor for now (o/O: no shift rules designed yet).</summary>
        public static readonly char[] HiddenFamilies = { 'o' };

        /// <summary>The letter families the editor offers (start as, test as, swap stations).</summary>
        public static IEnumerable<char> EditorFamilies
        {
            get
            {
                foreach (char f in LetterForms.Families)
                    if (Array.IndexOf(HiddenFamilies, f) < 0) yield return f;
            }
        }

        // ---------------------------------------------------------------- wiring

        private GameRoot _game;
        private LevelView _view;
        private CameraRig _rig;
        private GameInput _input;
        private TMP_FontAsset _font;
        private Material _mat;
        private Camera _cam;
        private DocView _dv;

        public void Init(GameRoot game, LevelView view, CameraRig rig, GameInput input, TMP_FontAsset font, Material mat)
        {
            _game = game;
            _view = view;
            _rig = rig;
            _input = input;
            _font = font;
            _mat = mat;
            _cam = rig.Camera != null ? rig.Camera : Camera.main;
            _dv = new DocView(transform, font, mat);
            _view.Completed += OnRunCompleted;
            WebBridge.Ensure();
            WebBridge.Pasted += OnWebPaste;
            StartCoroutine(PaletteIcons.Build(PaletteGlyphs, font, mat));
        }

        private void OnDestroy()
        {
            if (_view != null) _view.Completed -= OnRunCompleted;
            WebBridge.Pasted -= OnWebPaste;
            SaveRecoveryNow();
        }

        private void OnApplicationQuit() => SaveRecoveryNow();

        // ---------------------------------------------------------------- state

        public Mode Current { get; private set; } = Mode.Edit;
        public Tool CurrentTool { get; set; } = Tool.Brush;
        public char Brush { get; set; } = '#';
        public char TestForm { get; set; } = 'a';
        public bool ShowReach { get; set; } = true;
        public bool ShowTrail { get; set; } = true;
        public bool God { get; private set; }
        public float Speed { get; private set; } = 1f;
        public bool FreeCamInPlay { get; private set; }

        public LevelDoc Doc { get; private set; }
        public LevelFiles.Folder Folder { get; private set; } = LevelFiles.Folder.Drafts;
        /// <summary>A game level inside a build: edits are saved as a custom copy.</summary>
        public bool ReadOnly { get; private set; }
        /// <summary>Cut-scenes play during test runs (off: they're skipped as they trigger).</summary>
        public bool PlayScenes
        {
            get => _view == null || _view.Scenes == null || _view.Scenes.Enabled;
            set { if (_view != null && _view.Scenes != null) _view.Scenes.Enabled = value; }
        }
        /// <summary>Bumped on every change to <see cref="Doc"/>.</summary>
        public int Version { get; private set; }
        public World TestWorld => _view != null ? _view.World : null;
        public InputRecording Recording => _rec;
        public bool RecordingValid => _recValid;
        public bool HasPausedRun => _suspended != null;
        public bool HasQuickSave => _quick != null;

        private readonly DocHistory _history = new DocHistory();
        private string _path;
        private DateTime _stamp;
        private string _savedText = "";
        private int _dirtyVersion = -1;
        private bool _dirty;
        private float _recoveryTimer;
        private LevelData _playable;
        private int _playableVersion = -1;
        private string _playableError;

        // test runs
        private enum StartKind { FromStart, FromSpot }
        private StartKind _startKind;
        private Vector2 _spot;
        private char _spotForm;
        private World _suspended;
        private int _suspendedVersion;
        private Vector2Int _offsetSinceSuspend;
        private int _runVersion;
        private readonly InputRecording _rec = new InputRecording();
        private bool _recValid;
        private string _recInvalidWhy = "";
        private World _completed;
        private bool _confirmOverwrite;
        private readonly List<Vector2> _trail = new List<Vector2>();
        private World _quick;
        private int _quickVersion, _quickRecCount;
        private bool _quickRecValid;
        private string _quickRecWhy = "";
        private Vector2Int _quickOffset;

        // solution check
        private readonly List<Vector2> _solutionPath = new List<Vector2>();
        private string _solutionResult;
        private bool _solutionOk;
        private int _solutionVersion = -1;
        public bool ShowSolutionPath { get; set; } = true;

        // camera
        private Vector2 _camPos;
        private float _zoom = 10f;

        // messages
        private string _message = "";
        private float _messageUntil;
        private bool _messageBad;

        public bool Dirty
        {
            get
            {
                if (Doc == null) return false;
                if (_dirtyVersion != Version)
                {
                    _dirtyVersion = Version;
                    _dirty = Doc.ToText() != _savedText;
                }
                return _dirty;
            }
        }

        /// <summary>The level as the sim sees it (lenient: no start/exit needed). Null if it can't be built.</summary>
        public LevelData Playable
        {
            get
            {
                if (_playableVersion != Version)
                {
                    _playableVersion = Version;
                    try { _playable = Doc.ToLevelData(); _playableError = null; }
                    catch (LevelFormatException e) { _playable = null; _playableError = e.Message; }
                }
                return _playable;
            }
        }

        public string Message => Time.unscaledTime < _messageUntil ? _message : "";

        public void Say(string message, bool bad = false)
        {
            _message = message;
            _messageBad = bad;
            _messageUntil = Time.unscaledTime + (bad ? 6f : 3.5f);
            if (bad) Debug.Log("[level editor] " + message);
        }

        // ---------------------------------------------------------------- opening

        /// <summary>
        /// Open a level (or draft) by id; null opens a new room. With <paramref name="running"/>, that run is kept paused
        /// so Tab carries on from exactly there.
        /// </summary>
        public void Open(string id, World running = null)
        {
            LevelFiles.Entry? entry = id != null ? LevelFiles.Find(id) : null;
            if (entry == null)
            {
                if (id != null) Say($"no level file '{id}': new room", true);
                NewLevel(LevelFiles.SuggestId());
            }
            else if (!Load(entry.Value)) return;

            _suspended = null;
            _quick = null;
            _completed = null;
            if (running != null && running.Level.Id == Doc.Id)
            {
                // Arrived from the game mid-level (F1): keep that run paused here. It ran on the saved file.
                _suspended = running;
                _suspendedVersion = Version;
                _offsetSinceSuspend = Vector2Int.zero;
                _recValid = false;
                _recInvalidWhy = "started in the game";
            }
            Vector2Int start = Doc.FindStart() ?? Vector2Int.zero;
            EnterEdit(frameScreen: running != null ? running.Screen
                : new Vector2Int(start.x / Doc.ScreenW, start.y / Doc.ScreenH));
        }

        private bool Load(LevelFiles.Entry e)
        {
            LevelDoc doc;
            string text;
            try
            {
                text = LevelFiles.Read(e);
                doc = LevelDoc.FromText(e.Id, text);
            }
            catch (Exception ex) when (ex is LevelFormatException || ex is IOException)
            {
                Say($"can't open {e.Id}: {ex.Message}", true);
                if (Doc == null) NewLevel(LevelFiles.SuggestId());
                return false;
            }
            SetDoc(doc, e.Folder, e.Path, doc.ToText());
            ReadOnly = e.ReadOnly;
            _stamp = LevelFiles.Stamp(e.Path);
            _pendingRecovery = null;
            string rec = LevelFiles.RecoveryPath(e.Id);
            if (File.Exists(rec))
            {
                string r = File.ReadAllText(rec);
                if (r != _savedText) _pendingRecovery = r;
                else LevelFiles.ClearRecovery(e.Id);
            }
            Say($"opened {e.Id}" + (e.ReadOnly ? "  (a game level: saving makes your own copy)" : $"  ({FolderName(e.Folder)})"));
            return true;
        }

        public void NewLevel(string id, int screensX = 1, int screensY = 1)
        {
            LevelDoc doc = LevelDoc.NewRoom(id, screensX, screensY);
            LevelFiles.Folder folder = LevelFiles.NewLevelFolder;
            SetDoc(doc, folder, LevelFiles.PathOf(id, folder), "");
            ReadOnly = false;
            _stamp = DateTime.MinValue;
            _pendingRecovery = null;
            _suspended = null;
            _quick = null;
            FrameScreen(Vector2Int.zero);
            Say($"new level {id}: Ctrl+S saves it ({FolderName(folder)})");
        }

        public static string FolderName(LevelFiles.Folder f) => f switch
        {
            LevelFiles.Folder.Game => "in the game",
            LevelFiles.Folder.Drafts => "drafts",
            _ => "custom levels",
        };

        private void SetDoc(LevelDoc doc, LevelFiles.Folder folder, string path, string savedText)
        {
            Doc = doc;
            Folder = folder;
            _path = path;
            _savedText = savedText;
            _history.Reset(doc);
            _selection = null;
            _floating = null;
            _noteIndex = -1;
            _sceneIndex = -1;
            _sceneTextFor = -1;
            _solutionPath.Clear();
            _solutionResult = null;
            Bump();
            _idField = doc.Id;
            _titleField = doc.Title;
        }

        // ---------------------------------------------------------------- editing

        private void Bump()
        {
            Version++;
            _completed = null;
        }

        /// <summary>The document changed. <paramref name="commit"/> makes it one undo step (false mid-stroke).</summary>
        public void Changed(string label, bool commit = true)
        {
            Bump();
            if (commit) Commit(label);
        }

        public void Commit(string label)
        {
            if (_history.Commit(Doc, label)) _recoveryTimer = 1.5f;
        }

        public void Undo()
        {
            CancelFloating();
            LevelDoc d = _history.Undo(out string label);
            if (d == null) { Say("nothing to undo"); return; }
            ReplaceDoc(d);
            Say("undo " + label);
        }

        public void Redo()
        {
            LevelDoc d = _history.Redo(out string label);
            if (d == null) { Say("nothing to redo"); return; }
            ReplaceDoc(d);
            Say("redo " + label);
        }

        private void ReplaceDoc(LevelDoc d)
        {
            if (d.Width != Doc.Width || d.Height != Doc.Height) _offsetSinceSuspend = Vector2Int.zero;
            d.Id = Doc.Id; // renames aren't undone (they move files)
            Doc = d;
            _titleField = d.Title;
            if (_noteIndex >= d.Notes.Count) _noteIndex = -1;
            if (_sceneIndex >= d.Scenes.Count) _sceneIndex = -1;
            _sceneTextFor = -1;
            Bump();
        }

        /// <summary>Paint one cell (no undo step: call <see cref="Commit"/> when the stroke ends).</summary>
        public bool PaintCell(int x, int y, char g)
        {
            if (!Doc.Set(x, y, g)) return false;
            Bump();
            return true;
        }

        public void Resize(int left, int right, int down, int up)
        {
            int sx = Doc.ScreensX + left + right, sy = Doc.ScreensY + down + up;
            if (sx < 1 || sy < 1) { Say("a level needs at least one screen", true); return; }
            if (sx * sy > 16) { Say("16 screens is plenty", true); return; }
            Vector2Int offset = Doc.Resize(left, right, down, up);
            _offsetSinceSuspend += offset;
            _quickOffset += offset;
            _camPos += (Vector2)offset;
            _selection = null;
            Changed($"resize to {Doc.ScreensX}x{Doc.ScreensY}");
            Say($"level is now {Doc.ScreensX} x {Doc.ScreensY} screens");
        }

        /// <summary>Switch between the default 16x9 screens and the first levels' big 32x18 ones.</summary>
        public void SetScreenSize(int w, int h)
        {
            if (!Doc.SetScreenSize(w, h)) return;
            _selection = null;
            Changed($"screens {w}x{h}");
            Say($"screens are now {w} x {h} tiles; the level is {Doc.ScreensX} x {Doc.ScreensY} screens");
            FrameAll();
        }

        public void SetStartLetter(char c)
        {
            if (Doc.StartLetter == c) return;
            Doc.StartLetter = c;
            Changed("start letter " + c);
        }

        public void SetTitle(string title)
        {
            title = title.Trim();
            if (title.Length == 0 || title == Doc.Title) return;
            Doc.Title = title;
            Changed("title");
        }

        // ---------------------------------------------------------------- wiring (plates → doors)

        /// <summary>The wire being edited with the wire tool (0: none picked).</summary>
        public int WireChannel { get; private set; }

        private static bool IsWireable(char g) => g == '-' || g == '|';

        /// <summary>Wire tool click: pick up a plate/door's wire (or start a new one), or add the cell to the wire you hold.</summary>
        public void WireClick(Vector2Int cell)
        {
            if (!Doc.InBounds(cell.x, cell.y) || !IsWireable(Doc.Get(cell)))
            {
                WireChannel = 0;
                return;
            }
            Doc.Wires.TryGetValue(cell, out int current);
            if (WireChannel == 0)
            {
                if (current > 0) { WireChannel = current; Say($"wire {current}: click plates and doors to add them, right-click to unhook"); return; }
                WireChannel = NextChannel();
                Doc.Wires[cell] = WireChannel;
                Changed("new wire");
                Say($"new wire {WireChannel}: now click the doors (and other plates) it should work with");
                return;
            }
            if (current == WireChannel) return;
            Doc.Wires[cell] = WireChannel;
            Changed("wire");
        }

        /// <summary>Right-click with the wire tool: unhook a plate/door (it goes back to the unwired group).</summary>
        public void Unwire(Vector2Int cell)
        {
            if (!Doc.Wires.Remove(cell)) return;
            Changed("unwire");
        }

        public void ClearWirePick() => WireChannel = 0;

        private int NextChannel()
        {
            int max = 0;
            foreach (int c in Doc.Wires.Values) max = Mathf.Max(max, c);
            return max + 1;
        }

        private readonly List<Vector2> _wireLine = new List<Vector2>(2);
        private int _wireLines;

        /// <summary>Lines from each plate to each door on the same wire, in the wire's colour.</summary>
        private void DrawWires()
        {
            var plates = new Dictionary<int, List<Vector2>>();
            var doors = new Dictionary<int, List<Vector2>>();
            foreach (var kv in Doc.Wires)
            {
                char g = Doc.Get(kv.Key);
                if (!IsWireable(g)) continue;
                var into = g == '-' ? plates : doors;
                if (!into.TryGetValue(kv.Value, out var list)) into[kv.Value] = list = new List<Vector2>();
                list.Add(new Vector2(kv.Key.x + 0.5f, kv.Key.y + 0.5f));
            }
            int n = 0;
            bool tool = CurrentTool == Tool.Wire;
            foreach (var kv in plates)
            {
                if (!doors.TryGetValue(kv.Key, out var ds)) continue;
                Color c = Palette.WithAlpha(Palette.ForChannel(kv.Key), tool ? (kv.Key == WireChannel || WireChannel == 0 ? 0.95f : 0.35f) : 0.45f);
                foreach (Vector2 a in kv.Value)
                foreach (Vector2 b in ds)
                {
                    _wireLine.Clear();
                    _wireLine.Add(a);
                    _wireLine.Add(b);
                    _dv.Line("wire" + n++, _wireLine, c, tool ? 0.09f : 0.05f, false, 37);
                }
            }
            for (int k = n; k < _wireLines; k++) _dv.HideLine("wire" + k);
            _wireLines = n;
            if (tool && WireChannel > 0)
            {
                int m = 0;
                foreach (var kv in Doc.Wires)
                    if (kv.Value == WireChannel && IsWireable(Doc.Get(kv.Key)))
                        _dv.Box("wirepick" + m++, new Rect(kv.Key.x, kv.Key.y, 1, 1), Palette.ForChannel(WireChannel), 0.08f, 44);
                for (int k = m; k < _wirePicks; k++) _dv.HideLine("wirepick" + k);
                _wirePicks = m;
            }
            else { for (int k = 0; k < _wirePicks; k++) _dv.HideLine("wirepick" + k); _wirePicks = 0; }
        }

        private int _wirePicks;

        // ---------------------------------------------------------------- cut-scenes

        public void SelectScene(int i)
        {
            _sceneIndex = i;
            _sceneTextFor = -1;
        }

        public void AddScene(SceneTrigger trigger)
        {
            string name = trigger == SceneTrigger.Start ? "intro" : trigger == SceneTrigger.Exit ? "outro" : "area";
            string candidate = name;
            for (int k = 2; Doc.Scenes.Exists(x => x.Name == candidate); k++) candidate = name + k;
            var sc = new SceneDef { Name = candidate, Trigger = trigger };
            if (trigger == SceneTrigger.Enter)
            {
                Vector2Int c = _hoverInside ? _hover : new Vector2Int(Doc.Width / 2, 1);
                sc.Area = _selection ?? new RectInt(c.x - 1, c.y, 3, 3);
            }
            sc.Steps.Add(new SceneStep { Kind = SceneStepKind.Say, Who = Doc.StartLetter.ToString(), Text = "..." });
            Doc.Scenes.Add(sc);
            Changed("add scene");
            SelectScene(Doc.Scenes.Count - 1);
            Say(trigger == SceneTrigger.Enter ? "area scene added: select an area (V) and press '= selection' to move it" : "scene added: write its steps in the side panel");
        }

        public void DeleteScene(int i)
        {
            if (i < 0 || i >= Doc.Scenes.Count) return;
            Doc.Scenes.RemoveAt(i);
            Changed("delete scene");
            SelectScene(-1);
        }

        public void RenameScene(int i, string name)
        {
            name = name.Trim();
            SceneDef sc = Doc.Scenes[i];
            if (!SceneDef.IsValidName(name) || Doc.Scenes.Exists(x => x != sc && x.Name == name))
            {
                Say("scene names: letters, digits, _ or -, and unique", true);
                _sceneNameField = sc.Name;
                return;
            }
            sc.Name = name;
            Changed("rename scene");
        }

        public void SetSceneTrigger(int i, SceneTrigger t)
        {
            SceneDef sc = Doc.Scenes[i];
            if (sc.Trigger == t) return;
            sc.Trigger = t;
            if (t == SceneTrigger.Enter && sc.Area.width == 0)
                sc.Area = _selection ?? new RectInt(Doc.Width / 2 - 1, 1, 3, 3);
            Changed("scene trigger");
        }

        public void SetSceneArea(int i)
        {
            if (_selection == null) return;
            Doc.Scenes[i].Area = _selection.Value;
            Changed("scene area");
        }

        /// <summary>Replace a scene's steps from text. On a parse error the doc keeps the last good steps.</summary>
        public bool SetSceneSteps(int i, string text)
        {
            List<SceneStep> steps = SceneDef.ParseSteps(text, out string error);
            _sceneError = error;
            if (steps == null) return false;
            SceneDef sc = Doc.Scenes[i];
            sc.Steps.Clear();
            sc.Steps.AddRange(steps);
            Bump();
            _sceneTextVersion = Version;
            _pendingTextCommit = true;
            return true;
        }

        /// <summary>Test from the start and play scene <paramref name="i"/> straight away.</summary>
        public void PreviewScene(int i)
        {
            if (i < 0 || i >= Doc.Scenes.Count || !PlayFromStart()) return;
            World w = _view.World;
            w.SkipStartScenes();
            PlayScenes = true;
            SceneDef sc = w.Level.Scenes.Find(x => x.Name == Doc.Scenes[i].Name);
            if (sc != null) _view.Scenes.Begin(w, sc);
            Taint("previewed a scene");
        }

        private void DrawSceneAreas()
        {
            int n = 0;
            for (int i = 0; i < Doc.Scenes.Count; i++)
            {
                SceneDef sc = Doc.Scenes[i];
                if (sc.Trigger != SceneTrigger.Enter) continue;
                bool sel = i == _sceneIndex;
                Color c = Palette.WithAlpha(Palette.Spring, sel ? 0.95f : 0.5f);
                _dv.Box("scene" + n, new Rect(sc.Area.x, sc.Area.y, sc.Area.width, sc.Area.height), c, sel ? 0.08f : 0.05f, 38);
                _dv.Label("scene" + n, "scene " + sc.Name, new Vector2(sc.Area.x + 0.1f, sc.Area.yMax + 0.05f), c, 0.6f);
                n++;
            }
            for (int k = n; k < _sceneLabelCount; k++) { _dv.HideLine("scene" + k); _dv.HideLabels("scene" + k); }
            _sceneLabelCount = n;
            if (_sceneIndex >= 0 && _sceneIndex < Doc.Scenes.Count)
                foreach (SceneStep st in Doc.Scenes[_sceneIndex].Steps)
                    if (st.Kind == SceneStepKind.Look)
                    {
                        _dv.Box("scenelook", new Rect(st.X - 0.3f, st.Y - 0.3f, 0.6f, 0.6f), Palette.WithAlpha(Palette.Spring, 0.9f), 0.06f, 38);
                        return;
                    }
            _dv.HideLine("scenelook");
        }

        private int _sceneLabelCount;

        // ---------------------------------------------------------------- files

        public bool Save()
        {
            if (ReadOnly)
            {
                ShowSaveAs(LevelFiles.Folder.Custom);
                Say("game levels can't be changed here: save your version as a custom level");
                return false;
            }
            if (!LevelFiles.IsValidId(Doc.Id)) { Say("level id must be letters, digits, _ or -", true); return false; }
            string text = Doc.ToText();
            try { LevelFiles.Write(_path, text); }
            catch (Exception e) { Say("save failed: " + e.Message, true); return false; }
            LevelFiles.AddRevision(Doc.Id, text);
            _savedText = text;
            _dirtyVersion = -1;
            _stamp = LevelFiles.Stamp(_path);
            LevelFiles.ClearRecovery(Doc.Id);
            _pendingRecovery = null;
            _externalChange = false;
            if (Folder == LevelFiles.Folder.Game) LevelCatalog.Reload();
            List<string> problems = Doc.Problems();
            string where = FolderName(Folder);
            if (problems.Count > 0) Say($"saved ({where}), but: {string.Join(", ", problems)}", true);
            else Say($"saved {Doc.Id} ({where})");
            return true;
        }

        /// <summary>
        /// Save the level under a new id (and folder) and keep editing that one. The old file stays as it was; its
        /// solution is copied along (it still solves the same level).
        /// </summary>
        public bool SaveAs(string id, LevelFiles.Folder folder)
        {
            id = id.Trim();
            if (!LevelFiles.IsValidId(id)) { Say("level id must be letters, digits, _ or -", true); return false; }
            if (LevelFiles.Exists(id)) { Say($"'{id}' already exists", true); return false; }
            if (!LevelFiles.CanWriteProject && folder != LevelFiles.Folder.Custom) folder = LevelFiles.Folder.Custom;
            string solution = HasSolutionFile ? SafeRead(SolutionPath) : null;
            string oldId = Doc.Id;
            Doc.Id = id;
            string path = LevelFiles.PathOf(id, folder);
            string text = Doc.ToText();
            try
            {
                LevelFiles.Write(path, text);
                if (solution != null) LevelFiles.Write(LevelFiles.SolutionPath(id, folder), solution);
            }
            catch (Exception e)
            {
                Doc.Id = oldId;
                Say("save failed: " + e.Message, true);
                return false;
            }
            LevelFiles.ClearRecovery(oldId);
            LevelFiles.AddRevision(id, text);
            Folder = folder;
            ReadOnly = false;
            _path = path;
            _savedText = text;
            _dirtyVersion = -1;
            _stamp = LevelFiles.Stamp(path);
            _pendingRecovery = null;
            _externalChange = false;
            _idField = id;
            _solutionVersion = -1;
            Bump();
            if (folder == LevelFiles.Folder.Game) LevelCatalog.Reload();
            Say($"saved as {id} ({FolderName(folder)})");
            return true;
        }

        /// <summary>Delete the level file (and its solution). The editor moves on to a new room.</summary>
        public void DeleteLevel()
        {
            if (ReadOnly) { Say("game levels can't be deleted here", true); return; }
            string id = Doc.Id;
            try
            {
                LevelFiles.Delete(_path);
                LevelFiles.Delete(SolutionPath);
            }
            catch (Exception e) { Say("delete failed: " + e.Message, true); return; }
            LevelFiles.ClearRecovery(id);
            if (Folder == LevelFiles.Folder.Game) LevelCatalog.Reload();
            NewLevel(LevelFiles.SuggestId());
            EnterEdit(Vector2Int.zero);
            Say($"deleted {id} (its saved history is still in the history list of a level with that id)");
        }

        private static string SafeRead(string path)
        {
            try { return System.IO.File.Exists(path) ? System.IO.File.ReadAllText(path) : null; }
            catch (Exception) { return null; }
        }

        /// <summary>Where this level's solution lives (Tests/Solutions for game levels and drafts).</summary>
        public string SolutionPath => LevelFiles.SolutionPath(Doc.Id, Folder);

        /// <summary>Rename the level (and its solution file). Returns false with a message if the id is bad or taken.</summary>
        public bool Rename(string id)
        {
            id = id.Trim();
            if (id == Doc.Id) return true;
            if (ReadOnly) { Say("save your own copy first (Ctrl+S)", true); return false; }
            if (!LevelFiles.IsValidId(id)) { Say("level id must be letters, digits, _ or -", true); return false; }
            if (LevelFiles.Find(id) != null) { Say($"'{id}' already exists", true); return false; }
            string old = Doc.Id;
            string newPath = LevelFiles.PathOf(id, Folder);
            try
            {
                if (File.Exists(_path)) LevelFiles.Move(_path, newPath);
                string oldSolution = LevelFiles.SolutionPath(old, Folder);
                if (File.Exists(oldSolution)) LevelFiles.Move(oldSolution, LevelFiles.SolutionPath(id, Folder));
                LevelFiles.ClearRecovery(old);
                LevelFiles.RenameRevisions(old, id);
            }
            catch (Exception e) { Say("rename failed: " + e.Message, true); return false; }
            Doc.Id = id;
            _path = newPath;
            _stamp = LevelFiles.Stamp(_path);
            Bump();
            if (Folder == LevelFiles.Folder.Game) LevelCatalog.Reload();
            Say($"renamed {old} → {id}");
            return true;
        }

        /// <summary>Move between the game's levels, drafts and custom levels (Unity Editor). The solution moves along.</summary>
        public void MoveTo(LevelFiles.Folder folder)
        {
            if (folder == Folder) return;
            if (ReadOnly || !LevelFiles.CanWriteProject) { Say("levels can only be moved in the Unity Editor", true); return; }
            string to = LevelFiles.PathOf(Doc.Id, folder);
            try
            {
                if (File.Exists(_path)) LevelFiles.Move(_path, to);
                string fromSolution = LevelFiles.SolutionPath(Doc.Id, Folder), toSolution = LevelFiles.SolutionPath(Doc.Id, folder);
                if (fromSolution != toSolution && File.Exists(fromSolution)) LevelFiles.Move(fromSolution, toSolution);
            }
            catch (Exception e) { Say("move failed: " + e.Message, true); return; }
            Folder = folder;
            _path = to;
            _stamp = LevelFiles.Stamp(_path);
            _solutionVersion = -1;
            LevelCatalog.Reload();
            Say(folder == LevelFiles.Folder.Game ? $"{Doc.Id} is in the game now (file-name order)" : $"{Doc.Id} moved to {FolderName(folder)}");
        }

        /// <summary>Load a saved copy of this level as an (undoable, unsaved) edit.</summary>
        public void RestoreRevision(LevelFiles.Revision r)
        {
            try
            {
                LevelDoc d = LevelDoc.FromText(Doc.Id, File.ReadAllText(r.Path));
                ReplaceDoc(d);
                Commit("restore " + r.Time.ToString("HH:mm"));
                Say($"restored the version from {r.Time:d MMM HH:mm} (not saved yet; Ctrl+Z undoes it)");
            }
            catch (Exception e) when (e is LevelFormatException || e is IOException) { Say("that copy can't be read: " + e.Message, true); }
        }

        public void JumpHistory(int index)
        {
            CancelFloating();
            LevelDoc d = _history.JumpTo(index);
            if (d != null) ReplaceDoc(d);
        }

        // ---------------------------------------------------------------- sharing

        /// <summary>This level (and its solution) as share text.</summary>
        public string ShareText() => LevelShare.Pack(new LevelShare.Item
        {
            Id = Doc.Id,
            Level = Doc.ToText(),
            Solution = HasSolutionFile ? SafeRead(SolutionPath) : null,
        });

        /// <summary>Copy this level to the clipboard and save it as a file to send to someone.</summary>
        public void ExportCurrent()
        {
            string text = ShareText();
            WebBridge.CopyText(text);
            string where = WebBridge.Download(Doc.Id + ".txt", text);
            Say(where != null ? $"exported {Doc.Id}: copied to the clipboard and saved to {where}" : $"copied {Doc.Id} to the clipboard");
        }

        /// <summary>Every level in <paramref name="folder"/> in one file.</summary>
        public void ExportAll(LevelFiles.Folder folder)
        {
            var items = new List<LevelShare.Item>();
            foreach (LevelFiles.Entry e in LevelFiles.List(folder))
            {
                string level = SafeReadEntry(e);
                if (level == null) continue;
                items.Add(new LevelShare.Item { Id = e.Id, Level = level, Solution = SafeRead(LevelFiles.SolutionPath(e.Id, folder)) });
            }
            if (items.Count == 0) { Say($"no {FolderName(folder)} to export", true); return; }
            string text = LevelShare.Pack(items);
            WebBridge.CopyText(text);
            string where = WebBridge.Download($"letter-platformer-{folder.ToString().ToLowerInvariant()}-{DateTime.Now:yyyyMMdd-HHmm}.txt", text);
            Say($"exported {items.Count} levels" + (where != null ? $" to {where}" : " to the clipboard"));
        }

        private static string SafeReadEntry(LevelFiles.Entry e)
        {
            try { return LevelFiles.Read(e); }
            catch (Exception) { return null; }
        }

        /// <summary>
        /// Import share text (or a bare level file) into <paramref name="folder"/>: every level gets a free id, solutions
        /// come along. Opens the first one. Returns how many were imported.
        /// </summary>
        public int ImportText(string text, LevelFiles.Folder folder, string fileName = null)
        {
            if (!LevelFiles.CanWriteProject) folder = LevelFiles.Folder.Custom;
            string fallback = fileName != null ? LevelFiles.Slug(Path.GetFileNameWithoutExtension(fileName)) : null;
            List<LevelShare.Item> items = LevelShare.Unpack(text, out string error, fallback);
            if (items.Count == 0) { Say("can't import: " + error, true); return 0; }
            string first = null;
            var bad = new List<string>();
            foreach (LevelShare.Item it in items)
            {
                string id = LevelFiles.FreeId(it.Id);
                LevelDoc d;
                try { d = LevelDoc.FromText(id, it.Level); }
                catch (LevelFormatException e) { bad.Add($"{it.Id}: {e.Message}"); continue; }
                d.Id = id;
                try
                {
                    LevelFiles.Write(LevelFiles.PathOf(id, folder), d.ToText());
                    if (!string.IsNullOrWhiteSpace(it.Solution)) LevelFiles.Write(LevelFiles.SolutionPath(id, folder), it.Solution);
                    LevelFiles.AddRevision(id, d.ToText());
                }
                catch (Exception e) { bad.Add($"{it.Id}: {e.Message}"); continue; }
                first ??= id;
            }
            if (folder == LevelFiles.Folder.Game) LevelCatalog.Reload();
            int n = items.Count - bad.Count;
            if (first != null) Open(first);
            if (bad.Count > 0) Say($"imported {n}, skipped {bad.Count}: {string.Join("; ", bad)}", true);
            else Say(n == 1 ? $"imported {first} into {FolderName(folder)}" : $"imported {n} levels into {FolderName(folder)} (opened {first})");
            return n;
        }

        private string _pendingRecovery;
        private bool _externalChange;
        private float _pollTimer;

        public void RestoreRecovery()
        {
            if (_pendingRecovery == null) return;
            try
            {
                LevelDoc d = LevelDoc.FromText(Doc.Id, _pendingRecovery);
                ReplaceDoc(d);
                Commit("restore unsaved edits");
                Say("restored your unsaved edits (not saved yet)");
            }
            catch (LevelFormatException e) { Say("recovery file is broken: " + e.Message, true); }
            _pendingRecovery = null;
        }

        public void DiscardRecovery()
        {
            _pendingRecovery = null;
            LevelFiles.ClearRecovery(Doc.Id);
        }

        public void ReloadFromDisk()
        {
            _externalChange = false;
            if (_path == null || !File.Exists(_path)) return;
            try
            {
                string text = LevelFiles.Read(_path);
                LevelDoc d = LevelDoc.FromText(Doc.Id, text);
                _savedText = d.ToText();
                ReplaceDoc(d);
                Commit("reload from disk");
                _stamp = LevelFiles.Stamp(_path);
                _dirtyVersion = -1;
                Say("reloaded from disk");
            }
            catch (Exception e) when (e is LevelFormatException || e is IOException)
            {
                _stamp = LevelFiles.Stamp(_path);
                Say("file on disk doesn't parse: " + e.Message, true);
            }
        }

        private void PollDisk()
        {
            _pollTimer -= Time.unscaledDeltaTime;
            if (_pollTimer > 0f) return;
            _pollTimer = 0.5f;
            if (string.IsNullOrEmpty(_path) || ReadOnly || !File.Exists(_path)) return;
            DateTime stamp = LevelFiles.Stamp(_path);
            if (stamp == _stamp) return;
            if (!Dirty) ReloadFromDisk();
            else _externalChange = true;
            _stamp = stamp;
        }

        private void TickRecovery()
        {
            if (_recoveryTimer <= 0f) return;
            _recoveryTimer -= Time.unscaledDeltaTime;
            if (_recoveryTimer <= 0f) SaveRecoveryNow();
        }

        private void SaveRecoveryNow()
        {
            if (Doc != null && Dirty) LevelFiles.WriteRecovery(Doc.Id, Doc.ToText());
        }

        // ---------------------------------------------------------------- test runs

        /// <summary>Fresh run from the level's start. Reaching the exit offers to save the run as the solution.</summary>
        public bool PlayFromStart()
        {
            LevelData level = Playable;
            if (level == null) { Say("can't play: " + _playableError, true); return false; }
            bool hasStart = Doc.FindStart() != null;
            if (!hasStart) Say("no start *: starting at the bottom-left", true);
            _startKind = StartKind.FromStart;
            BeginRun(new World(level), hasStart ? null : "no start in the level");
            return true;
        }

        /// <summary>Fresh run with <paramref name="form"/> standing at <paramref name="cell"/> (nearest spot it fits).</summary>
        public bool PlayFrom(Vector2Int cell, char form)
        {
            LevelData level = Playable;
            if (level == null) { Say("can't play: " + _playableError, true); return false; }
            LetterForm f = LetterForms.Get(form);
            var w = new World(level);
            Vector2? spot = w.FindSpot(cell.x + 0.5f, cell.y, f);
            if (spot == null) { Say($"{form} doesn't fit there", true); return false; }
            w.PlacePlayer(spot.Value.x, spot.Value.y, f);
            w.SkipStartScenes();
            _startKind = StartKind.FromSpot;
            _spot = spot.Value;
            _spotForm = form;
            BeginRun(w, "started mid-level");
            return true;
        }

        /// <summary>Run the same test again (Backspace): from the start, or from the same spot and letter.</summary>
        public void RestartTest()
        {
            if (_startKind == StartKind.FromSpot)
            {
                LevelData level = Playable;
                if (level == null) return;
                var w = new World(level);
                Vector2? spot = w.FindSpot(_spot.x, _spot.y, LetterForms.Get(_spotForm));
                if (spot == null) { Say($"{_spotForm} doesn't fit at the test spot any more", true); return; }
                w.PlacePlayer(spot.Value.x, spot.Value.y, LetterForms.Get(_spotForm));
                w.SkipStartScenes();
                BeginRun(w, "started mid-level");
            }
            else PlayFromStart();
        }

        /// <summary>Tab: carry on the paused run (onto the edited level if you changed it), or start one.</summary>
        public void Resume()
        {
            if (_suspended == null) { PlayFromStart(); return; }
            if (Version == _suspendedVersion && _view.World == _suspended)
            {
                World same = _suspended;
                _suspended = null;
                EnterPlay(same, reload: false);
                return;
            }
            LevelData level = Playable;
            if (level == null) { Say("can't play: " + _playableError, true); return; }
            var w = new World(level);
            w.CopyStateFrom(_suspended, _offsetSinceSuspend);
            if (_recValid) { _recValid = false; _recInvalidWhy = "the level was edited mid-run"; }
            _suspended = null;
            EnterPlay(w, reload: true);
            Say("carrying on in the edited level");
        }

        private void BeginRun(World w, string notRecordable)
        {
            w.Invulnerable = God;
            _rec.Clear();
            _recValid = notRecordable == null && !God;
            _recInvalidWhy = notRecordable ?? (God ? "god mode" : "");
            _trail.Clear();
            _suspended = null;
            EnterPlay(w, reload: true);
        }

        private void EnterPlay(World w, bool reload)
        {
            CancelFloating();
            _completed = w.Completed ? w : null;
            _confirmOverwrite = false;
            if (reload) _view.Load(w);
            _view.Visible = true;
            _view.BeforeStep = OnBeforeStep;
            _view.TimeScale = Speed;
            _view.Frozen = false;
            _view.Running = true;
            _dv.Visible = false;
            _dv.SetBrushGhost('\0', default, 'a');
            _dv.SetGhost(null, default, 'a');
            _dv.SetPlayerGhost(null, default);
            _dv.HideLines("");
            _dv.HideLabels("");
            _sceneLabelCount = 0;
            _runVersion = Version;
            Current = Mode.Play;
            _rig.FreeCamera = FreeCamInPlay;
            if (!FreeCamInPlay) _rig.Activate(w.Screen, cut: true);
        }

        /// <summary>End the test: back to editing with no paused run (the next test starts from the start), path cleared.</summary>
        public void StopTest()
        {
            if (Current == Mode.Play) EnterEdit(frameScreen: null);
            _suspended = null;
            _completed = null;
            ClearTrail();
            _dv.SetPlayerGhost(null, default);
            Say("test stopped: the next test starts from the start");
        }

        /// <summary>Back to editing; the run stays paused (Tab resumes it).</summary>
        public void Suspend()
        {
            if (Current != Mode.Play) return;
            _suspended = _view.World;
            _suspendedVersion = Version;
            _offsetSinceSuspend = Vector2Int.zero;
            EnterEdit(frameScreen: null);
        }

        private void EnterEdit(Vector2Int? frameScreen)
        {
            Current = Mode.Edit;
            _view.Running = false;
            _view.Visible = false;
            _view.Frozen = false;
            if (!_rig.FreeCamera && _cam != null)
            {
                _camPos = _cam.transform.position;
                _zoom = _cam.orthographicSize;
            }
            _rig.FreeCamera = true;
            _dv.Visible = true;
            if (frameScreen != null) FrameScreen(frameScreen.Value);
        }

        private void OnBeforeStep(PlayerInput input)
        {
            if (Current != Mode.Play) return;
            _rec.Add(InputRecording.Normalise(input));
            World w = _view.World;
            if (w != null && (_trail.Count == 0 || (_rec.Count & 1) == 0))
            {
                if (_trail.Count > 6000) _trail.RemoveRange(0, 1000);
                _trail.Add(w.Player.Center);
            }
        }

        private void OnRunCompleted(World w)
        {
            if (Current != Mode.Play || !isActiveAndEnabled) return;
            _completed = w;
            _confirmOverwrite = false;
        }

        public void SetGod(bool on)
        {
            God = on;
            if (_view.World != null && Current == Mode.Play)
            {
                _view.World.Invulnerable = on;
                if (on && _recValid) { _recValid = false; _recInvalidWhy = "god mode"; }
            }
            Say(on ? "god mode: hazards can't hurt you" : "god mode off");
        }

        public void CycleSpeed()
        {
            Speed = Speed >= 1f ? 0.5f : Speed >= 0.5f ? 0.25f : Speed >= 0.25f ? 0.1f : 1f;
            _view.TimeScale = Speed;
            Say($"speed {Speed:0.##}x");
        }

        public void SetFreeCamInPlay(bool on)
        {
            FreeCamInPlay = on;
            if (Current != Mode.Play) return;
            if (on && _cam != null)
            {
                _camPos = _cam.transform.position;
                _zoom = _cam.orthographicSize;
            }
            _rig.FreeCamera = on;
            if (!on && _view.World != null) _rig.Activate(_view.World.Screen, cut: true);
        }

        public void ForceForm(char glyph)
        {
            World w = _view.World;
            if (w == null) return;
            if (w.Player.Form.Glyph == glyph) return;
            if (w.TryChangeForm(LetterForms.Get(glyph), false))
            {
                Taint("forced a letter");
                Say($"you are {glyph}");
            }
            else Say($"{glyph} doesn't fit here", true);
        }

        public void Teleport(Vector2 world)
        {
            World w = _view.World;
            if (w == null) return;
            Vector2? spot = w.FindSpot(world.x, Mathf.Floor(world.y), w.Player.Form);
            if (spot == null) { Say($"{w.Player.Form} doesn't fit there", true); return; }
            w.PlacePlayer(spot.Value.x, spot.Value.y, w.Player.Form, checkpoint: false);
            _view.Load(w);
            if (!FreeCamInPlay) _rig.Activate(w.Screen, cut: true);
            Taint("teleported");
        }

        private void Taint(string why)
        {
            if (!_recValid) return;
            _recValid = false;
            _recInvalidWhy = why;
        }

        /// <summary>F5: remember this exact moment of the run (and the recording up to it).</summary>
        public void QuickSave()
        {
            World w = _view.World;
            if (w == null || Current != Mode.Play) return;
            _quick = w.Fork();
            _quickVersion = Version;
            _quickRecCount = _rec.Count;
            _quickRecValid = _recValid;
            _quickRecWhy = _recInvalidWhy;
            _quickOffset = Vector2Int.zero;
            Say($"state saved  ({Progress.FormatTime(w.Elapsed)})  F9 loads it");
        }

        /// <summary>F9: back to the saved moment. If you've edited since, the state is carried onto the edited level.</summary>
        public void QuickLoad()
        {
            if (_quick == null) { Say("no saved state: F5 saves one while testing", true); return; }
            LevelData level = Playable;
            if (level == null) { Say("can't play: " + _playableError, true); return; }
            var w = new World(level);
            w.CopyStateFrom(_quick, Version == _quickVersion ? Vector2Int.zero : _quickOffset);
            w.Invulnerable = God;
            if (Version == _quickVersion)
            {
                _rec.Truncate(_quickRecCount);
                _recValid = _quickRecValid && _rec.Count == _quickRecCount;
                _recInvalidWhy = _quickRecWhy;
            }
            else Taint("the level was edited since the save");
            _suspended = null;
            EnterPlay(w, reload: true);
            Say("state loaded");
        }

        /// <summary>Write the last run (start to exit) as Assets/Tests/Solutions/&lt;id&gt;.txt, after replaying it to be sure.</summary>
        public bool SaveSolution()
        {
            World done = _completed;
            if (done == null) { Say("reach the exit first", true); return false; }
            if (!_recValid) { Say($"this run can't be a solution: {_recInvalidWhy}. Play it from the start (P)", true); return false; }
            string script = _rec.ToScript(InputRecording.Describe(done) + "\nreplays exactly; re-record if you change the level");
            LevelData strict;
            try { strict = Doc.ToLevelData(strict: true); }
            catch (LevelFormatException e) { Say("level isn't finished: " + e.Message, true); return false; }
            SolutionRunner.Result check = SolutionRunner.Run(new World(strict), script);
            if (!check.Completed) { Say("replay didn't reach the exit (please report): " + check.Error, true); return false; }
            if (ReadOnly) { Say("save your own copy of the level first (Ctrl+S), then its solution", true); return false; }
            string path = SolutionPath;
            if (File.Exists(path) && !_confirmOverwrite)
            {
                _confirmOverwrite = true;
                Say("a solution exists: press Enter again to replace it");
                return false;
            }
            if (Dirty && !Save()) return false;
            try { LevelFiles.Write(path, script); }
            catch (Exception e) { Say("couldn't write the solution: " + e.Message, true); return false; }
            _confirmOverwrite = false;
            _solutionVersion = -1;
            Say(check.Deaths > 0
                ? $"solution saved, but it dies {check.Deaths}x: the tests want a clean run"
                : $"solution saved: {check.Time:0.0}s, {check.Shifts} shifts. The tests replay it");
            return true;
        }

        /// <summary>Replay the saved solution against the level as it is now (unsaved edits included) and draw its path.</summary>
        public SolutionRunner.Result CheckSolution()
        {
            string path = SolutionPath;
            if (!File.Exists(path)) { Say("no solution yet: reach the exit from the start, then press Enter", true); return null; }
            LevelData level = Playable;
            if (level == null) { Say("can't play: " + _playableError, true); return null; }
            _solutionPath.Clear();
            int n = 0;
            SolutionRunner.Result r = SolutionRunner.Run(new World(level), File.ReadAllText(path), false, w =>
            {
                if ((n++ & 1) == 0) _solutionPath.Add(w.Player.Center);
            });
            _solutionOk = r.Completed && r.Deaths == 0;
            _solutionVersion = Version;
            _solutionResult = r.Completed
                ? $"ok: {r.Time:0.0}s, {r.Shifts} shifts, {r.Deaths} deaths"
                : $"FAILS: {r.Error}";
            Say("solution " + _solutionResult, !_solutionOk);
            return r;
        }

        public bool HasSolutionFile => Doc != null && File.Exists(SolutionPath);

        // ---------------------------------------------------------------- camera

        public void FrameScreen(Vector2Int s)
        {
            s = new Vector2Int(Mathf.Clamp(s.x, 0, Doc.ScreensX - 1), Mathf.Clamp(s.y, 0, Doc.ScreensY - 1));
            Frame(new Rect(s.x * Doc.ScreenW, s.y * Doc.ScreenH, Doc.ScreenW, Doc.ScreenH));
        }

        public void FrameAll() => Frame(new Rect(0, 0, Doc.Width, Doc.Height));

        /// <summary>Fit <paramref name="area"/> (world units) into the part of the view the panels don't cover.</summary>
        private void Frame(Rect area)
        {
            float pw = _cam != null && _cam.pixelWidth > 0 ? _cam.pixelWidth : 1920f;
            float ph = _cam != null && _cam.pixelHeight > 0 ? _cam.pixelHeight : 1080f;
            float scale = Mathf.Clamp(ph / 1000f, 0.8f, 2.2f);
            float freeW = Mathf.Max(100f, pw - (PanelLeft + PanelRight) * scale);
            float freeH = Mathf.Max(100f, ph - (PanelTop + PanelBottom) * scale);
            _zoom = Mathf.Max(area.height * 0.5f * ph / freeH, area.width * 0.5f * ph / freeW) * 1.04f;
            float upp = 2f * _zoom / ph;
            var offsetPx = new Vector2((PanelLeft - PanelRight) * 0.5f * scale, (PanelBottom - PanelTop) * 0.5f * scale);
            _camPos = area.center - offsetPx * upp;
        }

        private void LateUpdate()
        {
            if (_cam == null || Doc == null) return;
            if (Current == Mode.Edit || FreeCamInPlay)
            {
                _zoom = Mathf.Clamp(_zoom, 3f, 60f);
                _camPos.x = Mathf.Clamp(_camPos.x, -8f, Doc.Width + 8f);
                _camPos.y = Mathf.Clamp(_camPos.y, -8f, Doc.Height + 8f);
                _cam.transform.position = new Vector3(_camPos.x, _camPos.y, -10f);
                _cam.orthographicSize = _zoom;
            }
            _dv.SetLineScale(Mathf.Max(1f, _cam.orthographicSize / 10f));
        }

        // ---------------------------------------------------------------- frame

        private void Update()
        {
            if (Doc == null) return;
            if (Current == Mode.Edit)
            {
                PollDisk();
                UpdateEditInput();
                _dv.Sync(Doc);
                DrawEditOverlays();
            }
            else
            {
                UpdatePlayInput();
                DrawPlayOverlays();
            }
            TickRecovery();
            bool dirty = Dirty;
            if (dirty != _reportedDirty) { _reportedDirty = dirty; WebBridge.SetUnsaved(dirty); }
        }

        private bool _reportedDirty;

        public bool HasTrail => _trail.Count > 1;

        /// <summary>Remove the line showing the path of the last test run.</summary>
        public void ClearTrail()
        {
            _trail.Clear();
            _dv.HideLine("trail");
        }

        private void DrawPlayOverlays()
        {
            if (ShowTrail && _trail.Count > 1) _dv.Line("trail", _trail, Palette.WithAlpha(Palette.ForLetter(TestWorldGlyph), 0.35f), 0.06f, false, 39);
            else _dv.HideLine("trail");
        }

        private char TestWorldGlyph => _view.World != null ? _view.World.Player.Form.Glyph : 'a';

        // Arcs are recomputed only when the hovered cell, letter or level changes.
        private List<ReachPreview.Arc> _arcs = new List<ReachPreview.Arc>();
        private (int version, Vector2Int cell, char form) _arcKey = (-1, default, '\0');

        private void DrawEditOverlays()
        {
            // Last run's trail stays up while you edit, so you can see the jump you just missed.
            if (ShowTrail && _trail.Count > 1) _dv.Line("trail", _trail, Palette.WithAlpha(Palette.Text, 0.22f), 0.05f, false, 39);
            else _dv.HideLine("trail");

            if (ShowSolutionPath && _solutionPath.Count > 1)
            {
                Color c = _solutionOk ? Palette.Spring : Palette.Danger;
                _dv.Line("solution", _solutionPath, Palette.WithAlpha(c, _solutionVersion == Version ? 0.7f : 0.25f), 0.07f, false, 42);
            }
            else _dv.HideLine("solution");

            if (_suspended != null) _dv.SetPlayerGhost(_suspended.Player.Form, new Vector2(_suspended.Player.X, _suspended.Player.Y) + (Vector2)_offsetSinceSuspend);
            else _dv.SetPlayerGhost(null, default);

            DrawToolOverlays();
            DrawWires();

            bool arcsWanted = ShowReach && _hoverInside && !_pointerOverUi && _floating == null && !_dragging
                              && CurrentTool != Tool.Select && CurrentTool != Tool.Note;
            if (arcsWanted)
            {
                var key = (Version, _hover, TestForm);
                if (key != _arcKey)
                {
                    _arcKey = key;
                    LevelData level = Playable;
                    _arcs = level != null ? ReachPreview.Compute(level, _hover, LetterForms.Get(TestForm)) : new List<ReachPreview.Arc>();
                }
                for (int i = 0; i < 3; i++)
                {
                    if (i < _arcs.Count)
                    {
                        ReachPreview.Arc a = _arcs[i];
                        Color c = a.Died ? Palette.Danger : Palette.ForLetter(TestForm);
                        float alpha = a.Kind == ReachPreview.Kind.StandingJump ? 0.9f : 0.55f;
                        _dv.Line("arc" + i, a.Points, Palette.WithAlpha(c, alpha), 0.05f, false, 43);
                    }
                    else _dv.HideLine("arc" + i);
                }
            }
            else _dv.HideLines("arc");
        }
    }
}
