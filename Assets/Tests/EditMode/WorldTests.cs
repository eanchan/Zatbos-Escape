using System.Linq;
using LetterPlatformer.Sim;
using NUnit.Framework;
using static LetterPlatformer.Tests.SimTestUtil;

namespace LetterPlatformer.Tests
{
    public class WorldTests
    {
        private static readonly PlayerInput Right = new PlayerInput { MoveX = 1f };
        private static readonly PlayerInput Left = new PlayerInput { MoveX = -1f };

        private static readonly string[] Room =
        {
            "#>#########",
            "#.........#",
            "#.........#",
            "#.........#",
            "#.........#",
            "#.........#",
            "#....*....#",
            "###########",
        };

        [Test]
        public void SmallAJumpsAndBigADoesnt()
        {
            float a = MeasureJump(Make("a", Room));
            float big = MeasureJump(Make("A", Room));
            Assert.That(a, Is.InRange(3.1f, 3.5f));
            Assert.That(big, Is.LessThan(0.01f), "A is a turret: no jumping");
        }

        [Test]
        public void ReleasingJumpEarlyCutsTheJump()
        {
            World w = Make("a", Room);
            Settle(w);
            float y0 = w.Player.Y, peak = y0;
            w.Step(new PlayerInput { JumpPressed = true, JumpHeld = true });
            for (int i = 0; i < 90; i++)
            {
                w.Step(new PlayerInput { JumpHeld = i < 4 });
                peak = System.Math.Max(peak, w.Player.Y);
            }
            Assert.That(peak - y0, Is.LessThan(2f));
        }

        [Test]
        public void CoyoteTimeAllowsAJumpJustAfterWalkingOffALedge()
        {
            World w = Make("a",
                "#>###############",
                "#...............#",
                "#...............#",
                "#...............#",
                "#*..............#",
                "######..........#",
                "######..........#",
                "#################");
            Settle(w);
            while (w.Player.X < 6.9f) w.Step(Right);
            Assert.That(w.Player.Grounded, Is.False);
            w.Step(new PlayerInput { MoveX = 1f, JumpPressed = true, JumpHeld = true });
            Assert.That(w.Player.VY, Is.GreaterThan(5f));
        }

        private static readonly string[] Tunnel =
        {
            "#>############",
            "#............#",
            "#............#",
            "#.....########",
            "#.*..........#",
            "##############",
        };

        [Test]
        public void SmallAFitsAOneTileGapThatBigOCannot()
        {
            World small = Make("a", Tunnel);
            Seconds(small, 2f, Right);
            Assert.That(small.Player.X, Is.GreaterThan(12f));

            World big = Make("O", Tunnel);
            Seconds(big, 2f, Right);
            Assert.That(big.Player.X, Is.LessThan(6f));
        }

        [Test]
        public void GrowingUnderSolidIsBlocked()
        {
            World w = Make("a", Tunnel);
            Seconds(w, 1f, Right);
            Assert.That(w.Player.X, Is.GreaterThan(7f));
            w.DrainEvents();
            Shift(w);
            Assert.That(w.Player.Form.Glyph, Is.EqualTo('a'));
            Assert.That(w.Shifts, Is.EqualTo(0));
            Assert.That(w.DrainEvents().Any(e => e.Type == SimEventType.ShiftBlocked));
        }

        [Test]
        public void GrowingLiftsACrateAbove()
        {
            World w = Make("a",
                "#>.......#",
                "#........#",
                "#........#",
                "#...&....#",
                "#...*....#",
                "##########");
            Settle(w);
            Assert.That(w.Crates[0].Y, Is.EqualTo(1.7f).Within(0.01f), "crate rests on a's head");
            Shift(w);
            Assert.That(w.Player.Form.Glyph, Is.EqualTo('A'));
            Assert.That(w.Crates[0].Y, Is.EqualTo(2.8f).Within(0.01f));
        }

        [Test]
        public void GrowingIsBlockedWhenTheCrateAboveHasNoRoom()
        {
            World w = Make("a",
                "#>###....#",
                "#...&....#",
                "#...*....#",
                "##########");
            Settle(w);
            Shift(w);
            Assert.That(w.Player.Form.Glyph, Is.EqualTo('a'));
        }

