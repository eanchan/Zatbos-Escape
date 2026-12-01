using System.Collections;
using LetterPlatformer.Core;
using LetterPlatformer.Game;
using LetterPlatformer.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace LetterPlatformer.Tests
{
    /// <summary>Boots the real Main scene and drives it like a player (keyboard via the Input System test fixture).</summary>
    public class GameFlowTests : InputTestFixture
    {
        private Keyboard _kb;

        public override void Setup()
        {
            base.Setup();
            _kb = InputSystem.AddDevice<Keyboard>();
            Progress.KeySpace = "playmodetest.";
            foreach (var l in LevelCatalog.Levels) Progress.Clear(l.Id);
        }

        public override void TearDown()
        {
            foreach (var l in LevelCatalog.Levels) Progress.Clear(l.Id);
            Progress.KeySpace = "";
            base.TearDown();
        }

        private static IEnumerator Boot()
        {
            SceneManager.LoadScene("Main");
            yield return null;
            yield return null;
            Assert.That(GameRoot.Instance, Is.Not.Null);
        }

        [UnityTest]
        public IEnumerator BootsToTheTitle()
        {
            yield return Boot();
            Assert.That(GameRoot.Instance.Current, Is.EqualTo(GameRoot.State.Title));
            StringAssert.Contains("zatbo", GameRoot.Instance.TitleText);
            Assert.That(GameRoot.Instance.Menu.LabelAt(0), Is.EqualTo("start"), "no progress yet: start first");
        }

        [UnityTest]
        public IEnumerator StartFromTheTitleGoesToLevelOneAndTheKeyboardMovesYou()
        {
            yield return Boot();
            yield return new WaitForSecondsRealtime(0.3f); // menus ignore the first 0.15 s
            Press(_kb.enterKey);
            yield return null;
            Release(_kb.enterKey);
            yield return new WaitForSecondsRealtime(0.8f);
            GameRoot g = GameRoot.Instance;
            Assert.That(g.Current, Is.EqualTo(GameRoot.State.Playing));
            Assert.That(g.LevelIndex, Is.EqualTo(0));
            float x0 = g.World.Player.X;
            Press(_kb.rightArrowKey);
            yield return new WaitForSecondsRealtime(0.3f);
            Assert.That(g.World.Player.X, Is.GreaterThan(x0 + 1f));
            // Level 1 has a shift on the floor ahead: walking into it grows you.
            float t = 0f;
            while (g.World.Player.Form.Glyph != 'A' && t < 3f) { t += Time.unscaledDeltaTime; yield return null; }
            Release(_kb.rightArrowKey);
            yield return null; // the HUD catches up next frame
            Assert.That(g.World.Player.Form.Glyph, Is.EqualTo('A'));
            Assert.That(g.HudShiftsText, Does.Contain("1"));

            // Shift fires out of A's tip and you're a again.
            yield return new WaitForSecondsRealtime(0.1f);
            Press(_kb.leftShiftKey);
            yield return null;
            yield return null;
            Release(_kb.leftShiftKey);
            yield return null;
            Assert.That(g.World.Player.Form.Glyph, Is.EqualTo('a'));
        }

        [UnityTest]
        public IEnumerator FinishingALevelShowsTheCardAndNextLoadsTheNextLevel()
        {
            yield return Boot();
            GameRoot g = GameRoot.Instance;
            g.StartLevelNow(0);
            yield return null;
            g.DebugCompleteLevel();
            yield return new WaitForSecondsRealtime(0.8f);
            Assert.That(g.Current, Is.EqualTo(GameRoot.State.Complete));
            StringAssert.Contains("shifts", g.BodyText);
            Assert.That(Progress.IsCompleted(LevelCatalog.Levels[0].Id));
            Assert.That(g.IsUnlocked(1));
            Assert.That(g.IsUnlocked(LevelCatalog.Count - 1), "every level is open");
            g.Next();
            yield return new WaitForSecondsRealtime(0.8f);
            Assert.That(g.LevelIndex, Is.EqualTo(1));
            Assert.That(g.Current, Is.EqualTo(GameRoot.State.Playing));
        }

        [UnityTest]
        public IEnumerator TheCameraSlidesToTheNextScreen()
        {
            yield return Boot();
            GameRoot g = GameRoot.Instance;
            // A two-screen room of our own (the game's levels are all one screen for now).
            const string id = "zz_camera_test";
            string path = LetterPlatformer.Authoring.LevelFiles.PathOf(id, LetterPlatformer.Authoring.LevelFiles.Folder.Custom);
            LetterPlatformer.Authoring.LevelFiles.Write(path, LetterPlatformer.Authoring.LevelDoc.NewRoom(id, 2, 1, LevelData.BigScreenWidth, LevelData.BigScreenHeight).ToText());
            g.PlayCustom(id);
            System.IO.File.Delete(path);
            yield return new WaitForSecondsRealtime(0.2f);
            Camera cam = Camera.main;
            Assert.That(cam.transform.position.x, Is.EqualTo(16f).Within(0.01f));

            LevelData level = g.World.Level;
            // Teleport onto an open, supported spot in screen 2 (scan for floor).
            bool placed = false;
            for (int x = 33; x < 63 && !placed; x++)
            for (int y = 1; y < level.Height - 2 && !placed; y++)
                if (g.World.Tile(x, y) == TileType.Empty && g.World.Tile(x, y + 1) == TileType.Empty && g.World.Tile(x, y - 1) == TileType.Solid)
                {
                    g.World.Player.Form = LetterForms.Get('a');
                    g.World.Player.X = x + 0.5f;
                    g.World.Player.Y = y;
                    placed = true;
                }
            Assert.That(placed);
            yield return new WaitForSecondsRealtime(CameraRig.SlideSeconds * 0.4f);
            float mid = cam.transform.position.x;
            Assert.That(mid, Is.InRange(17f, 47f), "mid-slide");
            yield return new WaitForSecondsRealtime(CameraRig.SlideSeconds + 0.3f);
            Assert.That(cam.transform.position.x, Is.EqualTo(48f).Within(0.05f));
        }

        [UnityTest]
        public IEnumerator EscapePausesTheSimulation()
        {
            yield return Boot();
            GameRoot g = GameRoot.Instance;
            g.StartLevelNow(0);
            yield return new WaitForSecondsRealtime(0.2f);
            Press(_kb.escapeKey);
            yield return null;
            Release(_kb.escapeKey);
            yield return null;
            Assert.That(g.Current, Is.EqualTo(GameRoot.State.Paused));
            int steps = g.World.StepCount;
            yield return new WaitForSecondsRealtime(0.3f);
            Assert.That(g.World.StepCount, Is.EqualTo(steps));
            yield return new WaitForSecondsRealtime(0.2f); // menus ignore the first 0.15 s
            Press(_kb.escapeKey);
            yield return null;
            Release(_kb.escapeKey);
            yield return null;
            yield return null;
            Assert.That(g.Current, Is.EqualTo(GameRoot.State.Playing), "Esc resumes and doesn't re-pause in the same frame");
            yield return new WaitForSecondsRealtime(0.2f);
            Assert.That(g.World.StepCount, Is.GreaterThan(steps));
        }

        [UnityTest]
        public IEnumerator SimEventsPlaySounds()
        {
            yield return Boot();
            GameRoot g = GameRoot.Instance;
            g.StartLevelNow(0);
            yield return null;
            var audio = Object.FindFirstObjectByType<LetterPlatformer.Audio.AudioService>();
            int before = audio.PlayCount;
            Press(_kb.spaceKey);
            yield return new WaitForSecondsRealtime(0.1f);
            Release(_kb.spaceKey);
            Assert.That(audio.PlayCount, Is.GreaterThan(before));
            Assert.That(audio.LastPlayed, Is.EqualTo(LetterPlatformer.Audio.SfxId.Jump));
        }
    }
}
