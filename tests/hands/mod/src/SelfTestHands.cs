// Suite "hands": the package's hand shapes as the game draws them. In the Hub each shaped grip is shown with
// each hand by run.Hands, beside the same grip of the game item it starts from (the control): every changed joint is
// the control's rotation with the package's change made after it (within a degree), every other joint is the
// control's, and the wrist is the control's moved and turned by the change (within a millimeter and a degree). Then the
// pistol's trigger: TRIGGER_PRESS held at 1 bends the index finger, by the game's trigger shape with the package's own
// change, and TWOHANDED, which has no change of its own, carries the main shape's thumb change. A second copy of the
// pistol has blend settings and shapes of its own, the game's shape asset is unchanged at the end, and the pistol still
// fires a magazine in the Indoor Range as the game's G17 does. Two pictures of each shaped grip with each hand
// (run.Hands.Picture), each checked to show the wrist and a fingertip. This file is left out of a
// release build.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Footlong;
using TubeKit;
using UnityEngine;

namespace TubeKitHandsTest
{
    public partial class HandsTestMod
    {
        partial void AddSuites()
        {
            Mod.SelfTest.Suite("hands", HandsSuite.Run, new SelfTestOptions { TimeLimitSeconds = 1800f });
        }
    }

    /// <summary>one hand's changes in the package: the same numbers as items\items.json</summary>
    internal sealed class Change
    {
        public readonly Dictionary<string, Quaternion> Joints = new Dictionary<string, Quaternion>();
        public Vector3 Move = Vector3.zero;
        public Quaternion Turn = Quaternion.identity;

        public static Quaternion Q(float x, float y, float z, float w) => new Quaternion(x, y, z, w);

        public static readonly Change GripRight = new Change
        {
            Joints = { ["index2"] = Q(0f, 0f, 0.1305262f, 0.9914449f), ["middle2"] = Q(0f, 0f, 0.0871557f, 0.9961947f) },
            Move = new Vector3(0f, 0.006f, -0.004f), Turn = Q(0.052336f, 0f, 0f, 0.9986295f),
        };
        public static readonly Change GripLeft = new Change
        {
            Joints = { ["thumb2"] = Q(0f, 0.1045285f, 0f, 0.9945219f), ["ring2"] = Q(0f, 0f, -0.0871557f, 0.9961947f) },
            Move = new Vector3(0.004f, 0f, 0f), Turn = Q(0f, -0.0436194f, 0f, 0.9990482f),
        };
        public static readonly Change PistolRight = new Change
        {
            Joints = { ["thumb2"] = Q(0f, 0f, 0.1045285f, 0.9945219f), ["ring2"] = Q(0f, 0f, 0.0871557f, 0.9961947f), ["little2"] = Q(0f, 0f, 0.0871557f, 0.9961947f) },
            Move = new Vector3(0f, 0.003f, 0f), Turn = Q(0f, -0.0348995f, 0f, 0.9993908f),
        };
        public static readonly Change PistolLeft = new Change
        {
            Joints = { ["thumb3"] = Q(0f, 0.0871557f, 0f, 0.9961947f), ["middle2"] = Q(0f, 0f, -0.0697565f, 0.9975641f) },
            Move = new Vector3(0.002f, 0f, 0f),
        };
        public static readonly Change PistolTriggerRight = new Change { Joints = { ["index2"] = Q(0f, 0f, 0.1564345f, 0.9876883f) } };
    }

    internal static class HandsSuite
    {
        const string IndoorRange = "extref://footlong.base/Scene/Sandbox_IndoorRange";
        const string Base = "extref://footlong.base/";
        const string Laser = "Laser_Nstar", G17 = "G17Gen3", G17Mag = "GPistol_9mm_17rd_Magazine", Round9 = "Round_9x19mm_FMJ_115gr";
        const string Grip = "TestShapedGrip", Pistol = "TestShapedPistol";

        static string Id(string id)
        {
            var it = HandsTestMod.I.Package.Item(id);
            return it != null ? it.ContentId : Base + id;
        }

