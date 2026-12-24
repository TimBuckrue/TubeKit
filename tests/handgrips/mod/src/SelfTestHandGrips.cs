// Suites "hand-grips" and "hand-palm": a grip moved to the hand (TubeKit for Unity's Move Grip to Hand), and a palmed
// magazine where the hand tool draws it (Palmed Magazine). This file is left out of a release build.
//
// hand-grips. The game holds an item at its grab point, so the hand belongs where the grip's hold puts it: the drawn
// wrist, in the grab point's frame, where the game item's own shape has it. Each check reads the hand on the grip with
// run.Hands and compares its wrist with the same grip of the game item the grip comes from, within 10 mm:
//   - TestBullpup, an M4A1 whose fore grip a Fore Grip point moves 30 cm back, as a bullpup's: the grab point is
//     30 cm back of the game M4A1's, and the hand is at its hold there,
//   - TestBullpupFloat, the same distance made by moving the hand in its shape and not by a point: the hand is 300 mm
//     off the hold, so the check above would catch a grip that was not moved,
//   - TestForegrip, a vertical foregrip that copies the game's, on the bottom rail of a game M4A1: the hand on it is at
//     the hold of the game's foregrip, and its grip sits where the game's foregrip has its grip, from the attach point.
//     Pictured from the right, and from below on its side (a side view from the left looks into the cuff). Where the
//     fingers close (the middle between the palm and the four fingers' middle joints) is checked against the game's
//     foregrip's. Its grip is turned as the game's foregrip turns its own (340, 0, 180): a copied hold brings no turn.
//   - TestMug, the mug of item-grab-points.md with its grip where the page puts it, copying the game's coffee mug's
//     hold, turned as the game's: where the fingers close, against the game's coffee mug's from its grip, and inside the
//     handle's loop. Every grab point's place and turn goes to the log.
//
// hand-palm. Two TestPalmMag (a magazine on the G17's) palmed by the game itself: the right hand takes the first by
// its transition grab, as a player does, the game's InitiateMagPalm moves that hand onto the palm grip (_MagPalm_Grab)
// and puts the second in the same hand, and the game moves the second where its palming points say, while the hand
// holds grip and trigger (a patch of the game's Input for the right hand, this suite only). An exception of the game's
// calls is logged with its stack. The second magazine's root, in the first one's frame, is checked against the rule the
// hand tool draws it by: the palming component's frame times the first one's secondary point times the inverse of the
// second one's reference point, times the frame's inverse (within 2 mm and 1 degree). What stops the palming is one
// failed check that names it.
using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using Footlong;
using HarmonyLib;
using TubeKit;
using UnityEngine;
using GameInput = Footlong.Input;

namespace TubeKitHandGripsTest
{
    public partial class HandGripsTestMod
    {
        partial void AddSuites()
        {
            Mod.SelfTest.Suite("hand-grips", HandGripsSuite.Run, new SelfTestOptions { TimeLimitSeconds = 900f });
            Mod.SelfTest.Suite("hand-palm", HandPalmSuite.Run, new SelfTestOptions { TimeLimitSeconds = 600f });
            Mod.SelfTest.Suite("hand-sheet-turn", HandSheetTurnSuite.Run, new SelfTestOptions { TimeLimitSeconds = 600f });
        }
    }

    internal static class HandGripsSuite
    {
        internal const string Base = "extref://footlong.base/";
        const string M4 = "M4A1", Vert = "Foregrip_KVertForegrip", Picatinny = "extref://footlong.base/1913Rail";
        const string Handguard = "_HandguardGrab";
        const float WithinMm = 10f;

        internal static string Id(string id)
        {
            if (id.StartsWith("LootItem_", StringComparison.Ordinal)) return Base + "Item/" + id;      // the game's loot items are under Item/
            var it = HandGripsTestMod.I.Package.Item(id);
            return it != null ? it.ContentId : Base + id;
        }

        public static IEnumerator Run(SelfTestRun run)
        {
            run.Stage("the Hub", 60f);
            yield return run.WaitGame(1f);
            var place = Place.Now();
            yield return run.Guard("the bullpup", Bullpup(run, place));
            yield return run.Guard("the foregrip", ForegripPart(run, place));
            yield return run.Guard("a mug's handle", HandlePart(run, place));
        }

