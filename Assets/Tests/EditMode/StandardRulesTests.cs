using LetterPlatformer.Sim;
using NUnit.Framework;
using UnityEngine;
using static LetterPlatformer.Tests.SimTestUtil;

namespace LetterPlatformer.Tests
{
    /// <summary>
    /// The standard rules: shift pickups grow you, A is a turret that tips over to aim and shoots out of its tip
    /// (breaking cracked tiles and numbers), and shooting turns you back into a.
    /// </summary>
    public class StandardRulesTests
    {
        private static readonly PlayerInput Right = new PlayerInput { MoveX = 1f };
        private static readonly PlayerInput Left = new PlayerInput { MoveX = -1f };
        private static readonly PlayerInput ShiftKey = new PlayerInput { ShiftPressed = true };

        /// <summary>Hold right until A leans all the way over, then let it fall.</summary>
        private static void TipRight(World w)
        {
            Seconds(w, World.LeanSeconds + 0.1f, Right);
            Seconds(w, World.TipSeconds + 0.05f);
        }

        [Test]
        public void ShiftDoesNothingUntilYouCollectOne()
        {
            World w = MakeStandard("a",
                "##########",
                "#........#",
                "#*......>#",
                "##########");
            Settle(w);
            w.Step(ShiftKey);
            Assert.That(w.Player.Form.Glyph, Is.EqualTo('a'));
        }

        [Test]
        public void WalkingIntoAShiftGrowsYouAndUsesItUp()
        {
            World w = MakeStandard("a",
                "##########",
                "#........#",
                "#........#",
                "#*..!...>#",
                "##########");
            Seconds(w, 0.6f, Right);
            Assert.That(w.Player.Form.Glyph, Is.EqualTo('A'));
            Assert.That(w.Tile(4, 1), Is.EqualTo(TileType.Empty), "collected");
            Assert.That(w.Shifts, Is.EqualTo(1));
        }

        [Test]
        public void ASwallowsWalkingAndJumping()
        {
            World w = MakeStandard("A",
                "##########",
                "#........#",
                "#........#",
                "#...*...>#",
                "##########");
            Settle(w);
            float y = w.Player.Y;
            w.Step(new PlayerInput { JumpPressed = true, JumpHeld = true });
            Seconds(w, 0.3f, new PlayerInput { JumpHeld = true });
            Assert.That(w.Player.Y, Is.EqualTo(y).Within(0.01f), "A can't jump");
        }

        [Test]
        public void CollectingAShiftMidJumpDropsAStraightDownOntoCracks()
        {
            // a jumps right into the shift above the cracks; A appears and falls straight down, breaking them.
            World w = MakeStandard("a",
                "############",
                "#..........#",
                "#....!.....#",
                "#..........#",
                "#*.........#",
                "####+++#####",
                "#####......#",
                "#####.....>#",
                "############");
            Settle(w);
            float x0 = w.Player.X;
            // Walk right a little, then jump up into the pickup at (5, 6).
            for (int i = 0; i < 400 && w.Player.Form.Glyph == 'a'; i++)
            {
                bool jump = w.Player.X > 4.6f && w.Player.Grounded;
                w.Step(new PlayerInput { MoveX = w.Player.X < 5.5f ? 1f : 0f, JumpPressed = jump, JumpHeld = true });
            }
            Assert.That(w.Player.Form.Glyph, Is.EqualTo('A'), "collected mid-air");
            Assert.That(w.Player.VX, Is.EqualTo(0f), "no sideways drift");
            float xAtPickup = w.Player.X;
            Seconds(w, 1.5f, Right);
            Assert.That(w.Player.X, Is.EqualTo(xAtPickup).Within(0.01f), "straight down; A doesn't walk");
            Assert.That(w.Tile(5, 3), Is.EqualTo(TileType.Empty), "landed hard and broke the crack");
            Assert.That(w.Player.Y, Is.LessThan(3.5f), "fell through the floor it stood above");
            Assert.That(x0, Is.LessThan(xAtPickup));
        }

        [Test]
        public void ShootingUpBreaksTheCeilingAndMakesYouSmall()
        {
            World w = MakeStandard("A",
                "##########",
                "#........#",
                "####+#####",
                "#........#",
                "#...*...>#",
                "##########");
            Settle(w);
            w.Player.X = 4.5f; // under the crack
            w.Step(ShiftKey);
            Assert.That(w.Player.Form.Glyph, Is.EqualTo('a'), "shooting turns you back into a");
            Seconds(w, 0.3f);
            Assert.That(w.Tile(4, 3), Is.EqualTo(TileType.Empty), "the shot broke the crack");
            Assert.That(w.Shots.Count, Is.Zero, "and stopped");
        }

