using UnityEngine;

namespace LetterPlatformer.Core
{
    /// <summary>
    /// Art bible "Neon Type": flat glyphs on a near-black court; everything that fights, glows (bloom).
    /// You are cool cyan/lime, numbers are violet→magenta→orange by value, powered-up symbols are hot red,
    /// SHIFT keys are mint, money/CAPS are gold. Every colour in the game reads from here (see docs/ART_BIBLE.md).
    /// </summary>
    public static class Palette
    {
        public static readonly Color Background = Hex(0x0A0C18);
        public static readonly Color Grid = Hex(0x252E58);
        public static readonly Color Wall = Hex(0x3A4785);

        public static readonly Color Player = Hex(0x19D3F0);       // a
        public static readonly Color PlayerUpper = Hex(0x8CF5FF);  // A
        public static readonly Color PlayerO = Hex(0xC6FF4D);      // o
        public static readonly Color PlayerOUpper = Hex(0xE9FFB0); // O

        public static readonly Color Bolt = Hex(0xF7E04B);
        public static readonly Color BoltBig = Hex(0xFFF2A0);
        public static readonly Color EnemyShot = Hex(0xFF7A45);

        public static readonly Color EnemyLow = Hex(0x7A5CF0);   // 1
        public static readonly Color EnemyHigh = Hex(0xF037A5);  // 9
        public static readonly Color EnemyZero = Hex(0xFF6A2B);  // 0
        public static readonly Color Digit = EnemyHigh;
        public static readonly Color Symbol = Hex(0xFF3355);

        public static readonly Color PowerUp = Hex(0x5CF08A);
        public static readonly Color Coin = Hex(0xFFD24A);
        public static readonly Color Beam = Hex(0x7FE7FF);
        public static readonly Color Locked = Hex(0x3A4785);

        public static readonly Color Flash = Hex(0xFFFFFF);
        public static readonly Color Text = Hex(0xE8ECFF);
        public static readonly Color Accent = Hex(0xFFC93C);     // CAPS LOCK, titles, banners
        public static readonly Color Danger = Hex(0xFF4D6D);

        /// <summary>Digit colour by value: cool violet for 1, hot magenta for 9, orange for 0 (the toughest).</summary>
        public static Color ForDigit(int digit)
        {
            if (digit == 0) return EnemyZero;
            return Color.Lerp(EnemyLow, EnemyHigh, Mathf.InverseLerp(1, 9, digit));
        }

        public static Color Hex(int rgb, float alpha = 1f) =>
            new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, alpha);
    }
}
