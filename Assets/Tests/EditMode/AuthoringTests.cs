using System.Collections.Generic;
using System.IO;
using LetterPlatformer.Authoring;
using LetterPlatformer.Editor;
using LetterPlatformer.Sim;
using NUnit.Framework;
using UnityEngine;

namespace LetterPlatformer.Tests
{
    /// <summary>The level editor's model: documents, undo, recording runs, jump arcs.</summary>
    public class AuthoringTests
    {
        private static IEnumerable<string> LevelIds() => LevelSolutionTests.LevelIds();

        [TestCaseSource(nameof(LevelIds))]
        public void EveryShippedLevelRoundTripsThroughTheEditorUnchanged(string id)
        {
            string text = File.ReadAllText($"{LevelTools.LevelDir}/{id}.txt").Replace("\r", "");
            LevelDoc doc = LevelDoc.FromText(id, text);
            Assert.That(doc.ToText().TrimEnd(), Is.EqualTo(text.TrimEnd()));
        }

        [Test]
        public void ANewRoomIsWalledWithAStartAndExit()
        {
            LevelDoc d = LevelDoc.NewRoom("x", 1, 1, LevelData.BigScreenWidth, LevelData.BigScreenHeight);
            Assert.That(d.Width, Is.EqualTo(32));
            Assert.That(d.Height, Is.EqualTo(18));
            Assert.That(d.Get(0, 5), Is.EqualTo('#'));
            Assert.That(d.FindStart(), Is.Not.Null);
            Assert.That(d.Problems(), Is.Empty);
            Assert.DoesNotThrow(() => d.ToLevelData(strict: true));
        }

        [Test]
        public void PlacingAStartMovesTheOldOne()
        {
            LevelDoc d = LevelDoc.NewRoom("x", 1, 1, LevelData.BigScreenWidth, LevelData.BigScreenHeight);
            d.Set(10, 5, '*');
            Assert.That(d.Count('*'), Is.EqualTo(1));
            Assert.That(d.FindStart(), Is.EqualTo(new Vector2Int(10, 5)));
        }

        [Test]
        public void UnfinishedLevelsStillPlay()
        {
            var d = new LevelDoc(1, 1, LevelData.BigScreenWidth, LevelData.BigScreenHeight);
            d.Border('#');
            Assert.That(d.Problems(), Has.Some.Contains("no start"));
            Assert.That(d.Problems(), Has.Some.Contains("no exit"));
            LevelData l = d.ToLevelData();
            Assert.That(l.Start, Is.EqualTo(new Vector2Int(1, 1)));
            Assert.Throws<LevelFormatException>(() => d.ToLevelData(strict: true));
        }

        [Test]
        public void AddingAScreenOnTheLeftShiftsEverythingAndWallsTheNewEdge()
        {
            LevelDoc d = LevelDoc.NewRoom("x", 1, 1, LevelData.BigScreenWidth, LevelData.BigScreenHeight);
            d.Notes.Add(new DocNote { X = 5, Y = 8, Text = "hi" });
            Vector2Int offset = d.Resize(1, 0, 0, 0);
            Assert.That(offset, Is.EqualTo(new Vector2Int(32, 0)));
            Assert.That(d.ScreensX, Is.EqualTo(2));
            Assert.That(d.FindStart(), Is.EqualTo(new Vector2Int(34, 1)));
            Assert.That(d.Notes[0].X, Is.EqualTo(37));
            Assert.That(d.Get(0, 8), Is.EqualTo('#'), "new outer wall");
            Assert.That(d.Get(10, 0), Is.EqualTo('#'), "new floor");
            Assert.That(d.Get(10, 8), Is.EqualTo('.'));
            Assert.That(d.Get(32, 8), Is.EqualTo('#'), "the old wall stays until you knock it through");
            Assert.That(d.ToLevelData(strict: true).Width, Is.EqualTo(64));
        }

        [Test]
        public void RemovingAScreenCropsAndWallsTheEdge()
        {
            LevelDoc d = LevelDoc.NewRoom("x", 2, 1, LevelData.BigScreenWidth, LevelData.BigScreenHeight);
            d.FillRect(new RectInt(1, 1, 62, 16), '.');
            d.Resize(0, -1, 0, 0);
            Assert.That(d.Width, Is.EqualTo(32));
            Assert.That(d.Get(31, 8), Is.EqualTo('#'));
        }

        [Test]
        public void RectFloodFillAndOutline()
        {
            var d = new LevelDoc(1, 1, LevelData.BigScreenWidth, LevelData.BigScreenHeight);
            d.FillRect(new RectInt(2, 2, 4, 3), '#', hollow: true);
            Assert.That(d.Get(2, 2), Is.EqualTo('#'));
            Assert.That(d.Get(3, 3), Is.EqualTo('.'), "hollow");
            Assert.That(d.FloodFill(3, 3, '~'), Is.EqualTo(2), "fills inside the outline only");
            Assert.That(d.Get(4, 3), Is.EqualTo('~'));
            Assert.That(d.Get(10, 10), Is.EqualTo('.'));
        }

