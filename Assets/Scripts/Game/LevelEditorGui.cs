using System;
using System.Collections.Generic;
using LetterPlatformer.Authoring;
using LetterPlatformer.Core;
using LetterPlatformer.Sim;
using UnityEngine;

namespace LetterPlatformer.Game
{
    /// <summary>Level editor panels (IMGUI: it's a dev tool, and text fields come free).</summary>
    public sealed partial class LevelEditor
    {
        private enum Dialog { None, Open, New, Confirm, SaveAs, Import, History, File, Rename }

        private Dialog _dialog;
        private bool _showHelp;
        private bool _unfocus;
        private string _idField = "", _titleField = "";
        private string _lastFocus = "";
        private readonly List<Rect> _uiRects = new List<Rect>();
        private Vector2 _panelScroll, _openScroll;
        private List<LevelFiles.Entry> _openList = new List<LevelFiles.Entry>();
        private string _newId = "";
        private int _newW = 1, _newH = 1;
        private string _confirmText = "";
        private Action _confirmAction;
        private List<string> _problems = new List<string>();
        private int _problemsVersion = -1;
        private string _saveAsId = "";
        private LevelFiles.Folder _saveAsFolder;
        private string _importText = "";
        private LevelFiles.Folder _importFolder;
        private List<string> _importFiles = new List<string>();
        private List<LevelFiles.Revision> _revisions = new List<LevelFiles.Revision>();
        private Vector2 _historyScroll, _revisionScroll, _importScroll;
        private string _stampName = "";
        private int _sceneIndex = -1;
        private string _sceneText = "", _sceneError;
        private int _sceneTextFor = -1, _sceneTextVersion = -1;
        private string _sceneNameField = "";

        private GUIStyle _area, _btnDim, _testBtn, _tile, _tileOn, _tileName;
        private GUIStyle _panel, _solid, _label, _small, _dim, _head, _btn, _btnOn, _glyph, _glyphOn, _field, _bad, _good, _big, _key;
        private float _scale = 1f;

        private static List<char> _paletteGlyphs;

        /// <summary>Palette order: terrain, things, stations, the main hazards.</summary>
        public static IReadOnlyList<char> PaletteGlyphs
        {
            get
            {
                if (_paletteGlyphs != null) return _paletteGlyphs;
                _paletteGlyphs = new List<char>();
                foreach (Legend.Entry e in Legend.Entries)
                    if (Array.IndexOf(HiddenFamilies, e.Glyph) >= 0) continue;
                    else if (e.Category != Legend.Category.Hazard || e.Glyph == '1' || e.Glyph == '7' || e.Glyph == '8' || e.Glyph == '0' || e.Glyph == '9')
                        _paletteGlyphs.Add(e.Glyph);
                return _paletteGlyphs;
            }
        }

        public static Color GlyphColor(char g) => g switch
        {
            '.' => Palette.WithAlpha(Palette.Text, 0.5f),
            '#' => Color.Lerp(Palette.Wall, Color.white, 0.35f),
            '=' => Color.Lerp(Palette.Wall, Color.white, 0.35f),
            '+' => Color.Lerp(Palette.Cracked, Color.white, 0.35f),
            '_' => Palette.Bridge,
            '"' => Palette.Spring,
            '^' => Palette.Updraft,
            '~' => Color.Lerp(Palette.Water, Color.white, 0.25f),
            '-' => Palette.Plate,
            '|' => Palette.Door,
            '>' => Palette.Exit,
            '*' => Palette.Accent,
            '&' => Palette.Crate,
            '!' => Palette.Accent,
            _ when g >= '0' && g <= '9' => Color.Lerp(Palette.ForDigit(g - '0'), Color.white, 0.2f),
            _ when char.IsLetter(g) => Palette.ForLetter(g),
            _ => Palette.Text,
        };

        private bool OverUi(Vector2 screenPos)
        {
            if (_dialog != Dialog.None || _showHelp) return true;
            var p = new Vector2(screenPos.x / _scale, (Screen.height - screenPos.y) / _scale);
            foreach (Rect r in _uiRects) if (r.Contains(p)) return true;
            return false;
        }

        private Rect Panel(Rect r, bool solid = false)
        {
            if (Event.current.type == EventType.Layout) _uiRects.Add(r);
            GUI.Box(r, GUIContent.none, solid ? _solid : _panel);
            return r;
        }

        private void ShowDialog(Dialog d)
        {
            _dialog = d;
            _unfocus = true;
            if (d == Dialog.Open) _openList = LevelFiles.List();
            if (d == Dialog.New) { _newId = LevelFiles.SuggestId(); _newW = 1; _newH = 1; }
            if (d == Dialog.History) _revisions = LevelFiles.Revisions(Doc.Id);
            if (d == Dialog.Rename) _renameField = Doc.Id;
            if (d == Dialog.Import)
            {
                _importText = "";
                _importFolder = LevelFiles.NewLevelFolder;
                _importFiles = new List<string>();
                if (!WebBridge.CanPickFile && System.IO.Directory.Exists(LevelFiles.ImportDir))
                    _importFiles.AddRange(System.IO.Directory.GetFiles(LevelFiles.ImportDir, "*.txt"));
            }
        }

        private void ShowSaveAs(LevelFiles.Folder folder)
        {
            _saveAsFolder = LevelFiles.CanWriteProject ? folder : LevelFiles.Folder.Custom;
            _saveAsId = LevelFiles.FreeId(ReadOnly ? Doc.Id + "_mine" : Doc.Id + "_copy");
            ShowDialog(Dialog.SaveAs);
        }

        /// <summary>IMGUI text fields can't paste in the browser: append to whichever field has focus.</summary>
        private void PasteIntoField(string text)
        {
            text = text.Replace("\r", "");
            switch (GUI.GetNameOfFocusedControl())
            {
                case "title": _titleField += text.Replace("\n", " "); break;
                case "id": _idField += LevelFiles.Slug(text); break;
                case "scene": _sceneText += text; break;
                case "stamp": _stampName += LevelFiles.Slug(text); break;
                case "note":
                    if (_noteIndex >= 0 && _noteIndex < Doc.Notes.Count)
                    {
                        DocNote n = Doc.Notes[_noteIndex];
                        n.Text += text.Replace("\n", " ");
                        Doc.Notes[_noteIndex] = n;
                        Bump();
                        _pendingTextCommit = true;
                    }
                    break;
            }
        }

        /// <summary>Run <paramref name="action"/> now, or after asking what to do with unsaved changes.</summary>
        private void GuardUnsaved(string what, Action action)
        {
            if (!Dirty) { action(); return; }
            _confirmText = $"{Doc.Id} has unsaved changes. {what}?";
            _confirmAction = action;
            _confirmYes = null;
            _dialog = Dialog.Confirm;
        }

        private string _confirmYes;

        /// <summary>A plain yes / cancel question.</summary>
        private void Confirm(string text, string yes, Action action)
        {
            _confirmText = text;
            _confirmYes = yes;
            _confirmAction = action;
            _dialog = Dialog.Confirm;
        }

        // ---------------------------------------------------------------- frame

        private void OnGUI()
        {
            if (Doc == null) return;
            EnsureStyles();
            _scale = Mathf.Clamp(Screen.height / 1000f, 0.8f, 2.2f);
            GUI.matrix = Matrix4x4.Scale(new Vector3(_scale, _scale, 1f));
            float w = Screen.width / _scale, h = Screen.height / _scale;
            if (Event.current.type == EventType.Layout) _uiRects.Clear();

            if (_unfocus)
            {
                GUI.FocusControl(null);
                GUIUtility.keyboardControl = 0;
                _unfocus = false;
            }
            HandleFieldCommits();

            if (Current == Mode.Edit) DrawEdit(w, h);
            else DrawPlay(w, h);
            if (_showHelp) DrawHelp(w, h);
            if (_dialog != Dialog.None) DrawDialog(w, h);
            _typing = GUIUtility.keyboardControl != 0;
        }

