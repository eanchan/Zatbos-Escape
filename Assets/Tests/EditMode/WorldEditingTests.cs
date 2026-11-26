using LetterPlatformer.Authoring;
using LetterPlatformer.Sim;
using NUnit.Framework;
using UnityEngine;

namespace LetterPlatformer.Tests
{
    /// <summary>Sim hooks the level editor relies on: placing the player, forking, carrying a run onto an edited level.</summary>
    public class WorldEditingTests
    {
        private static readonly PlayerInput Right = new PlayerInput { MoveX = 1f };

        [Test]
        public void AForkRunsExactlyLikeTheOriginal()
        {
            World a = SimTestUtil.Make("A",
                "##########",
                "#........#",
                "#*.&..+.>#",
                "##########");
            SimTestUtil.Seconds(a, 0.3f, Right);
            World b = a.Fork();
            for (int i = 0; i < 40; i++)
            {
                var input = new PlayerInput { MoveX = 1f, JumpPressed = i == 10, JumpHeld = i >= 10 && i < 20 };
                a.Step(input);
                b.Step(input);
            }
            Assert.That(b.Player.X, Is.EqualTo(a.Player.X));
            Assert.That(b.Player.Y, Is.EqualTo(a.Player.Y));
            Assert.That(b.Crates[0].X, Is.EqualTo(a.Crates[0].X));
            Assert.That(b.StepCount, Is.EqualTo(a.StepCount));
        }

        [Test]
        public void PlacingThePlayerMakesACheckpoint()
        {
            World w = SimTestUtil.Make("a",
                "##########",
                "#........#",
                "#*......>#",
                "##########");
            w.PlacePlayer(6.5f, 1f, LetterForms.Get('o'));
            SimTestUtil.Seconds(w, 0.5f, new PlayerInput { MoveX = -1f });
            Assert.That(w.Player.X, Is.LessThan(6f));
            w.RestartScreen();
            Assert.That(w.Player.X, Is.EqualTo(6.5f));
            Assert.That(w.Player.Form.Glyph, Is.EqualTo('o'));
        }

        [Test]
        public void FindSpotStepsOutOfWalls()
        {
            World w = SimTestUtil.Make("a",
                "##########",
                "#........#",
                "#*..###.>#",
                "##########");
            Assert.That(w.Fits(5.5f, 1f, LetterForms.Get('a')), Is.False);
            Vector2? spot = w.FindSpot(5.5f, 1f, LetterForms.Get('a'));
            Assert.That(spot, Is.Not.Null);
            Assert.That(spot.Value.y, Is.GreaterThanOrEqualTo(2f), "on top of the block");
        }

        [Test]
        public void EditingTheRoomKeepsTheRunGoing()
        {
            LevelDoc doc = LevelDoc.FromText("t", Room(
                "################################",
                "#..............................#",
                "#*.....++......................#",
                "#..............................#",
                "################################"));
            var w = new World(doc.ToLevelData());
            w.PlacePlayer(7.5f, 4f, LetterForms.Get('A')); // drop onto the cracks and break them
            SimTestUtil.Seconds(w, 0.6f);
            Assert.That(w.Tile(7, 2), Is.EqualTo(TileType.Empty), "broke");
            SimTestUtil.Seconds(w, 0.2f, Right);
            float x = w.Player.X, vx = w.Player.VX;

            doc.Set(20, 5, '#');            // an edit somewhere else
            var edited = new World(doc.ToLevelData());
            edited.CopyStateFrom(w, Vector2Int.zero);
            Assert.That(edited.Player.X, Is.EqualTo(x));
            Assert.That(edited.Player.VX, Is.EqualTo(vx), "keeps its speed");
            Assert.That(edited.Player.Form.Glyph, Is.EqualTo('A'));
            Assert.That(edited.Tile(7, 2), Is.EqualTo(TileType.Empty), "unedited cells keep their state");
            Assert.That(edited.Tile(20, 5), Is.EqualTo(TileType.Solid), "the edit is there");
            Assert.That(edited.Elapsed, Is.EqualTo(w.Elapsed));
        }

        [Test]
        public void CratesAreMatchedBySpawnCell()
        {
            LevelDoc doc = LevelDoc.FromText("t", Room(
                "################################",
                "#..............................#",
                "#*.&...........................#",
                "################################"));
            var w = new World(doc.ToLevelData());
            w.PlacePlayer(1.5f, 1f, LetterForms.Get('O'));
            SimTestUtil.Seconds(w, 1.5f, Right);
            float pushed = w.Crates[0].X;
            Assert.That(pushed, Is.GreaterThan(4f));

            doc.Set(25, 1, '&');            // add a crate
            var edited = new World(doc.ToLevelData());
            edited.CopyStateFrom(w, Vector2Int.zero);
            Assert.That(edited.Crates.Count, Is.EqualTo(2));
            Assert.That(edited.Crates[0].X, Is.EqualTo(pushed), "the pushed crate stays pushed");
            Assert.That(edited.Crates[1].X, Is.EqualTo(25f), "the new one starts at its spawn");
        }

        [Test]
        public void GrowingTheLevelLeftMovesTheRunWithIt()
        {
            LevelDoc doc = LevelDoc.NewRoom("t", 1, 1, LevelData.BigScreenWidth, LevelData.BigScreenHeight);
            var w = new World(doc.ToLevelData());
            SimTestUtil.Seconds(w, 0.3f, Right);
            float x = w.Player.X;
            Vector2Int offset = doc.Resize(1, 0, 0, 0);
            var edited = new World(doc.ToLevelData());
            edited.CopyStateFrom(w, offset);
            Assert.That(edited.Player.X, Is.EqualTo(x + 32f));
            Assert.That(edited.Screen, Is.EqualTo(new Vector2Int(1, 0)));
        }

        [Test]
        public void InvulnerableIgnoresHazardsButNotFalling()
        {
            World w = SimTestUtil.Make("a",
                "##########",
                "#........#",
                "#*.111..>#",
                "##########");
            w.Invulnerable = true;
            SimTestUtil.Seconds(w, 0.8f, Right);
            Assert.That(w.Deaths, Is.Zero);
            Assert.That(w.Player.X, Is.GreaterThan(5f));
        }

        private static string Room(params string[] bottomRows)
        {
            // Pad to a whole screen (18 rows): empty walled rows on top.
            var rows = new System.Collections.Generic.List<string>();
            rows.Add(new string('#', 32));
            for (int i = 0; i < 18 - bottomRows.Length; i++) rows.Add("#" + new string('.', 30) + "#");
            for (int i = 1; i < bottomRows.Length; i++) rows.Add(bottomRows[i]);
            return "title: t\nstart: a\nscreen: 32x18\n---\n" + string.Join("\n", rows);
        }
    }
}
