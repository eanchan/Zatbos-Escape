using System.Reflection;
using LetterPlatformer.Core;
using NUnit.Framework;
using UnityEngine;

namespace LetterPlatformer.Tests
{
    public class PaletteTests
    {
        [Test]
        public void AllPaletteColoursAreOpaque()
        {
            var fields = typeof(Palette).GetFields(BindingFlags.Public | BindingFlags.Static);
            Assert.That(fields, Is.Not.Empty);
            foreach (var f in fields)
            {
                if (f.FieldType != typeof(Color)) continue;
                var c = (Color)f.GetValue(null);
                Assert.That(c.a, Is.EqualTo(1f), $"Palette.{f.Name} should be opaque");
            }
        }

        [Test]
        public void HexParsesChannels()
        {
            var c = Palette.Hex(0xFF8000);
            Assert.That(c.r, Is.EqualTo(1f).Within(1e-4f));
            Assert.That(c.g, Is.EqualTo(128f / 255f).Within(1e-4f));
            Assert.That(c.b, Is.EqualTo(0f).Within(1e-4f));
        }
    }
}
