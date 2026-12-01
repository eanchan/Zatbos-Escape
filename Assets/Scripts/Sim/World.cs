using System.Collections.Generic;
using UnityEngine;

namespace LetterPlatformer.Sim
{
    /// <summary>
    /// The whole game rule set, as plain C# so it is deterministic and testable without a scene. Fixed 60 Hz steps.
    /// Kinematic movement against the tile grid (move X, then Y); crates and hazards are simple boxes.
    /// The Unity side (LevelView) only renders this state and reacts to <see cref="DrainEvents"/>.
    /// </summary>
    public sealed partial class World
    {
        public const float Dt = 1f / 60f;
        public const float Eps = 0.001f;
        public const float BreakSpeed = 6f;
        public const float SpringHeight = 6.5f;
        public const float DeathFreeze = 0.6f;
        public const float KillPlaneMargin = 3f;

        public readonly LevelData Level;
        public readonly Player Player = new Player();
        public readonly List<Crate> Crates = new List<Crate>();
        public readonly List<Hazard> Hazards = new List<Hazard>();
        public readonly List<Shot> Shots = new List<Shot>();

        public int Width => Level.Width;
        public int Height => Level.Height;
        /// <summary>Any door open (for the view's refresh). Doors open per wiring channel: <see cref="DoorOpenAt"/>.</summary>
        public bool DoorsOpen
        {
            get
            {
                foreach (bool o in _channelOpen) if (o) return true;
                return false;
            }
        }
        public bool Completed { get; private set; }
        public bool Dead { get; private set; }
        public int Shifts { get; private set; }
        public int Deaths { get; private set; }
        public float Elapsed { get; private set; }
        public int StepCount { get; private set; }
        public Vector2Int Screen { get; private set; }
        public Vector2 Checkpoint => new Vector2(_checkpoint.PlayerX, _checkpoint.PlayerY);

        private readonly TileType[] _tiles;
        private readonly List<Vector2Int> _plates = new List<Vector2Int>();
        private readonly List<Vector2Int> _doors = new List<Vector2Int>();
        private bool[] _channelOpen = new bool[1];
        private readonly List<SimEvent> _events = new List<SimEvent>();
        private readonly List<Hit> _hits = new List<Hit>();
        private float _deathTimer;
        private bool _pendingCheckpoint;
        private Snapshot _checkpoint;

        public World(LevelData level)
        {
            Level = level;
            _tiles = (TileType[])level.Tiles.Clone();
            for (int y = 0; y < level.Height; y++)
            for (int x = 0; x < level.Width; x++)
            {
                if (level.Get(x, y) == TileType.Plate) _plates.Add(new Vector2Int(x, y));
                if (level.Get(x, y) == TileType.Door) _doors.Add(new Vector2Int(x, y));
            }
            int maxChannel = 0;
            foreach (int c in level.Wires.Values) maxChannel = Mathf.Max(maxChannel, c);
            _channelOpen = new bool[maxChannel + 1];
            for (int i = 0; i < level.Crates.Count; i++)
                Crates.Add(new Crate { Id = i, X = level.Crates[i].x, Y = level.Crates[i].y });
            for (int i = 0; i < level.Hazards.Count; i++)
            {
                HazardSpawn h = level.Hazards[i];
                bool grounded = h.Kind == HazardKind.Patrol || h.Kind == HazardKind.Roller;
                Hazards.Add(new Hazard
                {
                    Id = i, Digit = h.Digit, Kind = h.Kind, Dir = h.Kind == HazardKind.Charger ? 0 : 1,
                    X = h.Cell.x + (1f - Hazard.Size) * 0.5f,
                    Y = h.Cell.y + (grounded ? 0f : (1f - Hazard.Size) * 0.5f),
                });
            }

            Player.Form = LetterForms.Get(level.StartLetter) ?? LetterForms.Get('a');
            Player.X = level.Start.x + 0.5f;
            Player.Y = level.Start.y;
            Screen = level.ScreenOf(Player.Center);
            _checkpoint = _levelStart = TakeSnapshot();
        }

        private Snapshot _levelStart;

        /// <summary>How long O revs on the spot before it rolls.</summary>
        public const float RollChargeSeconds = 0.6f;
        private bool _bumpUnroll;

        public TileType Tile(int x, int y) => x >= 0 && y >= 0 && x < Width && y < Height ? _tiles[y * Width + x] : TileType.Empty;
        public IReadOnlyList<Vector2Int> Plates => _plates;
        public IReadOnlyList<Vector2Int> Doors => _doors;

        /// <summary>Events since the last call (several steps may run per rendered frame).</summary>
        public List<SimEvent> DrainEvents()
        {
            var copy = new List<SimEvent>(_events);
            _events.Clear();
            return copy;
        }

        public IReadOnlyList<SimEvent> PendingEvents => _events;

        private void Emit(SimEventType type, Vector2 pos, float value = 0f) =>
            _events.Add(new SimEvent { Type = type, Position = pos, Value = value });

