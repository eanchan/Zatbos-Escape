using UnityEngine;

namespace LetterPlatformer.Sim
{
    /// <summary>Axis-aligned box in tile units.</summary>
    public struct Box
    {
        public float MinX, MinY, MaxX, MaxY;

        public Box(float minX, float minY, float maxX, float maxY)
        {
            MinX = minX; MinY = minY; MaxX = maxX; MaxY = maxY;
        }

        public static Box FromBottomCenter(float cx, float y, float w, float h) => new Box(cx - w * 0.5f, y, cx + w * 0.5f, y + h);

        public float Width => MaxX - MinX;
        public float Height => MaxY - MinY;
        public Vector2 Center => new Vector2((MinX + MaxX) * 0.5f, (MinY + MaxY) * 0.5f);

        public bool Overlaps(in Box o, float eps = 0.001f) =>
            MinX < o.MaxX - eps && MaxX > o.MinX + eps && MinY < o.MaxY - eps && MaxY > o.MinY + eps;

        public Box Shrink(float d) => new Box(MinX + d, MinY + d, MaxX - d, MaxY - d);
        public override string ToString() => $"[{MinX:0.###},{MinY:0.###} .. {MaxX:0.###},{MaxY:0.###}]";
    }

    public sealed class Player
    {
        public LetterForm Form;
        /// <summary>Bottom centre.</summary>
        public float X, Y;
        public float VX, VY;
        public bool Grounded;
        public bool InWater, InUpdraft, Pushing;
        /// <summary>Standard rules, A only: 0 standing (aims up), -1 / +1 tipped over to aim left / right (can't get up).</summary>
        public int Tilt;
        /// <summary>A leaning while ← / → is held (-1..1); at ±1 it starts to fall over.</summary>
        public float Lean;
        /// <summary>The direction key was already held when you grew: it doesn't count until released.</summary>
        public bool HeldThroughGrow;
        /// <summary>A tipping over (standard rules): which way (0 = not tipping) and for how long so far.</summary>
        public int TipDir;
        public float TipTime;
        /// <summary>Just sprung (Z): seconds until it deflates back into z.</summary>
        public float SpringHold;
        /// <summary>O rolling: -1 / +1, or 0 at rest.</summary>
        public int RollDir;
        /// <summary>O revving up on the spot before it zooms off (seconds left).</summary>
        public float RollCharge;
        internal float Coyote, JumpBuffer, ControlLock;
        internal bool CanCut;
        internal float LastMove;

        /// <summary>Box size: a tipped-over letter lies on its side.</summary>
        public float BoxWidth => Tilt == 0 ? Form.Width : Form.Height;
        public float BoxHeight => Tilt == 0 ? Form.Height : Form.Width;
        public Box Box => Box.FromBottomCenter(X, Y, BoxWidth, BoxHeight);
        public Vector2 Center => new Vector2(X, Y + BoxHeight * 0.5f);
        /// <summary>Which way a shot leaves (up, or the tip's side).</summary>
        public Vector2 Aim => Tilt == 0 ? Vector2.up : new Vector2(Tilt, 0f);
    }

    /// <summary>A shot from A's tip. Breaks the cracked tiles it hits and destroys numbers.</summary>
    public sealed class Shot
    {
        public const float Size = 0.5f;
        /// <summary>Width across the direction of travel: a shot clears about a tile's width of cracks.</summary>
        public const float Across = 0.9f;
        public const float Speed = 26f;
        /// <summary>Centre.</summary>
        public float X, Y;
        public Vector2 Dir;
        public bool Active = true;
        public Box Box => Dir.x != 0f
            ? new Box(X - Size * 0.5f, Y - Across * 0.5f, X + Size * 0.5f, Y + Across * 0.5f)
            : new Box(X - Across * 0.5f, Y - Size * 0.5f, X + Across * 0.5f, Y + Size * 0.5f);
    }

    /// <summary>A 1x1 pushable box. Position is its bottom-left corner.</summary>
    public sealed class Crate
    {
        public int Id;
        public float X, Y, VY;
        public bool Active = true;
        /// <summary>Knocked by a shot: tiles still to slide, and which way (-1 / +1).</summary>
        public float SlideLeft;
        public int SlideDir;
        public Box Box => new Box(X, Y, X + 1f, Y + 1f);
    }

    public sealed class Hazard
    {
        public const float Size = 0.8f;
        public int Id;
        public char Digit;
        public HazardKind Kind;
        /// <summary>Bottom-left.</summary>
        public float X, Y, VY;
        public int Dir = 1;
        public Box Box => new Box(X, Y, X + Size, Y + Size);
    }

    /// <summary>One simulation step's worth of player intent. "Pressed" flags are edges latched since the last step.</summary>
    public struct PlayerInput
    {
        public float MoveX;
        public bool JumpHeld;
        public bool JumpPressed;
        public bool ShiftPressed;
        public bool Down;
        public bool RestartPressed;
    }

    public enum SimEventType
    {
        Jump,
        /// <summary>O starts revving on the spot before it rolls off.</summary>
        Rev,
        WallJump,
        Land,
        Bump,
        Shift,
        ShiftBlocked,
        Station,
        Break,
        Spring,
        Bounce,
        Die,
        Respawn,
        Exit,
        DoorsOpened,
        DoorsClosed,
        ScreenChanged,
        CrateLand,
        Splash,
        Checkpoint,
        /// <summary>Collected a shift pickup (grew).</summary>
        Pickup,
        /// <summary>A fired (Value: 0 up, -1 left, +1 right).</summary>
        Shoot,
        /// <summary>A tipped over (Value: -1 / +1).</summary>
        Tip,
        /// <summary>A shot stopped (on a wall, or after breaking or destroying something).</summary>
        ShotHit,
        /// <summary>A number was destroyed by a shot.</summary>
        HazardKilled,
        /// <summary>A started tipping over (Value: direction). <see cref="Tip"/> is when it lands.</summary>
        TipStart,
        /// <summary>z collected a shift: the spring is winding up.</summary>
        SpringWound,
        /// <summary>The spring snapped: z became Z.</summary>
        Sprung,
        /// <summary>B knocked a number out (and shrank).</summary>
        Smash,
    }

    public struct SimEvent
    {
        public SimEventType Type;
        public Vector2 Position;
        public float Value;
        public override string ToString() => $"{Type}@{Position}";
    }
}
