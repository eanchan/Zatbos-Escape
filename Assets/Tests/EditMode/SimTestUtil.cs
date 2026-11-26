using LetterPlatformer.Sim;
using NUnit.Framework;

namespace LetterPlatformer.Tests
{
    internal static class SimTestUtil
    {
        /// <summary>A small test level (not whole screens). Rows are top to bottom.</summary>
        public static World Make(string start, params string[] rows) =>
            new World(LevelParser.Parse("test", $"start: {start}\nscreen: 32x18\n---\n" + string.Join("\n", rows), requireWholeScreens: false));

        public static World MakeStandard(string start, params string[] rows) => Make(start, rows);

        public static World Make(params string[] rows) => Make("a", rows);

        public static void Steps(World w, int n, PlayerInput input = default)
        {
            for (int i = 0; i < n; i++) w.Step(input);
        }

        public static void Seconds(World w, float s, PlayerInput input = default) => Steps(w, (int)(s / World.Dt), input);

        public static void Settle(World w) => Seconds(w, 0.5f);

        /// <summary>Grow or shrink right where you are (what a shift pickup does, minus the pickup), to test growing.</summary>
        public static void Shift(World w)
        {
            w.TryChangeForm(LetterForms.Toggle(w.Player.Form), true);
            w.Step(default);
        }

        public static SolutionRunner.Result Run(World w, string script)
        {
            var r = SolutionRunner.Run(w, script, tracePath: true);
            return r;
        }

        /// <summary>Peak height reached by a full jump from standing.</summary>
        public static float MeasureJump(World w)
        {
            Settle(w);
            float y0 = w.Player.Y, peak = y0;
            w.Step(new PlayerInput { JumpPressed = true, JumpHeld = true });
            for (int i = 0; i < 120; i++)
            {
                w.Step(new PlayerInput { JumpHeld = true });
                if (w.Player.Y > peak) peak = w.Player.Y;
            }
            Assert.That(w.Player.Grounded, Is.True, "landed again");
            return peak - y0;
        }
    }
}
