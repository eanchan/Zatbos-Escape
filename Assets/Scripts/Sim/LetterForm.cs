using System.Collections.Generic;
using UnityEngine;

namespace LetterPlatformer.Sim
{
    /// <summary>
    /// What a letter can do. One shared controller (<see cref="World"/>) reads these; a new letter is mostly data plus
    /// at most one ability flag. Sizes are in tiles; the box is anchored at its bottom centre.
    /// </summary>
    public sealed class LetterForm
    {
        public char Glyph;
        public float Width, Height;
        public float MoveSpeed = 7f;
        public float GroundAccel = 70f;
        public float AirAccel = 45f;
        public float GroundFriction = 80f;
        public float AirFriction = 25f;
        public float JumpHeight = 3f;
        public float Gravity = 40f;
        public float MaxFall = 20f;

        /// <summary>Heavy: pushes crates, holds plates, breaks cracked tiles, ignores springs/updrafts, sinks.</summary>
        public bool Heavy;
        /// <summary>Bounces off floors after a big fall and off walls at speed (o).</summary>
        public bool Bounces;
        /// <summary>Breaks cracked tiles it rolls into sideways at speed (O).</summary>
        public bool SideSmash;
        /// <summary>Slides down and jumps off walls (l).</summary>
        public bool WallJump;
        /// <summary>Standard rules: a shift doesn't grow this letter, it winds it up into <see cref="LetterForms.ZWound"/>
        /// (z).</summary>
        public bool SpringGrow;
        /// <summary>A wound-up spring (squat z): Shift releases it into the uppercase letter, which deflates back after
        /// <see cref="World.SpringHoldSeconds"/>.</summary>
        public bool Wound;

        public char Family => char.ToLowerInvariant(Glyph);
        public bool IsUpper => char.IsUpper(Glyph);
        public float JumpVelocity => Mathf.Sqrt(2f * Gravity * JumpHeight);

        public override string ToString() => Glyph.ToString();
    }

    public static class LetterForms
    {
        private static readonly Dictionary<char, LetterForm> Forms = new Dictionary<char, LetterForm>();

        static LetterForms()
        {
            // a / A: the baseline. Small and springy vs big and heavy.
            Add(new LetterForm { Glyph = 'a', Width = 0.7f, Height = 0.7f, MoveSpeed = 7f, JumpHeight = 3.4f });
            Add(new LetterForm
            {
                Glyph = 'A', Width = 1.4f, Height = 1.8f, MoveSpeed = 5f, JumpHeight = 1.3f, Heavy = true,
                GroundAccel = 50f, AirAccel = 30f,
            });

            // o / O: rolls. Slow to start, slow to stop, fast when going.
            Add(new LetterForm
            {
                Glyph = 'o', Width = 0.8f, Height = 0.8f, MoveSpeed = 11f, JumpHeight = 2.2f, Bounces = true,
                GroundAccel = 16f, AirAccel = 10f, GroundFriction = 5f, AirFriction = 2f,
            });
            Add(new LetterForm
            {
                Glyph = 'O', Width = 1.6f, Height = 1.6f, MoveSpeed = 10f, JumpHeight = 1.1f, Heavy = true, SideSmash = true,
                GroundAccel = 12f, AirAccel = 6f, GroundFriction = 4f, AirFriction = 2f,
            });


            // z / Z: a spring. A shift winds z up (squat, fits gaps nothing else does); Shift snaps it up into tall Z,
            // which deflates back into z.
            Add(new LetterForm { Glyph = 'z', Width = 0.7f, Height = 0.6f, MoveSpeed = 6.5f, JumpHeight = 3.0f, SpringGrow = true });
            Add(new LetterForm { Glyph = 'Z', Width = 1.2f, Height = 2.2f, MoveSpeed = 4.5f, JumpHeight = 1.6f });
            ZWound = new LetterForm { Glyph = 'z', Width = 0.7f, Height = 0.3f, MoveSpeed = 5.5f, JumpHeight = 2.4f, Wound = true };
        }

        /// <summary>z wound up by a shift (not in the table: it's a state of z, not a letter of its own).</summary>
        public static LetterForm ZWound { get; private set; }

        private static void Add(LetterForm f) => Forms[f.Glyph] = f;

        public static LetterForm Get(char glyph) => Forms.TryGetValue(glyph, out var f) ? f : null;
        public static bool IsFamily(char lower) => Forms.ContainsKey(lower) && Forms.ContainsKey(char.ToUpperInvariant(lower));
        public static IEnumerable<char> Families { get { foreach (var k in Forms.Keys) if (char.IsLower(k)) yield return k; } }

        /// <summary>The other case of the same letter (Shift).</summary>
        public static LetterForm Toggle(LetterForm f) =>
            Get(f.IsUpper ? char.ToLowerInvariant(f.Glyph) : char.ToUpperInvariant(f.Glyph));

        /// <summary>The <paramref name="family"/> letter in the same case as <paramref name="f"/> (swap stations).</summary>
        public static LetterForm WithFamily(LetterForm f, char family) =>
            Get(f.IsUpper ? char.ToUpperInvariant(family) : char.ToLowerInvariant(family));
    }
}
