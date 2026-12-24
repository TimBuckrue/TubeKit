// TubeKit for Unity's part of the level feature "motion" (the reading part is Editor\Shared\MotionFeature.cs): every
// object with an Animator or a legacy Animation in the level is a moving part. Its clip, made in Unity's Animation window,
// is sampled into keys (MotionSampler), with a TubeKit Motion beside it for how it plays. An inactive object whose clip
// switches it on is exported hidden. The checks: what a level cannot play, lifts and platforms the player stands on,
// parts that move what must stand still, and the limits of the level file.
//
// For the other features (lighting, for one): MotionFeature.Moves(go) says whether a clip moves, turns, or scales an object
// or one above it, and MotionFeature.AnimatesLight(light) whether a clip changes a light.
using System;
using System.Collections.Generic;
using TubeKit.Unity;
using TubeKit.Unity.Editor;
using UnityEditor;
using UnityEngine;

namespace TubeKit.Backend
{
    internal sealed partial class MotionFeature
    {
        /// <summary>the fastest a part the player stands on may rise or sink, in meters a second</summary>
        internal const float FastestLift = 1f;
        /// <summary>above this, in meters a second, items a moving part hits can fly</summary>
        internal const float FastPart = 10f;
        /// <summary>how far a part the player stands on may move sideways, in meters, and turn, in degrees, before the check warns</summary>
        internal const float SideSlack = 0.05f, TurnSlack = 2f;
        /// <summary>a change of speed above this, in meters a second each second, makes items on a lift hop</summary>
        internal const float Jolt = 6f;

        internal override string Since => "1.2.0";

        // ------------------------------------------------------------------------------------------ what is a node

        internal override bool IsContent(GameObject go) =>
            go.GetComponent<Animator>() != null || go.GetComponent<Animation>() != null || go.GetComponent<TubeKitMotion>() != null || BoundBy(go, false) != null
            || go.GetComponent<TubeKitTrigger>() != null || go.GetComponent<TubeKitOnSignal>() != null || go.GetComponent<AudioSource>() != null;

        internal override bool ExportsHidden(GameObject go) => BoundBy(go, true) != null || ShownBySignal(go);

        internal override bool Handles(Component c) =>
            c is Animator || c is Animation || c is TubeKitMotion || c is TubeKitTrigger || c is TubeKitOnSignal || c is AudioSource || (c is Rigidbody && Moves(c.gameObject))
            || (c is Collider col && col.isTrigger && col.GetComponent<TubeKitTrigger>() != null);

        internal override void ExportNode(LevelExport e, GameObject go, LvlNode n, int index)
        {
            n.Parts.Set(new MotionNodePart { Hidden = !go.activeSelf });
        }

        /// <summary>
        /// the animated object above (or at) go whose clip animates go, or null. active: only a clip that switches go on
        /// and off (its GameObject's active box)
        /// </summary>
        static GameObject BoundBy(GameObject go, bool active)
        {
            if (go == null) return null;
            string path = "";
            for (var t = go.transform; t != null; t = t.parent)
            {
                var src = MotionSampler.Of(t.gameObject);
                if (src != null && src.Clip != null && src.Refused == null)
                {
                    var plan = MotionSampler.PlanOf(src.Clip);
                    if (plan.Paths.TryGetValue(path, out var chans) && (!active || chans[Active])) return t.gameObject;
                }
                path = path.Length == 0 ? t.name : t.name + "/" + path;
            }
            return null;
        }

        /// <summary>true when a clip of the level moves, turns, or scales the object or one above it: such an object cannot be baked into lightmaps</summary>
        internal static bool Moves(GameObject go)
        {
            for (var t = go != null ? go.transform : null; t != null; t = t.parent)
            {
                var by = BoundBy(t.gameObject, false);
                if (by == null) continue;
                var plan = MotionSampler.PlanOf(MotionSampler.Of(by).Clip);
                if (plan.Paths.TryGetValue(PathUnder(by.transform, t), out var chans) && (chans[Pos] || chans[Rot] || chans[Scale])) return true;
            }
            return false;
        }

