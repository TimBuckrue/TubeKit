// What the picture and build suites share: a G17Gen3 spawned and held still in front of the player, its grips, a hand
// put on a grip by HandAnimator.SetGrab and left to settle, the state of the drawn hand, the pause, the pictures, blends
// held at a value, and the gloves switched and put back. Developer build only.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Footlong;
using Footlong.Content;
using Footlong.FirearmModules;
using TubeKit;
using UnityEngine;
using XRHand = Footlong.Input.XRHand;

namespace TubeKitHandProbe
{
    /// <summary>a G17Gen3 spawned in front of the player and held still</summary>
    internal sealed class Bench
    {
        public GameObject Gun;
        public FirearmBase Firearm;
        public GrabPoint Main;
        public Place Place;

        public static IEnumerator Spawn(SelfTestRun run, Report rep, Action<Bench> done)
        {
            var b = new Bench { Place = Place.Now() };
            var pos = b.Place.Front(0.45f, 0f, -0.3f);
            GameObject g = null;
            yield return run.Spawn(Items.Full("G17Gen3"), pos, x => g = x, 60f);
            rep.Check("a G17Gen3 is spawned in front of the player", g != null, g != null ? g.name : "the spawn failed (see the log)");
            if (g == null) { done(null); yield break; }
            b.Gun = g;
            g.transform.SetPositionAndRotation(pos, b.Place.Facing);
            Physics.SyncTransforms();
            rep.Check("the gun is held still (run.Arms.Steady)", run.Arms.Steady(g));
            yield return Wait.Real(0.5f);
            b.Firearm = g.GetComponent<FirearmBase>();
            if (b.Firearm == null) b.Firearm = g.GetComponentInChildren<FirearmBase>();
            b.Main = b.Firearm != null ? b.Firearm.mainGrip : null;
            rep.Check("the gun's main grip is found (FirearmBase.mainGrip)", b.Main != null, b.Main != null ? Paths.Of(b.Main.transform, g.transform) : "none");
            done(b);
        }

        public Vector3 Center
        {
            get
            {
                if (Gun == null) return Place.Front(0.45f, 0f, -0.3f);
                var bounds = new Bounds(Gun.transform.position, Vector3.zero);
                foreach (var r in Gun.GetComponentsInChildren<Renderer>(false)) if (r.enabled) bounds.Encapsulate(r.bounds);
                return bounds.center;
            }
        }

        /// <summary>the grab points of the gun's slide handles (CyclicBoltHandle), as the game lists them</summary>
        public List<GrabPoint> BoltHandleGrabPoints()
        {
            var list = new List<GrabPoint>();
            if (Gun == null) return list;
            foreach (var h in Gun.GetComponentsInChildren<CyclicBoltHandle>(true))
                if (R.Get(h, "grabPoints") is Array arr)
                    foreach (var el in arr)
                        if (R.GetProp(el, "GrabPoint") is GrabPoint gp && gp != null && !list.Contains(gp)) list.Add(gp);
            return list;
        }

        public string PathOf(GrabPoint gp) => gp != null && Gun != null ? Paths.Of(gp.transform, Gun.transform) : null;

        /// <summary>
        /// a grab point for the left hand that is not the main grip or the slide: the game names no off-hand grip, so it is
        /// found by its name, else the first other grab point the left hand may take, else the main grip
        /// </summary>
        public GrabPoint OffHand(out string why)
        {
            var bolt = BoltHandleGrabPoints();
            var all = Gun.GetComponentsInChildren<GrabPoint>(true);
            var cands = all.Where(g => g != Main && !bolt.Contains(g) && (g.allowHandedness & Player.Handedness.Left) != 0).ToList();
            string[] words = { "off", "support", "second", "fore", "cup", "left", "palm", "hand" };
            foreach (var w in words)
            {
                var hit = cands.FirstOrDefault(g => g.name.ToLowerInvariant().Contains(w));
                if (hit != null) { why = "named \"" + hit.name + "\" (matched \"" + w + "\") among " + cands.Count + " other grab points the left hand may take"; return hit; }
            }
            if (cands.Count > 0) { why = "no name matched: the first of " + cands.Count + " other grab points the left hand may take"; return cands[0]; }
            why = "no other grab point allows the left hand: the main grip";
            return Main;
        }

