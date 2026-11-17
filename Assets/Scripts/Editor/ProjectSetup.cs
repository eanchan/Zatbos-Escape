using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;

namespace LetterPlatformer.Editor
{
    /// <summary>Idempotent project bootstrap: makes sure Assets/Scenes/Main.unity exists and is the only build scene.</summary>
    public static class ProjectSetup
    {
        public const string MainScenePath = "Assets/Scenes/Main.unity";

        [MenuItem("LetterPlatformer/Ensure Main Scene In Build")]
        public static void EnsureMainScene()
        {
            if (!File.Exists(MainScenePath))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(MainScenePath));
                var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
                EditorSceneManager.SaveScene(scene, MainScenePath);
            }
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(MainScenePath, true) };
        }
    }
}
