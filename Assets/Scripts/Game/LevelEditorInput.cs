using System.Collections.Generic;
using LetterPlatformer.Authoring;
using LetterPlatformer.Core;
using LetterPlatformer.Sim;
using UnityEngine;
using UnityEngine.InputSystem;

namespace LetterPlatformer.Game
{
    /// <summary>Level editor: mouse tools, keyboard shortcuts and the camera.</summary>
    public sealed partial class LevelEditor
    {
        private Vector2Int _hover;
        private Vector2 _hoverWorld;
        private bool _hoverInside;
        private bool _pointerOverUi;
        private bool _typing;

        private bool _dragging;
        private int _dragButton;
        private Vector2Int _dragStart, _lastPaint;
        private bool _dragMoved;

        private RectInt? _selection;
        private Region _floating;
        private bool _floatIsMove;
        private Vector2Int _floatGrab;
        private Region _clip;
        private string _clipText;

        private int _noteIndex = -1;
        private Vector2Int _noteGrab;
        private bool _focusNote;
        /// <summary>The next drag in the level sets the selected note's "at" area (where you have to get to see it).</summary>
        private bool _notePickReach;
        private bool _pendingTextCommit;

        public RectInt? Selection => _selection;
        public bool IsFloating => _floating != null;
        public Vector2Int Hover => _hover;

        private static bool Ctrl(Keyboard kb) =>
            kb.ctrlKey.isPressed || kb.leftCommandKey.isPressed || kb.rightCommandKey.isPressed;

        private void UpdateHover(Mouse mouse)
        {
            if (_cam == null) return;
            Vector2 p = mouse.position.ReadValue();
            Vector3 w = _cam.ScreenToWorldPoint(new Vector3(p.x, p.y, 10f));
            _hoverWorld = w;
            _hover = new Vector2Int(Mathf.FloorToInt(w.x), Mathf.FloorToInt(w.y));
            _hoverInside = Doc.InBounds(_hover.x, _hover.y);
            _pointerOverUi = OverUi(p);
        }

        // ---------------------------------------------------------------- edit mode

        private void UpdateEditInput()
        {
            Keyboard kb = Keyboard.current;
            Mouse mouse = Mouse.current;
            if (kb == null || mouse == null) return;
            UpdateHover(mouse);
            if (_pendingTextCommit && !_typing)
            {
                _pendingTextCommit = false;
                Commit("edit text");
            }
            if (_dialog != Dialog.None) return;
            UpdateCameraInput(kb, mouse);
            if (!_typing) EditKeys(kb);
            EditMouse(kb, mouse);
        }

