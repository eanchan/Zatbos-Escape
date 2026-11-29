using System;
using System.Collections.Generic;
using UnityEngine;

namespace LetterPlatformer.Sim
{
    public enum TileType : byte
    {
        Empty,
        Solid,    // #
        Cracked,  // +  breaks under heavy letters
        Bridge,   // _  one-way: solid from above only
        Spring,   // "  launches light letters
        Updraft,  // ^  lifts light letters
        Water,    // ~  light letters float, heavy sink
        Plate,    // -  pressed by heavy letters / crates
        Door,     // |  solid until every plate is pressed
        Exit,     // >
        Station,  // a-z: become that letter (case kept)
        Pickup,   // !  a shift: collect it to grow (standard rules)
        Overhang, // =  solid in its top half only: a half-tile gap underneath that only a wound-up z fits
    }

    public enum HazardKind { Static, Patrol, Vertical, Roller, Charger }

    public struct HazardSpawn
    {
        public char Digit;
        public Vector2Int Cell;
        public HazardKind Kind => Digit switch
        {
            '7' => HazardKind.Patrol,
            '8' => HazardKind.Vertical,
            '0' => HazardKind.Roller,
            '9' => HazardKind.Charger,
            _ => HazardKind.Static,
        };
    }

    public struct LevelNote
    {
        /// <summary>World position (tile units) of the note's centre.</summary>
        public Vector2 Position;
        public string Text;
        /// <summary>Only shown once you've collected this many shifts (0: always).</summary>
        public int AfterShifts;
        /// <summary>Only shown once the player has touched this area (tile units, y up); empty: no area needed.</summary>
        public Rect Reach;

        public bool HasReach => Reach.width > 0f && Reach.height > 0f;
    }

    /// <summary>
    /// A parsed level: a grid of tiles (cell (0,0) is bottom-left, one unit per tile) plus spawns. Immutable after
    /// parsing; <see cref="World"/> copies what it changes. Width/height are whole screens (see <see cref="ScreenWidth"/>).
    /// </summary>
    public sealed class LevelData
    {
        /// <summary>The default screen size, in tiles. A level can set its own (header <c>screen: 32x18</c>).</summary>
        public const int ScreenWidth = 16;
        public const int ScreenHeight = 9;
        /// <summary>The first levels' big screens (twice the default each way): everything shows at half the size.</summary>
        public const int BigScreenWidth = 32, BigScreenHeight = 18;

        /// <summary>This level's screen size in tiles: the camera fits one screen, so smaller screens show everything bigger.</summary>
        public int ScreenW = ScreenWidth, ScreenH = ScreenHeight;

        public string Id = "";
        public string Title = "";
        /// <summary>Background track (a name in Resources/Music, from the <c>music:</c> header); empty = the default.</summary>
        public string Music = "";
        public char StartLetter = 'a';
        public int Width, Height;
        public TileType[] Tiles = Array.Empty<TileType>();
        /// <summary>Original glyph per cell (station letters, etc.).</summary>
        public char[] Glyphs = Array.Empty<char>();
        public Vector2Int Start;
        public readonly List<Vector2Int> Crates = new List<Vector2Int>();
        public readonly List<HazardSpawn> Hazards = new List<HazardSpawn>();
        public readonly List<LevelNote> Notes = new List<LevelNote>();
        /// <summary>Plate/door wiring: cell → channel (1+). Doors open while every plate on their channel is pressed.
        /// Unlisted plates and doors are channel 0 (all unwired plates open all unwired doors).</summary>
        public readonly Dictionary<Vector2Int, int> Wires = new Dictionary<Vector2Int, int>();
        public int ChannelOf(int x, int y) => Wires.TryGetValue(new Vector2Int(x, y), out int c) ? c : 0;
        /// <summary>Cut-scenes, in file order (see <see cref="SceneDef"/>).</summary>
        public readonly List<SceneDef> Scenes = new List<SceneDef>();

        public int ScreensX => Mathf.Max(1, Mathf.CeilToInt(Width / (float)ScreenW));
        public int ScreensY => Mathf.Max(1, Mathf.CeilToInt(Height / (float)ScreenH));

        public bool InBounds(int x, int y) => x >= 0 && y >= 0 && x < Width && y < Height;
        public TileType Get(int x, int y) => InBounds(x, y) ? Tiles[y * Width + x] : TileType.Empty;
        public char GlyphAt(int x, int y) => InBounds(x, y) ? Glyphs[y * Width + x] : '.';

        /// <summary>Centre of screen (sx, sy) in world units.</summary>
        public Vector2 ScreenCenter(int sx, int sy) =>
            new Vector2((sx + 0.5f) * ScreenW, (sy + 0.5f) * ScreenH);

        public Vector2Int ScreenOf(Vector2 p) => new Vector2Int(
            Mathf.Clamp(Mathf.FloorToInt(p.x / ScreenW), 0, ScreensX - 1),
            Mathf.Clamp(Mathf.FloorToInt(p.y / ScreenH), 0, ScreensY - 1));
    }
}