        /// <summary>PackageItem.HandShapes gives a mod what the package says, with the numbers of Change</summary>
        static void CheckPublicHandShapes(SelfTestRun run, ItemPackage pkg)
        {
            string Same(PackageHand h, Change c, string what)
            {
                if (h == null) return what + ": missing";
                if (h.Base != "game") return what + ": base " + h.Base;
                if (h.Joints.Count != c.Joints.Count) return what + ": " + h.Joints.Count + " joints, not " + c.Joints.Count;
                foreach (var kv in c.Joints)
                    if (!h.Joints.TryGetValue(kv.Key, out var q) || Quaternion.Angle(q, kv.Value) > 0.01f) return what + ": " + kv.Key;
                if (c.Move == Vector3.zero ? h.WristMove != null : (h.WristMove == null || (h.WristMove.Value - c.Move).magnitude > 1e-6f))
                    return what + ": wrist move " + h.WristMove;
                if (c.Turn == Quaternion.identity ? h.WristTurn != null : (h.WristTurn == null || Quaternion.Angle(h.WristTurn.Value, c.Turn) > 0.01f))
                    return what + ": wrist turn " + h.WristTurn;
                return null;
            }
            var grip = pkg.Item(Grip)?.HandShapes ?? new PackageHandShape[0];
            var pistol = pkg.Item(Pistol)?.HandShapes ?? new PackageHandShape[0];
            var wrong = new List<string>();
            if (grip.Count != 1 || grip[0].GrabPoint != "Grip" || !grip[0].IsMain) wrong.Add(Grip + ": " + grip.Count + " shapes");
            else wrong.AddRange(new[] { Same(grip[0].Left, Change.GripLeft, "grip left"), Same(grip[0].Right, Change.GripRight, "grip right") }.Where(s => s != null));
            if (pistol.Count != 2 || pistol[0].GrabPoint != "_MainGrip" || !pistol[0].IsMain
                || pistol[1].GrabPoint != "_MainGrip" || pistol[1].Shape != "TRIGGER_PRESS" || pistol[1].IsMain || pistol[1].Left != null)
                wrong.Add(Pistol + ": " + string.Join(", ", pistol.Select(s => s.GrabPoint + " " + s.Shape).ToArray()));
            else wrong.AddRange(new[] { Same(pistol[0].Left, Change.PistolLeft, "pistol left"), Same(pistol[0].Right, Change.PistolRight, "pistol right"),
                                        Same(pistol[1].Right, Change.PistolTriggerRight, "pistol trigger right") }.Where(s => s != null));
            run.Check("PackageItem.HandShapes gives each item's shapes as the package has them", wrong.Count == 0,
                      wrong.Count == 0 ? "1 shape of the grip, 2 of the pistol, every joint and wrist change" : string.Join("; ", wrong.ToArray()));
        }

        public static IEnumerator Run(SelfTestRun run)
        {
            var pkg = HandsTestMod.I.Package;
            run.Stage("the package", 30f);
            run.Check("the feature Items.Hands is available", ItemFeatures.Hands.IsAvailable, ItemFeatures.Hands.ToString());
            var got = pkg.Items.Select(i => i.Id).ToArray();
            run.Check("the package was read: format 3, the two items, nothing skipped",
                      pkg.Status.IsAvailable && pkg.FormatVersion == 3 && got.SequenceEqual(new[] { Grip, Pistol }) && pkg.Skipped.Count == 0,
                      $"{pkg.Status}; format {pkg.FormatVersion}; items {string.Join(", ", got)}; skipped {string.Join("; ", pkg.Skipped.Select(kv => kv.Key + ": " + kv.Value))}");
            CheckPublicHandShapes(run, pkg);

            // the hands in the Hub, where the suite starts, as the hand probe shows them: each item in front of the player at
            // chest height, held still, with nothing beside it; a control farther ahead, out of the pictures' way
            run.Stage("the Hub", 60f);
            yield return run.WaitGame(1f);
            var place = Place.Now();

            // the game's own pistol: the control, and the game's shape asset of its main grip, read before any mod item is made
            GameObject control = null;
            yield return Spawn(run, G17, place, g => control = g, 0f, Farther);
            var controlGrip = MainGrip(control);
            var gameAsset = controlGrip != null ? controlGrip.mainPose : null;
            var gameNumbers = Numbers(gameAsset);
            run.Check("the control G17Gen3 has a main grip with a shape", gameAsset != null, controlGrip != null ? controlGrip.name : "no main grip");

            yield return run.Guard("the shaped grip", GripPart(run, place));
            yield return run.Guard("the shaped pistol", PistolPart(run, place, control));

            run.Stage("the game's shape afterwards", 30f);
            run.Check("the game's shape asset of the G17's main grip is unchanged (every number)", gameAsset != null && Numbers(gameAsset).SequenceEqual(gameNumbers),
                      gameAsset != null ? gameAsset.name : "none");
            Remove(control);
            yield return run.WaitGame(0.3f);

            run.Stage("loading the Indoor Range", 420f);
            yield return run.LoadLevel(IndoorRange, 360f);
            yield return run.WaitGame(1f);
            yield return run.Guard("firing", FirePart(run, Place.Now()));
        }