        // ------------------------------------------------------------------------------------------------ the bullpup
        static IEnumerator Bullpup(SelfTestRun run, Place place)
        {
            run.Stage("a fore grip moved 30 cm back", 300f);
            GameObject control = null, moved = null, floating = null;
            yield return Spawn(run, M4, place, 0.95f, 0f, g => control = g);
            yield return Spawn(run, "TestBullpup", place, 0.45f, 0f, g => moved = g);
            yield return Spawn(run, "TestBullpupFloat", place, 0.45f, 0.6f, g => floating = g);
            if (!run.Check("the game's M4A1 and the two bullpups spawned", control != null && moved != null && floating != null)) { Remove(control, moved, floating); yield break; }

            var gc = Grab(control, Handguard);
            var gm = Grab(moved, Handguard);
            if (run.Check("each has its fore grip, " + Handguard, gc != null && gm != null))
            {
                var want = Local(control, gc) + new Vector3(0f, 0f, -0.3f);
                float off = (Local(moved, gm) - want).magnitude * 1000f;
                run.Check("TestBullpup: the Fore Grip point puts the fore grip 30 cm back of the game M4A1's (within 1 mm)", off < 1f, $"{off:F2} mm from there");
            }

            HandReading c = null, m = null, f = null;
            yield return Read(run, control, Handguard, "the control on M4A1", r => c = r);
            yield return Read(run, moved, Handguard, "TestBullpup", r => m = r, "bullpup_right");
            yield return Read(run, floating, Handguard, "TestBullpupFloat", r => f = r);
            if (c != null && m != null)
            {
                float mm = (m.WristPosition - c.WristPosition).magnitude * 1000f;
                run.Check($"TestBullpup: the hand's wrist is at the moved grip's hold, as on the game's M4A1 (within {WithinMm:F0} mm)", mm < WithinMm, $"{mm:F1} mm off");
            }
            else run.Check("TestBullpup: the hand was read beside the control", false);
            if (c != null && f != null)
            {
                float mm = (f.WristPosition - c.WristPosition).magnitude * 1000f;
                run.Check("TestBullpupFloat, the control: a hand moved 30 cm in its shape is that far off its grip's hold (more than 250 mm)", mm > 250f, $"{mm:F1} mm off");
            }
            else run.Check("TestBullpupFloat: the hand was read beside the control", false);
            Remove(control, moved, floating);
            yield return run.WaitGame(0.3f);
        }

        // ------------------------------------------------------------------------------------------------ the foregrip
        static IEnumerator ForegripPart(SelfTestRun run, Place place)
        {
            run.Stage("a foregrip on a rail", 300f);
            GameObject gun = null, grip = null, control = null;
            yield return Spawn(run, M4, place, 0.45f, 0f, g => gun = g);
            yield return Spawn(run, "TestForegrip", place, 0.45f, 0.5f, g => grip = g, false);
            yield return Spawn(run, Vert, place, 0.95f, 0.5f, g => control = g);
            if (!run.Check("a game M4A1, the test foregrip, and the game's vertical foregrip spawned", gun != null && grip != null && control != null)) { Remove(gun, grip, control); yield break; }

            var att = grip.GetComponent<Attachment>();
            var mount = BottomRail(gun);
            bool on = false;
            if (att != null && mount != null)
            {
                var mt = mount.transform;
                var rb = grip.GetComponent<Rigidbody>();
                grip.transform.SetPositionAndRotation(mt.position + mt.up * 0.003f, mt.rotation);
                if (rb != null) { rb.position = grip.transform.position; rb.rotation = grip.transform.rotation; }
                Physics.SyncTransforms();
                try { on = att.TryAttach(mount); } catch (Exception e) { run.Log("TestForegrip: TryAttach: " + e.Message); }
                yield return null;
                yield return null;
            }
            run.Check("TestForegrip: goes on a rail of the game's M4A1", on && att.Attached,
                      att == null ? "no attachment" : mount == null ? "the M4A1 has no Picatinny rail" : $"TryAttach {on}, attached {att.Attached}, rail {mount.name}");

            HandReading c = null, m = null;
            yield return Read(run, control, null, "the control on " + Vert, r => c = r);
            yield return Read(run, grip, "Grip", "TestForegrip on the rail", r => m = r, "foregrip_right", HandSide.Right);
            // where the grip sits on the foregrip: its grab point against its attach point, beside the game's foregrip's
            var mine = InAttachFrame(grip, Grab(grip, "Grip"));
            var game = InAttachFrame(control, control.GetComponentsInChildren<GrabPoint>(true).FirstOrDefault(g => g != null && g.mainPose != null));
            if (mine.HasValue && game.HasValue)
            {
                float off = (mine.Value - game.Value).magnitude * 1000f;
                run.Check("TestForegrip: its grip sits where the game's foregrip has its grip, from the rail (within 10 mm)", off < 10f,
                          $"{off:F1} mm apart: the test foregrip's at {mine.Value.ToString("F4")}, the game's at {game.Value.ToString("F4")}, each from its attach point");
            }
            else run.Check("TestForegrip: both grips were found with their attach points", false, $"test foregrip {mine.HasValue}, game's {game.HasValue}");
            yield return Below(run, grip, "foregrip_below");

            // where the fingers close, against the post (Body: along +y from the attach point, 10 cm, 28 mm thick), and
            // the game's foregrip's own, against its grip point, for the log
            Vector3? cm = null, cc = null;
            yield return Closure(run, grip, "Grip", "TestForegrip", x => cm = x);
            yield return Closure(run, control, null, Vert, x => cc = x);
            if (cm.HasValue && cc.HasValue)
            {
                var v = cm.Value;
                float off = (v - cc.Value).magnitude * 1000f;
                bool down = v.y > 0f && v.y < 0.1f;
                run.Check("TestForegrip: the fingers close down the post, where they close on the game's foregrip (within 5 mm)", off < 5f && down,
                          $"{off:F1} mm from the game's; the fingers' middle at {v.ToString("F4")} in the foregrip's frame, the game's at {cc.Value.ToString("F4")} (the post: y 0 to 0.1)");
            }
            else run.Check("TestForegrip: the fingers were read on both foregrips", false, $"test foregrip {cm.HasValue}, game's {cc.HasValue}");
            if (c != null && m != null)
            {
                float mm = (m.WristPosition - c.WristPosition).magnitude * 1000f;
                run.Check($"TestForegrip: the hand's wrist is at the grip's hold, as on the game's foregrip (within {WithinMm:F0} mm)", mm < WithinMm, $"{mm:F1} mm off");
            }
            else run.Check("TestForegrip: the hand was read beside the control", false);
            if (att != null && att.Attached)
            {
                try { att.Detach(); } catch (Exception e) { run.Log("TestForegrip: Detach: " + e.Message); }
                yield return null;
            }
            Remove(gun, grip, control);
            yield return run.WaitGame(0.3f);
        }