        [Test]
        public void GrowingBreaksCrackedTilesAboveAndNudgesOffTheWall()
        {
            World w = Make("a",
                "#>.......#",
                "#........#",
                "#+++++++.#",
                "#*.......#",
                "##########");
            Settle(w);
            Shift(w);
            Assert.That(w.Player.Form.Glyph, Is.EqualTo('A'));
            Assert.That(w.Tile(1, 2), Is.EqualTo(TileType.Empty));
            Assert.That(w.Tile(2, 2), Is.EqualTo(TileType.Empty));
            Assert.That(w.Tile(4, 2), Is.EqualTo(TileType.Cracked));
            Assert.That(w.Player.Box.MinX, Is.GreaterThanOrEqualTo(1f - 0.001f));
        }

        [Test]
        public void ShrinkingAlwaysFits()
        {
            World w = Make("A", Room);
            Settle(w);
            Shift(w);
            Assert.That(w.Player.Form.Glyph, Is.EqualTo('a'));
        }

        private static readonly string[] CrackedFloor =
        {
            "#>.......#",
            "#........#",
            "#........#",
            "#...*....#",
            "#++++++++#",
            "#........#",
            "##########",
        };

        [Test]
        public void HeavyLandingHardBreaksCrackedFloorButStandingDoesNot()
        {
            World w = Make("O", CrackedFloor);
            Seconds(w, 1f);
            Assert.That(w.Tile(4, 2), Is.EqualTo(TileType.Cracked), "standing is fine");
            w.Step(new PlayerInput { JumpPressed = true, JumpHeld = true });
            Seconds(w, 1f, new PlayerInput { JumpHeld = true });
            Assert.That(w.Tile(4, 2), Is.EqualTo(TileType.Empty));
            Assert.That(w.Player.Y, Is.LessThan(2f), "fell through");
        }

        [Test]
        public void SmallALandingNeverBreaksCrackedFloor()
        {
            World w = Make("a", CrackedFloor);
            Settle(w);
            w.Step(new PlayerInput { JumpPressed = true, JumpHeld = true });
            Seconds(w, 1.5f, new PlayerInput { JumpHeld = true });
            Assert.That(w.Tile(4, 2), Is.EqualTo(TileType.Cracked));
        }

        private static readonly string[] CrateRoom =
        {
            "#>.........#",
            "#..........#",
            "#..........#",
            "#.*..&.....#",
            "############",
        };

        [Test]
        public void OnlyHeavyLettersPushCrates()
        {
            World small = Make("a", CrateRoom);
            Seconds(small, 1.5f, Right);
            Assert.That(small.Crates[0].X, Is.EqualTo(5f).Within(0.001f));

            World big = Make("O", CrateRoom);
            Seconds(big, 1.5f, Right);
            Assert.That(big.Crates[0].X, Is.GreaterThan(7f));
        }

        [Test]
        public void SpringsLaunchLightLettersOnly()
        {
            string[] map =
            {
                "#>.........#",
                "#..........#",
                "#..........#",
                "#..........#",
                "#..........#",
                "#..........#",
                "#..........#",
                "#..........#",
                "#.*.\"......#",
                "############",
            };
            float Peak(World w)
            {
                float peak = 0f;
                for (int i = 0; i < 90; i++)
                {
                    w.Step(new PlayerInput { MoveX = w.Player.X < 4.5f ? 1f : 0f });
                    peak = System.Math.Max(peak, w.Player.Y);
                }
                return peak;
            }
            Assert.That(Peak(Make("a", map)), Is.GreaterThan(6f));
            Assert.That(Peak(Make("O", map)), Is.LessThan(2f));
        }

        [Test]
        public void UpdraftsLiftLightLettersOnly()
        {
            string[] map =
            {
                "#>.......#",
                "#...^^^..#",
                "#...^^^..#",
                "#...^^^..#",
                "#...^^^..#",
                "#...^^^..#",
                "#.*.^^^..#",
                "##########",
            };
            void WalkIn(World w)
            {
                while (w.Player.X < 4.5f && w.StepCount < 200) w.Step(Right);
                Seconds(w, 1.5f);
            }
            World small = Make("a", map);
            WalkIn(small);
            Assert.That(small.Player.Y, Is.GreaterThan(4f));
            World big = Make("O", map);
            WalkIn(big);
            Assert.That(big.Player.Y, Is.EqualTo(1f).Within(0.01f));
        }

