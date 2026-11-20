using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace LetterPlatformer.Authoring
{
    /// <summary>
    /// Where level files live.
    /// <list type="bullet">
    /// <item>Game: the shipped levels. In the Unity Editor <c>Assets/Resources/Levels</c> (writable); in a build they're
    /// read from Resources and read-only (edits are saved as a custom copy).</item>
    /// <item>Drafts: <c>Assets/LevelDrafts</c>, Unity Editor only (work in progress, not in the game or its tests).</item>
    /// <item>Custom: levels made in a build (or imported), kept on this machine/browser under <see cref="CustomRoot"/>.
    /// Played from the title screen's "custom levels". The Unity Editor has its own custom folder too.</item>
    /// </list>
    /// Solutions for Game/Drafts are <c>Assets/Tests/Solutions/&lt;id&gt;.txt</c>; custom ones sit next to the custom levels.
    /// Every save also keeps a dated copy (<see cref="Revisions"/>), and unsaved edits are mirrored for crash recovery.
    /// </summary>
    public static class LevelFiles
    {
        public enum Folder { Game, Drafts, Custom }

        public readonly struct Entry
        {
            public readonly string Id;
            public readonly Folder Folder;
            /// <summary>Null for a level inside the build (read from Resources).</summary>
            public readonly string Path;
            public bool ReadOnly => Path == null;
            public Entry(string id, Folder folder, string path) { Id = id; Folder = folder; Path = path; }
        }

        public const string ResourceFolder = "Levels";

        /// <summary>The Unity Editor can write the project's own folders; a build can't.</summary>
        public static bool CanWriteProject => Application.isEditor;

        /// <summary>Folder for brand new levels: drafts in the Unity Editor, custom in a build.</summary>
        public static Folder NewLevelFolder => CanWriteProject ? Folder.Drafts : Folder.Custom;

        /// <summary>Tests point this somewhere temporary.</summary>
        public static string CustomRootOverride;

        /// <summary>
        /// Custom levels, their solutions, history and stamps. In a web build this is a fixed folder inside the browser's
        /// IndexedDB mount (Unity's persistentDataPath changes with each upload's URL, which would lose everyone's levels).
        /// </summary>
        public static string CustomRoot
        {
            get
            {
                if (!string.IsNullOrEmpty(CustomRootOverride)) return CustomRootOverride;
                if (Application.platform == RuntimePlatform.WebGLPlayer) return "/idbfs/letter-platformer";
                return System.IO.Path.Combine(Application.persistentDataPath, "custom");
            }
        }

        private static string ProjectRoot => System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, ".."));

        /// <summary>Editor-only state (recovery, history): Library/ in the Unity Editor, else under the custom root.</summary>
        private static string StateRoot => CanWriteProject && string.IsNullOrEmpty(CustomRootOverride)
            ? System.IO.Path.Combine(ProjectRoot, "Library/LevelEditor")
            : System.IO.Path.Combine(CustomRoot, "editor");

        public static string Dir(Folder f) => f switch
        {
            Folder.Game => System.IO.Path.Combine(Application.dataPath, "Resources/Levels"),
            Folder.Drafts => System.IO.Path.Combine(Application.dataPath, "LevelDrafts"),
            _ => System.IO.Path.Combine(CustomRoot, "levels"),
        };

        public static string PathOf(string id, Folder f) => System.IO.Path.Combine(Dir(f), id + ".txt");

        public static string SolutionDir => System.IO.Path.Combine(Application.dataPath, "Tests/Solutions");
        public static string CustomSolutionDir => System.IO.Path.Combine(CustomRoot, "solutions");

        /// <summary>The project's solution script for a game level or draft (what the tests replay).</summary>
        public static string SolutionPath(string id) => System.IO.Path.Combine(SolutionDir, id + ".txt");

        public static string SolutionPath(string id, Folder f) =>
            f == Folder.Custom ? System.IO.Path.Combine(CustomSolutionDir, id + ".txt") : SolutionPath(id);

        public static string RecoveryPath(string id) => System.IO.Path.Combine(StateRoot, id + ".txt");

        public static string StampsDir => CanWriteProject && string.IsNullOrEmpty(CustomRootOverride)
            ? System.IO.Path.Combine(ProjectRoot, "LevelStamps")
            : System.IO.Path.Combine(CustomRoot, "stamps");

        /// <summary>Desktop builds: level files dropped in here show up in the import dialog.</summary>
        public static string ImportDir => System.IO.Path.Combine(CustomRoot, "import");

        public static string ExportDir => System.IO.Path.Combine(CustomRoot, "export");

        // ---------------------------------------------------------------- listing

        public static List<Entry> List()
        {
            var list = new List<Entry>();
            if (CanWriteProject)
            {
                AddDir(list, Folder.Game);
                AddDir(list, Folder.Drafts);
            }
            else
            {
                foreach (TextAsset t in Resources.LoadAll<TextAsset>(ResourceFolder)) list.Add(new Entry(t.name, Folder.Game, null));
            }
            AddDir(list, Folder.Custom);
            list.Sort((a, b) => a.Folder != b.Folder ? a.Folder.CompareTo(b.Folder) : string.CompareOrdinal(a.Id, b.Id));
            return list;
        }

        public static List<Entry> List(Folder f) => List().FindAll(e => e.Folder == f);

        private static void AddDir(List<Entry> list, Folder f)
        {
            string dir = Dir(f);
            if (!Directory.Exists(dir)) return;
            foreach (string p in Directory.GetFiles(dir, "*.txt"))
                list.Add(new Entry(System.IO.Path.GetFileNameWithoutExtension(p), f, p));
        }

        public static Entry? Find(string id)
        {
            foreach (Entry e in List()) if (e.Id == id) return e;
            return null;
        }

        public static bool Exists(string id) => Find(id) != null;

        public static bool IsValidId(string id)
        {
            if (string.IsNullOrWhiteSpace(id) || id.Length > 64) return false;
            foreach (char c in id)
                if (!(char.IsLetterOrDigit(c) || c == '_' || c == '-')) return false;
            return true;
        }

        /// <summary>Make any text into an id: lower case, spaces to _, nothing odd.</summary>
        public static string Slug(string text)
        {
            var sb = new System.Text.StringBuilder();
            foreach (char c in (text ?? "").Trim().ToLowerInvariant())
            {
                if (char.IsLetterOrDigit(c) || c == '_' || c == '-') sb.Append(c);
                else if (c == ' ' && sb.Length > 0 && sb[sb.Length - 1] != '_') sb.Append('_');
                if (sb.Length >= 40) break;
            }
            return sb.Length > 0 ? sb.ToString().TrimEnd('_') : "untitled";
        }

        /// <summary>Next free "NN_name" id after the highest numbered level.</summary>
        public static string SuggestId(string name = "untitled")
        {
            int max = 0;
            foreach (Entry e in List())
            {
                int us = e.Id.IndexOf('_');
                if (us > 0 && int.TryParse(e.Id.Substring(0, us), out int n)) max = Math.Max(max, n);
            }
            return FreeId($"{max + 1:00}_{Slug(name)}");
        }

        /// <summary><paramref name="id"/>, or id2, id3... if it's taken.</summary>
        public static string FreeId(string id)
        {
            if (!IsValidId(id)) id = Slug(id);
            string candidate = id;
            for (int k = 2; Exists(candidate); k++) candidate = id + k;
            return candidate;
        }

        // ---------------------------------------------------------------- reading and writing

        public static string Read(Entry e)
        {
            if (e.Path != null) return File.ReadAllText(e.Path);
            TextAsset t = Resources.Load<TextAsset>(ResourceFolder + "/" + e.Id);
            if (t == null) throw new IOException($"level {e.Id} isn't in the build");
            return t.text;
        }

        public static string Read(string path) => File.ReadAllText(path);

        public static DateTime Stamp(string path) => path != null && File.Exists(path) ? File.GetLastWriteTimeUtc(path) : DateTime.MinValue;

        public static void Write(string path, string text)
        {
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
            File.WriteAllText(path, text);
            Import(path);
            Flush();
        }

        public static void Delete(string path)
        {
            if (path == null || !File.Exists(path)) return;
#if UNITY_EDITOR
            string a = AssetPath(path);
            if (a != null && UnityEditor.AssetDatabase.DeleteAsset(a)) { Flush(); return; }
#endif
            File.Delete(path);
            if (File.Exists(path + ".meta")) File.Delete(path + ".meta");
            Flush();
        }

        /// <summary>Rename/move a level file (and its solution, when renaming). Keeps Unity's .meta files with them.</summary>
        public static void Move(string from, string to)
        {
            if (from == to || !File.Exists(from)) return;
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(to));
#if UNITY_EDITOR
            string a = AssetPath(from), b = AssetPath(to);
            if (a != null && b != null)
            {
                string err = UnityEditor.AssetDatabase.MoveAsset(a, b);
                if (string.IsNullOrEmpty(err)) return;
                Debug.LogWarning($"LevelFiles: MoveAsset {a} -> {b}: {err}; moving the file directly");
            }