        // ------------------------------------------------------------------------------------------------ a mug's handle
        /// <summary>
        /// item-grab-points.md's mug (the docs model's numbers: a cup 8 cm across and 9.5 cm tall, its handle half a ring of
        /// radius 2.5 cm about (-0.04, 0.05, 0), 12 mm thick), its grip where the page puts it: Copy From LootItem_CoffeeMug,
        /// on the handle's outer middle, turned (270, 90, 0) as the game's coffee mug turns its own. Where the fingers close,
        /// against the game's coffee mug's from its grip, and inside the handle's loop. Pictures from the handle's side
        /// </summary>
        static IEnumerator HandlePart(SelfTestRun run, Place place)
        {
            run.Stage("a mug's handle", 300f);
            GameObject mug = null, control = null;
            yield return Spawn(run, "TestMug", place, 0.45f, 0f, g => mug = g);
            yield return Spawn(run, "LootItem_CoffeeMug", place, 0.95f, 0.4f, g => control = g);
            if (!run.Check("the test mug and the game's coffee mug spawned", mug != null && control != null)) { Remove(mug, control); yield break; }
            Vector3? g0 = null, c = null;
            yield return Closure(run, control, null, "LootItem_CoffeeMug", x => g0 = x, "mug_game", HandSide.Left);
            yield return Closure(run, mug, "Grip", "TestMug", x => c = x, "mug", HandSide.Left);
            var gpGame = control.GetComponentsInChildren<GrabPoint>(true).FirstOrDefault(g => g != null && g.mainPose != null);
            var gpMine = Grab(mug, "Grip");
            if (g0.HasValue && c.HasValue && gpGame != null && gpMine != null)
            {
                var game = g0.Value - Frame(control).inverse.MultiplyPoint3x4(gpGame.transform.position);
                var mine = c.Value - Frame(mug).inverse.MultiplyPoint3x4(gpMine.transform.position);
                float off = (mine - game).magnitude * 1000f;
                run.Check("TestMug: the fingers close where they close on the game's coffee mug, from the grip (within 5 mm)", off < 5f,
                          $"{off:F1} mm apart: {mine.ToString("F4")} from the test mug's grip, {game.ToString("F4")} from the game's, each in its mug's frame");
                var v = c.Value;
                bool inside = v.x > -0.065f && v.x < -0.04f && v.y > 0.025f && v.y < 0.075f && Mathf.Abs(v.z) < 0.03f;
                run.Check("TestMug: the fingers close through the handle, their middle inside its loop", inside,
                          $"the fingers' middle at {v.ToString("F4")} in the mug's frame (the loop: x -0.065 to -0.04, y 0.025 to 0.075, z within 0.03)");
            }
            else run.Check("TestMug: the fingers were read on both mugs", false, $"test mug {c.HasValue}, game's {g0.HasValue}");
            Remove(mug, control);
            yield return run.WaitGame(0.3f);
        }

