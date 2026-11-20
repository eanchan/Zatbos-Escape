using UnityEngine;

namespace LetterPlatformer.Core
{
    /// <summary>
    /// Placeholder colours (greybox). The real art direction isn't decided yet, so nothing here is meant to look final:
    /// flat greys for the world, one plain colour per thing so puzzles read. Every colour in the game reads from here.
    /// </summary>
    public static class Palette
    {
        public static readonly Color Background = Hex(0x2B2D31);
        public static readonly Color Grid = Hex(0x45484F);
        public static readonly Color Wall = Hex(0x8A8F98);

        // You. One colour per letter family so tests read at a glance.
        public static readonly Color Player = Hex(0xF2F2F2);       // a
        public static readonly Color PlayerUpper = Hex(0xFFFFFF);  // A
        public static readonly Color PlayerO = Hex(0xB8E0A8);      // o
        public static readonly Color PlayerOUpper = Hex(0xD6F0CC); // O
        public static readonly Color PlayerZ = Hex(0xE8D49A);      // z
        public static readonly Color PlayerZUpper = Hex(0xF4E6BE); // Z

        // Level pieces.
        public static readonly Color Cracked = Hex(0x9C8670);
        public static readonly Color Crate = Hex(0xC08A4A);
        public static readonly Color Bridge = Hex(0xA9ADB5);
        public static readonly Color Spring = Hex(0x7CC77C);
        public static readonly Color Updraft = Hex(0xA8D8F0);
        public static readonly Color Water = Hex(0x4A7FC0);
        public static readonly Color Plate = Hex(0xD9C25A);
        public static readonly Color Door = Hex(0xC0605A);
        public static readonly Color Exit = Hex(0x7CC77C);
        public static readonly Color Station = Hex(0xB0B8C8);

        public static readonly Color EnemyLow = Hex(0xD07070);   // 1
        public static readonly Color EnemyHigh = Hex(0xE04848);  // 9
        public static readonly Color EnemyZero = Hex(0xE07A3A);  // 0

        public static readonly Color Text = Hex(0xE6E6E6);
        public static readonly Color Accent = Hex(0xE8C35A);     // titles, selection, highlights
        public static readonly Color Danger = Hex(0xE05A5A);

        /// <summary>Hazard digits: reds (0 slightly orange).</summary>
        public static Color ForDigit(int digit)
        {
            if (digit == 0) return EnemyZero;
            return Color.Lerp(EnemyLow, EnemyHigh, Mathf.InverseLerp(1, 9, digit));
        }

        /// <summary>The player's colour for a letter glyph.</summary>
        public static Color ForLetter(char glyph) => glyph switch
        {
            'a' => Player,
            'A' => PlayerUpper,
            'o' => PlayerO,
            'O' => PlayerOUpper,
            'z' => PlayerZ,
            'Z' => PlayerZUpper,
            _ => Text,
        };

        private static readonly Color[] Channels =
        {
            Hex(0xD9C25A), // 0: unwired (plates yellow, doors red as before)
            Hex(0x5AB0E8), Hex(0xE88A5A), Hex(0x9AD95A), Hex(0xC07AE0), Hex(0x5AD9C0), Hex(0xE85A9A),
        };

        /// <summary>Colour of a plate/door wiring channel (1+); channel 0 is unwired.</summary>
        public static Color ForChannel(int c) => c <= 0 ? Plate : Channels[1 + (c - 1) % (Channels.Length - 1)];

        public static Color WithAlpha(Color c, float a) => new Color(c.r, c.g, c.b, a);

        public static Color Hex(int rgb, float alpha = 1f) =>
            new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, alpha);
    }
}