        private void EditKeys(Keyboard kb)
        {
            bool ctrl = Ctrl(kb), shift = kb.shiftKey.isPressed;
            if (ctrl)
            {
                if (kb.zKey.wasPressedThisFrame) { if (shift) Redo(); else Undo(); }
                else if (kb.yKey.wasPressedThisFrame) Redo();
                else if (kb.sKey.wasPressedThisFrame) { if (shift) ShowSaveAs(Folder); else Save(); }
                else if (kb.oKey.wasPressedThisFrame) ShowDialog(Dialog.Open);
                else if (kb.nKey.wasPressedThisFrame) ShowDialog(Dialog.New);
                else if (kb.iKey.wasPressedThisFrame) ShowDialog(Dialog.Import);
                else if (kb.eKey.wasPressedThisFrame) ExportCurrent();
                else if (kb.hKey.wasPressedThisFrame) ShowDialog(Dialog.History);
                else if (kb.cKey.wasPressedThisFrame) CopySelection(cut: false);
                else if (kb.xKey.wasPressedThisFrame) CopySelection(cut: true);
                else if (kb.vKey.wasPressedThisFrame) { if (!WebBridge.IsWeb) Paste(); } // the browser's paste event brings the text
                else if (kb.dKey.wasPressedThisFrame) { CopySelection(cut: false); Paste(); }
                else if (kb.aKey.wasPressedThisFrame) { _selection = new RectInt(0, 0, Doc.Width, Doc.Height); CurrentTool = Tool.Select; }
                return;
            }

            if (kb.escapeKey.wasPressedThisFrame)
            {
                if (_floating != null) CancelFloating();
                else if (WireChannel != 0) ClearWirePick();
                else if (_selection != null) _selection = null;
                else if (_noteIndex >= 0) _noteIndex = -1;
                else if (_showHelp) _showHelp = false;
            }
            if (kb.f1Key.wasPressedThisFrame) _showHelp = !_showHelp;

            if (kb.bKey.wasPressedThisFrame) SetTool(Tool.Brush);
            if (kb.rKey.wasPressedThisFrame) SetTool(Tool.Rect);
            if (kb.gKey.wasPressedThisFrame) SetTool(Tool.Fill);
            if (kb.vKey.wasPressedThisFrame) SetTool(Tool.Select);
            if (kb.nKey.wasPressedThisFrame) SetTool(Tool.Note);
            if (kb.wKey.wasPressedThisFrame) SetTool(Tool.Wire);
            if (kb.iKey.wasPressedThisFrame && _hoverInside) Pick(_hover);

            Key[] digits = { Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5, Key.Digit6, Key.Digit7, Key.Digit8, Key.Digit9, Key.Digit0 };
            for (int i = 0; i < digits.Length && i < Hotbar.Length; i++)
                if (kb[digits[i]].wasPressedThisFrame) SetBrush(Hotbar[i]);
            if (kb.qKey.wasPressedThisFrame) CycleBrush(-1);
            if (kb.eKey.wasPressedThisFrame) CycleBrush(1);

            if (kb.tabKey.wasPressedThisFrame) { Resume(); return; }
            if (kb.pKey.wasPressedThisFrame) { PlayFromStart(); return; }
            if (kb.tKey.wasPressedThisFrame && _hoverInside) { PlayFrom(_hover, TestForm); return; }
            if (kb.leftBracketKey.wasPressedThisFrame) CycleTestForm(-1);
            if (kb.rightBracketKey.wasPressedThisFrame) CycleTestForm(1);
            if (kb.jKey.wasPressedThisFrame) { ShowReach = !ShowReach; Say(ShowReach ? "jump arcs on" : "jump arcs off"); }
            if (kb.kKey.wasPressedThisFrame) CheckSolution();
            if (kb.fKey.wasPressedThisFrame) ToggleFrame();
            if (kb.hKey.wasPressedThisFrame) Flip(vertical: shift);
            if (kb.deleteKey.wasPressedThisFrame || kb.backspaceKey.wasPressedThisFrame) DeleteSelected();
        }

