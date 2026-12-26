// Hand shapes in the game (docs\ITEM_PACKAGE.md, "Hand shapes"). When an item is
// built, each grab point gets blend settings of its own (a new array of alternates, each with a new blend settings
// object holding every field of the old one), so a blend set on one copy never moves another copy or the game's item.
// Each grab point the package shapes gets new HandPoseAsset objects, copies of the game's shapes with the package's
// changes made (HandChange.cs), for both hands. The game's own assets are only read.
//
// Feature Items.Hands. Probe checks, by reflection, every member used here: a game update that moves one turns the
// feature off with its name, and items are then built with the game's hands and shared blend settings, as before.
//
// Game side (v200596): GrabPoint (mainPose, alternatePoses), GrabPoint.AlternatePose (blendBehaviour, poseAsset,
// isSubpose, subposes), GrabPoint.BlendBehaviour (every field, id), HandPoseAsset (leftHandPose, rightHandPose),
// HandPose (hand, bonePositions, boneRotations, boneCount, BoneIndex, Default, CreateCopy, Valid), Input.XRHand.
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using Footlong;
using UnityEngine;
using XRHand = Footlong.Input.XRHand;

namespace TubeKit.Backend
{
    internal static class HandShapes
    {
        const BindingFlags Inst = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        static FieldInfo[] blendFields;

        internal static bool On => ItemFeatures.Hands.IsAvailable;

        // ------------------------------------------------------------------------------------------------ the probe
        /// <summary>sets Items.Hands from what this game build has (ItemsBoot)</summary>
        internal static void Boot()
        {
            string missing;
            try { missing = Probe(); }
            catch (Exception e) { missing = e.GetType().Name + ": " + e.Message; }
            if (missing == null) { ItemFeatures.Hands.SetAvailable(); return; }
            ItemFeatures.Hands.SetUnavailable("this game build has no " + missing + ", which TubeKit's hand shapes need");
            KitLog.Warning("TubeKit's hand shapes are off: " + ItemFeatures.Hands.Reason + ". Items are built with the game's hands.");
        }

        /// <summary>null when the game has every member used here, else the first one missing</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        static string Probe()
        {
            var need = new (Type type, string[] fields)[]
            {
                (typeof(GrabPoint), new[] { "mainPose", "alternatePoses" }),
                (typeof(GrabPoint.AlternatePose), new[] { "blendBehaviour", "poseAsset", "isSubpose", "subposes" }),
                (typeof(GrabPoint.BlendBehaviour), new[] { "id", "type", "value", "enabled" }),
                (typeof(HandPoseAsset), new[] { "leftHandPose", "rightHandPose" }),
                (typeof(HandPose), new[] { "hand", "bonePositions", "boneRotations", "boneCount" }),
            };
            foreach (var (type, fields) in need)
                foreach (var f in fields)
                    if (type.GetField(f, Inst | BindingFlags.Static) == null) return type.Name + "." + f;
            foreach (var m in new[] { "Default", "CreateCopy", "Valid" })
                if (typeof(HandPose).GetMethod(m, BindingFlags.Public | BindingFlags.Static) == null) return "HandPose." + m;
            if (!(typeof(HandPose).GetField("boneCount").GetValue(null) is int n) || n != HandJoints.Count) return "HandPose with " + HandJoints.Count + " joints";
            // the game's joint order is TubeKit's: HandPose.BoneIndex names each index as HandJoints.GameNames does
            for (int i = 0; i < HandJoints.Count; i++)
                if (Enum.GetName(typeof(HandPose.BoneIndex), i) != HandJoints.GameNames[i]) return "HandPose.BoneIndex." + HandJoints.GameNames[i] + " at " + i;
            blendFields = AllFields(typeof(GrabPoint.BlendBehaviour));
            return null;
        }

        static FieldInfo[] AllFields(Type t)
        {
            var list = new List<FieldInfo>();
            for (var x = t; x != null && x != typeof(object); x = x.BaseType)
                list.AddRange(x.GetFields(Inst | BindingFlags.DeclaredOnly));
            return list.ToArray();
        }

