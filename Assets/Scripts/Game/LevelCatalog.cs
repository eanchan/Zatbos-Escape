using System.Collections.Generic;
using LetterPlatformer.Sim;
using UnityEngine;

namespace LetterPlatformer.Game
{
    /// <summary>All levels: the text files in Assets/Resources/Levels, in file-name order (01_..., 02_...).</summary>
    public static class LevelCatalog
    {
        public const string ResourceFolder = "Levels";
        private static List<LevelData> _levels;

        public static IReadOnlyList<LevelData> Levels
        {
            get
            {
                if (_levels == null) Reload();
                return _levels;
            }
        }

        public static int Count => Levels.Count;

        public static void Reload()
        {
            _levels = new List<LevelData>();
            var assets = new List<TextAsset>(Resources.LoadAll<TextAsset>(ResourceFolder));
            assets.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            foreach (TextAsset t in assets)
            {
                // One broken file (say, saved mid-edit) shouldn't take the whole game down; the tests still catch it.
                try { _levels.Add(LevelParser.Parse(t.name, t.text)); }
                catch (LevelFormatException e) { Debug.LogError("LevelCatalog: skipping " + e.Message); }
            }
        }

        public static int IndexOf(string id)
        {
            for (int i = 0; i < Levels.Count; i++) if (Levels[i].Id == id) return i;
            return -1;
        }
    }
}