        /// <summary>the slide handle's grab point farthest back on the gun, else one named for the slide</summary>
        public GrabPoint SlideRear(out string why)
        {
            var bolt = BoltHandleGrabPoints();
            var root = Gun.transform;
            if (bolt.Count > 0)
            {
                var gp = bolt.OrderBy(g => root.InverseTransformPoint(g.transform.position).z).First();
                why = "the rearmost of " + bolt.Count + " CyclicBoltHandle grab points (" + string.Join(", ", bolt.Select(g => g.name + " z " + Json.R3(root.InverseTransformPoint(g.transform.position).z * 1000f) + " mm")) + ")";
                return gp;
            }
            var named = Gun.GetComponentsInChildren<GrabPoint>(true).FirstOrDefault(g => g.name.ToLowerInvariant().Contains("slide") || g.name.ToLowerInvariant().Contains("rear"));
            why = named != null ? "no CyclicBoltHandle grab point; named " + named.name : "none found";
            return named;
        }

        public void Remove()
        {
            if (Gun != null) UnityEngine.Object.Destroy(Gun);
            Gun = null;
        }
    }

    /// <summary>a hand put on a grip, and what is drawn</summary>
    internal static class Posing
    {
        public static readonly int[] IndexJoints = { HandPose.BoneIndices.IndexProximal, HandPose.BoneIndices.IndexIntermediate, HandPose.BoneIndices.IndexDistal };

        /// <summary>waits until the drawn bones stop moving: at least min real seconds, at most max</summary>
        public static IEnumerator Settle(HandAnimator anim, XRHand h, J j, float min = 0.5f, float max = 4f)
        {
            float r0 = Time.realtimeSinceStartup;
            Quaternion[] prevR = null;
            Vector3[] prevP = null;
            int stable = 0;
            float lastDeg = float.NaN, lastMm = float.NaN;
            while (Time.realtimeSinceStartup - r0 < max)
            {
                yield return null;
                var gl = anim != null ? anim.WearingGloves : null;
                var bones = gl != null ? gl.GetBones(h) : null;
                if (bones == null) { j["settleNote"] = "no bones to watch"; break; }
                var r = Hands.LocalRotations(bones);
                var p = Hands.LocalPositions(bones);
                if (prevR != null && prevR.Length == r.Length)
                {
                    float da = 0f, dp = 0f;
                    for (int i = 0; i < r.Length; i++)
                    {
                        da = Mathf.Max(da, Hands.Angle(prevR[i], r[i]));
                        dp = Mathf.Max(dp, (prevP[i] - p[i]).magnitude * 1000f);
                    }
                    lastDeg = da;
                    lastMm = dp;
                    if (Time.realtimeSinceStartup - r0 >= min && da < 0.05f && dp < 0.02f) stable++;
                    else stable = 0;
                    if (stable >= 10) break;
                }
                prevR = r;
                prevP = p;
            }
            j["settled"] = stable >= 10;
            j["settleSeconds"] = Json.R3(Time.realtimeSinceStartup - r0);
            j["lastFrameMotionDeg"] = Json.R3(lastDeg);
            j["lastFrameMotionMm"] = Json.R3(lastMm);
        }

