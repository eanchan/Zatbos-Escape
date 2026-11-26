using UnityEngine;

namespace LetterPlatformer.Sim
{
    /// <summary>
    /// The shift rules: you grow only by collecting a shift pickup. A lands exactly on the pickup's mark with no
    /// momentum (mid-air, it drops straight down). Uppercase A is a turret: it can't walk or jump; holding left/right
    /// leans it (the other way steadies it) until it tips over that way, slowly (<see cref="TipSeconds"/>, pivoting on its foot, so it lands on its side
    /// about 1.6 tiles over, and can fall off a ledge); it can't stand back up. Shift fires a shot out of its tip (up, or
    /// the way it fell) and turns you back into a. Shots break cracked tiles and destroy numbers.
    /// z is a spring: a shift winds it up (squat: it fits under low ceilings `=` nothing else does). It stays wound until
    /// Shift releases it: it snaps up into Z, firing crates above it upwards, breaking cracked tiles and squishing numbers
    /// against a roof, then deflates back into z.
    /// </summary>
    public sealed partial class World
    {
        /// <summary>Only A shoots, for now.</summary>
        public static bool IsTurret(LetterForm f) => f != null && f.Glyph == 'A';

        /// <summary>How long A takes to fall over (it's slow on purpose; you can't fire mid-fall).</summary>
        public const float TipSeconds = 0.7f;
        /// <summary>How long ← / → must be held for A to lean all the way and start to fall.</summary>
        public const float LeanSeconds = 0.45f;
        /// <summary>How far A leans against something in the way (it can't fall that way).</summary>
        public const float LeanBlocked = 0.25f;
        /// <summary>How long a sprung Z stays up (settling down slowly) before it's z again.</summary>
        public const float SpringHoldSeconds = 0.45f;
        /// <summary>How far a shot knocks a crate (tiles), and how fast it slides.</summary>
        public const float CrateKnock = 2f;
        public const float CrateSlideSpeed = 8f;
        /// <summary>Near the end of a slide its speed is the distance left times this (1/s), down to a crawl of the minimum.</summary>
        public const float CrateSlideEase = 14f, CrateSlideMin = 2f;
        /// <summary>A charging number's speed (tiles/s) and how far it can see.</summary>
        public const float ChargerSpeed = 3.2f;
        public const float ChargerSight = 16f;
        /// <summary>A number hit by the snap is squished if there's a roof this close above it; otherwise it's flung up.</summary>
        public const float SquishHeadroom = 2f;
        /// <summary>Upward speed of a crate fired off by a spring (about 5 tiles high).</summary>
        public const float SpringLaunch = 20f;

        /// <summary>Collect the pickup at (x, y): grow (or wind up a spring) if there's room. Returns true if collected.</summary>
        private bool Collect(int x, int y)
        {
            Player p = Player;
            if (p.Form.SpringGrow)
            {
                // Wind the spring up: z squats down and stays like that until Shift.
                if (!TryChangeForm(LetterForms.ZWound, false)) return false;
                _tiles[y * Width + x] = TileType.Empty;
                Shifts++;
                Emit(SimEventType.Pickup, new Vector2(x + 0.5f, y + 0.5f));
                Emit(SimEventType.SpringWound, p.Center);
                return true;
            }
            if (p.Form.Wound) return false; // already wound
            LetterForm upper = LetterForms.Toggle(p.Form);
            if (upper == null) return false;
            // Grow exactly on the pickup's mark (so a puzzle can't be off by a pixel); else as near as it fits.
            float ox = p.X, oy = p.Y;
            p.X = x + 0.5f;
            p.Y = y;
            if (!TryChangeForm(upper, false))
            {
                p.X = ox;
                p.Y = oy;
                if (!TryChangeForm(upper, false)) return false;
            }
            _tiles[y * Width + x] = TileType.Empty;
            Shifts++;
            // No momentum: mid-air, it drops straight down.
            p.VX = 0f;
            p.VY = 0f;
            p.Grounded = false;
            p.Lean = 0f;
            p.HeldThroughGrow = Mathf.Abs(p.LastMove) > 0.01f;
            p.CanCut = false;
            p.JumpBuffer = 0f;
            Emit(SimEventType.Pickup, new Vector2(x + 0.5f, y + 0.5f));
            Emit(SimEventType.Shift, p.Center, 1f);
            return true;
        }