        private void EditMouse(Keyboard kb, Mouse mouse)
        {
            bool overUi = _pointerOverUi;
            bool panning = kb.spaceKey.isPressed || mouse.middleButton.isPressed;
            bool lDown = mouse.leftButton.wasPressedThisFrame && !overUi && !panning;
            bool rDown = mouse.rightButton.wasPressedThisFrame && !overUi && !panning;
            if ((lDown || rDown) && _typing) _unfocus = true;

            if (_floating != null)
            {
                if (lDown)
                {
                    Vector2Int at = FloatAt();
                    Doc.Paste(_floating, at);
                    if (_floatIsMove)
                    {
                        _selection = Doc.Clip(new RectInt(at.x, at.y, _floating.Width, _floating.Height));
                        _floating = null;
                        Changed("move");
                    }
                    else Changed("paste");
                }
                else if (rDown) CancelFloating();
                return;
            }

            if (lDown && kb.altKey.isPressed) { Pick(_hover); return; }

            bool held = _dragButton == 0 ? mouse.leftButton.isPressed : mouse.rightButton.isPressed;
            bool released = _dragging && !held;
            switch (CurrentTool)
            {
                case Tool.Brush:
                    if ((lDown || rDown) && kb.shiftKey.isPressed && _hasLastStroke)
                    {
                        // Shift+click: a straight line from the end of the last stroke.
                        _dragButton = lDown ? 0 : 1;
                        PaintLine(_lastStrokeEnd, _hover, StrokeGlyph);
                        _lastStrokeEnd = _hover;
                        Commit($"line of {Legend.NameOf(StrokeGlyph)}");
                        break;
                    }
                    if (lDown || rDown)
                    {
                        StartDrag(lDown ? 0 : 1);
                        PaintCell(_hover.x, _hover.y, StrokeGlyph);
                    }
                    else if (_dragging && held && _hover != _lastPaint)
                    {
                        PaintLine(_lastPaint, _hover, StrokeGlyph);
                        _lastPaint = _hover;
                    }
                    if (released)
                    {
                        _dragging = false;
                        _lastStrokeEnd = _hover;
                        _hasLastStroke = true;
                        Commit($"paint {Legend.NameOf(StrokeGlyph)}");
                    }
                    break;

                case Tool.Rect:
                    if (lDown || rDown) StartDrag(lDown ? 0 : 1);
                    if (released)
                    {
                        _dragging = false;
                        Doc.FillRect(DragRect(), StrokeGlyph, hollow: kb.shiftKey.isPressed);
                        Changed(kb.shiftKey.isPressed ? "outline" : "fill rect");
                    }
                    break;

                case Tool.Fill:
                    if ((lDown || rDown) && _hoverInside)
                    {
                        char g = lDown ? Brush : '.';
                        if (g == '*') { Say("one start per level: use the brush", true); break; }
                        if (kb.shiftKey.isPressed)
                        {
                            // Shift+click: replace every cell like this one (inside the selection, if there is one).
                            char from = Doc.Get(_hover);
                            RectInt area = _selection ?? new RectInt(0, 0, Doc.Width, Doc.Height);
                            int m = Doc.Replace(from, g, area);
                            if (m > 0) { Changed($"replace {Legend.NameOf(from)} with {Legend.NameOf(g)}"); Say($"replaced {m} cells"); }
                            break;
                        }
                        int n = Doc.FloodFill(_hover.x, _hover.y, g);
                        if (n > 0) { Changed($"fill {Legend.NameOf(g)}"); Say($"filled {n} cells"); }
                    }
                    break;

                case Tool.Select:
                    if (lDown)
                    {
                        if (_selection != null && _selection.Value.Contains(_hover) && !kb.shiftKey.isPressed) Lift();
                        else StartDrag(0);
                    }
                    else if (rDown) _selection = null;
                    if (released)
                    {
                        _dragging = false;
                        _selection = DragRect();
                    }
                    break;

                case Tool.Wire:
                    if (lDown && _hoverInside) WireClick(_hover);
                    else if (rDown && _hoverInside) Unwire(_hover);
                    break;

                case Tool.Note:
                    if (_notePickReach && _noteIndex >= 0 && _noteIndex < Doc.Notes.Count)
                    {
                        if (lDown && _hoverInside) StartDrag(0);
                        else if (rDown) _notePickReach = false;
                        if (released && _dragging)
                        {
                            _dragging = false;
                            _notePickReach = false;
                            DocNote pn = Doc.Notes[_noteIndex];
                            pn.Reach = DragRect();
                            Doc.Notes[_noteIndex] = pn;
                            Changed("note shows when you reach a spot");
                        }
                        break;
                    }
                    if (lDown)
                    {
                        int i = _dv.NoteAt(_hoverWorld);
                        if (i >= 0)
                        {
                            _noteIndex = i;
                            _noteGrab = _hover - new Vector2Int(Doc.Notes[i].X, Doc.Notes[i].Y);
                            StartDrag(0);
                        }
                        else if (_hoverInside)
                        {
                            Doc.Notes.Add(new DocNote { X = _hover.x, Y = _hover.y, Text = "note" });
                            _noteIndex = Doc.Notes.Count - 1;
                            _focusNote = true;
                            Changed("add note");
                        }
                    }
                    else if (rDown)
                    {
                        int i = _dv.NoteAt(_hoverWorld);
                        if (i >= 0) { Doc.Notes.RemoveAt(i); _noteIndex = -1; Changed("delete note"); }
                    }
                    if (_dragging && held && _noteIndex >= 0 && _noteIndex < Doc.Notes.Count)
                    {
                        Vector2Int c = _hover - _noteGrab;
                        DocNote n = Doc.Notes[_noteIndex];
                        if (Doc.InBounds(c.x, c.y) && (n.X != c.x || n.Y != c.y))
                        {
                            n.X = c.x;
                            n.Y = c.y;
                            Doc.Notes[_noteIndex] = n;
                            Bump();
                            _dragMoved = true;
                        }
                    }
                    if (released)
                    {
                        _dragging = false;
                        if (_dragMoved) Commit("move note");
                    }
                    break;
            }
        }