#endif
            if (File.Exists(to)) File.Delete(to);
            File.Move(from, to);
            if (File.Exists(from + ".meta"))
            {
                if (AssetPath(to) != null) File.Move(from + ".meta", to + ".meta");
                else File.Delete(from + ".meta");
            }
            Import(to);
            Flush();
        }

        /// <summary>Web builds: push writes to the browser's storage now (otherwise they're lost on reload).</summary>
        public static void Flush() => Flushed?.Invoke();

        /// <summary>Set by the web bridge.</summary>
        public static event Action Flushed;

        // ---------------------------------------------------------------- recovery

        public static void WriteRecovery(string id, string text)
        {
            try
            {
                Directory.CreateDirectory(StateRoot);
                File.WriteAllText(RecoveryPath(id), text);
                Flush();
            }
            catch (Exception e) { Debug.LogWarning("LevelFiles: couldn't write recovery file: " + e.Message); }
        }

        public static void ClearRecovery(string id)
        {
            try
            {
                if (!File.Exists(RecoveryPath(id))) return;
                File.Delete(RecoveryPath(id));
                Flush();
            }
            catch (Exception) { /* best effort */ }
        }

        // ---------------------------------------------------------------- revisions (every save keeps a copy)

        public const int MaxRevisions = 60;

        public readonly struct Revision
        {
            public readonly string Path;
            public readonly DateTime Time; // local
            public Revision(string path, DateTime time) { Path = path; Time = time; }
        }

        private static string RevisionDir(string id) => System.IO.Path.Combine(StateRoot, "history", id);

        public static void AddRevision(string id, string text)
        {
            try
            {
                string dir = RevisionDir(id);
                Directory.CreateDirectory(dir);
                List<Revision> existing = Revisions(id);
                if (existing.Count > 0 && File.ReadAllText(existing[0].Path) == text) return;
                string name = DateTime.Now.ToString("yyyyMMdd-HHmmss-fff") + ".txt";
                File.WriteAllText(System.IO.Path.Combine(dir, name), text);
                for (int i = MaxRevisions - 1; i < existing.Count; i++) File.Delete(existing[i].Path);
                Flush();
            }
            catch (Exception e) { Debug.LogWarning("LevelFiles: couldn't keep a revision: " + e.Message); }
        }

        /// <summary>Saved copies of a level, newest first.</summary>
        public static List<Revision> Revisions(string id)
        {
            var list = new List<Revision>();
            string dir = RevisionDir(id);
            if (!Directory.Exists(dir)) return list;
            foreach (string p in Directory.GetFiles(dir, "*.txt"))
            {
                string n = System.IO.Path.GetFileNameWithoutExtension(p);
                if (!DateTime.TryParseExact(n, "yyyyMMdd-HHmmss-fff", System.Globalization.CultureInfo.InvariantCulture,
                        System.Globalization.DateTimeStyles.None, out DateTime t)) continue;
                list.Add(new Revision(p, t));
            }
            list.Sort((a, b) => b.Time.CompareTo(a.Time));
            return list;
        }

        public static void DeleteRevisions(string id)
        {
            try { if (Directory.Exists(RevisionDir(id))) Directory.Delete(RevisionDir(id), true); }
            catch (Exception) { /* best effort */ }
        }

        /// <summary>Keep a level's history with it when it's renamed.</summary>
        public static void RenameRevisions(string from, string to)
        {
            try
            {
                string a = RevisionDir(from), b = RevisionDir(to);
                if (!Directory.Exists(a) || Directory.Exists(b)) return;
                Directory.Move(a, b);
                Flush();
            }
            catch (Exception) { /* history is a convenience */ }
        }

        // ---------------------------------------------------------------- stamps (saved pieces of level)

        public static List<string> StampNames()
        {
            var names = new List<string>();
            if (!Directory.Exists(StampsDir)) return names;
            foreach (string p in Directory.GetFiles(StampsDir, "*.txt")) names.Add(System.IO.Path.GetFileNameWithoutExtension(p));
            names.Sort(string.CompareOrdinal);
            return names;
        }

        public static string StampPath(string name) => System.IO.Path.Combine(StampsDir, name + ".txt");

        public static void WriteStamp(string name, string text)
        {
            Directory.CreateDirectory(StampsDir);
            File.WriteAllText(StampPath(name), text);
            Flush();
        }

        public static void DeleteStamp(string name)
        {
            if (File.Exists(StampPath(name))) File.Delete(StampPath(name));
            Flush();
        }

        // ---------------------------------------------------------------- Unity Editor helpers

        private static void Import(string path)
        {
#if UNITY_EDITOR
            string a = AssetPath(path);
            if (a != null) UnityEditor.AssetDatabase.ImportAsset(a);
#endif
        }

        /// <summary>"Assets/..." for a path inside the project, else null.</summary>
        public static string AssetPath(string path)
        {
            string full = System.IO.Path.GetFullPath(path).Replace('\\', '/');
            string assets = System.IO.Path.GetFullPath(Application.dataPath).Replace('\\', '/');
            return full.StartsWith(assets + "/") ? "Assets" + full.Substring(assets.Length) : null;
        }
    }
}