        // ------------------------------------------------------------------------------------------------ the grip
        static IEnumerator GripPart(SelfTestRun run, Place place)
        {
            run.Stage("the shaped grip", 300f);
            GameObject laser = null, grip = null;
            yield return Spawn(run, Laser, place, g => laser = g, 0f, Farthest);
            yield return Spawn(run, Grip, place, g => grip = g);
            if (!run.Check("the laser and the shaped grip spawned", laser != null && grip != null)) { Remove(laser, grip); yield break; }
            foreach (var side in new[] { HandSide.Right, HandSide.Left })
            {
                var change = side == HandSide.Right ? Change.GripRight : Change.GripLeft;
                string label = "TestShapedGrip, " + side + " hand";
                HandReading c = null, m = null;
                yield return Read(run, laser, "_MainGrip", side, label + ": the control on Laser_Nstar", r => c = r);
                yield return Read(run, grip, "Grip", side, label, r => m = r, "grip_" + side.ToString().ToLowerInvariant());
                Compare(run, label, c, m, change);
            }
            Remove(laser, grip);
            yield return run.WaitGame(0.3f);
        }

        // ------------------------------------------------------------------------------------------------ the pistol
        static IEnumerator PistolPart(SelfTestRun run, Place place, GameObject control)
        {
            run.Stage("the shaped pistol", 600f);
            GameObject a = null;
            yield return Spawn(run, Pistol, place, g => a = g);
            if (!run.Check("the shaped pistol spawned", a != null) || control == null) { Remove(a); yield break; }

            // the main shape, each hand
            foreach (var side in new[] { HandSide.Right, HandSide.Left })
            {
                var change = side == HandSide.Right ? Change.PistolRight : Change.PistolLeft;
                string label = "TestShapedPistol main grip, " + side + " hand";
                HandReading c = null, m = null;
                yield return Read(run, control, "_MainGrip", side, label + ": the control on G17Gen3", r => c = r);
                yield return Read(run, a, "_MainGrip", side, label, r => m = r, "pistol_" + side.ToString().ToLowerInvariant());
                Compare(run, label, c, m, change);
                if (side == HandSide.Left && c != null && m != null)
                {
                    // the left hand is its own: a finger only the right hand changes is the control's
                    run.Check(label + ": a finger only the right hand changes (ring2) is the control's", Angle(m.Joints["ring2"], c.Joints["ring2"]) < 1f,
                              $"{Angle(m.Joints["ring2"], c.Joints["ring2"]):F2} deg from the control");
                }
            }

            // TRIGGER_PRESS: its own change on the game's trigger shape
            HandReading ct = null, mm = null, mt = null;
            yield return Read(run, control, "_MainGrip", HandSide.Right, "the control's trigger pressed", r => ct = r, null, "TRIGGER_PRESS");
            yield return Read(run, a, "_MainGrip", HandSide.Right, "TestShapedPistol trigger pressed", r => mt = r, "pistol_right_trigger", "TRIGGER_PRESS", x => mm = x);
            if (ct != null && mt != null && mm != null)
            {
                float moved = Angle(mt.Joints["index2"], mm.Joints["index2"]);
                run.Check("TestShapedPistol: TRIGGER_PRESS at 1 moves the index finger (index2 more than 5 degrees)", moved > 5f, $"{moved:F1} deg");
                float d = Angle(mt.Joints["index2"], ct.Joints["index2"] * Change.PistolTriggerRight.Joints["index2"]);
                run.Check("TestShapedPistol: with TRIGGER_PRESS the index finger is the game's trigger shape with the package's own change (index2 within 1 degree)", d < 1f, $"{d:F2} deg");
                float d3 = Mathf.Max(Angle(mt.Joints["index3"], ct.Joints["index3"]), Angle(mt.Joints["index4"], ct.Joints["index4"]));
                run.Check("TestShapedPistol: with TRIGGER_PRESS the unchanged index joints are the game's trigger shape (within 1 degree)", d3 < 1f, $"{d3:F2} deg at most");
            }
            else run.Check("TestShapedPistol: the trigger states were read", false);

            // TWOHANDED: no change of its own, so it follows the main shape's thumb change
            HandReading cw = null, mw = null;
            yield return Read(run, control, "_MainGrip", HandSide.Right, "the control two-handed", r => cw = r, null, "TWOHANDED");
            yield return Read(run, a, "_MainGrip", HandSide.Right, "TestShapedPistol two-handed", r => mw = r, null, "TWOHANDED");
            if (cw != null && mw != null)
            {
                var dt = Change.PistolRight.Joints["thumb2"];
                float d = Angle(mw.Joints["thumb2"], cw.Joints["thumb2"] * dt);
                run.Check("TestShapedPistol: TWOHANDED follows the main shape: its thumb2 is the game's two-handed thumb with the main shape's change (within 1 degree)", d < 1f,
                          $"{d:F2} deg, {Angle(mw.Joints["thumb2"], cw.Joints["thumb2"]):F1} deg from the game's two-handed thumb");
            }
            else run.Check("TestShapedPistol: the two-handed state was read", false);

            yield return run.Guard("a second copy", SecondCopy(run, place, a, control));
            Remove(a);
            yield return run.WaitGame(0.3f);
        }

