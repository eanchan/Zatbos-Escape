using System;
using System.IO;
using LetterPlatformer.Audio;
using LetterPlatformer.Core;
using LetterPlatformer.Game;
using TMPro;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace LetterPlatformer.Editor
{
    /// <summary>
    /// Idempotent builder for everything the game needs in the Editor: the audio library (from Tools/gen_sfx.py output),
    /// the unlit sprite material, and Assets/Scenes/Main.unity (camera + GameRoot) as the only build scene.
    /// Change this, not the generated scene.
    /// </summary>
    public static class ProjectSetup
    {
        public const string MainScenePath = "Assets/Scenes/Main.unity";
        // Patrick Hand (OFL): hand-drawn, to match Nami's art. Falls back to Space Mono Bold (arrows), then LiberationSans.
        public const string FontPath = "Assets/Fonts/PatrickHand-Regular SDF.asset";
        public const string AudioLibraryPath = "Assets/Audio/AudioLibrary.asset";
        public const string MaterialPath = "Assets/Materials/SpriteUnlit.mat";

        [MenuItem("LetterPlatformer/Build Main Scene")]
        public static void BuildMainScene()
        {
            EnsureAudioLibrary();
            EnsureMaterial();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            // NewScene unloads unreferenced assets: load references after it.
            var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
            var lib = AssetDatabase.LoadAssetAtPath<AudioLibrary>(AudioLibraryPath);
            var mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (font == null || lib == null || mat == null) throw new Exception("ProjectSetup: missing font, audio library or material");

            var camGo = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener), typeof(CinemachineBrain));
            camGo.tag = "MainCamera";
            var cam = camGo.GetComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 9f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Palette.Background;
            cam.transform.position = new Vector3(16f, 9f, -10f);

            var rootGo = new GameObject("Game");
            var root = rootGo.AddComponent<GameRoot>();
            var so = new SerializedObject(root);
            so.FindProperty("font").objectReferenceValue = font;
            so.FindProperty("audioLibrary").objectReferenceValue = lib;
            so.FindProperty("spriteMaterial").objectReferenceValue = mat;
            so.ApplyModifiedPropertiesWithoutUndo();

            Directory.CreateDirectory(Path.GetDirectoryName(MainScenePath));
            EditorSceneManager.SaveScene(scene, MainScenePath);
            EnsureMainScene();
        }

        [MenuItem("LetterPlatformer/Ensure Main Scene In Build")]
        public static void EnsureMainScene()
        {
            if (!File.Exists(MainScenePath)) { BuildMainScene(); return; }
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(MainScenePath, true) };
        }

        /// <summary>WebGL build for itch.io (Builds/WebGL). Returns a one-line summary.</summary>
        [MenuItem("LetterPlatformer/Build WebGL")]
        public static string BuildWebGL() => Build(BuildTarget.WebGL, "Builds/WebGL");

        /// <summary>Desktop build for the machine you're on (Builds/Mac/letter-platformer.app etc.).</summary>
        [MenuItem("LetterPlatformer/Build Desktop")]
        public static string BuildDesktop()
        {
            BuildTarget target = Application.platform == RuntimePlatform.WindowsEditor ? BuildTarget.StandaloneWindows64 : BuildTarget.StandaloneOSX;
            string path = target == BuildTarget.StandaloneOSX ? "Builds/Mac/letter-platformer.app" : "Builds/Windows/letter-platformer.exe";
            return Build(target, path);
        }

        private static string Build(BuildTarget target, string path)
        {
            EnsureMainScene();
            if (target == BuildTarget.WebGL)
            {
                PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Disabled; // itch serves it without headers
                PlayerSettings.WebGL.decompressionFallback = false;
                PlayerSettings.WebGL.template = "PROJECT:Fit";
                PlayerSettings.productName = "Zatbo's Escape"; // Assets/WebGLTemplates/Fit: scales to any window at 16:9
            }
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { MainScenePath },
                locationPathName = path,
                target = target,
                options = BuildOptions.None,
            });
            var s = report.summary;
            return $"{s.result} {target} -> {path}: {s.totalSize / (1024 * 1024)} MB in {s.totalTime.TotalSeconds:0}s, {s.totalErrors} errors";
        }

        public static AudioLibrary EnsureAudioLibrary()
        {
            Directory.CreateDirectory("Assets/Audio");
            var lib = AssetDatabase.LoadAssetAtPath<AudioLibrary>(AudioLibraryPath);
            if (lib == null)
            {
                lib = ScriptableObject.CreateInstance<AudioLibrary>();
                AssetDatabase.CreateAsset(lib, AudioLibraryPath);
            }
            var ids = (SfxId[])Enum.GetValues(typeof(SfxId));
            lib.clips = new AudioClip[ids.Length];
            foreach (SfxId id in ids)
            {
                if (id == SfxId.None) continue;
                lib.clips[(int)id] = AssetDatabase.LoadAssetAtPath<AudioClip>($"Assets/Audio/{AudioLibrary.FileName(id)}.wav");
            }
            EditorUtility.SetDirty(lib);
            AssetDatabase.SaveAssets();
            return lib;
        }

        public static Material EnsureMaterial()
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (mat != null) return mat;
            Directory.CreateDirectory(Path.GetDirectoryName(MaterialPath));
            Shader shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
            if (shader == null) throw new Exception("ProjectSetup: URP 2D unlit sprite shader not found");
            mat = new Material(shader) { name = "SpriteUnlit" };
            AssetDatabase.CreateAsset(mat, MaterialPath);
            AssetDatabase.SaveAssets();
            return mat;
        }
    }
}
