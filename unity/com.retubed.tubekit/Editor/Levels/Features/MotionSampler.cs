// The motion feature's reading of a clip made in Unity's Animation window (MotionFeature.Editor.cs uses it): which clip an
// object plays, what the clip animates, and its keys for the level file.
//
// The rule (MOTION research, "The sampling rule"): between AnimationMode.StartAnimationMode and StopAnimationMode, the
// clip is sampled with AnimationMode.SampleAnimationClip at 60 samples a second, at every key time of every curve, and just
// before every key whose left side is Constant. Each bound object's local pose and the supported values are read. Then
// every sample that a straight line between the kept samples on either side reproduces within 0.5 mm, 0.05 degrees, 0.1 %
// of a scale, and 0.5 % of a light value is dropped. This plays the clip exactly as Unity plays it (Euler or quaternion
// curves, weighted tangents, legacy or Animator), and Stop puts every object back as it was. A door keeps 2 to 10 keys.
using System;
using System.Collections.Generic;
using System.Linq;
using TubeKit.Backend;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace TubeKit.Unity.Editor
{
    internal static class MotionSampler
    {
        internal const float Rate = 60f;
        internal const float PosSlack = 0.0005f, RotSlack = 0.05f, ScaleSlack = 0.001f, LightSlack = 0.005f;
        /// <summary>how far before a Constant key the extra sample is taken, in seconds</summary>
        internal const float BeforeStep = 0.0001f;

        /// <summary>the clip an object plays and how it found it, or null with the reason</summary>
        internal sealed class Source
        {
            internal AnimationClip Clip;
            internal Animator Animator;
            internal Animation Legacy;
            /// <summary>the state's own speed (Animator), 1 for a legacy clip</summary>
            internal float StateSpeed = 1f;
            /// <summary>null, or a problem a maker should hear of, such as more than one state</summary>
            internal readonly List<string> Notes = new List<string>();
            internal string Missing, Refused;
            internal bool Loops;
        }

        /// <summary>the animation on the object: its Animator's default state on the first layer, else its legacy Animation's clip. Null when it has neither</summary>
        internal static Source Of(GameObject go)
        {
            var anim = go.GetComponent<Animator>();
            var legacy = go.GetComponent<Animation>();
            if (anim == null && legacy == null) return null;
            var s = new Source { Animator = anim, Legacy = legacy };
            if (anim != null)
            {
                var rac = anim.runtimeAnimatorController;
                var over = rac as AnimatorOverrideController;
                var ac = (over != null ? over.runtimeAnimatorController : rac) as AnimatorController;
                if (rac == null) { s.Missing = "has an Animator with no Controller"; return s; }
                if (ac == null || ac.layers.Length == 0 || ac.layers[0].stateMachine == null) { s.Missing = "has an Animator whose Controller has no layer"; return s; }
                var sm = ac.layers[0].stateMachine;
                var st = sm.defaultState;
                if (st == null) { s.Missing = "has an Animator whose Controller has no state"; return s; }
                if (st.motion is BlendTree) { s.Refused = "plays a Blend Tree, which a level cannot play. Make its default state play one clip"; return s; }
                var clip = st.motion as AnimationClip;
                if (over != null && clip != null && over[clip] != null) clip = over[clip];
                if (clip == null) { s.Missing = "has an Animator whose default state has no clip"; return s; }
                s.Clip = clip;
                s.StateSpeed = st.speed;
                int states = sm.states.Length + sm.stateMachines.Length;
                bool more = states > 1 || ac.layers.Length > 1 || ac.parameters.Length > 0 || sm.anyStateTransitions.Length > 0 || st.transitions.Length > 0;
                if (more) s.Notes.Add("states");
                if (anim.applyRootMotion) s.Notes.Add("rootMotion");
            }
            else
            {
                s.Clip = legacy.clip;
                if (s.Clip == null) { s.Missing = "has an Animation with no clip"; return s; }
            }
            if (s.Clip.humanMotion) { s.Refused = "plays a Humanoid clip, which a level cannot play. Use a Generic rig"; return s; }
            s.Loops = s.Clip.legacy ? s.Clip.wrapMode == WrapMode.Loop || s.Clip.wrapMode == WrapMode.PingPong : AnimationUtility.GetAnimationClipSettings(s.Clip).loopTime;
            return s;
        }

        /// <summary>the channel a binding feeds (MotionFeature's channel numbers), or -1 when a level cannot play it</summary>
        internal static int Channel(EditorCurveBinding b)
        {
            string p = b.propertyName ?? "";
            if (b.type == typeof(Transform))
            {
                if (p.StartsWith("m_LocalPosition", StringComparison.Ordinal)) return MotionFeature.Pos;
                if (p.StartsWith("m_LocalRotation", StringComparison.Ordinal) || p.StartsWith("localEulerAngles", StringComparison.Ordinal)) return MotionFeature.Rot;
                if (p.StartsWith("m_LocalScale", StringComparison.Ordinal)) return MotionFeature.Scale;
                return -1;
            }
            if (b.type == typeof(GameObject) && p == "m_IsActive") return MotionFeature.Active;
            if (b.type == typeof(Light))
            {
                if (p == "m_Enabled") return MotionFeature.LightOn;
                if (p == "m_Intensity") return MotionFeature.LightIntensity;
                if (p.StartsWith("m_Color", StringComparison.Ordinal)) return MotionFeature.LightColor;
            }
            return -1;
        }

        /// <summary>what a clip animates: by object path under the animated object, the channels it feeds, and the bindings a level cannot play</summary>
        internal sealed class Plan
        {
            internal readonly Dictionary<string, bool[]> Paths = new Dictionary<string, bool[]>(StringComparer.Ordinal);
            internal readonly List<EditorCurveBinding> Refused = new List<EditorCurveBinding>();
            internal readonly SortedSet<float> KeyTimes = new SortedSet<float>();
            internal readonly SortedSet<float> StepTimes = new SortedSet<float>();
        }

        static readonly Dictionary<int, KeyValuePair<int, Plan>> plans = new Dictionary<int, KeyValuePair<int, Plan>>();

        /// <summary>what the clip animates, read once per change of the clip</summary>
        internal static Plan PlanOf(AnimationClip clip)
        {
            int id = clip.GetInstanceID(), dirty = EditorUtility.GetDirtyCount(clip);
            if (plans.TryGetValue(id, out var have) && have.Key == dirty) return have.Value;
            var plan = new Plan();
            foreach (var b in AnimationUtility.GetCurveBindings(clip))
            {
                int ch = Channel(b);
                if (ch < 0) { plan.Refused.Add(b); continue; }
                if (!plan.Paths.TryGetValue(b.path, out var chans)) plan.Paths[b.path] = chans = new bool[MotionFeature.Channels.Length];
                chans[ch] = true;
                var curve = AnimationUtility.GetEditorCurve(clip, b);
                if (curve == null) continue;
                foreach (var k in curve.keys)
                {
                    plan.KeyTimes.Add(k.time);
                    if (float.IsInfinity(k.inTangent) && k.time > 0f) plan.StepTimes.Add(k.time);
                }
            }
            foreach (var b in AnimationUtility.GetObjectReferenceCurveBindings(clip)) plan.Refused.Add(b);
            plans[id] = new KeyValuePair<int, Plan>(dirty, plan);
            return plan;
        }

        /// <summary>the object a binding path names under the animated object, or null</summary>
        internal static Transform Find(Transform root, string path) => string.IsNullOrEmpty(path) ? root : root.Find(path);

        /// <summary>the times the clip is sampled at: 60 a second, every key, and just before every Constant key</summary>
        internal static float[] Times(float length, Plan plan)
        {
            var set = new SortedSet<float>();
            int n = Mathf.CeilToInt(length * Rate);
            for (int i = 0; i <= n; i++) set.Add(Mathf.Min(length, i / Rate));
            foreach (var t in plan.KeyTimes) if (t >= 0f && t <= length) set.Add(t);
            foreach (var t in plan.StepTimes) if (t - BeforeStep > 0f && t <= length) set.Add(t - BeforeStep);
            set.Add(length);
            // samples closer than a microsecond are one
            var list = new List<float>();
            foreach (var t in set) if (list.Count == 0 || t - list[list.Count - 1] > 1e-6f) list.Add(t);
            return list.ToArray();
        }

        /// <summary>one sampled object: the values of each channel it feeds, Width numbers per sample</summary>
        internal sealed class Sampled
        {
            internal Transform T;
            internal Light Light;
            internal bool[] Channels;
            internal readonly float[][] Values = new float[MotionFeature.Channels.Length][];
        }

        /// <summary>
        /// Plays the clip on the object at each time and reads every bound object. Each sample also calls perSample(i)
        /// while the pose stands (the export reads its colliders there). Puts the scene back when done. False when the
        /// Animation window is previewing or recording: then the scene's objects are its, and nothing is sampled
        /// </summary>
        internal static bool Sample(GameObject root, AnimationClip clip, float[] times, List<Sampled> objects, Action<int> perSample)
        {
            if (AnimationMode.InAnimationMode()) return false;
            foreach (var o in objects)
                for (int c = 0; c < o.Channels.Length; c++)
                    if (o.Channels[c]) o.Values[c] = new float[times.Length * MotionFeature.Widths[c]];
            var whole = Completed(clip, root);
            AnimationMode.StartAnimationMode();
            try
            {
                for (int i = 0; i < times.Length; i++)
                {
                    AnimationMode.BeginSampling();
                    AnimationMode.SampleAnimationClip(root, whole, times[i]);
                    AnimationMode.EndSampling();
                    foreach (var o in objects) Read(o, i);
                    perSample?.Invoke(i);
                }
            }
            finally
            {
                AnimationMode.StopAnimationMode();
                Physics.SyncTransforms();
                if (whole != clip) UnityEngine.Object.DestroyImmediate(whole);
            }
            foreach (var o in objects)
            {
                var r = o.Values[MotionFeature.Rot];
                if (r == null) continue;
                // the shortest way from each sample to the next, as the game turns between keys
                for (int i = 1; i < times.Length; i++)
                {
                    float dot = r[i * 4] * r[i * 4 - 4] + r[i * 4 + 1] * r[i * 4 - 3] + r[i * 4 + 2] * r[i * 4 - 2] + r[i * 4 + 3] * r[i * 4 - 1];
                    if (dot < 0f) for (int j = 0; j < 4; j++) r[i * 4 + j] = -r[i * 4 + j];
                }
            }
            return true;
        }

        /// <summary>the parts of a vector each property has, in order</summary>
        static readonly Dictionary<string, string[]> Parts = new Dictionary<string, string[]>(StringComparer.Ordinal)
        {
            { "m_LocalPosition", new[] { "x", "y", "z" } },
            { "m_LocalScale", new[] { "x", "y", "z" } },
            { "m_LocalRotation", new[] { "x", "y", "z", "w" } },
            { "localEulerAnglesRaw", new[] { "x", "y", "z" } },
            { "localEulerAngles", new[] { "x", "y", "z" } },
            { "localEulerAnglesBaked", new[] { "x", "y", "z" } },
            { "m_Color", new[] { "r", "g", "b", "a" } },
        };

        /// <summary>
        /// The clip with every vector it animates whole. Sampled, a vector with a curve for only some of its parts (a
        /// position with an x curve and no y or z) takes 0 for the others, where Unity's own Animator keeps the object's
        /// values. So each missing part gets a curve that holds the object's own value, in a copy of the clip, which the
        /// caller destroys. The clip itself when nothing is missing
        /// </summary>
        internal static AnimationClip Completed(AnimationClip clip, GameObject root)
        {
            AnimationClip copy = null;
            var have = new HashSet<string>(StringComparer.Ordinal);
            var all = AnimationUtility.GetCurveBindings(clip);
            foreach (var b in all) have.Add(b.path + "|" + b.type.FullName + "|" + b.propertyName);
            var done = new HashSet<string>(StringComparer.Ordinal);
            foreach (var b in all)
            {
                int dot = b.propertyName.LastIndexOf('.');
                if (dot < 0) continue;
                string prop = b.propertyName.Substring(0, dot);
                if (!Parts.TryGetValue(prop, out var parts) || !done.Add(b.path + "|" + b.type.FullName + "|" + prop)) continue;
                var t = Find(root.transform, b.path);
                if (t == null) continue;
                for (int k = 0; k < parts.Length; k++)
                {
                    string name = prop + "." + parts[k];
                    if (have.Contains(b.path + "|" + b.type.FullName + "|" + name)) continue;
                    float value = Own(t, b.type, prop, k);
                    if (copy == null) copy = UnityEngine.Object.Instantiate(clip);
                    var c = new EditorCurveBinding { path = b.path, type = b.type, propertyName = name };
                    AnimationUtility.SetEditorCurve(copy, c, AnimationCurve.Constant(0f, Mathf.Max(clip.length, 1e-3f), value));
                }
            }
            return copy != null ? copy : clip;
        }

        /// <summary>the object's own value of one part of a vector property, as the scene has it</summary>
        static float Own(Transform t, Type type, string prop, int k)
        {
            switch (prop)
            {
                case "m_LocalPosition": return t.localPosition[k];
                case "m_LocalScale": return t.localScale[k];
                case "m_LocalRotation": return t.localRotation[k];
                case "m_Color":
                    var light = t.GetComponent<Light>();
                    return light != null ? light.color[k] : 1f;
                default: return t.localEulerAngles[k];
            }
        }

        static void Read(Sampled o, int i)
        {
            var t = o.T;
            if (o.Channels[MotionFeature.Pos]) Put(o.Values[MotionFeature.Pos], i, t.localPosition);
            if (o.Channels[MotionFeature.Rot])
            {
                var q = t.localRotation;
                float m = Mathf.Sqrt(q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w);
                if (m < 1e-6f) q = Quaternion.identity; else q = new Quaternion(q.x / m, q.y / m, q.z / m, q.w / m);
                var r = o.Values[MotionFeature.Rot];
                r[i * 4] = q.x; r[i * 4 + 1] = q.y; r[i * 4 + 2] = q.z; r[i * 4 + 3] = q.w;
            }
            if (o.Channels[MotionFeature.Scale]) Put(o.Values[MotionFeature.Scale], i, t.localScale);
            if (o.Channels[MotionFeature.Active]) o.Values[MotionFeature.Active][i] = t.gameObject.activeSelf ? 1f : 0f;
            if (o.Light != null)
            {
                if (o.Channels[MotionFeature.LightOn]) o.Values[MotionFeature.LightOn][i] = o.Light.enabled ? 1f : 0f;
                if (o.Channels[MotionFeature.LightIntensity]) o.Values[MotionFeature.LightIntensity][i] = Mathf.Max(0f, o.Light.intensity);
                if (o.Channels[MotionFeature.LightColor])
                {
                    var c = o.Light.color;
                    Put(o.Values[MotionFeature.LightColor], i, new Vector3(Mathf.Max(0f, c.r), Mathf.Max(0f, c.g), Mathf.Max(0f, c.b)));
                }
            }
        }

        static void Put(float[] a, int i, Vector3 v)
        {
            a[i * 3] = v.x; a[i * 3 + 1] = v.y; a[i * 3 + 2] = v.z;
        }

        // ------------------------------------------------------------------------------------------ fewer keys

        /// <summary>
        /// the samples of one channel to keep: the first, the last, and every one a straight line between its kept
        /// neighbors does not reproduce within the channel's slack. An on and off channel keeps the first sample and each
        /// change. Null when the channel never changes
        /// </summary>
        internal static List<int> Keep(int channel, float[] times, float[] v)
        {
            int n = times.Length, w = MotionFeature.Widths[channel];
            bool changes = false;
            for (int i = 1; i < n && !changes; i++)
                if (!Same(channel, v, 0, v, i * w, w)) changes = true;
            if (!changes) return null;
            var keep = new List<int> { 0 };
            if (channel == MotionFeature.Active || channel == MotionFeature.LightOn)
            {
                for (int i = 1; i < n; i++) if (v[i] != v[i - 1]) keep.Add(i);
                return keep;
            }
            int a = 0;
            while (a < n - 1)
            {
                // the farthest b that still reproduces everything between a and b: doubling steps, then halving
                int b = a + 1, step = 1;
                while (b + step < n && Fits(channel, times, v, a, b + step)) { b += step; step *= 2; }
                for (step /= 2; step >= 1; step /= 2)
                    if (b + step < n && Fits(channel, times, v, a, b + step)) b += step;
                keep.Add(b);
                a = b;
            }
            return keep;
        }

        /// <summary>true when the line from sample a to sample b reproduces every sample between them</summary>
        static bool Fits(int channel, float[] times, float[] v, int a, int b)
        {
            int w = MotionFeature.Widths[channel];
            float ta = times[a], tb = times[b];
            for (int i = a + 1; i < b; i++)
            {
                float f = (times[i] - ta) / (tb - ta);
                if (!Close(channel, Between(channel, v, a, b, f, w), v, i * w)) return false;
            }
            return true;
        }

        static float[] Between(int channel, float[] v, int a, int b, float f, int w)
        {
            var r = new float[w];
            if (channel == MotionFeature.Rot)
            {
                var q = Quaternion.Slerp(new Quaternion(v[a * 4], v[a * 4 + 1], v[a * 4 + 2], v[a * 4 + 3]), new Quaternion(v[b * 4], v[b * 4 + 1], v[b * 4 + 2], v[b * 4 + 3]), f);
                r[0] = q.x; r[1] = q.y; r[2] = q.z; r[3] = q.w;
                return r;
            }
            for (int j = 0; j < w; j++) r[j] = v[a * w + j] + (v[b * w + j] - v[a * w + j]) * f;
            return r;
        }

        static bool Close(int channel, float[] got, float[] v, int at)
        {
            switch (channel)
            {
                case MotionFeature.Pos:
                    return new Vector3(got[0] - v[at], got[1] - v[at + 1], got[2] - v[at + 2]).magnitude <= PosSlack;
                case MotionFeature.Rot:
                    return Quaternion.Angle(new Quaternion(got[0], got[1], got[2], got[3]), new Quaternion(v[at], v[at + 1], v[at + 2], v[at + 3])) <= RotSlack;
                case MotionFeature.Scale:
                    for (int j = 0; j < 3; j++) if (Mathf.Abs(got[j] - v[at + j]) > ScaleSlack * Mathf.Max(Mathf.Abs(v[at + j]), 0.01f)) return false;
                    return true;
                case MotionFeature.LightIntensity:
                    return Mathf.Abs(got[0] - v[at]) <= LightSlack * Mathf.Max(Mathf.Abs(v[at]), 0.2f);
                case MotionFeature.LightColor:
                    for (int j = 0; j < 3; j++) if (Mathf.Abs(got[j] - v[at + j]) > LightSlack * Mathf.Max(Mathf.Abs(v[at + j]), 1f)) return false;
                    return true;
                default:
                    return got[0] == v[at];
            }
        }

        /// <summary>true when two values of a channel are the same within its slack</summary>
        internal static bool Same(int channel, float[] a, int at, float[] b, int bt, int w)
        {
            var got = new float[w];
            Array.Copy(a, at, got, 0, w);
            return Close(channel, got, b, bt);
        }
    }
}
