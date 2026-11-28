using System.Collections.Generic;
using LetterPlatformer.Authoring;
using LetterPlatformer.Core;
using LetterPlatformer.Sim;
using TMPro;
using UnityEngine;

namespace LetterPlatformer.Game
{
    /// <summary>
    /// Draws a <see cref="LevelDoc"/> for the level editor with the game's own tile art (<see cref="TileArt"/>), plus a
    /// grid, screen frames and overlay lines (cursor, selection, jump arcs, trails). Only changed cells are rebuilt, so
    /// painting stays smooth.
    /// </summary>
    public sealed class DocView
    {
        private readonly TMP_FontAsset _font;
        private readonly Material _mat;
        private readonly Transform _root, _content, _cellsRoot, _frameRoot, _notesRoot, _overlay;
        private GameObject[] _cells = System.Array.Empty<GameObject>();
        private char[] _shown = System.Array.Empty<char>();
        private int[] _shownChannel = System.Array.Empty<int>();
        private int _w, _h;
        private char _shownStart;
        private readonly List<TextMeshPro> _notes = new List<TextMeshPro>();
        private readonly List<DocNote> _shownNotes = new List<DocNote>();
        private readonly Dictionary<string, (LineRenderer lr, float width)> _lines = new Dictionary<string, (LineRenderer, float)>();
        private float _lineScale = 1f;
        private Transform _ghost, _brushGhost, _playerGhost;
        private Region _ghostRegion;
        private char _brushGhostGlyph, _brushGhostStart;
        private char _playerGhostGlyph;
        private static Sprite _gridSprite;

        public DocView(Transform parent, TMP_FontAsset font, Material mat)
        {
            _font = font;
            _mat = mat;
            _root = new GameObject("Doc View").transform;
            _root.SetParent(parent, false);
            _content = Child(_root, "Content");
            _frameRoot = Child(_content, "Frame");
            _cellsRoot = Child(_content, "Cells");
            _notesRoot = Child(_content, "Notes");
            _overlay = Child(_root, "Overlay");
        }

        private static Transform Child(Transform parent, string name)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            return t;
        }

        /// <summary>The level itself (cells, notes, grid). Overlay lines stay visible either way (trails show in play).</summary>
        public bool Visible
        {
            get => _content.gameObject.activeSelf;
            set => _content.gameObject.SetActive(value);
        }

        // ---------------------------------------------------------------- level

        /// <summary>Bring the view in line with <paramref name="doc"/>, rebuilding only what changed.</summary>
        public void Sync(LevelDoc doc)
        {
            if (doc.Width != _w || doc.Height != _h) Rebuild(doc);
            bool startChanged = doc.StartLetter != _shownStart;
            _shownStart = doc.StartLetter;
            for (int y = 0; y < _h; y++)
            for (int x = 0; x < _w; x++)
            {
                int i = y * _w + x;
                char g = doc.Get(x, y);
                int ch = (g == '-' || g == '|') && doc.Wires.TryGetValue(new Vector2Int(x, y), out int wc) ? wc : 0;
                if (g == _shown[i] && ch == _shownChannel[i] && !(startChanged && g == '*')) continue;
                char was = _shown[i];
                SetCell(doc, x, y);
                // Tiles join up with their neighbours of the same kind (water edges, door ends...): redraw those too.
                for (int k = 0; k < 4; k++)
                {
                    int nx = x + (k == 0 ? -1 : k == 1 ? 1 : 0), ny = y + (k == 2 ? -1 : k == 3 ? 1 : 0);
                    if (nx < 0 || ny < 0 || nx >= _w || ny >= _h) continue;
                    char n = doc.Get(nx, ny);
                    if (n != '.' && (n == g || n == was) && _shown[ny * _w + nx] == n) SetCell(doc, nx, ny);
                }
            }
            SyncNotes(doc);
        }

