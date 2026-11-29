using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using LetterPlatformer.Sim;
using UnityEngine;

namespace LetterPlatformer.Authoring
{
    /// <summary>A note in the level, anchored to a cell (x, y with y = 0 the bottom row, like the sim).</summary>
    public struct DocNote
    {
        public int X, Y;
        public string Text;
        /// <summary>Only shown once the player has collected this many shifts (0: always).</summary>
        public int AfterShifts;
        /// <summary>Only shown once the player has touched this area of cells (y up); width 0: no area needed.</summary>
        public RectInt Reach;

        public bool HasReach => Reach.width > 0 && Reach.height > 0;

        /// <summary>The same note moved by <paramref name="d"/> cells (its reach area moves with it).</summary>
        public DocNote Moved(Vector2Int d)
        {
            DocNote m = this;
            m.X += d.x;
            m.Y += d.y;
            if (HasReach) m.Reach.position += d;
            return m;
        }
    }

    /// <summary>
    /// An editable level: the same glyph grid as the text file, plus title, start letter, notes and cut-scenes. Converts to and from
    /// the file format losslessly (<see cref="FromText"/> / <see cref="ToText"/>) and to a <see cref="LevelData"/> for
    /// playing (through <see cref="LevelParser"/>, so the editor never disagrees with the game).
    /// Cell (0, 0) is the bottom-left, as in the sim; sizes are whole screens.
    /// </summary>
    public sealed class LevelDoc
    {
        public string Id = "untitled";
        public string Title = "untitled";
        /// <summary>Background track name (<c>music:</c>); empty = the default.</summary>
        public string Music = "";
        public char StartLetter = 'a';
        public int Width { get; private set; }
        public int Height { get; private set; }
        public readonly List<DocNote> Notes = new List<DocNote>();
        /// <summary>Plate/door wiring: cell (y up) → channel 1+. Unlisted plates and doors are channel 0.</summary>
        public readonly Dictionary<Vector2Int, int> Wires = new Dictionary<Vector2Int, int>();
        /// <summary>Cut-scenes (coordinates in cells, y up, like the sim).</summary>
        public readonly List<SceneDef> Scenes = new List<SceneDef>();
        /// <summary>Header lines we don't understand (comments): kept so a round-trip doesn't lose them.</summary>
        public readonly List<string> ExtraHeader = new List<string>();

        private char[] _cells = Array.Empty<char>();

        /// <summary>Screen size in tiles (header <c>screen: WxH</c>, written only when it isn't the default).</summary>
        public int ScreenW { get; private set; } = LevelData.ScreenWidth;
        public int ScreenH { get; private set; } = LevelData.ScreenHeight;

        public int ScreensX => Width / ScreenW;
        public int ScreensY => Height / ScreenH;

        public LevelDoc(int screensX = 1, int screensY = 1, int screenW = LevelData.ScreenWidth, int screenH = LevelData.ScreenHeight)
        {
            ScreenW = screenW;
            ScreenH = screenH;
            Width = Mathf.Max(1, screensX) * ScreenW;
            Height = Mathf.Max(1, screensY) * ScreenH;
            _cells = new char[Width * Height];
            for (int i = 0; i < _cells.Length; i++) _cells[i] = '.';
        }

        /// <summary>A fresh room: walls all round, a start bottom-left and an exit bottom-right.</summary>
        public static LevelDoc NewRoom(string id, int screensX = 1, int screensY = 1,
            int screenW = LevelData.ScreenWidth, int screenH = LevelData.ScreenHeight)
        {
            var d = new LevelDoc(screensX, screensY, screenW, screenH) { Id = id, Title = id };
            d.Border('#');
            d.Set(2, 1, '*');
            d.Set(d.Width - 3, 1, '>');
            return d;
        }

        public bool InBounds(int x, int y) => x >= 0 && y >= 0 && x < Width && y < Height;
        public char Get(int x, int y) => InBounds(x, y) ? _cells[y * Width + x] : '#';
        public char Get(Vector2Int c) => Get(c.x, c.y);