        /// <summary>the game pauses itself when its window loses focus, and the pause clears the hands' grabs. The probe has no unpause of its own to call</summary>
        public static IEnumerator Unpaused(Report rep, string step, J j)
        {
            j["pausedAtPictures"] = Pause.IsPaused;
            if (!Pause.IsPaused) yield break;
            rep.Fact(step + ": the game is paused at the pictures", "waiting up to 10 s for TubeKit's run to take the pause off");
            float r0 = Time.realtimeSinceStartup;
            while (Pause.IsPaused && Time.realtimeSinceStartup - r0 < 10f) yield return null;
            j["pausedAfterWait"] = Pause.IsPaused;
            rep.Check(step + ": the game is not paused for the pictures", !Pause.IsPaused, Pause.IsPaused
                ? "blocker: still paused after 10 s. TubeKit's test calls have no unpause; the run takes the pause off only when the game paused for lost focus. The pictures are taken paused"
                : "TubeKit took the pause off after " + Json.R3(Time.realtimeSinceStartup - r0) + " s");
        }

        /// <summary>puts the hand back on the grip when something cleared it (the pause does)</summary>
        public static bool Ensure(Report rep, string step, HandAnimator anim, GrabPoint gp, J j)
        {
            if (anim == null || anim.GrabbingPoint == gp) return false;
            rep.Fact(step + ": the hand's grab was cleared", "now " + (anim.GrabbingPoint != null ? anim.GrabbingPoint.name : "null") + (Pause.IsPaused ? ", the game is paused" : "") + "; SetGrab again");
            j["grabClearedAndSetAgain"] = true;
            anim.SetGrab(gp);
            return true;
        }

        /// <summary>the drawn hand: glove root, renderers, the wrist against the grab point, the head camera's mask</summary>
        public static J State(Report rep, string step, XRHand h, HandAnimator anim, GrabPoint gp, bool check)
        {
            var j = new J();
            var cam = Hands.HeadCamera();
            int mask = cam != null ? cam.cullingMask : ~0;
            j["paused"] = Pause.IsPaused;
            j["grabbingTheGrabPoint"] = anim != null && gp != null && anim.GrabbingPoint == gp;
            var gl = anim != null ? anim.WearingGloves : null;
            j["gloves"] = gl != null ? gl.GetType().Name + " " + gl.name : null;
            var root = gl != null ? gl.GetRoot(h) : null;
            j["rootActive"] = root != null && root.activeInHierarchy;
            j["rootLayer"] = root != null ? root.layer + " " + LayerMask.LayerToName(root.layer) : null;
            bool rootInMask = root != null && (mask & (1 << root.layer)) != 0;
            j["rootLayerInHeadCameraMask"] = rootInMask;
            var rl = j.Arr("renderers");
            Transform wrist = gl != null ? gl.GetBone(h, HandPose.BoneIndices.Wrist) : null;
            int enabled = 0, visible = 0, inMask = 0, boundsHoldWrist = 0;
            if (root != null)
                foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                {
                    bool on = r.enabled && r.gameObject.activeInHierarchy;
                    bool im = (mask & (1 << r.gameObject.layer)) != 0;
                    bool holds = wrist != null && r.bounds.Contains(wrist.position);
                    if (on) enabled++;
                    if (r.isVisible) visible++;
                    if (im) inMask++;
                    if (holds) boundsHoldWrist++;
                    rl.Add(new J
                    {
                        ["path"] = Paths.Of(r.transform, root.transform), ["enabled"] = r.enabled, ["activeInHierarchy"] = r.gameObject.activeInHierarchy,
                        ["isVisible"] = r.isVisible, ["layer"] = r.gameObject.layer + " " + LayerMask.LayerToName(r.gameObject.layer), ["inHeadCameraMask"] = im,
                        ["boundsCenter"] = Json.V(r.bounds.center), ["boundsSize"] = Json.V(r.bounds.size), ["boundsHoldTheWrist"] = holds,
                        ["updateWhenOffscreen"] = r is SkinnedMeshRenderer s ? (object)s.updateWhenOffscreen : null,
                    });
                }
            if (wrist != null && gp != null)
            {
                float d = Vector3.Distance(wrist.position, gp.transform.position);
                j["wristWorld"] = Json.V(wrist.position);
                j["wristToGrabPointCm"] = Json.R3(d * 100f);
                try
                {
                    var bp = gp.ReadBlendedPose(h);
                    if (HandPose.Valid(bp))
                    {
                        var expected = gp.transform.TransformPoint(bp.bonePositions[1]);
                        j["wristToBlendedShapeWristMm"] = Json.R3(Vector3.Distance(wrist.position, expected) * 1000f);
                    }
                }
                catch (Exception e) { j["blendedPoseError"] = e.GetType().Name + ": " + e.Message; }
            }
            if (anim != null) j["animatorWorld"] = Json.V(anim.transform.position);
            if (check)
            {
                rep.Check(step + ": the hand's grab is the grip", anim != null && anim.GrabbingPoint == gp, anim != null && anim.GrabbingPoint != null ? anim.GrabbingPoint.name : "null");
                rep.Check(step + ": the glove root is active", root != null && root.activeInHierarchy, (string)j["rootLayer"] ?? "no root");
                rep.Check(step + ": a hand renderer is on", enabled > 0, enabled + " of " + rl.Count);
                rep.Check(step + ": the head camera's culling mask (the pictures') shows the hands' layer", rootInMask && inMask > 0,
                    "mask " + mask + ", root layer " + j["rootLayer"] + ", renderers in the mask " + inMask + " of " + rl.Count);
                rep.Check(step + ": the wrist is drawn at the grab point's shape (within 5 mm)", j["wristToBlendedShapeWristMm"] is float w && w < 5f,
                    "wrist to the blended shape's wrist " + j["wristToBlendedShapeWristMm"] + " mm, to the grab point " + j["wristToGrabPointCm"] + " cm, animator at " + Json.Write(j["animatorWorld"]).Trim());
                rep.Check(step + ": the renderers' bounds hold the wrist (not culled by stale bounds)", boundsHoldWrist > 0, boundsHoldWrist + " of " + rl.Count);
                rep.Fact(step + ": renderers visible to a camera last frame", visible + " of " + rl.Count);
            }
            return j;
        }

