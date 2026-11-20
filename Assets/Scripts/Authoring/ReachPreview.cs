using System.Collections.Generic;
using LetterPlatformer.Sim;
using UnityEngine;

namespace LetterPlatformer.Authoring
{
    /// <summary>
    /// "Where can I get from here?": simulates a handful of jumps from a spot with the real sim and returns the paths
    /// (player bottom-centre per step), so the editor can draw them over the level while you design gaps and ledges.
    /// </summary>
    public static class ReachPreview
    {
        public enum Kind { StandingJump, RunningJumpRight, RunningJumpLeft }

        public sealed class Arc
        {
            public Kind Kind;
            public readonly List<Vector2> Points = new List<Vector2>();
            public bool Died;
            public bool LandedOnOther; // ended on a different floor height than it started
        }

        public const float MaxSeconds = 2.5f;

        /// <summary>
        /// Arcs for <paramref name="form"/> standing at <paramref name="cell"/> (it drops to the floor first). Running
        /// jumps start at full speed, as if you'd had a run-up. Empty if the form
        /// doesn't fit there.
        /// </summary>
        public static List<Arc> Compute(LevelData level, Vector2Int cell, LetterForm form)
        {
            var arcs = new List<Arc>();
            var probe = new World(level);
            Vector2? spot = probe.FindSpot(cell.x + 0.5f, cell.y, form);
            if (spot == null) return arcs;

            // Settle onto the floor below the spot.
            probe.PlacePlayer(spot.Value.x, spot.Value.y, form);
            probe.Invulnerable = true;
            for (int i = 0; i < 180 && !probe.Player.Grounded; i++) probe.Step(default);
            if (!probe.Player.Grounded) return arcs;
            Vector2 start = new Vector2(probe.Player.X, probe.Player.Y);

            arcs.Add(Simulate(level, start, form, Kind.StandingJump, 0f));
            arcs.Add(Simulate(level, start, form, Kind.RunningJumpRight, 1f));
            arcs.Add(Simulate(level, start, form, Kind.RunningJumpLeft, -1f));
            return arcs;
        }

        private static Arc Simulate(LevelData level, Vector2 start, LetterForm form, Kind kind, float dir)
        {
            var arc = new Arc { Kind = kind };
            var w = new World(level);
            w.PlacePlayer(start.x, start.y, form);
            w.Player.Grounded = true;
            w.Player.VX = dir * form.MoveSpeed;
            arc.Points.Add(start);
            int steps = (int)(MaxSeconds / World.Dt);
            for (int i = 0; i < steps; i++)
            {
                var input = new PlayerInput { MoveX = dir, JumpHeld = true, JumpPressed = i == 0 };
                w.Step(input);
                Player p = w.Player;
                arc.Points.Add(new Vector2(p.X, p.Y));
                if (w.Dead) { arc.Died = true; break; }
                if (w.Completed) break;
                if (i > 2 && p.Grounded)
                {
                    arc.LandedOnOther = Mathf.Abs(p.Y - start.y) > 0.05f;
                    break;
                }
                if (p.Form != form) break; // hit a station
            }
            return arc;
        }
    }
}