        [Test]
        public void LeftAndRightTipAOverAndItStaysDown()
        {
            World w = MakeStandard("A",
                "############",
                "#..........#",
                "#..........#",
                "#....*....>#",
                "############");
            Settle(w);
            float x = w.Player.X;
            Seconds(w, World.LeanSeconds * 0.5f, Right);
            Assert.That(w.Player.Lean, Is.GreaterThan(0.3f), "holding right leans it");
            Assert.That(w.Player.TipDir, Is.Zero, "but it hasn't gone yet");
            w.Step(ShiftKey);
            Assert.That(w.Player.Form.Glyph, Is.EqualTo('A'), "can't fire while leaning");
            Seconds(w, World.LeanSeconds, Right);
            Assert.That(w.Player.TipDir, Is.EqualTo(1), "held long enough: it falls");
            Seconds(w, World.TipSeconds * 0.4f);
            w.Step(ShiftKey);
            Assert.That(w.Player.Form.Glyph, Is.EqualTo('A'), "can't fire mid-fall");
            Seconds(w, World.TipSeconds * 0.7f);
            Assert.That(w.Player.Tilt, Is.EqualTo(1));
            Assert.That(w.Player.X, Is.EqualTo(x + 1.6f).Within(0.01f), "pivots on its right foot");
            Assert.That(w.Player.Box.Height, Is.EqualTo(1.4f).Within(0.01f), "lying on its side");
            Seconds(w, 0.3f, default);
            Seconds(w, 0.3f, Left);
            w.Step(new PlayerInput { JumpPressed = true, JumpHeld = true });
            Settle(w);
            Assert.That(w.Player.Tilt, Is.EqualTo(1), "can't get back up");
        }

        [Test]
        public void LettingGoOrPushingBackSteadiesIt()
        {
            World w = MakeStandard("A",
                "############",
                "#..........#",
                "#..........#",
                "#....*....>#",
                "############");
            Settle(w);
            Seconds(w, World.LeanSeconds * 0.7f, Right);
            Seconds(w, 0.5f);
            Assert.That(w.Player.Lean, Is.EqualTo(0f), "let go: it settles back up");
            Seconds(w, World.LeanSeconds * 0.7f, Right);
            Seconds(w, 0.25f, Left);
            Assert.That(w.Player.Lean, Is.LessThanOrEqualTo(0.01f), "pushing the other way steadies it");
            Seconds(w, World.LeanSeconds + 0.2f, Left);
            Assert.That(w.Player.TipDir, Is.EqualTo(-1), "and held, it goes that way instead");
        }

        [Test]
        public void GrowingPutsAExactlyOnThePickupWithNoMomentum()
        {
            World w = MakeStandard("a",
                "############",
                "#..........#",
                "#..........#",
                "#*....!...>#",
                "############");
            for (int i = 0; i < 300 && w.Player.Form.Glyph == 'a'; i++) w.Step(Right);
            Assert.That(w.Player.X, Is.EqualTo(6.5f), "centred on the pickup's cell, not wherever a was");
            Assert.That(w.Player.VX, Is.EqualTo(0f));
        }

        [Test]
        public void HoldingRightWhenYouGrowDoesntTipYouStraightOver()
        {
            World w = MakeStandard("a",
                "##########",
                "#........#",
                "#........#",
                "#*.!....>#",
                "##########");
            Seconds(w, 2f, Right);
            Assert.That(w.Player.Form.Glyph, Is.EqualTo('A'));
            Assert.That(w.Player.Tilt, Is.Zero, "tipping needs a fresh press");
            Assert.That(w.Player.TipDir, Is.Zero);
        }

        [Test]
        public void AWallRightNextToYouStopsTheTip()
        {
            World w = MakeStandard("A",
                "##########",
                "#........#",
                "#........#",
                "#....*+..#",
                "#.......>#",
                "##########");
            Settle(w);
            TipRight(w);
            Assert.That(w.Player.Tilt, Is.Zero, "the crack is in the way");
            Assert.That(w.Player.TipDir, Is.Zero, "it never starts");
        }

        [Test]
        public void TippedOverItShootsSidewaysThroughCracksAndNumbers()
        {
            World w = MakeStandard("A",
                "##############",
                "#............#",
                "#............#",
                "#..*.....+.1>#",
                "##############");
            Settle(w);
            TipRight(w);
            Settle(w);
            Assert.That(w.Player.Tilt, Is.EqualTo(1));
            w.Step(ShiftKey);
            Assert.That(w.Player.Form.Glyph, Is.EqualTo('a'));
            Seconds(w, 0.5f);
            Assert.That(w.Tile(9, 1), Is.EqualTo(TileType.Empty), "broke the crack");
            Assert.That(w.Hazards[0].Y, Is.GreaterThan(0f), "one shot, one block: the number is still there");
            w.PlacePlayer(6.5f, 1f, LetterForms.Get('A'));
            Settle(w);
            TipRight(w);
            Settle(w);
            w.Step(ShiftKey);
            Seconds(w, 0.5f);
            Assert.That(w.Hazards[0].Y, Is.LessThan(-50f), "the number is gone");
        }