        /// <summary>
        /// the right hand shown on a grab point and where its fingers close: the middle between the palm and the middle joints
        /// of the four fingers, in the item's frame (an attachment's: its attach point's). Logged with the grab point's place
        /// and turn in that frame, the middle in the grab point's frame, and the item's drawn bounds. Pictured from the right
        /// when named
        /// </summary>
        static IEnumerator Closure(SelfTestRun run, GameObject item, string grabPoint, string label, Action<Vector3?> done, string picture = null,
                                       HandSide view = HandSide.Right)
        {
            bool shown = false;
            yield return run.Hands.Show(item, grabPoint, HandSide.Right, ok => shown = ok);
            Vector3? result = null;
            if (shown)
            {
                var player = Singleton<Player>.I;
                var ih = player != null ? player.GetInteractionHand(GameInput.XRHand.Right) : null;
                var gl = ih != null && ih.animator != null ? ih.animator.WearingGloves : null;
                var b = gl != null ? gl.GetBones(GameInput.XRHand.Right) : null;
                var gp = grabPoint == null ? item.GetComponentsInChildren<GrabPoint>(true).FirstOrDefault(g => g != null && g.mainPose != null) : Grab(item, grabPoint);
                if (b != null && b.Length == 26 && gp != null)
                {
                    var fingers = (b[8].position + b[13].position + b[18].position + b[23].position) * 0.25f;
                    var mid = (b[0].position + fingers) * 0.5f;
                    var frame = Frame(item);
                    var inv = frame.inverse;
                    result = inv.MultiplyPoint3x4(mid);
                    var gpLocal = inv * Matrix4x4.TRS(gp.transform.position, gp.transform.rotation, Vector3.one);
                    var r = item.GetComponentsInChildren<Renderer>(false).Where(x => x.enabled && !(x is SkinnedMeshRenderer)).ToArray();
                    string bounds = "none";
                    if (r.Length > 0)
                    {
                        var bb = new Bounds(inv.MultiplyPoint3x4(r[0].bounds.center), Vector3.zero);
                        foreach (var x in r)
                            for (int k = 0; k < 8; k++)
                            {
                                var e = x.bounds.extents;
                                bb.Encapsulate(inv.MultiplyPoint3x4(x.bounds.center + Vector3.Scale(e, new Vector3((k & 1) == 0 ? -1 : 1, (k & 2) == 0 ? -1 : 1, (k & 4) == 0 ? -1 : 1))));
                            }
                        bounds = bb.min.ToString("F4") + " to " + bb.max.ToString("F4");
                    }
                    run.Log($"hand-grips: {label}: grab point {gp.name} at {gpLocal.GetColumn(3).ToString("F4")} turned {gpLocal.rotation.eulerAngles.ToString("F1")} in the item's frame; "
                            + $"the fingers' middle at {result.Value.ToString("F4")} in the item's frame and at {gp.transform.InverseTransformPoint(mid).ToString("F4")} in the grab point's; "
                            + $"the wrist at {gp.transform.InverseTransformPoint(b[1].position).ToString("F4")} in the grab point's; the item draws {bounds}");
                }
                else run.Log("hand-grips: " + label + ": the drawn bones or the grab point were not found");
                if (picture != null)
                {
                    bool seen = false;
                    string n = picture + "_from_" + view.ToString().ToLowerInvariant();
                    yield return run.Hands.Picture(n, view, ok => seen = ok);
                    run.Check("picture " + n + ": the wrist and the index fingertip are in it, with nothing of the level in front of them", seen,
                              seen ? "" : "the camera on the item's " + view.ToString().ToLowerInvariant() + " side: the line Hands.Picture: " + n + " just above says why");
                }
            }
            else run.Check(label + ", right hand: the hand is on the grab point at its shape", false);
            run.Hands.Clear();
            done(result);
        }

        /// <summary>the frame places are read in: an attachment's attach point, else the item's root</summary>
        static Matrix4x4 Frame(GameObject item)
        {
            var root = Matrix4x4.TRS(item.transform.position, item.transform.rotation, Vector3.one);
            var att = item.GetComponentInChildren<Attachment>(true);
            if (att == null || att.AttachPoints == null || att.AttachPoints.Length == 0) return root;
            var ap = att.AttachPoints[0].Point;
            return Matrix4x4.TRS(att.transform.position, att.transform.rotation, Vector3.one) * Matrix4x4.TRS(ap.localPosition, ap.localRotation, Vector3.one);
        }

