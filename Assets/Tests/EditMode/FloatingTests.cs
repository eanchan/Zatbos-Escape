using LetterPlatformer.Sim;
using NUnit.Framework;
using UnityEngine;
using static LetterPlatformer.Tests.SimTestUtil;

namespace LetterPlatformer.Tests
{
    /// <summary>Water and updrafts hold crates and light letters steady (no bobbing); crates block updrafts.</summary>
    public class FloatingTests
    {
        private static float Spread(System.Func<float> sample, World w, float seconds)
        {
            float lo = float.MaxValue, hi = float.MinValue;
            for (int i = 0; i < (int)(seconds / World.Dt); i++)
            {
                w.Step(default);
                float v = sample();
                lo = Mathf.Min(lo, v);
                hi = Mathf.Max(hi, v);
            }
            return hi - lo;
        }

        private static readonly string[] Pool =
        {
            "##########",
            "#........#",
            "#........#",
            "#........#",
            "#........#",
            "#........#",
            "#*...&...#",
            "#~~~~~~~~#",
            "#~~~~~~~~#",
            "#~~~~~~~>#",
            "##########",
        };

        [Test]
        public void ACrateFloatsStillInWater()
        {
            World w = Make("a", Pool);
            Seconds(w, 3f);
            Assert.That(Spread(() => w.Crates[0].Y, w, 2f), Is.LessThan(0.01f), "no bobbing");
            Assert.That(w.Crates[0].Y + 0.5f, Is.EqualTo(4f - World.CrateSink).Within(0.02f), "centre under the surface");
        }

        [Test]
        public void ASmallLetterStandsOnAFloatingCrate()
        {
            World w = Make("a", Pool);
            Seconds(w, 3f);
            w.PlacePlayer(w.Crates[0].X + 0.5f, w.Crates[0].Y + 1f, LetterForms.Get('a'), checkpoint: false);
            Seconds(w, 3f);
            Assert.That(w.Player.Y, Is.EqualTo(w.Crates[0].Y + 1f).Within(0.02f), "still on top");
            Assert.That(w.Player.Grounded);
        }

        [Test]
        public void FromTheWaterYouOnlySwimJumpButAFloatingCrateGivesAFullJump()
        {
            float Peak(World w)
            {
                float y0 = w.Player.Y, peak = y0;
                w.Step(new PlayerInput { JumpPressed = true, JumpHeld = true });
                for (int i = 0; i < 60; i++) { w.Step(new PlayerInput { JumpHeld = true }); peak = Mathf.Max(peak, w.Player.Y); }
                return peak - y0;
            }
            World swim = Make("a", Pool);
            swim.PlacePlayer(2.5f, 2f, LetterForms.Get('a'), checkpoint: false);
            Seconds(swim, 2f);
            World raft = Make("a", Pool);
            Seconds(raft, 3f);
            raft.PlacePlayer(raft.Crates[0].X + 0.5f, raft.Crates[0].Y + 1f, LetterForms.Get('a'), checkpoint: false);
            Seconds(raft, 1f);
            Assert.That(Peak(swim), Is.LessThan(2.2f), "a swim-jump");
            Assert.That(Peak(raft), Is.GreaterThan(3.1f), "a full jump off the crate");
        }

        [Test]
        public void ABigLetterSinksAFloatingCrate()
        {
            World w = Make("a", Pool);
            Seconds(w, 3f);
            float floatY = w.Crates[0].Y;
            w.PlacePlayer(w.Crates[0].X + 0.5f, w.Crates[0].Y + 1f, LetterForms.Get('A'), checkpoint: false);
            Seconds(w, 3f);
            Assert.That(w.Crates[0].Y, Is.LessThan(floatY - 1f), "the crate went under");
            Assert.That(w.Crates[0].Y, Is.EqualTo(1f).Within(0.02f), "to the bottom");
        }

        private static readonly string[] Shaft =
        {
            "##########",
            "#........#",
            "#........#",
            "#........#",
            "#...^....#",
            "#...^....#",
            "#...^....#",
            "#*.......#",
            "#.......>#",
            "##########",
        };

        [Test]
        public void ALightLetterHoversStillOnTopOfAnUpdraft()
        {
            World w = Make("a", Shaft);
            w.PlacePlayer(4.5f, 4f, LetterForms.Get('a'), checkpoint: false);
            Seconds(w, 2f);
            Assert.That(w.Player.Y, Is.EqualTo(6f).Within(0.02f), "resting on top of the column");
            Assert.That(Spread(() => w.Player.Y, w, 2f), Is.LessThan(0.01f), "no bobbing");
            w.Step(new PlayerInput { JumpPressed = true, JumpHeld = true });
            Seconds(w, 0.15f, new PlayerInput { JumpHeld = true });
            Assert.That(w.Player.Y, Is.GreaterThan(6.5f), "you can jump off it");
        }

        [Test]
        public void ACrateDroppedIntoAnUpdraftHoversOnTop()
        {
            World w = Make("a", new[]
            {
                "##########",
                "#........#",
                "#...&....#",
                "#........#",
                "#........#",
                "#...^....#",
                "#...^....#",
                "#*..^....#",
                "#.......>#",
                "##########",
            });
            Seconds(w, 3f);
            Assert.That(w.Crates[0].Y, Is.EqualTo(5f).Within(0.02f), "hovers on top of the column");
            Assert.That(Spread(() => w.Crates[0].Y, w, 1f), Is.LessThan(0.01f));
        }

        [Test]
        public void ACrateOnAnUpdraftsBasePlugsIt()
        {
            World w = Make("a", new[]
            {
                "##########",
                "#........#",
                "#........#",
                "#...^....#",
                "#...^....#",
                "#...^....#",
                "#*..&....#",
                "#...#...>#",   // the crate sits on a block, right under the column
                "##########",
            });
            Settle(w);
            Assert.That(w.UpdraftActive(4, 4), Is.False, "the crate under the column stops the air");
            w.PlacePlayer(4.5f, 4f, LetterForms.Get('a'), checkpoint: false);
            Seconds(w, 1f);
            Assert.That(w.Player.Y, Is.EqualTo(3f).Within(0.02f), "nothing lifts you: you drop onto the crate");
        }

        [Test]
        public void AWoundZOnlySquatsDown()
        {
            Assert.That(LetterForms.ZWound.Width, Is.EqualTo(LetterForms.Get('z').Width), "same width as z");
            Assert.That(LetterForms.ZWound.Height, Is.LessThan(LetterForms.Get('z').Height));
        }
    }
}