        /// <summary>true when a clip of the level changes the light: its on state, intensity, or color. Such a light cannot be baked</summary>
        internal static bool AnimatesLight(Light light)
        {
            if (light == null) return false;
            var by = BoundBy(light.gameObject, false);
            if (by == null) return false;
            var plan = MotionSampler.PlanOf(MotionSampler.Of(by).Clip);
            return plan.Paths.TryGetValue(PathUnder(by.transform, light.transform), out var chans) && (chans[LightOn] || chans[LightIntensity] || chans[LightColor]);
        }

        static string PathUnder(Transform root, Transform t)
        {
            var parts = new List<string>();
            for (; t != null && t != root; t = t.parent) parts.Add(t.name);
            parts.Reverse();
            return string.Join("/", parts.ToArray());
        }

        // ------------------------------------------------------------------------------------------ the export

        internal override void Export(LevelExport e)
        {
            var part = new MotionPart();
            e.Lvl.Parts.Set(part);
            var movedBy = new Dictionary<GameObject, string>();
            var moving = new List<GameObject>();
            foreach (var motion in e.Find<TubeKitMotion>())
                if (MotionSampler.Of(motion.gameObject) == null)
                    e.Warning(motion.name + " has a TubeKit Motion but no animation to play. Animate it in the Animation window (Window > Animation > Animation), which adds an Animator with its clip.", motion);
            var roots = new List<GameObject>();
            foreach (var go in e.NodeObjects)
                if (go != null && (go.GetComponent<Animator>() != null || go.GetComponent<Animation>() != null)) roots.Add(go);
            if (roots.Count > MostMotions)
            {
                e.Error("The level has " + roots.Count + " animated objects. A level plays at most " + MostMotions + ". Animate fewer objects, or move parts together under one animated object.", roots[MostMotions]);
                return;
            }
            bool previewing = AnimationMode.InAnimationMode();
            if (previewing && e.Building)
                e.Error("The Animation window is previewing or recording, so the level's clips cannot be read. Turn off its preview (the red record button and Preview) and build again.", e.Level);
            foreach (var go in roots)
            {
                var m = Motion(e, go, movedBy, moving, previewing);
                if (m != null) part.Motions.Add(m);
            }
            foreach (var m in part.Motions)
                foreach (var t in m.Tracks)
                    foreach (var k in t.Keys) if (k != null) part.Keys += k.Count;
            if (part.Keys > MostKeys)
                e.Error("The level's clips have " + part.Keys.ToString("N0", System.Globalization.CultureInfo.InvariantCulture) + " keys after TubeKit's reduction. A level has at most 200,000. Make the clips shorter or simpler.", e.Level);
            Stills(e, moving);
            Sounds(e, part);
            Signals(e, part);
        }

