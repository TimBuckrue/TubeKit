// The signals of a level (the level feature "motion"; MotionSignals.cs reads them, MotionPlayer.Game.cs is the rest of
// LevelMotion). Triggers watch for what happens and send a signal. A signal is queued and arrives the next frame, at most
// 64 a frame, so a trigger that answers its own signal at once cannot hang the game. When it arrives, every listener of
// that name does its one thing, every trigger set to that signal fires, and every handler another feature asked for runs.
//
// Everything runs on the game's clock and stops in the pause: delays, repeats, and the watches.
//   enter and leave  each frame, the player's head and feet (tested 0.15 m above the ground point) against the zone in
//                    its node's present pose. Once in, the player is out only 0.1 m past the zone, so an edge or a
//                    floor that rises with its zone does not send its signal twice. No collider in the game: the probe
//                    found a trigger collider sees the player's body only on two layers and every piece of the
//                    scene's geometry besides
//   touch            each frame, each hand's poke point within 1.5 cm of the node's colliders, as the game's own buttons
//                    feel a press. It is felt again once the hand moved 3 cm away
//   shot             TubeKit's hit receiver on each collider of the node (MotionHit): one hit, one send
// Enter, leave, touch, and shot rest 0.5 s between sends unless they send once, as the game's door button rests.
//
// For the other features: Send, Listen, and AddAction (an action word of theirs, LevelFeature.SignalWords).
using System;
using System.Collections.Generic;
using UnityEngine;

namespace TubeKit.Backend
{
    internal sealed partial class LevelMotion
    {
        /// <summary>the most signals that arrive in one frame, and the most that wait in all</summary>
        const int SignalsPerFrame = 64, MostQueued = 1024;
        /// <summary>seconds a trigger of the player or a hand rests between sends</summary>
        internal const float Rest = 0.5f;
        /// <summary>how near a poke point presses (m), and how far it moves away before it presses again</summary>
        internal const float TouchNear = 0.015f, TouchAway = 0.03f;
        /// <summary>
        /// the player's feet are tested this far above the ground point (m): the player's body rides a moving floor up to
        /// 0.1 m into it (the probe measured it), so feet on the floor of a zone flush with that floor stay in it
        /// </summary>
        internal const float FeetUp = 0.15f;
        /// <summary>
        /// once in a zone, the player is out of it only past this margin (m): a head or a foot on the zone's edge, or a
        /// floor that rises with the zone, does not leave and enter it again, which would send its signal twice
        /// </summary>
        internal const float LeaveMargin = 0.1f;

        readonly List<Live> triggers = new List<Live>();
        readonly Dictionary<string, List<LvlListener>> listeners = new Dictionary<string, List<LvlListener>>();
        readonly Dictionary<string, List<Live>> onSignal = new Dictionary<string, List<Live>>();
        readonly Dictionary<string, List<Action<string>>> heard = new Dictionary<string, List<Action<string>>>();
        readonly Dictionary<string, Action<GameObject, int, string>> actions = new Dictionary<string, Action<GameObject, int, string>>(StringComparer.Ordinal);
        readonly Queue<string> queue = new Queue<string>();
        readonly List<Pending> pending = new List<Pending>();
        readonly List<Vector3> pokes = new List<Vector3>();
        readonly HashSet<string> unhandled = new HashSet<string>(StringComparer.Ordinal);
        bool overflowWarned;

        /// <summary>more poke points, which TubeKit's self-tests place by code (a desktop has no hand to press with)</summary>
        internal readonly List<Transform> ExtraPokes = new List<Transform>();

        /// <summary>how many signals arrived since the level loaded</summary>
        internal int SignalsArrived { get; private set; }

        // ------------------------------------------------------------------------------------------ for the other features

        /// <summary>sends a signal by its name (compared without case). It arrives the next frame</summary>
        internal void Send(string signal, string from = null)
        {
            if (string.IsNullOrEmpty(signal)) return;
            if (queue.Count >= MostQueued)
            {
                if (!overflowWarned) c.Log.Warning($"more than {MostQueued} signals wait at once, so the signal {signal} and later ones are dropped. A trigger may answer its own signal.");
                overflowWarned = true;
                return;
            }
            queue.Enqueue(signal);
            Note("send " + signal + (from != null ? " from " + from : ""));
        }

