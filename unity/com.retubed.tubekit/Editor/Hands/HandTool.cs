// The hand tool's settings and the operations its handles and its inspector share: which hands and which model are
// shown, the state being edited and the preview of each blend, and curl, spread, reach, wrap, and mirror on the drawn
// hand. The view settings are kept per user, the rest for the session.
using System;
using System.Collections.Generic;
using TubeKit.Backend;
using UnityEditor;
using UnityEngine;

namespace TubeKit.Unity.Editor
{
    internal enum HandsShown { Right = 0, Left = 1, Both = 2 }

    internal static class HandTool
    {
        /// <summary>The model choice that shows the gloves the hands wear.</summary>
        internal const string Worn = "";
        /// <summary>The model choice that shows the bare hand.</summary>
        internal const string Bare = "(bare)";

        // ------------------------------------------------------------------------------------------------ per user
        internal static HandsShown Shown
        {
            get { return (HandsShown)EditorPrefs.GetInt("TubeKit.Hands.Shown", (int)HandsShown.Right); }
            set { EditorPrefs.SetInt("TubeKit.Hands.Shown", (int)value); }
        }

        internal static string ModelChoice
        {
            get { return EditorPrefs.GetString("TubeKit.Hands.Model", Worn); }
            set { EditorPrefs.SetString("TubeKit.Hands.Model", value ?? Worn); }
        }

        internal static bool SeeThrough
        {
            get { return EditorPrefs.GetBool("TubeKit.Hands.SeeThrough", false); }
            set { EditorPrefs.SetBool("TubeKit.Hands.SeeThrough", value); }
        }

        internal static bool Limits
        {
            get { return EditorPrefs.GetBool("TubeKit.Hands.Limits", true); }
            set { EditorPrefs.SetBool("TubeKit.Hands.Limits", value); }
        }

        internal static bool Visible(bool left) => Shown == HandsShown.Both || (Shown == HandsShown.Left) == left;

        /// <summary>The hand the inspector's sliders and buttons change: the one shown, or the chosen one of both.</summary>
        internal static bool EditLeft
        {
            get { return Shown == HandsShown.Both ? SessionState.GetBool("TubeKit.Hands.EditLeft", false) : Shown == HandsShown.Left; }
            set { SessionState.SetBool("TubeKit.Hands.EditLeft", value); }
        }

        // ------------------------------------------------------------------------------------------------ per session
        static readonly Dictionary<int, string> editing = new Dictionary<int, string>();
        static readonly Dictionary<int, Dictionary<string, float>> previews = new Dictionary<int, Dictionary<string, float>>();

        /// <summary>The shape the handles change: main, or a blend ID.</summary>
        internal static string Editing(TubeKitHandShapes c)
        {
            if (c == null) return HandShape.Main;
            return editing.TryGetValue(c.GetInstanceID(), out var s) ? s : HandShape.Main;
        }

        internal static void SetEditing(TubeKitHandShapes c, string shapeId)
        {
            if (c == null) return;
            editing[c.GetInstanceID()] = string.IsNullOrEmpty(shapeId) ? HandShape.Main : shapeId;
            SceneView.RepaintAll();
        }

        /// <summary>A blend's preview value, 0 to 1.</summary>
        internal static float Preview(TubeKitHandShapes c, string id)
        {
            if (c == null || !previews.TryGetValue(c.GetInstanceID(), out var d)) return 0f;
            return d.TryGetValue(id, out var v) ? v : 0f;
        }

        internal static void SetPreview(TubeKitHandShapes c, string id, float v)
        {
            if (c == null) return;
            if (!previews.TryGetValue(c.GetInstanceID(), out var d)) previews[c.GetInstanceID()] = d = new Dictionary<string, float>();
            d[id] = Mathf.Clamp01(v);
            SceneView.RepaintAll();
        }

        internal static void ClearPreviews(TubeKitHandShapes c)
        {
            if (c != null) previews.Remove(c.GetInstanceID());
            SceneView.RepaintAll();
        }