        private void HandleFieldCommits()
        {
            string focus = GUI.GetNameOfFocusedControl();
            Event e = Event.current;
            if (e.type == EventType.KeyDown && (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter || e.keyCode == KeyCode.Escape)
                && (focus == "id" || focus == "title"))
            {
                if (e.keyCode == KeyCode.Escape)
                {
                    if (focus == "id") _idField = Doc.Id;
                    else _titleField = Doc.Title;
                }
                GUI.FocusControl(null);
                GUIUtility.keyboardControl = 0;
                e.Use();
                focus = "";
            }
            if (_lastFocus == "id" && focus != "id" && _idField != Doc.Id && !Rename(_idField)) _idField = Doc.Id;
            if (_lastFocus == "title" && focus != "title" && _titleField.Trim() != Doc.Title)
            {
                if (_titleField.Trim().Length == 0) _titleField = Doc.Title;
                else SetTitle(_titleField);
            }
            if (e.type == EventType.Repaint || e.type == EventType.Layout) _lastFocus = focus;
        }

        // ---------------------------------------------------------------- edit mode

        private const float PanelTop = 48f, PanelBottom = 26f, PanelLeft = 168f, PanelRight = 300f;

        private void DrawEdit(float w, float h)
        {
            const float top = PanelTop, bottom = PanelBottom, left = PanelLeft, right = PanelRight;
            DrawTopBar(new Rect(0, 0, w, top));
            DrawPalette(new Rect(0, top, left, h - top - bottom));
            DrawSidePanel(new Rect(w - right, top, right, h - top - bottom));
            DrawBanners(new Rect(left + 10, top + 8, w - left - right - 20, 34));
            DrawStatus(new Rect(0, h - bottom, w, bottom));
        }

        /// <summary>File, title, undo/redo, save, a big TEST, help, exit. Everything else lives in the file menu.</summary>
        private void DrawTopBar(Rect r)
        {
            Panel(r);
            GUILayout.BeginArea(new Rect(r.x + 8, r.y + 7, r.width - 16, r.height - 12));
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(new GUIContent("☰  file", "open, new, save as, import / export, history, delete"), _btn, GUILayout.Width(70), GUILayout.Height(32)))
                ShowDialog(Dialog.File);
            GUILayout.Space(12);
            GUILayout.Label("title", _dim, GUILayout.Width(28), GUILayout.Height(32));
            GUI.SetNextControlName("title");
            _titleField = GUILayout.TextField(_titleField, _field, GUILayout.Width(220), GUILayout.Height(30));
            GUILayout.Label("  " + Doc.Id + (ReadOnly ? "  (game level: saving makes your copy)" : "  · " + FolderName(Folder)), _dim, GUILayout.Height(32));
            GUILayout.FlexibleSpace();
            GUI.enabled = _history.CanUndo;
            if (GUILayout.Button(new GUIContent("↶ undo", "Ctrl+Z"), _btn, GUILayout.Width(64), GUILayout.Height(32))) Undo();
            GUI.enabled = _history.CanRedo;
            if (GUILayout.Button(new GUIContent("redo ↷", "Ctrl+Shift+Z / Ctrl+Y"), _btn, GUILayout.Width(64), GUILayout.Height(32))) Redo();
            GUI.enabled = true;
            GUILayout.Space(8);
            if (GUILayout.Button(new GUIContent(ReadOnly ? "save a copy" : Dirty ? "save *" : "saved", "Ctrl+S"), Dirty ? _btnOn : _btn,
                    GUILayout.Width(84), GUILayout.Height(32))) Save();
            GUILayout.Space(8);
            if (GUILayout.Button(new GUIContent(_suspended != null ? "▶  CARRY ON" : "▶  TEST", _suspended != null
                        ? "Tab: carry on the paused test run (with your edits)" : "play the level from the start (P or Tab). Tab again comes back here"),
                    _testBtn, GUILayout.Width(130), GUILayout.Height(32)))
            {
                if (_suspended != null) Resume();
                else PlayFromStart();
            }
            if (_suspended != null &&
                GUILayout.Button(new GUIContent("■ stop", "end the paused test: clear its path; the next test starts from the start"),
                    _btn, GUILayout.Width(64), GUILayout.Height(32))) StopTest();
            GUILayout.Space(8);
            if (GUILayout.Button(new GUIContent("?", "how it works (F1)"), _showHelp ? _btnOn : _btn, GUILayout.Width(32), GUILayout.Height(32))) _showHelp = !_showHelp;
            if (GUILayout.Button(new GUIContent("exit", "back to the title screen"), _btn, GUILayout.Width(48), GUILayout.Height(32)))
                GuardUnsaved("Leave the editor", () => _game.CloseEditor());
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }

        private static readonly (Tool tool, string label, string key, string tip)[] Tools =
        {
            (Tool.Brush, "paint", "B", "paint with the picked tile (right-drag erases; Shift+click: a straight line)"),
            (Tool.Rect, "box", "R", "drag a rectangle (Shift: just the outline; right-drag erases)"),
            (Tool.Fill, "fill", "G", "fill an area (Shift+click: replace every tile like it)"),
            (Tool.Select, "select", "V", "drag to select; drag inside to move; Ctrl+C / X / V; H flips; Del clears"),
            (Tool.Wire, "wire", "W", "link plates to doors: click a plate, then the doors it opens. Right-click unhooks"),
            (Tool.Note, "note", "N", "click to add a hint text; drag to move; right-click deletes"),
        };