        // ------------------------------------------------------------------------------------------------ helpers
        static GrabPoint Grab(GameObject item, string name) =>
            item == null ? null : item.GetComponentsInChildren<GrabPoint>(true).FirstOrDefault(g => g != null && g.name == name);

        /// <summary>a grab point's place in its item's root frame</summary>
        static Vector3 Local(GameObject item, GrabPoint gp) => item.transform.InverseTransformPoint(gp.transform.position);

        /// <summary>a grab point's place in its attachment's attach point frame, or null</summary>
        static Vector3? InAttachFrame(GameObject item, GrabPoint gp)
        {
            var att = item != null ? item.GetComponentInChildren<Attachment>(true) : null;
            if (att == null || gp == null || att.AttachPoints == null || att.AttachPoints.Length == 0) return null;
            var ap = att.AttachPoints[0].Point;
            var apW = Matrix4x4.TRS(att.transform.position, att.transform.rotation, Vector3.one) * Matrix4x4.TRS(ap.localPosition, ap.localRotation, Vector3.one);
            return apW.inverse.MultiplyPoint3x4(gp.transform.position);
        }

        /// <summary>
        /// a picture of the attached foregrip from below and ahead on its side, toward its middle, the hand shown on it:
        /// the side views look along the hand into its cuff
        /// </summary>
        static IEnumerator Below(SelfTestRun run, GameObject item, string name)
        {
            bool shown = false;
            yield return run.Hands.Show(item, "Grip", HandSide.Right, ok => shown = ok);
            var r = item.GetComponentsInChildren<Renderer>(false).Where(x => x.enabled).ToArray();
            if (!shown || r.Length == 0) { run.Check("picture " + name + " taken", false, shown ? "the foregrip draws nothing" : "the hand was not shown"); run.Hands.Clear(); yield break; }
            var b = r[0].bounds;
            foreach (var x in r) b.Encapsulate(x.bounds);
            // the world's down, not the foregrip's: on a bottom rail the foregrip hangs upside down
            var fwd = Vector3.ProjectOnPlane(item.transform.forward, Vector3.up).normalized;
            if (fwd.sqrMagnitude < 0.5f) fwd = Vector3.forward;
            var side = Vector3.Cross(Vector3.up, fwd);
            var at = b.center;
            var from = at + Vector3.down * 0.28f - side * 0.22f + fwd * 0.15f;
            yield return run.Picture(name, from, at, 40f);
            run.Check("picture " + name + " is not black", run.LastPictureBrightness > 5f, "brightness " + run.LastPictureBrightness.ToString("F1"));
            run.Hands.Clear();
        }

        static AttachmentMount BottomRail(GameObject gun)
        {
            var rails = gun.GetComponentsInChildren<AttachmentMount>(true)
                .Where(m => m.Mounts.Any(x => x.IsRail && x.MountType != null && x.MountType.RefId.RefId == Picatinny)).ToList();
            return rails.FirstOrDefault(m => m.name.IndexOf("Bottom", StringComparison.OrdinalIgnoreCase) >= 0) ?? rails.FirstOrDefault();
        }

        /// <summary>the right hand shown on a grab point, read, pictured from both sides when named, and taken away</summary>
        internal static IEnumerator Read(SelfTestRun run, GameObject item, string grabPoint, string label, Action<HandReading> done, string picture = null,
                                         params HandSide[] views)
        {
            if (views == null || views.Length == 0) views = new[] { HandSide.Right, HandSide.Left };
            bool shown = false;
            yield return run.Hands.Show(item, grabPoint, HandSide.Right, ok => shown = ok);
            run.Check(label + ", right hand: the hand is on the grab point at its shape", shown);
            var r = shown ? run.Hands.Read() : null;
            if (shown && picture != null)
                foreach (var view in views)
                {
                    string n = picture + "_from_" + view.ToString().ToLowerInvariant();
                    bool seen = false;
                    yield return run.Hands.Picture(n, view, ok => seen = ok);
                    run.Check("picture " + n + ": the wrist and the index fingertip are in it, with nothing of the level in front of them", seen,
                              seen ? "" : "the camera on the item's " + view.ToString().ToLowerInvariant() + " side: the line Hands.Picture: " + n + " just above says why");
                }
            run.Hands.Clear();
            done(r);
        }

