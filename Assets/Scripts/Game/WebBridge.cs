using System;
using System.IO;
using System.Runtime.InteropServices;
using LetterPlatformer.Authoring;
using UnityEngine;

namespace LetterPlatformer.Game
{
    /// <summary>
    /// Clipboard, file download/upload and storage for the level editor on every platform. In a web build it talks to
    /// the browser (Assets/Plugins/WebGL/LetterBridge.jslib): pasting is the browser's paste event, files are a download
    /// and a file picker, and saves are flushed to IndexedDB. In the Unity Editor it uses file dialogs; in a desktop
    /// build, exports go to a folder it opens and imports come from the import folder.
    /// </summary>
    public sealed class WebBridge : MonoBehaviour
    {
        public const string ObjectName = "LPWebBridge";

        private static WebBridge _instance;

        /// <summary>Text pasted into the page (web builds only; elsewhere read <see cref="GUIUtility.systemCopyBuffer"/>).</summary>
        public static event Action<string> Pasted;

        private static Action<string, string> _picked;

        public static bool IsWeb => Application.platform == RuntimePlatform.WebGLPlayer;

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] private static extern void LP_Init(string go);
        [DllImport("__Internal")] private static extern void LP_CopyText(string text);
        [DllImport("__Internal")] private static extern void LP_Download(string name, string text);
        [DllImport("__Internal")] private static extern void LP_PickFile();
        [DllImport("__Internal")] private static extern void LP_SyncFS();
        [DllImport("__Internal")] private static extern void LP_SetUnsaved(int on);
#endif

        public static void Ensure()
        {
            if (_instance != null) return;
            var go = new GameObject(ObjectName);
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<WebBridge>();
#if UNITY_WEBGL && !UNITY_EDITOR
            LP_Init(ObjectName);
            LevelFiles.Flushed += LP_SyncFS;
#endif
        }

        public static void CopyText(string text)
        {
            GUIUtility.systemCopyBuffer = text;
#if UNITY_WEBGL && !UNITY_EDITOR
            LP_CopyText(text);
#endif
        }

        /// <summary>
        /// Hand <paramref name="text"/> to the user as a file. Returns where it went (for a message), or null if they
        /// cancelled.
        /// </summary>
        public static string Download(string fileName, string text)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            LP_Download(fileName, text);
            return "your downloads";
#elif UNITY_EDITOR
            string path = UnityEditor.EditorUtility.SaveFilePanel("Export levels", Environment.GetFolderPath(Environment.SpecialFolder.Desktop),
                fileName, "txt");
            if (string.IsNullOrEmpty(path)) return null;
            File.WriteAllText(path, text);
            return path;
#else
            Directory.CreateDirectory(LevelFiles.ExportDir);
            string path = Path.Combine(LevelFiles.ExportDir, fileName);
            File.WriteAllText(path, text);
            Application.OpenURL("file://" + LevelFiles.ExportDir);
            return path;
#endif
        }

        /// <summary>Can <see cref="PickFile"/> show a file picker here? (Desktop builds use the import folder instead.)</summary>
        public static bool CanPickFile => IsWeb || Application.isEditor;

        /// <summary>Let the user choose a text file; <paramref name="done"/> gets (file name, contents), maybe a frame or more later.</summary>
        public static void PickFile(Action<string, string> done)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            _picked = done;
            LP_PickFile();
#elif UNITY_EDITOR
            string path = UnityEditor.EditorUtility.OpenFilePanel("Import levels", Environment.GetFolderPath(Environment.SpecialFolder.Desktop), "txt");
            if (!string.IsNullOrEmpty(path)) done(Path.GetFileName(path), File.ReadAllText(path));
#else
            done(null, null);
#endif
        }

        /// <summary>Open a folder in the OS file browser (desktop builds, Unity Editor).</summary>
        public static void Reveal(string dir)
        {
            if (IsWeb) return;
            Directory.CreateDirectory(dir);
#if UNITY_EDITOR
            UnityEditor.EditorUtility.RevealInFinder(dir);
#else
            Application.OpenURL("file://" + dir);
#endif
        }

        /// <summary>Web builds: ask before closing the tab while there are unsaved edits.</summary>
        public static void SetUnsaved(bool on)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            LP_SetUnsaved(on ? 1 : 0);
#endif
        }

        // Called from the browser.
        private void OnPaste(string text) => Pasted?.Invoke(text);

        private void OnFilePicked(string payload)
        {
            int nl = payload.IndexOf('\n');
            string name = nl >= 0 ? payload.Substring(0, nl) : "level.txt";
            string text = nl >= 0 ? payload.Substring(nl + 1) : payload;
            Action<string, string> done = _picked;
            _picked = null;
            done?.Invoke(name, text);
        }
    }
}
