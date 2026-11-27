using System.Collections.Generic;

namespace LetterPlatformer.Sim
{
    /// <summary>
    /// Every glyph a level file may contain, with a name and a one-line rule. The level editor's palette is built from
    /// this, so a new tile/station/hazard shows up there once it's added here (and handled in <see cref="LevelParser"/>).
    /// </summary>
    public static class Legend
    {
        public enum Category { Terrain, Thing, Station, Hazard }

        public readonly struct Entry
        {
            public readonly char Glyph;
            public readonly string Name;
            public readonly string Help;
            public readonly Category Category;

            public Entry(char glyph, string name, string help, Category category)
            {
                Glyph = glyph; Name = name; Help = help; Category = category;
            }
        }

        private static readonly List<Entry> All = new List<Entry>();
        private static readonly Dictionary<char, Entry> ByGlyph = new Dictionary<char, Entry>();

        static Legend()
        {
            Add('.', "empty", "nothing", Category.Terrain);
            Add('#', "solid", "wall / floor", Category.Terrain);
            Add('+', "cracked", "breaks when a shot hits it, a heavy letter lands on it or grows into it, or a rolling O hits it", Category.Terrain);
            Add('=', "low ceiling", "solid except a thin gap at the bottom: only a wound-up z fits under it", Category.Terrain);
            Add('_', "bridge", "one-way: stand on it from above, hold down to drop", Category.Terrain);
            Add('"', "spring", "launches light letters ~6.5 tiles up", Category.Terrain);
            Add('^', "updraft", "lifts light letters", Category.Terrain);
            Add('~', "water", "light letters float and swim-jump, heavy letters sink slowly", Category.Terrain);
            Add('-', "plate", "pressed by a heavy letter, a crate or a number", Category.Terrain);
            Add('|', "door", "open while every plate is pressed", Category.Terrain);
            Add('>', "exit", "finish the level", Category.Terrain);
            Add('*', "start", "where the player starts (one per level)", Category.Thing);
            Add('!', "shift", "collect it: a, b, t or o grows into A, B, T or O right on this spot (mid-air it drops straight down); z winds up into a spring", Category.Thing);
            Add('&', "crate", "falls, floats, heavy letters push it, growing lifts it; squashes a number it lands on or is shoved into", Category.Thing);
            foreach (char f in LetterForms.Families)
                Add(f, $"{f} station", $"become {f} (keeps your case: {char.ToUpperInvariant(f)} becomes {char.ToUpperInvariant(f)})", Category.Station);
            Add('1', "spike", "a number that stays put (any of 1-6)", Category.Hazard);
            for (char d = '2'; d <= '6'; d++) Add(d, "spike " + d, "static hazard", Category.Hazard);
            Add('9', "charger", "waits; when it sees you on its level, it runs at you", Category.Hazard);
            Add('7', "patroller", "walks, turns at walls and ledges; steps onto floating crates", Category.Hazard);
            Add('8', "lift hazard", "moves up and down between walls", Category.Hazard);
            Add('0', "roller", "rolls, turns at walls, falls off ledges", Category.Hazard);
        }

        private static void Add(char g, string name, string help, Category c)
        {
            var e = new Entry(g, name, help, c);
            All.Add(e);
            ByGlyph[g] = e;
        }

        public static IReadOnlyList<Entry> Entries => All;
        public static bool IsKnown(char g) => ByGlyph.ContainsKey(g);
        public static bool TryGet(char g, out Entry e) => ByGlyph.TryGetValue(g, out e);
        public static string NameOf(char g) => ByGlyph.TryGetValue(g, out var e) ? e.Name : $"'{g}'";

        /// <summary>The tile a glyph leaves in the grid (things and hazards sit on empty cells).</summary>
        public static TileType TileOf(char g) => g switch
        {
            '#' => TileType.Solid,
            '+' => TileType.Cracked,
            '_' => TileType.Bridge,
            '"' => TileType.Spring,
            '^' => TileType.Updraft,
            '~' => TileType.Water,
            '-' => TileType.Plate,
            '|' => TileType.Door,
            '>' => TileType.Exit,
            '!' => TileType.Pickup,
            '=' => TileType.Overhang,
            _ => g >= 'a' && g <= 'z' ? TileType.Station : TileType.Empty,
        };
    }
}