        private char StrokeGlyph => _dragButton == 1 ? '.' : Brush;
        private Vector2Int _lastStrokeEnd;
        private bool _hasLastStroke;

        private void StartDrag(int button)
        {
            _dragging = true;
            _dragButton = button;
            _dragStart = _hover;
            _lastPaint = _hover;
            _dragMoved = false;
        }

        private RectInt DragRect()
        {
            int x0 = Mathf.Min(_dragStart.x, _hover.x), y0 = Mathf.Min(_dragStart.y, _hover.y);
            int x1 = Mathf.Max(_dragStart.x, _hover.x), y1 = Mathf.Max(_dragStart.y, _hover.y);
            return Doc.Clip(new RectInt(x0, y0, x1 - x0 + 1, y1 - y0 + 1));
        }

        private void PaintLine(Vector2Int a, Vector2Int b, char g)
        {
            // Bresenham, so fast strokes don't leave gaps.
            int dx = Mathf.Abs(b.x - a.x), dy = -Mathf.Abs(b.y - a.y);
            int sx = a.x < b.x ? 1 : -1, sy = a.y < b.y ? 1 : -1, err = dx + dy;
            Vector2Int c = a;
            for (int guard = 0; guard < 4096; guard++)
            {
                PaintCell(c.x, c.y, g);
                if (c == b) break;
                int e2 = 2 * err;
                if (e2 >= dy) { err += dy; c.x += sx; }
                if (e2 <= dx) { err += dx; c.y += sy; }
            }
        }

        public void SetTool(Tool t)
        {
            if (_floating != null && t != CurrentTool) CancelFloating();
            CurrentTool = t;
            _dragging = false;
            if (t != Tool.Note) { _noteIndex = -1; _notePickReach = false; }
            if (t != Tool.Wire) ClearWirePick();
        }

        public void SetBrush(char g)
        {
            Brush = g;
            if (CurrentTool == Tool.Select || CurrentTool == Tool.Note) SetTool(Tool.Brush);
        }

        private void CycleBrush(int d)
        {
            IReadOnlyList<char> p = PaletteGlyphs;
            int i = 0;
            for (int k = 0; k < p.Count; k++) if (p[k] == Brush) i = k;
            SetBrush(p[((i + d) % p.Count + p.Count) % p.Count]);
        }

        private void CycleTestForm(int d)
        {
            IReadOnlyList<char> f = TestForms;
            int i = 0;
            for (int k = 0; k < f.Count; k++) if (f[k] == TestForm) i = k;
            TestForm = f[((i + d) % f.Count + f.Count) % f.Count];
            Say($"test letter {TestForm}");
        }

        private void Pick(Vector2Int cell)
        {
            if (!Doc.InBounds(cell.x, cell.y)) return;
            SetBrush(Doc.Get(cell));
            Say($"brush: {Legend.NameOf(Brush)}");
        }

        private bool _framedAll;

        private void ToggleFrame()
        {
            _framedAll = !_framedAll;
            if (_framedAll) FrameAll();
            else FrameScreen(new Vector2Int(Mathf.FloorToInt(_hoverWorld.x / Doc.ScreenW), Mathf.FloorToInt(_hoverWorld.y / Doc.ScreenH)));
        }

        // ---------------------------------------------------------------- selection and clipboard

        private Vector2Int FloatAt() => _hover - _floatGrab;

        public void CopySelection(bool cut)
        {
            if (_selection == null) { Say("select something first (V)", true); return; }
            RectInt r = _selection.Value;
            _clip = Doc.Copy(r);
            _clipText = _clip.ToText();
            GUIUtility.systemCopyBuffer = _clipText;
            if (cut)
            {
                Doc.FillRect(r, '.');
                Doc.RemoveNotesIn(r);
                Changed("cut");
            }
            Say($"{(cut ? "cut" : "copied")} {r.width}x{r.height}  (Ctrl+V pastes, also into a text editor)");
        }