        /// <summary>Set one cell. Placing a start removes the old one (a level has exactly one). Returns true if it changed.</summary>
        public bool Set(int x, int y, char g)
        {
            if (!InBounds(x, y) || _cells[y * Width + x] == g) return false;
            if (g == '*')
                for (int i = 0; i < _cells.Length; i++)
                    if (_cells[i] == '*') _cells[i] = '.';
            _cells[y * Width + x] = g;
            return true;
        }

        public Vector2Int? FindStart()
        {
            for (int i = 0; i < _cells.Length; i++)
                if (_cells[i] == '*') return new Vector2Int(i % Width, i / Width);
            return null;
        }

        public int Count(char g)
        {
            int n = 0;
            foreach (char c in _cells) if (c == g) n++;
            return n;
        }

        public void Border(char g)
        {
            for (int x = 0; x < Width; x++) { Set(x, 0, g); Set(x, Height - 1, g); }
            for (int y = 0; y < Height; y++) { Set(0, y, g); Set(Width - 1, y, g); }
        }

        public void FillRect(RectInt r, char g, bool hollow = false)
        {
            for (int y = r.yMin; y < r.yMax; y++)
            for (int x = r.xMin; x < r.xMax; x++)
                if (!hollow || x == r.xMin || y == r.yMin || x == r.xMax - 1 || y == r.yMax - 1)
                    Set(x, y, g);
        }

        /// <summary>Flood-fill the 4-connected area of the same glyph starting at (x, y). Returns cells changed.</summary>
        public int FloodFill(int x, int y, char g, int limit = 4096)
        {
            if (!InBounds(x, y)) return 0;
            char from = Get(x, y);
            if (from == g || g == '*') return 0;
            var stack = new Stack<Vector2Int>();
            stack.Push(new Vector2Int(x, y));
            int n = 0;
            while (stack.Count > 0 && n < limit)
            {
                Vector2Int c = stack.Pop();
                if (!InBounds(c.x, c.y) || Get(c.x, c.y) != from) continue;
                _cells[c.y * Width + c.x] = g;
                n++;
                stack.Push(c + Vector2Int.right);
                stack.Push(c + Vector2Int.left);
                stack.Push(c + Vector2Int.up);
                stack.Push(c + Vector2Int.down);
            }
            return n;
        }

        /// <summary>Replace every <paramref name="from"/> inside <paramref name="area"/> with <paramref name="to"/>. Returns cells changed.</summary>
        public int Replace(char from, char to, RectInt area)
        {
            if (from == to || to == '*') return 0;
            area = Clip(area);
            int n = 0;
            for (int y = area.yMin; y < area.yMax; y++)
            for (int x = area.xMin; x < area.xMax; x++)
                if (_cells[y * Width + x] == from) { _cells[y * Width + x] = to; n++; }
            return n;
        }

        // ---------------------------------------------------------------- regions (copy / paste / flip)

        public Region Copy(RectInt r)
        {
            r = Clip(r);
            var reg = new Region(r.width, r.height);
            for (int y = 0; y < r.height; y++)
            for (int x = 0; x < r.width; x++)
                reg[x, y] = Get(r.xMin + x, r.yMin + y);
            foreach (DocNote n in Notes)
                if (r.Contains(new Vector2Int(n.X, n.Y)))
                    reg.Notes.Add(n.Moved(-r.min));
            return reg;
        }

        /// <summary>Stamp a region with its bottom-left at <paramref name="at"/>. Empty cells overwrite unless
        /// <paramref name="transparent"/>. A start in the region moves the level's start.</summary>
        public void Paste(Region reg, Vector2Int at, bool transparent = false)
        {
            for (int y = 0; y < reg.Height; y++)
            for (int x = 0; x < reg.Width; x++)
            {
                char g = reg[x, y];
                if (transparent && g == '.') continue;
                Set(at.x + x, at.y + y, g);
            }
            foreach (DocNote n in reg.Notes)
                if (InBounds(at.x + n.X, at.y + n.Y))
                    Notes.Add(n.Moved(at));
        }

        public RectInt Clip(RectInt r)
        {
            int x0 = Mathf.Clamp(r.xMin, 0, Width), y0 = Mathf.Clamp(r.yMin, 0, Height);
            int x1 = Mathf.Clamp(r.xMax, 0, Width), y1 = Mathf.Clamp(r.yMax, 0, Height);
            return new RectInt(x0, y0, Mathf.Max(0, x1 - x0), Mathf.Max(0, y1 - y0));
        }