        [Test]
        public void TippingOffALedgeFallsAndBreaksTheCrackBelow()
        {
            World w = MakeStandard("A",
                "############",
                "#..........#",
                "#..........#",
                "#.*........#",
                "####.......#",
                "####+++....#",
                "####.....>.#",
                "############");
            Settle(w);
            w.Player.X = 2.8f;
            TipRight(w);
            Assert.That(w.Player.Tilt, Is.EqualTo(1));
            Seconds(w, 1f);
            Assert.That(w.Tile(4, 2) == TileType.Empty || w.Tile(5, 2) == TileType.Empty, "it toppled off the ledge and broke the cracks");
        }

        [Test]
        public void AShiftWindsZUpAndItStaysWoundUntilShift()
        {
            World w = MakeStandard("z",
                "############",
                "#..........#",
                "#..........#",
                "#..........#",
                "#..........#",
                "#..........#",
                "#....&.....#",
                "#...._.....#",   // the crate sits on a one-way bridge, above head height
                "#*.!......>#",
                "############");
            Seconds(w, 0.25f, Right); // collect the shift at x=3
            Assert.That(w.Player.Form.Wound, "wound up");
            Assert.That(w.Player.Box.Height, Is.LessThan(0.5f), "squat while wound");
            for (int i = 0; i < 120 && w.Player.X < 5.5f; i++) w.Step(Right);
            Seconds(w, 3f);
            Assert.That(w.Player.Form.Wound, "no timer: it waits for Shift");
            w.Step(ShiftKey);
            Assert.That(w.Player.Form.Glyph, Is.EqualTo('Z'), "snapped open");
            float peak = 0f;
            for (int i = 0; i < 30; i++) { w.Step(default); peak = Mathf.Max(peak, w.Crates[0].Y); }
            Assert.That(peak, Is.GreaterThan(5f), "the crate was fired upwards");
            Seconds(w, World.SpringHoldSeconds);
            Assert.That(w.Player.Form.Glyph, Is.EqualTo('z'), "deflated back into z");
            Assert.That(w.Player.Form.Wound, Is.False, "and the spring is spent");
        }

        [Test]
        public void OnlyAWoundZFitsUnderALowCeiling()
        {
            string[] map =
            {
                "############",
                "#..........#",
                "#..........#",
                "#*..!.=...>#",
                "############",
            };
            World plain = MakeStandard("z", map[0], map[1], map[2], map[3].Replace('!', '.'), map[4]);
            Seconds(plain, 1.5f, Right);
            Assert.That(plain.Player.X, Is.LessThan(6f), "a normal z doesn't fit under =");
            World wound = MakeStandard("z", map);
            Seconds(wound, 1.5f, Right);
            Assert.That(wound.Player.Form.Wound);
            Assert.That(wound.Player.X, Is.GreaterThan(7f), "a wound z slides under it");

            // Shift under the low ceiling: no room to snap, so it stays wound.
            World stuck = MakeStandard("z", map);
            for (int i = 0; i < 200 && stuck.Player.X < 6.5f; i++) stuck.Step(Right);
            Assert.That(stuck.Player.X, Is.InRange(6f, 7f), "under the low ceiling");
            stuck.Step(ShiftKey);
            Assert.That(stuck.Player.Form.Wound, "no room: still wound");
        }

        [Test]
        public void TheSnapSquishesANumberAgainstTheRoof()
        {
            World w = MakeStandard("z",
                "##########",
                "#........#",   // a roof close above the number's walkway
                "#....7...#",
                "#________#",
                "#*!.....>#",
                "##########");
            Seconds(w, 0.2f, Right);
            Assert.That(w.Player.Form.Wound);
            // Wait for the number walking on the bridge to pass overhead, then let go.
            for (int i = 0; i < 600 && Mathf.Abs(w.Hazards[0].X + Hazard.Size * 0.5f - w.Player.X) > 0.3f; i++) w.Step(default);
            w.Step(ShiftKey);
            Assert.That(w.Player.Form.Glyph, Is.EqualTo('Z'));
            Assert.That(w.Hazards[0].Y, Is.LessThan(-50f), "squished against the roof");
            Assert.That(w.Deaths, Is.Zero);
        }

