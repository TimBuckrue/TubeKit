// Suite "templates-pivot": a pistol of a layout of its own (items\pivot), its trigger, slide stop, and magazine catch
// blocks placed 3 to 4 cm off the G17's and bound with pivot. Each template part must sit at its node's origin after
// the build, the gun must fire a magazine and hold open as the game's G17 does, the magazine must come out, and while
// the trigger is pulled the trigger node's origin must stay where it is within a millimeter (it turns about it). This
// file is left out of a release build.
using System.Collections;
using System.Collections.Generic;
using TubeKit;
using UnityEngine;

namespace TubeKitTemplatesTest
{
    internal static class PivotSuite
    {
        const string Gun = "TestPivotPistol";
        /// <summary>the G17's trigger, slide catch, and magazine catch all turn about this place in the gun's frame</summary>
        static readonly Vector3 TemplatePivot = new Vector3(0f, -0.01125f, 0.0825f);

        /// <summary>each bound node and where items\pivot\items.json puts its origin in the gun's frame</summary>
        static readonly (string node, Vector3 at)[] Nodes =
        {
            ("PivotTrigger", new Vector3(0f, -0.03f, 0.105f)),
            ("PivotSlideStop", new Vector3(0.016f, -0.005f, 0.06f)),
            ("PivotMagCatch", new Vector3(0.016f, -0.03f, 0.055f)),
        };

        static Transform Find(Transform root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t;
            return null;
        }

        /// <summary>while it runs: the largest move of the node's origin in the gun's frame, and the largest turn of its part</summary>
        sealed class Watch
        {
            public Transform Gun, Node, Part;
            public Vector3 Start;
            public Quaternion StartTurn;
            public float MaxMoveMm, MaxTurnDeg;
            public bool On = true;

            public IEnumerator Run()
            {
                if (Gun == null || Node == null || Part == null) yield break;
                Start = Gun.InverseTransformPoint(Node.position);
                StartTurn = Part.localRotation;
                while (On && Gun != null && Node != null && Part != null)
                {
                    MaxMoveMm = Mathf.Max(MaxMoveMm, (Gun.InverseTransformPoint(Node.position) - Start).magnitude * 1000f);
                    MaxTurnDeg = Mathf.Max(MaxTurnDeg, Quaternion.Angle(StartTurn, Part.localRotation));
                    yield return null;
                }
            }
        }

        public static IEnumerator Run(SelfTestRun run)
        {
            Place place = null;
            yield return Kit.LoadRange(run, p => place = p);

            ShotReport control = null;
            yield return PistolSuite.Shoot(run, place, "control: G17Gen3", Kit.G17, Kit.G17Mag, Kit.Round9, 17, false, 19, x => control = x);

            run.Stage(Gun, 300f);
            GameObject gun = null, mag = null;
            yield return Kit.Spawn(run, Gun, place.Front(0.9f), place.Facing, g => gun = g);
            yield return Kit.Spawn(run, Kit.G17Mag, place.Front(0.7f, 0.3f, -0.35f), place.Facing, m => mag = m, false);
            if (!run.Check(Gun + ": the gun and the magazine spawned", gun != null && mag != null, gun != null ? gun.name : "no gun"))
            {
                Kit.Remove(gun, mag);
                yield break;
            }
            yield return run.WaitGame(0.3f);

            // each template part at its node's origin, away from the template's own place
            var watches = new List<Watch>();
            foreach (var (name, at) in Nodes)
            {
                var node = Find(gun.transform, name);
                var part = node != null ? node.parent : null;
                if (!run.Check(Gun + ": " + name + " is bound under a part of the template", node != null && part != null && part != gun.transform,
                               node == null ? "no such node" : part == null ? "no parent" : part.name)) continue;
                var partAt = gun.transform.InverseTransformPoint(part.position);
                float fromNode = (part.position - node.position).magnitude * 1000f;
                float fromFile = (partAt - at).magnitude * 1000f;
                float moved = (partAt - TemplatePivot).magnitude * 1000f;
                run.Check(Gun + ": " + part.name + " sits at the origin of " + name + " (within 0.5 mm) and was moved from the template's place",
                          fromNode <= 0.5f && fromFile <= 0.5f && moved >= 10f,
                          $"{fromNode:F2} mm from the node, {fromFile:F2} mm from the file's place, {moved:F1} mm from the template's pivot");
                watches.Add(new Watch { Gun = gun.transform, Node = node, Part = part });
            }

            bool ready = false;
            yield return Kit.Ready(run, Gun, gun, mag, Kit.Round9, 17, false, ok => ready = ok);
            foreach (var w in watches) Kit.Plugin.StartCoroutine(w.Run());
            ShotReport r = null;
            yield return run.Arms.Fire(gun, 19, x => r = x);
            run.Log(Gun + ": " + r);
            foreach (var w in watches) w.On = false;
            Kit.Compare(run, Gun, control, r);

            var trigger = watches.Find(w => w.Node.name == "PivotTrigger");
            if (trigger != null)
                run.Check(Gun + ": the trigger turned about the node's origin (it turned, the origin stayed within 1 mm)",
                          trigger.MaxTurnDeg >= 5f && trigger.MaxMoveMm <= 1f, $"turned {trigger.MaxTurnDeg:F1} degrees, origin moved {trigger.MaxMoveMm:F2} mm");
            var stop = watches.Find(w => w.Node.name == "PivotSlideStop");
            if (stop != null)
                run.Check(Gun + ": the slide stop turned about the node's origin (origin within 1 mm)", stop.MaxMoveMm <= 1f,
                          $"turned {stop.MaxTurnDeg:F1} degrees, origin moved {stop.MaxMoveMm:F2} mm");

            GameObject back = null;
            yield return run.Arms.Release(gun, m => back = m);
            run.Check(Gun + ": the magazine comes out", back == mag, back != null ? back.name : "nothing came out");
            yield return Kit.Picture(run, Gun, gun);
            Kit.Remove(gun, mag);
            yield return run.WaitGame(0.3f);
        }
    }
}
