using LetterPlatformer.Authoring;
using LetterPlatformer.Sim;
using NUnit.Framework;
using UnityEngine;

namespace LetterPlatformer.Tests
{
    /// <summary>Notes that only appear once the player gets to a spot (<c>note c r at c r [w h]: text</c>).</summary>
    public class NoteReachTests
    {
        // 16x9; the note sits top-left and appears once you reach the 2x3 box at column 10, rows 4-6 from the top.
        private const string Level =
            "title: r\nstart: a\nnote 2 1: always\nnote 3 2 at 10 4 2 3: you made it\nnote 4 3 after 1 at 12 7: later\n---\n"
            + "################\n#..............#\n#..............#\n#..............#\n#..............#\n"
            + "#..............#\n#..............#\n#*............>#\n################\n";

        [Test]
        public void TheAtAreaParsesInNoteCoordinates()
        {
            LevelData l = LevelParser.Parse("r", Level);
            Assert.That(l.Notes[0].HasReach, Is.False);
            // Rows 4-6 from the top of a 9-tall grid are y 2-4 from the bottom.
            Assert.That(l.Notes[1].Reach, Is.EqualTo(new Rect(10, 2, 2, 3)));
            Assert.That(l.Notes[2].AfterShifts, Is.EqualTo(1));
            Assert.That(l.Notes[2].Reach, Is.EqualTo(new Rect(12, 1, 1, 1)));
        }

        [Test]
        public void TheEditorRoundTripsAndFlipsTheArea()
        {
            LevelDoc d = LevelDoc.FromText("r", Level);
            Assert.That(d.ToText().TrimEnd(), Is.EqualTo(Level.TrimEnd()));
            Assert.That(d.Notes[1].Reach, Is.EqualTo(new RectInt(10, 2, 2, 3)));
            Region flipped = d.Copy(new RectInt(0, 0, d.Width, d.Height)).FlipX();
            Assert.That(flipped.Notes[1].Reach, Is.EqualTo(new RectInt(16 - 12, 2, 2, 3)));
            d.Resize(1, 0, 0, 0);
            Assert.That(d.Notes[1].Reach, Is.EqualTo(new RectInt(26, 2, 2, 3)));
        }

        [Test]
        public void TheNoteTurnsOnWhenYouTouchTheAreaAndStaysOn()
        {
            var w = new World(LevelParser.Parse("r", Level));
            Assert.That(w.NoteReached(0), Is.True);
            Assert.That(w.NoteReached(1), Is.False);
            SimTestUtil.Seconds(w, 0.6f, new PlayerInput { MoveX = 1f });
            Assert.That(w.Player.X, Is.LessThan(9f));
            Assert.That(w.NoteReached(1), Is.False);
            // Walking along the floor (y 1) reaches the area only if it comes down to y 1: it starts at y 2, so jump.
            for (int i = 0; i < 90 && !w.NoteReached(1); i++)
                w.Step(new PlayerInput { MoveX = 1f, JumpHeld = true, JumpPressed = i % 30 == 0 });
            Assert.That(w.NoteReached(1), Is.True);
            w.RestartScreen();
            SimTestUtil.Steps(w, 2);
            Assert.That(w.NoteReached(1), Is.True, "stays shown after a restart");
        }
    }
}