        [Test]
        public void PlatesOpenDoorsWhileHeldByHeavyLettersOrCrates()
        {
            string[] map =
            {
                "#>.........#",
                "#..........#",
                "#..........#",
                "#.*.-..|...#",
                "############",
            };
            World w = Make("O", map);
            Settle(w);
            Assert.That(w.DoorsOpen, Is.False);
            w.PlacePlayer(4.5f, 1f, LetterForms.Get('O')); // O rolls: put it right on the plate
            Settle(w);
            Assert.That(w.DoorsOpen, Is.True);
            w.PlacePlayer(2.5f, 1f, LetterForms.Get('O'));
            Settle(w);
            Assert.That(w.DoorsOpen, Is.False, "stepping off closes the door");

            World light = Make("a", map);
            while (light.Player.X < 4.5f) light.Step(Right);
            Settle(light);
            Assert.That(light.DoorsOpen, Is.False, "a is too light for plates");
        }

        [Test]
        public void HazardsKillAndRespawnAtTheCheckpoint()
        {
            World w = Make("a",
                "#>........#",
                "#.........#",
                "#.*....1..#",
                "###########");
            Settle(w);
            float startX = w.Player.X;
            while (w.Deaths == 0 && w.StepCount < 300) w.Step(Right);
            Assert.That(w.Deaths, Is.EqualTo(1));
            Seconds(w, World.DeathFreeze + 0.1f);
            Assert.That(w.Dead, Is.False);
            Assert.That(w.Player.X, Is.EqualTo(startX).Within(0.01f));
        }

        [Test]
        public void DyingRestoresBrokenTilesAndCrates()
        {
            World w = Make("O",
                "#>........#",
                "#.........#",
                "#....*....#",
                "#+++++++++#",
                "#111111111#",
                "###########");
            Settle(w);
            w.Step(new PlayerInput { JumpPressed = true, JumpHeld = true });
            Seconds(w, 1f, new PlayerInput { JumpHeld = true });
            Assert.That(w.Deaths, Is.EqualTo(1));
            Seconds(w, World.DeathFreeze + 0.1f);
            Assert.That(w.Tile(5, 2), Is.EqualTo(TileType.Cracked));
            Assert.That(w.Player.Form.Glyph, Is.EqualTo('O'));
        }

        [Test]
        public void RestartRestoresTheScreen()
        {
            World w = Make("O", CrateRoom);
            Seconds(w, 1.5f, Right);
            Assert.That(w.Crates[0].X, Is.GreaterThan(6f));
            w.Step(new PlayerInput { RestartPressed = true });
            Assert.That(w.Crates[0].X, Is.EqualTo(5f).Within(0.001f));
            Assert.That(w.Deaths, Is.EqualTo(0));
        }

        [Test]
        public void EnteringANewScreenMovesTheCheckpointThere()
        {
            string wall = new string('#', 64);
            string empty = "#" + new string('.', 62) + "#";
            var rows = new System.Collections.Generic.List<string> { "#>" + new string('#', 62) };
            for (int i = 0; i < 15; i++) rows.Add(empty);
            rows.Add("#.*" + new string('.', 49) + "1" + new string('.', 10) + "#");
            rows.Add(wall);
            World w = Make("a", rows.ToArray());
            Settle(w);
            while (w.Player.X < 36f) w.Step(Right);
            Settle(w);
            Assert.That(w.Screen.x, Is.EqualTo(1));
            Assert.That(w.Checkpoint.x, Is.GreaterThan(32f));
            while (w.Deaths == 0 && w.StepCount < 5000) w.Step(Right);
            Seconds(w, World.DeathFreeze + 0.1f);
            Assert.That(w.Player.X, Is.GreaterThan(32f), "respawned in the new screen");
        }

