using System.IO;
using LetterPlatformer.Authoring;
using LetterPlatformer.Sim;
using NUnit.Framework;
using UnityEngine;

namespace LetterPlatformer.Tests
{
    /// <summary>Cut-scene format, share files, undo timeline, replace, revisions and stamps.</summary>
    public class EditorModelTests
    {
        private string _tmp;

        [SetUp]
        public void SetUp()
        {
            _tmp = Path.Combine(Path.GetTempPath(), "lp-editor-tests-" + System.Guid.NewGuid().ToString("N"));
            LevelFiles.CustomRootOverride = _tmp;
        }

        [TearDown]
        public void TearDown()
        {
            LevelFiles.CustomRootOverride = null;
            if (Directory.Exists(_tmp)) Directory.Delete(_tmp, true);
        }

        private const string WithScenes =
            "title: t\nstart: a\nscreen: 32x18\n" +
            "scene hello: start\n  say a: where am I?\n  look 20 4.5\n  wait 1\n  back\n" +
            "scene drop: enter 10 1 3 4\n  card the drop\n  walk -2\n  jump\n" +
            "scene bye: exit\n  say well done\n---\n";

        private static string Grid()
        {
            var sb = new System.Text.StringBuilder();
            for (int y = 0; y < 18; y++)
            {
                for (int x = 0; x < 32; x++)
                    sb.Append(y == 0 || y == 17 || x == 0 || x == 31 ? '#' : y == 16 && x == 2 ? '*' : y == 16 && x == 29 ? '>' : '.');
                sb.Append('\n');
            }
            return sb.ToString();
        }

        [Test]
        public void ScenesParseAndRoundTrip()
        {
            string text = WithScenes + Grid();
            LevelData l = LevelParser.Parse("t", text);
            Assert.That(l.Scenes.Count, Is.EqualTo(3));
            Assert.That(l.Scenes[0].Steps[0].Who, Is.EqualTo("a"));
            Assert.That(l.Scenes[0].Steps[1].Kind, Is.EqualTo(SceneStepKind.Look));
            Assert.That(l.Scenes[1].Trigger, Is.EqualTo(SceneTrigger.Enter));
            Assert.That(l.Scenes[1].Area, Is.EqualTo(new RectInt(10, 1, 3, 4)));
            Assert.That(l.Scenes[1].Steps[2].Kind, Is.EqualTo(SceneStepKind.Jump));
            Assert.That(l.Scenes[2].Steps[0].Who, Is.EqualTo(""));
            LevelDoc d = LevelDoc.FromText("t", text);
            Assert.That(LevelDoc.FromText("t", d.ToText()).ToText(), Is.EqualTo(d.ToText()));
            Assert.That(d.ToText(), Does.Contain("  say a: where am I?"));
        }

        [Test]
        public void BadScenesSayWhichLine()
        {
            var e = Assert.Throws<LevelFormatException>(() => LevelParser.Parse("t", "start: a\nscene x: start\n  dance\n---\n" + Grid()));
            StringAssert.Contains(":3:", e.Message);
            Assert.That(SceneDef.ParseSteps("say hi\nwalk", out string err), Is.Null);
            StringAssert.Contains("line 2", err);
        }

        [Test]
        public void GrowingTheLevelMovesSceneAreasAndLooks()
        {
            LevelDoc d = LevelDoc.FromText("t", WithScenes + Grid());
            d.Resize(1, 0, 1, 0);
            Assert.That(d.Scenes[1].Area.position, Is.EqualTo(new Vector2Int(42, 19)));
            Assert.That(d.Scenes[0].Steps[1].X, Is.EqualTo(52f));
            Assert.That(d.Scenes[0].Steps[1].Y, Is.EqualTo(22.5f));
        }

        [Test]
        public void ShareFilesCarryLevelsAndSolutions()
        {
            string a = WithScenes + Grid();
            string packed = LevelShare.Pack(new[]
            {
                new LevelShare.Item { Id = "01_one", Level = a, Solution = "frames 10 right\n" },
                new LevelShare.Item { Id = "02_two", Level = "title: two\n---\n" + Grid() },
            });
            var items = LevelShare.Unpack(packed, out string err);
            Assert.That(err, Is.Null);
            Assert.That(items.Count, Is.EqualTo(2));
            Assert.That(items[0].Id, Is.EqualTo("01_one"));
            Assert.That(items[0].Level.TrimEnd(), Is.EqualTo(a.TrimEnd()));
            Assert.That(items[0].Solution.Trim(), Is.EqualTo("frames 10 right"));
            Assert.That(items[1].Solution, Is.Null);

            var bare = LevelShare.Unpack("title: My Level!\n---\n" + Grid(), out _);
            Assert.That(bare.Count, Is.EqualTo(1));
            Assert.That(bare[0].Id, Is.EqualTo("my_level"));
            Assert.That(LevelShare.Unpack("hello", out string bad).Count, Is.Zero);
            Assert.That(bad, Is.Not.Null);
        }

