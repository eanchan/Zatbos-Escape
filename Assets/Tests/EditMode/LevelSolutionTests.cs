using System.Collections.Generic;
using System.IO;
using LetterPlatformer.Editor;
using LetterPlatformer.Game;
using LetterPlatformer.Sim;
using NUnit.Framework;

namespace LetterPlatformer.Tests
{
    /// <summary>Every shipped level parses and its solution script finishes it with no deaths.</summary>
    public class LevelSolutionTests
    {
        public static IEnumerable<string> LevelIds()
        {
            foreach (string f in Directory.GetFiles(LevelTools.LevelDir, "*.txt"))
                yield return Path.GetFileNameWithoutExtension(f);
        }

        [Test]
        public void CatalogLoadsAllLevelsInOrder()
        {
            LevelCatalog.Reload();
            var ids = new List<string>(LevelIds());
            ids.Sort(string.CompareOrdinal);
            Assert.That(LevelCatalog.Count, Is.EqualTo(ids.Count));
            for (int i = 0; i < ids.Count; i++) Assert.That(LevelCatalog.Levels[i].Id, Is.EqualTo(ids[i]));
            Assert.That(LevelCatalog.Count, Is.GreaterThanOrEqualTo(3));
        }

        [TestCaseSource(nameof(LevelIds))]
        public void LevelIsSolvable(string id)
        {
            Assert.That(File.Exists($"{LevelTools.SolutionDir}/{id}.txt"), $"missing solution for {id}");
            SolutionRunner.Result r = LevelTools.Run(id, trace: true);
            Assert.That(r.Completed, r.ToString());
            Assert.That(r.Deaths, Is.Zero, r.ToString());
        }
    }
}