        [Test]
        public void WithNoRoofTheNumberIsFlungInstead()
        {
            World w = MakeStandard("z",
                "##########",
                "#........#",
                "#........#",
                "#........#",
                "#........#",
                "#....7...#",
                "#________#",
                "#*!.....>#",
                "##########");
            Seconds(w, 0.2f, Right);
            for (int i = 0; i < 600 && Mathf.Abs(w.Hazards[0].X + Hazard.Size * 0.5f - w.Player.X) > 0.3f; i++) w.Step(default);
            w.Step(ShiftKey);
            Assert.That(w.Hazards[0].Y, Is.GreaterThan(3f), "thrown up, not squished");
        }

        [Test]
        public void ANumberRidingACrateIsSquishedWhenTheSpringFiresTheCrate()
        {
            World w = MakeStandard("z",
                "############",
                "#..........#",   // roof
                "#...7......#",
                "#.&&&&&&&&.#",   // a hallway floor of crates...
                "#.________.#",   // ...resting on one-way bridges
                "#*!.......>#",
                "############");
            Seconds(w, 0.2f, Right);
            Assert.That(w.Player.Form.Wound);
            for (int i = 0; i < 600 && Mathf.Abs(w.Hazards[0].X + Hazard.Size * 0.5f - w.Player.X) > 0.3f; i++) w.Step(default);
            int crate = Mathf.FloorToInt(w.Player.X) - 2;
            w.Step(ShiftKey);
            Assert.That(w.Player.Form.Glyph, Is.EqualTo('Z'));
            Assert.That(w.Hazards[0].Y, Is.LessThan(-50f), "squished between the crate and the roof");
            Seconds(w, 2f);
            Assert.That(w.Crates[crate].Y, Is.EqualTo(3f).Within(0.01f), "the crate fell back into place");
        }

        [Test]
        public void AShotKnocksACrateASetDistance()
        {
            World w = MakeStandard("A",
                "################",
                "#..............#",
                "#..............#",
                "#..*....&.....>#",
                "################");
            Settle(w);
            TipRight(w);
            Settle(w);
            w.Step(ShiftKey);
            Seconds(w, 1f);
            Assert.That(w.Crates[0].X, Is.EqualTo(8f + World.CrateKnock).Within(0.01f), "slid exactly the knock distance");

            World up = MakeStandard("A",
                "##########",
                "#........#",
                "#........#",
                "#........#",
                "#...&....#",
                "#..._....#",
                "#........#",
                "#...*...>#",
                "##########");
            Settle(up);
            up.Player.X = 4.5f;
            float peak = 0f;
            up.Step(ShiftKey);
            for (int i = 0; i < 90; i++) { up.Step(default); peak = Mathf.Max(peak, up.Crates[0].Y); }
            Assert.That(peak, Is.EqualTo(4f + World.CrateKnock).Within(0.15f), "popped up the knock distance");
            Assert.That(up.Crates[0].Y, Is.EqualTo(4f).Within(0.01f), "and fell back onto its shelf");
        }

        [Test]
        public void AChargerWaitsUntilItSeesYouThenRuns()
        {
            World w = MakeStandard("a",
                "################",
                "#..............#",
                "#..#...........#",
                "#9.#......*...>#",
                "################");
            Settle(w);
            float x0 = w.Hazards[0].X;
            Seconds(w, 1f);
            Assert.That(w.Hazards[0].X, Is.EqualTo(x0), "a wall between: it can't see you");

            World open = MakeStandard("a",
                "################",
                "#..............#",
                "#..............#",
                "#9........*...>#",
                "################");
            Settle(open);
            float start = open.Hazards[0].X;
            Seconds(open, 0.5f);
            Assert.That(open.Hazards[0].X, Is.GreaterThan(start + 1f), "it saw you and charged");
        }

        [Test]
        public void WiredPlatesOnlyOpenTheirOwnDoors()
        {
            World w = Make("O",
                "#>..........#",
                "#...........#",
                "#...........#",
                "#.*.-...|.|.#",
                "#############");
            // fresh world with wiring: plate (4,1) + door (8,1) on wire 1; door (10,1) unwired
            w = new World(LevelParser.Parse("t", "start: O\nwire 1: 4 1, 8 1\n---\n" + string.Join("\n", new[]
            {
                "#>..........#",
                "#...........#",
                "#...........#",
                "#.*.-...|.|.#",
                "#############",
            }), requireWholeScreens: false));
            Settle(w);
            w.PlacePlayer(4.5f, 1f, LetterForms.Get('O'));
            Settle(w);
            Assert.That(w.DoorOpenAt(8, 1), "its door opens");
            Assert.That(w.DoorOpenAt(10, 1), Is.False, "the other door isn't on that wire");
        }
    }
}
