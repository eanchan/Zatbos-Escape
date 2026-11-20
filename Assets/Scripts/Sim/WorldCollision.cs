using UnityEngine;

namespace LetterPlatformer.Sim
{
    /// <summary>Swept AABB movement against the tile grid and crates. Fills <c>_hits</c> with the blockers at the limit.</summary>
    public sealed partial class World
    {
        private struct MoveCtx
        {
            public bool IsPlayer;
            public bool DropThrough;
            public bool PlayerSolid;
            public Crate Self;
        }

        private struct Hit
        {
            public int X, Y;
            public Crate Crate;
        }

        /// <summary>Where the solid part of a low-ceiling tile starts, above its cell's bottom.</summary>
        public const float OverhangBottom = 0.4f;

        /// <summary>Does the solid part of tile (x, y) overlap <paramref name="b"/>? (Solid, cracked, closed doors, low
        /// ceilings' top halves. Outside the level counts as solid, except below it.)</summary>
        public bool SolidOverlaps(int x, int y, in Box b)
        {
            if (x < 0 || x >= Width || y >= Height) return true;
            if (y < 0) return false;
            switch (_tiles[y * Width + x])
            {
                case TileType.Solid:
                case TileType.Cracked:
                    return true;
                case TileType.Door:
                    return !DoorOpenAt(x, y);
                case TileType.Overhang:
                    return b.MaxY > y + OverhangBottom + Eps;
                default:
                    return false;
            }
        }

        private bool CellBlocks(int x, int y, in Box b, int dirY, in MoveCtx ctx)
        {
            if (x < 0 || x >= Width || y >= Height) return true;
            if (y < 0) return false;
            switch (_tiles[y * Width + x])
            {
                case TileType.Solid:
                case TileType.Cracked:
                    return true;
                case TileType.Door:
                    return !DoorOpenAt(x, y);
                case TileType.Bridge:
                    return dirY < 0 && !ctx.DropThrough && b.MinY >= y + 1f - 0.01f;
                case TileType.Overhang:
                    // Sideways: only if the box reaches its solid top half. Up/down: the sweeps use its real edges.
                    return dirY != 0 || b.MaxY > y + OverhangBottom + Eps;
                default:
                    return false;
            }
        }

        /// <summary>Bottom edge of the solid part of a blocking cell (moving up into it).</summary>
        private float CellBottom(int x, int y) => Tile(x, y) == TileType.Overhang ? y + OverhangBottom : y;

        private void Consider(ref float allowed, float candidate, bool positive, Hit hit)
        {
            if (positive ? candidate < allowed - 1e-5f : candidate > allowed + 1e-5f)
            {
                allowed = candidate;
                _hits.Clear();
                _hits.Add(hit);
            }
            else if (Mathf.Abs(candidate - allowed) <= 1e-5f) _hits.Add(hit);
        }