        /// <summary>Float the clipboard (or level text copied from elsewhere) under the cursor; click to stamp, Esc to stop.</summary>
        public void Paste() => PasteText(GUIUtility.systemCopyBuffer);

        /// <summary>
        /// Paste <paramref name="text"/> from outside: level rows become a stamp; a whole level or share file opens the
        /// import dialog. Anything else pastes the editor's own clipboard.
        /// </summary>
        public void PasteText(string text)
        {
            if (!string.IsNullOrEmpty(text) && text != _clipText)
            {
                Region fromText = Region.FromText(text);
                if (fromText != null) { _clip = fromText; _clipText = text; }
                else if (LevelShare.Unpack(text, out _).Count > 0)
                {
                    ShowDialog(Dialog.Import);
                    _importText = text;
                    return;
                }
            }
            if (_clip == null) { Say("nothing to paste", true); return; }
            Float(_clip);
            Say("click to stamp (as often as you like), H flips, Esc stops");
        }

        private void Float(Region r)
        {
            CancelFloating();
            _floating = r;
            _floatIsMove = false;
            _floatGrab = new Vector2Int(r.Width / 2, r.Height / 2);
            if (CurrentTool == Tool.Note) SetTool(Tool.Brush);
        }

        private void OnWebPaste(string text)
        {
            if (Doc == null || !isActiveAndEnabled) return;
            if (_dialog == Dialog.Import) { _importText = text; return; }
            if (_dialog != Dialog.None || Current != Mode.Edit) return;
            if (_typing)
            {
                // IMGUI can't paste in the browser: drop it into the focused field ourselves.
                PasteIntoField(text);
                return;
            }
            PasteText(text);
        }

        // ---------------------------------------------------------------- stamps

        /// <summary>Save the selection as a named stamp (kept across levels).</summary>
        public bool SaveStamp(string name)
        {
            if (_selection == null) { Say("select something first (V), then save it as a stamp", true); return false; }
            name = LevelFiles.Slug(name);
            Region r = Doc.Copy(_selection.Value);
            try { LevelFiles.WriteStamp(name, r.ToText()); }
            catch (System.Exception e) { Say("couldn't save the stamp: " + e.Message, true); return false; }
            _stampNames = null;
            Say($"stamp '{name}' saved: click it in the side panel to place it");
            return true;
        }

        public void UseStamp(string name)
        {
            Region r = null;
            try { r = Region.FromText(System.IO.File.ReadAllText(LevelFiles.StampPath(name))); }
            catch (System.Exception) { /* reported below */ }
            if (r == null) { Say($"stamp '{name}' can't be read", true); return; }
            Float(r);
            Say($"placing '{name}': click to stamp, H flips, Esc stops");
        }

        public void DeleteStamp(string name)
        {
            LevelFiles.DeleteStamp(name);
            _stampNames = null;
            Say($"deleted stamp '{name}'");
        }

        private List<string> _stampNames;
        public List<string> StampNames => _stampNames ??= LevelFiles.StampNames();

        /// <summary>Pick the selection up to move it (the side panel's "move"): it follows the cursor; click to put it down.</summary>
        public void MoveSelection()
        {
            if (_selection == null) { Say("select something first", true); return; }
            RectInt r = _selection.Value;
            _floating = Doc.Copy(r);
            Doc.FillRect(r, '.');
            Doc.RemoveNotesIn(r);
            Bump();
            _floatIsMove = true;
            _floatGrab = new Vector2Int(r.width / 2, r.height / 2);
            _selection = null;
            Say("moving: click in the level to put it down (H flips, Esc puts it back)");
        }

        /// <summary>Copy the selection and carry the copy (the side panel's "copy"): click to place it, as often as you like.</summary>
        public void CopySelectionToPlace(bool cut)
        {
            if (_selection == null) { Say("select something first", true); return; }
            CopySelection(cut);
            Float(_clip);
            Say((cut ? "cut" : "copied") + ": click in the level to place it (again and again); H flips; Esc stops");
        }

        private void Lift()
        {
            RectInt r = _selection.Value;
            _floating = Doc.Copy(r);
            Doc.FillRect(r, '.');
            Doc.RemoveNotesIn(r);
            Bump();
            _floatIsMove = true;
            _floatGrab = _hover - r.min;
            _selection = null;
        }