        // ------------------------------------------------------------------------------------------------ the drawn hand
        /// <summary>The hand as drawn: the shapes mixed by the previews, or the state being edited in full.</summary>
        internal static HandPose Drawn(HandContext ctx, bool left)
        {
            if (ctx == null || !ctx.Ready) return null;
            var c = ctx.Shapes;
            string ed = Editing(c);
            if (ed != HandShape.Main && ctx.Grip.StateOf(ed) < 0) ed = HandShape.Main;
            return HandShapes.Mix(ctx.Grip, HandData.Edits(c), left, id => Preview(c, id), ed);
        }

        /// <summary>The fingers the edited shape moves (null: all), as the state's mask has them.</summary>
        internal static bool[] Mask(HandContext ctx)
        {
            string ed = Editing(ctx.Shapes);
            return ed == HandShape.Main ? null : ctx.Grip.MaskOf(ed);
        }

        internal static bool CanTurn(HandContext ctx, int joint)
        {
            var m = Mask(ctx);
            return m == null || m[HandJoints.Fingers[joint]];
        }

        /// <summary>The model shown on a hand: the choice, or for the worn gloves the one that hand wears, else the bare hand.</summary>
        internal static string ModelFor(HandSheet sheet, bool left)
        {
            if (sheet == null) return null;
            string choice = ModelChoice;
            if (choice == Bare)
            {
                foreach (var m in sheet.Models) if (m.Bare) return m.Id;
            }
            else if (choice != Worn && sheet.Model(choice) != null) return choice;
            return HandSheets.DefaultModel(sheet, left);
        }

        /// <summary>
        /// Changes the drawn hand by op and writes what changed into the shape being edited. Joints the edited state's
        /// mask leaves out stay as they are.
        /// </summary>
        internal static void Change(HandContext ctx, bool left, string what, Action<HandPose, HandPose> op)
        {
            if (ctx == null || !ctx.Ready || op == null) return;
            var before = Drawn(ctx, left);
            var after = before.Clone();
            op(after, ctx.Grip.Rest(left));
            var mask = Mask(ctx);
            if (mask != null)
                for (int i = 0; i < HandJoints.Count; i++)
                    if (!mask[HandJoints.Fingers[i]]) { after.Rot[i] = before.Rot[i]; after.Pos[i] = before.Pos[i]; }
            string ed = Editing(ctx.Shapes);
            if (ed != HandShape.Main && ctx.Grip.StateOf(ed) < 0) ed = HandShape.Main;
            HandData.Apply(ctx.Shapes, ctx.Grip, ed, left, before, after, what);
            SceneView.RepaintAll();
        }

        // ------------------------------------------------------------------------------------------------ operations
        internal static void SetCurl(HandContext ctx, bool left, HandFinger f, float curl) =>
            Change(ctx, left, "Curl " + f.Name, (p, rest) => HandSolve.SetCurl(p, rest, f, curl, left, Limits));

        internal static void SetSpread(HandContext ctx, bool left, HandFinger f, float degrees) =>
            Change(ctx, left, "Spread " + f.Name, (p, rest) => HandSolve.SetSpread(p, rest, f, degrees, left, Limits));

        internal static void SetHandCurl(HandContext ctx, bool left, float curl) =>
            Change(ctx, left, "Curl Hand", (p, rest) => HandSolve.SetHandCurl(p, rest, curl, left, Limits));

        internal static void SetHandSpread(HandContext ctx, bool left, float degrees) =>
            Change(ctx, left, "Spread Hand", (p, rest) => HandSolve.SetHandSpread(p, rest, degrees, left, Limits));

        // ------------------------------------------------------------------------------------------------ a limit's stop
        /// <summary>The limit that last stopped a turn, such as "index3 twist limit", shown for a moment near its joint.</summary>
        internal static string Stopped { get; private set; }
        internal static Vector3 StoppedAt { get; private set; }
        internal static double StoppedTime { get; private set; } = -10;
        internal const double StopShown = 1.5;

