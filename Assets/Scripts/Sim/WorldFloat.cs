using UnityEngine;

namespace LetterPlatformer.Sim
{
    /// <summary>
    /// Water and updrafts hold things steady instead of bobbing them: crates and light letters ease to a resting height
    /// (in water: centre just under the surface; in an updraft: hovering on top of the column) and stop there, so you can
    /// stand on a floating crate. A heavy letter standing on a floating crate sinks it. Crates block an updraft: the air
    /// above a crate in the column doesn't push.
    /// </summary>
    public sealed partial class World
    {
        private const float FloatSpring = 8f;    // how fast a body eases to its resting height (1/s)
        private const float FloatMaxSpeed = 8f;
        /// <summary>How far below the surface a floating crate's centre sits (its top shows 0.5 minus this).</summary>
        public const float CrateSink = 0.35f;
        private const float FloatAccel = 80f;

        /// <summary>
        /// Where a floating body (bottom-centre x, bottom y, height h) wants its bottom to rest, or null if it isn't in
        /// water or an updraft. <paramref name="self"/> is the crate asking (it doesn't block its own updraft).
        /// </summary>
        private float? FloatTarget(float x, float bottom, float h, Crate self) => FloatTarget(x, bottom, h, self, out _);

        /// <param name="water">true if it's water holding the body up (else an updraft).</param>
        private float? FloatTarget(float x, float bottom, float h, Crate self, out bool water)
        {
            water = false;
            int cx = Mathf.FloorToInt(x);
            float cy = bottom + h * 0.5f;
            int wy = Mathf.FloorToInt(cy - 0.15f);
            int wc = Mathf.FloorToInt(cy);
            if (Tile(cx, wc) == TileType.Water || Tile(cx, wy) == TileType.Water)
            {
                int y = Tile(cx, wc) == TileType.Water ? wc : wy;
                while (Tile(cx, y + 1) == TileType.Water) y++;
                water = true;
                return y + 1 - h * 0.5f - (self != null ? CrateSink : 0.1f); // centre under the surface (crates ride low)
            }
            int y0 = Mathf.FloorToInt(bottom - 0.05f), y1 = Mathf.FloorToInt(bottom + h - Eps);
            for (int y = y0; y <= y1; y++)
            {
                if (!UpdraftActive(cx, y, self)) continue;
                int top = y;
                while (Tile(cx, top + 1) == TileType.Updraft) top++;
                return top + 1; // hover on top of the column
            }
            return null;
        }

        /// <summary>Does the updraft cell (x, y) push? Not if a crate sits in its column below it, or on its base (crates
        /// block the air).</summary>
        public bool UpdraftActive(int x, int y, Crate except = null)
        {
            if (Tile(x, y) != TileType.Updraft) return false;
            int bottom = y;
            while (Tile(x, bottom - 1) == TileType.Updraft) bottom--;
            foreach (Crate c in Crates)
            {
                if (!c.Active || c == except || Mathf.FloorToInt(c.X + 0.5f) != x) continue;
                // A crate in the column below this cell, or plugging the column's base, stops the air.
                if (c.Y + 1f <= y + 0.01f && c.Y + 1f >= bottom - 0.01f) return false;
            }
            return true;
        }

        /// <summary>Speed that eases a floating body towards its resting height and holds it there.</summary>
        private static float FloatVelocity(float vy, float diff)
        {
            float desired = Mathf.Clamp(diff * FloatSpring, -FloatMaxSpeed, FloatMaxSpeed);
            if (Mathf.Abs(diff) < 0.01f && Mathf.Abs(vy) < 0.4f) return diff / Dt; // settle exactly
            return Mathf.MoveTowards(vy, desired, FloatAccel * Dt);
        }

        private bool HeavyStandingOn(Crate c)
        {
            Player p = Player;
            if (Dead || !p.Form.Heavy) return false;
            Box pb = p.Box;
            return Mathf.Abs(pb.MinY - (c.Y + 1f)) < 0.06f && pb.MinX < c.X + 1f - Eps && pb.MaxX > c.X + Eps;
        }

        /// <summary>The player stands on crate <paramref name="c"/> (to ride it up).</summary>
        private bool StandingOn(Crate c)
        {
            if (Dead) return false;
            Box pb = Player.Box;
            return Mathf.Abs(pb.MinY - (c.Y + 1f)) < 0.06f && pb.MinX < c.X + 1f - Eps && pb.MaxX > c.X + Eps;
        }
    }
}