        [Test]
        public void StationsSwapTheLetterAndKeepTheCase()
        {
            string[] map =
            {
                "#>.........#",
                "#..........#",
                "#..........#",
                "#.*..o..a..#",
                "############",
            };
            World small = Make("a", map);
            for (int i = 0; i < 300 && small.Player.X < 6f; i++) small.Step(Right);
            Assert.That(small.Player.Form.Glyph, Is.EqualTo('o'));
            Assert.That(small.Shifts, Is.EqualTo(0), "stations aren't shifts");
            Shift(small);
            Assert.That(small.Player.Form.Glyph, Is.EqualTo('O'));

            World big = Make("O", map);
            Seconds(big, 3f, Right);
            Assert.That(big.Player.Form.Glyph, Is.EqualTo('A'), "O through the a station is A: the case is kept");
        }

        [Test]
        public void SmallOBouncesAfterAFallUnlessHoldingDown()
        {
            string[] map =
            {
                "#>.......#",
                "#...*....#",
                "#........#",
                "#........#",
                "#........#",
                "#........#",
                "#........#",
                "##########",
            };
            World w = Make("o", map);
            Seconds(w, 1f);
            Assert.That(w.DrainEvents().Any(e => e.Type == SimEventType.Bounce));

            World held = Make("o", map);
            Seconds(held, 1f, new PlayerInput { Down = true });
            Assert.That(held.DrainEvents().Any(e => e.Type == SimEventType.Bounce), Is.False);
            Assert.That(held.Player.Grounded);
        }

        [Test]
        public void BigORollsThroughCrackedWallsAtSpeed()
        {
            World w = Make("O",
                "#>.................#",
                "#..................#",
                "#..................#",
                "#.*...........+....#",
                "####################");
            Seconds(w, 3f, Right);
            Assert.That(w.Tile(14, 1), Is.EqualTo(TileType.Empty));
            Assert.That(w.Player.X, Is.GreaterThan(15f));
        }

        [Test]
        public void BridgesAreOneWayAndDownDropsThrough()
        {
            World w = Make("a",
                "#>.......#",
                "#........#",
                "#........#",
                "#________#",
                "#........#",
                "#...*....#",
                "##########");
            Settle(w);
            w.Step(new PlayerInput { JumpPressed = true, JumpHeld = true });
            Seconds(w, 1.5f, new PlayerInput { JumpHeld = true });
            Assert.That(w.Player.Y, Is.EqualTo(4f).Within(0.01f), "landed on the bridge from below");
            Seconds(w, 0.5f, new PlayerInput { Down = true });
            Assert.That(w.Player.Y, Is.EqualTo(1f).Within(0.01f), "dropped back through");
        }

        [Test]
        public void LightLettersFloatInWaterAndHeavyOnesSink()
        {
            string[] map =
            {
                "#>.......#",
                "#........#",
                "#...*....#",
                "#~~~~~~~~#",
                "#~~~~~~~~#",
                "#~~~~~~~~#",
                "#~~~~~~~~#",
                "##########",
            };
            World small = Make("a", map);
            Seconds(small, 3f);
            Assert.That(small.Player.Center.y, Is.InRange(3.5f, 5.5f), "bobbing at the surface");
            World big = Make("O", map);
            Seconds(big, 3f);
            Assert.That(big.Player.Y, Is.EqualTo(1f).Within(0.01f), "on the bottom");
        }

        [Test]
        public void ReachingTheExitCompletesAndFreezesTheClock()
        {
            World w = Make("a",
                "##########",
                "#........#",
                "#.*....>.#",
                "##########");
            Seconds(w, 2f, Right);
            Assert.That(w.Completed);
            float t = w.Elapsed;
            Seconds(w, 1f, Right);
            Assert.That(w.Elapsed, Is.EqualTo(t));
        }

        [Test]
        public void FallingOutOfTheLevelKills()
        {
            World w = Make("a",
                "#>.......#",
                "#........#",
                "#.*.......",
                "###.......");
            Seconds(w, 2f, Right);
            Assert.That(w.Deaths, Is.GreaterThanOrEqualTo(1));
        }
    }
}