        public void Step(PlayerInput input)
        {
            if (Completed) return;
            StepCount++;
            Elapsed += Dt;

            if (Dead)
            {
                _deathTimer -= Dt;
                if (_deathTimer <= 0f)
                {
                    Dead = false;
                    Restore(_checkpoint);
                }
                return;
            }

            if (input.RestartPressed)
            {
                RestartLevel();
                return;
            }

            StepPlayer(input);
            if (Dead || Completed) return;
            StepShots();
            StepCrates();
            StepHazards();
            UpdateDoors();
            CheckHazardContact();
            TrackScreen();
            TrackNoteReach();
        }

        private bool[] _noteReached;

        /// <summary>Has the player touched note <paramref name="i"/>'s "at" area yet? (Notes without one: always true.)
        /// Sticks for the rest of the level, through deaths and restarts.</summary>
        public bool NoteReached(int i)
        {
            if (i < 0 || i >= Level.Notes.Count || !Level.Notes[i].HasReach) return true;
            return _noteReached != null && _noteReached[i];
        }

        private void TrackNoteReach()
        {
            var notes = Level.Notes;
            if (notes.Count == 0) return;
            Box b = Player.Box;
            for (int i = 0; i < notes.Count; i++)
            {
                if (!notes[i].HasReach || (_noteReached != null && _noteReached[i])) continue;
                Rect r = notes[i].Reach;
                if (b.MaxX <= r.xMin || b.MinX >= r.xMax || b.MaxY <= r.yMin || b.MinY >= r.yMax) continue;
                _noteReached ??= new bool[notes.Count];
                _noteReached[i] = true;
            }
        }

        /// <summary>Restart from the last checkpoint (screen entry), restoring crates, cracked tiles and hazards.</summary>
        public void RestartScreen() => Restore(_checkpoint);

        /// <summary>Restart (R): back to the very start of the level, every screen reset.</summary>
        public void RestartLevel()
        {
            Restore(_levelStart);
            _checkpoint = _levelStart;
            _pendingCheckpoint = false;
            Screen = Level.ScreenOf(Player.Center);
        }

        // ---------------------------------------------------------------- player

