using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using LetterPlatformer.Sim;

namespace LetterPlatformer.Authoring
{
    /// <summary>
    /// Every step's input from a play-test, so a run that reaches the exit can be saved as the level's solution script
    /// (<c>frames N ...</c> lines for <see cref="SolutionRunner"/>). The sim is deterministic, so replaying the inputs
    /// replays the run exactly; the solution test then guards it against later edits.
    /// </summary>
    public sealed class InputRecording
    {
        private readonly List<PlayerInput> _frames = new List<PlayerInput>();

        public int Count => _frames.Count;
        public float Seconds => _frames.Count * World.Dt;

        public void Add(PlayerInput input) => _frames.Add(input);
        public void Clear() => _frames.Clear();

        /// <summary>Drop everything after the first <paramref name="count"/> steps (quick-load rewinds the recording too).</summary>
        public void Truncate(int count)
        {
            if (count < _frames.Count) _frames.RemoveRange(count, _frames.Count - count);
        }

        public InputRecording Clone()
        {
            var r = new InputRecording();
            r._frames.AddRange(_frames);
            return r;
        }

        public string ToScript(string header = null)
        {
            var sb = new StringBuilder();
            if (!string.IsNullOrEmpty(header))
                foreach (string line in header.Split('\n')) sb.Append("# ").Append(line).Append('\n');
            int i = 0;
            while (i < _frames.Count)
            {
                PlayerInput first = _frames[i];
                int n = 1;
                while (i + n < _frames.Count && SameHeld(_frames[i + n], first) && !HasEdge(_frames[i + n])) n++;
                sb.Append("frames ").Append(n.ToString(CultureInfo.InvariantCulture));
                if (first.MoveX > 0.5f) sb.Append(" right");
                else if (first.MoveX < -0.5f) sb.Append(" left");
                if (first.JumpHeld) sb.Append(" jump");
                if (first.Down) sb.Append(" down");
                if (first.JumpPressed) sb.Append(" !jump");
                if (first.ShiftPressed) sb.Append(" !shift");
                if (first.RestartPressed) sb.Append(" !restart");
                sb.Append('\n');
                i += n;
            }
            return sb.ToString();
        }

        private static int Dir(float x) => x > 0.5f ? 1 : x < -0.5f ? -1 : 0;

        private static bool SameHeld(PlayerInput a, PlayerInput b) =>
            Dir(a.MoveX) == Dir(b.MoveX) && a.JumpHeld == b.JumpHeld && a.Down == b.Down;

        private static bool HasEdge(PlayerInput p) => p.JumpPressed || p.ShiftPressed || p.RestartPressed;

        /// <summary>Inputs normalised to what a script can express (move is -1/0/1).</summary>
        public static PlayerInput Normalise(PlayerInput p)
        {
            p.MoveX = Dir(p.MoveX);
            return p;
        }

        public IReadOnlyList<PlayerInput> Frames => _frames;

        public static string Describe(World w) =>
            string.Format(CultureInfo.InvariantCulture, "recorded in the level editor {0:yyyy-MM-dd}: {1:0.0}s, {2} shifts, {3} deaths",
                DateTime.Now, w.Elapsed, w.Shifts, w.Deaths);
    }
}
