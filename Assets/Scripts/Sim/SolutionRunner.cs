using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace LetterPlatformer.Sim
{
    /// <summary>
    /// Plays a level from a tiny input script, to prove it can be finished (and to replay demos). One command per line:
    /// <code>
    /// hold right | hold left | hold none     keep pressing a direction
    /// down on | down off                     hold down (drop through bridges, stop o bouncing)
    /// jump [seconds]                         press jump and hold it (default 0.4 s); doesn't wait
    /// shift                                  press SHIFT once; doesn't wait
    /// restart                                restart from the checkpoint
    /// wait seconds
    /// until x > 12.5 | x &lt; 3 | y > 4 | y &lt; 2 | grounded | form A | screen 1 0 | doors open
    /// frames 12 right jump !jump             exact input for 12 steps (recorded by the level editor; see InputRecording)
    /// </code>
    /// x/y are the player's bottom centre in tiles. "until" fails after 20 s. After the last line the runner keeps going
    /// for up to 5 s with the same inputs, waiting for the exit.
    /// </summary>
    public static class SolutionRunner
    {
        public sealed class Result
        {
            public bool Completed;
            public string Error;
            public float Time;
            public int Shifts;
            public int Deaths;
            public readonly StringBuilder Trace = new StringBuilder();
            public override string ToString() =>
                (Completed ? "completed" : "NOT completed") + $" in {Time:0.00}s, shifts {Shifts}, deaths {Deaths}" +
                (Error != null ? $"\n{Error}" : "") + "\n" + Trace;
        }

        /// <param name="onStep">called after every step (the editor draws the solution's path with it).</param>
        /// <param name="onInput">called with every step's input, before the step.</param>
        /// <param name="sloppy">If set, plays like a human with imperfect timing: every command lands a random 0..
        /// <paramref name="lagFrames"/> steps late (the previous input held meanwhile) and waits stretch or shrink by up
        /// to 10%.</param>
        public static Result Run(World world, string script, bool tracePath = false, Action<World> onStep = null,
            Action<PlayerInput> onInput = null, Random sloppy = null, int lagFrames = 0)
        {
            var result = new Result();
            float moveX = 0f;
            bool down = false;
            float jumpHold = 0f;
            bool jumpPress = false, shiftPress = false, restartPress = false;
            float lastSample = -1f;

            void Tick()
            {
                var input = new PlayerInput
                {
                    MoveX = moveX,
                    Down = down,
                    JumpPressed = jumpPress,
                    JumpHeld = jumpHold > 0f,
                    ShiftPressed = shiftPress,
                    RestartPressed = restartPress,
                };
                jumpPress = shiftPress = restartPress = false;
                onInput?.Invoke(input);
                world.Step(input);
                onStep?.Invoke(world);
                if (jumpHold > 0f) jumpHold -= World.Dt;
                if (tracePath && world.Elapsed - lastSample >= 0.1f)
                {
                    lastSample = world.Elapsed;
                    Player p = world.Player;
                    var line = new StringBuilder();
                    line.AppendFormat(CultureInfo.InvariantCulture, "  t={0:0.0} x={1:0.00} y={2:0.00} vx={3:0.0} vy={4:0.0} {5}{6}{7}{8}",
                        world.Elapsed, p.X, p.Y, p.VX, p.VY, p.Form.Glyph, p.Grounded ? " G" : "", world.Dead ? " DEAD" : "",
                        world.DoorsOpen ? " OPEN" : "");
                    foreach (Crate c in world.Crates)
                        line.AppendFormat(CultureInfo.InvariantCulture, " &({0:0.00},{1:0.00})", c.X, c.Y);
                    result.Trace.AppendLine(line.ToString());
                }
            }

            string[] lines = script.Replace("\r", "").Split('\n');
            for (int ln = 0; ln < lines.Length && !world.Completed; ln++)
            {
                string line = lines[ln];
                int comment = line.IndexOf('#');
                if (comment >= 0) line = line.Substring(0, comment);
                line = line.Trim();
                if (line.Length == 0) continue;
                string[] w = line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                string Where() => $"line {ln + 1} '{line}': player at ({world.Player.X:0.00},{world.Player.Y:0.00}) {world.Player.Form}";
                if (tracePath) result.Trace.AppendLine($"> {ln + 1}: {line}");
                if (sloppy != null && w[0] != "frames")
                    for (int lag = sloppy.Next(lagFrames + 1); lag > 0 && !world.Completed; lag--) Tick();
                try
                {
                    switch (w[0])
                    {
                        case "hold":
                            moveX = w[1] == "right" ? 1f : w[1] == "left" ? -1f : 0f;
                            break;
                        case "down":
                            down = w[1] == "on";
                            break;
                        case "jump":
                            jumpPress = true;
                            jumpHold = w.Length > 1 ? F(w[1]) : 0.4f;
                            break;
                        case "shift":
                            shiftPress = true;
                            break;
                        case "restart":
                            restartPress = true;
                            break;
                        case "frames":
                        {
                            // Exact recorded input: held state for N steps, edges ("!jump") on the first step only.
                            int n = int.Parse(w[1], CultureInfo.InvariantCulture);
                            moveX = 0f; down = false; jumpHold = 0f;
                            bool held = false;
                            for (int k = 2; k < w.Length; k++)
                            {
                                switch (w[k])
                                {
                                    case "right": moveX = 1f; break;
                                    case "left": moveX = -1f; break;
                                    case "jump": held = true; break;
                                    case "down": down = true; break;
                                    case "!jump": jumpPress = true; break;
                                    case "!shift": shiftPress = true; break;
                                    case "!restart": restartPress = true; break;
                                    default: throw new FormatException();
                                }
                            }
                            for (int s = 0; s < n && !world.Completed; s++)
                            {
                                jumpHold = held ? 1f : 0f; // Tick counts it down; keep it "held" for exactly these steps
                                Tick();
                            }
                            jumpHold = 0f;
                            break;
                        }
                        case "wait":
                        {
                            float secs = F(w[1]) * (sloppy != null ? 0.9f + 0.2f * (float)sloppy.NextDouble() : 1f);
                            int steps = (int)Math.Round(secs / World.Dt);
                            for (int s = 0; s < steps && !world.Completed; s++) Tick();
                            break;
                        }
                        case "until":
                        {
                            Func<bool> cond = Condition(world, w);
                            int limit = (int)(20f / World.Dt);
                            int s = 0;
                            // Always take at least one step so pending presses are applied.
                            do { Tick(); s++; } while (!cond() && !world.Completed && s < limit);
                            if (s >= limit)
                            {
                                result.Error = "timed out at " + Where();
                                return Finish(world, result);
                            }
                            break;
                        }
                        default:
                            result.Error = "unknown command at " + Where();
                            return Finish(world, result);
                    }
                }
                catch (Exception e) when (e is FormatException || e is IndexOutOfRangeException)
                {
                    result.Error = "bad command at " + Where();
                    return Finish(world, result);
                }
            }
            int tail = (int)(5f / World.Dt);
            for (int s = 0; s < tail && !world.Completed; s++) Tick();
            if (!world.Completed && result.Error == null)
                result.Error = $"script ended; player at ({world.Player.X:0.00},{world.Player.Y:0.00}) {world.Player.Form}";
            return Finish(world, result);
        }

        private static Result Finish(World world, Result r)
        {
            r.Completed = world.Completed;
            r.Time = world.Elapsed;
            r.Shifts = world.Shifts;
            r.Deaths = world.Deaths;
            return r;
        }

        private static float F(string s) => float.Parse(s, CultureInfo.InvariantCulture);

        private static Func<bool> Condition(World world, string[] w)
        {
            Player p = world.Player;
            switch (w[1])
            {
                case "x":
                case "y":
                {
                    float v = F(w[3]);
                    bool isX = w[1] == "x";
                    if (w[2] == ">") return () => (isX ? p.X : p.Y) > v;
                    if (w[2] == "<") return () => (isX ? p.X : p.Y) < v;
                    throw new FormatException();
                }
                case "grounded": return () => p.Grounded;
                case "form":
                {
                    char g = w[2][0];
                    return () => p.Form.Glyph == g;
                }
                case "screen":
                {
                    int sx = int.Parse(w[2], CultureInfo.InvariantCulture), sy = int.Parse(w[3], CultureInfo.InvariantCulture);
                    return () => world.Screen.x == sx && world.Screen.y == sy;
                }
                case "doors":
                    return () => world.DoorsOpen == (w[2] == "open");
                case "alive":
                    return () => !world.Dead;
                case "hazard":
                {
                    // until hazard 7 x > 9.5: any live number of that digit crosses the line (reacting to what you see)
                    char digit = w[2][0];
                    bool isX = w[3] == "x", gt = w[4] == ">";
                    float v = F(w[5]);
                    return () =>
                    {
                        foreach (Hazard h in world.Hazards)
                        {
                            if (h.Digit != digit || h.Y < -50f) continue;
                            float c = isX ? h.X : h.Y;
                            if (gt ? c > v : c < v) return true;
                        }
                        return false;
                    };
                }
                default: throw new FormatException();
            }
        }
    }
}
