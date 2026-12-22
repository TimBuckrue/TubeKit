// Suite "shapes": the hand shapes the game's items use. Five items' prefabs are loaded as the game loads them
// (ItemDef.Prefab.GetHandle) and read where they are, never instantiated. For every GrabPoint: its path, its transform in
// the root's frame, every serialized field, and every shape it refers to (the main shape and each alternate, with the
// blend settings and the subpose links) with all numbers for both hands. Per shape: each bone's length against the
// rest length, and the left hand against the mirrored right hand by the game's own mirror rule
// (HandAnimator.MimicPlayerHand: position x negated, rotation y and z negated).
// Files: shapes_results.json (findings), shapes_<item>.json per item, shapes_assets.json (each distinct shape asset
// with its users and numbers). They hold the game's numbers: they stay in the run's output folder, never in TubeKit.
// Developer build only.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Footlong;
using Footlong.Content;
using TubeKit;
using UnityEngine;
using XRHand = Footlong.Input.XRHand;

namespace TubeKitHandProbe
{
    internal static class ShapesSuite
    {
        static readonly string[] Ids = { "G17Gen3", "M4A1", "GPistol_9mm_17rd_Magazine", "Round_9x19mm_FMJ_115gr", "Laser_Nstar" };

        sealed class AssetUse
        {
            public HandPoseAsset Asset;
            public readonly List<object> Users = new List<object>();
            public J Numbers;
        }

        public static IEnumerator Run(SelfTestRun run)
        {
            var rep = new Report(run, "shapes_results.json");
            var st = new Steps(rep);
            var assets = new Dictionary<HandPoseAsset, AssetUse>(RefEq<HandPoseAsset>.I);

            run.Stage("the rest shapes", 30f);
            st.Do("the rest shapes mirrored", () =>
            {
                var rest = new J
                {
                    ["left"] = Hands.Pose(HandPose.Default(XRHand.Left)),
                    ["right"] = Hands.Pose(HandPose.Default(XRHand.Right)),
                    ["mirror"] = Mirror(HandPose.Default(XRHand.Left), HandPose.Default(XRHand.Right)),
                };
                rep.Root["rest"] = rest;
                var m = (J)rest["mirror"];
                rep.Fact("the rest shapes: left against the mirrored right", $"fingers {m["maxFingerPosMm"]} mm, {m["maxFingerAngleDeg"]} deg; palm {m["palmPosMm"]} mm, {m["palmAngleDeg"]} deg");
            });

            foreach (var id in Ids)
            {
                run.Stage("the grab points of " + id, 240f);
                yield return st.Co("the grab points of " + id, One(run, rep, st, id, assets));
                rep.Save();
                yield return null;
            }

            run.Stage("the distinct shapes", 120f);
            st.Do("shapes_assets.json", () =>
            {
                var list = assets.Values.OrderByDescending(a => a.Users.Count).ThenBy(a => a.Asset != null ? a.Asset.name : "").Select(a => (object)new J
                {
                    ["asset"] = a.Asset != null ? a.Asset.name : null, ["instanceId"] = a.Asset != null ? a.Asset.GetInstanceID() : 0,
                    ["users"] = a.Users.Count, ["usedBy"] = a.Users, ["numbers"] = a.Numbers,
                }).ToList();
                Report.WriteFile(run, "shapes_assets.json", new J { ["distinct"] = list.Count, ["assets"] = list });
                rep.Root["distinctAssets"] = list.Count;
                rep.Fact("distinct hand shape assets over the five items", list.Count + "; shared by more than one grab point or role: " + assets.Values.Count(a => a.Users.Count > 1));
                int worstLen = 0, mirrored = 0, notMirrored = 0;
                foreach (var a in assets.Values)
                {
                    var n = a.Numbers;
                    if (n == null) continue;
                    if (n["mirror"] is J m && m["maxFingerAngleDeg"] is float fa)
                    {
                        if (fa < 1f) mirrored++;
                        else notMirrored++;
                    }
                    foreach (var side in new[] { "left", "right" })
                        if (n[side] is J s && s["maxLengthDiffMm"] is float ld && ld > 1f) worstLen++;
                }
                rep.Fact("shapes whose left hand is the mirrored right hand (fingers within 1 degree)", mirrored + " yes, " + notMirrored + " no");
                rep.Fact("hand shapes with a bone length more than 1 mm off the rest length", worstLen.ToString());
            });
            rep.Close();
        }

