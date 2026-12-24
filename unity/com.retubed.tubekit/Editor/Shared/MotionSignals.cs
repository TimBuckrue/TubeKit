// COPY of src\Levels\Features\Motion\MotionSignals.cs (TubeKit). Do not edit here: edit the original and run tools\sync_unity_shared.py.
// The level feature "motion"'s signals: its part of levels.json, shared by every reader (MotionFeature.cs reads the
// motions). A trigger sends a signal when something happens. A listener does one thing on its node when a signal arrives.
// No logic: no counters, conditions, or variables.
//
// A level's field "triggers": { node, when, in, send, delay, repeat, once, zone }.
//   when    enter, leave (the player's head or feet in the zone), touch (a hand's poke point at the node's colliders),
//           shot (a bullet hits them), load (the level is shown), signal (the signal "in" arrives), end, start (the node's
//           motion reaches its end or its start)
//   send    the signal's name. Names are 1 to 40 letters, digits, spaces, hyphens, and underscores, compared without case
//   delay   seconds of game time before it is sent, 0 to 3600
//   repeat  for load and signal: it is sent again every so many seconds, 0 (never), or 0.1 to 3600
//   once    it sends only the first time. Without it, enter, leave, touch, and shot rest 0.5 s between sends
//   zone    for enter and leave, in the node's own space: { shape: box, center, size } or { shape: sphere, center,
//           radius } or { shape: capsule, center, radius, height, axis }
// A level's field "listeners": { node, signal, do }, "do" one of the action words: play, reverse, toggle, stop (the node's
// motion), show, hide, toggleShown, teleport (the player to the node), playSound, stopSound (the node's sound,
// MotionSounds.cs), or a word another level feature carries out
// (LevelFeature.SignalWords). A word this TubeKit does not know is a warning, and that listener is left out.
using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace TubeKit.Backend
{
    internal sealed partial class MotionFeature
    {
        internal const int MostTriggers = 256, MostListeners = 512;
        internal const float LongestDelay = 3600f, ShortestRepeat = 0.1f;

        internal const string WhenEnter = "enter", WhenLeave = "leave", WhenTouch = "touch", WhenShot = "shot", WhenLoad = "load",
                              WhenSignal = "signal", WhenEnd = "end", WhenStart = "start";
        internal static readonly string[] WhenWords = { WhenEnter, WhenLeave, WhenTouch, WhenShot, WhenLoad, WhenSignal, WhenEnd, WhenStart };
        internal static readonly string[] ZoneShapes = { "box", "sphere", "capsule" };

        internal const string DoPlay = "play", DoReverse = "reverse", DoToggle = "toggle", DoStop = "stop", DoShow = "show", DoHide = "hide",
                              DoToggleShown = "toggleShown", DoTeleport = "teleport";
        /// <summary>the action words this feature carries out itself</summary>
        internal static readonly string[] OwnWords = { DoPlay, DoReverse, DoToggle, DoStop, DoShow, DoHide, DoToggleShown, DoTeleport, DoPlaySound, DoStopSound };
        /// <summary>the words that play the node's motion, so the node needs one</summary>
        internal static readonly string[] MotionWords = { DoPlay, DoReverse, DoToggle, DoStop };

        static readonly Regex SignalName = new Regex("^[A-Za-z0-9_-]([A-Za-z0-9 _-]{0,38}[A-Za-z0-9_-])?$");
        static readonly Regex WordChars = new Regex("^[A-Za-z][A-Za-z0-9]{0,39}$");

        internal override string[] SignalWords => OwnWords;

        /// <summary>true when the text is a signal's name: 1 to 40 letters, digits, spaces, hyphens, and underscores, no space at either end</summary>
        internal static bool IsSignalName(string s) => s != null && SignalName.IsMatch(s);

        /// <summary>a signal's name as names are compared: without case</summary>
        internal static string Key(string name) => (name ?? "").ToLowerInvariant();

        /// <summary>every action word the level features carry out, in the features' order</summary>
        internal static List<string> KnownWords()
        {
            var all = new List<string>();
            foreach (var f in LevelFeatureList.All)
            {
                var w = f.SignalWords;
                if (w == null) continue;
                foreach (var x in w) if (!all.Contains(x)) all.Add(x);
            }
            return all;
        }

        // ------------------------------------------------------------------------------------------ reading

        static void ReadSignals(LevelRead r, JValue v, MotionPart part)
        {
            var list = LevelReader.OptList(v, "triggers", "triggers");
            if (list.Count > MostTriggers)
                throw new LevelReader.Mistake("triggers", "a level has at most " + MostTriggers + " triggers, and this one has " + list.Count + ".");
            for (int i = 0; i < list.Count; i++) part.Triggers.Add(Trigger(list[i], "triggers[" + i + "]"));
            var ls = LevelReader.OptList(v, "listeners", "listeners");
            if (ls.Count > MostListeners)
                throw new LevelReader.Mistake("listeners", "a level has at most " + MostListeners + " listeners, and this one has " + ls.Count + ".");
            var known = KnownWords();
            for (int i = 0; i < ls.Count; i++)
            {
                string p = "listeners[" + i + "]";
                LevelReader.Obj(ls[i], p);
                var l = new LvlListener
                {
                    Index = i,
                    Node = LevelReader.ReqInt(ls[i], "node", p + ".node", 0, int.MaxValue),
                    Signal = ReadName(ls[i], "signal", p + ".signal"),
                };
                var dv = LevelReader.Need(ls[i], "do", p + ".do");
                if (dv.Kind != JKind.String || !WordChars.IsMatch(dv.String)) throw new LevelReader.Mistake(p + ".do", "must be an action's word, such as play or show.");
                l.Do = dv.String;
                if (!known.Contains(l.Do))
                {
                    r.Warn(p + ".do", "the action " + l.Do + " is not known to this TubeKit, so this listener is left out.");
                    continue;
                }
                part.Listeners.Add(l);
            }
        }

        static LvlTrigger Trigger(JValue v, string p)
        {
            LevelReader.Obj(v, p);
            var t = new LvlTrigger
            {
                Node = LevelReader.ReqInt(v, "node", p + ".node", 0, int.MaxValue),
                When = LevelReader.ReqEnum(v, "when", p + ".when", WhenWords),
            };
            if (t.When == WhenSignal) t.In = ReadName(v, "in", p + ".in");
            t.Send = ReadName(v, "send", p + ".send");
            t.Delay = LevelReader.OptNum(v, "delay", p + ".delay", 0f, LongestDelay, 0f);
            t.Repeat = LevelReader.OptNum(v, "repeat", p + ".repeat", 0f, LongestDelay, 0f);
            if (t.Repeat > 0f && t.Repeat < ShortestRepeat) throw new LevelReader.Mistake(p + ".repeat", "must be 0, or from 0.1 to 3600.");
            if (t.Repeat > 0f && t.When != WhenLoad && t.When != WhenSignal)
                throw new LevelReader.Mistake(p + ".repeat", "repeats only for load and signal.");
            t.Once = LevelReader.OptBool(v, "once", p + ".once", false);
            if (t.When == WhenEnter || t.When == WhenLeave) t.Zone = Zone(LevelReader.Need(v, "zone", p + ".zone"), p + ".zone");
            return t;
        }

        static LvlZone Zone(JValue v, string p)
        {
            LevelReader.Obj(v, p);
            var z = new LvlZone { Shape = LevelReader.ReqEnum(v, "shape", p + ".shape", ZoneShapes) };
            z.Center = LevelReader.OptVec(v, "center", p + ".center", 3, z.Center);
            switch (z.Shape)
            {
                case "box":
                    z.Size = LevelReader.ReqVec(v, "size", p + ".size", 3);
                    if (!(z.Size[0] > 0f && z.Size[1] > 0f && z.Size[2] > 0f)) throw new LevelReader.Mistake(p + ".size", "must be 3 numbers above 0.");
                    break;
                case "sphere":
                    z.Radius = LevelReader.ReqNum(v, "radius", p + ".radius", 0f, float.MaxValue, true);
                    break;
                default:
                    z.Radius = LevelReader.ReqNum(v, "radius", p + ".radius", 0f, float.MaxValue, true);
                    z.Height = LevelReader.ReqNum(v, "height", p + ".height", 0f, float.MaxValue);
                    z.Axis = LevelReader.OptInt(v, "axis", p + ".axis", 0, 2, 1);
                    break;
            }
            return z;
        }

        static string ReadName(JValue o, string key, string p)
        {
            var v = LevelReader.Need(o, key, p);
            if (v.Kind != JKind.String || !IsSignalName(v.String))
                throw new LevelReader.Mistake(p, "must be a signal's name: 1 to 40 letters, digits, spaces, hyphens, or underscores.");
            return v.String;
        }

        static void CheckSignals(LvlLevel l, MotionPart part)
        {
            int count = l.Nodes.Count;
            for (int i = 0; i < part.Triggers.Count; i++)
            {
                var t = part.Triggers[i];
                string p = "triggers[" + i + "]";
                if (t.Node >= count) throw new LevelReader.Mistake(p + ".node", "must be the index of a node.");
                if ((t.When == WhenTouch || t.When == WhenShot) && !HasCollider(l, t.Node))
                    throw new LevelReader.Mistake(p + ".when", "nodes[" + t.Node + "] has no collider to " + (t.When == WhenTouch ? "touch." : "shoot."));
                if ((t.When == WhenEnd || t.When == WhenStart) && MotionOn(part, t.Node) == null)
                    throw new LevelReader.Mistake(p + ".when", "nodes[" + t.Node + "] has no motion.");
            }
            for (int i = 0; i < part.Listeners.Count; i++)
            {
                var ls = part.Listeners[i];
                string p = "listeners[" + ls.Index + "]";
                if (ls.Node >= count) throw new LevelReader.Mistake(p + ".node", "must be the index of a node.");
                if (Array.IndexOf(MotionWords, ls.Do) >= 0 && MotionOn(part, ls.Node) == null)
                    throw new LevelReader.Mistake(p + ".do", "nodes[" + ls.Node + "] has no motion to play.");
                if (Array.IndexOf(SoundWords, ls.Do) >= 0 && SoundOn(part, ls.Node) == null)
                    throw new LevelReader.Mistake(p + ".do", "nodes[" + ls.Node + "] has no sound to play.");
            }
        }

        /// <summary>true when the node or a node under it has a collider</summary>
        static bool HasCollider(LvlLevel l, int node)
        {
            for (int i = node; i < l.Nodes.Count; i++)
                if (l.Nodes[i].Colliders.Count > 0 && Under(l, i, node)) return true;
            return false;
        }

        /// <summary>the motion on the node, or null</summary>
        internal static LvlMotion MotionOn(MotionPart part, int node)
        {
            foreach (var m in part.Motions) if (m.Node == node) return m;
            return null;
        }

        static void DigestSignals(StringBuilder sb, MotionPart part)
        {
            foreach (var t in part.Triggers)
            {
                sb.Append("\n trigger ").Append(t.Node).Append(' ').Append(t.When).Append(' ').Append(t.In ?? "-").Append(" > ").Append(t.Send)
                  .Append(' ').Append(N(t.Delay)).Append(' ').Append(N(t.Repeat)).Append(' ').Append(t.Once ? "once" : "again");
                if (t.Zone != null)
                {
                    var z = t.Zone;
                    sb.Append(" zone ").Append(z.Shape).Append(' ').Append(V(z.Center, 0, 3)).Append(' ').Append(z.Size != null ? V(z.Size, 0, 3) : "-")
                      .Append(' ').Append(N(z.Radius)).Append(' ').Append(N(z.Height)).Append(' ').Append(z.Axis);
                }
            }
            foreach (var l in part.Listeners)
                sb.Append("\n listener ").Append(l.Node).Append(' ').Append(l.Signal).Append(" > ").Append(l.Do);
        }
    }

    /// <summary>sends a signal when something happens on its node</summary>
    internal sealed class LvlTrigger
    {
        internal int Node;
        internal string When, In, Send;
        internal float Delay, Repeat;
        internal bool Once;
        /// <summary>for enter and leave, else null</summary>
        internal LvlZone Zone;
    }

    /// <summary>a zone in its node's own space</summary>
    internal sealed class LvlZone
    {
        internal string Shape;
        internal float[] Center = { 0, 0, 0 };
        internal float[] Size;
        internal float Radius, Height;
        internal int Axis = 1;
    }

    /// <summary>does one thing on its node when a signal arrives</summary>
    internal sealed class LvlListener
    {
        /// <summary>its place in the file's list, for messages (a listener with an unknown word is left out)</summary>
        internal int Index;
        internal int Node;
        internal string Signal, Do;
    }
}
