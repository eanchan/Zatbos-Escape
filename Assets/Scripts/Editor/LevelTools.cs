using System.IO;
using System.Text;
using LetterPlatformer.Game;
using LetterPlatformer.Sim;
using UnityEditor;
using UnityEditor.SceneManagement;

namespace LetterPlatformer.Editor
{
    /// <summary>
    /// Command-line helpers: <c>LevelTools.Check("04_push")</c> plays the level with its solution script
    /// (Assets/Tests/Solutions/&lt;id&gt;.txt) and reports the result, with a position trace when asked.
    /// </summary>
    public static class LevelTools
    {
        public const string LevelDir = "Assets/Resources/Levels";
        public const string SolutionDir = "Assets/Tests/Solutions";

        public static LevelData Load(string id) => LevelParser.Parse(id, File.ReadAllText($"{LevelDir}/{id}.txt"));

        public static SolutionRunner.Result Run(string id, bool trace = false, string script = null)
        {
            script ??= File.ReadAllText($"{SolutionDir}/{id}.txt");
            return SolutionRunner.Run(new World(Load(id)), script, trace);
        }

        public static string Check(string id, bool trace = false, string script = null) => $"{id}: {Run(id, trace, script)}";

        /// <summary>
        /// Play the game straight into the level editor (Cmd/Ctrl+Shift+L). Opens the level file selected in the Project
        /// window, if any, else the first level. In Play mode it switches the running game to the editor.
        /// </summary>
        [MenuItem("LetterPlatformer/Level Editor %#l")]
        public static void OpenLevelEditor()
        {
            string id = SelectedLevelId();
            if (EditorApplication.isPlaying)
            {
                if (GameRoot.Instance != null) GameRoot.Instance.OpenEditor(id);
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (EditorSceneManager.GetActiveScene().path != ProjectSetup.MainScenePath)
                EditorSceneManager.OpenScene(ProjectSetup.MainScenePath);
            SessionState.SetString(GameRoot.OpenEditorKey, id ?? "*");
            EditorApplication.EnterPlaymode();
        }

        private static string SelectedLevelId()
        {
            foreach (UnityEngine.Object o in Selection.objects)
            {
                string path = AssetDatabase.GetAssetPath(o);
                if (path.EndsWith(".txt") && (path.StartsWith(LevelDir + "/") || path.StartsWith("Assets/LevelDrafts/")))
                    return Path.GetFileNameWithoutExtension(path);
            }
            return null;
        }

        /// <summary>
        /// Import a level file (or a share file from the team) into Assets/LevelDrafts without entering Play mode.
        /// Solutions come along into Assets/Tests/Solutions. Ids that are taken get a number added.
        /// </summary>
        [MenuItem("LetterPlatformer/Import Levels Into Drafts...")]
        public static void ImportLevelsMenu()
        {
            string path = EditorUtility.OpenFilePanel("Import levels into drafts", System.Environment.GetFolderPath(System.Environment.SpecialFolder.Desktop), "txt");
            if (string.IsNullOrEmpty(path)) return;
            string report = ImportLevels(File.ReadAllText(path), Path.GetFileNameWithoutExtension(path));
            EditorUtility.DisplayDialog("Import levels", report, "OK");
        }

        /// <summary>Import share text into drafts. Returns a one-line-per-level report.</summary>
        public static string ImportLevels(string text, string fallbackId = null)
        {
            var items = Authoring.LevelShare.Unpack(text, out string error, fallbackId != null ? Authoring.LevelFiles.Slug(fallbackId) : null);
            if (items.Count == 0) return "Nothing imported: " + error;
            var sb = new StringBuilder();
            foreach (var it in items)
            {
                string id = Authoring.LevelFiles.FreeId(it.Id);
                try
                {
                    Authoring.LevelDoc d = Authoring.LevelDoc.FromText(id, it.Level);
                    Authoring.LevelFiles.Write(Authoring.LevelFiles.PathOf(id, Authoring.LevelFiles.Folder.Drafts), d.ToText());
                    if (!string.IsNullOrWhiteSpace(it.Solution))
                        Authoring.LevelFiles.Write(Authoring.LevelFiles.SolutionPath(id), it.Solution);
                    sb.AppendLine($"{id}: imported into Assets/LevelDrafts" + (it.Solution != null ? " (with its solution)" : ""));
                }
                catch (System.Exception e) { sb.AppendLine($"{it.Id}: skipped ({e.Message})"); }
            }
            AssetDatabase.Refresh();
            return sb.ToString();
        }

        public static string CheckAll()
        {
            var sb = new StringBuilder();
            foreach (string f in Directory.GetFiles(LevelDir, "*.txt"))
            {
                string id = Path.GetFileNameWithoutExtension(f);
                if (!File.Exists($"{SolutionDir}/{id}.txt")) { sb.AppendLine($"{id}: NO SOLUTION"); continue; }
                SolutionRunner.Result r = Run(id);
                sb.AppendLine($"{id}: {(r.Completed ? "ok" : "FAIL")} {r.Time:0.0}s shifts {r.Shifts} deaths {r.Deaths} {r.Error}");
            }
            return sb.ToString();
        }

        /// <summary>
        /// How forgiving a level is: runs its solution <paramref name="runs"/> times as a sloppy player (each command
        /// 0..<paramref name="lagFrames"/> steps late, waits ±10%) and returns the share that finish with no deaths.
        /// </summary>
        public static float Robustness(string id, int runs = 20, int lagFrames = 5, int seed = 1)
        {
            string script = File.ReadAllText($"{SolutionDir}/{id}.txt");
            LevelData level = Load(id);
            int ok = 0;
            for (int i = 0; i < runs; i++)
            {
                SolutionRunner.Result r = SolutionRunner.Run(new World(level), script, false, null, null,
                    new System.Random(seed * 7919 + i), lagFrames);
                if (r.Completed && r.Deaths == 0) ok++;
            }
            return ok / (float)runs;
        }

        public static string RobustnessAll(int runs = 20, int lagFrames = 5)
        {
            var sb = new StringBuilder();
            foreach (string f in Directory.GetFiles(LevelDir, "*.txt"))
            {
                string id = Path.GetFileNameWithoutExtension(f);
                if (!File.Exists($"{SolutionDir}/{id}.txt")) continue;
                sb.AppendLine($"{id}: {Robustness(id, runs, lagFrames) * 100f:0}%");
            }
            return sb.ToString();
        }
    }
}
