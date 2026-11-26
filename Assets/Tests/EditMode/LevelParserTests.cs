using LetterPlatformer.Sim;
using NUnit.Framework;
using UnityEngine;

namespace LetterPlatformer.Tests
{
    public class LevelParserTests
    {
        private const string Small = "title: tiny\nstart: A\nnote 1 0: hello\n---\n#####\n#*&>#\n#####\n";

        [Test]
        public void ParsesHeaderGridAndSpawns()
        {
            LevelData l = LevelParser.Parse("t", Small, requireWholeScreens: false);
            Assert.That(l.Title, Is.EqualTo("tiny"));
            Assert.That(l.StartLetter, Is.EqualTo('A'));
            Assert.That(l.Width, Is.EqualTo(5));
            Assert.That(l.Height, Is.EqualTo(3));
            Assert.That(l.Start, Is.EqualTo(new Vector2Int(1, 1)), "y counts up from the bottom row");
            Assert.That(l.Crates, Is.EqualTo(new[] { new Vector2Int(2, 1) }));
            Assert.That(l.Get(3, 1), Is.EqualTo(TileType.Exit));
            Assert.That(l.Get(0, 0), Is.EqualTo(TileType.Solid));
            Assert.That(l.Notes[0].Text, Is.EqualTo("hello"));
            Assert.That(l.Notes[0].Position, Is.EqualTo(new Vector2(1.5f, 2.5f)));
        }

        [Test]
        public void LettersAreStationsAndDigitsAreHazards()
        {
            LevelData l = LevelParser.Parse("t", "---\n*o7>\n####", requireWholeScreens: false);
            Assert.That(l.Get(1, 1), Is.EqualTo(TileType.Station));
            Assert.That(l.GlyphAt(1, 1), Is.EqualTo('o'));
            Assert.That(l.Hazards.Count, Is.EqualTo(1));
            Assert.That(l.Hazards[0].Kind, Is.EqualTo(HazardKind.Patrol));
        }

        [TestCase("---\n*?>", "unknown glyph")]
        [TestCase("---\n*.>\n##", "row is 2 wide")]
        [TestCase("---\n..>", "exactly one start")]
        [TestCase("---\n*..", "need an exit")]
        [TestCase("start: q\n---\n*>", "unknown start letter")]
        [TestCase("bogus: 1\n---\n*>", "unknown header key")]
        [TestCase("*>", "'---'")]
        [TestCase("---\n*q>", "unknown glyph")]
        public void RejectsBadFiles(string text, string message)
        {
            var e = Assert.Throws<LevelFormatException>(() => LevelParser.Parse("bad", text, requireWholeScreens: false));
            StringAssert.Contains(message, e.Message);
        }

        [Test]
        public void RealLevelsMustBeWholeScreens()
        {
            var e = Assert.Throws<LevelFormatException>(() => LevelParser.Parse("bad", "---\n*>"));
            StringAssert.Contains("whole screens", e.Message);
        }

        [Test]
        public void ScreenOfMapsPositionsToScreens()
        {
            var rows = new string[18];
            for (int i = 0; i < 18; i++) rows[i] = new string('.', 64);
            rows[17] = "*" + new string('.', 62) + ">";
            LevelData l = LevelParser.Parse("wide", "screen: 32x18\n---\n" + string.Join("\n", rows));
            Assert.That(l.ScreensX, Is.EqualTo(2));
            Assert.That(l.ScreenOf(new Vector2(10, 5)), Is.EqualTo(new Vector2Int(0, 0)));
            Assert.That(l.ScreenOf(new Vector2(40, 5)), Is.EqualTo(new Vector2Int(1, 0)));
            Assert.That(l.ScreenCenter(1, 0), Is.EqualTo(new Vector2(48, 9)));
        }
    }
}