        /// <summary>runs the handler each time the signal arrives, with the signal's name as it was sent</summary>
        internal void Listen(string signal, Action<string> handler)
        {
            if (string.IsNullOrEmpty(signal) || handler == null) return;
            string k = MotionFeature.Key(signal);
            if (!heard.TryGetValue(k, out var list)) heard[k] = list = new List<Action<string>>();
            list.Add(handler);
        }

        /// <summary>
        /// carries out an action word of another feature (its LevelFeature.SignalWords) when a listener of the level names
        /// it: the handler gets the listener's node, its index, and the signal. Ask in BeforeNodes or AfterNodes
        /// </summary>
        internal void AddAction(string word, Action<GameObject, int, string> handler)
        {
            if (!string.IsNullOrEmpty(word) && handler != null) actions[word] = handler;
        }

        // ------------------------------------------------------------------------------------------ the build

        void BindSignals()
        {
            var part = level.Parts.Get<MotionPart>();
            if (part == null) return;
            for (int i = 0; i < part.Triggers.Count; i++)
            {
                var t = part.Triggers[i];
                var go = nodes[t.Node];
                if (go == null) continue;
                var live = new Live { T = t, Index = i, Go = go };
                if (t.When == MotionFeature.WhenTouch || t.When == MotionFeature.WhenShot)
                    foreach (var col in go.GetComponentsInChildren<Collider>(true))
                    {
                        if (col == null || col.isTrigger) continue;
                        live.Colliders.Add(col);
                        if (t.When == MotionFeature.WhenShot) MotionGame.Shootable(col.gameObject, this, NodeAbove(col.transform), Moves(col.gameObject));
                    }
                if (t.When == MotionFeature.WhenSignal) Add(onSignal, MotionFeature.Key(t.In), live);
                triggers.Add(live);
            }
            var nav = c.Find<NavigationExclusions>();
            foreach (var l in part.Listeners)
            {
                if (l.Do == MotionFeature.DoShow || l.Do == MotionFeature.DoHide || l.Do == MotionFeature.DoToggleShown) nav?.LeaveOut(nodes[l.Node]);
                string k = MotionFeature.Key(l.Signal);
                if (!listeners.TryGetValue(k, out var list)) listeners[k] = list = new List<LvlListener>();
                list.Add(l);
            }
        }

        static void Add(Dictionary<string, List<Live>> map, string key, Live live)
        {
            if (!map.TryGetValue(key, out var list)) map[key] = list = new List<Live>();
            list.Add(live);
        }

        /// <summary>the level is shown (or put back by ResetAll): the load triggers fire</summary>
        void Loaded()
        {
            foreach (var t in triggers)
                if (t.T.When == MotionFeature.WhenLoad) Fire(t);
        }

        void ResetSignals()
        {
            queue.Clear();
            pending.Clear();
            foreach (var t in triggers)
            {
                t.Fired = false;
                t.Last = float.NegativeInfinity;
                t.Inside = false;
                t.Touching = false;
            }
        }

        // ------------------------------------------------------------------------------------------ each frame

        void SignalsTick()
        {
            float now = Time.time;
            List<Live> due = null;
            for (int i = 0; i < pending.Count; i++)
            {
                if (pending[i].At > now) continue;
                (due ?? (due = new List<Live>())).Add(pending[i].Trigger);
                pending.RemoveAt(i--);
            }
            if (due != null) foreach (var t in due) Emit(t, now);
            Watch(now);
            int n = Math.Min(queue.Count, SignalsPerFrame);
            for (int i = 0; i < n; i++) Arrive(queue.Dequeue());
        }