        static void Stop(HandContext ctx, bool left, string which)
        {
            if (which == null) return;
            Stopped = which;
            StoppedTime = EditorApplication.timeSinceStartup;
            int j = HandJoints.IndexOf(which.Split(' ')[0]);
            var pose = Drawn(ctx, left);
            StoppedAt = pose != null && j >= 0 ? HandContext.Vec(pose.World(ctx.Place)[j].P) : Vector3.zero;
            // one more picture after it is shown, so it goes away
            if (!fading)
            {
                fading = true;
                EditorApplication.update += Fade;
            }
        }

        static bool fading;

        static void Fade()
        {
            if (EditorApplication.timeSinceStartup - StoppedTime < StopShown) return;
            EditorApplication.update -= Fade;
            fading = false;
            SceneView.RepaintAll();
            UnityEditorInternal.InternalEditorUtility.RepaintAllViews();
        }

        /// <summary>True while the last stop is shown.</summary>
        internal static bool StopShowing => Stopped != null && EditorApplication.timeSinceStartup - StoppedTime < StopShown;

        /// <summary>A joint turned by a turn in the world (a handle's), held by the limits.</summary>
        internal static void TurnJoint(HandContext ctx, bool left, int joint, Q4 worldTurn)
        {
            string stopped = null;
            Change(ctx, left, "Turn " + HandJoints.Names[joint], (p, rest) =>
                HandSolve.TurnBy(p, rest, joint, worldTurn, ctx.Place, left, Limits, out stopped));
            Stop(ctx, left, stopped);
        }

        /// <summary>A joint's flex, spread, and twist against the rest shape set as typed, held by the limits.</summary>
        internal static void SetAngles(HandContext ctx, bool left, int joint, double flex, double spread, double twist)
        {
            string stopped = null;
            Change(ctx, left, "Turn " + HandJoints.Names[joint], (p, rest) =>
                HandSolve.SetAngles(p, rest, joint, flex, spread, twist, left, Limits, out stopped));
            Stop(ctx, left, stopped);
        }

        /// <summary>A fingertip moved to a world point: its finger follows.</summary>
        internal static void Reach(HandContext ctx, bool left, HandFinger f, Vector3 target)
        {
            string stopped = null;
            Change(ctx, left, "Move " + f.Name + " Tip", (p, rest) => HandSolve.Reach(p, rest, f, HandContext.V(target), ctx.Place, left, Limits, out stopped, 40));
            Stop(ctx, left, stopped);
        }

        /// <summary>A fingertip set down on the item's surface at hit, its glove's skin touching it (HandWrap.Settle).</summary>
        internal static void SnapTip(HandContext ctx, bool left, HandFinger f, V3 hit, V3 normal)
        {
            var model = HandSheets.Model(ctx.Sheet, ModelFor(ctx.Sheet, left));
            var skin = model != null ? model.Skin(left) : null;
            string stopped = null;
            Change(ctx, left, "Move " + f.Name + " Tip", (p, rest) => HandWrap.Settle(p, rest, f, skin, hit, normal, ctx.Place, left, Limits, out stopped));
            Stop(ctx, left, stopped);
        }

        /// <summary>The wrist moved and turned by a move and a turn in the world (a handle's): the whole hand on the grip.</summary>
        internal static void MoveWrist(HandContext ctx, bool left, Vector3 move, Q4 turn)
        {
            Change(ctx, left, "Move Hand", (p, rest) =>
            {
                var world = p.World(ctx.Place)[HandJoints.Wrist];
                var to = new Frame(world.P + HandContext.V(move), (turn * world.R).Normalized);
                var local = ctx.Place.Local(to);
                p.Pos[HandJoints.Wrist] = local.P;
                p.Rot[HandJoints.Wrist] = local.R.Normalized;
            });
        }

