// TubeKit for Unity's part of the level feature "motion"'s signals (the reading part is Editor\Shared\MotionSignals.cs):
// TubeKit Trigger and TubeKit On Signal become the level's triggers and listeners, a trigger's zone is the Box, Sphere,
// or Capsule Collider with Is Trigger beside it, and the checks say what a trigger or a listener lacks, and which
// signals are sent with nothing listening, or listened for with nothing sending.
//
// Another level feature's action words (LevelFeature.SignalWords) join the On Signal menu by themselves: its
// SignalWordLabel names them, its CanDo says which objects can take them, and its SignalsSent and SignalsHeard join the
// check of names.
using System;
using System.Collections.Generic;
using System.Linq;
using TubeKit.Unity;
using TubeKit.Unity.Editor;
using UnityEditor;
using UnityEngine;

namespace TubeKit.Backend
{
    internal sealed partial class MotionFeature
    {
        /// <summary>a zone lower than this lets the player walk past it with head and feet outside</summary>
        internal const float LowZone = 1.8f;

        internal static string WhenWord(TriggerWhen w)
        {
            switch (w)
            {
                case TriggerWhen.ThePlayerLeaves: return WhenLeave;
                case TriggerWhen.AHandTouchesIt: return WhenTouch;
                case TriggerWhen.ItIsShot: return WhenShot;
                case TriggerWhen.TheLevelLoads: return WhenLoad;
                case TriggerWhen.ASignalArrives: return WhenSignal;
                case TriggerWhen.ItsMotionReachesTheEnd: return WhenEnd;
                case TriggerWhen.ItsMotionReachesTheStart: return WhenStart;
                default: return WhenEnter;
            }
        }

        static readonly Dictionary<string, string> OwnLabels = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { DoPlay, "Play" }, { DoReverse, "Play Backward" }, { DoToggle, "Toggle Direction" }, { DoStop, "Stop" },
            { DoShow, "Show" }, { DoHide, "Hide" }, { DoToggleShown, "Toggle Shown" }, { DoTeleport, "Move The Player Here" },
            { DoPlaySound, "Play Sound" }, { DoStopSound, "Stop Sound" },
        };

        internal override string SignalWordLabel(string word) => OwnLabels.TryGetValue(word, out var l) ? l : null;

        internal override bool CanDo(string word, GameObject go)
        {
            if (Array.IndexOf(MotionWords, word) >= 0) return MotionSampler.Of(go) != null;
            if (Array.IndexOf(SoundWords, word) >= 0) return go.GetComponent<AudioSource>() != null;
            return Array.IndexOf(OwnWords, word) >= 0;
        }

        /// <summary>the label of any feature's action word, for menus and messages</summary>
        internal static string Label(string word)
        {
            foreach (var f in LevelFeatureList.All)
            {
                var w = f.SignalWords;
                if (w == null || Array.IndexOf(w, word) < 0) continue;
                try { var l = f.SignalWordLabel(word); if (l != null) return l; } catch (Exception) { }
            }
            return word;
        }

        /// <summary>the action words the object can carry out, in the features' order, with their labels</summary>
        internal static List<KeyValuePair<string, string>> ActionsOf(GameObject go)
        {
            var list = new List<KeyValuePair<string, string>>();
            foreach (var f in LevelFeatureList.All)
            {
                var w = f.SignalWords;
                if (w == null) continue;
                foreach (var word in w)
                {
                    bool can = false;
                    try { can = f.CanDo(word, go); } catch (Exception e) { Debug.LogException(e); }
                    if (can) list.Add(new KeyValuePair<string, string>(word, Label(word)));
                }
            }
            return list;
        }

        /// <summary>true when a TubeKit On Signal on the inactive object can switch it on: it is exported hidden</summary>
        static bool ShownBySignal(GameObject go)
        {
            foreach (var s in go.GetComponents<TubeKitOnSignal>())
                if (s != null && (s.action == DoShow || s.action == DoToggleShown)) return true;
            return false;
        }

