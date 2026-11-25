using UnityEngine;

namespace LetterPlatformer.Sim
{
    /// <summary>
    /// How numbers meet the rest of the world: crates that hit them knock them out, walkers step up small lips (onto
    /// floating crates) and see crate tops as floor, numbers weigh down plates, and crates block a charger's view.
    /// </summary>
    public sealed partial class World
    {
        /// <summary>The tallest lip (a floating crate's top above the shore) a walking number steps up onto.</summary>
        public const float NumberStepUp = 0.5f;

        /// <summary>A crate that is falling, sinking or sliding knocks out any number it runs into.</summary>
        private void CrateCrush(Crate c)
        {
            Box cb = c.Box.Shrink(0.1f);
            foreach (Hazard h in Hazards)
            {
                if (h.Y < -50f || !cb.Overlaps(h.Box, 0f)) continue;
                Emit(SimEventType.HazardKilled, h.Box.Center, h.Digit);
                h.X = h.Y = -100f;
            }
        }

        /// <summary>A rising crate lifts the numbers standing on it (like it lifts you).</summary>
        private void CarryNumbers(Crate c, float dy)
        {
            float top = c.Y - dy + 1f;
            foreach (Hazard h in Hazards)
            {
                if (h.Y < -50f || h.Kind == HazardKind.Vertical || Mathf.Abs(h.Y - top) > 0.05f) continue;
                if (h.X + Hazard.Size <= c.X || h.X >= c.X + 1f) continue;
                h.Y += SweepY(h.Box, dy, new MoveCtx());
            }
        }

        /// <summary>Is there floor (a tile, or a crate's top) under a walking number's next step? Drops of up to half a
        /// tile count as floor, so a number walks off a floating crate onto the shore.</summary>
        private bool WalkerSupported(float probeX, float feet)
        {
            int x = Mathf.FloorToInt(probeX);
            if (TileSupports(x, Mathf.FloorToInt(feet - 0.1f)) || TileSupports(x, Mathf.FloorToInt(feet - NumberStepUp))) return true;
            foreach (Crate c in Crates)
            {
                if (!c.Active || probeX < c.X || probeX > c.X + 1f) continue;
                float top = c.Y + 1f;
                if (top <= feet + NumberStepUp + 0.05f && top >= feet - NumberStepUp - 0.05f) return true; // a lip it can step onto, or a small drop
            }
            return false;
        }

        private bool TileSupports(int x, int y)
        {
            TileType t = Tile(x, y);
            if (t == TileType.Solid || t == TileType.Cracked || t == TileType.Bridge || t == TileType.Overhang) return true;
            return t == TileType.Door && !DoorOpenAt(x, y);
        }

        /// <summary>A walking number blocked by a low lip climbs onto it. Returns how far it got along x.</summary>
        private bool TryStepUp(Hazard h, float dx, MoveCtx ctx)
        {
            Box b = h.Box;
            if (SweepY(b, NumberStepUp, ctx) < NumberStepUp - 1e-4f) return false;
            var raised = new Box(b.MinX, b.MinY + NumberStepUp, b.MaxX, b.MaxY + NumberStepUp);
            float mx = SweepX(raised, dx, ctx);
            if (Mathf.Abs(mx) < Mathf.Abs(dx) - 1e-5f) return false;
            var over = new Box(raised.MinX + mx, raised.MinY, raised.MaxX + mx, raised.MaxY);
            float down = SweepY(over, -NumberStepUp, ctx);
            if (down <= -NumberStepUp + 1e-4f) return false; // nothing to step onto
            h.X += mx;
            h.Y += NumberStepUp + down;
            h.VY = 0f;
            return true;
        }

        private bool NumberOnPlate(in Box zone)
        {
            foreach (Hazard h in Hazards)
                if (h.Y > -50f && h.Box.Overlaps(zone)) return true;
            return false;
        }

        private bool CrateBlocksView(in Box ray)
        {
            foreach (Crate c in Crates)
                if (c.Active && c.Box.Shrink(0.1f).Overlaps(ray)) return true; // it sees over a floating crate's lip
            return false;
        }
    }
}