        public void RemoveNotesIn(RectInt r) => Notes.RemoveAll(n => r.Contains(new Vector2Int(n.X, n.Y)));

        // ---------------------------------------------------------------- resizing (whole screens)

        /// <summary>
        /// Grow (positive) or shrink (negative) by whole screens on each side. New space is empty with the outer border
        /// walled where it used to be open. Returns how far existing content moved (to carry a running test over).
        /// </summary>
        public Vector2Int Resize(int left, int right, int down, int up)
        {
            int nsx = ScreensX + left + right, nsy = ScreensY + down + up;
            if (nsx < 1 || nsy < 1) return Vector2Int.zero;
            int nw = nsx * ScreenW, nh = nsy * ScreenH;
            var offset = new Vector2Int(left * ScreenW, down * ScreenH);
            var cells = new char[nw * nh];
            for (int i = 0; i < cells.Length; i++) cells[i] = '.';
            for (int y = 0; y < Height; y++)
            for (int x = 0; x < Width; x++)
            {
                int nx = x + offset.x, ny = y + offset.y;
                if (nx >= 0 && ny >= 0 && nx < nw && ny < nh) cells[ny * nw + nx] = _cells[y * Width + x];
            }
            int ow = Width, oh = Height;
            _cells = cells;
            Width = nw;
            Height = nh;
            // Wall in the new outer edges (only the new screens' parts, so existing openings stay as they were).
            for (int x = 0; x < nw; x++)
            {
                bool newColumn = x < offset.x || x >= offset.x + ow;
                if (newColumn || down != 0) SetRaw(x, 0, '#');
                if (newColumn || up != 0) SetRaw(x, nh - 1, '#');
            }
            for (int y = 0; y < nh; y++)
            {
                bool newRow = y < offset.y || y >= offset.y + oh;
                if (newRow || left != 0) SetRaw(0, y, '#');
                if (newRow || right != 0) SetRaw(nw - 1, y, '#');
            }
            foreach (SceneDef sc in Scenes) sc.Offset(offset);
            var moved = new Dictionary<Vector2Int, int>();
            foreach (var kv in Wires)
            {
                Vector2Int c = kv.Key + offset;
                if (InBounds(c.x, c.y)) moved[c] = kv.Value;
            }
            Wires.Clear();
            foreach (var kv in moved) Wires[kv.Key] = kv.Value;
            for (int i = Notes.Count - 1; i >= 0; i--)
            {
                DocNote n = Notes[i].Moved(offset);
                if (InBounds(n.X, n.Y)) Notes[i] = n;
                else Notes.RemoveAt(i);
            }
            return offset;
        }

        private void SetRaw(int x, int y, char g)
        {
            if (InBounds(x, y) && _cells[y * Width + x] == '.') _cells[y * Width + x] = g;
        }

        // ---------------------------------------------------------------- problems

        /// <summary>Things that stop the level being shippable (the editor still lets you test with them).</summary>
        public List<string> Problems()
        {
            var p = new List<string>();
            int starts = Count('*'), exits = Count('>');
            if (starts == 0) p.Add("no start  *");
            if (starts > 1) p.Add($"{starts} starts (need one)");
            if (exits == 0) p.Add("no exit  >");
            var plateCh = new HashSet<int>();
            var doorCh = new HashSet<int>();
            for (int i = 0; i < _cells.Length; i++)
            {
                if (_cells[i] != '-' && _cells[i] != '|') continue;
                int ch = Wires.TryGetValue(new Vector2Int(i % Width, i / Width), out int c) ? c : 0;
                (_cells[i] == '-' ? plateCh : doorCh).Add(ch);
            }
            foreach (int ch in doorCh)
                if (!plateCh.Contains(ch)) p.Add(ch == 0 ? "doors but no plates: they never open" : $"wire {ch}: a door with no plate on it never opens");
            foreach (int ch in plateCh)
                if (!doorCh.Contains(ch)) p.Add(ch == 0 ? "plates but no doors" : $"wire {ch}: plates with no door");
            foreach (char c in _cells)
                if (!Legend.IsKnown(c)) { p.Add($"unknown glyph '{c}'"); break; }
            var bounds = new RectInt(0, 0, Width, Height);
            foreach (SceneDef sc in Scenes)
            {
                if (sc.Trigger == SceneTrigger.Enter && !bounds.Overlaps(sc.Area)) p.Add($"scene {sc.Name}: its area is outside the level");
                if (sc.Steps.Count == 0) p.Add($"scene {sc.Name} has no steps");
                if (sc.Trigger == SceneTrigger.Exit && sc.MovesPlayer) p.Add($"scene {sc.Name}: walk/jump do nothing after the exit");
            }
            return p;
        }