        LvlMotion Motion(LevelExport e, GameObject go, Dictionary<GameObject, string> movedBy, List<GameObject> moving, bool previewing)
        {
            var src = MotionSampler.Of(go);
            if (src.Refused != null) { e.Error(go.name + " " + src.Refused + ".", go); return null; }
            if (src.Missing != null)
            {
                e.Warning(go.name + " " + src.Missing + ", so it does not move. Make its clip in the Animation window, or remove the " + (src.Animator != null ? "Animator" : "Animation") + ".", go);
                return null;
            }
            var clip = src.Clip;
            var tk = go.GetComponent<TubeKitMotion>();
            if (src.Notes.Contains("states"))
                e.Warning(go.name + "'s Animator has more than its default state, a transition, a layer, or parameters. TubeKit plays the default state's clip only, " + clip.name + ".", src.Animator);
            if (src.Notes.Contains("rootMotion"))
            {
                var anim = src.Animator;
                var i = e.Warning(go.name + "'s Animator applies root motion. The game plays its clip as it is, without root motion.", anim);
                i.FixLabel = "Turn off Apply Root Motion";
                i.Fix = () => ExportFix.Change("Turn off Apply Root Motion", anim, () => anim.applyRootMotion = false);
            }
            if (clip.events != null && clip.events.Length > 0)
                e.Note("The clip " + clip.name + " has Animation Events. A level runs no code, so they are left out. Use a TubeKit Trigger set to Its Motion Reaches The End.", go);
            if (clip.length > LongestLength)
            {
                e.Error("The clip " + clip.name + " of " + go.name + " is " + ExportText.Num(clip.length) + " s long. A level's clip is at most 600 s.", go);
                return null;
            }
            var plan = MotionSampler.PlanOf(clip);
            foreach (var b in plan.Refused)
            {
                string what = b.type != null ? ObjectNames.NicifyVariableName(b.type.Name) + " " + b.propertyName : b.propertyName;
                string where = string.IsNullOrEmpty(b.path) ? go.name : go.name + "/" + b.path;
                e.Warning("The clip " + clip.name + " animates " + what + " of " + where + ", which a level cannot play, so it is left out. A level plays position, rotation, scale, the active box, and a light's on state, intensity, and color.", go);
            }
            var m = new LvlMotion
            {
                Node = e.NodeIndex(go),
                Length = Mathf.Max(clip.length, ShortestLength),
                Starts = tk != null && tk.starts == MotionStarts.WaitsForASignal ? StartsSignal : StartsLoad,
            };
            var plays = tk != null ? tk.plays : MotionPlays.AsTheClipSays;
            m.Plays = plays == MotionPlays.Once ? PlaysOnce : plays == MotionPlays.ThereAndBack ? PlaysThereAndBack : plays == MotionPlays.Loop ? PlaysLoop
                    : plays == MotionPlays.PingPong ? PlaysPingPong : src.Loops ? PlaysLoop : PlaysOnce;
            float speed = (tk != null ? tk.speed : 1f) * (src.StateSpeed > 0f ? src.StateSpeed : 1f);
            if (src.StateSpeed <= 0f) e.Note(go.name + "'s Animator state has a speed of " + ExportText.Num(src.StateSpeed) + ". The game plays it at 1. Use Play Backward on a TubeKit On Signal to play it backward.", src.Animator);
            if (speed < SlowestSpeed || speed > FastestSpeed) e.Note(go.name + " plays at a speed of " + ExportText.Num(speed) + ". The game plays from 0.05 to 20, so it plays at " + ExportText.Num(Mathf.Clamp(speed, SlowestSpeed, FastestSpeed)) + ".", go);
            m.Speed = Mathf.Clamp(speed, SlowestSpeed, FastestSpeed);

            // the objects it animates
            var objects = new List<MotionSampler.Sampled>();
            var nodesOf = new List<int>();
            foreach (var kv in plan.Paths)
            {
                var t = MotionSampler.Find(go.transform, kv.Key);
                string where = kv.Key.Length == 0 ? go.name : go.name + "/" + kv.Key;
                if (t == null) { e.Warning("The clip " + clip.name + " of " + go.name + " animates " + where + ", which is not there, so that part is left out. Rename the object back, or fix the clip's path in the Animation window.", go); continue; }
                int node = e.NodeIndex(t.gameObject);
                if (node < 0) { e.Warning("The clip " + clip.name + " animates " + where + ", which is not part of the level (inactive or EditorOnly), so that part is left out.", t.gameObject); continue; }
                if (movedBy.TryGetValue(t.gameObject, out string other))
                {
                    e.Error(t.name + " is animated by two clips, " + other + " and " + clip.name + " of " + go.name + ". A level part plays one clip. Animate it in one of them.", t.gameObject);
                    continue;
                }
                movedBy[t.gameObject] = clip.name + " of " + go.name;
                var chans = (bool[])kv.Value.Clone();
                var light = t.GetComponent<Light>();
                if (light == null || !light.enabled || e.Lvl.Nodes[node].Light == null) chans[LightOn] = chans[LightIntensity] = chans[LightColor] = false;
                objects.Add(new MotionSampler.Sampled { T = t, Light = light, Channels = chans });
                nodesOf.Add(node);
                if (chans[Pos] || chans[Rot] || chans[Scale]) moving.Add(t.gameObject);
            }
            if (objects.Count == 0) return null;
            if (objects.Count > MostTracks)
            {
                e.Error("The clip " + clip.name + " of " + go.name + " animates " + objects.Count + " objects. A clip of a level animates at most " + MostTracks + ".", go);
                return null;
            }
            if (previewing) return m;

            // the samples, and the colliders over the clip
            var times = MotionSampler.Times(m.Length, plan);
            var colliders = new List<Collider>();
            foreach (var col in go.GetComponentsInChildren<Collider>(true))
                if (col != null && col.enabled && !col.isTrigger && e.NodeIndex(col.gameObject) >= 0) colliders.Add(col);
            var watch = new ColliderWatch(colliders, times.Length);
            if (!MotionSampler.Sample(go, clip, times, objects, i => watch.Read(i)))
                return m;
            for (int k = 0; k < objects.Count; k++)
            {
                var o = objects[k];
                var track = new LvlTrack { Node = nodesOf[k] };
                for (int c = 0; c < Channels.Length; c++)
                {
                    if (!o.Channels[c]) continue;
                    var v = o.Values[c];
                    var keep = MotionSampler.Keep(c, times, v);
                    int w = Widths[c];
                    if (keep == null)
                    {
                        // never changes: left out when it is what the scene has, else one key
                        if (MotionSampler.Same(c, v, 0, SceneValue(c, o, e.Lvl.Nodes[nodesOf[k]]), 0, w)) continue;
                        keep = new List<int> { 0 };
                    }
                    var keys = new LvlKeys(w, keep.Count);
                    for (int j = 0; j < keep.Count; j++)
                    {
                        keys.Times[j] = times[keep[j]];
                        Array.Copy(v, keep[j] * w, keys.Values, j * w, w);
                    }
                    track.Keys[c] = keys;
                }
                bool any = false;
                foreach (var kk in track.Keys) if (kk != null) any = true;
                if (any) m.Tracks.Add(track);
            }
            if (m.Tracks.Count == 0)
            {
                e.Note("The clip " + clip.name + " of " + go.name + " changes nothing a level plays, so it is left out.", go);
                return null;
            }
            if (watch.Any) m.Sweep = watch.Sweep();
            watch.Check(e, go, times);
            return m;
        }