        /// <summary>the trigger collider that is a TubeKit Trigger's zone, or null</summary>
        internal static Collider ZoneOf(GameObject go)
        {
            foreach (var c in go.GetComponents<Collider>())
                if (c != null && c.isTrigger && c.enabled) return c;
            return null;
        }

        /// <summary>every signal name used in the scene, for the inspectors' menus, sorted</summary>
        internal static List<string> NamesIn(UnityEngine.SceneManagement.Scene scene)
        {
            var set = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
            if (!scene.IsValid()) return set.ToList();
            foreach (var r in scene.GetRootGameObjects())
            {
                foreach (var t in r.GetComponentsInChildren<TubeKitTrigger>(true))
                {
                    if (IsSignalName(t.send)) set.Add(t.send);
                    if (IsSignalName(t.signalIn)) set.Add(t.signalIn);
                }
                foreach (var s in r.GetComponentsInChildren<TubeKitOnSignal>(true))
                    if (IsSignalName(s.signal)) set.Add(s.signal);
            }
            return set.ToList();
        }

        // ------------------------------------------------------------------------------------------ the export

        void Signals(LevelExport e, MotionPart part)
        {
            // by the name as the game compares names, without case: the name as first written, and who uses it
            var sent = new Dictionary<string, KeyValuePair<string, UnityEngine.Object>>(StringComparer.Ordinal);
            var heard = new Dictionary<string, KeyValuePair<string, UnityEngine.Object>>(StringComparer.Ordinal);
            var trigs = e.Find<TubeKitTrigger>();
            var ons = e.Find<TubeKitOnSignal>();
            if (trigs.Count > MostTriggers) { e.Error("The level has " + trigs.Count + " TubeKit Triggers. A level has at most " + MostTriggers + ".", trigs[MostTriggers]); return; }
            if (ons.Count > MostListeners) { e.Error("The level has " + ons.Count + " TubeKit On Signals. A level has at most " + MostListeners + ".", ons[MostListeners]); return; }
            foreach (var t in trigs)
            {
                var lt = Trigger(e, t);
                if (lt == null) continue;
                part.Triggers.Add(lt);
                Remember(sent, lt.Send, t);
                if (lt.In != null) Remember(heard, lt.In, t);
            }
            var known = KnownWords();
            for (int i = 0; i < ons.Count; i++)
            {
                var s = ons[i];
                var l = Listener(e, s, known);
                if (l == null) continue;
                l.Index = part.Listeners.Count;
                part.Listeners.Add(l);
                Remember(heard, l.Signal, s);
            }
            // what a feature sends by itself counts as sent, but nobody is told that nothing listens for it
            var anyway = new HashSet<string>(StringComparer.Ordinal);
            foreach (var f in LevelFeatureList.All)
            {
                IEnumerable<string> a = null, b = null, c = null;
                try { a = f.SignalsSent(e); b = f.SignalsHeard(e); c = f.SignalsSentAnyway(e); } catch (Exception x) { Debug.LogException(x); }
                if (a != null) foreach (var n in a) Remember(sent, n, e.Level);
                if (b != null) foreach (var n in b) Remember(heard, n, e.Level);
                if (c != null) foreach (var n in c) { Remember(sent, n, e.Level); if (IsSignalName(n)) anyway.Add(Key(n)); }
            }
            foreach (var kv in sent)
                if (!heard.ContainsKey(kv.Key) && !anyway.Contains(kv.Key))
                    e.Warning(Who(kv.Value.Value) + " sends the signal \"" + kv.Value.Key + "\", which nothing listens for. Add a TubeKit On Signal for it, or check the name.", kv.Value.Value);
            foreach (var kv in heard)
                if (!sent.ContainsKey(kv.Key))
                    e.Warning(Who(kv.Value.Value) + " waits for the signal \"" + kv.Value.Key + "\", which nothing sends. Add a TubeKit Trigger that sends it, or check the name.", kv.Value.Value);
            WaitingForAnAction(e, ons);
        }