        private void Rebuild(LevelDoc doc)
        {
            foreach (GameObject c in _cells) if (c != null) Object.Destroy(c);
            for (int i = _frameRoot.childCount - 1; i >= 0; i--) Object.Destroy(_frameRoot.GetChild(i).gameObject);
            _w = doc.Width;
            _h = doc.Height;
            _cells = new GameObject[_w * _h];
            _shown = new char[_w * _h];
            _shownChannel = new int[_w * _h];
            for (int i = 0; i < _shown.Length; i++) _shown[i] = '\0';
            _shownStart = doc.StartLetter;

            for (int sy = 0; sy < doc.ScreensY; sy++)
            for (int sx = 0; sx < doc.ScreensX; sx++)
            {
                var c = new Vector2((sx + 0.5f) * doc.ScreenW, (sy + 0.5f) * doc.ScreenH);
                Glyphs.Quad(_frameRoot, "Backdrop", c, new Vector2(doc.ScreenW, doc.ScreenH),
                    Palette.WithAlpha(Palette.Grid, 0.18f), _mat, -10);
                TextMeshPro label = Glyphs.Text(_frameRoot, "Screen", $"{sx},{sy}",
                    new Vector2(sx * doc.ScreenW + 1.2f, (sy + 1) * doc.ScreenH + 0.6f), 0.7f,
                    Palette.WithAlpha(Palette.Accent, 0.6f), _font, 30);
                label.alignment = TextAlignmentOptions.Left;
                label.rectTransform.pivot = new Vector2(0f, 0.5f);
            }
            var grid = new GameObject("Grid").AddComponent<SpriteRenderer>();
            grid.transform.SetParent(_frameRoot, false);
            grid.sprite = GridSprite;
            if (_mat != null) grid.sharedMaterial = _mat;
            grid.drawMode = SpriteDrawMode.Tiled;
            grid.size = new Vector2(_w, _h);
            grid.transform.localPosition = new Vector3(_w * 0.5f, _h * 0.5f, 0f);
            grid.color = Palette.WithAlpha(Palette.Grid, 0.55f);
            grid.sortingOrder = 20;

            for (int sy = 0; sy < doc.ScreensY; sy++)
            for (int sx = 0; sx < doc.ScreensX; sx++)
            {
                float x0 = sx * doc.ScreenW, y0 = sy * doc.ScreenH;
                Outline(_frameRoot, new Rect(x0, y0, doc.ScreenW, doc.ScreenH), 0.08f,
                    Palette.WithAlpha(Palette.Accent, 0.35f), 21);
            }
        }

        private void SetCell(LevelDoc doc, int x, int y)
        {
            int i = y * _w + x;
            if (_cells[i] != null) Object.Destroy(_cells[i]);
            char g = doc.Get(x, y);
            _shown[i] = g;
            int ch = (g == '-' || g == '|') && doc.Wires.TryGetValue(new Vector2Int(x, y), out int wc) ? wc : 0;
            _shownChannel[i] = ch;
            _cells[i] = TileArt.ForGlyph(_cellsRoot, g, x, y, (nx, ny) => Legend.TileOf(doc.Get(nx, ny)), doc.StartLetter, _font, _mat, ch);
        }

        private void SyncNotes(LevelDoc doc)
        {
            bool same = _shownNotes.Count == doc.Notes.Count;
            for (int i = 0; same && i < doc.Notes.Count; i++)
                same = _shownNotes[i].X == doc.Notes[i].X && _shownNotes[i].Y == doc.Notes[i].Y && _shownNotes[i].Text == doc.Notes[i].Text;
            if (same) return;
            foreach (TextMeshPro t in _notes) if (t != null) Object.Destroy(t.transform.parent.gameObject);
            _notes.Clear();
            _shownNotes.Clear();
            foreach (DocNote n in doc.Notes)
            {
                var holder = Child(_notesRoot, "Note");
                var pos = new Vector2(n.X + 0.5f, n.Y + 0.5f);
                TextMeshPro t = Glyphs.Text(holder, "Text", n.Text, pos, 0.75f, Palette.WithAlpha(Palette.Text, 0.75f), _font, 25);
                t.characterSpacing = 2f;
                t.ForceMeshUpdate();
                Glyphs.Quad(holder, "Anchor", pos, new Vector2(0.25f, 0.25f), Palette.WithAlpha(Palette.Accent, 0.7f), _mat, 26);
                _notes.Add(t);
                _shownNotes.Add(n);
            }
        }

        /// <summary>Index of the note whose text is under <paramref name="world"/>, or -1.</summary>
        public int NoteAt(Vector2 world)
        {
            for (int i = _notes.Count - 1; i >= 0; i--)
            {
                if (_notes[i] == null) continue;
                Bounds b = _notes[i].bounds;
                Vector3 c = _notes[i].transform.position;
                var r = new Rect(c.x + b.min.x - 0.2f, c.y + b.min.y - 0.2f, b.size.x + 0.4f, Mathf.Max(0.8f, b.size.y + 0.4f));
                if (r.Contains(world)) return i;
            }
            return -1;
        }

        public Rect NoteRect(int i)
        {
            if (i < 0 || i >= _notes.Count || _notes[i] == null) return default;
            Bounds b = _notes[i].bounds;
            Vector3 c = _notes[i].transform.position;
            return new Rect(c.x + b.min.x - 0.2f, c.y + b.min.y - 0.2f, b.size.x + 0.4f, Mathf.Max(0.8f, b.size.y + 0.4f));
        }

        // ---------------------------------------------------------------- ghosts