        /// <summary>two pictures of the gun, from its right and from its left</summary>
        public static IEnumerator Pictures(SelfTestRun run, Report rep, Bench bench, string name, J j)
        {
            var c = bench.Center;
            var p = bench.Place;
            var pics = j.Arr("pictures");
            foreach (var side in new[] { 1f, -1f })
            {
                string n = name + (side > 0 ? "_from_right" : "_from_left");
                var from = c + p.Right * (0.42f * side) + Vector3.up * 0.10f - p.Fwd * 0.12f;
                yield return run.Picture(n, from, c, 40f);
                pics.Add(new J { ["file"] = run.Suite + "_" + n + ".png", ["brightness"] = run.LastPictureBrightness });
                rep.Check(name + ": the picture " + n + " was taken", run.LastPictureBrightness >= 0f, "brightness " + run.LastPictureBrightness);
            }
        }

        /// <summary>whether the drawn wrist sits at the blended shape's wrist in the grab point's frame, within 5 mm</summary>
        public static bool WristAtShape(HandAnimator anim, XRHand h, GrabPoint gp, out float mm)
        {
            mm = float.NaN;
            var gl = anim != null ? anim.WearingGloves : null;
            var wrist = gl != null ? gl.GetBone(h, HandPose.BoneIndices.Wrist) : null;
            if (wrist == null || gp == null) return false;
            var bp = gp.ReadBlendedPose(h);
            if (!HandPose.Valid(bp)) return false;
            mm = Vector3.Distance(wrist.position, gp.transform.TransformPoint(bp.bonePositions[1])) * 1000f;
            return mm < 5f;
        }