        static IEnumerator One(SelfTestRun run, Report rep, Steps st, string id, Dictionary<HandPoseAsset, AssetUse> assets)
        {
            var def = Items.Find(id);
            rep.Check(id + ": in the content tables", def != null, Items.Full(id));
            if (def == null) yield break;
            ObjectHandle<GameObject> handle = st.Do("loading the prefab of " + id, () => def.Prefab.GetHandle(), null);
            if (handle == null || handle.Object == null)
            {
                rep.Check(id + ": its prefab loads", false, "no prefab");
                yield break;
            }
            var file = new J { ["requested"] = id, ["id"] = Items.Id(def), ["prefab"] = handle.Object.name };
            try
            {
                var root = handle.Object.transform;
                var gps = handle.Object.GetComponentsInChildren<GrabPoint>(true);
                rep.Check(id + ": has grab points", gps.Length > 0, gps.Length + " grab points");
                var list = file.Arr("grabPoints");
                FirearmBase fb = handle.Object.GetComponent<FirearmBase>();
                file["mainGrip"] = fb != null && fb.mainGrip != null ? Paths.Of(fb.mainGrip.transform, root) : null;
                int shapes = 0, alternates = 0;
                foreach (var gp in gps)
                {
                    var e = new J
                    {
                        ["path"] = Paths.Of(gp.transform, root), ["activeSelf"] = gp.gameObject.activeSelf, ["enabled"] = gp.enabled,
                        ["isMainGrip"] = fb != null && fb.mainGrip == gp,
                        ["posInRoot"] = Json.V(root.InverseTransformPoint(gp.transform.position)),
                        ["rotInRoot"] = Json.Q(Quaternion.Inverse(root.rotation) * gp.transform.rotation),
                        ["eulerInRoot"] = Json.V((Quaternion.Inverse(root.rotation) * gp.transform.rotation).eulerAngles),
                        ["lossyScale"] = Json.V(gp.transform.lossyScale),
                    };
                    list.Add(e);
                    st.Do(id + ": the fields of " + e["path"], () => e["fields"] = Dumper.Fields(gp, root));
                    st.Do(id + ": the shapes of " + e["path"], () =>
                    {
                        e["mainPose"] = Shape(gp.mainPose, id + " " + e["path"] + " main", assets);
                        if (gp.mainPose != null) shapes++;
                        var alts = e.Arr("alternatePoses");
                        var arr = gp.alternatePoses ?? new GrabPoint.AlternatePose[0];
                        for (int i = 0; i < arr.Length; i++)
                        {
                            var a = arr[i];
                            var bb = a.blendBehaviour;
                            alternates++;
                            alts.Add(new J
                            {
                                ["index"] = i,
                                ["blend"] = bb == null ? null : new J
                                {
                                    ["enabled"] = bb.enabled, ["id"] = bb.id, ["handedness"] = bb.handedness.ToString(), ["type"] = bb.type.ToString(),
                                    ["inputKey"] = bb.inputKey.ToString(), ["value"] = bb.value, ["influence"] = bb.influence, ["smoothing"] = bb.smoothing,
                                    ["holdPoseInfluence"] = bb.holdPoseInfluence, ["holdPoseSmoothing"] = bb.holdPoseSmoothing, ["enableMask"] = bb.enableMask,
                                    ["mask"] = new J { ["palm"] = bb.mask.palm, ["thumb"] = bb.mask.thumb, ["index"] = bb.mask.index, ["middle"] = bb.mask.middle, ["ring"] = bb.mask.ring, ["pinky"] = bb.mask.pinky },
                                },
                                ["isSubpose"] = a.isSubpose,
                                ["subposes"] = (a.subposes ?? new int[0]).Select(k => (object)new J { ["index"] = k, ["id"] = k >= 0 && k < arr.Length && arr[k].blendBehaviour != null ? arr[k].blendBehaviour.id : "(out of range)" }).ToList(),
                                ["shape"] = Shape(a.poseAsset, id + " " + e["path"] + " alternate " + i + " " + (bb != null ? bb.id : "?"), assets),
                            });
                        }
                    });
                }
                file["shapesReferenced"] = shapes + alternates;
                rep.Fact(id + ": grab points and shapes", gps.Length + " grab points, " + shapes + " main shapes, " + alternates + " alternates; ids: " +
                    string.Join(", ", gps.SelectMany(g => (g.alternatePoses ?? new GrabPoint.AlternatePose[0]).Select(a => a.blendBehaviour != null ? a.blendBehaviour.id : "?")).Distinct()));
            }
            finally { handle.Release(); }
            Report.WriteFile(run, "shapes_" + id + ".json", file);
            yield return null;
        }