        private float SweepX(Box b, float dx, MoveCtx ctx, bool includeCrates = true)
        {
            _hits.Clear();
            if (dx == 0f) return 0f;
            float allowed = dx;
            bool pos = dx > 0f;
            int y0 = Mathf.FloorToInt(b.MinY + Eps), y1 = Mathf.FloorToInt(b.MaxY - Eps);
            if (pos)
            {
                int xa = Mathf.FloorToInt(b.MaxX - Eps), xb = Mathf.FloorToInt(b.MaxX + dx);
                for (int x = xa; x <= xb; x++)
                {
                    if (x < b.MaxX - Eps) continue;
                    for (int y = y0; y <= y1; y++)
                        if (CellBlocks(x, y, b, 0, ctx)) Consider(ref allowed, x - b.MaxX, true, new Hit { X = x, Y = y });
                }
            }
            else
            {
                int xa = Mathf.FloorToInt(b.MinX + dx), xb = Mathf.FloorToInt(b.MinX + Eps) - 1;
                for (int x = xb; x >= xa; x--)
                {
                    if (x + 1f > b.MinX + Eps) continue;
                    for (int y = y0; y <= y1; y++)
                        if (CellBlocks(x, y, b, 0, ctx)) Consider(ref allowed, x + 1f - b.MinX, false, new Hit { X = x, Y = y });
                }
            }
            if (includeCrates)
            {
                foreach (Crate c in Crates)
                {
                    if (c == ctx.Self || !c.Active) continue;
                    Box cb = c.Box;
                    if (!(cb.MinY < b.MaxY - Eps && cb.MaxY > b.MinY + Eps)) continue;
                    if (pos && cb.MinX >= b.MaxX - Eps && cb.MinX < b.MaxX + allowed + 1e-5f)
                        Consider(ref allowed, cb.MinX - b.MaxX, true, new Hit { Crate = c });
                    else if (!pos && cb.MaxX <= b.MinX + Eps && cb.MaxX > b.MinX + allowed - 1e-5f)
                        Consider(ref allowed, cb.MaxX - b.MinX, false, new Hit { Crate = c });
                }
            }
            return pos ? Mathf.Max(0f, allowed) : Mathf.Min(0f, allowed);
        }

        private float SweepY(Box b, float dy, MoveCtx ctx, bool includeCrates = true)
        {
            _hits.Clear();
            if (dy == 0f) return 0f;
            float allowed = dy;
            bool pos = dy > 0f;
            int x0 = Mathf.FloorToInt(b.MinX + Eps), x1 = Mathf.FloorToInt(b.MaxX - Eps);
            if (pos)
            {
                int ya = Mathf.FloorToInt(b.MaxY - Eps), yb = Mathf.FloorToInt(b.MaxY + dy);
                for (int y = ya; y <= yb; y++)
                {
                    for (int x = x0; x <= x1; x++)
                    {
                        float bottom = CellBottom(x, y);
                        if (bottom < b.MaxY - Eps) continue;
                        if (CellBlocks(x, y, b, 1, ctx)) Consider(ref allowed, bottom - b.MaxY, true, new Hit { X = x, Y = y });
                    }
                }
            }
            else
            {
                int ya = Mathf.FloorToInt(b.MinY + dy), yb = Mathf.FloorToInt(b.MinY + Eps) - 1;
                for (int y = yb; y >= ya; y--)
                {
                    if (y + 1f > b.MinY + Eps) continue;
                    for (int x = x0; x <= x1; x++)
                        if (CellBlocks(x, y, b, -1, ctx)) Consider(ref allowed, y + 1f - b.MinY, false, new Hit { X = x, Y = y });
                }
            }
            if (includeCrates)
            {
                foreach (Crate c in Crates)
                {
                    if (c == ctx.Self || !c.Active) continue;
                    Box cb = c.Box;
                    if (!(cb.MinX < b.MaxX - Eps && cb.MaxX > b.MinX + Eps)) continue;
                    if (pos && cb.MinY >= b.MaxY - Eps && cb.MinY < b.MaxY + allowed + 1e-5f)
                        Consider(ref allowed, cb.MinY - b.MaxY, true, new Hit { Crate = c });
                    else if (!pos && cb.MaxY <= b.MinY + Eps && cb.MaxY > b.MinY + allowed - 1e-5f)
                        Consider(ref allowed, cb.MaxY - b.MinY, false, new Hit { Crate = c });
                }
            }
            if (ctx.PlayerSolid && !pos && !Dead)
            {
                Box pb = Player.Box;
                if (pb.MinX < b.MaxX - Eps && pb.MaxX > b.MinX + Eps && pb.MaxY <= b.MinY + Eps && pb.MaxY > b.MinY + allowed - 1e-5f)
                    Consider(ref allowed, pb.MaxY - b.MinY, false, new Hit { X = -1, Y = -1 });
            }
            return pos ? Mathf.Max(0f, allowed) : Mathf.Min(0f, allowed);
        }
    }
}