        internal static IEnumerator Spawn(SelfTestRun run, string id, Place place, float along, float side, Action<GameObject> done, bool steady = true)
        {
            GameObject g = null;
            var pos = place.Front(along, side);
            yield return run.Spawn(Id(id), pos, x => g = x, 60f);
            if (g != null)
            {
                var rb = g.GetComponent<Rigidbody>();
                if (rb != null) { rb.position = pos; rb.rotation = place.Facing; }
                g.transform.SetPositionAndRotation(pos, place.Facing);
                Physics.SyncTransforms();
                if (steady) run.Arms.Steady(g);
            }
            done(g);
        }

        internal static void Remove(params GameObject[] gos)
        {
            foreach (var g in gos) if (g != null) UnityEngine.Object.Destroy(g);
        }
    }

    internal static class HandPalmSuite
    {
        const string Mag = "TestPalmMag", PalmGrip = "_MagPalm_Grab";
        const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

        /// <summary>true while the suite holds grip and trigger on the right hand, as a player palming a magazine does</summary>
        static bool holding;

        public static IEnumerator Run(SelfTestRun run)
        {
            run.Stage("the Hub", 60f);
            yield return run.WaitGame(1f);
            var place = Place.Now();
            yield return run.Guard("two magazines in one hand", Palm(run, place));
        }

