// The motion player of one level (the level feature "motion", MotionFeature.Game.cs adds its steps), and the service it
// offers the other features of the level: LevelMotion, found with LevelContext.Find<LevelMotion>().
//
// The clock is the game's: a motion whose node has colliders under it advances in the physics step by Time.fixedDeltaTime,
// any other in the frame by Time.deltaTime. Both are game time, so the game's slow motion slows the parts with the world
// and the pause stops them. Nothing plays while the view is black: the clock starts with the fade-in.
//
// A node a track moves or turns that has colliders under it gets a kinematic, interpolated Rigidbody, moved by
// MovePosition and MoveRotation to its pose in the world. The probe found that the only way that carries an item resting
// on a rising floor (moved by its transform, the floor rose through the item). Every other track sets its node's local
// pose. Poses come from the package's keys over the node's exported pose, never from a transform, so a part under another
// moving part follows it exactly, however deep, and a node needs no renderer, collider, or light to be animated (a bone
// of a skinned mesh is a node like any other).
//
// What it offers (LevelMotion): which nodes move (the lighting refuses to bake them), ResetAll (a shooting course puts the
// level back at each run), the hits on moving parts (a course scores them), and a history of what happened, which the
// self-tests read.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace TubeKit.Backend
{
    /// <summary>
    /// The motion player of a level and its service to the other features: which nodes move, the reset, and the hits on
    /// moving parts. Offered in BeforeNodes for every level (empty for a level built in code). docs\LEVEL_FEATURES.md,
    /// "Motion and signals".
    /// </summary>
    internal sealed partial class LevelMotion
    {
        /// <summary>the level standing now, for TubeKit's self-tests, or null</summary>
        internal static LevelMotion Current;

        /// <summary>the most lines History keeps</summary>
        const int HistoryLines = 4000;

        readonly LevelContext c;
        readonly LvlLevel level;
        readonly List<Playing> motions = new List<Playing>();
        readonly List<Body> bodies = new List<Body>();
        readonly Dictionary<GameObject, int> nodeOf = new Dictionary<GameObject, int>();
        readonly HashSet<GameObject> movingNodes = new HashSet<GameObject>();
        GameObject[] nodes = new GameObject[0];
        /// <summary>per node: a track moves, turns, or scales it or a node above it</summary>
        readonly bool[] moves;
        /// <summary>per node: the local pose in this step, from its track, else its exported pose</summary>
        Vector3[] localPos, localScale;
        Quaternion[] localRot;
        Matrix4x4[] world;
        Quaternion[] worldRot;
        int[] worldStamp;
        int stamp;
        bool bound, running;

        /// <summary>how many bullets hit a moving part</summary>
        internal int Shots { get; private set; }

        /// <summary>what happened, one line each, starting with the game time: "12.345 motion 3 end", "reset"</summary>
        internal readonly List<string> History = new List<string>();

        /// <summary>a bullet hit a moving part: the node's GameObject (the hit collider's own) and what the game said of the hit</summary>
        internal event Action<GameObject, LevelHit> Shot;

        /// <summary>a motion reached its end (true) or its start (false), by the index of its node</summary>
        internal event Action<int, bool> Reached;

        internal LevelMotion(LevelContext context)
        {
            c = context;
            level = context.Package;
            int n = level != null ? level.Nodes.Count : 0;
            moves = new bool[n];
            if (level == null) return;
            foreach (var m in MotionFeature.MotionsOf(level))
                foreach (var t in m.Tracks)
                    if (Transforms(t))
                        for (int i = 0; i < n; i++)
                            if (!moves[i] && MotionFeature.Under(level, i, t.Node)) moves[i] = true;
        }

        static bool Transforms(LvlTrack t) => t.Keys[MotionFeature.Pos] != null || t.Keys[MotionFeature.Rot] != null || t.Keys[MotionFeature.Scale] != null;

        // ------------------------------------------------------------------------------------------ questions

        /// <summary>true when a motion moves, turns, or scales the node or a node above it (its index in the package)</summary>
        internal bool Moves(int node) => node >= 0 && node < moves.Length && moves[node];

        /// <summary>true when a motion moves, turns, or scales the GameObject or one above it</summary>
        internal bool Moves(GameObject go)
        {
            for (var t = go != null ? go.transform : null; t != null; t = t.parent)
                if (movingNodes.Contains(t.gameObject)) return true;
            return false;
        }

        /// <summary>true when a motion changes the light of the node (its index in the package)</summary>
        internal bool AnimatesLight(int node)
        {
            if (level == null) return false;
            foreach (var m in MotionFeature.MotionsOf(level))
                foreach (var t in m.Tracks)
                    if (t.Node == node && (t.Keys[MotionFeature.LightOn] != null || t.Keys[MotionFeature.LightIntensity] != null || t.Keys[MotionFeature.LightColor] != null))
                        return true;
            return false;
        }

        /// <summary>the node index of a level GameObject, or -1</summary>
        internal int NodeOf(GameObject go) => go != null && nodeOf.TryGetValue(go, out int i) ? i : -1;

        // ------------------------------------------------------------------------------------------ the build

        /// <summary>AfterNodes: binds to the built nodes, makes the bodies, puts every part at its start, hides the hidden nodes</summary>
        internal void Bind()
        {
            if (level == null || bound) return;
            bound = true;
            ProbeParts();
            int n = level.Nodes.Count;
            nodes = new GameObject[n];
            localPos = new Vector3[n];
            localScale = new Vector3[n];
            localRot = new Quaternion[n];
            world = new Matrix4x4[n];
            worldRot = new Quaternion[n];
            worldStamp = new int[n];
            for (int i = 0; i < n; i++)
            {
                nodes[i] = c.Node(i);
                if (nodes[i] != null) nodeOf[nodes[i]] = i;
                ExportedPose(i);
            }
            var nav = c.Find<NavigationExclusions>();
            int bodyCount = 0, fixedCount = 0;
            foreach (var m in MotionFeature.MotionsOf(level))
            {
                var root = nodes[m.Node];
                if (root == null) continue;
                var p = new Playing { M = m, Node = m.Node, Fixed = root.GetComponentsInChildren<Collider>(true).Length > 0 };
                if (p.Fixed) fixedCount++;
                var tracks = new List<Track>();
                foreach (var lt in m.Tracks)
                {
                    var go = nodes[lt.Node];
                    if (go == null) continue;
                    var t = new Track { Keys = lt, Node = lt.Node, Go = go, Light = go.GetComponent<Light>() };
                    if (Transforms(lt))
                    {
                        movingNodes.Add(go);
                        nav?.LeaveOut(go);
                        bool turns = lt.Keys[MotionFeature.Pos] != null || lt.Keys[MotionFeature.Rot] != null;
                        if (turns && go.GetComponentsInChildren<Collider>(true).Length > 0)
                        {
                            t.Body = MakeBody(go, lt.Node);
                            bodyCount++;
                        }
                    }
                    else if (lt.Keys[MotionFeature.Active] != null) nav?.LeaveOut(go);
                    tracks.Add(t);
                }
                p.Tracks = tracks.ToArray();
                p.Initial();
                motions.Add(p);
            }
            // every collider object under a moving node: shot without a hole left in the air
            foreach (var go in movingNodes)
                foreach (var col in go.GetComponentsInChildren<Collider>(true))
                    if (col != null) MotionGame.Shootable(col.gameObject, this, NodeAbove(col.transform), true);
            Bullets();
            BindSignals();
            int hidden = 0;
            for (int i = 0; i < n; i++)
            {
                if (nodes[i] == null || !MotionFeature.IsHidden(level.Nodes[i])) continue;
                nav?.LeaveOut(nodes[i]);
                nodes[i].SetActive(false);
                hidden++;
            }
            Teleport();
            c.OnUpdate(() =>
            {
                SoundsTick();
                Tick(false, Time.deltaTime);
            });
            c.OnFixedUpdate(() => Tick(true, Time.fixedDeltaTime));
            Current = this;
            if (motions.Count > 0 || hidden > 0)
                c.Log.Verbose($"{motions.Count} motions ({fixedCount} in the physics step), {bodyCount} moving bodies, {hidden} hidden nodes");
        }

        /// <summary>why each part that a game member carries alone is off, null when it is on: probed once for the session</summary>
        static string platformOff, teleportOff, pokesOff;
        static bool partsProbed;

        /// <summary>
        /// the game members of single actions and watches, each on its own (MotionGame): a missing one turns off that part
        /// alone, with one warning that names it, and the rest of the feature plays on
        /// </summary>
        static void ProbeParts()
        {
            if (partsProbed) return;
            partsProbed = true;
            platformOff = Try(MotionGame.ProbePlatform);
            teleportOff = Try(MotionGame.ProbeTeleport);
            pokesOff = Try(MotionGame.ProbePokes);
            if (platformOff != null) KitLog.Warning("Levels: moving parts are not marked as the game's moving platforms (the game has no " + platformOff + "), so the teleport arc does not land on them. They move as before.");
            if (teleportOff != null) KitLog.Warning("Levels: the action Move the player here is off (the game has no " + teleportOff + "). The other signals work.");
            if (pokesOff != null) KitLog.Warning("Levels: A hand touches it is off (the game has no " + pokesOff + "). The other signals work.");
        }

        static string Try(Func<string> probe)
        {
            try { return probe(); }
            catch (Exception e) { return e.GetType().Name + ": " + e.Message; }
        }

        void ExportedPose(int i)
        {
            var ln = level.Nodes[i];
            localPos[i] = new Vector3(ln.Pos[0], ln.Pos[1], ln.Pos[2]);
            localRot[i] = ItemBuilder.Norm(new Quaternion(ln.Rot[0], ln.Rot[1], ln.Rot[2], ln.Rot[3]));
            localScale[i] = new Vector3(ln.Scale[0], ln.Scale[1], ln.Scale[2]);
        }

        int NodeAbove(Transform t)
        {
            for (; t != null; t = t.parent)
                if (nodeOf.TryGetValue(t.gameObject, out int i)) return i;
            return -1;
        }

        Body MakeBody(GameObject go, int node)
        {
            var rb = go.GetComponent<Rigidbody>();
            if (rb == null) rb = go.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.useGravity = false;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            if (platformOff == null)
            {
                try { MotionGame.Platform(go); }
                catch (Exception e) { platformOff = e.GetType().Name; }
            }
            var b = new Body { Rb = rb, Node = node };
            bodies.Add(b);
            return b;
        }

        /// <summary>
        /// the space each motion's colliders sweep, added to where bullets fly: the package's sweep, else the colliders'
        /// boxes at 33 poses over the clip. Then the boxes of the hidden nodes' colliders, which a signal may show
        /// </summary>
        void Bullets()
        {
            var toWorld = c.Root.localToWorldMatrix;
            foreach (var p in motions)
            {
                if (p.M.Sweep != null)
                {
                    var s = p.M.Sweep;
                    var b = new Bounds(toWorld.MultiplyPoint3x4(new Vector3(s[0], s[1], s[2])), Vector3.zero);
                    for (int k = 1; k < 8; k++)
                        b.Encapsulate(toWorld.MultiplyPoint3x4(new Vector3((k & 1) != 0 ? s[3] : s[0], (k & 2) != 0 ? s[4] : s[1], (k & 4) != 0 ? s[5] : s[2])));
                    c.AddToBulletBox(b);
                    continue;
                }
                if (!p.Fixed) continue;
                var cols = nodes[p.Node].GetComponentsInChildren<Collider>(true);
                bool any = false;
                var box = new Bounds();
                for (int k = 0; k <= 32; k++)
                {
                    float t = p.M.Length * k / 32f;
                    foreach (var tr in p.Tracks) Pose(tr, t, true);
                    Physics.SyncTransforms();
                    foreach (var col in cols)
                    {
                        if (col == null) continue;
                        if (!any) { box = col.bounds; any = true; }
                        else box.Encapsulate(col.bounds);
                    }
                }
                if (any) c.AddToBulletBox(box);
            }
            for (int i = 0; i < nodes.Length; i++)
            {
                if (nodes[i] == null || !MotionFeature.IsHidden(level.Nodes[i])) continue;
                foreach (var col in nodes[i].GetComponentsInChildren<Collider>(true))
                    if (col != null) c.AddToBulletBox(col.bounds);
            }
        }

        /// <summary>AfterFadeIn: the clock starts, and the motions that start when the level loads play</summary>
        internal void Begin()
        {
            if (!bound || running) return;
            running = true;
            Note("level loaded");
            foreach (var p in motions)
                if (p.M.Starts == MotionFeature.StartsLoad) Play(p);
            Loaded();
            SoundsLoaded();
        }

        /// <summary>Leaving: the clock stops</summary>
        internal void End()
        {
            running = false;
            if (Current == this) Current = null;
        }

        // ------------------------------------------------------------------------------------------ control

        /// <summary>
        /// Puts the level back as it loaded: every motion at its start in its first state, every node shown or hidden as
        /// exported, and the motions that start with the level playing again. A shooting course calls it at each run
        /// </summary>
        internal void ResetAll()
        {
            if (!bound) return;
            for (int i = 0; i < nodes.Length; i++)
            {
                if (nodes[i] == null) continue;
                bool shown = !MotionFeature.IsHidden(level.Nodes[i]);
                if (nodes[i].activeSelf != shown) nodes[i].SetActive(shown);
            }
            foreach (var p in motions) p.Initial();
            ResetSignals();
            Teleport();
            Note("reset");
            if (!running) return;
            foreach (var p in motions)
                if (p.M.Starts == MotionFeature.StartsLoad) Play(p);
            Loaded();
            SoundsLoaded();
        }

        /// <summary>the motion on a node, by its index, or null</summary>
        Playing MotionOn(int node)
        {
            foreach (var p in motions) if (p.Node == node) return p;
            return null;
        }

        /// <summary>plays the motion on the node forward from where it stands. At the end of a motion that plays once it stays</summary>
        internal bool Play(int node) => Do(node, Play);

        /// <summary>plays the motion on the node backward</summary>
        internal bool Reverse(int node) => Do(node, Reverse);

        /// <summary>plays the motion on the node toward the end it is not heading for</summary>
        internal bool Toggle(int node) => Do(node, p => { if (p.Heading > 0) Reverse(p); else Play(p); });

        /// <summary>stops the motion on the node where it stands</summary>
        internal bool Stop(int node) => Do(node, p => p.On = false);

        bool Do(int node, Action<Playing> what)
        {
            var p = MotionOn(node);
            if (p == null) return false;
            what(p);
            return true;
        }

        void Play(Playing p)
        {
            p.Heading = 1;
            if (p.M.Plays == MotionFeature.PlaysOnce && p.T >= p.M.Length && !p.On) return;
            p.On = true;
        }

        void Reverse(Playing p)
        {
            p.Heading = -1;
            bool stops = p.M.Plays == MotionFeature.PlaysOnce || p.M.Plays == MotionFeature.PlaysThereAndBack;
            if (stops && p.T <= 0f && !p.On) return;
            p.On = true;
        }

        /// <summary>where the motion on the node stands, in seconds of its clip, or -1 when the node has none</summary>
        internal float TimeOf(int node)
        {
            var p = MotionOn(node);
            return p != null ? p.T : -1f;
        }

        // ------------------------------------------------------------------------------------------ the clock

        void Tick(bool physics, float dt)
        {
            if (!running || dt <= 0f) return;
            stamp++;
            List<KeyValuePair<int, bool>> reached = null;
            foreach (var p in motions)
            {
                if (p.Fixed != physics || !p.On) continue;
                int r = Advance(p, dt);
                foreach (var t in p.Tracks) Pose(t, p.T, false);
                if (r != 0)
                {
                    if (reached == null) reached = new List<KeyValuePair<int, bool>>();
                    if ((r & 1) != 0) reached.Add(new KeyValuePair<int, bool>(p.Node, true));
                    if ((r & 2) != 0) reached.Add(new KeyValuePair<int, bool>(p.Node, false));
                }
            }
            if (physics)
                foreach (var b in bodies)
                {
                    if (b.Rb == null || !b.Rb.gameObject.activeInHierarchy) continue;
                    b.Rb.MovePosition(World(b.Node).GetColumn(3));
                    b.Rb.MoveRotation(WorldRot(b.Node));
                }
            if (!physics) SignalsTick();
            if (reached == null) return;
            foreach (var kv in reached)
            {
                Note("motion " + kv.Key + (kv.Value ? " end" : " start"));
                MotionReached(kv.Key, kv.Value);
                var h = Reached;
                if (h != null)
                {
                    try { h(kv.Key, kv.Value); }
                    catch (Exception e) { c.Log.Warning($"a feature failed on a motion's end: {e.GetType().Name}: {e.Message}"); }
                }
            }
        }

        /// <summary>moves the motion's clock on. Returns 1 when it reached its end, 2 when it reached its start, 3 both</summary>
        static int Advance(Playing p, float dt)
        {
            float len = p.M.Length, d = dt * p.M.Speed;
            int r = 0;
            p.T += p.Heading * d;
            switch (p.M.Plays)
            {
                case MotionFeature.PlaysLoop:
                    if (p.T >= len) { p.T = p.T % len; r |= 1; }
                    else if (p.T < 0f) { p.T = len - (-p.T % len); if (p.T >= len) p.T = 0f; r |= 2; }
                    break;
                case MotionFeature.PlaysPingPong:
                    if (p.T >= len) { p.T = Mathf.Max(0f, 2f * len - p.T); p.Heading = -1; r |= 1; }
                    else if (p.T <= 0f) { p.T = Mathf.Min(len, -p.T); p.Heading = 1; r |= 2; }
                    break;
                case MotionFeature.PlaysThereAndBack:
                    if (p.Heading > 0 && p.T >= len)
                    {
                        p.T = len - (p.T - len);
                        p.Heading = -1;
                        r |= 1;
                    }
                    if (p.Heading < 0 && p.T <= 0f) { p.T = 0f; p.On = false; r |= 2; }
                    break;
                default:
                    if (p.Heading > 0 && p.T >= len) { p.T = len; p.On = false; r |= 1; }
                    else if (p.Heading < 0 && p.T <= 0f) { p.T = 0f; p.On = false; r |= 2; }
                    break;
            }
            return r;
        }

        /// <summary>every part at its motion's present time at once, bodies placed rather than moved (the build and the reset)</summary>
        void Teleport()
        {
            stamp++;
            foreach (var p in motions)
                foreach (var t in p.Tracks) Pose(t, p.T, true);
            Physics.SyncTransforms();
            foreach (var b in bodies)
            {
                if (b.Rb == null) continue;
                b.Rb.position = b.Rb.transform.position;
                b.Rb.rotation = b.Rb.transform.rotation;
            }
        }

        /// <summary>
        /// a track's pose at a time of its clip: its local pose for the bodies (placed in the physics step) or onto its
        /// transform, its shown state, and its light. place: set a body's transform too (the build, the reset)
        /// </summary>
        void Pose(Track t, float time, bool place)
        {
            var k = t.Keys.Keys;
            int i = t.Node;
            var tr = t.Go.transform;
            if (k[MotionFeature.Pos] != null) localPos[i] = Vec(k[MotionFeature.Pos], time);
            if (k[MotionFeature.Rot] != null) localRot[i] = Rot(k[MotionFeature.Rot], time);
            if (k[MotionFeature.Scale] != null)
            {
                localScale[i] = Vec(k[MotionFeature.Scale], time);
                tr.localScale = localScale[i];
            }
            if (t.Body == null || place)
            {
                if (k[MotionFeature.Pos] != null) tr.localPosition = localPos[i];
                if (k[MotionFeature.Rot] != null) tr.localRotation = localRot[i];
            }
            if (k[MotionFeature.Active] != null)
            {
                bool on = Step(k[MotionFeature.Active], time);
                if (place || on != t.LastActive) { t.LastActive = on; if (t.Go.activeSelf != on) t.Go.SetActive(on); }
            }
            if (t.Light != null)
            {
                if (k[MotionFeature.LightOn] != null) t.Light.enabled = Step(k[MotionFeature.LightOn], time);
                if (k[MotionFeature.LightIntensity] != null) t.Light.intensity = Vec(k[MotionFeature.LightIntensity], time).x;
                if (k[MotionFeature.LightColor] != null) { var v = Vec(k[MotionFeature.LightColor], time); t.Light.color = new Color(v.x, v.y, v.z, 1f); }
            }
        }

        /// <summary>the node's place in the world in this step, from the poses of the nodes above it</summary>
        Matrix4x4 World(int i)
        {
            if (worldStamp[i] == stamp) return world[i];
            var parent = level.Nodes[i].Parent;
            var up = parent.HasValue ? World(parent.Value) : c.Root.localToWorldMatrix;
            var upRot = parent.HasValue ? WorldRot(parent.Value) : c.Root.rotation;
            world[i] = up * Matrix4x4.TRS(localPos[i], localRot[i], localScale[i]);
            worldRot[i] = upRot * localRot[i];
            worldStamp[i] = stamp;
            return world[i];
        }

        Quaternion WorldRot(int i)
        {
            World(i);
            return worldRot[i];
        }

        // ------------------------------------------------------------------------------------------ keys

        /// <summary>the index of the last key at or before the time, or -1 before the first</summary>
        static int KeyAt(float[] times, float t)
        {
            int lo = 0, hi = times.Length - 1;
            if (t < times[0]) return -1;
            if (t >= times[hi]) return hi;
            while (lo < hi)
            {
                int mid = (lo + hi + 1) >> 1;
                if (times[mid] <= t) lo = mid;
                else hi = mid - 1;
            }
            return lo;
        }

        /// <summary>a channel of up to 3 values, linear between keys</summary>
        static Vector3 Vec(LvlKeys k, float t)
        {
            int i = KeyAt(k.Times, t), w = k.Width;
            if (i < 0) i = 0;
            if (i >= k.Count - 1) return Read(k.Values, i * w, w);
            float a = (t - k.Times[i]) / (k.Times[i + 1] - k.Times[i]);
            return Vector3.LerpUnclamped(Read(k.Values, i * w, w), Read(k.Values, (i + 1) * w, w), Mathf.Clamp01(a));
        }

        static Vector3 Read(float[] v, int at, int w) => new Vector3(v[at], w > 1 ? v[at + 1] : 0f, w > 2 ? v[at + 2] : 0f);

        /// <summary>a rotation channel, the shortest way between keys</summary>
        static Quaternion Rot(LvlKeys k, float t)
        {
            int i = KeyAt(k.Times, t);
            if (i < 0) i = 0;
            var a = Q(k.Values, i * 4);
            if (i >= k.Count - 1) return a;
            float f = (t - k.Times[i]) / (k.Times[i + 1] - k.Times[i]);
            return Quaternion.Slerp(a, Q(k.Values, (i + 1) * 4), Mathf.Clamp01(f));
        }

        static Quaternion Q(float[] v, int at) => new Quaternion(v[at], v[at + 1], v[at + 2], v[at + 3]);

        /// <summary>an on and off channel: the last key's value at or before the time</summary>
        static bool Step(LvlKeys k, float t)
        {
            int i = KeyAt(k.Times, t);
            return k.Values[i < 0 ? 0 : i] != 0f;
        }

        // ------------------------------------------------------------------------------------------ hits and history

        /// <summary>a bullet hit a collider of a moving part (MotionHit)</summary>
        internal void Hit(MotionHit h, LevelHit hit)
        {
            if (h == null) return;
            Shots++;
            Note("shot " + h.Node + " " + h.gameObject.name);
            ShotAt(h.Node);
            var s = Shot;
            if (s == null) return;
            try { s(h.gameObject, hit); }
            catch (Exception e) { c.Log.Warning($"a feature failed on a hit: {e.GetType().Name}: {e.Message}"); }
        }

        internal void Note(string line)
        {
            if (History.Count >= HistoryLines) History.RemoveRange(0, HistoryLines / 4);
            History.Add(Time.time.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture) + " " + line);
        }

        // ------------------------------------------------------------------------------------------ state

        sealed class Playing
        {
            internal LvlMotion M;
            internal int Node;
            /// <summary>advances in the physics step (colliders under its node), else in the frame</summary>
            internal bool Fixed;
            internal Track[] Tracks;
            /// <summary>where it stands in its clip, in seconds</summary>
            internal float T;
            /// <summary>1 toward the end, -1 toward the start</summary>
            internal int Heading;
            /// <summary>playing now</summary>
            internal bool On;

            /// <summary>as the level loaded: at its start, still, heading for the end only when it starts with the level</summary>
            internal void Initial()
            {
                T = 0f;
                On = false;
                Heading = M.Starts == MotionFeature.StartsLoad ? 1 : -1;
                foreach (var t in Tracks) t.LastActive = null;
            }
        }

        sealed class Track
        {
            internal LvlTrack Keys;
            internal int Node;
            internal GameObject Go;
            internal Light Light;
            internal Body Body;
            internal bool? LastActive;
        }

        sealed class Body
        {
            internal Rigidbody Rb;
            internal int Node;
        }
    }

    /// <summary>what the game said of a bullet's hit on a level part</summary>
    internal readonly struct LevelHit
    {
        internal readonly Vector3 Point, Normal, Velocity;
        /// <summary>joules and kilograms, as the game counts them</summary>
        internal readonly float Energy, Mass;

        internal LevelHit(Vector3 point, Vector3 normal, Vector3 velocity, float energy, float mass)
        {
            Point = point;
            Normal = normal;
            Velocity = velocity;
            Energy = energy;
            Mass = mass;
        }
    }
}
