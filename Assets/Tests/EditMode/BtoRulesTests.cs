using System.Linq;
using LetterPlatformer.Sim;
using NUnit.Framework;
using static LetterPlatformer.Tests.SimTestUtil;

namespace LetterPlatformer.Tests
{
    /// <summary>b/B (knocks out one number, then shrinks), t/T (glides), o/O (rolls until stopped).</summary>
    public class BtoRulesTests
    {
        private static readonly PlayerInput Right = new PlayerInput { MoveX = 1f };
        private static readonly PlayerInput Left = new PlayerInput { MoveX = -1f };
        private static readonly PlayerInput ShiftKey = new PlayerInput { ShiftPressed = true };

        [Test]
        public void BKnocksOutOneNumberAndShrinksBackToB()
        {
            World w = Make("B",
                "############",
                "#..........#",
                "#..........#",
                "#*...1..1.>#",
                "############");
            Settle(w);
            while (w.Player.Form.Glyph == 'B' && w.StepCount < 600) w.Step(Right);
            Assert.That(w.Player.Form.Glyph, Is.EqualTo('b'));
            Assert.That(w.Deaths, Is.EqualTo(0));
            Assert.That(w.Hazards.Count(h => h.Y > -50f), Is.EqualTo(1), "one number left");
            Seconds(w, 2f, Right);
            Assert.That(w.Deaths, Is.EqualTo(1), "little b can't fight");
        }

        [Test]
        public void BPushesCratesAndHoldsPlates()
        {
            World w = Make("B",
                "############",
                "#..........#",
                "#..........#",
                "#*.&..-..|>#",
                "############");
            Settle(w);
            Seconds(w, 1.2f, Right);
            Assert.That(w.Crates[0].X, Is.GreaterThan(4f));
            Assert.That(w.Player.Form.Glyph, Is.EqualTo('B'));
        }

        [Test]
        public void BGrowsFromAShift()
        {
            World w = Make("b",
                "##########",
                "#........#",
                "#........#",
                "#*..!...>#",
                "##########");
            Seconds(w, 0.6f, Right);
            Assert.That(w.Player.Form.Glyph, Is.EqualTo('B'));
        }

        [Test]
        public void TAlwaysGlides()
        {
            string[] map =
            {
                "####################",
                "#..................#",
                "#..................#",
                "#..................#",
                "#..................#",
                "#..................#",
                "#*.................#",
                "###................#",
                "#..................#",
                "#..................#",
                "#.................>#",
                "####################",
            };
            float Land(bool hold)
            {
                World w = Make("T", map);
                Settle(w);
                var input = new PlayerInput { MoveX = 1f, JumpHeld = hold };
                while (w.Player.X < 3.5f) w.Step(input);
                for (int i = 0; i < 600 && !(w.Player.Grounded && w.Player.Y < 2f); i++) w.Step(input);
                return w.Player.X;
            }
            // T always glides, held or not.
            float drop = Land(false), glide = Land(true);
            Assert.That(drop, Is.GreaterThan(14f), $"drop {drop}");
            Assert.That(glide, Is.EqualTo(drop).Within(0.01f));
        }

        [Test]
        public void TGetsOneJumpThenLandsAsLittleT()
        {
            World w = Make("t",
                "############",
                "#..........#",
                "#..........#",
                "#..........#",
                "#*.!......>#",
                "############");
            while (w.Player.Form.Glyph != 'T' && w.StepCount < 120) w.Step(Right);
            Assert.That(w.Player.Form.Glyph, Is.EqualTo('T'));
            Seconds(w, 0.3f);
            Assert.That(w.Player.Form.Glyph, Is.EqualTo('T'), "standing still keeps T");
            w.Step(new PlayerInput { JumpPressed = true, JumpHeld = true });
            Seconds(w, 0.2f, new PlayerInput { JumpHeld = true });
            Assert.That(w.Player.Grounded, Is.False);
            Assert.That(w.Player.Form.Glyph, Is.EqualTo('T'), "still T in the air");
            Seconds(w, 2f);
            Assert.That(w.Player.Grounded, Is.True);
            Assert.That(w.Player.Form.Glyph, Is.EqualTo('t'), "landing shrinks it");
        }

        [Test]
        public void ORollsUntilAWallAndIgnoresTheKeysOnTheWay()
        {
            World w = Make("O",
                "##############",
                "#>...........#",
                "#............#",
                "#*...........#",
                "##############");
            Settle(w);
            w.Step(Right);
            Seconds(w, 0.3f, Left); // steering does nothing mid-roll
            Assert.That(w.Player.RollDir, Is.EqualTo(1));
            Seconds(w, 2f);
            Assert.That(w.Player.X, Is.EqualTo(13f - 0.8f).Within(0.05f));
            Assert.That(w.Player.RollDir, Is.EqualTo(0));
            Seconds(w, 3f, Left);
            Assert.That(w.Player.X, Is.EqualTo(1f + 0.8f).Within(0.05f), "rolls back");
        }

        [Test]
        public void RollingOFlattensNumbersBurstsCracksAndCrossesOneTileGaps()
        {
            World w = Make("O",
                "################",
                "#>.............#",
                "#..............#",
                "#*...1.+.......#",
                "#####.##########",
                "################");
            Settle(w);
            w.Step(Right);
            Seconds(w, 3f);
            Assert.That(w.Deaths, Is.EqualTo(0));
            Assert.That(w.Tile(7, 2), Is.EqualTo(TileType.Empty));
            Assert.That(w.Player.X, Is.GreaterThan(13f));
            Assert.That(w.Player.Y, Is.EqualTo(2f).Within(0.01f));
        }

        [Test]
        public void ShiftShrinksOBackToOWhereItIs()
        {
            World w = Make("O",
                "##############",
                "#>...........#",
                "#............#",
                "#*...........#",
                "##############");
            Settle(w);
            w.Step(Right);
            Seconds(w, 0.5f);
            w.Step(ShiftKey);
            float x = w.Player.X;
            Assert.That(w.Player.Form.Glyph, Is.EqualTo('o'));
            Seconds(w, 0.5f);
            Assert.That(w.Player.X, Is.EqualTo(x).Within(0.05f));
        }

        [Test]
        public void OPushesACrateUntilItJams()
        {
            World w = Make("O",
                "##############",
                "#>...........#",
                "#............#",
                "#*...&.......#",
                "##############");
            Settle(w);
            w.Step(Right);
            Seconds(w, 3f);
            Assert.That(w.Crates[0].X, Is.EqualTo(12f).Within(0.05f));
            Assert.That(w.Player.RollDir, Is.EqualTo(0));
        }
    }
}