        // ------------------------------------------------------------------------------------------------ blend settings
        /// <summary>
        /// the grab point's alternates as a new array, each with a new blend settings object holding every field of the
        /// old one (its value and smoothing state too), and its own list of subposes. The shapes stay the same objects
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void OwnBlends(GrabPoint gp)
        {
            if (!On || gp == null) return;
            var src = gp.alternatePoses;
            if (src == null) return;
            var dst = new GrabPoint.AlternatePose[src.Length];
            for (int i = 0; i < src.Length; i++)
            {
                dst[i] = src[i];
                var o = src[i].blendBehaviour;
                if (o != null)
                {
                    var n = new GrabPoint.BlendBehaviour();
                    foreach (var f in blendFields) f.SetValue(n, f.GetValue(o));
                    dst[i].blendBehaviour = n;
                }
                if (src[i].subposes != null) dst[i].subposes = (int[])src[i].subposes.Clone();
            }
            gp.alternatePoses = dst;
        }

        // ------------------------------------------------------------------------------------------------ an item's grab points
        /// <summary>what one item's shaping says in the log, and which of its package's shapes found a grab point</summary>
        internal sealed class Job
        {
            internal TubeMod Mod;
            internal string What;
            internal IList<PkgHandShape> Shapes;
            internal readonly HashSet<PkgHandShape> Used = new HashSet<PkgHandShape>();

            internal void Warn(string key, string text) => Mod.Log.WarningOnce("tk-hands:" + What + ":" + key, What + ": " + text);

            /// <summary>one warning for each shape no grab point of the item took</summary>
            internal void Unused()
            {
                if (Shapes == null) return;
                foreach (var s in Shapes)
                    if (!Used.Contains(s))
                        Warn("nogp:" + s.GrabPoint, "the hand shapes for the grab point " + s.GrabPoint + " were skipped, because the item has no grab point of that name or path.");
            }
        }

        /// <summary>
        /// a grab point TubeKit made from a game item's hold (ItemBuilder.AddGrab): blend settings of its own, then the
        /// package's shapes for the grab point of that name. Never throws
        /// </summary>
        internal static void Prop(TubeMod mod, ItemSpec spec, GrabPoint gp, string name)
        {
            if (!On || gp == null) return;
            Safe.Run(mod.Log, spec.Name + ": the hand shapes of the grab point " + name, () =>
            {
                OwnBlends(gp);
                var shapes = spec.HandShapes;
                if (shapes == null || shapes.Count == 0) return;
                var job = new Job { Mod = mod, What = spec.Name, Shapes = shapes };
                var mine = new List<PkgHandShape>();
                foreach (var s in shapes) if (s.GrabPoint == name) mine.Add(s);
                if (mine.Count > 0) Shape(job, gp, name, mine);
            });
        }

        /// <summary>
        /// a template item's copy, or a round's prefab of the session, while it is off: every grab point gets blend
        /// settings of its own, and the shaped ones, found by object name or path under the root, their shapes. One
        /// warning per shape that found no grab point. Never throws
        /// </summary>
        internal static void Template(TubeMod mod, string what, GameObject root, IList<PkgHandShape> shapes)
        {
            if (!On || root == null) return;
            Safe.Run(mod.Log, what + ": the hand shapes", () =>
            {
                var job = new Job { Mod = mod, What = what, Shapes = shapes };
                foreach (var gp in root.GetComponentsInChildren<GrabPoint>(true))
                {
                    if (gp == null) continue;
                    OwnBlends(gp);
                    if (shapes == null || shapes.Count == 0) continue;
                    string path = PathOf(gp.transform, root.transform);
                    var mine = new List<PkgHandShape>();
                    foreach (var s in shapes) if (s.GrabPoint == gp.name || s.GrabPoint == path) mine.Add(s);
                    // an extra fore grip (ExtraForeGrips) takes the template's fore grip's shapes, unless shaped by its own name
                    var extra = mine.Count == 0 ? gp.GetComponent<ExtraForeGrip>() : null;
                    if (extra != null)
                    {
                        string firstPath = PathOf(gp.transform.parent, root.transform);
                        firstPath = firstPath == RootName ? extra.Of : firstPath + "/" + extra.Of;
                        foreach (var s in shapes) if (s.GrabPoint == extra.Of || s.GrabPoint == firstPath) mine.Add(s);
                    }
                    if (mine.Count > 0) Shape(job, gp, path, mine);
                }
                job.Unused();
            });
        }

        /// <summary>the name of a grab point on the item's root object, as a round has it</summary>
        internal const string RootName = "(root)";

        /// <summary>a transform's path under the root, as a hand shape names a template's grab point: "(root)" for the root</summary>
        internal static string PathOf(Transform t, Transform root)
        {
            if (t == null) return "";
            if (t == root) return RootName;
            var s = t.name;
            for (var x = t.parent; x != null && x != root; x = x.parent) s = x.name + "/" + s;
            return s;
        }

