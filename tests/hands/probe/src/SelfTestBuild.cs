// Suite "build": the one write test. Whether a hand shape a mod makes in code is drawn. In the Hub a G17Gen3 is spawned
// and held still, the right hand takes its main grip and is pictured; then a new HandPoseAsset is made as a copy of the
// main grip's main shape with the index finger's three joints straightened (rotation identity: each joint in line with
// its parent), given to the spawned gun's main grip with a copy of its alternates array whose blend settings are new
// objects, the hand takes the grip again and is pictured. Then everything is put back and the made asset destroyed.
// Each hand step switches the hand on and, if the game's animator does not place it, has the probe write the blended
// shape itself, as the picture suite does (HandSession in SelfTestPosing.cs).
// Files: build_results.json (findings), build_original_from_*.png, build_own_shape_from_*.png, build_restored_from_*.png.
// Developer build only.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Footlong;
using TubeKit;
using UnityEngine;
using XRHand = Footlong.Input.XRHand;

namespace TubeKitHandProbe
{
    internal static class BuildSuite
    {
        public static IEnumerator Run(SelfTestRun run)
        {
            var rep = new Report(run, "build_results.json");
            var st = new Steps(rep);
            var steps = rep.Root.Arr("steps");
            Bench bench = null;
            run.Stage("spawning the G17Gen3", 120f);
            yield return Wait.Real(1f);
            yield return st.Co("spawning the gun", Bench.Spawn(run, rep, b => bench = b));
            var ra = Hands.Animator(XRHand.Right);
            rep.Check("the right HandAnimator is found", ra != null);
            if (bench == null || bench.Main == null || ra == null || bench.Main.mainPose == null)
            {
                if (bench != null && bench.Main != null && bench.Main.mainPose == null) rep.Check("the main grip has a main shape", false);
                bench?.Remove();
                rep.Close();
                yield break;
            }
            var main = bench.Main;
            var origAsset = main.mainPose;
            var origAlts = main.alternatePoses;
            var origNumbers = Snapshot(origAsset);
            DrawnHand drawnOrig = null, drawnBack = null;
            rep.Root["originalShape"] = origAsset.name;

            // the game's own shape, for comparison
            run.Stage("1. the game's shape", 120f);
            yield return st.Co("1. the game's shape", Posing.OnGrip(run, rep, st, bench, XRHand.Right, main, "build_original", "1. right hand on the main grip, the game's shape", steps, d => drawnOrig = d));

            // the mod's own shape
            run.Stage("2. the mod's own shape", 180f);
            HandPoseAsset made = null;
            bool swapped = false;
            HandSession session = null;
            J j2 = null;
            try
            {
                st.Do("2. making the shape", () =>
                {
                    made = ScriptableObject.CreateInstance<HandPoseAsset>();
                    made.name = "TubeKit hand probe: index straight";
                    made.leftHandPose = HandPose.CreateCopy(origAsset.leftHandPose);
                    made.rightHandPose = HandPose.CreateCopy(origAsset.rightHandPose);
                    foreach (var i in Posing.IndexJoints)
                    {
                        made.leftHandPose.boneRotations[i] = Quaternion.identity;
                        made.rightHandPose.boneRotations[i] = Quaternion.identity;
                    }
                });
                rep.Check("2. a HandPoseAsset is made in code (ScriptableObject.CreateInstance, HandPose.CreateCopy)", made != null && HandPose.Valid(made.rightHandPose) && HandPose.Valid(made.leftHandPose));
                if (made != null)
                {
                    GrabPoint.AlternatePose[] alts = null;
                    st.Do("2. copying the alternates with new blend settings", () => alts = CopyAlternates(origAlts));
                    rep.Check("2. the alternates are copied, each with a new blend settings object", alts != null && (origAlts == null || alts.Length == origAlts.Length) &&
                        (origAlts == null || Enumerable.Range(0, alts.Length).All(i => !ReferenceEquals(alts[i].blendBehaviour, origAlts[i].blendBehaviour) || origAlts[i].blendBehaviour == null)),
                        (alts?.Length ?? -1) + " alternates");
                    swapped = st.Do("2. giving the shape to the spawned gun's main grip", () =>
                    {
                        main.mainPose = made;
                        if (alts != null) main.alternatePoses = alts;
                    });
                    rep.Check("2. the main grip holds the mod's shape", main.mainPose == made);
                    var j = new J { ["step"] = "2. right hand on the main grip, the mod's own shape (index straight)", ["name"] = "build_own_shape" };
                    j2 = j;
                    steps.Add(j);
                    yield return HandSession.Begin(rep, st, "2. the mod's shape", ra, XRHand.Right, main, j, x => session = x);
                    j["state"] = st.Do("2. the state", () => Posing.State(rep, "2. the mod's shape", XRHand.Right, ra, main, true), null);
                    var drawnOwn = Posing.Drawn(ra, XRHand.Right, main);
                    if (drawnOwn != null && drawnOrig != null)
                    {
                        var straight = Posing.IndexJoints.Select(i => Hands.Angle(drawnOwn.Rot[i], Quaternion.identity)).ToList();
                        var changed = Posing.IndexJoints.Select(i => Hands.Angle(drawnOwn.Rot[i], drawnOrig.Rot[i])).ToList();
                        float tipMoved = Vector3.Distance(drawnOwn.IndexTip, drawnOrig.IndexTip) * 1000f;
                        var others = Enumerable.Range(2, 24).Where(i => !Posing.IndexJoints.Contains(i)).Select(i => Hands.Angle(drawnOwn.Rot[i], drawnOrig.Rot[i])).Max();
                        j["indexJointsFromStraightDeg"] = straight.Select(x => (object)Json.R3(x)).ToList();
                        j["indexJointsChangedDeg"] = changed.Select(x => (object)Json.R3(x)).ToList();
                        j["indexTipMovedMm"] = Json.R3(tipMoved);
                        j["otherFingerJointsChangedMaxDeg"] = Json.R3(others);
                        rep.Check("2. the drawn index finger is straight as the mod's shape says (each joint within 3 degrees)", straight.Max() < 3f, string.Join(", ", straight.Select(x => x.ToString("F2"))) + " deg");
                        rep.Check("2. the drawn index finger differs from the game's shape", changed.Max() > 5f || tipMoved > 5f, "joints " + string.Join(", ", changed.Select(x => x.ToString("F1"))) + " deg, tip moved " + tipMoved.ToString("F1") + " mm");
                        rep.Check("2. the other fingers stay as the game's shape (within 1 degree)", others < 1f, others.ToString("F2") + " deg at most");
                    }
                    st.Do("2. the blend ids on the copied alternates", () =>
                    {
                        var ids = (main.alternatePoses ?? new GrabPoint.AlternatePose[0]).Select(a => a.blendBehaviour?.id).Where(x => !string.IsNullOrEmpty(x)).Distinct().ToList();
                        j["copiedBlendIds"] = ids.Cast<object>().ToList();
                        rep.Fact("2. blend ids on the copied alternates", ids.Count + ": " + string.Join(", ", ids));
                    });
                    yield return Posing.Pictures(run, rep, bench, "build_own_shape", j);
                }
            }
            finally
            {
                if (session != null) st.Do("2. putting the hand back", () => session.End(rep, "2. the mod's shape", j2 ?? new J()));
                // put back: the game's asset and its alternates array (the very objects it had)
                if (swapped || main.mainPose != origAsset)
                {
                    main.mainPose = origAsset;
                    main.alternatePoses = origAlts;
                }
            }
            rep.Check("3. the main grip has the game's shape and alternates again", main.mainPose == origAsset && ReferenceEquals(main.alternatePoses, origAlts));
            rep.Check("3. the game's shape asset is unchanged by the copy", Same(origNumbers, Snapshot(origAsset)), "every number compared");

            // the game's shape drawn again
            run.Stage("3. the game's shape again", 120f);
            yield return st.Co("3. the game's shape again", Posing.OnGrip(run, rep, st, bench, XRHand.Right, main, "build_restored", "3. right hand on the main grip, the game's shape again", steps, d => drawnBack = d));
            if (drawnBack != null && drawnOrig != null)
            {
                float back = Enumerable.Range(2, 24).Select(i => Hands.Angle(drawnBack.Rot[i], drawnOrig.Rot[i])).Max();
                rep.Check("3. the drawn hand is the game's shape again (every finger joint within 1 degree)", back < 1f, back.ToString("F2") + " deg at most");
            }

            run.Stage("cleaning up", 60f);
            st.Do("the hand lets go", () => ra.SetGrab(null));
            if (made != null) st.Do("the made shape destroyed", () => UnityEngine.Object.Destroy(made));
            yield return Wait.Frames(2);
            var gun = bench.Gun;
            st.Do("the gun removed", () => bench.Remove());
            yield return Wait.Frames(2);
            rep.Check("the gun is gone", gun == null);
            rep.Close();
        }

