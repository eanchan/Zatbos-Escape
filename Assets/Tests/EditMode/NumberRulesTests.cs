using LetterPlatformer.Sim;
using NUnit.Framework;
using static LetterPlatformer.Tests.SimTestUtil;

namespace LetterPlatformer.Tests
{
    /// <summary>Numbers and the world: crates squash them, walkers cross floating crates, they weigh down plates, and
    /// crates block a charger's view.</summary>
    public class NumberRulesTests
    {
        private static bool Alive(Hazard h) => h.Y > -50f;

        [Test]
        public void AFallingCrateSquashesANumber()
        {
            World w = Make("a",
                "##########",
                "#...&....#",
                "#........#",
                "#........#",
                "#...3....#",
                "#*......>#",
                "##########");
            Seconds(w, 1.5f);
            Assert.That(Alive(w.Hazards[0]), Is.False);
            Assert.That(w.Crates[0].Y, Is.EqualTo(1f).Within(0.01f), "the crate lands where it was");
        }

        [Test]
        public void ANumberWalkingIntoAStillCrateTurnsAndLives()
        {
            World w = Make("a",
                "##########",
                "#*.7..&.>#",
                "##########");
            w.Invulnerable = true;
            Seconds(w, 4f);
            Assert.That(Alive(w.Hazards[0]));
            Assert.That(w.Hazards[0].X, Is.LessThan(6f));
        }

        private static readonly string[] Raft =
        {
            "######################",
            "#....................#",
            "#*7.&&&&........-|..>#",
            "####~~~~##############",
            "####~~~~##############",
            "######################",
        };

        [Test]
        public void APatrollerWalksAcrossFloatingCratesAndWeighsDownAPlate()
        {
            World w = Make("a", Raft);
            w.Invulnerable = true;
            bool opened = false;
            for (int i = 0; i < (int)(10f / World.Dt); i++)
            {
                w.Step(default);
                opened |= w.DoorOpenAt(17, 3);
            }
            Assert.That(opened, "the 7 crossed the raft and stood on the plate");
        }

        [Test]
        public void WithoutTheRaftThePatrollerTurnsAtTheWater()
        {
            string[] rows = (string[])Raft.Clone();
            rows[2] = "#*7.............-|..>#";
            World w = Make("a", rows);
            w.Invulnerable = true;
            Seconds(w, 8f);
            Assert.That(w.Hazards[0].X, Is.LessThan(4.5f));
            Assert.That(w.Hazards[0].Y, Is.EqualTo(3f).Within(0.01f));
        }

        [Test]
        public void ACrateHidesYouFromACharger()
        {
            string[] open = { "############", "#*.......9>#", "############" };
            string[] hidden = { "############", "#*...&...9>#", "############" };
            World a = Make("a", open), b = Make("a", hidden);
            a.Invulnerable = b.Invulnerable = true;
            Seconds(a, 1f);
            Seconds(b, 1f);
            Assert.That(a.Hazards[0].X, Is.LessThan(8f), "it saw you and ran");
            Assert.That(b.Hazards[0].X, Is.EqualTo(9.1f).Within(0.05f), "it never saw you");
        }
    }
}