        /// <summary>
        /// Switch to <paramref name="w"/>×<paramref name="h"/> screens. The grid keeps its content at the bottom-left;
        /// it grows (empty, walled round the new edge) to whole screens if it doesn't divide evenly. Returns false if
        /// nothing changed.
        /// </summary>
        public bool SetScreenSize(int w, int h)
        {
            if (w == ScreenW && h == ScreenH) return false;
            int nw = Mathf.Max(1, Mathf.CeilToInt(Width / (float)w)) * w, nh = Mathf.Max(1, Mathf.CeilToInt(Height / (float)h)) * h;
            if (nw != Width || nh != Height)
            {
                var cells = new char[nw * nh];
                for (int i = 0; i < cells.Length; i++) cells[i] = '.';
                for (int y = 0; y < Height; y++)
                for (int x = 0; x < Width; x++)
                    cells[y * nw + x] = _cells[y * Width + x];
                int ow = Width, oh = Height;
                _cells = cells;
                Width = nw;
                Height = nh;
                // Wall the new outer edges.
                if (nw > ow) for (int y = 0; y < nh; y++) SetRaw(nw - 1, y, '#');
                if (nh > oh) for (int x = 0; x < nw; x++) SetRaw(x, nh - 1, '#');
                if (nw > ow) for (int x = ow; x < nw; x++) { SetRaw(x, 0, '#'); SetRaw(x, nh - 1, '#'); }
                if (nh > oh) for (int y = oh; y < nh; y++) { SetRaw(0, y, '#'); SetRaw(nw - 1, y, '#'); }
            }
            ScreenW = w;
            ScreenH = h;
            return true;
        }

        // ---------------------------------------------------------------- conversion

        public LevelDoc Clone()
        {
            var d = new LevelDoc(1, 1, ScreenW, ScreenH) { Id = Id, Title = Title, Music = Music, StartLetter = StartLetter, Width = Width, Height = Height };
            d._cells = (char[])_cells.Clone();
            d.Notes.AddRange(Notes);
            foreach (var kv in Wires) d.Wires[kv.Key] = kv.Value;
            foreach (SceneDef sc in Scenes) d.Scenes.Add(sc.Clone());
            d.ExtraHeader.AddRange(ExtraHeader);
            return d;
        }

        public bool ContentEquals(LevelDoc o)
        {
            if (o == null || o.Width != Width || o.Height != Height || o.Title != Title || o.Music != Music || o.StartLetter != StartLetter) return false;
            if (o.ScreenW != ScreenW || o.ScreenH != ScreenH) return false;
            if (o.Wires.Count != Wires.Count) return false;
            foreach (var kv in Wires) if (!o.Wires.TryGetValue(kv.Key, out int c) || c != kv.Value) return false;
            if (o.Notes.Count != Notes.Count) return false;
            for (int i = 0; i < Notes.Count; i++)
                if (o.Notes[i].X != Notes[i].X || o.Notes[i].Y != Notes[i].Y || o.Notes[i].Text != Notes[i].Text
                    || o.Notes[i].AfterShifts != Notes[i].AfterShifts || !o.Notes[i].Reach.Equals(Notes[i].Reach)) return false;
            if (o.Scenes.Count != Scenes.Count) return false;
            for (int i = 0; i < Scenes.Count; i++) if (!Scenes[i].SameAs(o.Scenes[i])) return false;
            for (int i = 0; i < _cells.Length; i++) if (_cells[i] != o._cells[i]) return false;
            return true;
        }