        /// <summary>Shift on a wound-up z: snap up into Z (if there's room), then deflate back after a moment.</summary>
        private void Release()
        {
            Player p = Player;
            LetterForm upper = LetterForms.Get(char.ToUpperInvariant(p.Form.Glyph));
            if (upper == null || !TryChangeForm(upper, false, punch: true))
            {
                Emit(SimEventType.ShiftBlocked, p.Center); // no room: stays wound
                return;
            }
            p.SpringHold = SpringHoldSeconds;
            p.VX = 0f;
            Box z = p.Box;
            SquishHazards(z, z.MaxY);
            // Numbers riding a crate it fired off go up with it.
            foreach (Crate c in _launched) SquishHazards(new Box(c.X, c.Y, c.X + 1f, c.Y + 1.15f), c.Y + 1f);
            Emit(SimEventType.Sprung, p.Center);
        }

        private void TickDeflate()
        {
            Player p = Player;
            p.SpringHold -= Dt;
            if (p.SpringHold > 0f) return;
            p.SpringHold = 0f;
            LetterForm small = LetterForms.Get(char.ToLowerInvariant(p.Form.Glyph));
            if (small != null && small != p.Form) TryChangeForm(small, true);
        }

        /// <summary>Numbers caught in the snap (inside <paramref name="spring"/>): squished against a roof, or flung up
        /// from <paramref name="top"/> if there's none close above.</summary>
        private void SquishHazards(Box spring, float top)
        {
            foreach (Hazard h in Hazards)
            {
                if (h.Y < -50f || !spring.Overlaps(h.Box, 0.02f)) continue;
                var room = new Box(h.X, top, h.X + Hazard.Size, top + Hazard.Size + SquishHeadroom);
                if (!Clear(room))
                {
                    Emit(SimEventType.HazardKilled, new Vector2(h.X + Hazard.Size * 0.5f, top), h.Digit);
                    h.X = h.Y = -100f;
                }
                else
                {
                    h.Y = top;
                    h.VY = SpringLaunch;
                }
            }
        }

        /// <summary>
        /// Holding ← / → leans A that way; at full lean it starts to fall over. Letting go lets it settle back, and
        /// pushing the other way steadies it faster (then, held, leans that way). Something in the way stops the lean
        /// short (with a bump).
        /// </summary>
        private void UpdateLean(float move)
        {
            Player p = Player;
            int dir = move > 0.01f ? 1 : move < -0.01f ? -1 : 0;
            float recover = 3f * Dt;
            if (!p.Grounded || dir == 0) { p.Lean = Mathf.MoveTowards(p.Lean, 0f, recover); return; }
            if (p.Lean != 0f && (p.Lean > 0f ? 1 : -1) != dir) { p.Lean = Mathf.MoveTowards(p.Lean, 0f, recover * 1.6f); return; }
            float next = p.Lean + dir * Dt / LeanSeconds;
            if (Mathf.Abs(next) > LeanBlocked && !Clear(LyingBox(dir)))
            {
                if (Mathf.Abs(p.Lean) < LeanBlocked) Emit(SimEventType.ShiftBlocked, p.Center);
                p.Lean = dir * LeanBlocked;
                return;
            }
            if (Mathf.Abs(next) >= 1f)
            {
                p.Lean = 0f;
                TryTip(dir);
                return;
            }
            p.Lean = next;
        }

        /// <summary>
        /// Start tipping A over to <paramref name="dir"/> (-1 / +1), pivoting on that foot. Takes <see cref="TipSeconds"/>;
        /// it needs room to land, so anything in the way stops it before it starts.
        /// </summary>
        public bool TryTip(int dir)
        {
            Player p = Player;
            if (p.TipDir != 0 || p.Tilt != 0) return false;
            if (!Clear(LyingBox(dir)))
            {
                Emit(SimEventType.ShiftBlocked, p.Center);
                return false;
            }
            p.TipDir = dir;
            p.TipTime = 0f;
            p.VX = 0f;
            Emit(SimEventType.TipStart, p.Center, dir);
            return true;
        }