        /// <summary>a channel's value as the scene has it, as one sample, to tell a channel the clip holds still from the scene's own</summary>
        static float[] SceneValue(int c, MotionSampler.Sampled o, LvlNode n)
        {
            switch (c)
            {
                case Pos: return (float[])n.Pos.Clone();
                case Rot: return (float[])n.Rot.Clone();
                case Scale: return (float[])n.Scale.Clone();
                case Active: return new[] { o.T.gameObject.activeSelf ? 1f : 0f };
                case LightOn: return new[] { o.Light != null && o.Light.enabled ? 1f : 0f };
                case LightIntensity: return new[] { n.Light != null ? n.Light.Intensity : 0f };
                default: return n.Light != null ? new[] { n.Light.Color[0], n.Light.Color[1], n.Light.Color[2] } : new float[3];
            }
        }

        /// <summary>the parts that must stand still, and the moving parts marked Static or given a surface</summary>
        void Stills(LevelExport e, List<GameObject> moving)
        {
            if (moving.Count == 0) return;
            foreach (var start in e.Find<TubeKitPlayerStart>())
                if (Moves(start.gameObject)) e.Error("The TubeKit Player Start is under a moving part, " + MovingAbove(start.gameObject).name + ". The player starts on still ground. Move it out from under the part.", start);
            foreach (var place in e.Find<TubeKitVendoPlace>())
                if (Moves(place.gameObject)) e.Error("The TubeKit VendO Place is under a moving part, " + MovingAbove(place.gameObject).name + ". The VendO stands still. Move it out from under the part.", place);
            var marked = new List<GameObject>();
            foreach (var go in moving)
                foreach (var t in go.GetComponentsInChildren<Transform>(true))
                    if (GameObjectUtility.GetStaticEditorFlags(t.gameObject) != 0 && !marked.Contains(t.gameObject)) marked.Add(t.gameObject);
            if (marked.Count > 0)
            {
                var i = e.Warning(ExportText.Plural(marked.Count, "moving part is", "moving parts are") + " marked Static, such as " + marked[0].name + ". Unity bakes and batches Static objects as if they stood still. Clear Static on them.", marked[0]);
                var list = marked.ToArray();
                i.FixLabel = "Clear Static on the moving parts";
                i.Fix = () => ExportFix.Change("Clear Static", list, () => { foreach (var g in list) if (g != null) GameObjectUtility.SetStaticEditorFlags(g, 0); });
            }
            foreach (var go in moving)
                foreach (var col in go.GetComponentsInChildren<Collider>(true))
                    if (col != null && !col.isTrigger && e.NodeIndex(col.gameObject) >= 0)
                    {
                        e.Note("Bullets leave no holes on moving parts, such as " + col.name + ", so none is left hanging in the air when the part moves on. Their surface still gives the impact sound.", col);
                        return;
                    }
        }

