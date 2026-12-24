// Suite "templates-motion": format 8's part motion (items\format4). TestMotionPistol is a pistol on the M1911A1 whose
// safety node turns 22 degrees about its own X from fire (0, its modeled pose) to safe, and whose trigger node turns 15
// degrees about its own X from rest (0) to pulled, both bound with pivot. The M1911A1's own thumb safety turns 11
// degrees the other way (safe at minus 11, fire at 0), and its trigger slides 2.5 mm, so a node that moved with the
// template's part would be found at once. On the built gun: right after the spawn, before anything is touched, the
// safety node sits at one of its two ends. On fire it is at its modeled pose, on safe it is turned 22 degrees about its
// own X, and nothing else. While the trigger is pulled the trigger node turns about its own X toward 15 degrees and no
// further, and it is back at rest after. The game's own M1911A1, spawned after the test pistol was built, still turns
// its thumb safety 11 degrees and slides its trigger. The game's classes are named here only to look at what TubeKit
// built. This file is left out of a release build.
using System.Collections;
using System.Linq;
using TubeKit;
using UnityEngine;

namespace TubeKitTemplatesTest
{
    internal static class MotionSuite
    {
        const string Gun = "TestMotionPistol", M1911 = "M1911A1";
        const float SafeTurn = 22f, PullTurn = 15f;

        static Transform Find(Transform root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t;
            return null;
        }

        /// <summary>a node's turn from its modeled pose (straight in the gun's frame): the signed degrees about its own X, and the most about another axis</summary>
        static (float x, float other) Turn(Transform gun, Transform node)
        {
            var q = Quaternion.Inverse(gun.rotation) * node.rotation;
            if (q.w < 0f) q = new Quaternion(-q.x, -q.y, -q.z, -q.w);
            float x = 2f * Mathf.Atan2(q.x, q.w) * Mathf.Rad2Deg;
            float other = 2f * Mathf.Asin(Mathf.Clamp(Mathf.Sqrt(q.y * q.y + q.z * q.z), 0f, 1f)) * Mathf.Rad2Deg;
            return (x, other);
        }

        static string Said((float x, float other) t) => $"{t.x:F2} degrees about its own X, {t.other:F2} about another axis";

        /// <summary>while it runs: the largest and smallest turn of a node about its own X, and the most about another axis</summary>
        sealed class Watch
        {
            public Transform Gun, Node;
            public float MaxX = float.MinValue, MinX = float.MaxValue, MaxOther;
            public bool On = true;

            public IEnumerator Run()
            {
                while (On && Gun != null && Node != null)
                {
                    var t = Turn(Gun, Node);
                    MaxX = Mathf.Max(MaxX, t.x);
                    MinX = Mathf.Min(MinX, t.x);
                    MaxOther = Mathf.Max(MaxOther, t.other);
                    yield return null;
                }
            }
        }