        // ------------------------------------------------------------------------------------------------ one grab point
        /// <summary>the grab point's main shape and alternates made again with the package's changes (its blend settings are its own already)</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        static void Shape(Job job, GrabPoint gp, string name, List<PkgHandShape> mine)
        {
            PkgHandShape main = null;
            foreach (var s in mine) { job.Used.Add(s); if (s.IsMain) main = s; }
            string label = job.What + " " + name;
            var gameMain = gp.mainPose;
            if (main != null)
            {
                if (gameMain == null && (Uses(main.Left, PkgHand.Game) || Uses(main.Right, PkgHand.Game)))
                    job.Warn("nomain:" + name, "the grab point " + name + " has no shape of its own in the game, so its hand shapes start from the rest shape.");
                gp.mainPose = Asset(label + " main", gameMain, main.Left, main.Right, null, null);
            }
            var alts = gp.alternatePoses ?? new GrabPoint.AlternatePose[0];
            var found = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < alts.Length; i++)
            {
                string id = alts[i].blendBehaviour != null ? alts[i].blendBehaviour.id : null;
                if (id == null) continue;
                PkgHandShape own = null;
                foreach (var s in mine) if (!s.IsMain && s.Shape == id) own = s;
                if (own != null) found.Add(id);
                // per hand: its own change, else the main shape's when the main hand starts from the game's, else the game's
                PkgHand l = own?.Left, r = own?.Right, fl = null, fr = null;
                if (l == null && main?.Left != null && main.Left.Base == PkgHand.Game) fl = main.Left;
                if (r == null && main?.Right != null && main.Right.Base == PkgHand.Game) fr = main.Right;
                if (l == null && r == null && fl == null && fr == null) continue;
                alts[i].poseAsset = Asset(label + " " + id, alts[i].poseAsset, l, r, fl, fr);
            }
            gp.alternatePoses = alts;
            foreach (var s in mine)
                if (!s.IsMain && !found.Contains(s.Shape))
                    job.Warn("noid:" + name + ":" + s.Shape, "the hand shape " + s.Shape + " of the grab point " + name + " was skipped, because the grab point has no alternate with that blend ID.");
        }

        static bool Uses(PkgHand h, string b) => h != null && h.Base == b;

        /// <summary>
        /// a new HandPoseAsset: for each hand, the hand's own change on its base, else the followed change on the game's
        /// shape, else a copy of the game's shape
        /// </summary>
        static HandPoseAsset Asset(string name, HandPoseAsset game, PkgHand left, PkgHand right, PkgHand followLeft, PkgHand followRight)
        {
            var a = ScriptableObject.CreateInstance<HandPoseAsset>();
            a.name = "TubeKit hand shape: " + name;
            a.leftHandPose = Pose(game != null ? game.leftHandPose : null, XRHand.Left, left ?? followLeft, left == null);
            a.rightHandPose = Pose(game != null ? game.rightHandPose : null, XRHand.Right, right ?? followRight, right == null);
            return a;
        }

        /// <summary>
        /// one hand: the base (the game's shape, or the rest shape for "rest" or when the game has none) with the change
        /// made. following: the change is the main shape's, made on this alternate's game shape
        /// </summary>
        static HandPose Pose(HandPose game, XRHand hand, PkgHand change, bool following)
        {
            bool rest = !HandPose.Valid(game) || (change != null && !following && change.Base == PkgHand.Rest);
            var p = rest ? HandPose.Default(hand) : HandPose.CreateCopy(game);
            p.hand = hand;
            if (change == null) return p;
            foreach (var kv in change.Joints)
            {
                int i = Array.IndexOf(HandJoints.Names, kv.Key);
                if (i < 0 || i == HandJoints.Wrist) continue;
                p.boneRotations[i] = Q(HandChange.Joint(F(p.boneRotations[i]), kv.Value));
            }
            if (change.HasWrist)
            {
                int w = HandJoints.Wrist;
                HandChange.Wrist(F(p.bonePositions[w]), F(p.boneRotations[w]), change.WristMove, change.WristTurn, out var pos, out var rot);
                p.bonePositions[w] = new Vector3(pos[0], pos[1], pos[2]);
                p.boneRotations[w] = Q(rot);
            }
            return p;
        }

        internal static float[] F(Quaternion q) => new[] { q.x, q.y, q.z, q.w };
        internal static float[] F(Vector3 v) => new[] { v.x, v.y, v.z };
        internal static Quaternion Q(float[] a) => new Quaternion(a[0], a[1], a[2], a[3]);
    }
}