        /// <summary>
        /// another feature's objects that wait for an action word on them (LevelFeature.WaitForAction): one with no
        /// TubeKit On Signal set to that word never starts, a warning with a fix that adds the On Signal
        /// </summary>
        static void WaitingForAnAction(LevelExport e, List<TubeKitOnSignal> ons)
        {
            foreach (var f in LevelFeatureList.All)
            {
                IEnumerable<KeyValuePair<GameObject, string>> waits = null;
                try { waits = f.WaitForAction(e); } catch (Exception x) { Debug.LogException(x); }
                if (waits == null) continue;
                foreach (var w in waits)
                {
                    var go = w.Key;
                    string word = w.Value;
                    if (go == null || string.IsNullOrEmpty(word)) continue;
                    if (ons.Any(s => s != null && s.gameObject == go && (s.action ?? "").Trim() == word)) continue;
                    string label = Label(word);
                    var i = e.Warning(go.name + " waits for a signal, but no TubeKit On Signal on it is set to " + label + ", so it never starts. Add a TubeKit On Signal set to " + label + ", and name its signal.", go);
                    i.FixLabel = "Add a TubeKit On Signal";
                    i.Fix = () =>
                    {
                        var s = Undo.AddComponent<TubeKitOnSignal>(go);
                        s.action = word;
                        Selection.activeGameObject = go;
                    };
                }
            }
        }

        static string Who(UnityEngine.Object o) => o is Component c ? c.gameObject.name : o != null ? o.name : "The level";

        static void Remember(Dictionary<string, KeyValuePair<string, UnityEngine.Object>> map, string name, UnityEngine.Object by)
        {
            if (!IsSignalName(name)) return;
            string k = Key(name);
            if (!map.ContainsKey(k)) map[k] = new KeyValuePair<string, UnityEngine.Object>(name, by);
        }

        LvlTrigger Trigger(LevelExport e, TubeKitTrigger t)
        {
            var go = t.gameObject;
            int node = e.NodeIndex(go);
            if (node < 0) return null;
            var lt = new LvlTrigger { Node = node, When = WhenWord(t.when), Once = t.onlyOnce };
            string send = (t.send ?? "").Trim();
            if (!IsSignalName(send))
            {
                var i = e.Error("The TubeKit Trigger on " + go.name + " " + (send.Length == 0 ? "sends no signal. Name the signal it sends." : "sends \"" + send + "\", which is not a signal's name: 1 to 40 letters, digits, spaces, hyphens, or underscores."), t);
                if (send.Length > 0) { i.FixLabel = "Fix the name"; i.Fix = () => ExportFix.Change("Fix the signal's name", t, () => t.send = CleanName(t.send)); }
                return null;
            }
            lt.Send = send;
            if (lt.When == WhenSignal)
            {
                string inName = (t.signalIn ?? "").Trim();
                if (!IsSignalName(inName))
                {
                    e.Error("The TubeKit Trigger on " + go.name + " waits for a signal but names none, or not a signal's name. Name the signal it waits for.", t);
                    return null;
                }
                lt.In = inName;
            }
            if (t.delay < 0f || t.delay > LongestDelay) e.Error("The TubeKit Trigger on " + go.name + " has a delay of " + ExportText.Num(t.delay) + " s. Set 0 to 3600.", t);
            lt.Delay = Mathf.Clamp(t.delay, 0f, LongestDelay);
            if (lt.When == WhenLoad || lt.When == WhenSignal)
            {
                if (t.repeatEvery > 0f && (t.repeatEvery < ShortestRepeat || t.repeatEvery > LongestDelay))
                    e.Error("The TubeKit Trigger on " + go.name + " repeats every " + ExportText.Num(t.repeatEvery) + " s. Set 0 for never, or 0.1 to 3600.", t);
                lt.Repeat = t.repeatEvery >= ShortestRepeat ? Mathf.Min(t.repeatEvery, LongestDelay) : 0f;
            }
            switch (lt.When)
            {
                case WhenEnter:
                case WhenLeave:
                    lt.Zone = Zone(e, t);
                    if (lt.Zone == null) return null;
                    break;
                case WhenTouch:
                case WhenShot:
                    if (!go.GetComponentsInChildren<Collider>(true).Any(c => c != null && !c.isTrigger && c.enabled))
                    {
                        e.Error("The TubeKit Trigger on " + go.name + " waits for it to be " + (lt.When == WhenTouch ? "touched" : "shot") + ", but it has no solid collider. Add a Box Collider without Is Trigger.", t);
                        return null;
                    }
                    break;
                case WhenEnd:
                case WhenStart:
                    if (MotionSampler.Of(go) == null)
                    {
                        e.Error("The TubeKit Trigger on " + go.name + " waits for its motion, but it has no animation. Animate it in the Animation window, or choose another When.", t);
                        return null;
                    }
                    break;
            }
            return lt;
        }