        /// <summary>the drawn bones of a hand, for comparing steps: local rotations, and the index tip in the grab point's frame</summary>
        public static DrawnHand Drawn(HandAnimator anim, XRHand h, GrabPoint gp)
        {
            var gl = anim != null ? anim.WearingGloves : null;
            var bones = gl != null ? gl.GetBones(h) : null;
            if (bones == null || bones.Length != 26 || bones[HandPose.BoneIndices.IndexTip] == null) return null;
            var tip = bones[HandPose.BoneIndices.IndexTip].position;
            return new DrawnHand { Rot = Hands.LocalRotations(bones), IndexTip = gp != null ? gp.transform.InverseTransformPoint(tip) : tip };
        }

        /// <summary>
        /// a hand put on a grip, settled, read, and pictured, as one named step. The hand is switched on for the step
        /// and the game's animator shapes it; when the animator does not place it, the probe writes the shape itself
        /// (see HandSession). Everything is put back at the end of the step. snap gets the drawn hand before that
        /// </summary>
        public static IEnumerator OnGrip(SelfTestRun run, Report rep, Steps st, Bench bench, XRHand h, GrabPoint gp, string name, string title, List<object> steps, Action<DrawnHand> snap = null)
        {
            var j = new J { ["step"] = title, ["name"] = name, ["hand"] = h.ToString(), ["grabPoint"] = bench.PathOf(gp) };
            steps.Add(j);
            var anim = Hands.Animator(h);
            if (anim == null || gp == null)
            {
                rep.Check(title + ": the hand and the grip are there", false, (anim == null ? "no HandAnimator" : "") + (gp == null ? " no grab point" : ""));
                yield break;
            }
            HandSession s = null;
            try
            {
                yield return HandSession.Begin(rep, st, title, anim, h, gp, j, x => s = x);
                j["before"] = st.Do(title + ": the state", () => State(rep, title, h, anim, gp, true), null);
                yield return Pictures(run, rep, bench, name, j);
                j["after"] = st.Do(title + ": the state after the pictures", () => State(rep, title + " (after the pictures)", h, anim, gp, false), null);
                if (j["after"] is J a && a["renderers"] is List<object> rl)
                    rep.Check(title + ": a hand renderer was drawn by a camera (isVisible after the pictures)", rl.Cast<J>().Any(x => true.Equals(x["isVisible"])), rl.Count + " renderers");
                if (snap != null) snap(Drawn(anim, h, gp));
            }
            finally
            {
                if (s != null) st.Do(title + ": putting the hand back", () => s.End(rep, title, j));
            }
            rep.Save();
        }
    }

    internal sealed class DrawnHand
    {
        public Quaternion[] Rot;
        public Vector3 IndexTip;
    }

    /// <summary>
    /// the objects between a glove root and the scene root that are switched off (on the desktop, with no headset, the
    /// controller objects the hand animators sit under), switched on for a step and off again after it
    /// </summary>
    internal sealed class HandWake
    {
        readonly List<GameObject> switchedOn = new List<GameObject>();

        public static HandWake Wake(Report rep, string title, Transform from, J j)
        {
            var w = new HandWake();
            var off = new List<GameObject>();
            for (var t = from; t != null; t = t.parent)
                if (!t.gameObject.activeSelf) off.Add(t.gameObject);
            off.Reverse();
            j["switchedOff"] = off.Select(g => (object)new J
            {
                ["path"] = Paths.Full(g.transform),
                ["components"] = g.GetComponents<Component>().Where(c => c != null && !(c is Transform)).Select(c => (object)c.GetType().FullName).ToList(),
            }).ToList();
            foreach (var g in off)
            {
                g.SetActive(true);
                w.switchedOn.Add(g);
            }
            if (off.Count > 0)
                rep.Fact(title + ": switched on for the step", string.Join(", ", off.Select(g => Paths.Full(g.transform) + " [" + string.Join(" ", g.GetComponents<Component>().Where(c => c != null && !(c is Transform)).Select(c => c.GetType().Name)) + "]")));
            return w;
        }