        /// <summary>Where A ends up lying after tipping to <paramref name="dir"/> from where it stands.</summary>
        private Box LyingBox(int dir)
        {
            Player p = Player;
            Box b = p.Box;
            float w = p.Form.Height, h = p.Form.Width; // lying down
            float minX = dir > 0 ? b.MaxX : b.MinX - w;
            return new Box(minX, b.MinY, minX + w, b.MinY + h);
        }

        /// <summary>The fall lands: A lies on its side (or, mostly over an edge, topples off).</summary>
        private void FinishTip()
        {
            Player p = Player;
            int dir = p.TipDir;
            p.TipDir = 0;
            p.TipTime = 0f;
            Box nb = LyingBox(dir);
            if (!Clear(nb)) return; // something moved in the way: it rocks back up
            // Mostly over the edge? It topples off rather than balancing on its toe.
            int below = Mathf.FloorToInt(nb.MinY - 0.05f);
            float cx = (nb.MinX + nb.MaxX) * 0.5f;
            if (!Supports(Mathf.FloorToInt(cx), below))
            {
                int x0 = Mathf.FloorToInt(nb.MinX + Eps), x1 = Mathf.FloorToInt(nb.MaxX - Eps);
                float shift = 0f;
                if (dir > 0) { for (int x = x0; x <= x1; x++) if (Supports(x, below)) shift = x + 1 - nb.MinX; }
                else { for (int x = x1; x >= x0; x--) if (Supports(x, below)) shift = x - nb.MaxX; }
                var slid = new Box(nb.MinX + shift, nb.MinY, nb.MaxX + shift, nb.MaxY);
                if (shift != 0f && Clear(slid)) nb = slid;
            }
            p.Tilt = dir;
            p.X = (nb.MinX + nb.MaxX) * 0.5f;
            p.VX = 0f;
            p.Grounded = false; // it may have tipped over an edge
            Emit(SimEventType.Tip, new Vector2(p.X, p.Y), dir);
        }

        /// <summary>Nothing solid (tiles, closed doors, crates) in <paramref name="b"/>.</summary>
        private bool Clear(Box b)
        {
            int x0 = Mathf.FloorToInt(b.MinX + Eps), x1 = Mathf.FloorToInt(b.MaxX - Eps);
            int y0 = Mathf.FloorToInt(b.MinY + Eps), y1 = Mathf.FloorToInt(b.MaxY - Eps);
            for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                if (SolidOverlaps(x, y, b)) return false;
            }
            foreach (Crate c in Crates)
                if (c.Active && b.Overlaps(c.Box)) return false;
            return true;
        }

        /// <summary>Shoot out of A's tip and become a again.</summary>
        private void Fire()
        {
            Player p = Player;
            Box b = p.Box;
            Vector2 aim = p.Aim;
            Vector2 tip = p.Tilt == 0 ? new Vector2(p.X, b.MaxY)
                : new Vector2(p.Tilt > 0 ? b.MaxX : b.MinX, b.MinY + b.Height * 0.5f);
            LetterForm small = LetterForms.Toggle(p.Form);
            int tilt = p.Tilt;
            p.Tilt = 0;
            if (!TryChangeForm(small, false))
            {
                p.Tilt = tilt;
                Emit(SimEventType.ShiftBlocked, p.Center);
                return;
            }
            Shots.Add(new Shot { X = tip.x, Y = tip.y, Dir = aim });
            Emit(SimEventType.Shoot, tip, tilt);
        }

        private void StepShots()
        {
            for (int i = Shots.Count - 1; i >= 0; i--)
            {
                Shot s = Shots[i];
                // Sub-steps so a fast shot can't skip through a tile.
                float dist = Shot.Speed * Dt;
                int n = Mathf.CeilToInt(dist / 0.25f);
                for (int k = 0; k < n && s.Active; k++)
                {
                    s.X += s.Dir.x * dist / n;
                    s.Y += s.Dir.y * dist / n;
                    ShotContact(s);
                }
                if (!s.Active || s.X < -2f || s.Y < -2f || s.X > Width + 2f || s.Y > Height + 2f) Shots.RemoveAt(i);
            }
        }