        /// <summary>a second copy of the pistol: blend settings and shapes of its own, untouched by a blend held on the first</summary>
        static IEnumerator SecondCopy(SelfTestRun run, Place place, GameObject a, GameObject control)
        {
            run.Stage("a second copy of the pistol", 180f);
            GameObject b = null;
            yield return Spawn(run, Pistol, place, g => b = g, 0f, Farthest);
            if (!run.Check("a second shaped pistol spawned", b != null)) yield break;
            var ga = MainGrip(a);
            var gb = MainGrip(b);
            var gc = MainGrip(control);
            var blendsA = Blends(ga);
            var blendsB = Blends(gb);
            var blendsC = Blends(gc);
            run.Check("the two copies and the game's pistol share no blend settings object",
                      blendsA.Count > 0 && blendsA.Count == blendsB.Count && !blendsA.Intersect(blendsB).Any() && !blendsA.Intersect(blendsC).Any() && !blendsB.Intersect(blendsC).Any(),
                      $"{blendsA.Count}, {blendsB.Count}, and {blendsC.Count} blend settings");
            run.Check("each copy has shape assets of its own, not the game's",
                      ga != null && gb != null && gc != null && ga.mainPose != null && gb.mainPose != null && ga.mainPose != gb.mainPose && ga.mainPose != gc.mainPose && gb.mainPose != gc.mainPose,
                      $"{(ga?.mainPose != null ? ga.mainPose.name : "none")}, {(gb?.mainPose != null ? gb.mainPose.name : "none")}");
            bool shown = false, held = false;
            yield return run.Hands.Show(a, "_MainGrip", HandSide.Right, ok => shown = ok);
            yield return run.Hands.Blend("TRIGGER_PRESS", 1f, ok => held = ok);
            float va = -1f, vb = -1f;
            foreach (var alt in ga.alternatePoses) if (alt.blendBehaviour != null && alt.blendBehaviour.id.StartsWith("TRIGGER_PRESS", StringComparison.Ordinal)) va = alt.blendBehaviour.value;
            bool found = gb.TryGetPoseBlending("TRIGGER_PRESS", out vb);
            run.Check("TRIGGER_PRESS held at 1 on the first copy leaves the second copy's at 0", shown && held && va == 1f && found && vb == 0f,
                      $"first {va}, second {vb} (found {found}), shown {shown}, held {held}");
            run.Hands.Clear();
            run.Check("Clear gives the blend its ID back", ga.TryGetPoseBlending("TRIGGER_PRESS", out _));
            Remove(b);
            yield return run.WaitGame(0.3f);
        }