        /// <summary>a shape referred to by a grab point: its numbers and their analysis, kept once per asset with its users</summary>
        static J Shape(HandPoseAsset asset, string user, Dictionary<HandPoseAsset, AssetUse> assets)
        {
            if (asset == null) return null;
            if (!assets.TryGetValue(asset, out var use))
            {
                use = new AssetUse { Asset = asset };
                use.Numbers = Numbers(asset);
                assets[asset] = use;
            }
            use.Users.Add(user);
            return new J { ["asset"] = asset.name, ["instanceId"] = asset.GetInstanceID(), ["numbers"] = use.Numbers };
        }

        static J Numbers(HandPoseAsset a)
        {
            var j = new J
            {
                ["left"] = Analyse(a.leftHandPose, XRHand.Left),
                ["right"] = Analyse(a.rightHandPose, XRHand.Right),
            };
            if (HandPose.Valid(a.leftHandPose) && HandPose.Valid(a.rightHandPose)) j["mirror"] = Mirror(a.leftHandPose, a.rightHandPose);
            return j;
        }

        static J Analyse(HandPose p, XRHand expected)
        {
            var j = Hands.Pose(p);
            if (j == null) return null;
            j["handFieldAsExpected"] = p.hand == expected;
            if (!HandPose.Valid(p)) return j;
            var rp = Hands.RestPositions(expected);
            float max = 0f;
            string maxBone = null;
            var bones = (List<object>)j["bones"];
            for (int i = 0; i < 26; i++)
            {
                var e = (J)bones[i];
                if (i == HandPose.BoneIndices.Wrist)
                {
                    e["wristFromGrabPointMm"] = Json.R3(p.bonePositions[i].magnitude * 1000f);
                    continue;
                }
                float len = p.bonePositions[i].magnitude * 1000f, rest = rp[i].magnitude * 1000f;
                e["lengthMm"] = Json.R3(len);
                e["restLengthMm"] = Json.R3(rest);
                e["lengthDiffMm"] = Json.R3(len - rest);
                if (Mathf.Abs(len - rest) > max) { max = Mathf.Abs(len - rest); maxBone = Hands.BoneName(i); }
            }
            j["maxLengthDiffMm"] = Json.R3(max);
            j["maxLengthDiffBone"] = maxBone;
            j["wristPos"] = Json.V(p.bonePositions[1]);
            j["wristRot"] = Json.Q(p.boneRotations[1]);
            return j;
        }

        /// <summary>the left hand against the mirrored right hand, bone by bone</summary>
        static J Mirror(HandPose l, HandPose r)
        {
            var j = new J();
            float fp = 0f, fa = 0f;
            string fpb = null, fab = null;
            var per = j.Arr("bones");
            for (int i = 0; i < 26; i++)
            {
                float dp = (l.bonePositions[i] - Hands.Mirror(r.bonePositions[i])).magnitude * 1000f;
                float da = Hands.Angle(l.boneRotations[i], Hands.Mirror(r.boneRotations[i]));
                per.Add(new object[] { Hands.BoneName(i), Json.R3(dp), Json.R3(da) });
                if (i == HandPose.BoneIndices.Wrist) { j["wristPosMm"] = Json.R3(dp); j["wristAngleDeg"] = Json.R3(da); continue; }
                if (i == HandPose.BoneIndices.Palm) { j["palmPosMm"] = Json.R3(dp); j["palmAngleDeg"] = Json.R3(da); continue; }
                if (dp > fp) { fp = dp; fpb = Hands.BoneName(i); }
                if (da > fa) { fa = da; fab = Hands.BoneName(i); }
            }
            j["maxFingerPosMm"] = Json.R3(fp);
            j["maxFingerPosBone"] = fpb;
            j["maxFingerAngleDeg"] = Json.R3(fa);
            j["maxFingerAngleBone"] = fab;
            j["bonesColumns"] = "bone, position difference mm, angle difference deg";
            return j;
        }
    }
}