        [Test]
        public void TheUndoTimelineJumpsBothWays()
        {
            LevelDoc d = LevelDoc.NewRoom("t", 1, 1, LevelData.BigScreenWidth, LevelData.BigScreenHeight);
            var h = new DocHistory();
            h.Reset(d);
            for (int i = 0; i < 4; i++) { d.Set(5 + i, 5, '#'); h.Commit(d, "wall " + i); }
            var t = h.Timeline(out int now);
            Assert.That(t.Count, Is.EqualTo(5));
            Assert.That(now, Is.EqualTo(4));
            LevelDoc back = h.JumpTo(1);
            Assert.That(back.Get(5, 5), Is.EqualTo('#'));
            Assert.That(back.Get(6, 5), Is.EqualTo('.'));
            h.Timeline(out now);
            Assert.That(now, Is.EqualTo(1));
            LevelDoc fwd = h.JumpTo(3);
            Assert.That(fwd.Get(7, 5), Is.EqualTo('#'));
            Assert.That(fwd.Get(8, 5), Is.EqualTo('.'));
        }

        [Test]
        public void WiresAndNoteConditionsRoundTrip()
        {
            string text = "title: t\nstart: a\nscreen: 32x18\nnote 4 3 after 2: tip over\nwire 1: 5 1, 9 1\n---\n" + Grid().Replace("#*...", "#*...").Remove(0, 0);
            LevelDoc d = LevelDoc.FromText("t", text.Replace("---\n" + Grid(), "---\n" + PlateDoorGrid()));
            Assert.That(d.Notes[0].AfterShifts, Is.EqualTo(2));
            Assert.That(d.Wires[new Vector2Int(5, 1)], Is.EqualTo(1));
            Assert.That(d.Wires[new Vector2Int(9, 1)], Is.EqualTo(1));
            LevelDoc again = LevelDoc.FromText("t", d.ToText());
            Assert.That(again.ContentEquals(d));
            StringAssert.Contains("wire 1: 5 1, 9 1", d.ToText());
            StringAssert.Contains("after 2", d.ToText());
            d.Resize(1, 0, 0, 0);
            Assert.That(d.Wires.ContainsKey(new Vector2Int(37, 1)), "wires move with a resize");
        }

        private static string PlateDoorGrid()
        {
            var sb = new System.Text.StringBuilder();
            for (int y = 17; y >= 0; y--)
            {
                for (int x = 0; x < 32; x++)
                    sb.Append(y == 0 || y == 17 || x == 0 || x == 31 ? '#' : y == 1 && x == 2 ? '*' : y == 1 && x == 29 ? '>'
                        : y == 1 && x == 5 ? '-' : y == 1 && x == 9 ? '|' : '.');
                sb.Append('\n');
            }
            return sb.ToString();
        }

        [Test]
        public void ReplaceSwapsEveryMatchingCellInTheArea()
        {
            LevelDoc d = LevelDoc.NewRoom("t", 1, 1, LevelData.BigScreenWidth, LevelData.BigScreenHeight);
            int n = d.Replace('#', '+', new RectInt(0, 0, 4, 18));
            Assert.That(n, Is.EqualTo(18 + 2 * 3));
            Assert.That(d.Get(0, 5), Is.EqualTo('+'));
            Assert.That(d.Get(31, 5), Is.EqualTo('#'));
        }

        [Test]
        public void EverySaveKeepsARevisionNewestFirst()
        {
            LevelFiles.AddRevision("lvl", "one");
            System.Threading.Thread.Sleep(5);
            LevelFiles.AddRevision("lvl", "two");
            LevelFiles.AddRevision("lvl", "two"); // unchanged: not kept twice
            var revs = LevelFiles.Revisions("lvl");
            Assert.That(revs.Count, Is.EqualTo(2));
            Assert.That(File.ReadAllText(revs[0].Path), Is.EqualTo("two"));
        }

        [Test]
        public void CustomLevelsAndStampsLiveUnderTheCustomRoot()
        {
            LevelFiles.Write(LevelFiles.PathOf("zz_custom", LevelFiles.Folder.Custom), "title: c\n---\n" + Grid());
            Assert.That(LevelFiles.List(LevelFiles.Folder.Custom).Exists(e => e.Id == "zz_custom"));
            Assert.That(LevelFiles.FreeId("zz_custom"), Is.EqualTo("zz_custom2"));
            LevelFiles.WriteStamp("pillar", "#\n#\n#");
            Assert.That(LevelFiles.StampNames(), Does.Contain("pillar"));
            Assert.That(Region.FromText(File.ReadAllText(LevelFiles.StampPath("pillar"))).Height, Is.EqualTo(3));
        }
    }
}