        // ------------------------------------------------------------------------------------------------ firing
        static IEnumerator FirePart(SelfTestRun run, Place place)
        {
            ShotReport control = null, shaped = null;
            yield return Shoot(run, place, "control: G17Gen3", G17, x => control = x);
            run.Check("control: G17Gen3 fires 17 shots and holds open", control != null && control.ShotsFired == 17 && control.BoltHeldOpen, control?.ToString() ?? "no report");
            yield return Shoot(run, place, "TestShapedPistol", Pistol, x => shaped = x);
            run.Check("TestShapedPistol fires its magazine as the control does (shots, cases, hold-open)",
                      control != null && shaped != null && shaped.ShotsFired == control.ShotsFired && shaped.CasesEjected == control.CasesEjected && shaped.BoltHeldOpen == control.BoltHeldOpen,
                      $"{shaped?.ToString() ?? "no report"} (control: {control?.ToString() ?? "no report"})");
        }

        static IEnumerator Shoot(SelfTestRun run, Place place, string label, string gunId, Action<ShotReport> done)
        {
            run.Stage(label + ": firing", 300f);
            GameObject gun = null, mag = null;
            yield return Spawn(run, gunId, place, g => gun = g, 0f, 0.9f);
            yield return Spawn(run, G17Mag, place, m => mag = m, 0.3f, 0.7f, false);
            if (!run.Check(label + ": the gun and the magazine spawned", gun != null && mag != null)) { Remove(gun, mag); done(null); yield break; }
            yield return run.WaitGame(0.3f);
            bool seated = false, chambered = false, semi = false;
            int held = run.Arms.Fill(mag, Base + Round9, 17);
            yield return run.Arms.Insert(gun, mag, ok => seated = ok);
            yield return run.Arms.Chamber(gun, ok => chambered = ok);
            yield return run.Arms.Selector(gun, SelfTestFireMode.Semi, ok => semi = ok);
            run.Check(label + ": ready to fire", held == 17 && seated && chambered && semi, $"magazine holds {held}, seated {seated}, chambered {chambered}, semi {semi}");
            ShotReport r = null;
            yield return run.Arms.Fire(gun, 19, x => r = x);
            run.Log(label + ": " + r);
            Remove(gun, mag);
            yield return run.WaitGame(0.3f);
            done(r);
        }

        // ------------------------------------------------------------------------------------------------ helpers
        /// <summary>
        /// the hand shown on a grab point, optionally with a blend held at 1, read, pictured when named, and taken away.
        /// before gets the reading before the blend
        /// </summary>
        static IEnumerator Read(SelfTestRun run, GameObject item, string grabPoint, HandSide side, string label, Action<HandReading> done,
                                string picture = null, string blend = null, Action<HandReading> before = null)
        {
            bool shown = false, held = true;
            yield return run.Hands.Show(item, grabPoint, side, ok => shown = ok);
            run.Check(label + ": the hand is on the grab point at its shape", shown);
            if (shown && before != null) before(run.Hands.Read());
            if (shown && blend != null)
            {
                yield return run.Hands.Blend(blend, 1f, ok => held = ok);
                run.Check(label + ": " + blend + " is held at 1", held);
            }
            var r = shown && held ? run.Hands.Read() : null;
            if (shown && picture != null)
            {
                // the item where it was put: in front of the player at chest height, held still
                float off = Spots.TryGetValue(item, out var spot) ? (item.transform.position - spot).magnitude * 1000f : float.NaN;
                run.Check(label + ": the item is held where it was put, in front of the player (within 20 mm)", off < 20f, $"{off:F1} mm away");
                foreach (var view in new[] { HandSide.Right, HandSide.Left })
                {
                    string n = picture + "_from_" + view.ToString().ToLowerInvariant();
                    bool seen = false;
                    yield return run.Hands.Picture(n, view, ok => seen = ok);
                    run.Check("picture " + n + ": the wrist and the index fingertip are in it, with nothing of the level in front of them", seen);
                    run.Check("picture " + n + " is not black", run.LastPictureBrightness > 5f, "brightness " + run.LastPictureBrightness.ToString("F1"));
                }
            }
            run.Hands.Clear();
            done(r);
        }