        /// <summary>the switched-on objects that something switched off again</summary>
        public List<string> TurnedOffAgain() => switchedOn.Where(g => g != null && !g.activeSelf).Select(g => Paths.Full(g.transform)).ToList();

        public int Count => switchedOn.Count;

        public void Restore()
        {
            for (int i = switchedOn.Count - 1; i >= 0; i--)
                if (switchedOn[i] != null) switchedOn[i].SetActive(false);
            switchedOn.Clear();
        }
    }

    /// <summary>
    /// the fallback when the game's HandAnimator does not run: every frame, before the cameras draw, the probe calls the
    /// game's own GrabPoint.UpdateBlendedPose and ReadBlendedPose and writes the shape to the glove's bones: the wrist from
    /// the shape in the grab point's frame, every other bone as its local pose. Pose modifiers are not applied. When the
    /// glove root still sits under a switched-off object, it is moved under a holder of the probe's for the step
    /// </summary>
    internal sealed class ShapeWriter
    {
        XRHand hand;
        public GrabPoint Grip;
        Gloves gloves;
        GameObject root, holder;
        Transform oldParent;
        Vector3 oldPos, oldScale;
        Quaternion oldRot;
        bool oldActive, moved;
        int lastBlendFrame = -1;
        public int Writes;
        public string Error;

        public static ShapeWriter Start(HandAnimator anim, XRHand h, GrabPoint gp, J j)
        {
            var w = new ShapeWriter { hand = h, Grip = gp, gloves = anim.WearingGloves };
            w.root = w.gloves != null ? w.gloves.GetRoot(h) : null;
            if (w.root != null && !w.root.activeInHierarchy)
            {
                var t = w.root.transform;
                w.oldParent = t.parent;
                w.oldPos = t.localPosition;
                w.oldRot = t.localRotation;
                w.oldScale = t.localScale;
                w.oldActive = w.root.activeSelf;
                w.holder = new GameObject("TubeKit hand probe holder");
                w.holder.transform.SetPositionAndRotation(anim.transform.position, anim.transform.rotation);
                t.SetParent(w.holder.transform, false);
                w.root.SetActive(true);
                w.moved = true;
            }
            j["writerMovedTheGloveRoot"] = w.moved;
            Application.onBeforeRender += w.Tick;
            UnityEngine.Rendering.RenderPipelineManager.beginContextRendering += w.OnRender;
            w.Tick();
            return w;
        }

        void OnRender(UnityEngine.Rendering.ScriptableRenderContext ctx, List<Camera> cams) => Tick();

        void Tick()
        {
            try
            {
                if (Grip == null || gloves == null) return;
                if (lastBlendFrame != Time.frameCount)
                {
                    lastBlendFrame = Time.frameCount;
                    Grip.UpdateBlendedPose(hand, Time.unscaledDeltaTime);
                }
                var p = Grip.ReadBlendedPose(hand);
                var bones = gloves.GetBones(hand);
                if (!HandPose.Valid(p) || bones == null || bones.Length != 26) return;
                var g = Grip.transform;
                for (int i = 0; i < 26; i++)
                {
                    if (bones[i] == null) continue;
                    if (i == HandPose.BoneIndices.Wrist) bones[i].SetPositionAndRotation(g.TransformPoint(p.bonePositions[i]), g.rotation * p.boneRotations[i]);
                    else bones[i].SetLocalPositionAndRotation(p.bonePositions[i], p.boneRotations[i]);
                }
                Writes++;
            }
            catch (Exception e)
            {
                Error = e.GetType().Name + ": " + e.Message;
                Stop();
            }
        }

