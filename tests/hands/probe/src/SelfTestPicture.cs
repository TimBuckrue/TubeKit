// Suite "picture": whether a hand put on a grip by code is drawn, in the Hub where the self-test starts. A G17Gen3 is
// spawned in front of the player and held still; the right hand's HandAnimator takes the main grip by SetGrab, and two
// pictures are taken; the trigger blends are held at 1 and pictured; the left hand takes an off-hand grip, then the
// slide's rear grab point; then the other glove look on the main grip (the default gloves an empty slot binds, or a
// glove item when the default is worn), and the right hand with its Gloves unbound. Each step logs the glove root, the
// renderers, the wrist against the grab point, the head camera's mask, and the pause.
// On the desktop the game leaves the hand animators under switched-off controller objects, so each step switches on
// what was off, lets the game's animator shape the hand, and only when the animator still does not place it writes the
// blended shape to the bones itself (HandSession in SelfTestPosing.cs; the results say "bypassed"). Each step puts the
// grab, the bones' writer, and the switched-off objects back at its end.
// Files: picture_results.json (findings and steps[]), picture_<step>_from_right.png and _from_left.png.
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
    internal static class PictureSuite
    {
        static readonly string[] TriggerIds = { "TRIGGER_TOUCH", "TRIGGER_PRESS" };

        public static IEnumerator Run(SelfTestRun run)
        {
            var rep = new Report(run, "picture_results.json");
            var st = new Steps(rep);
            var steps = rep.Root.Arr("steps");
            Bench bench = null;
            GloveSwitcher sw = null;
            bool glovesChanged = false;
            run.Stage("spawning the G17Gen3", 120f);
            yield return Wait.Real(1f);
            rep.Root["scene"] = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
            var cam = Hands.HeadCamera();
            rep.Root["headCameraMask"] = cam != null ? (object)cam.cullingMask : null;
            rep.Root["headCameraLayers"] = cam != null ? RigSuite.Layers(cam.cullingMask) : null;
            yield return st.Co("spawning the gun", Bench.Spawn(run, rep, b => bench = b));
            var ra = Hands.Animator(XRHand.Right);
            var la = Hands.Animator(XRHand.Left);
            rep.Check("both HandAnimators are found", ra != null && la != null);
            rep.Check("the HandAnimators do not mimic the player (else SetGrab does nothing)", ra != null && !ra.MimicPlayer && la != null && !la.MimicPlayer);
            if (bench == null || bench.Main == null || ra == null || la == null)
            {
                bench?.Remove();
                rep.Close();
                yield break;
            }
            st.Do("the main grip's alternates", () => rep.Root["mainGripAlternates"] = (bench.Main.alternatePoses ?? new GrabPoint.AlternatePose[0])
                .Select(a => (object)(a.blendBehaviour != null ? a.blendBehaviour.id + " " + a.blendBehaviour.type + (a.isSubpose ? " (subpose)" : "") : "?")).ToList());

            // 1. the right hand on the main grip
            run.Stage("1. right hand on the main grip", 120f);
            yield return st.Co("1. right hand on the main grip", Posing.OnGrip(run, rep, st, bench, XRHand.Right, bench.Main, "1_right_main", "1. right hand on the main grip", steps));

            // 2. the trigger blends at 1
            run.Stage("2. right hand, trigger blends at 1", 120f);
            yield return st.Co("2. right hand, trigger blends at 1", Trigger(run, rep, st, bench, ra, steps));

            // 3. the left hand on an off-hand grip, the right still on the main grip
            run.Stage("3. left hand on the off-hand grip", 120f);
            GrabPoint off = null;
            string offWhy = null;
            st.Do("finding the off-hand grip", () => off = bench.OffHand(out offWhy));
            rep.Fact("3. the off-hand grip", (bench.PathOf(off) ?? "none") + ": " + offWhy);
            yield return st.Co("3. left hand on the off-hand grip", Posing.OnGrip(run, rep, st, bench, XRHand.Left, off, "3_left_offhand", "3. left hand on the off-hand grip", steps));

            // 4. the left hand on the slide's rear grab point
            run.Stage("4. left hand on the slide's rear grab point", 120f);
            GrabPoint slide = null;
            string slideWhy = null;
            st.Do("finding the slide's rear grab point", () => slide = bench.SlideRear(out slideWhy));
            rep.Fact("4. the slide's rear grab point", (bench.PathOf(slide) ?? "none") + ": " + slideWhy);
            yield return st.Co("4. left hand on the slide's rear grab point", Posing.OnGrip(run, rep, st, bench, XRHand.Left, slide, "4_left_slide", "4. left hand on the slide's rear grab point", steps));
            st.Do("4. the left hand let go", () => la.SetGrab(null));

            // 5. the other glove look on the main grip
            run.Stage("5. the main grip with the other glove look", 180f);
            st.Do("5. the player's GloveSwitcher", () => sw = Hands.Switcher(out _));
            rep.Check("5. the player's GloveSwitcher is found (the game's way to change the drawn gloves)", sw != null);
            if (sw != null)
            {
                var dflt = R.Get(sw, "defaultGloves") as Gloves;
                var worn = ra.WearingGloves;
                var wornType = worn != null ? worn.GetType() : null;
                var wornName = worn != null ? worn.name : null;
                bool wearingDefault = worn != null && worn == dflt;
                rep.Fact("5. the right hand wears", worn == null ? "nothing" : (wearingDefault ? "the default gloves (no glove item: the bare-hand look) " : "a glove item's gloves ") + worn.GetType().Name + " " + worn.name);
                if (!wearingDefault)
                {
                    bool ok = st.Do("5. SetGlove(null, Both): the default gloves", () => sw.SetGlove(null, Player.Handedness.Both));
                    glovesChanged = true;
                    rep.Check("5. the default gloves are bound after SetGlove(null)", ok && ra.WearingGloves == dflt && dflt != null, ra.WearingGloves != null ? ra.WearingGloves.name : "none");
                    yield return st.Co("5. right hand on the main grip, default gloves", Posing.OnGrip(run, rep, st, bench, XRHand.Right, bench.Main, "5_right_main_default_gloves", "5. right hand on the main grip, default gloves (no glove item)", steps));
                }
                else
                {
                    rep.Fact("5. the bare-hand look", "the default gloves are worn already: steps 1 to 4 show the hand an empty glove slot gives");
                    string gid = null;
                    var gdef = st.Do("5. the first glove item", () => GloveSwap.FirstGloveItem(out gid), null);
                    rep.Check("5. a glove item with a worn prefab is found", gdef != null, gid ?? "none");
                    if (gdef != null)
                    {
                        bool ok = st.Do("5. SetGlove(" + gid + ", Both)", () => sw.SetGlove(gdef, Player.Handedness.Both));
                        glovesChanged = true;
                        rep.Check("5. the glove item's gloves are bound after SetGlove", ok && ra.WearingGloves != null && ra.WearingGloves != dflt, ra.WearingGloves != null ? ra.WearingGloves.GetType().Name + " " + ra.WearingGloves.name : "none");
                        yield return st.Co("5. right hand on the main grip, a glove item", Posing.OnGrip(run, rep, st, bench, XRHand.Right, bench.Main, "5_right_main_glove_item", "5. right hand on the main grip, glove item " + gid, steps));
                    }
                }
                if (glovesChanged)
                {
                    st.Do("5. the gloves put back", () => GloveSwap.Restore(rep, sw));
                    glovesChanged = false;
                    yield return Wait.Frames(2);
                    // a glove item's gloves are destroyed when they come off and made again from the prefab when they go
                    // back on, so the same look is a new object of the same type and name
                    var now = ra.WearingGloves;
                    bool back = now != null && now.GetType() == wornType && now.name == wornName;
                    rep.Check("5. the gloves are back as they were", back, now != null ? now.GetType().Name + " " + now.name : "none");
                }
            }

            // 6. the right hand with its Gloves unbound: whether anything draws a hand without a Gloves object
            run.Stage("6. right hand with its Gloves unbound", 120f);
            yield return st.Co("6. right hand with its Gloves unbound", Unbound(run, rep, st, bench, ra, steps));

            // clean up
            run.Stage("cleaning up", 60f);
            st.Do("the hands let go", () => { ra.SetGrab(null); la.SetGrab(null); });
            if (glovesChanged) st.Do("the gloves put back", () => GloveSwap.Restore(rep, sw));
            yield return Wait.Frames(2);
            var gun = bench.Gun;
            st.Do("the gun removed", () => bench.Remove());
            yield return Wait.Frames(2);
            rep.Check("the gun is gone", gun == null);
            rep.Close();
        }

        static IEnumerator Trigger(SelfTestRun run, Report rep, Steps st, Bench bench, HandAnimator ra, List<object> steps)
        {
            var main = bench.Main;
            var j = new J { ["step"] = "2. right hand on the main grip, trigger blends at 1", ["name"] = "2_right_trigger" };
            steps.Add(j);
            var have = TriggerIds.Where(id => main.TryGetPoseBlending(id, out _)).ToList();
            j["triggerIdsOnTheMainGrip"] = have.Cast<object>().ToList();
            rep.Check("2. the main grip has the fire control's trigger blends (TRIGGER_TOUCH, TRIGGER_PRESS)", have.Count == TriggerIds.Length, string.Join(", ", have));
            if (have.Count == 0) yield break;
            HandSession s = null;
            BlendHold hold = null;
            try
            {
                // the hand on the grip with the blends as the game leaves them, the same way as step 1
                yield return HandSession.Begin(rep, st, "2. trigger", ra, XRHand.Right, main, j, x => s = x);
                var bones = ra.WearingGloves != null ? ra.WearingGloves.GetBones(XRHand.Right) : null;
                var before = Hands.LocalRotations(bones);

                // first as the game's own code would: SetPoseBlending, then see whether the value stays
                st.Do("2. SetPoseBlending(..., 1)", () => { foreach (var id in have) main.SetPoseBlending(id, 1f); });
                yield return Wait.Frames(5);
                var stays = new J();
                foreach (var id in have) { main.TryGetPoseBlending(id, out float v); stays[id] = v; }
                j["valueFiveFramesAfterSetPoseBlending"] = stays;
                bool kept = have.All(id => stays[id] is float v && v > 0.99f);
                rep.Fact("2. SetPoseBlending(trigger ids, 1) five frames later", kept ? "kept at 1" : "put back by the game's code: " + string.Join(", ", have.Select(id => id + " " + stays[id])));

                // then held: the game's code cannot reset them
                st.Do("2. holding the trigger blends at 1", () => hold = BlendHold.Hold(main, have.ToArray(), 1f));
                j["heldAlternates"] = hold?.Count ?? 0;
                yield return Posing.Settle(ra, XRHand.Right, j.Obj("settleHeld"));
                j["state"] = st.Do("2. the state", () => Posing.State(rep, "2. trigger blends at 1", XRHand.Right, ra, main, true), null);
                bones = ra.WearingGloves != null ? ra.WearingGloves.GetBones(XRHand.Right) : null;
                var after = Hands.LocalRotations(bones);
                if (before.Length == 26 && after.Length == 26)
                {
                    var moved = Posing.IndexJoints.Select(i => Hands.Angle(before[i], after[i])).ToList();
                    j["indexJointsMovedDeg"] = moved.Select(x => (object)Json.R3(x)).ToList();
                    float most = 0f;
                    for (int i = 0; i < 26; i++) most = Mathf.Max(most, Hands.Angle(before[i], after[i]));
                    j["mostAnyBoneMovedDeg"] = Json.R3(most);
                    rep.Check("2. the trigger blends move the drawn index finger (more than 5 degrees at a joint)", moved.Max() > 5f,
                        "index joints " + string.Join(", ", moved.Select(x => x.ToString("F1"))) + " deg; most of any bone " + most.ToString("F1") + " deg");
                }
                yield return Posing.Pictures(run, rep, bench, "2_right_trigger", j);
            }
            finally
            {
                hold?.Release();
                if (s != null) st.Do("2. putting the hand back", () => s.End(rep, "2. trigger", j));
            }
            rep.Check("2. the trigger blends' ids are put back", have.All(id => main.TryGetPoseBlending(id, out _)));
            rep.Save();
        }

        static IEnumerator Unbound(SelfTestRun run, Report rep, Steps st, Bench bench, HandAnimator ra, List<object> steps)
        {
            var j = new J { ["step"] = "6. right hand on the main grip with its Gloves unbound", ["name"] = "6_right_unbound" };
            steps.Add(j);
            var gl = ra.WearingGloves;
            if (gl == null) { rep.Fact("6. unbound", "the right hand wears no gloves already"); yield break; }
            // switched on as in the other steps, so "nothing drawn" means no Gloves object and not a switched-off hand
            var wake = st.Do("6. switching on the hand", () => HandWake.Wake(rep, "6. unbound", gl.GetRoot(XRHand.Right) != null ? gl.GetRoot(XRHand.Right).transform : ra.transform, j), null);
            var grabBefore = ra.GrabbingPoint;
            if (ra.GrabbingPoint != bench.Main) st.Do("6. SetGrab", () => ra.SetGrab(bench.Main));
            bool ok = st.Do("6. HandAnimator.Unbind", () => ra.Unbind(gl));
            try
            {
                rep.Check("6. HandAnimator.Unbind leaves the hand with no gloves", ok && ra.WearingGloves == null, ra.WearingGloves != null ? ra.WearingGloves.name : "none");
                yield return Wait.Real(0.5f);
                var root = gl.GetRoot(XRHand.Right);
                j["unboundRootActive"] = root != null && root.activeInHierarchy;
                var anyDrawn = new List<object>();
                foreach (var r in ra.GetComponentsInChildren<Renderer>(true))
                    anyDrawn.Add(Paths.Of(r.transform, ra.transform) + (r.enabled && r.gameObject.activeInHierarchy ? " on" : " off"));
                j["renderersUnderTheAnimator"] = anyDrawn;
                rep.Fact("6. renderers under the right HandAnimator with no gloves bound", anyDrawn.Count == 0 ? "none: no hand is drawn without a Gloves object" : string.Join(", ", anyDrawn));
                yield return Posing.Pictures(run, rep, bench, "6_right_unbound", j);
            }
            finally
            {
                if (ra.WearingGloves == null) st.Do("6. HandAnimator.Bind back", () => ra.Bind(gl));
                st.Do("6. putting the hand back", () => { if (ra.GrabbingPoint != grabBefore) ra.SetGrab(grabBefore); wake?.Restore(); });
            }
            rep.Check("6. the gloves are bound again", ra.WearingGloves == gl);
            rep.Save();
        }
    }
}