        /// <summary>For the sim. <paramref name="strict"/> applies the shipping rules (one start, an exit).</summary>
        public LevelData ToLevelData(bool strict = false) =>
            LevelParser.Parse(Id, ToText(), requireWholeScreens: true, requireStartAndExit: strict);

        public string ToText()
        {
            var sb = new StringBuilder();
            sb.Append("title: ").Append(Title).Append('\n');
            sb.Append("start: ").Append(StartLetter).Append('\n');
            if (!string.IsNullOrWhiteSpace(Music)) sb.Append("music: ").Append(Music.Trim()).Append('\n');
            if (ScreenW != LevelData.ScreenWidth || ScreenH != LevelData.ScreenHeight)
                sb.Append("screen: ").Append(ScreenW.ToString(CultureInfo.InvariantCulture)).Append('x')
                    .Append(ScreenH.ToString(CultureInfo.InvariantCulture)).Append('\n');
            foreach (DocNote n in Notes)
            {
                sb.Append("note ").Append(n.X.ToString(CultureInfo.InvariantCulture)).Append(' ')
                    .Append((Height - 1 - n.Y).ToString(CultureInfo.InvariantCulture));
                if (n.AfterShifts > 0) sb.Append(" after ").Append(n.AfterShifts.ToString(CultureInfo.InvariantCulture));
                if (n.HasReach)
                {
                    // "at col row [w h]": the area's top-left cell (rows from the top, like the note), spreading right and down.
                    sb.Append(" at ").Append(n.Reach.xMin.ToString(CultureInfo.InvariantCulture)).Append(' ')
                        .Append((Height - n.Reach.yMax).ToString(CultureInfo.InvariantCulture));
                    if (n.Reach.width != 1 || n.Reach.height != 1)
                        sb.Append(' ').Append(n.Reach.width.ToString(CultureInfo.InvariantCulture)).Append(' ')
                            .Append(n.Reach.height.ToString(CultureInfo.InvariantCulture));
                }
                sb.Append(": ").Append(n.Text.Trim()).Append('\n'); // the parser trims values, so keep files canonical
            }
            var channels = new SortedDictionary<int, List<Vector2Int>>();
            foreach (var kv in Wires)
            {
                char g = Get(kv.Key.x, kv.Key.y);
                if (g != '-' && g != '|') continue; // the plate/door was painted over
                if (!channels.TryGetValue(kv.Value, out var cells)) channels[kv.Value] = cells = new List<Vector2Int>();
                cells.Add(kv.Key);
            }
            foreach (var ch in channels)
            {
                ch.Value.Sort((a, b) => a.y != b.y ? a.y.CompareTo(b.y) : a.x.CompareTo(b.x));
                sb.Append("wire ").Append(ch.Key.ToString(CultureInfo.InvariantCulture)).Append(": ");
                for (int i = 0; i < ch.Value.Count; i++)
                {
                    if (i > 0) sb.Append(", ");
                    sb.Append(ch.Value[i].x.ToString(CultureInfo.InvariantCulture)).Append(' ').Append(ch.Value[i].y.ToString(CultureInfo.InvariantCulture));
                }
                sb.Append('\n');
            }
            foreach (SceneDef sc in Scenes)
            {
                sb.Append("scene ").Append(sc.Name).Append(": ").Append(sc.TriggerText()).Append('\n');
                foreach (SceneStep st in sc.Steps) sb.Append("  ").Append(st.ToString()).Append('\n');
            }
            foreach (string h in ExtraHeader) sb.Append(h).Append('\n');
            sb.Append("---\n");
            for (int y = Height - 1; y >= 0; y--)
            {
                sb.Append(_cells, y * Width, Width);
                sb.Append('\n');
            }
            return sb.ToString();
        }