        public void Stop()
        {
            Application.onBeforeRender -= Tick;
            UnityEngine.Rendering.RenderPipelineManager.beginContextRendering -= OnRender;
            if (moved && root != null)
            {
                root.transform.SetParent(oldParent, false);
                root.transform.localPosition = oldPos;
                root.transform.localRotation = oldRot;
                root.transform.localScale = oldScale;
                root.SetActive(oldActive);
            }
            moved = false;
            if (holder != null) UnityEngine.Object.Destroy(holder);
            holder = null;
        }
    }

    /// <summary>
    /// a hand on a grip for one step: what was switched off is switched on, the grab is set, and the game's animator is
    /// left to shape the hand. When the wrist is not at the shape after that, the ShapeWriter takes over and the results
    /// say the animator was bypassed. End puts back the grab, the writer, and the switched-off objects
    /// </summary>
    internal sealed class HandSession
    {
        public HandAnimator Anim;
        public XRHand Hand;
        public GrabPoint Grip;
        public HandWake Wake;
        public ShapeWriter Writer;
        GrabPoint grabBefore;

        public bool Bypassed => Writer != null;

        public static IEnumerator Begin(Report rep, Steps st, string title, HandAnimator anim, XRHand h, GrabPoint gp, J j, Action<HandSession> done)
        {
            var s = new HandSession { Anim = anim, Hand = h, Grip = gp, grabBefore = anim.GrabbingPoint };
            done(s);
            var gl = anim.WearingGloves;
            var from = gl != null && gl.GetRoot(h) != null ? gl.GetRoot(h).transform : anim.transform;
            s.Wake = st.Do(title + ": switching on the hand", () => HandWake.Wake(rep, title, from, j), null);
            j["animatorActiveAfterSwitchOn"] = anim.isActiveAndEnabled;
            rep.Check(title + ": the hand animator is active for the step (what was switched off is on)", anim.isActiveAndEnabled,
                (s.Wake?.Count ?? 0) + " objects switched on; the animator " + (anim.isActiveAndEnabled ? "runs" : "is still off"));
            yield return null;   // the animator's Start runs before its first Update
            st.Do(title + ": SetGrab", () => anim.SetGrab(gp));
            rep.Check(title + ": SetGrab takes the grip", anim.GrabbingPoint == gp, anim.MimicPlayer ? "the animator mimics the player: SetGrab does nothing" : "");
            yield return Posing.Settle(anim, h, j);
            yield return Posing.Unpaused(rep, title, j);
            if (Posing.Ensure(rep, title, anim, gp, j)) yield return Posing.Settle(anim, h, j.Obj("settleAgain"));
            var again = s.Wake != null ? s.Wake.TurnedOffAgain() : new List<string>();
            j["switchedOffAgainByTheGame"] = again.Cast<object>().ToList();
            if (again.Count > 0) rep.Fact(title + ": the game switched these off again during the step", string.Join(", ", again));

            bool byGame = Posing.WristAtShape(anim, h, gp, out float mm);
            j["animatorPlacesTheHand"] = byGame;
            j["animatorWristToShapeMm"] = Json.R3(mm);
            rep.Check(title + ": the game's own HandAnimator puts the hand on the grip (wrist within 5 mm of the shape)", byGame,
                "wrist to the shape's wrist " + Json.R3(mm) + " mm; animator active " + anim.isActiveAndEnabled + ", glove root active " + (gl != null && gl.GetRoot(h) != null && gl.GetRoot(h).activeInHierarchy));
            if (!byGame && gl != null)
            {
                s.Writer = st.Do(title + ": the probe writes the shape", () => ShapeWriter.Start(anim, h, gp, j), null);
                j["animatorBypassed"] = s.Writer != null;
                if (s.Writer != null)
                {
                    rep.Fact(title + ": THE GAME'S HAND ANIMATOR WAS BYPASSED",
                        "the probe calls GrabPoint.UpdateBlendedPose and ReadBlendedPose each frame and writes the shape to the glove's bones itself, the wrist placed from the shape in the grab point's frame; the pictures below show the game's shape numbers, not the game's animator at work");
                    yield return Posing.Settle(anim, h, j.Obj("settleWritten"));
                    j["writerWrites"] = s.Writer.Writes;
                    j["writerError"] = s.Writer.Error;
                    rep.Check(title + ": the probe's writer runs", s.Writer.Writes > 0 && s.Writer.Error == null, s.Writer.Writes + " writes" + (s.Writer.Error != null ? ", " + s.Writer.Error : ""));
                }
            }
            else j["animatorBypassed"] = false;
        }

