// COPY of src\Levels\Features\Motion\MotionFeature.cs (TubeKit). Do not edit here: edit the original and run tools\sync_unity_shared.py.
// The level feature "motion": parts that move, turn, scale, show and hide, and lights that change, played by TubeKit on
// the game's clock from keys TubeKit for Unity samples out of clips made in Unity's Animation window. This is its part of
// levels.json, shared by every reader (LevelFeature.cs). The game's part is MotionFeature.Game.cs with the player in
// MotionPlayer.Game.cs, TubeKit for Unity's is Editor\Levels\Features\MotionFeature.Editor.cs, the Python validator's is
// python\tubekit_py\levelfeatures\motion.py. docs\LEVEL_PACKAGE.md, "Moving parts", says what each field means.
//
// A level's field "motions": a list of motions. A motion is one clip on one node (the node a TubeKit Motion or an
// Animator sits on in Unity): how long it is, how it starts and plays, its speed, and its tracks, one per node the clip
// moves, that node or a node under it. A track holds the node's local pose as keys, each channel on its own: "pos" [t, x,
// y, z], "rot" [t, x, y, z, w], "scale" [t, x, y, z], "active" [t, 0 or 1], "lightOn" [t, 0 or 1], "lightIntensity" [t,
// v], and "lightColor" [t, r, g, b]. Between keys the pose is linear, a rotation the shortest way, and the on and off
// values hold until the next key. Before the first key a channel has the first key's value, after the last the last's.
// "sweep" is the box, in the level's space, its colliders cover over the whole clip (6 numbers, the lowest corner, then
// the highest).
//
// A node's field "hidden": true when the node starts switched off (a signal or its clip may switch it on).
//
// minReader is 2 for a level with a motion or a hidden node: a TubeKit that ignores them shows a part that stands still
// where it should move, or a part that should be hidden.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace TubeKit.Backend
{
    internal sealed partial class MotionFeature : LevelFeature
    {
        internal override string Name => "motion";
        internal override int Order => 150;

        /// <summary>the most motions a level has, tracks a motion has, and keys a level has in all, counted over every channel</summary>
        internal const int MostMotions = 200, MostTracks = 256, MostKeys = 200000;
        /// <summary>the shortest and longest clip, in seconds</summary>
        internal const float ShortestLength = 0.01f, LongestLength = 600f;
        /// <summary>the slowest and fastest speed a motion plays at</summary>
        internal const float SlowestSpeed = 0.05f, FastestSpeed = 20f;
        /// <summary>how far from length 1 a rotation key may be, before it is made length 1</summary>
        internal const double RotationSlack = 1e-3;

        internal const string StartsLoad = "load", StartsSignal = "signal";
        internal const string PlaysOnce = "once", PlaysThereAndBack = "thereAndBack", PlaysLoop = "loop", PlaysPingPong = "pingPong";
        internal static readonly string[] StartsWords = { StartsLoad, StartsSignal };
        internal static readonly string[] PlaysWords = { PlaysOnce, PlaysThereAndBack, PlaysLoop, PlaysPingPong };

        /// <summary>the channels of a track, in the order they are read and written, and the numbers each key holds after its time</summary>
        internal static readonly string[] Channels = { "pos", "rot", "scale", "active", "lightOn", "lightIntensity", "lightColor" };
        internal static readonly int[] Widths = { 3, 4, 3, 1, 1, 1, 3 };
        internal const int Pos = 0, Rot = 1, Scale = 2, Active = 3, LightOn = 4, LightIntensity = 5, LightColor = 6;

        // ------------------------------------------------------------------------------------------ reading
        internal override void ReadLevel(LevelRead r, JValue level, LvlLevel l)
        {
            var part = new MotionPart();
            l.Parts.Set(part);
            var list = LevelReader.OptList(level, "motions", "motions");
            if (list.Count > MostMotions)
                throw new LevelReader.Mistake("motions", "a level has at most " + MostMotions + " motions, and this one has " + list.Count + ".");
            int keys = 0;
            for (int i = 0; i < list.Count; i++)
                part.Motions.Add(Motion(list[i], "motions[" + i + "]", ref keys));
            if (keys > MostKeys)
                throw new LevelReader.Mistake("motions", "a level has at most 200,000 keys, and this one has " + keys.ToString("N0", CultureInfo.InvariantCulture) + ".");
            part.Keys = keys;
            ReadSignals(r, level, part);
            ReadSounds(r, level, part);
        }

        static LvlMotion Motion(JValue v, string p, ref int keys)
        {
            LevelReader.Obj(v, p);
            var m = new LvlMotion
            {
                Node = LevelReader.ReqInt(v, "node", p + ".node", 0, int.MaxValue),
                Length = LevelReader.ReqNum(v, "length", p + ".length", ShortestLength, LongestLength),
            };
            m.Starts = OptWord(v, "starts", p + ".starts", StartsWords, StartsLoad);
            m.Plays = OptWord(v, "plays", p + ".plays", PlaysWords, PlaysOnce);
            m.Speed = LevelReader.OptNum(v, "speed", p + ".speed", SlowestSpeed, FastestSpeed, 1f);
            var tracks = LevelReader.ReqList(v, "tracks", p + ".tracks");
            if (tracks.Count < 1 || tracks.Count > MostTracks)
                throw new LevelReader.Mistake(p + ".tracks", "must have from 1 to " + MostTracks + " tracks.");
            for (int k = 0; k < tracks.Count; k++)
                m.Tracks.Add(Track(tracks[k], p + ".tracks[" + k + "]", m.Length, ref keys));
            var sw = v.Get("sweep");
            if (sw != null && !sw.IsNull)
            {
                var s = LevelReader.Vec(sw, p + ".sweep", 6);
                if (!(s[0] <= s[3] && s[1] <= s[4] && s[2] <= s[5]))
                    throw new LevelReader.Mistake(p + ".sweep", "must be 6 numbers: the lowest x, y, and z, then the highest.");
                m.Sweep = s;
            }
            return m;
        }

        static LvlTrack Track(JValue v, string p, float length, ref int keys)
        {
            LevelReader.Obj(v, p);
            var t = new LvlTrack { Node = LevelReader.ReqInt(v, "node", p + ".node", 0, int.MaxValue) };
            bool any = false;
            for (int c = 0; c < Channels.Length; c++)
            {
                var cv = v.Get(Channels[c]);
                if (cv == null || cv.IsNull) continue;
                t.Keys[c] = Keys(cv, p + "." + Channels[c], c, length);
                keys += t.Keys[c].Count;
                any = true;
            }
            if (!any) throw new LevelReader.Mistake(p, "must have at least one channel: " + PackageReader.Join(Channels) + ".");
            return t;
        }

        static LvlKeys Keys(JValue v, string p, int channel, float length)
        {
            if (v.Kind != JKind.Array) throw new LevelReader.Mistake(p, "must be a list of keys.");
            if (v.Items.Count == 0) throw new LevelReader.Mistake(p, "must have at least one key.");
            int w = Widths[channel];
            var k = new LvlKeys(w, v.Items.Count);
            float last = 0f;
            for (int i = 0; i < v.Items.Count; i++)
            {
                string kp = p + "[" + i + "]";
                var a = LevelReader.Vec(v.Items[i], kp, w + 1);
                float t = a[0];
                if (!(t >= 0f && t <= length))
                    throw new LevelReader.Mistake(kp, "its time must be from 0 to the motion's length, " + LevelReader.F(length) + ".");
                if (i > 0 && !(t > last))
                    throw new LevelReader.Mistake(kp, "its time must come after the key before it.");
                last = t;
                k.Times[i] = t;
                if (channel == Rot)
                {
                    double len = Math.Sqrt(a[1] * (double)a[1] + a[2] * (double)a[2] + a[3] * (double)a[3] + a[4] * (double)a[4]);
                    if (Math.Abs(len - 1.0) > RotationSlack)
                        throw new LevelReader.Mistake(kp, "must be a time and a rotation: 4 numbers of length 1.");
                    for (int j = 1; j <= 4; j++) a[j] = (float)(a[j] / len);
                }
                else if (channel == Active || channel == LightOn)
                {
                    if (a[1] != 0f && a[1] != 1f) throw new LevelReader.Mistake(kp, "its value must be 0 or 1.");
                }
                else if (channel == LightIntensity || channel == LightColor)
                {
                    for (int j = 1; j <= w; j++)
                        if (a[j] < 0f) throw new LevelReader.Mistake(kp, "its values must be 0 or more.");
                }
                else if (channel == Scale)
                {
                    for (int j = 1; j <= w; j++)
                        if (a[j] == 0f) throw new LevelReader.Mistake(kp, "its scale must have no 0.");
                }
                Array.Copy(a, 1, k.Values, i * w, w);
            }
            return k;
        }

        static string OptWord(JValue o, string key, string p, string[] words, string dflt)
        {
            var v = o.Get(key);
            if (v == null || v.IsNull) return dflt;
            return LevelReader.Enum(v, p, words);
        }

        internal override void ReadNode(LevelRead r, JValue node, string path, int index, LvlLevel l, LvlNode n)
        {
            n.Parts.Set(new MotionNodePart { Hidden = LevelReader.OptBool(node, "hidden", path + ".hidden", false) });
        }

        internal override void CheckLevel(LevelRead r, LvlLevel l)
        {
            var part = l.Parts.Get<MotionPart>();
            if (part == null) return;
            int count = l.Nodes.Count;
            var motionOf = new Dictionary<int, int>();
            var trackOf = new Dictionary<int, string>();
            for (int i = 0; i < part.Motions.Count; i++)
            {
                var m = part.Motions[i];
                string p = "motions[" + i + "]";
                if (m.Node >= count) throw new LevelReader.Mistake(p + ".node", "must be the index of a node.");
                if (motionOf.TryGetValue(m.Node, out int other))
                    throw new LevelReader.Mistake(p + ".node", "nodes[" + m.Node + "] has a motion already, motions[" + other + "].");
                motionOf[m.Node] = i;
                for (int k = 0; k < m.Tracks.Count; k++)
                {
                    var t = m.Tracks[k];
                    string tp = p + ".tracks[" + k + "]";
                    if (t.Node >= count) throw new LevelReader.Mistake(tp + ".node", "must be the index of a node.");
                    if (!Under(l, t.Node, m.Node)) throw new LevelReader.Mistake(tp + ".node", "must be the motion's node or a node under it.");
                    if (trackOf.TryGetValue(t.Node, out string first))
                        throw new LevelReader.Mistake(tp + ".node", "nodes[" + t.Node + "] is moved by another track already, " + first + ".");
                    trackOf[t.Node] = tp;
                    if (l.Nodes[t.Node].Light == null)
                        for (int c = LightOn; c <= LightColor; c++)
                            if (t.Keys[c] != null) throw new LevelReader.Mistake(tp + "." + Channels[c], "nodes[" + t.Node + "] has no light.");
                }
            }
            CheckSounds(l, part);
            CheckSignals(l, part);
        }

        /// <summary>true when node is top or a node under it</summary>
        internal static bool Under(LvlLevel l, int node, int top)
        {
            for (int n = node; ; )
            {
                if (n == top) return true;
                var parent = l.Nodes[n].Parent;
                if (!parent.HasValue) return false;
                n = parent.Value;
            }
        }

        internal override int MinReader(LvlLevel l)
        {
            var part = l.Parts.Get<MotionPart>();
            if (part != null && (part.Motions.Count > 0 || part.Triggers.Count > 0 || part.Listeners.Count > 0)) return 2;
            foreach (var n in l.Nodes)
            {
                var np = n.Parts.Get<MotionNodePart>();
                if (np != null && np.Hidden) return 2;
            }
            return 1;
        }

        internal override void Budget(LvlLevel l, LevelBudget b)
        {
            var part = l.Parts.Get<MotionPart>();
            // a key is a time and up to four values, as floats
            if (part == null) return;
            b.Add(LevelBudget.Kind.Memory, part.Keys * 20L, "motion keys");
            long bytes = 0;
            foreach (var s in part.Sounds) bytes += s.Bytes;
            b.Add(LevelBudget.Kind.Memory, bytes, "level sounds");
        }

        // ------------------------------------------------------------------------------------------ digest
        internal override string Digest(LvlLevel l)
        {
            var part = l.Parts.Get<MotionPart>();
            if (part == null || (part.Motions.Count == 0 && part.Triggers.Count == 0 && part.Listeners.Count == 0 && part.Sounds.Count == 0)) return null;
            var sb = new StringBuilder();
            sb.Append(part.Motions.Count).Append(" motions, ").Append(part.Keys).Append(" keys");
            foreach (var m in part.Motions)
            {
                sb.Append("\n motion ").Append(m.Node).Append(' ').Append(N(m.Length)).Append(' ').Append(m.Starts).Append(' ').Append(m.Plays)
                  .Append(' ').Append(N(m.Speed)).Append(' ').Append(m.Sweep != null ? V(m.Sweep, 0, 6) : "-");
                foreach (var t in m.Tracks)
                {
                    sb.Append("\n  track ").Append(t.Node);
                    for (int c = 0; c < Channels.Length; c++)
                    {
                        var k = t.Keys[c];
                        if (k == null) continue;
                        sb.Append(' ').Append(Channels[c]).Append('[');
                        for (int i = 0; i < k.Count; i++)
                        {
                            if (i > 0) sb.Append(';');
                            sb.Append(N(k.Times[i])).Append(' ').Append(V(k.Values, i * k.Width, k.Width));
                        }
                        sb.Append(']');
                    }
                }
            }
            DigestSignals(sb, part);
            DigestSounds(sb, part);
            return sb.ToString();
        }

        internal override string DigestNode(LvlNode n)
        {
            var p = n.Parts.Get<MotionNodePart>();
            return p != null && p.Hidden ? "hidden" : null;
        }

        /// <summary>a number as the digests write it: at most 5 decimals, no trailing zeros</summary>
        internal static string N(float f)
        {
            double v = Math.Round((double)f, 5);
            return v == 0 ? "0" : v.ToString("0.#####", CultureInfo.InvariantCulture);
        }

        static string V(float[] a, int from, int n)
        {
            var parts = new string[n];
            for (int i = 0; i < n; i++) parts[i] = N(a[from + i]);
            return "(" + string.Join(" ", parts) + ")";
        }

        // ------------------------------------------------------------------------------------------ questions
        /// <summary>the level's motions, or an empty list</summary>
        internal static IReadOnlyList<LvlMotion> MotionsOf(LvlLevel l)
        {
            var part = l != null ? l.Parts.Get<MotionPart>() : null;
            return part != null ? (IReadOnlyList<LvlMotion>)part.Motions : new LvlMotion[0];
        }

        /// <summary>true when the node starts switched off</summary>
        internal static bool IsHidden(LvlNode n)
        {
            var p = n != null ? n.Parts.Get<MotionNodePart>() : null;
            return p != null && p.Hidden;
        }
    }

    /// <summary>what the motion feature read of a level</summary>
    internal sealed class MotionPart
    {
        internal readonly List<LvlMotion> Motions = new List<LvlMotion>();
        internal readonly List<LvlTrigger> Triggers = new List<LvlTrigger>();
        internal readonly List<LvlListener> Listeners = new List<LvlListener>();
        internal readonly List<LvlSound> Sounds = new List<LvlSound>();
        /// <summary>the keys of every channel of every track, in all</summary>
        internal int Keys;
    }

    /// <summary>what the motion feature read of a node</summary>
    internal sealed class MotionNodePart
    {
        /// <summary>the node starts switched off</summary>
        internal bool Hidden;
    }

    /// <summary>one clip on one node, with a track for each node it moves</summary>
    internal sealed class LvlMotion
    {
        internal int Node;
        internal float Length;
        internal string Starts = MotionFeature.StartsLoad, Plays = MotionFeature.PlaysOnce;
        internal float Speed = 1f;
        internal readonly List<LvlTrack> Tracks = new List<LvlTrack>();
        /// <summary>null, or the box its colliders cover over the clip: the lowest x, y, z, then the highest, in the level's space</summary>
        internal float[] Sweep;
    }

    /// <summary>the keys of one node, a channel each (null when the clip does not change it), in MotionFeature.Channels' order</summary>
    internal sealed class LvlTrack
    {
        internal int Node;
        internal readonly LvlKeys[] Keys = new LvlKeys[MotionFeature.Channels.Length];
    }

    /// <summary>the keys of one channel: their times, rising, and Width values per key</summary>
    internal sealed class LvlKeys
    {
        internal readonly int Width;
        internal readonly float[] Times;
        internal readonly float[] Values;

        internal LvlKeys(int width, int count)
        {
            Width = width;
            Times = new float[count];
            Values = new float[count * width];
        }

        internal int Count => Times.Length;
    }
}