        static GameObject MovingAbove(GameObject go)
        {
            for (var t = go.transform; t != null; t = t.parent)
            {
                var by = BoundBy(t.gameObject, false);
                if (by != null) return t.gameObject;
            }
            return go;
        }

        /// <summary>the colliders of one moving part over its clip: where they are, for the sweep and the checks of what the player stands on</summary>
        sealed class ColliderWatch
        {
            readonly List<Collider> cols;
            readonly Bounds[,] boxes;
            readonly Quaternion[,] turns;
            readonly bool[] standable;
            internal bool Any => cols.Count > 0;

            internal ColliderWatch(List<Collider> colliders, int samples)
            {
                cols = colliders;
                boxes = new Bounds[cols.Count, samples];
                turns = new Quaternion[cols.Count, samples];
                standable = new bool[cols.Count];
            }

            internal void Read(int i)
            {
                if (cols.Count == 0) return;
                Physics.SyncTransforms();
                for (int k = 0; k < cols.Count; k++)
                {
                    boxes[k, i] = cols[k].bounds;
                    turns[k, i] = cols[k].transform.rotation;
                    if (i == 0) standable[k] = Standable(cols[k]);
                }
            }

            /// <summary>true when the player can stand on the collider: faces pointing up that span at least 0.45 m each way</summary>
            static bool Standable(Collider c)
            {
                var b = c.bounds;
                if (b.size.x < 0.45f || b.size.z < 0.45f) return false;
                float minX = float.MaxValue, maxX = float.MinValue, minZ = float.MaxValue, maxZ = float.MinValue;
                const int n = 9;
                for (int ix = 0; ix < n; ix++)
                    for (int iz = 0; iz < n; iz++)
                    {
                        var from = new Vector3(Mathf.Lerp(b.min.x, b.max.x, (ix + 0.5f) / n), b.max.y + 1f, Mathf.Lerp(b.min.z, b.max.z, (iz + 0.5f) / n));
                        if (!c.Raycast(new Ray(from, Vector3.down), out var hit, b.size.y + 2f) || hit.normal.y < 0.7f) continue;
                        minX = Mathf.Min(minX, hit.point.x); maxX = Mathf.Max(maxX, hit.point.x);
                        minZ = Mathf.Min(minZ, hit.point.z); maxZ = Mathf.Max(maxZ, hit.point.z);
                    }
                return maxX - minX >= 0.45f * (n - 1) / n && maxZ - minZ >= 0.45f * (n - 1) / n;
            }

            internal float[] Sweep()
            {
                var all = boxes[0, 0];
                for (int k = 0; k < cols.Count; k++)
                    for (int i = 0; i < boxes.GetLength(1); i++) all.Encapsulate(boxes[k, i]);
                return new[] { all.min.x, all.min.y, all.min.z, all.max.x, all.max.y, all.max.z };
            }

