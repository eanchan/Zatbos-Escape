using UnityEngine;

namespace LetterPlatformer.Sim
{
    /// <summary>
    /// Hooks for the level editor: put the player anywhere, copy a running world (quick save), and carry a running
    /// world's state over onto an edited version of its level (so you can tweak a room and carry on where you were).
    /// </summary>
    public sealed partial class World
    {
        /// <summary>Hazards don't hurt (falling out of the level still restarts the screen).</summary>
        public bool Invulnerable;

        /// <summary>Cut-scenes that already played this attempt (by name). Presentation state; the sim never reads it.</summary>
        public readonly System.Collections.Generic.HashSet<string> FiredScenes = new System.Collections.Generic.HashSet<string>();

        /// <summary>Mark the level's start scenes as played (tests started mid-level shouldn't open with them).</summary>
        public void SkipStartScenes()
        {
            foreach (SceneDef s in Level.Scenes)
                if (s.Trigger == SceneTrigger.Start) FiredScenes.Add(s.Name);
        }

        /// <summary>True if a box of <paramref name="form"/> standing at (x, y) overlaps nothing solid.</summary>
        public bool Fits(float x, float y, LetterForm form)
        {
            Box b = Box.FromBottomCenter(x, y, form.Width, form.Height);
            int x0 = Mathf.FloorToInt(b.MinX + Eps), x1 = Mathf.FloorToInt(b.MaxX - Eps);
            int y0 = Mathf.FloorToInt(b.MinY + Eps), y1 = Mathf.FloorToInt(b.MaxY - Eps);
            for (int cy = y0; cy <= y1; cy++)
            for (int cx = x0; cx <= x1; cx++)
            {
                if (cx < 0 || cx >= Width || cy < 0 || cy >= Height) return false;
                if (SolidOverlaps(cx, cy, b)) return false;
            }
            foreach (Crate c in Crates)
                if (c.Active && b.Overlaps(c.Box)) return false;
            return true;
        }

        /// <summary>
        /// The nearest spot to (x, y) where <paramref name="form"/> fits, preferring up (onto the block you clicked) over
        /// sideways. Null if nothing fits within a few tiles.
        /// </summary>
        public Vector2? FindSpot(float x, float y, LetterForm form)
        {
            Vector2? best = null;
            float bestCost = float.MaxValue;
            for (int up = 0; up <= 8; up++)
            for (int side = -4; side <= 4; side++)
            {
                float cost = up + Mathf.Abs(side) * 1.5f;
                if (cost >= bestCost) continue;
                float px = x + side * 0.5f, py = y + up * 0.5f;
                if (!Fits(px, py, form)) continue;
                best = new Vector2(px, py);
                bestCost = cost;
            }
            return best;
        }

        /// <summary>
        /// Move the player (bottom centre) and set its form, standing still. With <paramref name="checkpoint"/>, R and
        /// deaths come back here.
        /// </summary>
        public void PlacePlayer(float x, float y, LetterForm form, bool checkpoint = true)
        {
            Player p = Player;
            p.Form = form ?? p.Form;
            p.X = x;
            p.Y = y;
            p.VX = p.VY = 0f;
            p.Grounded = p.InWater = p.InUpdraft = p.Pushing = false;
            p.Coyote = p.JumpBuffer = p.ControlLock = 0f;
            p.CanCut = false;
            p.Tilt = 0;
            p.TipDir = 0;
            p.TipTime = 0f;
            p.Lean = 0f;
            p.HeldThroughGrow = false;
            p.SpringHold = 0f;
            p.RollDir = 0;
            Dead = false;
            Completed = false;
            Screen = Level.ScreenOf(p.Center);
            if (checkpoint)
            {
                _pendingCheckpoint = false;
                _checkpoint = _levelStart = TakeSnapshot();
            }
        }

        /// <summary>An independent copy of this world, mid-flight (for quick save / load).</summary>
        public World Fork()
        {
            var w = new World(Level);
            w.CopyStateFrom(this, Vector2Int.zero);
            return w;
        }

