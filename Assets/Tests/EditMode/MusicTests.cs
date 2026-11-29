using LetterPlatformer.Audio;
using LetterPlatformer.Authoring;
using LetterPlatformer.Sim;
using NUnit.Framework;
using UnityEngine;

namespace LetterPlatformer.Tests
{
    /// <summary>Which track plays where, and the <c>music:</c> level header.</summary>
    public class MusicTests
    {
        private static readonly string Level = "title: m\nstart: a\nmusic: kpop_model\n---\n" + "################\n"
            + string.Concat(System.Linq.Enumerable.Repeat("#..............#\n", 6)) + "#*............>#\n################\n";

        [Test]
        public void TheMusicHeaderParsesAndSurvivesTheEditor()
        {
            LevelData l = LevelParser.Parse("m", Level, false, false);
            Assert.That(l.Music, Is.EqualTo("kpop_model"));
            Assert.That(LevelDoc.FromText("m", Level).ToText(), Does.Contain("music: kpop_model\n"));
        }

        [Test]
        public void LevelsGoInChaptersAndTheHeaderWins()
        {
            Assert.That(MusicChoice.ForLevel("", 0), Is.EqualTo(MusicChoice.Chapters[0]));
            Assert.That(MusicChoice.ForLevel("", 8), Is.EqualTo(MusicChoice.Chapters[1]));
            Assert.That(MusicChoice.ForLevel("", 16), Is.EqualTo(MusicChoice.Chapters[2]));
            Assert.That(MusicChoice.ForLevel("", 24), Is.EqualTo(MusicChoice.Chapters[0]));
            Assert.That(MusicChoice.ForLevel(" woodylite ", 3), Is.EqualTo("woodylite"));
            Assert.That(MusicChoice.ForLevel("", -1), Is.EqualTo(MusicChoice.Chapters[0]));
        }

        [Test]
        public void EveryTrackWeAskForExists()
        {
            foreach (string t in new[] { MusicChoice.Menu, MusicChoice.Editor }) AssertTrack(t);
            foreach (string t in MusicChoice.Chapters) AssertTrack(t);
            foreach (string id in LevelSolutionTests.LevelIds())
            {
                LevelData l = Editor.LevelTools.Load(id);
                if (l.Music.Length > 0) AssertTrack(l.Music);
            }
        }

        private static void AssertTrack(string t) =>
            Assert.That(Resources.Load<AudioClip>("Music/" + t) ?? Resources.Load<AudioClip>("Music/" + t + "_loop"), Is.Not.Null, t);
    }
}