        /// <summary>Read a level file. Lenient about content (unfinished levels open fine); strict about shape.</summary>
        public static LevelDoc FromText(string id, string text)
        {
            // Let the real parser check the shape and notes (throws LevelFormatException with a line number).
            LevelData parsed = LevelParser.Parse(id, text, requireWholeScreens: true, requireStartAndExit: false);
            var d = new LevelDoc(parsed.ScreensX, parsed.ScreensY, parsed.ScreenW, parsed.ScreenH) { Id = id, Title = parsed.Title, Music = parsed.Music, StartLetter = parsed.StartLetter };
            foreach (var kv in parsed.Wires) d.Wires[kv.Key] = kv.Value;
            for (int y = 0; y < parsed.Height; y++)
            for (int x = 0; x < parsed.Width; x++)
                d._cells[y * d.Width + x] = parsed.GlyphAt(x, y);
            foreach (LevelNote n in parsed.Notes)
                d.Notes.Add(new DocNote
                {
                    X = Mathf.FloorToInt(n.Position.x), Y = Mathf.FloorToInt(n.Position.y), Text = n.Text, AfterShifts = n.AfterShifts,
                    Reach = n.HasReach ? new RectInt(Mathf.RoundToInt(n.Reach.x), Mathf.RoundToInt(n.Reach.y), Mathf.RoundToInt(n.Reach.width), Mathf.RoundToInt(n.Reach.height)) : default,
                });
            foreach (SceneDef sc in parsed.Scenes) d.Scenes.Add(sc.Clone());
            foreach (string raw in text.Replace("\r", "").Split('\n'))
            {
                string line = raw.Trim();
                if (line == "---") break;
                if (line.StartsWith("//") && raw.Length > 0 && raw[0] == '/') d.ExtraHeader.Add(line);
            }
            return d;
        }
    }

    /// <summary>A rectangle of glyphs (and notes) lifted out of a level: the clipboard.</summary>
    public sealed class Region
    {
        public readonly int Width, Height;
        public readonly List<DocNote> Notes = new List<DocNote>();
        private readonly char[] _cells;

        public Region(int w, int h)
        {
            Width = w;
            Height = h;
            _cells = new char[w * h];
            for (int i = 0; i < _cells.Length; i++) _cells[i] = '.';
        }

        public char this[int x, int y]
        {
            get => _cells[y * Width + x];
            set => _cells[y * Width + x] = value;
        }

        public Region FlipX()
        {
            var r = new Region(Width, Height);
            for (int y = 0; y < Height; y++)
            for (int x = 0; x < Width; x++)
                r[Width - 1 - x, y] = this[x, y];
            foreach (DocNote n in Notes)
            {
                DocNote m = n;
                m.X = Width - 1 - n.X;
                if (n.HasReach) m.Reach.x = Width - n.Reach.xMax;
                r.Notes.Add(m);
            }
            return r;
        }

        public Region FlipY()
        {
            var r = new Region(Width, Height);
            for (int y = 0; y < Height; y++)
            for (int x = 0; x < Width; x++)
                r[x, Height - 1 - y] = this[x, y];
            foreach (DocNote n in Notes)
            {
                DocNote m = n;
                m.Y = Height - 1 - n.Y;
                if (n.HasReach) m.Reach.y = Height - n.Reach.yMax;
                r.Notes.Add(m);
            }
            return r;
        }

        /// <summary>The region as text rows (top first), like the level file. For the system clipboard.</summary>
        public string ToText()
        {
            var sb = new StringBuilder();
            for (int y = Height - 1; y >= 0; y--)
            {
                sb.Append(_cells, y * Width, Width);
                if (y > 0) sb.Append('\n');
            }
            return sb.ToString();
        }

        /// <summary>Parse text rows (from the system clipboard, e.g. copied out of a level file). Null if it isn't a grid
        /// of known glyphs.</summary>
        public static Region FromText(string text)
        {
            if (string.IsNullOrEmpty(text)) return null;
            var rows = new List<string>();
            foreach (string raw in text.Replace("\r", "").Split('\n'))
            {
                string row = raw.TrimEnd();
                if (row.Length > 0) rows.Add(row);
            }
            if (rows.Count == 0 || rows.Count > 512) return null;
            int w = 0;
            foreach (string r in rows) w = Mathf.Max(w, r.Length);
            if (w > 512) return null;
            var reg = new Region(w, rows.Count);
            for (int i = 0; i < rows.Count; i++)
            for (int x = 0; x < rows[i].Length; x++)
            {
                char g = rows[i][x];
                if (!Legend.IsKnown(g)) return null;
                reg[x, rows.Count - 1 - i] = g;
            }
            return reg;
        }
    }
}