        private void StepPlayer(PlayerInput input)
        {
            Player p = Player;
            if (input.JumpPressed) p.JumpBuffer = 0.12f;
            else p.JumpBuffer -= Dt;
            if (p.Grounded) p.Coyote = 0.1f;
            else p.Coyote -= Dt;

            float move = Mathf.Clamp(input.MoveX, -1f, 1f);
            bool turret = IsTurret(p.Form);
            if (Mathf.Abs(move) < 0.01f) p.HeldThroughGrow = false;
            if (_bumpUnroll)
            {
                _bumpUnroll = false;
                if (p.Form.Rolls) Unroll();
            }
            if (p.TipDir != 0)
            {
                // Mid-fall: nothing to do but wait for the thud.
                p.TipTime += Dt;
                if (p.TipTime >= TipSeconds) FinishTip();
            }
            // Growing only comes from pickups; as A, Shift fires (not while leaning) and holding left/right tips it over.
            else if (input.ShiftPressed)
            {
                if (turret && Mathf.Abs(p.Lean) < 0.05f) Fire();
                else if (p.Form.Wound) Release();
                else if (p.Form.Rolls) Unroll();
                else Emit(SimEventType.ShiftBlocked, p.Center);
            }
            if (IsTurret(p.Form) && p.TipDir == 0 && p.Tilt == 0) UpdateLean(p.HeldThroughGrow ? 0f : move);
            if (p.SpringHold > 0f) TickDeflate();
            turret = IsTurret(p.Form) || p.SpringHold > 0f; // a just-sprung Z holds still too
            p.LastMove = move;
            if (turret)
            {
                move = 0f;      // A doesn't walk...
                p.JumpBuffer = 0f; // ...or jump
            }

            LetterForm f = p.Form;
            bool heavyWater = p.InWater && f.Heavy;
            bool lightWater = p.InWater && !f.Heavy;
            if (f.Rolls)
            {
                // O: a press sets it rolling; after that the keys do nothing until it stops.
                if (p.RollDir == 0 && p.Grounded && Mathf.Abs(move) > 0.5f && !p.HeldThroughGrow)
                {
                    p.RollDir = move > 0f ? 1 : -1;
                    p.RollCharge = RollChargeSeconds;
                    Emit(SimEventType.Rev, p.Center, p.RollDir);
                }
                move = 0f;
                p.JumpBuffer = 0f;
            }

            // Horizontal intent.
            if (p.ControlLock > 0f)
            {
                p.ControlLock -= Dt;
            }
            else if (Mathf.Abs(move) > 0.01f)
            {
                float speed = f.MoveSpeed * (heavyWater ? 0.6f : 1f) * (lightWater ? 0.8f : 1f) * (p.Pushing ? 0.6f : 1f);
                float target = move * speed;
                float accel = p.Grounded ? f.GroundAccel : f.AirAccel;
                float friction = p.Grounded ? f.GroundFriction : f.AirFriction;
                if (p.VX != 0f && Mathf.Sign(p.VX) != Mathf.Sign(target)) accel += friction;
                if (Mathf.Sign(p.VX) == Mathf.Sign(target) && Mathf.Abs(p.VX) > Mathf.Abs(target))
                    p.VX = Mathf.MoveTowards(p.VX, target, friction * Dt);
                else
                    p.VX = Mathf.MoveTowards(p.VX, target, accel * Dt);
            }
            else
            {
                p.VX = Mathf.MoveTowards(p.VX, 0f, (p.Grounded ? f.GroundFriction : f.AirFriction) * Dt);
            }

            if (f.Rolls)
            {
                // A moment revving on the spot, then off it goes.
                if (p.RollCharge > 0f) p.RollCharge -= Dt;
                p.VX = p.RollCharge > 0f ? 0f : p.RollDir * f.RollSpeed * (heavyWater ? 0.6f : 1f);
            }

            // Jumps.
            int wall = f.WallJump && !p.Grounded ? TouchingWall() : 0;
            if (p.JumpBuffer > 0f)
            {
                bool jumped = false;
                if (p.Coyote > 0f)
                {
                    p.VY = f.JumpVelocity * (heavyWater ? 0.8f : 1f);
                    jumped = true;
                    Emit(SimEventType.Jump, p.Center);
                }
                else if (lightWater)
                {
                    p.VY = f.JumpVelocity * 0.75f;
                    jumped = true;
                    Emit(SimEventType.Jump, p.Center);
                }
                else if (wall != 0)
                {
                    p.VY = f.JumpVelocity;
                    p.VX = -wall * f.MoveSpeed;
                    p.ControlLock = 0.14f;
                    jumped = true;
                    Emit(SimEventType.WallJump, p.Center, wall);
                }
                if (jumped)
                {
                    p.JumpBuffer = 0f;
                    p.Coyote = 0f;
                    p.CanCut = true;
                    p.Grounded = false;
                }
            }
            if (!input.JumpHeld && p.CanCut && p.VY > 0f)
            {
                p.VY *= 0.5f;
                p.CanCut = false;
            }
            if (p.VY <= 0f) p.CanCut = false;

            // Vertical forces.
            // Light letters float steadily in water and hover on top of updrafts (they fly out if they jump).
            bool restInWater = false;
            float? rest = f.Heavy ? null : FloatTarget(p.X, p.Y, p.BoxHeight, null, out restInWater);
            bool floating = rest != null && p.Y <= rest.Value + 0.05f && !(p.VY > 2f && p.Y > rest.Value - 0.2f && p.CanCut);
            if (floating) p.VY = FloatVelocity(p.VY, rest.Value - p.Y);
            else p.VY -= f.Gravity * (heavyWater ? 0.35f : 1f) * Dt;
            float maxFall = heavyWater ? 4f : floating ? FloatMaxSpeed * 2f : f.MaxFall;
            if (wall != 0 && Mathf.Sign(move) == wall && p.VY < -3f) p.VY = -3f;
            p.VY = Mathf.Max(p.VY, -maxFall);
            if (f.Glide && !floating) p.VY = Mathf.Max(p.VY, -f.GlideFall);

            var ctx = new MoveCtx { IsPlayer = true, DropThrough = input.Down };

            // Move X (heavy letters push crates; O smashes cracked tiles).
            float dx = p.VX * Dt;
            bool pushing = false;
            float movedX = SweepX(p.Box, dx, ctx);
            if (Mathf.Abs(movedX) < Mathf.Abs(dx) - 1e-5f)
            {
                bool retry = false;
                var hits = new List<Hit>(_hits);
                foreach (Hit h in hits)
                {
                    if (h.Crate != null && f.Heavy)
                    {
                        float pushed = PushCrateX(h.Crate, dx - movedX, 0);
                        if (Mathf.Abs(pushed) > 1e-5f) { retry = true; pushing = true; CrateCrush(h.Crate); }
                    }
                    else if (h.Crate == null && f.SideSmash && Mathf.Abs(p.VX) > BreakSpeed - 1f && Tile(h.X, h.Y) == TileType.Cracked)
                    {
                        Break(h.X, h.Y);
                        retry = true;
                    }
                }
                if (retry) movedX = SweepX(p.Box, dx, ctx);
                if (Mathf.Abs(movedX) < Mathf.Abs(dx) - 1e-5f)
                {
                    if (f.Bounces && Mathf.Abs(p.VX) > 4f)
                    {
                        p.VX = -p.VX * 0.5f;
                        Emit(SimEventType.Bounce, p.Center, Mathf.Abs(p.VX));
                    }
                    else if (!pushing) p.VX = 0f;
                    if (f.Rolls && !pushing && p.RollDir != 0)
                    {
                        p.RollDir = 0;
                        p.VX = 0f;
                        Emit(SimEventType.Bump, p.Center);
                        _bumpUnroll = true; // a roll that hits something it can't move ends as a small o (next step)
                    }
                }
            }
            p.Pushing = pushing;
            p.X += movedX;

            // Move Y.
            float dy = p.VY * Dt;
            bool wasGrounded = p.Grounded;
            p.Grounded = false;
            float movedY = SweepY(p.Box, dy, ctx);
            if (Mathf.Abs(movedY) < Mathf.Abs(dy) - 1e-5f)
            {
                bool brokeAny = false;
                if (f.Heavy && dy < 0f && -p.VY > BreakSpeed) // landing hard (head bumps never break)
                {
                    var hits = new List<Hit>(_hits);
                    foreach (Hit h in hits)
                        if (h.Crate == null && Tile(h.X, h.Y) == TileType.Cracked) { Break(h.X, h.Y); brokeAny = true; }
                }
                p.Y += movedY;
                if (brokeAny)
                {
                    p.VY *= 0.6f;
                }
                else if (dy < 0f)
                {
                    float impact = -p.VY;
                    if (f.Bounces && impact > 7.5f && !input.Down)
                    {
                        p.VY = impact * 0.5f;
                        Emit(SimEventType.Bounce, p.Center, impact);
                    }
                    else
                    {
                        p.VY = 0f;
                        p.Grounded = true;
                        if (!wasGrounded)
                        {
                            Emit(SimEventType.Land, p.Center, impact);
                            if (f.Glide && impact > 1f) TryChangeForm(LetterForms.Get(char.ToLowerInvariant(f.Glyph)), true); // T lands as t (not just settling after growing)
                        }
                    }
                }
                else
                {
                    if (p.VY > 2f) Emit(SimEventType.Bump, p.Center);
                    p.VY = 0f;
                }
            }
            else p.Y += movedY;
            // Resting on an updraft counts as standing (a full jump off it). In water you only get a swim-jump.
            if (floating && !restInWater && Mathf.Abs(p.Y - rest.Value) < 0.02f) p.Grounded = true;

            ApplyPlayerTriggers();
        }