        /// <summary>Tools, then every tile as it looks in the game, with its name.</summary>
        private void DrawPalette(Rect r)
        {
            Panel(r);
            GUILayout.BeginArea(new Rect(r.x + 6, r.y + 6, r.width - 12, r.height - 10));
            _paletteScroll = GUILayout.BeginScrollView(_paletteScroll, false, false, GUIStyle.none, GUI.skin.verticalScrollbar);
            GUILayout.Label("TOOLS", _head);
            for (int i = 0; i < Tools.Length; i += 2)
            {
                GUILayout.BeginHorizontal();
                for (int k = i; k < i + 2 && k < Tools.Length; k++)
                {
                    var t = Tools[k];
                    if (GUILayout.Button(new GUIContent($"{t.label}  <size=9><color=#999>{t.key}</color></size>", t.tip),
                            CurrentTool == t.tool ? _btnOn : _btn, GUILayout.Width(70), GUILayout.Height(26))) SetTool(t.tool);
                }
                GUILayout.EndHorizontal();
            }
            Legend.Category? cat = null;
            int col = 0;
            foreach (char g in PaletteGlyphs)
            {
                Legend.TryGet(g, out Legend.Entry e);
                if (cat != e.Category)
                {
                    if (col != 0) { GUILayout.EndHorizontal(); col = 0; }
                    cat = e.Category;
                    GUILayout.Space(6);
                    GUILayout.Label(CategoryName(e.Category), _head);
                }
                if (col == 0) GUILayout.BeginHorizontal();
                int hot = Array.IndexOf(Hotbar, g);
                string tip = $"{e.Name}{(hot >= 0 ? $"  [key {(hot + 1) % 10}]" : "")}: {e.Help}";
                GUILayout.BeginVertical(GUILayout.Width(70));
                Texture2D icon = PaletteIcons.Get(g);
                var content = icon != null && g != '.' ? new GUIContent(icon, tip) : new GUIContent(g == '.' ? "erase" : g.ToString(), tip);
                if (GUILayout.Button(content, Brush == g ? _tileOn : _tile, GUILayout.Width(66), GUILayout.Height(48))) SetBrush(g);
                GUILayout.Label(ShortName(e.Name), _tileName, GUILayout.Width(66));
                GUILayout.EndVertical();
                if (++col == 2) { GUILayout.EndHorizontal(); col = 0; }
            }
            if (col != 0) GUILayout.EndHorizontal();
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        private static string CategoryName(Legend.Category c) => c switch
        {
            Legend.Category.Terrain => "GROUND",
            Legend.Category.Thing => "THINGS",
            Legend.Category.Station => "LETTER SWAPS",
            _ => "NUMBERS",
        };

        private static string ShortName(string name) => name.Length > 12 ? name.Substring(0, 12) : name;

        private Vector2 _paletteScroll;

        private void DrawSidePanel(Rect r)
        {
            Panel(r);
            GUILayout.BeginArea(new Rect(r.x + 10, r.y + 8, r.width - 20, r.height - 12));
            _panelScroll = GUILayout.BeginScrollView(_panelScroll, false, false, GUIStyle.none, GUI.skin.verticalScrollbar);

            // ---- the tool you're holding, first
            if (_floating != null) DrawPlacingSection();
            else if (CurrentTool == Tool.Select) DrawSelectionSection();
            if (CurrentTool == Tool.Wire) DrawWireSection();
            if (CurrentTool == Tool.Note) DrawNoteSection();

            // ---- test
            GUILayout.Label("TEST", _head);
            GUILayout.Label("▶ TEST (or P) plays from the start. Tab pauses back to here: edit, then Tab carries on from the same moment.", _small);
            GUILayout.BeginHorizontal();
            GUILayout.Label(new GUIContent("test as", "the letter for 'test from the cursor' (T) and the jump arcs"), _dim, GUILayout.Width(44));
            foreach (char f in TestForms)
                if (GUILayout.Button(new GUIContent(f.ToString(), $"test as {f}"), TestForm == f ? _glyphOn : _glyph, GUILayout.Width(30), GUILayout.Height(26))) TestForm = f;
            GUILayout.EndHorizontal();
            GUILayout.Label("T tests from the cell under the cursor as that letter.", _small);
            ShowReach = GUILayout.Toggle(ShowReach, new GUIContent(" show jumps from the cursor  (J)",
                "draws where the test letter's jump lands from the cell under the mouse: standing, and running left / right (red: it would die)"));
            GUILayout.BeginHorizontal();
            ShowTrail = GUILayout.Toggle(ShowTrail, new GUIContent(" show the path you took", "the line showing where you went in the last test"));
            GUI.enabled = HasTrail;
            if (GUILayout.Button(new GUIContent("clear", "remove the path line"), _btn, GUILayout.Width(56))) ClearTrail();
            GUI.enabled = true;
            GUILayout.EndHorizontal();
            bool god = GUILayout.Toggle(God, new GUIContent(" can't die while testing  (G)", "numbers and spikes don't hurt; such runs can't be saved as the solution"));
            if (god != God) SetGod(god);

            // ---- level
            GUILayout.Space(12);
            GUILayout.Label("LEVEL", _head);
            GUILayout.BeginHorizontal();
            GUILayout.Label(new GUIContent("start as", "the letter you start the level as (you grow by collecting shifts)"), _dim, GUILayout.Width(52));
            foreach (char f in EditorFamilies)
                if (GUILayout.Button(new GUIContent(f.ToString(), $"start as {f}"), Doc.StartLetter == f ? _glyphOn : _glyph, GUILayout.Width(30), GUILayout.Height(26)))
                    SetStartLetter(f);
            GUILayout.EndHorizontal();
            GUILayout.Label($"size: {Doc.ScreensX} × {Doc.ScreensY} screens. A level is made of screens; the camera slides between them.", _small);
            GUILayout.BeginHorizontal();
            GUILayout.Label(new GUIContent("screen", "how big one screen is, in tiles: smaller screens show everything bigger"), _dim, GUILayout.Width(52));
            bool small = Doc.ScreenW == LevelData.ScreenWidth && Doc.ScreenH == LevelData.ScreenHeight;
            bool big = Doc.ScreenW == LevelData.BigScreenWidth && Doc.ScreenH == LevelData.BigScreenHeight;
            if (GUILayout.Button(new GUIContent($"{LevelData.ScreenWidth}×{LevelData.ScreenHeight}", "the default: close up, the art shows big"), small ? _glyphOn : _glyph, GUILayout.Height(26)))
                SetScreenSize(LevelData.ScreenWidth, LevelData.ScreenHeight);
            if (GUILayout.Button(new GUIContent($"{LevelData.BigScreenWidth}×{LevelData.BigScreenHeight}", "the first levels' size: twice as much room, everything half the size"), big ? _glyphOn : _glyph, GUILayout.Height(26)))
                SetScreenSize(LevelData.BigScreenWidth, LevelData.BigScreenHeight);
            GUILayout.EndHorizontal();
            GUILayout.Label("add a screen:", _dim);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(new GUIContent("+ left", "add a screen on the left"), _btn)) Resize(1, 0, 0, 0);
            if (GUILayout.Button(new GUIContent("+ right", "add a screen on the right"), _btn)) Resize(0, 1, 0, 0);
            if (GUILayout.Button(new GUIContent("+ top", "add a screen on top"), _btn)) Resize(0, 0, 0, 1);
            if (GUILayout.Button(new GUIContent("+ bottom", "add a screen below"), _btn)) Resize(0, 0, 1, 0);
            GUILayout.EndHorizontal();
            if (Doc.ScreensX > 1 || Doc.ScreensY > 1)
            {
                GUILayout.Label("remove a screen:", _dim);
                GUILayout.BeginHorizontal();
                GUI.enabled = Doc.ScreensX > 1;
                if (GUILayout.Button(new GUIContent("− left", "remove the leftmost screens"), _btn)) Resize(-1, 0, 0, 0);
                if (GUILayout.Button(new GUIContent("− right", "remove the rightmost screens"), _btn)) Resize(0, -1, 0, 0);
                GUI.enabled = Doc.ScreensY > 1;
                if (GUILayout.Button(new GUIContent("− top", "remove the top screens"), _btn)) Resize(0, 0, 0, -1);
                if (GUILayout.Button(new GUIContent("− bottom", "remove the bottom screens"), _btn)) Resize(0, 0, -1, 0);
                GUI.enabled = true;
                GUILayout.EndHorizontal();
            }
            if (_problemsVersion != Version) { _problemsVersion = Version; _problems = Doc.Problems(); }
            if (_problems.Count == 0) GUILayout.Label("✓ ready to play", _good);
            foreach (string p in _problems) GUILayout.Label("• " + p, _bad);

            // ---- solution
            GUILayout.Space(12);
            GUILayout.Label("SOLUTION", _head);
            if (!HasSolutionFile) GUILayout.Label("none yet. Test from the start, reach the exit, press Enter: that run becomes the solution (proof it can be done).", _small);
            else
            {
                GUILayout.BeginHorizontal();
                if (GUILayout.Button(new GUIContent("check (K)", "replay the saved solution on the level as it is now"), _btn)) CheckSolution();
                ShowSolutionPath = GUILayout.Toggle(ShowSolutionPath, " show path");
                GUILayout.EndHorizontal();
                if (_solutionResult != null)
                    GUILayout.Label((_solutionVersion != Version ? "(before your last edit) " : "") + _solutionResult, _solutionOk ? _good : _bad);
            }
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        private void DrawSelectionSection()
        {
            GUILayout.Label("SELECTION", _head);
            if (_selection == null)
            {
                GUILayout.Label("drag over the level to select an area (Ctrl+A: everything)", _small);
                GUILayout.Space(12);
                return;
            }
            RectInt s = _selection.Value;
            GUILayout.Label($"{s.width} x {s.height} tiles selected", _small);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(new GUIContent("move", "pick it up and put it somewhere else (or drag inside the selection)"), _btnOn)) MoveSelection();
            if (GUILayout.Button(new GUIContent("copy", "carry a copy to place, as often as you like (Ctrl+C, Ctrl+V)"), _btn)) CopySelectionToPlace(cut: false);
            if (GUILayout.Button(new GUIContent("cut", "take it out and carry it (Ctrl+X)"), _btn)) CopySelectionToPlace(cut: true);
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(new GUIContent("flip ↔", "mirror left-right (H)"), _btn)) Flip(vertical: false);
            if (GUILayout.Button(new GUIContent("flip ↕", "mirror top-bottom (Shift+H)"), _btn)) Flip(vertical: true);
            if (GUILayout.Button(new GUIContent("delete", "clear it (Del)"), _btn)) DeleteSelected();
            if (GUILayout.Button(new GUIContent("done", "deselect (Esc)"), _btn)) _selection = null;
            GUILayout.EndHorizontal();
            GUILayout.Space(12);
        }

        private void DrawPlacingSection()
        {
            GUILayout.Label(_floatIsMove ? "MOVING" : "PLACING", _head);
            GUILayout.Label(_floatIsMove ? "click in the level to put it down" : "click in the level to place it; click again for more copies", _small);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(new GUIContent("flip ↔", "H"), _btn)) Flip(vertical: false);
            if (GUILayout.Button(new GUIContent("flip ↕", "Shift+H"), _btn)) Flip(vertical: true);
            if (GUILayout.Button(new GUIContent(_floatIsMove ? "cancel" : "stop", "Esc"), _btn)) CancelFloating();
            GUILayout.EndHorizontal();
            GUILayout.Space(12);
        }

        private void DrawWireSection()
        {
            GUILayout.Label("WIRES", _head);
            GUILayout.Label("A door opens while every plate on its wire is pressed.", _small);
            GUILayout.Label("1. click a plate (a new wire starts)\n2. click the doors it should open (and any other plates)\nright-click a plate or door to unhook it.", _small);
            GUILayout.Label("Unwired plates and doors work together as one group.", _dim);
            if (WireChannel > 0)
            {
                GUILayout.BeginHorizontal();
                Color old = GUI.contentColor;
                GUI.contentColor = Palette.ForChannel(WireChannel);
                GUILayout.Label($"■ holding wire {WireChannel}", _label);
                GUI.contentColor = old;
                if (GUILayout.Button("done", _btn, GUILayout.Width(60))) ClearWirePick();
                GUILayout.EndHorizontal();
            }
            GUILayout.Space(12);
        }

        private void DrawNoteSection()
        {
            GUILayout.Label("NOTE", _head);
            if (_noteIndex >= 0 && _noteIndex < Doc.Notes.Count)
            {
                DocNote n = Doc.Notes[_noteIndex];
                GUI.SetNextControlName("note");
                string text = GUILayout.TextField(n.Text, _field);
                if (_focusNote) { GUI.FocusControl("note"); _focusNote = false; }
                if (text != n.Text && text.IndexOf('\n') < 0)
                {
                    n.Text = text;
                    Doc.Notes[_noteIndex] = n;
                    Bump();
                    _pendingTextCommit = true;
                }
                GUILayout.BeginHorizontal();
                GUILayout.Label(n.AfterShifts == 0 ? "always shown" : $"shown after {n.AfterShifts} shift{(n.AfterShifts == 1 ? "" : "s")}", _small);
                if (GUILayout.Button("−", _btn, GUILayout.Width(26)) && n.AfterShifts > 0) SetNoteAfter(n.AfterShifts - 1);
                if (GUILayout.Button("+", _btn, GUILayout.Width(26))) SetNoteAfter(n.AfterShifts + 1);
                GUILayout.EndHorizontal();
                GUILayout.BeginHorizontal();
                GUILayout.Label(_notePickReach ? "drag over the spot in the level…"
                    : n.HasReach ? $"…once you reach the {n.Reach.width}×{n.Reach.height} box" : "wherever you are", _small);
                if (GUILayout.Button(_notePickReach ? "cancel" : "pick spot", _btn, GUILayout.Width(80))) _notePickReach = !_notePickReach;
                if (n.HasReach && !_notePickReach && GUILayout.Button("×", _btn, GUILayout.Width(26)))
                {
                    n.Reach = default;
                    Doc.Notes[_noteIndex] = n;
                    Changed("note always shown");
                }
                GUILayout.EndHorizontal();
                GUILayout.Label("drag it in the level to move it", _dim);
                if (GUILayout.Button("delete note", _btn)) { Doc.Notes.RemoveAt(_noteIndex); _noteIndex = -1; Changed("delete note"); }
            }
            else GUILayout.Label("click in the level to add one, or click a note to edit it", _small);
            GUILayout.Space(12);
        }

        private void SetNoteAfter(int after)
        {
            DocNote n = Doc.Notes[_noteIndex];
            n.AfterShifts = Mathf.Clamp(after, 0, 9);
            Doc.Notes[_noteIndex] = n;
            Changed("note shows after " + n.AfterShifts);
        }

        /// <summary>Everything that isn't editing: files, sharing, history.</summary>
        private void DrawFileMenu(float w, float h)
        {
            var r = new Rect(10, PanelTop + 4, 300, 440);
            GUI.Box(r, GUIContent.none, _solid);
            GUILayout.BeginArea(new Rect(r.x + 12, r.y + 10, r.width - 24, r.height - 18));
            GUILayout.Label("FILE", _head);
            void Item(string label, string tip, Action a)
            {
                if (GUILayout.Button(new GUIContent(label, tip), _btn, GUILayout.Height(28))) { _dialog = Dialog.None; a(); }
            }
            Item("open a level...   Ctrl+O", "your levels, drafts and the game's", () => ShowDialog(Dialog.Open));
            Item("new level...   Ctrl+N", "an empty room", () => ShowDialog(Dialog.New));
            Item("save as...   Ctrl+Shift+S", "save under a new name and keep editing that", () => ShowSaveAs(Folder));
            Item("rename...", "change this level's file name (id)", () => ShowDialog(Dialog.Rename));
            GUILayout.Space(6);
            Item("export (send to someone)   Ctrl+E", "copies the level and saves it as a file", ExportCurrent);
            Item("export all my levels", "every custom level in one file", () => ExportAll(LevelFiles.Folder.Custom));
            Item("import...   Ctrl+I", "load or paste levels someone sent you", () => ShowDialog(Dialog.Import));
            GUILayout.Space(6);
            Item("history...   Ctrl+H", "every undo step, and every saved version", () => ShowDialog(Dialog.History));
            if ((Folder == LevelFiles.Folder.Game || Folder == LevelFiles.Folder.Custom))
                Item("play it as in the game", "save, then play it with the game's menus (F1 comes back)", () => { if (!Dirty || Save()) _game.PlayInGame(Doc.Id); });
            if (LevelFiles.CanWriteProject && !ReadOnly)
            {
                GUILayout.Space(6);
                GUILayout.Label("move to:", _dim);
                GUILayout.BeginHorizontal();
                foreach (LevelFiles.Folder f in new[] { LevelFiles.Folder.Game, LevelFiles.Folder.Drafts, LevelFiles.Folder.Custom })
                {
                    GUI.enabled = Folder != f;
                    if (GUILayout.Button(FolderName(f), Folder == f ? _btnOn : _btn)) { _dialog = Dialog.None; if (!Dirty || Save()) MoveTo(f); }
                }
                GUI.enabled = true;
                GUILayout.EndHorizontal();
            }
            GUILayout.FlexibleSpace();
            GUI.enabled = !ReadOnly && System.IO.File.Exists(_path ?? "");
            Item("delete this level", "delete the file and its solution", () =>
                Confirm($"Delete {Doc.Id} and its solution? Its saved history stays.", "delete", DeleteLevel));
            GUI.enabled = true;
            if (GUILayout.Button("close", _btn)) _dialog = Dialog.None;
            GUILayout.EndArea();
        }

        private string _renameField = "";

        private void DrawRename(float w, float h)
        {
            var r = new Rect(w * 0.5f - 200, h * 0.5f - 70, 400, 140);
            GUI.Box(r, GUIContent.none, _solid);
            GUILayout.BeginArea(new Rect(r.x + 14, r.y + 12, r.width - 28, r.height - 22));
            GUILayout.Label("RENAME (the file name; levels play in file-name order)", _head);
            _renameField = GUILayout.TextField(_renameField, _field);
            GUILayout.FlexibleSpace();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("rename", _btnOn)) { _dialog = Dialog.None; Rename(_renameField); }
            if (GUILayout.Button("cancel", _btn)) _dialog = Dialog.None;
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }

        private void DrawBanners(Rect r)
        {
            if (_pendingRecovery != null)
            {
                Panel(r);
                GUILayout.BeginArea(new Rect(r.x + 8, r.y + 6, r.width - 16, r.height - 8));
                GUILayout.BeginHorizontal();
                GUILayout.Label("unsaved edits from last time were recovered for this level.", _label);
                if (GUILayout.Button("restore them", _btnOn, GUILayout.Width(100))) RestoreRecovery();
                if (GUILayout.Button("discard", _btn, GUILayout.Width(70))) DiscardRecovery();
                GUILayout.EndHorizontal();
                GUILayout.EndArea();
            }
            else if (_externalChange)
            {
                Panel(r);
                GUILayout.BeginArea(new Rect(r.x + 8, r.y + 6, r.width - 16, r.height - 8));
                GUILayout.BeginHorizontal();
                GUILayout.Label("the file changed on disk while you had unsaved edits.", _label);
                if (GUILayout.Button("load theirs", _btnOn, GUILayout.Width(90))) ReloadFromDisk();
                if (GUILayout.Button("keep mine", _btn, GUILayout.Width(80))) _externalChange = false;
                GUILayout.EndHorizontal();
                GUILayout.EndArea();
            }
        }

        private void DrawStatus(Rect r)
        {
            Panel(r);
            string left;
            if (!string.IsNullOrEmpty(GUI.tooltip)) left = GUI.tooltip;
            else if (_hoverInside)
            {
                char g = Doc.Get(_hover);
                string sel = _selection != null ? $"   selection {_selection.Value.width}x{_selection.Value.height}" : "";
                left = $"x {_hover.x}  y {_hover.y}   screen {_hover.x / Doc.ScreenW},{_hover.y / Doc.ScreenH}   " +
                       $"{(g == '.' ? "empty" : $"'{g}' {Legend.NameOf(g)}")}{sel}";
            }
            else left = "wheel zoom · middle-drag / space-drag / arrows pan · F frame · F1 help";
            GUI.Label(new Rect(r.x + 8, r.y + 4, r.width * 0.6f, r.height), left, _small);
            string msg = Message;
            if (msg.Length > 0) GUI.Label(new Rect(r.x + r.width * 0.4f, r.y + 4, r.width * 0.6f - 10, r.height), msg, _messageBad ? _bad : _good);
        }

        // ---------------------------------------------------------------- play mode

        private void DrawPlay(float w, float h)
        {
            World world = _view.World;
            if (world == null) return;
            var r = new Rect(10, 10, 430, 104);
            Panel(r);
            if (GUI.Button(new Rect(r.xMax + 8, r.y, 110, 34), new GUIContent("■  STOP TEST", "back to editing, path cleared; the next test starts from the start"), _testBtn))
                StopTest();
            if (Event.current.type == EventType.Layout) _uiRects.Add(new Rect(r.xMax + 8, r.y, 110, 34));
            GUILayout.BeginArea(new Rect(r.x + 10, r.y + 6, r.width - 20, r.height - 8));
            string flags = $"speed {Speed:0.##}x" + (God ? "  ·  GOD" : "") + (_view.Frozen ? "  ·  FROZEN (. steps)" : "") +
                           (FreeCamInPlay ? "  ·  free cam" : "");
            GUILayout.Label($"TESTING  {Doc.Id}" + (Version != _runVersion ? "  (level edited since this run started)" : ""), _head);
            GUILayout.Label("Tab edit · Backspace restart · F5 save state · F9 load · 1-4 letter · G god · T speed · F freeze · C camera · Ctrl+click teleport", _small);
            GUILayout.Label(flags, _small);
            GUILayout.Label(_recValid ? $"● recording {_rec.Seconds:0.0}s: reach the exit to save it as the solution"
                : $"○ not recording a solution ({_recInvalidWhy})", _recValid ? _good : _dim);
            GUILayout.EndArea();

            var hud = new Rect(w - 210, 10, 200, 52);
            Panel(hud);
            GUI.Label(new Rect(hud.x + 10, hud.y + 6, 190, 20), $"shifts {world.Shifts}   deaths {world.Deaths}", _label);
            GUI.Label(new Rect(hud.x + 10, hud.y + 26, 190, 20), $"{Progress.FormatTime(world.Elapsed)}   {world.Player.Form}  {world.Player.X:0.0}, {world.Player.Y:0.0}", _small);

            if (_completed != null)
            {
                var c = new Rect(w * 0.5f - 230, h * 0.5f - 90, 460, 150);
                Panel(c);
                GUILayout.BeginArea(new Rect(c.x + 16, c.y + 12, c.width - 32, c.height - 20));
                GUILayout.Label("exit reached", _big);
                GUILayout.Label($"{_completed.Elapsed:0.0}s   ·   {_completed.Shifts} shifts   ·   {_completed.Deaths} deaths", _label);
                if (_recValid) GUILayout.Label(_confirmOverwrite ? "Enter again: replace the existing solution" : "Enter: save this run as the level's solution", _good);
                else GUILayout.Label($"(can't be the solution: {_recInvalidWhy})", _dim);
                GUILayout.Label("Backspace: again     Tab: edit", _small);
                GUILayout.EndArea();
            }

            string msg = Message;
            if (msg.Length > 0)
            {
                var m = new Rect(10, h - 36, w - 20, 26);
                Panel(m);
                GUI.Label(new Rect(m.x + 10, m.y + 4, m.width - 20, m.height), msg, _messageBad ? _bad : _good);
            }
        }

        // ---------------------------------------------------------------- help and dialogs

        private static readonly string[] HelpLines =
        {
            "EDITING",
            "left-drag  paint the picked tile · right-drag  erase · Alt+click / I  pick up the tile under the cursor · 1-0  common tiles",
            "B paint (Shift+click: straight line) · R box (Shift: outline) · G fill (Shift+click: replace all like it) · V select · W wire · N note",
            "V: drag to select, drag inside to move · Ctrl+C / X / V copy, cut, paste (click to place, again and again) · H flip · Del clear",
            "W: click a plate to start a wire, then click the doors it opens · right-click unhooks · a door opens while all its plates are pressed",
            "N: click to add a hint text; its 'shown after N shifts' hides it until the player has collected that many",
            "Ctrl+Z / Ctrl+Shift+Z undo / redo · Ctrl+S save · the file menu has open, new, save as, rename, export, import, history",
            "wheel zoom · middle-drag or Space+drag pan · arrows pan · F frame the level / this screen",
            "",
            "TESTING",
            "TEST or P: play from the start · T: drop in at the cursor as the 'test as' letter · Tab: carry on the paused run",
            "J: show where the test letter can jump from the cursor (standing, and running left / right; red means it would die)",
            "K: replay the saved solution on the level as it is now",
            "",
            "WHILE TESTING",
            "Tab / Esc back to editing (the run pauses: edit the room, Tab carries on from the same moment)",
            "Backspace restart this test · R restart the screen · F5 save the moment · F9 load it (even after edits)",
            "1-4 become a A z Z · G can't die · T slow motion · F freeze, . one frame · C free camera · Ctrl+click teleport",
            "reach the exit in a clean run from the start and press Enter: the run is saved as the level's solution",
            "",
            "PLAYING   A: hold ← / → to lean and tip over (the other way steadies it) · Shift fires and you're a again",
            "z: a shift winds it up (small, fits under low ceilings) · Shift lets it go: Z fires up crates, breaks +, squishes numbers on a roof",
        };

        private void DrawHelp(float w, float h)
        {
            var r = new Rect(w * 0.5f - 470, h * 0.5f - 250, 940, 500);
            Panel(r, solid: true);
            GUILayout.BeginArea(new Rect(r.x + 18, r.y + 14, r.width - 36, r.height - 24));
            foreach (string line in HelpLines)
                GUILayout.Label(line, line.Length > 0 && line.ToUpperInvariant() == line ? _head : _small);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("close (F1)", _btn, GUILayout.Width(100))) _showHelp = false;
            GUILayout.EndArea();
        }

        private void DrawDialog(float w, float h)
        {
            GUI.Box(new Rect(0, 0, w, h), GUIContent.none, _panel);
            if (Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.Escape && GUIUtility.keyboardControl == 0)
            {
                _dialog = Dialog.None;
                Event.current.Use();
                return;
            }
            switch (_dialog)
            {
                case Dialog.Open:
                {
                    var r = new Rect(w * 0.5f - 230, 60, 460, h - 120);
                    GUI.Box(r, GUIContent.none, _solid);
                    GUILayout.BeginArea(new Rect(r.x + 14, r.y + 12, r.width - 28, r.height - 22));
                    GUILayout.Label("OPEN", _head);
                    _openScroll = GUILayout.BeginScrollView(_openScroll);
                    LevelFiles.Folder? folder = null;
                    foreach (LevelFiles.Entry e in _openList)
                    {
                        if (folder != e.Folder)
                        {
                            folder = e.Folder;
                            GUILayout.Label(e.Folder == LevelFiles.Folder.Game ? "in the game" : "drafts", _dim);
                        }
                        if (GUILayout.Button(e.Id, e.Id == Doc.Id ? _btnOn : _btn))
                        {
                            LevelFiles.Entry entry = e;
                            _dialog = Dialog.None;
                            GuardUnsaved($"Open {entry.Id}", () => Open(entry.Id));
                        }
                    }
                    GUILayout.EndScrollView();
                    if (GUILayout.Button("cancel (Esc)", _btn)) _dialog = Dialog.None;
                    GUILayout.EndArea();
                    break;
                }
                case Dialog.New:
                {
                    var r = new Rect(w * 0.5f - 200, h * 0.5f - 110, 400, 210);
                    GUI.Box(r, GUIContent.none, _solid);
                    GUILayout.BeginArea(new Rect(r.x + 14, r.y + 12, r.width - 28, r.height - 22));
                    GUILayout.Label("NEW DRAFT", _head);
                    GUILayout.BeginHorizontal();
                    GUILayout.Label("id", _dim, GUILayout.Width(50));
                    _newId = GUILayout.TextField(_newId, _field);
                    GUILayout.EndHorizontal();
                    GUILayout.BeginHorizontal();
                    GUILayout.Label("screens", _dim, GUILayout.Width(50));
                    for (int i = 1; i <= 4; i++) if (GUILayout.Button($"{i} wide", _newW == i ? _btnOn : _btn)) _newW = i;
                    GUILayout.EndHorizontal();
                    GUILayout.BeginHorizontal();
                    GUILayout.Label("", _dim, GUILayout.Width(50));
                    for (int i = 1; i <= 4; i++) if (GUILayout.Button($"{i} tall", _newH == i ? _btnOn : _btn)) _newH = i;
                    GUILayout.EndHorizontal();
                    bool ok = LevelFiles.IsValidId(_newId) && LevelFiles.Find(_newId) == null;
                    GUILayout.Label(ok ? "saved to Assets/LevelDrafts; move it into the game when it's ready" : "id must be new: letters, digits, _ or -",
                        ok ? _small : _bad);
                    GUILayout.FlexibleSpace();
                    GUILayout.BeginHorizontal();
                    GUI.enabled = ok;
                    if (GUILayout.Button("create", _btnOn))
                    {
                        string id = _newId;
                        int sx = _newW, sy = _newH;
                        _dialog = Dialog.None;
                        GuardUnsaved("Start a new level", () => { NewLevel(id, sx, sy); EnterEdit(Vector2Int.zero); });
                    }
                    GUI.enabled = true;
                    if (GUILayout.Button("cancel", _btn)) _dialog = Dialog.None;
                    GUILayout.EndHorizontal();
                    GUILayout.EndArea();
                    break;
                }
                case Dialog.Confirm:
                {
                    var r = new Rect(w * 0.5f - 220, h * 0.5f - 60, 440, 120);
                    GUI.Box(r, GUIContent.none, _solid);
                    GUILayout.BeginArea(new Rect(r.x + 14, r.y + 12, r.width - 28, r.height - 22));
                    GUILayout.Label(_confirmText, _label);
                    GUILayout.FlexibleSpace();
                    GUILayout.BeginHorizontal();
                    if (_confirmYes != null)
                    {
                        if (GUILayout.Button(_confirmYes, _btnOn)) { _dialog = Dialog.None; _confirmAction?.Invoke(); }
                        if (GUILayout.Button("cancel", _btn)) _dialog = Dialog.None;
                    }
                    else if (GUILayout.Button("save first", _btnOn))
                    {
                        _dialog = Dialog.None;
                        if (Save()) _confirmAction?.Invoke();
                    }
                    if (_confirmYes == null && GUILayout.Button("discard changes", _btn))
                    {
                        _dialog = Dialog.None;
                        LevelFiles.ClearRecovery(Doc.Id);
                        _savedText = Doc.ToText(); // so the action doesn't ask again
                        _dirtyVersion = -1;
                        _confirmAction?.Invoke();
                    }
                    if (_confirmYes == null && GUILayout.Button("cancel", _btn)) _dialog = Dialog.None;
                    GUILayout.EndHorizontal();
                    GUILayout.EndArea();
                    break;
                }
                case Dialog.SaveAs: DrawSaveAs(w, h); break;
                case Dialog.File: DrawFileMenu(w, h); break;
                case Dialog.Rename: DrawRename(w, h); break;
                case Dialog.Import: DrawImport(w, h); break;
                case Dialog.History: DrawHistory(w, h); break;
            }
        }

        private void DrawSaveAs(float w, float h)
        {
            var r = new Rect(w * 0.5f - 220, h * 0.5f - 100, 440, 190);
            GUI.Box(r, GUIContent.none, _solid);
            GUILayout.BeginArea(new Rect(r.x + 14, r.y + 12, r.width - 28, r.height - 22));
            GUILayout.Label(ReadOnly ? "SAVE YOUR OWN COPY" : "SAVE AS", _head);
            GUILayout.BeginHorizontal();
            GUILayout.Label("id", _dim, GUILayout.Width(50));
            _saveAsId = GUILayout.TextField(_saveAsId, _field);
            GUILayout.EndHorizontal();
            if (LevelFiles.CanWriteProject)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label("into", _dim, GUILayout.Width(50));
                foreach (LevelFiles.Folder f in new[] { LevelFiles.Folder.Game, LevelFiles.Folder.Drafts, LevelFiles.Folder.Custom })
                    if (GUILayout.Button(FolderName(f), _saveAsFolder == f ? _btnOn : _btn)) _saveAsFolder = f;
                GUILayout.EndHorizontal();
            }
            bool ok = LevelFiles.IsValidId(_saveAsId) && !LevelFiles.Exists(_saveAsId);
            GUILayout.Label(ok ? $"saved to {FolderName(_saveAsFolder)}; you keep editing the new one" : "id must be new: letters, digits, _ or -", ok ? _small : _bad);
            GUILayout.FlexibleSpace();
            GUILayout.BeginHorizontal();
            GUI.enabled = ok;
            if (GUILayout.Button("save", _btnOn)) { _dialog = Dialog.None; SaveAs(_saveAsId, _saveAsFolder); }
            GUI.enabled = true;
            if (GUILayout.Button("cancel", _btn)) _dialog = Dialog.None;
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }

        private void DrawImport(float w, float h)
        {
            var r = new Rect(w * 0.5f - 300, 60, 600, h - 120);
            GUI.Box(r, GUIContent.none, _solid);
            GUILayout.BeginArea(new Rect(r.x + 14, r.y + 12, r.width - 28, r.height - 22));
            GUILayout.Label("IMPORT LEVELS", _head);
            GUILayout.Label(WebBridge.IsWeb
                ? "Load the file someone sent you, or copy its text and press Ctrl+V (Cmd+V) here."
                : "Load the file someone sent you, or paste its text below (Ctrl+V).", _small);
            GUILayout.BeginHorizontal();
            if (WebBridge.CanPickFile && GUILayout.Button("load a file...", _btnOn, GUILayout.Width(120)))
                WebBridge.PickFile((name, text) => { if (text != null) { _importText = text; _importName = name; } });
            if (!WebBridge.CanPickFile && GUILayout.Button("open the import folder", _btn, GUILayout.Width(170))) WebBridge.Reveal(LevelFiles.ImportDir);
            if (GUILayout.Button("clear", _btn, GUILayout.Width(60))) { _importText = ""; _importName = null; }
            GUILayout.EndHorizontal();
            foreach (string f in _importFiles)
                if (GUILayout.Button(System.IO.Path.GetFileName(f), _btn))
                {
                    try { _importText = System.IO.File.ReadAllText(f); _importName = System.IO.Path.GetFileName(f); }
                    catch (Exception e) { Say("can't read it: " + e.Message, true); }
                }
            _importScroll = GUILayout.BeginScrollView(_importScroll, GUILayout.ExpandHeight(true));
            GUI.SetNextControlName("import");
            _importText = GUILayout.TextArea(_importText ?? "", _area, GUILayout.ExpandHeight(true));
            GUILayout.EndScrollView();
            List<LevelShare.Item> items = string.IsNullOrWhiteSpace(_importText) ? new List<LevelShare.Item>() : LevelShare.Unpack(_importText, out _);
            GUILayout.Label(items.Count == 0 ? "no levels yet" : $"{items.Count} level(s): " + string.Join(", ", items.ConvertAll(i => i.Id)), items.Count > 0 ? _good : _dim);
            if (LevelFiles.CanWriteProject)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label("into", _dim, GUILayout.Width(40));
                foreach (LevelFiles.Folder f in new[] { LevelFiles.Folder.Drafts, LevelFiles.Folder.Custom, LevelFiles.Folder.Game })
                    if (GUILayout.Button(FolderName(f), _importFolder == f ? _btnOn : _btn)) _importFolder = f;
                GUILayout.EndHorizontal();
            }
            GUILayout.BeginHorizontal();
            GUI.enabled = items.Count > 0;
            if (GUILayout.Button("import", _btnOn))
            {
                string text = _importText, name = _importName;
                LevelFiles.Folder folder = _importFolder;
                _dialog = Dialog.None;
                GuardUnsaved("Import (opens the first imported level)", () => ImportText(text, folder, name));
            }
            GUI.enabled = true;
            if (GUILayout.Button("cancel", _btn)) _dialog = Dialog.None;
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }

        private string _importName;

        private void DrawHistory(float w, float h)
        {
            var r = new Rect(w * 0.5f - 360, 60, 720, h - 120);
            GUI.Box(r, GUIContent.none, _solid);
            GUILayout.BeginArea(new Rect(r.x + 14, r.y + 12, r.width - 28, r.height - 22));
            GUILayout.BeginHorizontal();
            GUILayout.BeginVertical(GUILayout.Width(330));
            GUILayout.Label("UNDO STEPS (this session)", _head);
            GUILayout.Label("click one to jump there; later steps stay redoable", _small);
            _historyScroll = GUILayout.BeginScrollView(_historyScroll);
            List<string> timeline = _history.Timeline(out int current);
            for (int i = timeline.Count - 1; i >= 0; i--)
            {
                string label = $"{i,3}  {timeline[i]}" + (i == current ? "   ← now" : "");
                if (GUILayout.Button(label, i == current ? _btnOn : i > current ? _btnDim : _btn)) JumpHistory(i);
            }
            GUILayout.EndScrollView();
            GUILayout.EndVertical();
            GUILayout.Space(12);
            GUILayout.BeginVertical();
            GUILayout.Label("SAVED VERSIONS of " + Doc.Id, _head);
            GUILayout.Label("every save keeps a copy; restoring one is an edit you can undo", _small);
            _revisionScroll = GUILayout.BeginScrollView(_revisionScroll);
            if (_revisions.Count == 0) GUILayout.Label("none yet: they start with your first save", _dim);
            foreach (LevelFiles.Revision rev in _revisions)
                if (GUILayout.Button(rev.Time.ToString("ddd d MMM  HH:mm:ss"), _btn))
                {
                    LevelFiles.Revision chosen = rev;
                    _dialog = Dialog.None;
                    RestoreRevision(chosen);
                }
            GUILayout.EndScrollView();
            GUILayout.EndVertical();
            GUILayout.EndHorizontal();
            if (GUILayout.Button("close (Esc)", _btn, GUILayout.Width(120))) _dialog = Dialog.None;
            GUILayout.EndArea();
        }

        // ---------------------------------------------------------------- scenes and stamps (side panel)

        private void DrawScenesSection()
        {
            GUILayout.Space(10);
            GUILayout.Label(new GUIContent("SCENES", "small cut-scenes: dialogue, title cards, camera looks, scripted walks"), _head);
            for (int i = 0; i < Doc.Scenes.Count; i++)
            {
                SceneDef sc = Doc.Scenes[i];
                string trig = sc.Trigger == SceneTrigger.Start ? "at start" : sc.Trigger == SceneTrigger.Exit ? "at the exit" : "area";
                if (GUILayout.Button($"{sc.Name}   <{trig}, {sc.Steps.Count} steps>", _sceneIndex == i ? _btnOn : _btn))
                    SelectScene(_sceneIndex == i ? -1 : i);
            }
            GUILayout.BeginHorizontal();
            GUILayout.Label("add", _dim, GUILayout.Width(28));
            if (GUILayout.Button(new GUIContent("start", "plays when the level begins"), _btn)) AddScene(SceneTrigger.Start);
            if (GUILayout.Button(new GUIContent("area", "plays when you walk into an area (the selection, if you have one)"), _btn)) AddScene(SceneTrigger.Enter);
            if (GUILayout.Button(new GUIContent("exit", "plays on reaching the exit"), _btn)) AddScene(SceneTrigger.Exit);
            GUILayout.EndHorizontal();
            PlayScenes = GUILayout.Toggle(PlayScenes, new GUIContent(" play scenes while testing", "off: scenes are skipped (walks/jumps still happen)"));

            if (_sceneIndex < 0 || _sceneIndex >= Doc.Scenes.Count) return;
            SceneDef s = Doc.Scenes[_sceneIndex];
            if (_sceneTextFor != _sceneIndex || (_sceneTextVersion != Version && GUI.GetNameOfFocusedControl() != "scene"))
            {
                _sceneTextFor = _sceneIndex;
                _sceneText = s.StepsText();
                _sceneNameField = s.Name;
                _sceneError = null;
            }
            _sceneTextVersion = Version;
            GUILayout.BeginHorizontal();
            GUILayout.Label("name", _dim, GUILayout.Width(34));
            GUI.SetNextControlName("scenename");
            _sceneNameField = GUILayout.TextField(_sceneNameField, _field);
            if (_sceneNameField != s.Name && GUI.GetNameOfFocusedControl() != "scenename") RenameScene(_sceneIndex, _sceneNameField);
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            foreach (SceneTrigger t in new[] { SceneTrigger.Start, SceneTrigger.Enter, SceneTrigger.Exit })
                if (GUILayout.Button(t == SceneTrigger.Enter ? "area" : t.ToString().ToLowerInvariant(), s.Trigger == t ? _btnOn : _btn))
                    SetSceneTrigger(_sceneIndex, t);
            GUILayout.EndHorizontal();
            if (s.Trigger == SceneTrigger.Enter)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label($"area {s.Area.x},{s.Area.y}  {s.Area.width}x{s.Area.height}", _small);
                GUI.enabled = _selection != null;
                if (GUILayout.Button(new GUIContent("= selection", "select an area (V), then click"), _btn, GUILayout.Width(84))) SetSceneArea(_sceneIndex);
                GUI.enabled = true;
                GUILayout.EndHorizontal();
            }
            GUILayout.Label("steps (one per line):", _dim);
            GUI.SetNextControlName("scene");
            string text = GUILayout.TextArea(_sceneText, _area, GUILayout.MinHeight(110));
            if (text != _sceneText)
            {
                _sceneText = text;
                SetSceneSteps(_sceneIndex, text);
            }
            if (_sceneError != null) GUILayout.Label(_sceneError, _bad);
            GUILayout.Label("say who: text · say text · card text · look x y · back · wait 1 · walk 3 · walk -2 · jump", _small);
            GUILayout.Label("x, y are cells from the bottom-left (the status bar shows them)", _small);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(new GUIContent("▶ preview", "test from the start and play this scene right away"), _btn)) PreviewScene(_sceneIndex);
            if (GUILayout.Button("delete scene", _btn)) DeleteScene(_sceneIndex);
            GUILayout.EndHorizontal();
        }

        private void DrawStampsSection()
        {
            GUILayout.Space(10);
            GUILayout.Label(new GUIContent("STAMPS", "saved pieces of level to reuse anywhere"), _head);
            GUILayout.BeginHorizontal();
            GUI.SetNextControlName("stamp");
            _stampName = GUILayout.TextField(_stampName, _field);
            GUI.enabled = _selection != null && _stampName.Trim().Length > 0;
            if (GUILayout.Button(new GUIContent("save", "save the selection as a stamp with this name"), _btn, GUILayout.Width(46)))
            {
                if (SaveStamp(_stampName)) { _stampName = ""; _unfocus = true; }
            }
            GUI.enabled = true;
            GUILayout.EndHorizontal();
            List<string> names = StampNames;
            if (names.Count == 0) GUILayout.Label("select something (V), type a name, save", _small);
            foreach (string n in names)
            {
                GUILayout.BeginHorizontal();
                if (GUILayout.Button(new GUIContent(n, "click, then click in the level to place it"), _btn)) UseStamp(n);
                string name = n;
                if (GUILayout.Button(new GUIContent("x", "delete this stamp"), _btn, GUILayout.Width(22)))
                    Confirm($"Delete the stamp '{name}'?", "delete", () => DeleteStamp(name));
                GUILayout.EndHorizontal();
            }
        }

        // ---------------------------------------------------------------- styles

        private void EnsureStyles()
        {
            if (_panel != null) return;
            Color text = Palette.Text;
            _panel = new GUIStyle(GUI.skin.box) { normal = { background = Tex(Palette.WithAlpha(Palette.Background, 0.92f)) }, border = new RectOffset(0, 0, 0, 0) };
            _solid = new GUIStyle(_panel) { normal = { background = Tex(Color.Lerp(Palette.Background, Palette.Grid, 0.25f)) } };
            _label = new GUIStyle(GUI.skin.label) { fontSize = 13, normal = { textColor = text }, wordWrap = true };
            _small = new GUIStyle(_label) { fontSize = 11, normal = { textColor = Palette.WithAlpha(text, 0.75f) } };
            _dim = new GUIStyle(_small) { normal = { textColor = Palette.WithAlpha(text, 0.45f) }, wordWrap = false };
            _head = new GUIStyle(_label) { fontSize = 12, fontStyle = FontStyle.Bold, normal = { textColor = Palette.Accent } };
            _big = new GUIStyle(_label) { fontSize = 22, fontStyle = FontStyle.Bold, normal = { textColor = Palette.Accent } };
            _bad = new GUIStyle(_small) { normal = { textColor = Color.Lerp(Palette.Danger, Color.white, 0.2f) } };
            _good = new GUIStyle(_small) { normal = { textColor = Palette.Spring } };
            _key = new GUIStyle(_small) { fontSize = 8, normal = { textColor = Palette.WithAlpha(text, 0.4f) }, wordWrap = false };
            Texture2D off = Tex(Color.Lerp(Palette.Background, Palette.Grid, 0.7f)), hover = Tex(Palette.Grid),
                on = Tex(Color.Lerp(Palette.Grid, Palette.Accent, 0.35f));
            _btn = new GUIStyle(GUI.skin.button)
            {
                fontSize = 12,
                normal = { background = off, textColor = text },
                hover = { background = hover, textColor = Color.white },
                active = { background = on, textColor = Color.white },
                margin = new RectOffset(2, 2, 2, 2),
                padding = new RectOffset(6, 6, 4, 4),
            };
            _btnOn = new GUIStyle(_btn) { normal = { background = on, textColor = Color.white }, hover = { background = on, textColor = Color.white } };
            _btnDim = new GUIStyle(_btn) { normal = { background = off, textColor = Palette.WithAlpha(text, 0.4f) } };
            _glyph = new GUIStyle(_btn) { fontSize = 17, fontStyle = FontStyle.Bold, padding = new RectOffset(0, 0, 0, 0) };
            _glyphOn = new GUIStyle(_glyph) { normal = { background = on, textColor = Color.white }, hover = { background = on, textColor = Color.white } };
            _field = new GUIStyle(GUI.skin.textField)
            {
                fontSize = 13,
                normal = { background = Tex(Color.Lerp(Palette.Background, Color.black, 0.4f)), textColor = text },
                focused = { background = Tex(Color.Lerp(Palette.Background, Palette.Grid, 0.5f)), textColor = Color.white },
                hover = { background = Tex(Color.Lerp(Palette.Background, Palette.Grid, 0.3f)), textColor = text },
                padding = new RectOffset(5, 5, 4, 4),
            };
            _area = new GUIStyle(_field) { wordWrap = true, fontSize = 12 };
            Texture2D accent = Tex(Color.Lerp(Palette.Accent, Palette.Background, 0.15f)), accentHover = Tex(Palette.Accent);
            _testBtn = new GUIStyle(_btn)
            {
                fontSize = 15, fontStyle = FontStyle.Bold,
                normal = { background = accent, textColor = Palette.Background },
                hover = { background = accentHover, textColor = Palette.Background },
                active = { background = accentHover, textColor = Color.black },
            };
            _tile = new GUIStyle(_btn) { padding = new RectOffset(2, 2, 2, 2), fontSize = 13 };
            _tileOn = new GUIStyle(_tile) { normal = { background = accent, textColor = Palette.Background }, hover = { background = accentHover } };
            _tileName = new GUIStyle(_small) { fontSize = 10, alignment = TextAnchor.UpperCenter, wordWrap = false, clipping = TextClipping.Clip };
            _btn.richText = true;
            _btnOn.richText = true;
        }

        private static Texture2D Tex(Color c)
        {
            var t = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave };
            t.SetPixel(0, 0, c);
            t.Apply();
            return t;
        }
    }
}