        /// <summary>
        /// Take over <paramref name="src"/>'s state: the player exactly (position, speed, form, timers), counters, doors,
        /// and the checkpoint. If src ran on a different (edited) version of this level, cells that weren't edited keep
        /// src's state (broken cracks stay broken) and crates/hazards are matched by their spawn cell; new ones start
        /// fresh, removed ones are gone. <paramref name="offset"/> is how far src's grid moved (screens added left/below).
        /// </summary>
        public void CopyStateFrom(World src, Vector2Int offset)
        {
            Snapshot now = Map(src.TakeSnapshot(), src, offset);
            Snapshot checkpoint = Map(src._checkpoint, src, offset);
            Snapshot start = Map(src._levelStart, src, offset);
            Restore(now);
            _checkpoint = checkpoint;
            _levelStart = start;

            Player s = src.Player, p = Player;
            p.VX = s.VX; p.VY = s.VY;
            p.Grounded = s.Grounded; p.InWater = s.InWater; p.InUpdraft = s.InUpdraft; p.Pushing = s.Pushing;
            p.Coyote = s.Coyote; p.JumpBuffer = s.JumpBuffer; p.ControlLock = s.ControlLock; p.CanCut = s.CanCut;
            p.LastMove = s.LastMove;
            p.TipDir = s.TipDir; p.TipTime = s.TipTime; p.Lean = s.Lean; p.HeldThroughGrow = s.HeldThroughGrow;
            p.RollDir = s.RollDir;
            p.RollCharge = s.RollCharge;
            Shifts = src.Shifts;
            Deaths = src.Deaths;
            Elapsed = src.Elapsed;
            StepCount = src.StepCount;
            Dead = src.Dead;
            _deathTimer = src._deathTimer;
            _pendingCheckpoint = src._pendingCheckpoint;
            Invulnerable = src.Invulnerable;
            FiredScenes.Clear();
            FiredScenes.UnionWith(src.FiredScenes);
            Screen = Level.ScreenOf(p.Center);
            _events.Clear();
        }

        private Snapshot Map(Snapshot s, World src, Vector2Int offset)
        {
            if (src.Level == Level && offset == Vector2Int.zero)
                return Clone(s);

            var m = new Snapshot
            {
                Tiles = (TileType[])Level.Tiles.Clone(),
                Crates = new float[Crates.Count * 4],
                Hazards = new float[Hazards.Count * 4],
                PlayerX = s.PlayerX + offset.x,
                PlayerY = s.PlayerY + offset.y,
                Form = s.Form,
                Tilt = s.Tilt,
                SpringHold = s.SpringHold,
                Channels = CopyChannels(s.Channels),
            };
            m.Screen = Level.ScreenOf(new Vector2(m.PlayerX, m.PlayerY + m.Form.Height * 0.5f));

            LevelData from = src.Level;
            for (int y = 0; y < from.Height; y++)
            for (int x = 0; x < from.Width; x++)
            {
                int tx = x + offset.x, ty = y + offset.y;
                if (!Level.InBounds(tx, ty) || from.GlyphAt(x, y) != Level.GlyphAt(tx, ty)) continue;
                m.Tiles[ty * Width + tx] = s.Tiles[y * from.Width + x];
            }

            var usedCrate = new bool[from.Crates.Count];
            for (int j = 0; j < Level.Crates.Count; j++)
            {
                Vector2Int cell = Level.Crates[j];
                m.Crates[j * 4] = cell.x; m.Crates[j * 4 + 1] = cell.y; m.Crates[j * 4 + 2] = 0f; m.Crates[j * 4 + 3] = 1f;
                for (int i = 0; i < from.Crates.Count; i++)
                {
                    if (usedCrate[i] || from.Crates[i] + offset != cell) continue;
                    usedCrate[i] = true;
                    m.Crates[j * 4] = s.Crates[i * 4] + offset.x;
                    m.Crates[j * 4 + 1] = s.Crates[i * 4 + 1] + offset.y;
                    m.Crates[j * 4 + 2] = s.Crates[i * 4 + 2];
                    m.Crates[j * 4 + 3] = s.Crates[i * 4 + 3];
                    break;
                }
            }

            var usedHazard = new bool[from.Hazards.Count];
            for (int j = 0; j < Level.Hazards.Count; j++)
            {
                HazardSpawn spawn = Level.Hazards[j];
                Hazard fresh = Hazards[j];
                m.Hazards[j * 4] = fresh.X; m.Hazards[j * 4 + 1] = fresh.Y; m.Hazards[j * 4 + 2] = 0f; m.Hazards[j * 4 + 3] = 1f;
                for (int i = 0; i < from.Hazards.Count; i++)
                {
                    if (usedHazard[i] || from.Hazards[i].Cell + offset != spawn.Cell || from.Hazards[i].Digit != spawn.Digit) continue;
                    usedHazard[i] = true;
                    m.Hazards[j * 4] = s.Hazards[i * 4] + offset.x;
                    m.Hazards[j * 4 + 1] = s.Hazards[i * 4 + 1] + offset.y;
                    m.Hazards[j * 4 + 2] = s.Hazards[i * 4 + 2];
                    m.Hazards[j * 4 + 3] = s.Hazards[i * 4 + 3];
                    break;
                }
            }
            return m;
        }

        private bool[] CopyChannels(bool[] from)
        {
            var c = new bool[_channelOpen.Length];
            for (int i = 0; i < c.Length && i < from.Length; i++) c[i] = from[i];
            return c;
        }

        private static Snapshot Clone(Snapshot s) => new Snapshot
        {
            Tiles = (TileType[])s.Tiles.Clone(),
            Crates = (float[])s.Crates.Clone(),
            Hazards = (float[])s.Hazards.Clone(),
            PlayerX = s.PlayerX, PlayerY = s.PlayerY, Form = s.Form, Tilt = s.Tilt,
            SpringHold = s.SpringHold, Channels = (bool[])s.Channels.Clone(), Screen = s.Screen,
        };
    }
}