        private void ApplyPlayerTriggers()
        {
            Player p = Player;
            Box b = p.Box;
            bool wasInWater = p.InWater;
            p.InUpdraft = false;
            char station = '\0';
            Vector2Int stationCell = default;
            int x0 = Mathf.FloorToInt(b.MinX + Eps), x1 = Mathf.FloorToInt(b.MaxX - Eps);
            int y0 = Mathf.FloorToInt(b.MinY + Eps), y1 = Mathf.FloorToInt(b.MaxY - Eps);
            for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                switch (Tile(x, y))
                {
                    case TileType.Exit:
                        // You leave as your lowercase self.
                        if (p.Form.IsUpper)
                        {
                            p.Form = LetterForms.Get(char.ToLowerInvariant(p.Form.Glyph)) ?? p.Form;
                            p.Tilt = 0;
                            p.RollDir = 0;
                        }
                        Completed = true;
                        Emit(SimEventType.Exit, p.Center);
                        return;
                    case TileType.Spring:
                        // The coil is narrower than its cell: only its middle 60% bounces you.
                        if (!p.Form.Heavy && p.VY <= 0f && b.MinY < y + 0.5f && b.MaxX > x + 0.2f && b.MinX < x + 0.8f)
                        {
                            p.VY = Mathf.Sqrt(2f * p.Form.Gravity * SpringHeight);
                            p.Grounded = false;
                            p.CanCut = false;
                            p.Coyote = 0f;
                            Emit(SimEventType.Spring, new Vector2(x + 0.5f, y));
                        }
                        break;
                    case TileType.Updraft:
                        p.InUpdraft = true;
                        break;
                    case TileType.Station:
                        station = Level.GlyphAt(x, y);
                        stationCell = new Vector2Int(x, y);
                        break;
                    case TileType.Pickup:
                        if (!p.Form.IsUpper && Collect(x, y)) return;
                        break;
                }
            }

            Vector2 c = p.Center;
            p.InWater = Tile(Mathf.FloorToInt(c.x), Mathf.FloorToInt(c.y)) == TileType.Water;
            if (p.InWater != wasInWater) Emit(SimEventType.Splash, c, p.InWater ? 1f : 0f);

            // Shifted (a capital or a wound z), you're stuck as you are: unshift before a ghost letter will take you.
            if (station != '\0' && station != p.Form.Family && !p.Form.IsUpper && !p.Form.Wound)
            {
                LetterForm target = LetterForms.WithFamily(p.Form, station);
                if (target != null && TryChangeForm(target, false))
                {
                    // One use: the ghost letter is used up, like a pickup.
                    _tiles[stationCell.y * Width + stationCell.x] = TileType.Empty;
                    Emit(SimEventType.Station, p.Center, station);
                }
            }

            if (p.Y < -KillPlaneMargin) Die();
        }