            internal void Check(LevelExport e, GameObject root, float[] times)
            {
                int n = times.Length;
                string fastName = null;
                float fastest = 0f;
                for (int k = 0; k < cols.Count; k++)
                {
                    float side = 0f, turn = 0f, up = 0f, jolt = 0f, speed = 0f, lastV = 0f;
                    for (int i = 1; i < n; i++)
                    {
                        var c0 = boxes[k, 0].center;
                        var ci = boxes[k, i].center;
                        side = Mathf.Max(side, new Vector2(ci.x - c0.x, ci.z - c0.z).magnitude);
                        turn = Mathf.Max(turn, Quaternion.Angle(turns[k, 0], turns[k, i]));
                        float dt = times[i] - times[i - 1];
                        if (dt <= 0f) continue;
                        var d = boxes[k, i].center - boxes[k, i - 1].center;
                        float vy = d.y / dt;
                        up = Mathf.Max(up, Mathf.Abs(vy));
                        speed = Mathf.Max(speed, d.magnitude / dt);
                        if (i > 1 && dt >= 0.5f / MotionSampler.Rate) jolt = Mathf.Max(jolt, Mathf.Abs(vy - lastV) / dt);
                        if (dt >= 0.5f / MotionSampler.Rate) lastV = vy;
                    }
                    if (speed > fastest) { fastest = speed; fastName = cols[k].name; }
                    if (!standable[k]) continue;
                    var col = cols[k];
                    if (side > SideSlack || turn > TurnSlack)
                        e.Warning(col.name + " moves " + (turn > TurnSlack ? "or turns " : "") + "while the player can stand on it. The player is not carried sideways or turned: the part slides away under them. Only straight up and down carries the player.", col);
                    if (up > FastestLift * 1.005f)
                        e.Error(col.name + " rises or sinks at up to " + ExportText.Num(up) + " m/s while the player can stand on it. A lift may move at most 1 m/s. Make its clip longer, or set its keys' tangents to Linear.", col);
                    else if (up > 0.05f && jolt > Jolt)
                        e.Note(col.name + " starts or stops at once. Items resting on it may hop there. Ease its keys (Auto or Clamped Auto tangents).", col);
                }
                if (fastest > FastPart)
                    e.Warning(fastName + " moves at up to " + ExportText.Num(fastest) + " m/s. Items it hits can fly. Above " + ExportText.Num(FastPart) + " m/s, slow it down.", root);
            }
        }

        // ------------------------------------------------------------------------------------------ levels.json

        internal override void Write(JsonOut.Obj o, LvlLevel l)
        {
            var part = l.Parts.Get<MotionPart>();
            if (part == null) return;
            WriteMotions(o, part);
            WriteSignals(o, part);
            WriteSounds(o, part);
        }

        static void WriteMotions(JsonOut.Obj o, MotionPart part)
        {
            if (part.Motions.Count == 0) return;
            var list = new JsonOut.Arr();
            foreach (var m in part.Motions)
            {
                var mo = new JsonOut.Obj();
                mo.Add("node", JsonOut.Int(m.Node));
                mo.Add("length", JsonOut.Num(m.Length));
                if (m.Starts != StartsLoad) mo.Add("starts", JsonOut.Text(m.Starts));
                if (m.Plays != PlaysOnce) mo.Add("plays", JsonOut.Text(m.Plays));
                if (m.Speed != 1f) mo.Add("speed", JsonOut.Num(m.Speed));
                var tracks = new JsonOut.Arr();
                foreach (var t in m.Tracks)
                {
                    var to = new JsonOut.Obj();
                    to.Add("node", JsonOut.Int(t.Node));
                    for (int c = 0; c < Channels.Length; c++)
                    {
                        var k = t.Keys[c];
                        if (k == null) continue;
                        var keys = new JsonOut.Arr();
                        for (int i = 0; i < k.Count; i++)
                        {
                            var key = new JsonOut.Arr();
                            key.Add(JsonOut.Num(k.Times[i]));
                            for (int j = 0; j < k.Width; j++) key.Add(JsonOut.Num(k.Values[i * k.Width + j]));
                            keys.Add(key);
                        }
                        to.Add(Channels[c], keys);
                    }
                    tracks.Add(to);
                }
                mo.Add("tracks", tracks);
                if (m.Sweep != null)
                {
                    var s = new JsonOut.Arr();
                    foreach (var f in m.Sweep) s.Add(JsonOut.Num(f));
                    mo.Add("sweep", s);
                }
                list.Add(mo);
            }
            o.Add("motions", list);
        }

        internal override void WriteNode(JsonOut.Obj o, LvlNode n)
        {
            if (IsHidden(n)) o.Add("hidden", JsonOut.Bool(true));
        }
    }
}