        [Test]
        public void RegionsCopyFlipPasteAndGoThroughText()
        {
            var d = new LevelDoc(1, 1, LevelData.BigScreenWidth, LevelData.BigScreenHeight);
            d.Set(1, 1, '#');
            d.Set(2, 1, '>');
            d.Set(1, 2, 'o');
            Region r = d.Copy(new RectInt(1, 1, 2, 2));
            Assert.That(r.ToText(), Is.EqualTo("o.\n#>"));
            Region f = r.FlipX();
            Assert.That(f.ToText(), Is.EqualTo(".o\n>#"));
            d.Paste(f, new Vector2Int(10, 5));
            Assert.That(d.Get(10, 5), Is.EqualTo('>'));
            Assert.That(d.Get(11, 6), Is.EqualTo('o'));
            Region back = Region.FromText("o.\n#>");
            Assert.That(back.ToText(), Is.EqualTo(r.ToText()));
            Assert.That(Region.FromText("ab?"), Is.Null, "not level text");
        }

        [Test]
        public void UndoAndRedoWholeActions()
        {
            LevelDoc d = LevelDoc.NewRoom("x", 1, 1, LevelData.BigScreenWidth, LevelData.BigScreenHeight);
            var h = new DocHistory();
            h.Reset(d);
            d.Set(5, 5, '#');
            d.Set(6, 5, '#');
            Assert.That(h.Commit(d, "stroke"));
            Assert.That(h.Commit(d, "nothing"), Is.False, "no change, no undo step");
            LevelDoc u = h.Undo(out string label);
            Assert.That(label, Is.EqualTo("stroke"));
            Assert.That(u.Get(5, 5), Is.EqualTo('.'));
            Assert.That(u.Get(6, 5), Is.EqualTo('.'));
            LevelDoc r = h.Redo(out _);
            Assert.That(r.Get(6, 5), Is.EqualTo('#'));
        }

        // ---------------------------------------------------------------- recording

        [TestCaseSource(nameof(LevelIds))]
        public void ARecordedRunReplaysExactly(string id)
        {
            // Record the inputs of the hand-written solution, then replay them as a recorded script.
            var rec = new InputRecording();
            World a = new World(LevelTools.Load(id));
            SolutionRunner.Result first = SolutionRunner.Run(a, File.ReadAllText($"{LevelTools.SolutionDir}/{id}.txt"),
                onInput: i => rec.Add(InputRecording.Normalise(i)));
            Assume.That(first.Completed, first.ToString());

            string script = rec.ToScript("test");
            StringAssert.StartsWith("# test", script);
            World b = new World(LevelTools.Load(id));
            SolutionRunner.Result second = SolutionRunner.Run(b, script);
            Assert.That(second.Completed, second.ToString());
            Assert.That(b.StepCount, Is.EqualTo(a.StepCount));
            Assert.That(b.Shifts, Is.EqualTo(a.Shifts));
            Assert.That(b.Player.X, Is.EqualTo(a.Player.X));
        }

        [Test]
        public void RecordingsAreRunLengthEncoded()
        {
            var rec = new InputRecording();
            for (int i = 0; i < 10; i++) rec.Add(new PlayerInput { MoveX = 1f });
            rec.Add(new PlayerInput { MoveX = 1f, JumpPressed = true, JumpHeld = true });
            for (int i = 0; i < 4; i++) rec.Add(new PlayerInput { MoveX = 1f, JumpHeld = true });
            rec.Add(new PlayerInput { ShiftPressed = true });
            Assert.That(rec.ToScript(), Is.EqualTo("frames 10 right\nframes 5 right jump !jump\nframes 1 !shift\n"));
        }

        // ---------------------------------------------------------------- jump arcs

        [Test]
        public void JumpArcsMatchEachLettersJump()
        {
            LevelDoc d = LevelDoc.NewRoom("x", 1, 1, LevelData.BigScreenWidth, LevelData.BigScreenHeight);
            LevelData level = d.ToLevelData();
            List<ReachPreview.Arc> a = ReachPreview.Compute(level, new Vector2Int(15, 1), LetterForms.Get('a'));
            List<ReachPreview.Arc> o = ReachPreview.Compute(level, new Vector2Int(15, 1), LetterForms.Get('o'));
            List<ReachPreview.Arc> big = ReachPreview.Compute(level, new Vector2Int(15, 1), LetterForms.Get('A'));
            Assert.That(a.Count, Is.EqualTo(3));
            float Peak(ReachPreview.Arc arc)
            {
                float m = float.MinValue;
                foreach (Vector2 p in arc.Points) m = Mathf.Max(m, p.y);
                return m - arc.Points[0].y;
            }
            Assert.That(Peak(a[0]), Is.EqualTo(LetterForms.Get('a').JumpHeight).Within(0.25f));
            Assert.That(Peak(o[0]), Is.EqualTo(LetterForms.Get('o').JumpHeight).Within(0.25f));
            Assert.That(Peak(big[0]), Is.LessThan(0.05f), "A doesn't jump");
            Assert.That(a[1].Points[a[1].Points.Count - 1].x, Is.GreaterThan(a[0].Points[0].x + 2f), "running jump right goes right");
            Assert.That(a[2].Points[a[2].Points.Count - 1].x, Is.LessThan(a[0].Points[0].x - 2f));
        }

        [Test]
        public void JumpArcsTurnRedOverHazards()
        {
            LevelDoc d = LevelDoc.NewRoom("x", 1, 1, LevelData.BigScreenWidth, LevelData.BigScreenHeight);
            d.FillRect(new RectInt(19, 1, 8, 1), '1');
            List<ReachPreview.Arc> arcs = ReachPreview.Compute(d.ToLevelData(), new Vector2Int(15, 1), LetterForms.Get('a'));
            Assert.That(arcs[1].Died, "a's running jump lands in the spikes");
            Assert.That(arcs[0].Died, Is.False);
        }
    }
}