        static LvlZone Zone(LevelExport e, TubeKitTrigger t)
        {
            var go = t.gameObject;
            var col = ZoneOf(go);
            if (col == null)
            {
                var i = e.Error("The TubeKit Trigger on " + go.name + " needs its zone: a Box, Sphere, or Capsule Collider with Is Trigger on the same object.", t);
                i.FixLabel = "Add a zone";
                i.Fix = () =>
                {
                    var b = Undo.AddComponent<BoxCollider>(go);
                    b.isTrigger = true;
                    b.center = new Vector3(0f, 1f, 0f);
                    b.size = new Vector3(2f, 2f, 2f);
                    ExportCache.Bump();
                };
                return null;
            }
            var s = go.transform.lossyScale;
            var z = new LvlZone();
            float tall;
            switch (col)
            {
                case BoxCollider b:
                    z.Shape = "box";
                    z.Center = new[] { b.center.x, b.center.y, b.center.z };
                    z.Size = new[] { Mathf.Abs(b.size.x), Mathf.Abs(b.size.y), Mathf.Abs(b.size.z) };
                    if (!(z.Size[0] > 0f && z.Size[1] > 0f && z.Size[2] > 0f)) { e.Error("The zone of " + go.name + " has a size of 0 on an axis. Give it a size above 0.", col); return null; }
                    tall = z.Size[1] * Mathf.Abs(s.y);
                    break;
                case SphereCollider sp:
                    z.Shape = "sphere";
                    z.Center = new[] { sp.center.x, sp.center.y, sp.center.z };
                    z.Radius = Mathf.Abs(sp.radius);
                    if (!(z.Radius > 0f)) { e.Error("The zone of " + go.name + " has a radius of 0. Set its radius above 0.", col); return null; }
                    tall = 2f * z.Radius * Mathf.Abs(s.y);
                    break;
                case CapsuleCollider cp:
                    z.Shape = "capsule";
                    z.Center = new[] { cp.center.x, cp.center.y, cp.center.z };
                    z.Radius = Mathf.Abs(cp.radius);
                    z.Height = Mathf.Abs(cp.height);
                    z.Axis = Mathf.Clamp(cp.direction, 0, 2);
                    if (!(z.Radius > 0f)) { e.Error("The zone of " + go.name + " has a radius of 0. Set its radius above 0.", col); return null; }
                    tall = (z.Axis == 1 ? Mathf.Max(z.Height, 2f * z.Radius) : 2f * z.Radius) * Mathf.Abs(s.y);
                    break;
                default:
                    e.Error("The zone of " + go.name + " is a Mesh Collider. A zone is a Box, Sphere, or Capsule Collider with Is Trigger.", col);
                    return null;
            }
            if (tall < LowZone)
                e.Note("The zone of " + go.name + " is " + ExportText.Num(tall) + " m tall. The player is in it when their head or feet are, so a low zone can be stepped over. Make it 1.8 m tall or more.", col);
            return z;
        }