        public static IEnumerator Run(SelfTestRun run)
        {
            run.Stage("the package", 30f);
            var item = Kit.Item(Gun);
            var pkg = Kit.Plugin.Format4;
            run.Check(Gun + " is in the package, format 8, with nothing skipped", item != null && pkg != null && pkg.FormatVersion == 8 && pkg.Skipped.Count == 0,
                      pkg == null ? "no package" : $"format {pkg.FormatVersion}; skipped {string.Join("; ", pkg.Skipped.Select(kv => kv.Key + ": " + kv.Value))}");
            if (item == null) yield break;

            Place place = null;
            yield return Kit.LoadRange(run, p => place = p);

            run.Stage(Gun + ": the safety", 120f);
            GameObject gun = null;
            yield return Kit.Spawn(run, Gun, place.Front(0.9f), place.Facing, g => gun = g);
            if (!run.Check(Gun + " spawned", gun != null)) yield break;
            var safety = Find(gun.transform, "MotionSafety");
            var trigger = Find(gun.transform, "MotionTrigger");
            if (!run.Check(Gun + ": the safety and trigger nodes are on the gun", safety != null && trigger != null)) { Kit.Remove(gun); yield break; }
            // right after the spawn: at one of its two ends, not where the template's part would carry it
            yield return null;
            var first = Turn(gun.transform, safety);
            bool atEnd = first.other <= 0.5f && (Mathf.Abs(first.x) <= 0.5f || Mathf.Abs(first.x - SafeTurn) <= 0.5f);
            run.Check(Gun + ": right after the spawn the safety node is at fire or at safe (0.5 degree)", atEnd, Said(first));
            yield return run.WaitGame(0.3f);

            bool okSafe = false, okFire = false;
            yield return run.Arms.Selector(gun, SelfTestFireMode.Safe, ok => okSafe = ok);
            yield return run.WaitGame(0.3f);
            var safe = Turn(gun.transform, safety);
            run.Check(Gun + ": on safe the safety node is turned 22 degrees about its own X (0.5 degree)",
                      okSafe && Mathf.Abs(safe.x - SafeTurn) <= 0.5f && safe.other <= 0.5f, (okSafe ? "" : "the gun did not read safe; ") + Said(safe));
            yield return run.Arms.Selector(gun, SelfTestFireMode.Semi, ok => okFire = ok);
            yield return run.WaitGame(0.3f);
            var fire = Turn(gun.transform, safety);
            run.Check(Gun + ": on fire the safety node is at its modeled pose (0.5 degree)",
                      okFire && Mathf.Abs(fire.x) <= 0.5f && fire.other <= 0.5f, (okFire ? "" : "the gun did not read fire; ") + Said(fire));
            yield return run.Arms.Selector(gun, SelfTestFireMode.Safe, ok => okSafe = ok);
            yield return run.WaitGame(0.3f);
            var again = Turn(gun.transform, safety);
            run.Check(Gun + ": on safe again the safety node is turned 22 degrees about its own X (0.5 degree)",
                      okSafe && Mathf.Abs(again.x - SafeTurn) <= 0.5f && again.other <= 0.5f, Said(again));

            // the trigger, pulled dry with the safety off
            run.Stage(Gun + ": the trigger", 120f);
            yield return run.Arms.Selector(gun, SelfTestFireMode.Semi, ok => okFire = ok);
            yield return run.WaitGame(0.3f);
            var rest = Turn(gun.transform, trigger);
            run.Check(Gun + ": at rest the trigger node is at its modeled pose (0.5 degree)", Mathf.Abs(rest.x) <= 0.5f && rest.other <= 0.5f, Said(rest));
            var w = new Watch { Gun = gun.transform, Node = trigger };
            Kit.Plugin.StartCoroutine(w.Run());
            ShotReport r = null;
            yield return run.Arms.Fire(gun, 2, x => r = x);
            yield return run.WaitGame(0.3f);
            w.On = false;
            run.Log(Gun + ": " + r);
            run.Check(Gun + ": pulled, the trigger node turns about its own X toward 15 degrees and no further (from 7.5 to 15.5, 0.5 degree about another axis)",
                      w.MaxX >= PullTurn * 0.5f && w.MaxX <= PullTurn + 0.5f && w.MinX >= -0.5f && w.MaxOther <= 0.5f,
                      $"from {w.MinX:F2} to {w.MaxX:F2} degrees about its own X, at most {w.MaxOther:F2} about another axis");
            var after = Turn(gun.transform, trigger);
            run.Check(Gun + ": let go, the trigger node is back at rest (0.5 degree)", Mathf.Abs(after.x) <= 0.5f && after.other <= 0.5f, Said(after));
            yield return Kit.Picture(run, Gun, gun);
            Kit.Remove(gun);
            yield return run.WaitGame(0.3f);

            // the game's own M1911A1, spawned after the test pistol was built
            run.Stage("control: " + M1911, 120f);
            GameObject control = null;
            yield return Kit.Spawn(run, M1911, place.Front(0.9f), place.Facing, g => control = g);
            if (!run.Check("control: " + M1911 + " spawned", control != null)) yield break;
            var thumb = Find(control.transform, "M1911A1_ThumbSafety");
            var ctrig = control.transform.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name.EndsWith("_Trigger"));
            if (run.Check("control: " + M1911 + " has its thumb safety and trigger", thumb != null && ctrig != null))
            {
                yield return run.Arms.Selector(control, SelfTestFireMode.Safe, ok => okSafe = ok);
                yield return run.WaitGame(0.3f);
                var a = thumb.localRotation;
                yield return run.Arms.Selector(control, SelfTestFireMode.Semi, ok => okFire = ok);
                yield return run.WaitGame(0.3f);
                var b = thumb.localRotation;
                float turned = Quaternion.Angle(a, b);
                run.Check("control: " + M1911 + "'s thumb safety still turns 11 degrees from safe to fire (0.5 degree)", okSafe && okFire && Mathf.Abs(turned - 11f) <= 0.5f,
                          $"{turned:F2} degrees");
                Vector3 p0 = ctrig.localPosition;
                float moved = 0f;
                bool on = true;
                IEnumerator Track()
                {
                    while (on && ctrig != null) { moved = Mathf.Max(moved, (ctrig.localPosition - p0).magnitude * 1000f); yield return null; }
                }
                Kit.Plugin.StartCoroutine(Track());
                ShotReport cr = null;
                yield return run.Arms.Fire(control, 2, x => cr = x);
                on = false;
                run.Check("control: " + M1911 + "'s trigger still slides when pulled (1 mm or more)", moved >= 1f, $"{moved:F2} mm, {ctrig.name}");
            }
            Kit.Remove(control);
            yield return run.WaitGame(0.3f);
        }
    }
}