        /// <summary>-1 if a wall touches the player's left side, +1 for the right, 0 for none.</summary>
        private int TouchingWall()
        {
            var ctx = new MoveCtx { IsPlayer = true };
            Box b = Player.Box;
            if (SweepX(b, -0.05f, ctx) > -0.049f && HasTileHit()) return -1;
            if (SweepX(b, 0.05f, ctx) < 0.049f && HasTileHit()) return 1;
            return 0;
        }

        private bool HasTileHit()
        {
            foreach (Hit h in _hits) if (h.Crate == null) return true;
            return false;
        }

        private void Die()
        {
            if (Dead || Completed) return;
            Dead = true;
            Deaths++;
            _deathTimer = DeathFreeze;
            Emit(SimEventType.Die, Player.Center);
        }

        private void CheckHazardContact()
        {
            if (Invulnerable) return;
            Player p = Player;
            Box pb = p.Box.Shrink(0.08f);
            foreach (Hazard h in Hazards)
            {
                if (h.Y < -50f || !pb.Overlaps(h.Box.Shrink(0.08f), 0f)) continue;
                if (p.Form.Rolls && p.RollDir != 0)
                {
                    KnockOut(h); // a rolling O flattens numbers and rolls on
                    continue;
                }
                if (p.Form.Smash)
                {
                    // B punches it out, and the effort shrinks it back to b.
                    KnockOut(h);
                    TryChangeForm(LetterForms.Get(char.ToLowerInvariant(p.Form.Glyph)), true);
                    Emit(SimEventType.Smash, p.Center, h.Digit);
                    return;
                }
                Die();
                return;
            }
        }

        private void KnockOut(Hazard h)
        {
            Emit(SimEventType.HazardKilled, new Vector2(h.X + Hazard.Size * 0.5f, h.Y + Hazard.Size * 0.5f), h.Digit);
            h.X = h.Y = -100f;
        }

        /// <summary>Shift as O: shrink back to o right where it is (stopping the roll).</summary>
        private void Unroll()
        {
            Player p = Player;
            if (TryChangeForm(LetterForms.Get(char.ToLowerInvariant(p.Form.Glyph)), true)) p.VX = 0f;
        }

        private void TrackScreen()
        {
            Vector2Int s = Level.ScreenOf(Player.Center);
            if (s != Screen)
            {
                Screen = s;
                _pendingCheckpoint = true;
                Emit(SimEventType.ScreenChanged, Player.Center);
            }
            if (_pendingCheckpoint && Player.Grounded && !Dead)
            {
                _pendingCheckpoint = false;
                _checkpoint = TakeSnapshot();
                Emit(SimEventType.Checkpoint, Player.Center);
            }
        }

        // ---------------------------------------------------------------- shifting

        private readonly List<Vector2Int> _breaks = new List<Vector2Int>();
        private readonly List<Crate> _lifts = new List<Crate>();
        private readonly List<Crate> _launched = new List<Crate>();

        /// <summary>
        /// Become <paramref name="target"/> if the new box fits. Growing pushes on what is around you: crates above are
        /// lifted (if they have room), cracked tiles break (heavy letters only), solid tiles block. Small sideways nudges
        /// (and, in the air, growing downwards) are tried so you can grow next to a wall.
        /// </summary>
        public bool TryChangeForm(LetterForm target, bool isShift) => TryChangeForm(target, isShift, false);

        /// <param name="punch">a spring snapping open: breaks cracked tiles even when not heavy, and launches the crates
        /// it lifts.</param>
        public bool TryChangeForm(LetterForm target, bool isShift, bool punch)
        {
            Player p = Player;
            if (target == null || target == p.Form) return false;
            Box old = p.Box;
            float maxNudge = Mathf.Max(0f, (target.Width - p.Form.Width) * 0.5f) + 0.05f;
            float maxDrop = p.Grounded ? 0f : Mathf.Max(0f, target.Height - p.Form.Height);
            for (float drop = 0f; drop <= maxDrop + 1e-4f; drop += 0.1f)
            {
                for (int k = 0; ; k++)
                {
                    float dx = k == 0 ? 0f : ((k + 1) / 2) * 0.05f * (k % 2 == 1 ? 1f : -1f);
                    if (Mathf.Abs(dx) > maxNudge) break;
                    Box nb = Box.FromBottomCenter(p.X + dx, p.Y - drop, target.Width, target.Height);
                    if (!CanOccupy(nb, old, target, punch)) continue;

                    foreach (Vector2Int c in _breaks) Break(c.x, c.y);
                    _launched.Clear();
                    foreach (Crate cr in _lifts)
                    {
                        LiftCrate(cr, nb.MaxY);
                        if (!punch) continue;
                        cr.VY = SpringLaunch;
                        _launched.Add(cr);
                    }
                    bool grew = target.Width * target.Height > p.Form.Width * p.Form.Height;
                    p.Form = target;
                    p.Tilt = 0;
                    p.RollDir = 0;
                    p.X += dx;
                    p.Y -= drop;
                    if (isShift) Emit(SimEventType.Shift, p.Center, grew ? 1f : -1f);
                    return true;
                }
            }
            if (isShift) Emit(SimEventType.ShiftBlocked, p.Center);
            return false;
        }

