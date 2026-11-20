using System.Collections.Generic;
using System.Text;

namespace LetterPlatformer.Authoring
{
    /// <summary>
    /// Sending levels to someone else: one plain-text file holding any number of levels, each with its solution if it
    /// has one. Safe to paste into chat or email. A bare level file (title/---/grid) imports too.
    /// <code>
    /// // letter-platformer levels ...
    /// === level 03_the_climb
    /// title: the climb
    /// ...
    /// === solution 03_the_climb
    /// frames 30 right
    /// === end
    /// </code>
    /// </summary>
    public static class LevelShare
    {
        public sealed class Item
        {
            public string Id;
            public string Level;
            /// <summary>Null if there's no solution.</summary>
            public string Solution;
        }

        private const string LevelMark = "=== level ";
        private const string SolutionMark = "=== solution ";
        private const string EndMark = "=== end";

        public static string Pack(IEnumerable<Item> items)
        {
            var sb = new StringBuilder();
            sb.Append("// letter-platformer levels. To play or edit: open the level editor, press import, and load this file or paste all of it.\n");
            foreach (Item it in items)
            {
                sb.Append(LevelMark).Append(it.Id).Append('\n');
                sb.Append(it.Level.Replace("\r", "").TrimEnd('\n')).Append('\n');
                if (!string.IsNullOrWhiteSpace(it.Solution))
                {
                    sb.Append(SolutionMark).Append(it.Id).Append('\n');
                    sb.Append(it.Solution.Replace("\r", "").TrimEnd('\n')).Append('\n');
                }
            }
            sb.Append(EndMark).Append('\n');
            return sb.ToString();
        }

        public static string Pack(Item item) => Pack(new[] { item });

        /// <summary>
        /// Read a share file, or a bare level file (its id is then <paramref name="fallbackId"/>, or made from its title).
        /// Returns an empty list (and an error) if it isn't level text at all.
        /// </summary>
        public static List<Item> Unpack(string text, out string error, string fallbackId = null)
        {
            error = null;
            var items = new List<Item>();
            if (string.IsNullOrWhiteSpace(text)) { error = "nothing to import"; return items; }
            string[] lines = text.Replace("\r", "").Split('\n');
            bool bundle = false;
            foreach (string l in lines)
                if (l.StartsWith(LevelMark)) { bundle = true; break; }

            if (!bundle)
            {
                if (text.IndexOf("\n---", System.StringComparison.Ordinal) < 0 && !text.StartsWith("---"))
                {
                    error = "that isn't a level (expected a level file or a letter-platformer share file)";
                    return items;
                }
                items.Add(new Item { Id = fallbackId ?? IdFromTitle(text), Level = text.Replace("\r", "") });
                return items;
            }

            Item current = null;
            bool inSolution = false;
            var buf = new StringBuilder();
            void Flush()
            {
                if (current == null) return;
                if (inSolution) current.Solution = buf.ToString();
                else current.Level = buf.ToString();
                buf.Clear();
            }
            foreach (string l in lines)
            {
                if (l.StartsWith(LevelMark))
                {
                    Flush();
                    current = new Item { Id = l.Substring(LevelMark.Length).Trim() };
                    items.Add(current);
                    inSolution = false;
                }
                else if (l.StartsWith(SolutionMark))
                {
                    Flush();
                    string id = l.Substring(SolutionMark.Length).Trim();
                    current = items.Find(i => i.Id == id) ?? current;
                    inSolution = true;
                }
                else if (l.StartsWith(EndMark))
                {
                    Flush();
                    current = null;
                }
                else if (current != null) buf.Append(l).Append('\n');
            }
            Flush();
            items.RemoveAll(i => string.IsNullOrWhiteSpace(i.Level));
            foreach (Item i in items)
                if (!LevelFiles.IsValidId(i.Id)) i.Id = LevelFiles.Slug(i.Id);
            if (items.Count == 0) error = "no levels in that text";
            return items;
        }

        private static string IdFromTitle(string text)
        {
            foreach (string raw in text.Replace("\r", "").Split('\n'))
            {
                string l = raw.Trim();
                if (l == "---") break;
                if (l.StartsWith("title:")) return LevelFiles.Slug(l.Substring(6));
            }
            return "imported";
        }
    }
}