        /// <summary>the alternates array copied, each with a new blend settings object holding every field of the old one</summary>
        static GrabPoint.AlternatePose[] CopyAlternates(GrabPoint.AlternatePose[] src)
        {
            if (src == null) return new GrabPoint.AlternatePose[0];
            var fields = Dumper.AllFieldsOf(typeof(GrabPoint.BlendBehaviour));
            var dst = new GrabPoint.AlternatePose[src.Length];
            for (int i = 0; i < src.Length; i++)
            {
                var o = src[i].blendBehaviour;
                GrabPoint.BlendBehaviour n = null;
                if (o != null)
                {
                    n = new GrabPoint.BlendBehaviour();
                    foreach (var f in fields) f.SetValue(n, f.GetValue(o));
                }
                dst[i] = new GrabPoint.AlternatePose
                {
                    blendBehaviour = n,
                    poseAsset = src[i].poseAsset,
                    isSubpose = src[i].isSubpose,
                    subposes = src[i].subposes != null ? (int[])src[i].subposes.Clone() : null,
                };
            }
            return dst;
        }

        static List<float> Snapshot(HandPoseAsset a)
        {
            var l = new List<float>();
            foreach (var p in new[] { a.leftHandPose, a.rightHandPose })
            {
                if (p == null) { l.Add(float.NaN); continue; }
                l.Add((int)p.hand);
                foreach (var v in p.bonePositions) { l.Add(v.x); l.Add(v.y); l.Add(v.z); }
                foreach (var q in p.boneRotations) { l.Add(q.x); l.Add(q.y); l.Add(q.z); l.Add(q.w); }
            }
            return l;
        }

        static bool Same(List<float> a, List<float> b) => a.Count == b.Count && a.Zip(b, (x, y) => x.Equals(y)).All(x => x);
    }
}
