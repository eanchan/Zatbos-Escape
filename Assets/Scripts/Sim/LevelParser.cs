using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace LetterPlatformer.Sim
{
    public sealed class LevelFormatException : Exception
    {
        public LevelFormatException(string id, int line, string message)
            : base(line > 0 ? $"{id}:{line}: {message}" : $"{id}: {message}") { }
    }

    /// <summary>
    /// Text level format (see docs/PLAN.md):
    /// <code>
    /// title: mind the gap
    /// start: a
    /// note 4 2: SHIFT to grow     (column, row from the top-left of the grid)
    /// note 4 9 after 2: tip over   (only shown once you've collected 2 shifts)
    /// wire 1: 5 1, 12 3            (plate/door cells x y, from the bottom-left, on channel 1)
    /// scene hello: start          (cut-scenes: see SceneDef; steps are the indented lines under it)
    ///   say a: hello?
    /// ---
    /// ################################
    /// #*............................>#
    /// </code>
    /// Symbols are terrain, letters are swap stations, digits are hazards. Unknown glyphs are errors.
    /// </summary>
    public static class LevelParser
    {
        private static bool Int(string s, out int v) => int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out v);

        public const string Legend = ".#+_\"^~-|>*&!=";

        /// <param name="requireStartAndExit">false for work in progress (the level editor tests unfinished rooms): a missing
        /// start defaults to (1, 1) and a missing exit is fine.</param>
        public static LevelData Parse(string id, string text, bool requireWholeScreens = true, bool requireStartAndExit = true)
        {
            var level = new LevelData { Id = id, Title = id };
            string[] lines = text.Replace("\r", "").Split('\n');
            int i = 0;
            var notes = new List<(int col, int row, string text, int line, int after, RectInt at)>();
            var wires = new List<(int channel, int x, int y, int line)>();
            bool sawSeparator = false;
            SceneDef scene = null;
            for (; i < lines.Length; i++)
            {
                string raw = lines[i];
                string line = raw.Trim();
                if (line == "---") { sawSeparator = true; i++; break; }
                if (line.Length == 0 || line.StartsWith("//")) continue;
                if (scene != null && (raw[0] == ' ' || raw[0] == '\t'))
                {
                    // An indented line under "scene name: trigger" is one of its steps.
                    SceneStep? step = SceneDef.ParseStep(line, out string stepError);
                    if (stepError != null) throw new LevelFormatException(id, i + 1, $"scene {scene.Name}: {stepError}");
                    if (step != null) scene.Steps.Add(step.Value);
                    continue;
                }
                scene = null;
                int colon = line.IndexOf(':');
                if (colon < 0) throw new LevelFormatException(id, i + 1, $"expected 'key: value', got '{line}' (missing the '---' line before the grid?)");
                string key = line.Substring(0, colon).Trim();
                string value = line.Substring(colon + 1).Trim();
                if (key == "title") level.Title = value;
                else if (key == "music") level.Music = value;
                else if (key == "screen")
                {
                    // screen: 32x18: this level's screens are 32 by 18 tiles (the default is 16x9).
                    string[] wh = value.Split('x');
                    if (wh.Length != 2 || !int.TryParse(wh[0], out int sw) || !int.TryParse(wh[1], out int sh) || sw < 4 || sh < 3)
                        throw new LevelFormatException(id, i + 1, $"screen should look like '16x9', got '{value}'");
                    level.ScreenW = sw;
                    level.ScreenH = sh;
                }
                else if (key == "start")
                {
                    if (value.Length != 1 || !LetterForms.IsFamily(char.ToLowerInvariant(value[0])))
                        throw new LevelFormatException(id, i + 1, $"unknown start letter '{value}'");
                    level.StartLetter = value[0];
                }
                else if (key.StartsWith("note "))
                {
                    // note <col> <row> [after <shifts>] [at <col> <row> [<w> <h>]]: text
                    string[] parts = key.Substring(5).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                    int after = 0, k = 2;
                    var at = new RectInt();
                    bool ok = parts.Length >= 2;
                    if (ok && k < parts.Length && parts[k] == "after") { ok = k + 1 < parts.Length && Int(parts[k + 1], out after) && after >= 0; k += 2; }
                    if (ok && k < parts.Length && parts[k] == "at")
                    {
                        int rest = parts.Length - k - 1;
                        ok = (rest == 2 || rest == 4) && Int(parts[k + 1], out int ax) && Int(parts[k + 2], out int ar);
                        int aw = 1, ah = 1;
                        if (ok && rest == 4) ok = Int(parts[k + 3], out aw) && Int(parts[k + 4], out ah) && aw > 0 && ah > 0;
                        if (ok) { Int(parts[k + 1], out int x0); Int(parts[k + 2], out int r0); at = new RectInt(x0, r0, aw, ah); }
                        k = parts.Length;
                    }
                    ok &= k == parts.Length;
                    if (!ok || !Int(parts[0], out int c) || !Int(parts[1], out int r))
                        throw new LevelFormatException(id, i + 1,
                            "note needs 'note <col> <row>: text', optionally with 'after <shifts>' and/or 'at <col> <row> [<w> <h>]' before the colon");
                    notes.Add((c, r, value, i + 1, after, at));
                }
                else if (key.StartsWith("wire "))
                {
                    if (!Int(key.Substring(5).Trim(), out int ch) || ch < 1 || ch > 32)
                        throw new LevelFormatException(id, i + 1, "wire needs 'wire <1-32>: x y, x y, ...'");
                    foreach (string cell in value.Split(','))
                    {
                        string[] xy = cell.Trim().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                        if (xy.Length != 2 || !Int(xy[0], out int wx) || !Int(xy[1], out int wy))
                            throw new LevelFormatException(id, i + 1, $"wire {ch}: bad cell '{cell.Trim()}' (want 'x y')");
                        wires.Add((ch, wx, wy, i + 1));
                    }
                }
                else if (key.StartsWith("scene "))
                {
                    string name = key.Substring(6).Trim();
                    if (!SceneDef.IsValidName(name)) throw new LevelFormatException(id, i + 1, $"scene name '{name}' must be letters, digits, _ or -");
                    if (!SceneDef.TryParseTrigger(value, out SceneTrigger trigger, out RectInt area, out string triggerError))
                        throw new LevelFormatException(id, i + 1, triggerError);
                    foreach (SceneDef other in level.Scenes)
                        if (other.Name == name) throw new LevelFormatException(id, i + 1, $"two scenes called '{name}'");
                    scene = new SceneDef { Name = name, Trigger = trigger, Area = area };
                    level.Scenes.Add(scene);
                }
                else throw new LevelFormatException(id, i + 1, $"unknown header key '{key}'");
            }
            if (!sawSeparator) throw new LevelFormatException(id, 0, "missing '---' between header and grid");

            int firstGridLine = i;
            var rows = new List<string>();
            for (; i < lines.Length; i++)
            {
                string row = lines[i].TrimEnd();
                if (row.Length == 0) continue;
                rows.Add(row);
            }
            if (rows.Count == 0) throw new LevelFormatException(id, 0, "empty grid");
            int width = rows[0].Length;
            for (int r = 0; r < rows.Count; r++)
                if (rows[r].Length != width)
                    throw new LevelFormatException(id, firstGridLine + r + 1, $"row is {rows[r].Length} wide, expected {width}");
            int height = rows.Count;
            if (requireWholeScreens && (width % level.ScreenW != 0 || height % level.ScreenH != 0))
                throw new LevelFormatException(id, 0,
                    $"grid is {width}x{height}; must be whole screens of {level.ScreenW}x{level.ScreenH}");

            level.Width = width;
            level.Height = height;
            level.Tiles = new TileType[width * height];
            level.Glyphs = new char[width * height];
            int starts = 0, exits = 0;
            for (int r = 0; r < height; r++)
            {
                int y = height - 1 - r;
                for (int x = 0; x < width; x++)
                {
                    char g = rows[r][x];
                    TileType t;
                    switch (g)
                    {
                        case '.': t = TileType.Empty; break;
                        case '#': t = TileType.Solid; break;
                        case '+': t = TileType.Cracked; break;
                        case '_': t = TileType.Bridge; break;
                        case '"': t = TileType.Spring; break;
                        case '^': t = TileType.Updraft; break;
                        case '~': t = TileType.Water; break;
                        case '-': t = TileType.Plate; break;
                        case '|': t = TileType.Door; break;
                        case '>': t = TileType.Exit; exits++; break;
                        case '!': t = TileType.Pickup; break;
                        case '=': t = TileType.Overhang; break;
                        case '*': t = TileType.Empty; level.Start = new Vector2Int(x, y); starts++; break;
                        case '&': t = TileType.Empty; level.Crates.Add(new Vector2Int(x, y)); break;
                        default:
                            if (g >= '0' && g <= '9')
                            {
                                t = TileType.Empty;
                                level.Hazards.Add(new HazardSpawn { Digit = g, Cell = new Vector2Int(x, y) });
                            }
                            else if (g >= 'a' && g <= 'z' && LetterForms.IsFamily(g)) t = TileType.Station;
                            else throw new LevelFormatException(id, firstGridLine + r + 1, $"unknown glyph '{g}' at column {x}");
                            break;
                    }
                    level.Tiles[y * width + x] = t;
                    level.Glyphs[y * width + x] = g;
                }
            }
            if (requireStartAndExit)
            {
                if (starts != 1) throw new LevelFormatException(id, 0, $"need exactly one start '*', found {starts}");
                if (exits < 1) throw new LevelFormatException(id, 0, "need an exit '>'");
            }
            else if (starts == 0) level.Start = new Vector2Int(1, 1);

            foreach (var n in notes)
            {
                if (n.col < 0 || n.col >= width || n.row < 0 || n.row >= height)
                    throw new LevelFormatException(id, n.line, $"note at {n.col},{n.row} is outside the grid");
                var note = new LevelNote { Position = new Vector2(n.col + 0.5f, height - n.row - 0.5f), Text = n.text, AfterShifts = n.after };
                if (n.at.width > 0)
                {
                    // "at" uses the note's coordinates (column, row from the top), the area spreading right and down.
                    if (n.at.x < 0 || n.at.y < 0 || n.at.xMax > width || n.at.yMax > height)
                        throw new LevelFormatException(id, n.line, $"note's 'at' area {n.at.x},{n.at.y} {n.at.width}x{n.at.height} is outside the grid");
                    note.Reach = new Rect(n.at.x, height - n.at.yMax, n.at.width, n.at.height);
                }
                level.Notes.Add(note);
            }
            foreach (var wr in wires)
            {
                TileType wt = level.Get(wr.x, wr.y);
                if (!level.InBounds(wr.x, wr.y) || (wt != TileType.Plate && wt != TileType.Door))
                    throw new LevelFormatException(id, wr.line, $"wire {wr.channel}: {wr.x} {wr.y} isn't a plate or a door");
                level.Wires[new Vector2Int(wr.x, wr.y)] = wr.channel;
            }
            return level;
        }
    }
}