        LvlListener Listener(LevelExport e, TubeKitOnSignal s, List<string> known)
        {
            var go = s.gameObject;
            int node = e.NodeIndex(go);
            if (node < 0) return null;
            string name = (s.signal ?? "").Trim();
            if (!IsSignalName(name))
            {
                var i = e.Error("The TubeKit On Signal on " + go.name + " " + (name.Length == 0 ? "names no signal. Name the signal it waits for." : "waits for \"" + name + "\", which is not a signal's name: 1 to 40 letters, digits, spaces, hyphens, or underscores."), s);
                if (name.Length > 0) { i.FixLabel = "Fix the name"; i.Fix = () => ExportFix.Change("Fix the signal's name", s, () => s.signal = CleanName(s.signal)); }
                return null;
            }
            string word = (s.action ?? "").Trim();
            if (word.Length == 0 || !known.Contains(word))
            {
                e.Error("The TubeKit On Signal on " + go.name + " " + (word.Length == 0 ? "has no action. Choose what it does." : "does " + word + ", which this TubeKit does not know. Choose another action."), s);
                return null;
            }
            if (!ActionsOf(go).Any(a => a.Key == word))
            {
                e.Error("The TubeKit On Signal on " + go.name + " is set to " + Label(word) + (Array.IndexOf(MotionWords, word) >= 0
                    ? ", but it has no animation to play. Animate it in the Animation window, or choose another action."
                    : Array.IndexOf(SoundWords, word) >= 0 ? ", but it has no Audio Source. Add one with a .wav or .ogg clip, or choose another action."
                    : ", which this object cannot do. Choose another action."), s);
                return null;
            }
            return new LvlListener { Node = node, Signal = name, Do = word };
        }

        /// <summary>a name made a signal's name: only the allowed characters, at most 40, no space at either end</summary>
        internal static string CleanName(string s)
        {
            var sb = new System.Text.StringBuilder();
            foreach (char ch in s ?? "")
                if (char.IsLetterOrDigit(ch) && ch < 128 || ch == ' ' || ch == '-' || ch == '_') sb.Append(ch);
            string r = sb.ToString().Trim();
            if (r.Length > 40) r = r.Substring(0, 40).Trim();
            return r.Length > 0 ? r : "signal";
        }

        // ------------------------------------------------------------------------------------------ levels.json

        static void WriteSignals(JsonOut.Obj o, MotionPart part)
        {
            if (part.Triggers.Count > 0)
            {
                var list = new JsonOut.Arr();
                foreach (var t in part.Triggers)
                {
                    var to = new JsonOut.Obj();
                    to.Add("node", JsonOut.Int(t.Node));
                    to.Add("when", JsonOut.Text(t.When));
                    if (t.In != null) to.Add("in", JsonOut.Text(t.In));
                    to.Add("send", JsonOut.Text(t.Send));
                    if (t.Delay > 0f) to.Add("delay", JsonOut.Num(t.Delay));
                    if (t.Repeat > 0f) to.Add("repeat", JsonOut.Num(t.Repeat));
                    if (t.Once) to.Add("once", JsonOut.Bool(true));
                    if (t.Zone != null)
                    {
                        var z = new JsonOut.Obj();
                        z.Add("shape", JsonOut.Text(t.Zone.Shape));
                        if (t.Zone.Center[0] != 0f || t.Zone.Center[1] != 0f || t.Zone.Center[2] != 0f) z.Add("center", Nums(t.Zone.Center));
                        if (t.Zone.Shape == "box") z.Add("size", Nums(t.Zone.Size));
                        else z.Add("radius", JsonOut.Num(t.Zone.Radius));
                        if (t.Zone.Shape == "capsule")
                        {
                            z.Add("height", JsonOut.Num(t.Zone.Height));
                            if (t.Zone.Axis != 1) z.Add("axis", JsonOut.Int(t.Zone.Axis));
                        }
                        to.Add("zone", z);
                    }
                    list.Add(to);
                }
                o.Add("triggers", list);
            }
            if (part.Listeners.Count > 0)
            {
                var list = new JsonOut.Arr();
                foreach (var l in part.Listeners)
                {
                    var lo = new JsonOut.Obj();
                    lo.Add("node", JsonOut.Int(l.Node));
                    lo.Add("signal", JsonOut.Text(l.Signal));
                    lo.Add("do", JsonOut.Text(l.Do));
                    list.Add(lo);
                }
                o.Add("listeners", list);
            }
        }

        static JsonOut.Node Nums(float[] a)
        {
            var arr = new JsonOut.Arr();
            foreach (var f in a) arr.Add(JsonOut.Num(f));
            return arr;
        }
    }
}
