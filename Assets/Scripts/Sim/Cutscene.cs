using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace LetterPlatformer.Sim
{
    public enum SceneTrigger { Start, Exit, Enter }

    public enum SceneStepKind { Say, Card, Look, Back, Wait, Walk, Jump }

    /// <summary>One line of a cut-scene script.</summary>
    public struct SceneStep
    {
        public SceneStepKind Kind;
        /// <summary>Say: who's talking ("" = narration).</summary>
        public string Who;
        public string Text;
        /// <summary>Look: the point to centre on (tile units, x from the left, y from the bottom).</summary>
        public float X, Y;
        /// <summary>Wait: seconds. Walk: tiles (negative = left).</summary>
        public float Amount;

        /// <summary>Walk and jump move the player (they're played as inputs into the sim, and recorded with a run).</summary>
        public bool MovesPlayer => Kind == SceneStepKind.Walk || Kind == SceneStepKind.Jump;

        public override string ToString()
        {
            switch (Kind)
            {
                case SceneStepKind.Say: return string.IsNullOrEmpty(Who) ? "say " + Text : $"say {Who}: {Text}";
                case SceneStepKind.Card: return "card " + Text;
                case SceneStepKind.Look: return $"look {F(X)} {F(Y)}";
                case SceneStepKind.Back: return "back";
                case SceneStepKind.Wait: return "wait " + F(Amount);
                case SceneStepKind.Walk: return "walk " + F(Amount);
                case SceneStepKind.Jump: return "jump";
                default: return "";
            }
        }

        private static string F(float v) => v.ToString("0.##", CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// A small cut-scene in a level: a trigger (level start, reaching the exit, or walking into an area) and a few
    /// steps (dialogue, title cards, camera looks, pauses, a scripted walk or jump). Each plays once per attempt.
    /// In the level file:
    /// <code>
    /// scene hello: start
    ///   say a: where is everyone?
    ///   look 40 6
    ///   wait 1
    ///   back
    /// scene ledge: enter 12 1 3 4      (x y w h, x from the left, y from the bottom, as the editor shows)
    ///   card the long drop
    /// </code>
    /// Only walk and jump touch the sim; everything else is presentation (the sim is paused meanwhile), so solutions
    /// replay the same with or without scenes.
    /// </summary>
    public sealed class SceneDef
    {
        public string Name = "scene";
        public SceneTrigger Trigger;
        /// <summary>Enter: the trigger area (cells).</summary>
        public RectInt Area;
        public readonly List<SceneStep> Steps = new List<SceneStep>();

        public const string Help =
            "say who: text · say text · card text · look x y · back · wait seconds · walk tiles (- = left) · jump";

        public bool MovesPlayer
        {
            get
            {
                foreach (SceneStep s in Steps) if (s.MovesPlayer) return true;
                return false;
            }
        }

        public SceneDef Clone()
        {
            var d = new SceneDef { Name = Name, Trigger = Trigger, Area = Area };
            d.Steps.AddRange(Steps);
            return d;
        }

        public string TriggerText() => Trigger switch
        {
            SceneTrigger.Start => "start",
            SceneTrigger.Exit => "exit",
            _ => string.Format(CultureInfo.InvariantCulture, "enter {0} {1} {2} {3}", Area.x, Area.y, Area.width, Area.height),
        };

        public string StepsText()
        {
            var sb = new StringBuilder();
            for (int i = 0; i < Steps.Count; i++)
            {
                if (i > 0) sb.Append('\n');
                sb.Append(Steps[i].ToString());
            }
            return sb.ToString();
        }

        public bool SameAs(SceneDef o) =>
            o != null && o.Name == Name && o.Trigger == Trigger && (Trigger != SceneTrigger.Enter || o.Area.Equals(Area))
            && o.StepsText() == StepsText();

        /// <summary>Move everything positional (the level grew on the left/bottom).</summary>
        public void Offset(Vector2Int d)
        {
            Area = new RectInt(Area.position + d, Area.size);
            for (int i = 0; i < Steps.Count; i++)
            {
                SceneStep s = Steps[i];
                if (s.Kind != SceneStepKind.Look) continue;
                s.X += d.x;
                s.Y += d.y;
                Steps[i] = s;
            }
        }

        public static bool IsValidName(string name)
        {
            if (string.IsNullOrEmpty(name) || name.Length > 40) return false;
            foreach (char c in name)
                if (!(char.IsLetterOrDigit(c) || c == '_' || c == '-')) return false;
            return true;
        }

        public static bool TryParseTrigger(string text, out SceneTrigger trigger, out RectInt area, out string error)
        {
            trigger = SceneTrigger.Start;
            area = default;
            error = null;
            string[] p = text.Trim().Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            if (p.Length == 1 && p[0] == "start") return true;
            if (p.Length == 1 && p[0] == "exit") { trigger = SceneTrigger.Exit; return true; }
            if (p.Length == 5 && p[0] == "enter" && Int(p[1], out int x) && Int(p[2], out int y) && Int(p[3], out int w) && Int(p[4], out int h)
                && w > 0 && h > 0)
            {
                trigger = SceneTrigger.Enter;
                area = new RectInt(x, y, w, h);
                return true;
            }
            error = $"scene trigger must be 'start', 'exit' or 'enter x y w h', got '{text.Trim()}'";
            return false;
        }

        /// <summary>Parse one step line. Blank lines and // comments give null with no error.</summary>
        public static SceneStep? ParseStep(string line, out string error)
        {
            error = null;
            line = line.Trim();
            if (line.Length == 0 || line.StartsWith("//")) return null;
            int sp = line.IndexOf(' ');
            string verb = sp < 0 ? line : line.Substring(0, sp);
            string rest = sp < 0 ? "" : line.Substring(sp + 1).Trim();
            switch (verb)
            {
                case "say":
                {
                    if (rest.Length == 0) { error = "say needs some text"; return null; }
                    string who = "", text = rest;
                    int colon = rest.IndexOf(':');
                    if (colon > 0 && colon <= 20 && rest.Substring(0, colon).IndexOf(' ') < 0)
                    {
                        who = rest.Substring(0, colon);
                        text = rest.Substring(colon + 1).Trim();
                    }
                    return new SceneStep { Kind = SceneStepKind.Say, Who = who, Text = text };
                }
                case "card":
                    if (rest.Length == 0) { error = "card needs some text"; return null; }
                    return new SceneStep { Kind = SceneStepKind.Card, Text = rest };
                case "look":
                {
                    string[] p = rest.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                    if (p.Length != 2 || !Float(p[0], out float x) || !Float(p[1], out float y)) { error = "look needs 'look x y'"; return null; }
                    return new SceneStep { Kind = SceneStepKind.Look, X = x, Y = y };
                }
                case "back":
                    return new SceneStep { Kind = SceneStepKind.Back };
                case "wait":
                    if (!Float(rest, out float s) || s < 0f || s > 30f) { error = "wait needs seconds (0-30)"; return null; }
                    return new SceneStep { Kind = SceneStepKind.Wait, Amount = s };
                case "walk":
                    if (!Float(rest, out float t) || Mathf.Abs(t) > 64f || t == 0f) { error = "walk needs tiles, e.g. 'walk 3' or 'walk -2'"; return null; }
                    return new SceneStep { Kind = SceneStepKind.Walk, Amount = t };
                case "jump":
                    return new SceneStep { Kind = SceneStepKind.Jump };
                default:
                    error = $"unknown step '{verb}' ({Help})";
                    return null;
            }
        }

        /// <summary>Parse a whole script (one step per line). On error, <paramref name="error"/> names the line.</summary>
        public static List<SceneStep> ParseSteps(string text, out string error)
        {
            error = null;
            var steps = new List<SceneStep>();
            string[] lines = (text ?? "").Replace("\r", "").Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                SceneStep? s = ParseStep(lines[i], out string e);
                if (e != null) { error = $"line {i + 1}: {e}"; return null; }
                if (s != null) steps.Add(s.Value);
            }
            return steps;
        }

        private static bool Int(string s, out int v) => int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out v);
        private static bool Float(string s, out float v) => float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v);
    }
}