        /// <summary>A shot knocks a crate <see cref="CrateKnock"/> tiles: sideways it slides (pushing crates in the way,
        /// stopping at walls); from below it pops up that high and falls back.</summary>
        private void Knock(Crate c, Vector2 dir)
        {
            if (dir.x != 0f)
            {
                c.SlideLeft = CrateKnock;
                c.SlideDir = dir.x > 0f ? 1 : -1;
            }
            else if (dir.y > 0f) c.VY = Mathf.Sqrt(2f * 40f * CrateKnock);
            Emit(SimEventType.CrateLand, c.Box.Center);
        }

        /// <summary>A charging number (9): waits until it sees you on its level, then runs at you.</summary>
        private void StepCharger(Hazard h)
        {
            var ctx = new MoveCtx();
            h.VY = Mathf.Max(h.VY - 40f * Dt, -20f);
            float dy = h.VY * Dt;
            float my = SweepY(h.Box, dy, ctx);
            if (Mathf.Abs(my) < Mathf.Abs(dy) - 1e-5f) h.VY = 0f;
            h.Y += my;
            if (Sees(h)) h.Dir = Player.X > h.X + Hazard.Size * 0.5f ? 1 : -1;
            if (h.Dir == 0) return;
            float dx = h.Dir * ChargerSpeed * Dt;
            float mx = SweepX(h.Box, dx, ctx);
            bool grounded = h.VY == 0f;
            if (Mathf.Abs(mx) >= Mathf.Abs(dx) - 1e-5f) h.X += mx;
            else if (!(grounded && TryStepUp(h, dx, ctx))) { h.X += mx; h.Dir = 0; } // hit a wall: wait again
        }

        /// <summary>Can number <paramref name="h"/> see you: you're level with it, near enough, nothing solid between.</summary>
        private bool Sees(Hazard h)
        {
            Player p = Player;
            if (Dead || h.Y < -50f) return false;
            Box pb = p.Box;
            float eye = h.Y + Hazard.Size * 0.5f;
            if (pb.MinY > h.Y + Hazard.Size + 0.3f || pb.MaxY < h.Y - 0.3f) return false;
            float hx = h.X + Hazard.Size * 0.5f;
            if (Mathf.Abs(p.X - hx) > ChargerSight) return false;
            int y = Mathf.FloorToInt(eye);
            int x0 = Mathf.FloorToInt(Mathf.Min(hx, p.X)), x1 = Mathf.FloorToInt(Mathf.Max(hx, p.X));
            var ray = new Box(Mathf.Min(hx, p.X), eye - 0.05f, Mathf.Max(hx, p.X), eye + 0.05f);
            for (int x = x0; x <= x1; x++)
                if (SolidOverlaps(x, y, ray)) return false;
            return !CrateBlocksView(ray);
        }

        private void ShotContact(Shot s)
        {
            Box b = s.Box;
            foreach (Hazard h in Hazards)
            {
                if (h.Y < -50f || !b.Overlaps(h.Box)) continue;
                Emit(SimEventType.HazardKilled, h.Box.Center, h.Digit);
                h.X = h.Y = -100f;
                s.Active = false;
            }
            int x0 = Mathf.FloorToInt(b.MinX + Eps), x1 = Mathf.FloorToInt(b.MaxX - Eps);
            int y0 = Mathf.FloorToInt(b.MinY + Eps), y1 = Mathf.FloorToInt(b.MaxY - Eps);
            bool stop = !s.Active;
            for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                TileType t = Tile(x, y);
                if (t == TileType.Cracked) { Break(x, y); stop = true; }
                else if (SolidOverlaps(x, y, b)) stop = true;
            }
            foreach (Crate c in Crates)
            {
                if (!c.Active || !b.Overlaps(c.Box)) continue;
                if (!stop) Knock(c, s.Dir);
                stop = true;
            }
            if (!stop) return;
            s.Active = false;
            Emit(SimEventType.ShotHit, new Vector2(s.X, s.Y));
        }
    }
}