        /// <summary>every joint as base and change give, the wrist moved and turned, against the control's reading</summary>
        static void Compare(SelfTestRun run, string label, HandReading c, HandReading m, Change change)
        {
            if (c == null || m == null) { run.Check(label + ": read beside the control", false, c == null ? "no control reading" : "no reading"); return; }
            float worstChanged = 0f, worstSame = 0f;
            string atChanged = "", atSame = "";
            foreach (var kv in m.Joints)
            {
                if (kv.Key == "wrist") continue;
                bool changed = change.Joints.TryGetValue(kv.Key, out var d);
                var want = changed ? c.Joints[kv.Key] * d : c.Joints[kv.Key];
                float a = Angle(kv.Value, want);
                if (changed && a >= worstChanged) { worstChanged = a; atChanged = kv.Key; }
                if (!changed && a >= worstSame) { worstSame = a; atSame = kv.Key; }
            }
            run.Check(label + ": each changed joint is the control's rotation with the package's change after it (within 1 degree)", worstChanged < 1f,
                      $"{worstChanged:F2} deg at most, at {atChanged}");
            run.Check(label + ": each unchanged joint is the control's (within 1 degree)", worstSame < 1f, $"{worstSame:F2} deg at most, at {atSame}");
            foreach (var kv in change.Joints)
            {
                float turned = Angle(m.Joints[kv.Key], c.Joints[kv.Key]), want = Angle(Quaternion.identity, kv.Value);
                run.Check(label + ": " + kv.Key + " is turned from the control's by the change's angle (within 1 degree)", Mathf.Abs(turned - want) < 1f, $"{turned:F2} deg, the change {want:F2}");
            }
            float rot = Angle(m.Joints["wrist"], change.Turn * c.Joints["wrist"]);
            run.Check(label + ": the wrist is the control's turned by the change (within 1 degree)", rot < 1f, $"{rot:F2} deg");
            float mmOff = (m.WristPosition - (c.WristPosition + change.Move)).magnitude * 1000f;
            run.Check(label + ": the wrist is the control's moved by the change (within 1 mm)", mmOff < 1f, $"{mmOff:F2} mm");
        }

        static float Angle(Quaternion a, Quaternion b)
        {
            float d = Mathf.Abs(a.x * b.x + a.y * b.y + a.z * b.z + a.w * b.w);
            float na = Mathf.Sqrt(a.x * a.x + a.y * a.y + a.z * a.z + a.w * a.w), nb = Mathf.Sqrt(b.x * b.x + b.y * b.y + b.z * b.z + b.w * b.w);
            if (na < 1e-6f || nb < 1e-6f) return float.NaN;
            return 2f * Mathf.Acos(Mathf.Clamp01(d / (na * nb))) * Mathf.Rad2Deg;
        }

        static GrabPoint MainGrip(GameObject g)
        {
            if (g == null) return null;
            var fb = g.GetComponentInChildren<FirearmBase>(true);
            return fb != null ? fb.mainGrip : null;
        }

        static List<GrabPoint.BlendBehaviour> Blends(GrabPoint gp)
        {
            var list = new List<GrabPoint.BlendBehaviour>();
            if (gp == null) return list;
            foreach (var g in gp.GetComponentInParent<FirearmBase>().GetComponentsInChildren<GrabPoint>(true))
                foreach (var alt in g.alternatePoses ?? new GrabPoint.AlternatePose[0])
                    if (alt.blendBehaviour != null) list.Add(alt.blendBehaviour);
            return list;
        }

        /// <summary>every number of a shape asset, both hands</summary>
        static List<float> Numbers(HandPoseAsset a)
        {
            var l = new List<float>();
            if (a == null) return l;
            foreach (var p in new[] { a.leftHandPose, a.rightHandPose })
            {
                if (p == null) { l.Add(float.NaN); continue; }
                foreach (var v in p.bonePositions) { l.Add(v.x); l.Add(v.y); l.Add(v.z); }
                foreach (var q in p.boneRotations) { l.Add(q.x); l.Add(q.y); l.Add(q.z); l.Add(q.w); }
            }
            return l;
        }

        /// <summary>how far ahead of the player: the item under test, a control behind it, and one more behind that</summary>
        const float Near = 0.45f, Farther = 0.95f, Farthest = 1.45f;

        /// <summary>where each item was put</summary>
        static readonly Dictionary<GameObject, Vector3> Spots = new Dictionary<GameObject, Vector3>();

        static IEnumerator Spawn(SelfTestRun run, string id, Place place, Action<GameObject> done, float side = 0f, float along = Near, bool steady = true)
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
                Spots[g] = pos;
            }
            done(g);
        }

        static void Remove(params GameObject[] gos)
        {
            foreach (var g in gos) if (g != null) UnityEngine.Object.Destroy(g);
        }
    }

    /// <summary>where the suite works: in front of the player</summary>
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