        static IEnumerator Palm(SelfTestRun run, Place place)
        {
            run.Stage("two magazines in one hand", 300f);
            GameObject a = null, b = null;
            yield return HandGripsSuite.Spawn(run, Mag, place, 0.45f, -0.1f, g => a = g, false);
            yield return HandGripsSuite.Spawn(run, Mag, place, 0.45f, 0.1f, g => b = g, false);
            if (!run.Check("two TestPalmMag spawned", a != null && b != null)) { HandGripsSuite.Remove(a, b); yield break; }
            var pa = a.GetComponentInChildren<MagazinePalming>(true);
            var pb = b.GetComponentInChildren<MagazinePalming>(true);
            if (!run.Check("each keeps the template's palming", pa != null && pb != null)) { HandGripsSuite.Remove(a, b); yield break; }
            int index = Array.FindIndex(pa.MagPalmingInteractions, it => it != null && it.MagazinePalmGrabPoint != null && it.MagazinePalmGrabPoint.name == PalmGrip);
            var transitions = AccessTools.Field(typeof(MagazinePalming), "_magPalmingTransitionGrabs")?.GetValue(pa) as Array;
            if (!run.Check("the palming has an interaction on " + PalmGrip + " and a transition grab to start it from", index >= 0 && transitions != null && transitions.Length > 0,
                           $"interaction {index}, {(transitions == null ? "no transition grabs field" : transitions.Length + " transition grab(s)")}"))
            { HandGripsSuite.Remove(a, b); yield break; }

            // where the hand tool draws the second magazine, from the game's own points
            var xr = GameInput.XRHand.Right;
            var frame = Matrix4x4.TRS(a.transform.InverseTransformPoint(pa.transform.position), Quaternion.Inverse(a.transform.rotation) * pa.transform.rotation, Vector3.one);
            var sec = pa.MagPalmingInteractions[index].SecondaryMagPosition(xr);
            var refPoint = pb.MagPalmingInteractions[index].ReferencePoint(xr);
            var want = frame * Matrix4x4.TRS(sec.localPosition, sec.localRotation, Vector3.one)
                       * Matrix4x4.TRS(refPoint.localPosition, refPoint.localRotation, Vector3.one).inverse * frame.inverse;

            var player = Singleton<Player>.I;
            var hand = player != null ? player.RightInteractionHand : null;
            var palmGrip = pa.MagPalmingInteractions[index].MagazinePalmGrabPoint;
            var harmony = new Harmony("tubekit.test.hands.palm");
            bool palmed = false;
            try
            {
                var getButton = AccessTools.Method(typeof(GameInput), nameof(GameInput.GetButton), new[] { typeof(GameInput.XRKeyCode), typeof(GameInput.XRHand) });
                if (!run.Check("the game's Input.GetButton is there to hold grip and trigger", getButton != null)) yield break;
                harmony.Patch(getButton, postfix: new HarmonyMethod(typeof(HandPalmSuite), nameof(AfterGetButton)));
                Ready(hand);
                holding = true;
                // as the game starts palming: the hand holds the first magazine by one of its transition grabs, and
                // InitiateMagPalm moves that hand onto the palm grip (MagazinePalming.Update, CheckForPalmableMagazine)
                int t = -1;
                GrabPoint transitionGrip = null;
                for (int i = 0; i < transitions.Length && transitionGrip == null; i++)
                {
                    var tg = transitions.GetValue(i) as MagazinePalming.MagPalmTransitionGrab;
                    if (tg != null && tg.TransitionGrabPoint != null && (tg.CompatibleMagPalmInteractions == null || tg.CompatibleMagPalmInteractions.Length == 0
                        || Array.IndexOf(tg.CompatibleMagPalmInteractions, index) >= 0)) { t = i; transitionGrip = tg.TransitionGrabPoint; }
                }
                run.Log("hand-palm: before the grab: " + Describe(transitions, pa, pb, hand));
                if (!run.Check("the palming has a transition grab for " + PalmGrip, transitionGrip != null, "none of " + transitions.Length + " names a grab point for interaction " + index)) yield break;
                string why = null;
                try { hand.ForceGrab(pa.OwnMagazine.VirtualRigidbody.interactable.Root, transitionGrip); }
                catch (Exception e) { why = Trace(run, "ForceGrab", e); }
                yield return null;
                yield return null;
                run.Log("hand-palm: after the grab: " + Describe(transitions, pa, pb, hand));
                if (!run.Check("the right hand takes the first magazine by its transition grab " + transitionGrip.name, why == null && transitionGrip.IsBeingHeld,
                               why ?? (transitionGrip.IsBeingHeld ? "held" : "the grab point is not held")))
                    yield break;
                try { palmed = pa.InitiateMagPalm(index, t, pb, index, false); }
                catch (Exception e) { why = Trace(run, "InitiateMagPalm", e); }
                if (!run.Check("the game's InitiateMagPalm puts the second magazine in the same hand", palmed && why == null, why ?? "it said " + palmed)) yield break;
                yield return null;
                run.Check("the hand is moved onto " + PalmGrip, palmGrip.IsBeingHeld, palmGrip.IsBeingHeld ? "held" : "not held");
                yield return run.WaitGame(1.5f);
                run.Check("both magazines are palmed, each the other's", pa.IsMagPalmed && pb.IsMagPalmed && pa.OtherMagazinePalming == pb,
                          $"first palmed {pa.IsMagPalmed}, second palmed {pb.IsMagPalmed}");
                var got = Matrix4x4.TRS(a.transform.position, a.transform.rotation, Vector3.one).inverse * Matrix4x4.TRS(b.transform.position, b.transform.rotation, Vector3.one);
                float mm = ((Vector3)(got.GetColumn(3) - want.GetColumn(3))).magnitude * 1000f;
                float deg = Quaternion.Angle(got.rotation, want.rotation);
                run.Check("the second magazine is where the hand tool draws it: frame * secondary * inverse(reference) * inverse(frame) (within 2 mm and 1 degree)",
                          mm < 2f && deg < 1f, $"{mm:F2} mm and {deg:F2} degrees off");
                var at = (a.transform.position + b.transform.position) * 0.5f;
                yield return run.Picture("palmed", at + place.Right * 0.25f + Vector3.up * 0.08f - place.Fwd * 0.12f, at, 40f);
            }
            finally
            {
                holding = false;
                try { if (palmed) pa.StopMagPalming(); } catch (Exception) { }
                try { if (hand != null && hand.IsHoldingSomething) hand.ForceDrop(); } catch (Exception) { }
                harmony.UnpatchSelf();
                HandGripsSuite.Remove(a, b);
            }
            yield return run.WaitGame(0.3f);
        }

        /// <summary>the exception with its stack, logged whole, and its first line for the check</summary>
        static string Trace(SelfTestRun run, string call, Exception e)
        {
            run.Log("hand-palm: " + call + " threw " + e);
            var st = e.StackTrace ?? "";
            int nl = st.IndexOf('\n');
            return e.GetType().Name + ": " + e.Message + " at " + (nl > 0 ? st.Substring(0, nl) : st).Trim() + " (the whole stack is in the log)";
        }