        /// <summary>
        /// Closes fingers until they touch the item's model: one finger, or with f null every finger the edited shape
        /// moves. Returns a line for the author.
        /// </summary>
        internal static string Wrap(HandContext ctx, bool left, HandFinger f)
        {
            if (ctx == null || !ctx.Ready) return null;
            var model = HandSheets.Model(ctx.Sheet, ModelFor(ctx.Sheet, left));
            var skin = model != null ? model.Skin(left) : null;
            if (skin == null) return "The hand model has no " + (left ? "left" : "right") + " hand to wrap with.";
            var surface = ItemSurfaceOf(ctx, out int skipped);
            if (surface.Count == 0) return "The item has no mesh to wrap around.";
            var touched = new List<string>();
            var free = new List<string>();
            Change(ctx, left, f != null ? "Wrap " + f.Name : "Wrap Hand", (p, rest) =>
            {
                foreach (var finger in HandFinger.All)
                {
                    if (f != null && finger != f) continue;
                    if (!CanTurn(ctx, finger.Chain[0])) continue;
                    var r = HandWrap.Close(p, rest, finger, skin, surface, ctx.Place, left, Limits);
                    (r.Touched ? touched : free).Add(finger.Name.ToLowerInvariant());
                }
            });
            string line = free.Count == 0 ? null : Capital(ListFields.Join(free)) + " closed without touching the item.";
            if (skipped > 0) line = (line == null ? "" : line + " ") + Ui.Plural(skipped, "mesh", "meshes") + " could not be read.";
            return line;
        }

        static string Capital(string s) => string.IsNullOrEmpty(s) ? s : char.ToUpperInvariant(s[0]) + s.Substring(1);

        /// <summary>
        /// The item's meshes as triangles in the world: every drawn mesh under the item's root. No colliders. A node the
        /// part preview draws moved, such as a pulled trigger, is where it is drawn.
        /// </summary>
        internal static ItemSurface ItemSurfaceOf(HandContext ctx, out int skipped)
        {
            skipped = 0;
            var s = new ItemSurface();
            var pulled = Ui.Try(() => PartPreview.For(ctx), null);
            var root = ctx.Item != null ? ctx.Item.transform : ctx.Shapes.transform.root;
            foreach (var r in root.GetComponentsInChildren<Renderer>(false))
            {
                if (!r.enabled) continue;
                Mesh mesh = null;
                bool baked = false;
                if (r is MeshRenderer)
                {
                    var mf = r.GetComponent<MeshFilter>();
                    mesh = mf != null ? mf.sharedMesh : null;
                }
                else if (r is SkinnedMeshRenderer sm && sm.sharedMesh != null)
                {
                    mesh = new Mesh();
                    sm.BakeMesh(mesh, true);
                    baked = true;
                }
                if (mesh == null) continue;
                try
                {
                    var v = mesh.vertices;
                    var t = mesh.triangles;
                    // a baked mesh has its scale in it already
                    var m = baked ? Matrix4x4.TRS(r.transform.position, r.transform.rotation, Vector3.one) : r.transform.localToWorldMatrix;
                    if (pulled != null && pulled.TryMove(r, out var move)) m = move * m;
                    var w = new V3[v.Length];
                    for (int i = 0; i < v.Length; i++) w[i] = HandContext.V(m.MultiplyPoint3x4(v[i]));
                    for (int i = 0; i + 2 < t.Length; i += 3) s.Add(w[t[i]], w[t[i + 1]], w[t[i + 2]]);
                }
                catch (Exception) { skipped++; }
                finally { if (baked) UnityEngine.Object.DestroyImmediate(mesh); }
            }
            return s;
        }

        internal static void Mirror(HandContext ctx, bool toLeft, bool all)
        {
            if (ctx == null || !ctx.Ready) return;
            HandData.Mirror(ctx.Shapes, ctx.Grip, Editing(ctx.Shapes), toLeft, all);
            SceneView.RepaintAll();
        }
    }
}