        private void CancelFloating()
        {
            if (_floating == null) return;
            bool wasMove = _floatIsMove;
            _floating = null;
            if (wasMove)
            {
                LevelDoc before = _history.Peek();
                if (before != null) ReplaceDoc(before);
            }
        }

        public void Flip(bool vertical)
        {
            if (_floating != null)
            {
                _floating = vertical ? _floating.FlipY() : _floating.FlipX();
                if (!_floatIsMove) _clip = _floating;
                return;
            }
            if (_selection == null) { Say("select something to flip (V), or flip while pasting", true); return; }
            RectInt r = _selection.Value;
            Region reg = Doc.Copy(r);
            Doc.RemoveNotesIn(r);
            Doc.Paste(vertical ? reg.FlipY() : reg.FlipX(), r.min);
            Changed(vertical ? "flip vertically" : "flip");
        }

        private void DeleteSelected()
        {
            if (_selection != null)
            {
                Doc.FillRect(_selection.Value, '.');
                Doc.RemoveNotesIn(_selection.Value);
                Changed("clear");
            }
            else if (_noteIndex >= 0 && _noteIndex < Doc.Notes.Count)
            {
                Doc.Notes.RemoveAt(_noteIndex);
                _noteIndex = -1;
                Changed("delete note");
            }
        }

        // ---------------------------------------------------------------- overlays for tools

        private void DrawToolOverlays()
        {
            bool showCursor = _hoverInside && !_pointerOverUi && _dialog == Dialog.None;
            Color cursor = Palette.WithAlpha(Palette.Text, 0.7f);

            if (_floating != null && showCursor)
            {
                Vector2Int at = FloatAt();
                _dv.SetGhost(_floating, at, Doc.StartLetter);
                _dv.Box("cursor", new Rect(at.x, at.y, _floating.Width, _floating.Height), Palette.WithAlpha(Palette.Accent, 0.9f));
            }
            else _dv.SetGhost(null, default, Doc.StartLetter);

            bool brushy = CurrentTool == Tool.Brush || (CurrentTool == Tool.Rect && !_dragging);
            if (_floating == null && showCursor && brushy && Brush != '.') _dv.SetBrushGhost(Brush, _hover, Doc.StartLetter);
            else _dv.SetBrushGhost('\0', default, Doc.StartLetter);

            if (_floating == null)
            {
                if (_dragging && (CurrentTool == Tool.Rect || CurrentTool == Tool.Select))
                {
                    RectInt r = DragRect();
                    Color c = CurrentTool == Tool.Select ? Palette.Accent : _dragButton == 1 ? Palette.Danger : GlyphColor(Brush);
                    _dv.Box("cursor", new Rect(r.x, r.y, r.width, r.height), Palette.WithAlpha(c, 0.9f), 0.08f);
                }
                else if (showCursor)
                {
                    _dv.Box("cursor", new Rect(_hover.x, _hover.y, 1, 1), Brush == '.' && brushy ? Palette.WithAlpha(Palette.Danger, 0.8f) : cursor);
                }
                else _dv.HideLine("cursor");
            }

            if (_selection != null)
            {
                RectInt s = _selection.Value;
                _dv.Box("selection", new Rect(s.x, s.y, s.width, s.height), Palette.WithAlpha(Palette.Accent, 0.95f), 0.09f, 44);
            }
            else _dv.HideLine("selection");

            DrawSceneAreas();

            if (CurrentTool == Tool.Note && _noteIndex >= 0 && _noteIndex < Doc.Notes.Count)
                _dv.Box("note", _dv.NoteRect(_noteIndex), Palette.WithAlpha(Palette.Accent, 0.9f), 0.06f, 44);
            else _dv.HideLine("note");
            // The selected note's "at" area (or the one being dragged out), dashed-looking in the wire teal.
            RectInt? reach = null;
            if (CurrentTool == Tool.Note && _noteIndex >= 0 && _noteIndex < Doc.Notes.Count)
            {
                if (_notePickReach && _dragging) reach = DragRect();
                else if (Doc.Notes[_noteIndex].HasReach) reach = Doc.Notes[_noteIndex].Reach;
            }
            if (reach != null)
            {
                RectInt a = reach.Value;
                _dv.Box("note reach", new Rect(a.x, a.y, a.width, a.height), Palette.WithAlpha(Palette.ForChannel(2), 0.9f), 0.05f, 44);
            }
            else _dv.HideLine("note reach");
        }