        /// <summary>what InitiateMagPalm reads, for the log: each transition grab, the magazines' bodies, and the hand</summary>
        static string Describe(Array transitions, MagazinePalming pa, MagazinePalming pb, InteractionHand hand)
        {
            var parts = new System.Collections.Generic.List<string>();
            for (int i = 0; i < transitions.Length; i++)
            {
                var tg = transitions.GetValue(i) as MagazinePalming.MagPalmTransitionGrab;
                parts.Add("transition " + i + ": " + (tg == null ? "null" : (tg.TransitionGrabPoint == null ? "no grab point" : tg.TransitionGrabPoint.name
                          + " held by " + (tg.TransitionGrabPoint.holdingHands == null ? "null" : tg.TransitionGrabPoint.holdingHands.Count.ToString()))
                          + ", interactions [" + (tg.CompatibleMagPalmInteractions == null ? "null" : string.Join(" ", tg.CompatibleMagPalmInteractions)) + "]"));
            }
            foreach (var (n, p) in new[] { ("first", pa), ("second", pb) })
            {
                var m = p.OwnMagazine;
                var vr = m != null ? m.VirtualRigidbody : null;
                parts.Add(n + ": magazine " + (m != null) + ", body " + (vr != null) + ", interactable " + (vr != null && vr.interactable != null));
            }
            var hc = hand != null ? hand.collider : null;
            var hcBody = hc != null ? typeof(HandCollider).GetField("rigidbody", F)?.GetValue(hc) : null;
            parts.Add("hand " + (hand != null) + (hand != null ? ", active " + hand.isActiveAndEnabled + ", holding " + hand.IsHoldingSomething
                      + ", collider " + (hc != null) + ", its body " + (hcBody != null) : ""));
            return string.Join("; ", parts.ToArray());
        }

        static void AfterGetButton(GameInput.XRKeyCode keyCode, GameInput.XRHand hand, ref bool __result)
        {
            if (holding && hand == GameInput.XRHand.Right && (keyCode == GameInput.XRKeyCode.Grip || keyCode == GameInput.XRKeyCode.Trigger)) __result = true;
        }

        /// <summary>
        /// a desktop run's hand made ready to hold, as a headset's is: its VelocityEstimator gets the sample arrays its
        /// OnEnable would have made, or the game's own grab throws on the desktop (tests\hub\mod\src\SelfTestDesktopHands.cs)
        /// </summary>
        static void Ready(InteractionHand hand)
        {
            // the hand's collider: its Awake, which a desktop run's switched-off hand never ran, takes its body. A drop
            // teleports the collider (HandCollider.TeleportTo, Player.GetUnoccludedPosition) and reads that body
            var hc = hand != null ? hand.collider : null;
            var body = hc != null ? typeof(HandCollider).GetField("rigidbody", F) : null;
            if (body != null && body.GetValue(hc) == null)
            {
                var rb = hc.GetComponent<Rigidbody>();
                body.SetValue(hc, rb);
                var mass = typeof(HandCollider).GetField("_originalMass", F);
                if (rb != null && mass != null) mass.SetValue(hc, rb.mass);
            }
            var ve = hand != null ? hand.velocityEstimator : null;
            if (ve == null) return;
            var vel = typeof(VelocityEstimator).GetField("velocitySamples", F);
            var ang = typeof(VelocityEstimator).GetField("angularVelocitySamples", F);
            if (vel == null || ang == null || vel.GetValue(ve) != null) return;
            vel.SetValue(ve, new Vector3[System.Math.Max(1, ve.velocityAverageFrames)]);
            ang.SetValue(ve, new Vector3[System.Math.Max(1, ve.angularVelocityAverageFrames)]);
        }
    }

    /// <summary>where a suite works: in front of the player</summary>
    internal sealed class Place
    {
        /// <summary>the height above the floor an item is put at</summary>
        public const float Height = 1.2f;

        /// <summary>under the player's head, 1.2 m above the floor: on the desktop the head is at floor height</summary>
        public Vector3 Base, Fwd, Right;
        public Vector3 Front(float along, float side = 0f) => Base + Fwd * along + Right * side;
        public Quaternion Facing => Quaternion.LookRotation(Fwd, Vector3.up);

        public static Place Now()
        {
            var player = Singleton<Player>.I;
            var head = player != null ? player.Head : null;
            var at = head != null ? head.position : Vector3.zero;
            var p = new Place { Base = at + Vector3.up * Height };
            // the floor: the highest hit of a ray down from 2 m above the head, not the player's own
            var from = at + Vector3.up * 2f;
            float best = float.MaxValue;
            foreach (var h in Physics.RaycastAll(from, Vector3.down, 12f, ~0, QueryTriggerInteraction.Ignore))
                if (h.collider != null && (player == null || !h.collider.transform.IsChildOf(player.transform)) && h.distance < best)
                {
                    best = h.distance;
                    p.Base = h.point + Vector3.up * Height;
                }
            p.Fwd = head != null ? Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized : Vector3.forward;
            if (p.Fwd.sqrMagnitude < 0.5f) p.Fwd = Vector3.forward;
            p.Right = Vector3.Cross(Vector3.up, p.Fwd).normalized;
            return p;
        }
    }
}