        /// <summary>the zones and the poke points</summary>
        void Watch(float now)
        {
            bool zones = false, touch = false;
            foreach (var t in triggers)
            {
                if (t.T.Zone != null) zones = true;
                else if (t.T.When == MotionFeature.WhenTouch) touch = true;
            }
            Vector3? head = null, feet = null;
            if (zones)
            {
                try
                {
                    var cam = c.HeadCamera;
                    if (cam != null) head = cam.transform.position;
                    feet = LevelGame.PlayerPosition();
                    if (feet.HasValue) feet = feet.Value + Vector3.up * FeetUp;
                }
                catch (Exception) { }
            }
            if (touch)
            {
                pokes.Clear();
                if (pokesOff == null)
                {
                    try { MotionGame.Pokes(pokes); }
                    catch (Exception e) { pokesOff = e.GetType().Name; }
                }
                foreach (var tr in ExtraPokes) if (tr != null) pokes.Add(tr.position);
            }
            foreach (var t in triggers)
            {
                if (t.Go == null || !t.Go.activeInHierarchy) continue;
                if (t.T.Zone != null)
                {
                    var m = t.Go.transform.worldToLocalMatrix;
                    // the margin in the zone's own space: meters over the node's scale
                    var s = t.Go.transform.lossyScale;
                    float margin = t.Inside ? LeaveMargin : 0f;
                    var grow = new Vector3(margin / Mathf.Max(1e-4f, Mathf.Abs(s.x)), margin / Mathf.Max(1e-4f, Mathf.Abs(s.y)), margin / Mathf.Max(1e-4f, Mathf.Abs(s.z)));
                    bool inside = (head.HasValue && InZone(t.T.Zone, m.MultiplyPoint3x4(head.Value), grow)) || (feet.HasValue && InZone(t.T.Zone, m.MultiplyPoint3x4(feet.Value), grow));
                    bool was = t.Inside;
                    t.Inside = inside;
                    if (inside && !was && t.T.When == MotionFeature.WhenEnter) Fire(t);
                    if (!inside && was && t.T.When == MotionFeature.WhenLeave) Fire(t);
                }
                else if (t.T.When == MotionFeature.WhenTouch)
                {
                    float nearest = float.MaxValue;
                    foreach (var p in pokes)
                        foreach (var col in t.Colliders)
                        {
                            if (col == null || !col.enabled || !col.gameObject.activeInHierarchy) continue;
                            nearest = Mathf.Min(nearest, Distance(col, p));
                        }
                    if (!t.Touching && nearest <= TouchNear) { t.Touching = true; Fire(t); }
                    else if (t.Touching && nearest > TouchAway) t.Touching = false;
                }
            }
        }

        static float Distance(Collider col, Vector3 p)
        {
            // a concave mesh has no closest point in Unity's physics: its box stands in
            if (col is MeshCollider mc && !mc.convex) return Mathf.Sqrt(col.bounds.SqrDistance(p));
            return (col.ClosestPoint(p) - p).magnitude;
        }

        /// <summary>true when a point in the zone's node's own space is in the zone, grown by a margin on each axis of that space</summary>
        internal static bool InZone(LvlZone z, Vector3 p, Vector3 grow)
        {
            var d = p - new Vector3(z.Center[0], z.Center[1], z.Center[2]);
            float r = z.Radius + Mathf.Max(grow.x, Mathf.Max(grow.y, grow.z));
            switch (z.Shape)
            {
                case "box":
                    return Mathf.Abs(d.x) <= z.Size[0] * 0.5f + grow.x && Mathf.Abs(d.y) <= z.Size[1] * 0.5f + grow.y && Mathf.Abs(d.z) <= z.Size[2] * 0.5f + grow.z;
                case "sphere":
                    return d.sqrMagnitude <= r * r;
                default:
                    // Unity's capsule: its height counts the round ends, along axis 0 (x), 1 (y), or 2 (z)
                    float half = Mathf.Max(0f, z.Height * 0.5f - z.Radius);
                    float along = z.Axis == 0 ? d.x : z.Axis == 2 ? d.z : d.y;
                    var side = d;
                    if (z.Axis == 0) side.x = 0f; else if (z.Axis == 2) side.z = 0f; else side.y = 0f;
                    float beyond = Mathf.Max(0f, Mathf.Abs(along) - half);
                    return side.sqrMagnitude + beyond * beyond <= r * r;
            }
        }

        // ------------------------------------------------------------------------------------------ what happens

        void MotionReached(int node, bool end)
        {
            string when = end ? MotionFeature.WhenEnd : MotionFeature.WhenStart;
            foreach (var t in triggers)
                if (t.T.Node == node && t.T.When == when) Fire(t);
        }