        /// <summary>A see-through copy of <paramref name="region"/> with its bottom-left at <paramref name="at"/> (paste preview).</summary>
        public void SetGhost(Region region, Vector2Int at, char startLetter)
        {
            if (region == null)
            {
                if (_ghost != null) _ghost.gameObject.SetActive(false);
                return;
            }
            if (_ghost == null) _ghost = Child(_overlay, "Ghost");
            if (region != _ghostRegion)
            {
                _ghostRegion = region;
                for (int i = _ghost.childCount - 1; i >= 0; i--) Object.Destroy(_ghost.GetChild(i).gameObject);
                Glyphs.Quad(_ghost, "Area", new Vector2(region.Width * 0.5f, region.Height * 0.5f), new Vector2(region.Width, region.Height),
                    Palette.WithAlpha(Palette.Background, 0.55f), _mat, 30);
                for (int y = 0; y < region.Height; y++)
                for (int x = 0; x < region.Width; x++)
                {
                    char g = region[x, y];
                    TileArt.ForGlyph(_ghost, g, x, y, (nx, ny) => nx >= 0 && ny >= 0 && nx < region.Width && ny < region.Height
                        ? Legend.TileOf(region[nx, ny]) : TileType.Empty, startLetter, _font, _mat);
                }
                Fade(_ghost, 0.6f, 31);
            }
            _ghost.gameObject.SetActive(true);
            _ghost.localPosition = new Vector3(at.x, at.y, 0f);
        }

        /// <summary>The brush's glyph under the cursor, faint. Null glyph hides it.</summary>
        public void SetBrushGhost(char glyph, Vector2Int cell, char startLetter)
        {
            if (glyph == '\0')
            {
                if (_brushGhost != null) _brushGhost.gameObject.SetActive(false);
                return;
            }
            if (_brushGhost == null) _brushGhost = Child(_overlay, "Brush");
            if (glyph != _brushGhostGlyph || startLetter != _brushGhostStart)
            {
                _brushGhostGlyph = glyph;
                _brushGhostStart = startLetter;
                for (int i = _brushGhost.childCount - 1; i >= 0; i--) Object.Destroy(_brushGhost.GetChild(i).gameObject);
                TileArt.ForGlyph(_brushGhost, glyph, 0, 0, null, startLetter, _font, _mat);
                Fade(_brushGhost, 0.45f, 32);
            }
            _brushGhost.gameObject.SetActive(true);
            _brushGhost.localPosition = new Vector3(cell.x, cell.y, 0f);
        }

        /// <summary>Where a paused test run's player is (bottom centre), so you can see it while editing. Null form hides it.</summary>
        public void SetPlayerGhost(LetterForm form, Vector2 bottomCenter)
        {
            if (form == null)
            {
                if (_playerGhost != null) _playerGhost.gameObject.SetActive(false);
                return;
            }
            if (_playerGhost == null) _playerGhost = Child(_overlay, "Paused Player");
            if (form.Glyph != _playerGhostGlyph)
            {
                _playerGhostGlyph = form.Glyph;
                for (int i = _playerGhost.childCount - 1; i >= 0; i--) Object.Destroy(_playerGhost.GetChild(i).gameObject);
                TileArt.Letter(_playerGhost, form, _font, _mat, 0.7f, 33);
                TextMeshPro tag = Glyphs.Text(_playerGhost, "Tag", "paused run  (Tab)", new Vector2(0f, form.Height + 0.6f), 0.5f,
                    Palette.WithAlpha(Palette.Accent, 0.9f), _font, 35);
                tag.characterSpacing = 2f;
            }
            _playerGhost.gameObject.SetActive(true);
            _playerGhost.localPosition = bottomCenter;
        }

        private static void Fade(Transform t, float alpha, int order)
        {
            foreach (SpriteRenderer sr in t.GetComponentsInChildren<SpriteRenderer>(true))
            {
                Color c = sr.color;
                c.a *= alpha;
                sr.color = c;
                sr.sortingOrder = Mathf.Max(sr.sortingOrder, order);
            }
            foreach (TextMeshPro tm in t.GetComponentsInChildren<TextMeshPro>(true))
            {
                Color c = tm.color;
                c.a *= alpha;
                tm.color = c;
                tm.sortingOrder = order + 1;
            }
        }

        // ---------------------------------------------------------------- lines

        /// <summary>Line widths are in world units at the default zoom; call with the zoom factor so lines stay visible.</summary>
        public void SetLineScale(float scale)
        {
            if (Mathf.Approximately(scale, _lineScale)) return;
            _lineScale = scale;
            foreach (var kv in _lines) kv.Value.lr.widthMultiplier = kv.Value.width * scale;
        }