        // ---------------------------------------------------------------- camera

        private void UpdateCameraInput(Keyboard kb, Mouse mouse)
        {
            if (_cam == null) return;
            float unitsPerPixel = 2f * _zoom / Mathf.Max(1, _cam.pixelHeight);
            float scroll = mouse.scroll.ReadValue().y;
            if (Mathf.Abs(scroll) > 0.01f && !_pointerOverUi)
            {
                Vector2 before = _hoverWorld;
                float k = Mathf.Clamp(Mathf.Exp(-scroll * 0.0025f), 0.75f, 1.33f);
                _zoom = Mathf.Clamp(_zoom * k, 3f, 60f);
                // Keep the point under the cursor fixed.
                Vector2 p = mouse.position.ReadValue();
                float upp = 2f * _zoom / Mathf.Max(1, _cam.pixelHeight);
                Vector2 after = _camPos + (p - new Vector2(_cam.pixelWidth, _cam.pixelHeight) * 0.5f) * upp;
                _camPos += before - after;
            }
            bool panDrag = mouse.middleButton.isPressed || (kb.spaceKey.isPressed && mouse.leftButton.isPressed);
            if (panDrag) _camPos -= mouse.delta.ReadValue() * unitsPerPixel;
            if (!_typing && !Ctrl(kb))
            {
                var move = Vector2.zero;
                if (kb.leftArrowKey.isPressed) move.x -= 1f;
                if (kb.rightArrowKey.isPressed) move.x += 1f;
                if (kb.upArrowKey.isPressed) move.y += 1f;
                if (kb.downArrowKey.isPressed) move.y -= 1f;
                _camPos += move * (_zoom * 1.6f * Time.unscaledDeltaTime);
                if (kb.equalsKey.wasPressedThisFrame || kb.numpadPlusKey.wasPressedThisFrame) _zoom /= 1.25f;
                if (kb.minusKey.wasPressedThisFrame || kb.numpadMinusKey.wasPressedThisFrame) _zoom *= 1.25f;
            }
        }

        // ---------------------------------------------------------------- play mode

        private void UpdatePlayInput()
        {
            Keyboard kb = Keyboard.current;
            Mouse mouse = Mouse.current;
            if (kb == null || mouse == null) return;
            UpdateHover(mouse);
            if (FreeCamInPlay) UpdateCameraInput(kb, mouse);
            if (_typing) return;

            if (kb.tabKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame) { Suspend(); return; }
            if (_completed != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame)) SaveSolution();
            if (kb.backspaceKey.wasPressedThisFrame) { RestartTest(); return; }
            if (kb.f5Key.wasPressedThisFrame) QuickSave();
            if (kb.f9Key.wasPressedThisFrame) { QuickLoad(); return; }
            if (kb.f1Key.wasPressedThisFrame) _showHelp = !_showHelp;

            Key[] digits = { Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5, Key.Digit6, Key.Digit7, Key.Digit8, Key.Digit9 };
            for (int i = 0; i < TestForms.Count && i < digits.Length; i++)
                if (kb[digits[i]].wasPressedThisFrame) ForceForm(TestForms[i]);

            if (kb.gKey.wasPressedThisFrame) SetGod(!God);
            if (kb.tKey.wasPressedThisFrame) CycleSpeed();
            if (kb.fKey.wasPressedThisFrame)
            {
                _view.Frozen = !_view.Frozen;
                Say(_view.Frozen ? "frozen: . steps one frame, F to run" : "running");
            }
            if (kb.periodKey.wasPressedThisFrame && _view.Frozen) _view.StepOnce();
            if (kb.cKey.wasPressedThisFrame) { SetFreeCamInPlay(!FreeCamInPlay); Say(FreeCamInPlay ? "free camera (wheel zooms, middle-drag pans)" : "game camera"); }
            if (mouse.leftButton.wasPressedThisFrame && Ctrl(kb) && !_pointerOverUi) Teleport(_hoverWorld);
        }
    }
}