        /// <summary>puts back the writer, the grab as it was before the step, and the switched-off objects</summary>
        public void End(Report rep, string title, J j)
        {
            if (Writer != null) { Writer.Stop(); j["writerWritesTotal"] = Writer.Writes; }
            Writer = null;
            if (Anim != null && Anim.GrabbingPoint != grabBefore) Anim.SetGrab(grabBefore);
            Wake?.Restore();
            j["putBack"] = true;
        }
    }

    /// <summary>
    /// alternates of a grab point held at a value. The game's own code sets some blends every frame (the trigger's
    /// TRIGGER_TOUCH and TRIGGER_PRESS go back to 0 while no hand holds the gun), so the held ones get another id while
    /// held, which that code no longer finds, and an InputKey type becomes Custom. Release puts back the id, the type,
    /// and the value
    /// </summary>
    internal sealed class BlendHold
    {
        readonly List<(GrabPoint.BlendBehaviour bb, string id, GrabPoint.BlendBehaviour.BlendTypes type, float value)> saved =
            new List<(GrabPoint.BlendBehaviour, string, GrabPoint.BlendBehaviour.BlendTypes, float)>();

        public int Count => saved.Count;

        public static BlendHold Hold(GrabPoint gp, string[] ids, float value)
        {
            var h = new BlendHold();
            foreach (var a in gp.alternatePoses ?? new GrabPoint.AlternatePose[0])
            {
                var bb = a.blendBehaviour;
                if (bb == null || !ids.Contains(bb.id)) continue;
                h.saved.Add((bb, bb.id, bb.type, bb.value));
                bb.id = bb.id + " (held by the hand probe)";
                bb.type = GrabPoint.BlendBehaviour.BlendTypes.Custom;
                bb.value = value;
            }
            return h;
        }

        public void Release()
        {
            foreach (var s in saved)
            {
                s.bb.id = s.id;
                s.bb.type = s.type;
                s.bb.value = s.value;
            }
            saved.Clear();
        }
    }

    /// <summary>the player's gloves switched by the game's own GloveSwitcher, and put back from the glove slots</summary>
    internal static class GloveSwap
    {
        public static void Restore(Report rep, GloveSwitcher sw)
        {
            if (sw == null) return;
            var m = R.Method(typeof(GloveSwitcher), "UpdateGlovesFromSlot");
            if (m != null)
            {
                m.Invoke(sw, null);
                rep.Fact("the gloves put back", "GloveSwitcher.UpdateGlovesFromSlot, as the glove slots say");
            }
            else
            {
                sw.SetGlove(null, Player.Handedness.Both);
                rep.Fact("the gloves put back", "GloveSwitcher.SetGlove(null, Both): the default gloves");
            }
        }

        /// <summary>the first glove item whose worn prefab loads, or null</summary>
        public static ItemWearableDef FirstGloveItem(out string id)
        {
            id = null;
            foreach (var d in ItemDb.GetItemsWithProperty<ItemWearableDef>())
            {
                ItemWearableDef w = null;
                try { w = d.GetProperty<ItemWearableDef>(); } catch (Exception) { }
                if (w == null || w.slot != ItemWearableDef.Slot.Gloves || w.gloveWornPrefab == null || string.IsNullOrEmpty(w.gloveWornPrefab.AssetGuid)) continue;
                id = Items.Id(d);
                return w;
            }
            return null;
        }
    }
}