        public void Line(string key, IReadOnlyList<Vector2> points, Color color, float width = 0.06f, bool loop = false, int order = 40)
        {
            if (points == null || points.Count < 2) { HideLine(key); return; }
            LineRenderer lr = GetLine(key, width);
            lr.loop = loop;
            lr.positionCount = points.Count;
            for (int i = 0; i < points.Count; i++) lr.SetPosition(i, new Vector3(points[i].x, points[i].y, 0f));
            lr.startColor = lr.endColor = color;
            lr.sortingOrder = order;
            lr.gameObject.SetActive(true);
        }

        private readonly List<Vector2> _tmp = new List<Vector2>(4);

        public void Box(string key, Rect r, Color color, float width = 0.06f, int order = 41)
        {
            _tmp.Clear();
            _tmp.Add(new Vector2(r.xMin, r.yMin));
            _tmp.Add(new Vector2(r.xMax, r.yMin));
            _tmp.Add(new Vector2(r.xMax, r.yMax));
            _tmp.Add(new Vector2(r.xMin, r.yMax));
            Line(key, _tmp, color, width, true, order);
        }

        public void HideLine(string key)
        {
            if (_lines.TryGetValue(key, out var l) && l.lr != null) l.lr.gameObject.SetActive(false);
        }

        public void HideLines(string prefix)
        {
            foreach (var kv in _lines)
                if (kv.Key.StartsWith(prefix) && kv.Value.lr != null) kv.Value.lr.gameObject.SetActive(false);
        }

        private readonly Dictionary<string, TextMeshPro> _labels = new Dictionary<string, TextMeshPro>();

        /// <summary>A text label in the overlay (scene names, etc.); bottom-left anchored at <paramref name="pos"/>.</summary>
        public void Label(string key, string text, Vector2 pos, Color color, float height = 0.7f)
        {
            if (!_labels.TryGetValue(key, out TextMeshPro t) || t == null)
            {
                t = Glyphs.Text(_overlay, "Label " + key, text, pos, height, color, _font, 46);
                t.alignment = TextAlignmentOptions.BottomLeft;
                t.rectTransform.pivot = new Vector2(0f, 0f);
                t.rectTransform.sizeDelta = new Vector2(30f, height * 1.4f);
                _labels[key] = t;
            }
            if (t.text != text) t.text = text;
            t.transform.localPosition = pos;
            t.color = color;
            t.gameObject.SetActive(true);
        }

        public void HideLabels(string prefix)
        {
            foreach (var kv in _labels)
                if (kv.Key.StartsWith(prefix) && kv.Value != null) kv.Value.gameObject.SetActive(false);
        }

        private LineRenderer GetLine(string key, float width)
        {
            if (_lines.TryGetValue(key, out var l) && l.lr != null)
            {
                if (!Mathf.Approximately(l.width, width))
                {
                    _lines[key] = (l.lr, width);
                    l.lr.widthMultiplier = width * _lineScale;
                }
                return l.lr;
            }
            var go = new GameObject("Line " + key);
            go.transform.SetParent(_overlay, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.sharedMaterial = _mat;
            lr.widthMultiplier = width * _lineScale;
            lr.numCapVertices = 2;
            lr.numCornerVertices = 2;
            lr.alignment = LineAlignment.TransformZ;
            _lines[key] = (lr, width);
            return lr;
        }

        private void Outline(Transform parent, Rect r, float w, Color c, int order)
        {
            Glyphs.Quad(parent, "Edge", new Vector2(r.center.x, r.yMin), new Vector2(r.width + w, w), c, _mat, order);
            Glyphs.Quad(parent, "Edge", new Vector2(r.center.x, r.yMax), new Vector2(r.width + w, w), c, _mat, order);
            Glyphs.Quad(parent, "Edge", new Vector2(r.xMin, r.center.y), new Vector2(w, r.height + w), c, _mat, order);
            Glyphs.Quad(parent, "Edge", new Vector2(r.xMax, r.center.y), new Vector2(w, r.height + w), c, _mat, order);
        }

        /// <summary>One cell of grid: a thin line on the left and bottom edges, tiled across the level.</summary>
        private static Sprite GridSprite
        {
            get
            {
                if (_gridSprite != null) return _gridSprite;
                const int n = 32;
                var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Repeat, name = "Grid" };
                var px = new Color32[n * n];
                for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                    px[y * n + x] = x == 0 || y == 0 ? new Color32(255, 255, 255, 140) : new Color32(255, 255, 255, 0);
                tex.SetPixels32(px);
                tex.Apply();
                _gridSprite = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n, 0, SpriteMeshType.FullRect);
                _gridSprite.name = "Grid";
                return _gridSprite;
            }
        }
    }
}