        private bool CanOccupy(Box nb, Box old, LetterForm target, bool punch = false)
        {
            _breaks.Clear();
            _lifts.Clear();
            int x0 = Mathf.FloorToInt(nb.MinX + Eps), x1 = Mathf.FloorToInt(nb.MaxX - Eps);
            int y0 = Mathf.FloorToInt(nb.MinY + Eps), y1 = Mathf.FloorToInt(nb.MaxY - Eps);
            for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                if (x < 0 || x >= Width || y >= Height) return false;
                if (y < 0) continue;
                switch (Tile(x, y))
                {
                    case TileType.Solid: return false;
                    case TileType.Overhang: if (SolidOverlaps(x, y, nb)) return false; break;
                    case TileType.Door: if (!DoorOpenAt(x, y)) return false; break;
                    case TileType.Cracked:
                        if (!target.Heavy && !punch) return false;
                        _breaks.Add(new Vector2Int(x, y));
                        break;
                }
            }
            foreach (Crate c in Crates)
            {
                if (!c.Active || !nb.Overlaps(c.Box)) continue;
                if (c.Y < old.MaxY - 0.05f) return false; // beside us, not above
                if (!CanLiftCrate(c, nb.MaxY, 0)) return false;
                _lifts.Add(c);
            }
            return true;
        }

        private bool CanLiftCrate(Crate c, float targetY, int depth)
        {
            if (c.Y >= targetY - Eps) return true;
            if (depth > 16) return false;
            float rise = targetY - c.Y;
            Box b = c.Box;
            var ctx = new MoveCtx { Self = c };
            // Tiles only first; crates above get lifted with us.
            float free = SweepY(b, rise, ctx, includeCrates: false);
            if (free < rise - 1e-4f) return false;
            foreach (Crate o in Crates)
            {
                if (o == c || !o.Active) continue;
                if (o.X < b.MaxX - Eps && o.X + 1f > b.MinX + Eps && o.Y >= b.MaxY - Eps && o.Y < targetY + 1f)
                    if (!CanLiftCrate(o, targetY + 1f, depth + 1)) return false;
            }
            return true;
        }

        private void LiftCrate(Crate c, float targetY)
        {
            if (c.Y >= targetY - Eps) return;
            Box b = c.Box;
            foreach (Crate o in Crates)
            {
                if (o == c || !o.Active) continue;
                if (o.X < b.MaxX - Eps && o.X + 1f > b.MinX + Eps && o.Y >= b.MaxY - Eps && o.Y < targetY + 1f)
                    LiftCrate(o, targetY + 1f);
            }
            c.Y = targetY;
            c.VY = 0f;
        }

        private void Break(int x, int y)
        {
            if (Tile(x, y) != TileType.Cracked) return;
            _tiles[y * Width + x] = TileType.Empty;
            Emit(SimEventType.Break, new Vector2(x + 0.5f, y + 0.5f));
        }

        // ---------------------------------------------------------------- crates, hazards, doors

        private float PushCrateX(Crate c, float dx, int depth)
        {
            if (depth > 16 || !c.Active) return 0f;
            var ctx = new MoveCtx { Self = c };
            float moved = SweepX(c.Box, dx, ctx);
            if (Mathf.Abs(moved) < Mathf.Abs(dx) - 1e-5f)
            {
                var hits = new List<Hit>(_hits);
                bool retry = false;
                foreach (Hit h in hits)
                    if (h.Crate != null && Mathf.Abs(PushCrateX(h.Crate, dx - moved, depth + 1)) > 1e-5f) retry = true;
                if (retry) moved = SweepX(c.Box, dx, ctx);
            }
            if (Mathf.Abs(moved) < 1e-6f) return 0f;
            // Carry crates stacked on top.
            Box b = c.Box;
            foreach (Crate o in Crates)
            {
                if (o == c || !o.Active) continue;
                if (Mathf.Abs(o.Y - b.MaxY) < 0.02f && o.X < b.MaxX - Eps && o.X + 1f > b.MinX + Eps)
                    PushCrateX(o, moved, depth + 1);
            }
            c.X += moved;
            return moved;
        }

        private void StepCrates()
        {
            // Lowest first so stacks settle in one step.
            var order = new List<Crate>(Crates);
            order.Sort((a, b) => a.Y.CompareTo(b.Y));
            foreach (Crate c in order)
            {
                if (!c.Active) continue;
                bool sliding = c.SlideLeft > 0f;
                if (sliding)
                {
                    // Full speed, easing out over the last stretch so it glides to a stop.
                    float speed = Mathf.Clamp(c.SlideLeft * CrateSlideEase, CrateSlideMin, CrateSlideSpeed);
                    float step = Mathf.Min(c.SlideLeft, speed * Dt) * c.SlideDir;
                    float slid = PushCrateX(c, step, 0);
                    c.SlideLeft = Mathf.Abs(slid) < Mathf.Abs(step) - 1e-5f ? 0f : c.SlideLeft - Mathf.Abs(step);
                }
                // Water and updrafts hold a crate steady (a heavy letter on it sinks it); otherwise it falls.
                float? rest = c.VY > SpringLaunch * 0.5f ? null : FloatTarget(c.X + 0.5f, c.Y, 1f, c);
                if (!sliding && rest != null)
                {
                    // A floating crate left a hair off the grid (pushed along by a slide that ended as it dropped in)
                    // lines up, so the next one doesn't hang on its corner.
                    float off = Mathf.Round(c.X) - c.X;
                    if (Mathf.Abs(off) > 1e-5f && Mathf.Abs(off) < 0.05f) PushCrateX(c, off, 0);
                }
                bool weighed = HeavyStandingOn(c);
                if (rest != null && !weighed && c.Y <= rest.Value + 0.05f) c.VY = FloatVelocity(c.VY, rest.Value - c.Y);
                else c.VY = Mathf.Max(c.VY - 40f * Dt, rest != null && weighed ? -3f : -20f);
                bool riding = StandingOn(c);
                var ctx = new MoveCtx { Self = c, PlayerSolid = true };
                float dy = c.VY * Dt;
                float moved = SweepY(c.Box, dy, ctx);
                if (Mathf.Abs(moved) < Mathf.Abs(dy) - 1e-5f)
                {
                    if (c.VY < -BreakSpeed) Emit(SimEventType.CrateLand, c.Box.Center);
                    c.VY = 0f;
                }
                c.Y += moved;
                if (moved < -1e-4f || sliding) CrateCrush(c);
                else if (moved > 0f) CarryNumbers(c, moved);
                if (riding && moved > 0f)
                {
                    // Carry whoever stands on it (so a rising crate never swallows you).
                    var pctx = new MoveCtx { IsPlayer = true };
                    Player.Y += SweepY(Player.Box, moved, pctx);
                }
                if (c.Y < -KillPlaneMargin) c.Active = false;
            }
        }

        private void StepHazards()
        {
            foreach (Hazard h in Hazards)
            {
                var ctx = new MoveCtx();
                switch (h.Kind)
                {
                    case HazardKind.Patrol:
                    case HazardKind.Roller:
                    {
                        h.VY = Mathf.Max(h.VY - 40f * Dt, -20f);
                        float dy = h.VY * Dt;
                        float my = SweepY(h.Box, dy, ctx);
                        if (Mathf.Abs(my) < Mathf.Abs(dy) - 1e-5f) h.VY = 0f;
                        h.Y += my;
                        bool grounded = h.VY == 0f;
                        float speed = h.Kind == HazardKind.Patrol ? 2.5f : 3.5f;
                        float dx = h.Dir * speed * Dt;
                        float mx = SweepX(h.Box, dx, ctx);
                        bool blocked = Mathf.Abs(mx) < Mathf.Abs(dx) - 1e-5f;
                        if (blocked && grounded && TryStepUp(h, dx, ctx)) blocked = false;
                        else h.X += mx;
                        bool ledge = false;
                        if (h.Kind == HazardKind.Patrol && grounded)
                        {
                            float probeX = h.Dir > 0 ? h.X + Hazard.Size + 0.05f : h.X - 0.05f;
                            ledge = !WalkerSupported(probeX, h.Y);
                        }
                        if (blocked || ledge) h.Dir = -h.Dir;
                        break;
                    }
                    case HazardKind.Charger:
                        StepCharger(h);
                        break;
                    case HazardKind.Vertical:
                    {
                        float dy = h.Dir * 2.5f * Dt;
                        float my = SweepY(h.Box, dy, ctx);
                        h.Y += my;
                        if (Mathf.Abs(my) < Mathf.Abs(dy) - 1e-5f) h.Dir = -h.Dir;
                        break;
                    }
                }
                if (h.Y < -KillPlaneMargin) h.Y = -100f;
            }
        }

        private bool Supports(int x, int y)
        {
            TileType t = Tile(x, y);
            if (t == TileType.Solid || t == TileType.Cracked || t == TileType.Bridge || t == TileType.Overhang) return true;
            if (t == TileType.Door) return !DoorOpenAt(x, y);
            foreach (Crate c in Crates)
                if (c.Active && Mathf.FloorToInt(c.X + 0.5f) == x && Mathf.FloorToInt(c.Y + 0.5f) == y) return true;
            return false;
        }

        /// <summary>Is the door at (x, y) open? Doors open while every plate on their wiring channel is pressed.</summary>
        public bool DoorOpenAt(int x, int y)
        {
            int c = Level.ChannelOf(x, y);
            return c < _channelOpen.Length && _channelOpen[c];
        }

        private void UpdateDoors()
        {
            if (_plates.Count == 0) return;
            for (int c = 0; c < _channelOpen.Length; c++)
            {
                bool any = false, all = true;
                foreach (Vector2Int plate in _plates)
                {
                    if (Level.ChannelOf(plate.x, plate.y) != c) continue;
                    any = true;
                    if (!PlatePressed(plate)) { all = false; break; }
                }
                bool open = any && all;
                if (open == _channelOpen[c]) continue;
                if (!open && DoorBlocked(c)) continue; // never close a door on something
                _channelOpen[c] = open;
                Vector2 at = Vector2.zero;
                foreach (Vector2Int d in _doors) if (Level.ChannelOf(d.x, d.y) == c) { at = d; break; }
                Emit(open ? SimEventType.DoorsOpened : SimEventType.DoorsClosed, at, c);
            }
        }

        public bool PlatePressed(Vector2Int cell)
        {
            var zone = new Box(cell.x, cell.y, cell.x + 1f, cell.y + 0.5f);
            if (Player.Form.Heavy && !Dead && Player.Box.Overlaps(zone)) return true;
            foreach (Crate c in Crates)
                if (c.Active && c.Box.Overlaps(zone)) return true;
            return NumberOnPlate(zone);
        }

        private bool DoorBlocked(int channel)
        {
            foreach (Vector2Int d in _doors)
            {
                if (Level.ChannelOf(d.x, d.y) != channel) continue;
                var cell = new Box(d.x, d.y, d.x + 1f, d.y + 1f);
                if (Player.Box.Overlaps(cell)) return true;
                foreach (Crate c in Crates)
                    if (c.Active && c.Box.Overlaps(cell)) return true;
                if (NumberOnPlate(cell)) return true;
            }
            return false;
        }

        // ---------------------------------------------------------------- checkpoints

        private sealed class Snapshot
        {
            public TileType[] Tiles;
            public float[] Crates; // x, y, vy, active
            public float[] Hazards; // x, y, vy, dir
            public float PlayerX, PlayerY;
            public LetterForm Form;
            public int Tilt;
            public float SpringHold;
            public bool[] Channels;
            public Vector2Int Screen;
        }

        private Snapshot TakeSnapshot()
        {
            var s = new Snapshot
            {
                Tiles = (TileType[])_tiles.Clone(),
                Crates = new float[Crates.Count * 4],
                Hazards = new float[Hazards.Count * 4],
                PlayerX = Player.X, PlayerY = Player.Y, Form = Player.Form, Tilt = Player.Tilt,
                SpringHold = Player.SpringHold, Channels = (bool[])_channelOpen.Clone(), Screen = Screen,
            };
            for (int i = 0; i < Crates.Count; i++)
            {
                Crate c = Crates[i];
                s.Crates[i * 4] = c.X; s.Crates[i * 4 + 1] = c.Y; s.Crates[i * 4 + 2] = c.VY; s.Crates[i * 4 + 3] = c.Active ? 1 : 0;
            }
            for (int i = 0; i < Hazards.Count; i++)
            {
                Hazard h = Hazards[i];
                s.Hazards[i * 4] = h.X; s.Hazards[i * 4 + 1] = h.Y; s.Hazards[i * 4 + 2] = h.VY; s.Hazards[i * 4 + 3] = h.Dir;
            }
            return s;
        }

        private void Restore(Snapshot s)
        {
            System.Array.Copy(s.Tiles, _tiles, _tiles.Length);
            for (int i = 0; i < Crates.Count; i++)
            {
                Crate c = Crates[i];
                c.X = s.Crates[i * 4]; c.Y = s.Crates[i * 4 + 1]; c.VY = s.Crates[i * 4 + 2]; c.Active = s.Crates[i * 4 + 3] > 0.5f;
                c.SlideLeft = 0f;
            }
            for (int i = 0; i < Hazards.Count; i++)
            {
                Hazard h = Hazards[i];
                h.X = s.Hazards[i * 4]; h.Y = s.Hazards[i * 4 + 1]; h.VY = s.Hazards[i * 4 + 2]; h.Dir = (int)s.Hazards[i * 4 + 3];
            }
            Player p = Player;
            p.X = s.PlayerX; p.Y = s.PlayerY; p.Form = s.Form; p.Tilt = s.Tilt;
            p.TipDir = 0; p.TipTime = 0f; p.Lean = 0f; p.RollDir = 0; p.RollCharge = 0f;
            p.SpringHold = s.SpringHold;
            Shots.Clear();
            p.VX = p.VY = 0f;
            p.Grounded = false; p.InWater = false; p.InUpdraft = false; p.Pushing = false;
            p.Coyote = p.JumpBuffer = p.ControlLock = 0f;
            _channelOpen = (bool[])s.Channels.Clone();
            Screen = s.Screen;
            _pendingCheckpoint = false;
            Emit(SimEventType.Respawn, p.Center);
        }
    }
}
