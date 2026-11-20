using System.Collections;
using System.IO;
using LetterPlatformer.Authoring;
using LetterPlatformer.Game;
using LetterPlatformer.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace LetterPlatformer.Tests
{
    /// <summary>The level editor in the real scene, driven with the keyboard.</summary>
    public class LevelEditorTests : InputTestFixture
    {
        private const string TempId = "zz_editor_test";
        private Keyboard _kb;

        public override void Setup()
        {
            base.Setup();
            _kb = InputSystem.AddDevice<Keyboard>();
            InputSystem.AddDevice<Mouse>();
        }

        public override void TearDown()
        {
            foreach (string id in new[] { TempId, TempId + "_copy", LevelCatalog.Levels[0].Id }) LevelFiles.ClearRecovery(id);
            foreach (LevelFiles.Folder f in new[] { LevelFiles.Folder.Drafts, LevelFiles.Folder.Custom })
                foreach (string id in new[] { TempId, TempId + "_copy", TempId + "2" })
                {
                    DeleteWithMeta(LevelFiles.PathOf(id, f));
                    DeleteWithMeta(LevelFiles.SolutionPath(id, f));
                    LevelFiles.DeleteRevisions(id);
                }
            DeleteWithMeta(LevelFiles.PathOf(TempId, LevelFiles.Folder.Drafts));
            DeleteWithMeta(LevelFiles.SolutionPath(TempId));
#if UNITY_EDITOR
            UnityEditor.AssetDatabase.Refresh();
#endif
            base.TearDown();
        }

        private static void DeleteWithMeta(string path)
        {
            if (File.Exists(path)) File.Delete(path);
            if (File.Exists(path + ".meta")) File.Delete(path + ".meta");
        }

        private static IEnumerator Boot()
        {
            SceneManager.LoadScene("Main");
            yield return null;
            yield return null;
            Assert.That(GameRoot.Instance, Is.Not.Null);
        }

        private IEnumerator Tap(KeyControl key)
        {
            Press(key);
            yield return null;
            Release(key);
            yield return null;
        }

        [UnityTest]
        public IEnumerator PaintThenTabStraightIntoATestOfTheEdit()
        {
            yield return Boot();
            GameRoot g = GameRoot.Instance;
            g.OpenEditor("01_point_and_shoot");
            yield return null;
            LevelEditor e = g.Editor;
            Assert.That(g.Current, Is.EqualTo(GameRoot.State.Editor));
            Assert.That(e.Current, Is.EqualTo(LevelEditor.Mode.Edit));
            Assert.That(e.Doc.Get(5, 1), Is.EqualTo('.'));

            e.PaintCell(5, 1, '#');
            e.Commit("test wall");
            Assert.That(e.Dirty);
            yield return Tap(_kb.tabKey);
            Assert.That(e.Current, Is.EqualTo(LevelEditor.Mode.Play));
            Assert.That(e.TestWorld.Tile(5, 1), Is.EqualTo(TileType.Solid), "the test plays the edited level");
            Assert.That(e.RecordingValid, "a run from the start is recorded");

            yield return Tap(_kb.tabKey);
            Assert.That(e.Current, Is.EqualTo(LevelEditor.Mode.Edit));
            Assert.That(e.HasPausedRun);
            Press(_kb.leftCtrlKey);
            yield return Tap(_kb.zKey);
            Release(_kb.leftCtrlKey);
            yield return null;
            Assert.That(e.Doc.Get(5, 1), Is.EqualTo('.'), "Ctrl+Z undid the wall");
            Assert.That(e.Dirty, Is.False);
        }

        [UnityTest]
        public IEnumerator F1MidLevelPausesTheRunAndTabCarriesOn()
        {
            yield return Boot();
            GameRoot g = GameRoot.Instance;
            g.StartLevelNow(0);
            Press(_kb.rightArrowKey);
            yield return new WaitForSecondsRealtime(0.3f);
            Release(_kb.rightArrowKey);
            World run = g.World;
            float x = run.Player.X;
            yield return Tap(_kb.f1Key);
            Assert.That(g.Current, Is.EqualTo(GameRoot.State.Editor));
            LevelEditor e = g.Editor;
            Assert.That(e.Doc.Id, Is.EqualTo(LevelCatalog.Levels[0].Id));
            Assert.That(e.HasPausedRun);
            Assert.That(run.Player.X, Is.EqualTo(x).Within(0.3f), "paused, not reset");

            yield return Tap(_kb.tabKey);
            Assert.That(e.Current, Is.EqualTo(LevelEditor.Mode.Play));
            Assert.That(e.TestWorld, Is.SameAs(run), "nothing was edited, so it's the very same run");
        }

        [UnityTest]
        public IEnumerator QuickSaveAndLoadWithF5AndF9()
        {
            yield return Boot();
            GameRoot g = GameRoot.Instance;
            g.OpenEditor("01_point_and_shoot");
            yield return null;
            LevelEditor e = g.Editor;
            yield return Tap(_kb.pKey);
            Assert.That(e.Current, Is.EqualTo(LevelEditor.Mode.Play));
            yield return new WaitForSecondsRealtime(0.2f);
            float x = e.TestWorld.Player.X;
            yield return Tap(_kb.f5Key);
            Assert.That(e.HasQuickSave);
            Press(_kb.rightArrowKey);
            yield return new WaitForSecondsRealtime(0.4f);
            Release(_kb.rightArrowKey);
            Assert.That(e.TestWorld.Player.X, Is.GreaterThan(x + 1f));
            yield return Tap(_kb.f9Key);
            Assert.That(e.TestWorld.Player.X, Is.EqualTo(x).Within(0.01f));
            Assert.That(e.RecordingValid, "loading a state from the same run keeps the recording usable");
        }

        [UnityTest]
        public IEnumerator ScenesPlayDuringATestAndJumpAdvancesThem()
        {
            yield return Boot();
            GameRoot g = GameRoot.Instance;
            g.OpenEditor(null);
            yield return null;
            LevelEditor e = g.Editor;
            e.NewLevel(TempId);
            e.AddScene(LetterPlatformer.Sim.SceneTrigger.Start);
            Assert.That(e.SetSceneSteps(0, "say a: hello\nwalk 3"), Is.True);
            e.Commit("scene");
            yield return Tap(_kb.pKey);
            yield return null;
            Assert.That(g.View.Scenes.Active, "the start scene is playing");
            int steps = e.TestWorld.StepCount;
            float x = e.TestWorld.Player.X;
            yield return new WaitForSecondsRealtime(0.3f);
            Assert.That(e.TestWorld.StepCount, Is.EqualTo(steps), "the sim waits while someone talks");
            yield return Tap(_kb.spaceKey); // finish the line
            yield return Tap(_kb.spaceKey); // next step
            float t = 0f;
            while (g.View.Scenes.Active && t < 3f) { t += Time.unscaledDeltaTime; yield return null; }
            Assert.That(g.View.Scenes.Active, Is.False);
            Assert.That(e.TestWorld.Player.X, Is.EqualTo(x + 3f).Within(0.3f), "the scene walked you 3 tiles");
            Assert.That(e.Recording.Count, Is.GreaterThan(10), "the walk is part of the recorded run");
            e.Suspend();
            e.Save(); // nothing unsaved left for crash recovery to write after the test
        }

        [UnityTest]
        public IEnumerator SaveAsExportAndImportRoundTrip()
        {
            yield return Boot();
            GameRoot g = GameRoot.Instance;
            g.OpenEditor(null);
            yield return null;
            LevelEditor e = g.Editor;
            e.NewLevel(TempId);
            e.PaintCell(10, 3, '+');
            e.Commit("crack");
            Assert.That(e.Save());
            string share = e.ShareText();
            Assert.That(e.SaveAs(TempId + "_copy", LevelFiles.Folder.Custom));
            Assert.That(e.Doc.Id, Is.EqualTo(TempId + "_copy"));
            Assert.That(e.Folder, Is.EqualTo(LevelFiles.Folder.Custom));
            Assert.That(File.Exists(LevelFiles.PathOf(TempId, LevelFiles.Folder.Drafts)), "the original is untouched");

            Assert.That(e.ImportText(share, LevelFiles.Folder.Custom), Is.EqualTo(1));
            Assert.That(e.Doc.Id, Is.EqualTo(TempId + "2"), "the id was taken, so it got a free one");
            Assert.That(e.Doc.Get(10, 3), Is.EqualTo('+'));
            Assert.That(LevelFiles.Revisions(TempId).Count, Is.GreaterThan(0), "saving kept a revision");

            g.PlayCustom(TempId + "2");
            yield return null;
            Assert.That(g.Current, Is.EqualTo(GameRoot.State.Playing));
            Assert.That(g.CustomLevel.Id, Is.EqualTo(TempId + "2"));
        }

        [UnityTest]
        public IEnumerator ACleanRunToTheExitIsSavedAsTheSolution()
        {
            yield return Boot();
            GameRoot g = GameRoot.Instance;
            g.OpenEditor(null);
            yield return null;
            LevelEditor e = g.Editor;
            e.NewLevel(TempId); // start bottom-left, exit bottom-right, nothing between
            yield return Tap(_kb.pKey);
            Press(_kb.rightArrowKey);
            float t = 0f;
            while (!e.TestWorld.Completed && t < 8f)
            {
                t += Time.unscaledDeltaTime;
                yield return null;
            }
            Release(_kb.rightArrowKey);
            Assert.That(e.TestWorld.Completed, "walked to the exit");
            yield return new WaitForSecondsRealtime(0.1f);
            yield return Tap(_kb.enterKey);
            Assert.That(File.Exists(LevelFiles.SolutionPath(TempId)), e.Message);
            Assert.That(File.Exists(LevelFiles.PathOf(TempId, LevelFiles.Folder.Drafts)), "the level was saved with it");
            StringAssert.Contains("frames", File.ReadAllText(LevelFiles.SolutionPath(TempId)));

            yield return Tap(_kb.tabKey);
            SolutionRunner.Result r = e.CheckSolution();
            Assert.That(r.Completed, r.ToString());
            Assert.That(r.Deaths, Is.Zero);
        }
    }
}