        void ShotAt(int node)
        {
            if (node < 0 || level == null) return;
            foreach (var t in triggers)
                if (t.T.When == MotionFeature.WhenShot && MotionFeature.Under(level, node, t.T.Node)) Fire(t);
        }

        /// <summary>a trigger's event happened: it sends now or after its delay, unless it sent once already or rests</summary>
        void Fire(Live t)
        {
            float now = Time.time;
            if (t.T.Once && t.Fired) return;
            string w = t.T.When;
            bool rests = w == MotionFeature.WhenEnter || w == MotionFeature.WhenLeave || w == MotionFeature.WhenTouch || w == MotionFeature.WhenShot;
            if (rests && !t.T.Once && now - t.Last < Rest) return;
            t.Fired = true;
            t.Last = now;
            Note("trigger " + t.Index + " " + w + " on " + t.Go.name);
            if (t.T.Delay > 0f) pending.Add(new Pending { At = now + t.T.Delay, Trigger = t });
            else Emit(t, now);
        }

        /// <summary>a trigger sends its signal, and starts over its repeat when it has one (one repeat a trigger, so a signal that arrives again starts it anew)</summary>
        void Emit(Live t, float now)
        {
            Send(t.T.Send, "trigger " + t.Index);
            if (t.T.Repeat <= 0f) return;
            pending.RemoveAll(p => p.Trigger == t);
            pending.Add(new Pending { At = now + t.T.Repeat, Trigger = t });
        }

        void Arrive(string signal)
        {
            SignalsArrived++;
            string k = MotionFeature.Key(signal);
            Note("signal " + signal);
            if (listeners.TryGetValue(k, out var ls))
                foreach (var l in ls) Do(l, signal);
            if (onSignal.TryGetValue(k, out var ts))
                foreach (var t in ts) Fire(t);
            if (heard.TryGetValue(k, out var hs))
                foreach (var h in hs.ToArray())
                {
                    try { h(signal); }
                    catch (Exception e) { c.Log.Warning($"a feature failed on the signal {signal}: {e.GetType().Name}: {e.Message}"); }
                }
        }

        void Do(LvlListener l, string signal)
        {
            var go = nodes[l.Node];
            if (go == null) return;
            Note("do " + l.Do + " " + l.Node + " " + go.name);
            switch (l.Do)
            {
                case MotionFeature.DoPlay: Play(l.Node); return;
                case MotionFeature.DoReverse: Reverse(l.Node); return;
                case MotionFeature.DoToggle: Toggle(l.Node); return;
                case MotionFeature.DoStop: Stop(l.Node); return;
                case MotionFeature.DoShow: go.SetActive(true); return;
                case MotionFeature.DoHide: go.SetActive(false); return;
                case MotionFeature.DoToggleShown: go.SetActive(!go.activeSelf); return;
                case MotionFeature.DoPlaySound: SoundDo(l.Node, true); return;
                case MotionFeature.DoStopSound: SoundDo(l.Node, false); return;
                case MotionFeature.DoTeleport:
                    if (teleportOff != null) return;
                    try { MotionGame.Teleport(go.transform.position, go.transform.forward); }
                    catch (Exception e) { c.Log.Warning($"the player could not be moved to {go.name}: {e.GetType().Name}: {e.Message}"); }
                    return;
            }
            if (actions.TryGetValue(l.Do, out var act))
            {
                try { act(go, l.Node, signal); }
                catch (Exception e) { c.Log.Warning($"the action {l.Do} on {go.name} failed: {e.GetType().Name}: {e.Message}"); }
            }
            else if (unhandled.Add(l.Do))
                c.Log.Warning($"no level feature carries out the action {l.Do} in this level, so {go.name} does nothing on the signal {signal}.");
        }

        // ------------------------------------------------------------------------------------------ state

        sealed class Live
        {
            internal LvlTrigger T;
            internal int Index;
            internal GameObject Go;
            internal readonly List<Collider> Colliders = new List<Collider>();
            internal bool Fired, Inside, Touching;
            internal float Last = float.NegativeInfinity;
        }

        struct Pending
        {
            internal float At;
            internal Live Trigger;
        }
    }
}
