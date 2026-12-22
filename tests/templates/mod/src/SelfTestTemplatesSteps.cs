// Suite "templates-steps": format 4's magazine.stack.topSteps (items\format4). TestStepsMag is the game's pistol magazine
// with the four rounds under its top one drawn at steps of its own, and TestStepsControl the same without them, the
// game's own stack: the control. Witness holes made up for the test sit on the magazine's right side, cut for a stack
// that starts two rounds closer under the top round than the game's (as a first-game model's are), at the counts 5 to
// 17. At fills from empty to full, a round must show through each hole up to the count loaded and through none past it,
// where the control reads high through the same holes. The top round stays where the control has it (the gun feeds
// from it), the rounds under it are drawn where the steps say and the rest keep the game's steps, the drawn rounds and
// the follower go with them, and the magazine feeds a G17 and fires out as the control does. Every place from the
// game's own Magazine.CalcRoundPoses, with TubeKit's steps on it. This file is left out of a release build.
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Footlong;
using TubeKit;
using UnityEngine;

namespace TubeKitTemplatesTest
{
    internal static class StepsSuite
    {
        const string Mag = "TestStepsMag", Control = "TestStepsControl";
        /// <summary>items\format4's top steps</summary>
        static readonly float[] Steps = { 0.001725f, 0.001725f, 0.001725f, 0.003848f };
        /// <summary>the made-up holes: their middles on the outside of a right wall, in the magazine's frame, and their counts</summary>
        static readonly Vector3[] Holes =
        {
            new Vector3(0.0105f, 0.012518f, -0.009633f), new Vector3(0.0105f, 0.002258f, -0.009633f), new Vector3(0.0105f, -0.008002f, -0.009633f),
            new Vector3(0.0105f, -0.018262f, -0.009633f), new Vector3(0.0105f, -0.028522f, -0.009633f), new Vector3(0.0105f, -0.038782f, -0.009633f),
            new Vector3(0.0105f, -0.049042f, -0.009633f),
        };
        static readonly int[] Counts = { 5, 7, 9, 11, 13, 15, 17 };
        /// <summary>the game's 9x19 round: half its width, and its length from the case head</summary>
        const float Radius = 0.00498f, Length = 0.0296f;
        static readonly int[] Fills = { 0, 1, 3, 4, 5, 6, 8, 9, 10, 13, 16, 17 };

        public static IEnumerator Run(SelfTestRun run)
        {
            Place place = null;
            yield return Kit.LoadRange(run, p => place = p);

            run.Stage("the holes at every fill", 400f);
            GameObject mag = null, ctl = null;
            yield return Kit.Spawn(run, Mag, place.Front(0.6f, -0.1f, 0f), place.Facing, m => mag = m, false);
            yield return Kit.Spawn(run, Control, place.Front(0.6f, 0.1f, 0f), place.Facing, m => ctl = m, false);
            var m1 = mag != null ? mag.GetComponent<Magazine>() : null;
            var m0 = ctl != null ? ctl.GetComponent<Magazine>() : null;
            if (!run.Check("the magazine and the control spawned", m1 != null && m0 != null, $"{(mag != null ? mag.name : "none")}, {(ctl != null ? ctl.name : "none")}"))
            {
                Kit.Remove(mag, ctl);
                yield break;
            }
            yield return run.WaitGame(0.3f);
            List<int> controlAtNine = null;
            foreach (int n in Fills)
            {
                int a = n == 0 ? Empty(run, mag) : run.Arms.Fill(mag, Kit.Id(Kit.Round9), n);
                int b = n == 0 ? Empty(run, ctl) : run.Arms.Fill(ctl, Kit.Id(Kit.Round9), n);
                yield return run.WaitGame(0.2f);
                var p1 = Poses(m1);
                var p0 = Poses(m0);
                var got = Reading(p1);
                var ctlGot = Reading(p0);
                var want = Counts.Where(c => c <= n).ToList();
                run.Log($"{n} rounds: through the holes {List(got)}, the control {List(ctlGot)}, should be {List(want)}");
                run.Check($"{Mag} with {n} rounds: a round shows through each hole up to {n} and through none past it", a == n && got.SequenceEqual(want),
                          $"holds {a}, shows {List(got)}, should show {List(want)}");
                if (n == 9) controlAtNine = ctlGot;
                if (n >= 1 && p1.Length > 0 && p0.Length > 0)
                {
                    float mm = (p1[0].position - p0[0].position).magnitude * 1000f;
                    float deg = Quaternion.Angle(p1[0].rotation, p0[0].rotation);
                    run.Check($"{Mag} with {n} rounds: the top round is the control's, where the gun feeds from (0.1 mm, 0.1 degree)", b == n && mm <= 0.1f && deg <= 0.1f,
                              $"{mm:F3} mm and {deg:F3} degrees from the control's");
                }
                if (n == 17) Lengths(run, m1, p1, p0);
            }
            run.Check("the control, the game's own stack, reads high through the same holes with 9 rounds", controlAtNine != null && controlAtNine.Any(c => c > 9),
                      controlAtNine == null ? "not read" : "shows " + List(controlAtNine));

            // the drawn rounds follow the steps: each drawn round sits on its place, by the same offset for every round
            int held = run.Arms.Fill(mag, Kit.Id(Kit.Round9), 9);
            yield return run.WaitGame(0.3f);
            Drawn(run, mag, m1, held);
            // the stack's checks: every round drawn, each one below the feed lips inside the body, the follower under the
            // last. The steps draw the three rounds under the top one within 5.2 mm of it, up in the feed lips over the
            // template's body as the top round is: those are held to sit no higher than the top round
            StackChecks.Check(run, Mag, mag, Length, inLips: 3);
            yield return Kit.Picture(run, "steps_9", mag);
            Kit.Remove(mag, ctl);
            yield return run.WaitGame(0.3f);

            // the magazine in a G17: the slide picks the top round up as from the control, and it fires out as the control
            yield return FeedChecks.Feed(run, place, "G17Gen3 with " + Mag, Kit.G17, Mag, Kit.Round9);
            ShotReport control = null, r = null;
            yield return PistolSuite.Shoot(run, place, "control: G17Gen3 with " + Control, Kit.G17, Control, Kit.Round9, 17, false, 19, x => control = x);
            yield return PistolSuite.Shoot(run, place, "G17Gen3 with " + Mag, Kit.G17, Mag, Kit.Round9, 17, false, 19, x => r = x);
            Kit.Compare(run, "G17Gen3 with " + Mag, control, r);
        }

        static int Empty(SelfTestRun run, GameObject mag) => run.Arms.Fill(mag, Kit.Id(Kit.Round9), 0);

        static Pose[] Poses(Magazine m)
        {
            if (m == null || m.RoundCount() == 0) return new Pose[0];
            return m.CalcRoundPoses(m.CurrentRoundContainerIndex, out _, out _, out _);
        }

        /// <summary>the counts of the holes a round shows through: the line through a hole's middle, square to the wall,
        /// passes within a round's radius of its axis, between its case head and its tip</summary>
        static List<int> Reading(Pose[] poses)
        {
            var list = new List<int>();
            var dir = Vector3.left;
            for (int h = 0; h < Holes.Length; h++)
                if (poses.Any(p => Through(Holes[h], dir, p.position, p.rotation * Vector3.forward))) list.Add(Counts[h]);
            return list;
        }

        static bool Through(Vector3 o, Vector3 d, Vector3 head, Vector3 axis)
        {
            var w = o - head;
            float a = Vector3.Dot(d, d), b = Vector3.Dot(d, axis), c = Vector3.Dot(axis, axis), e = Vector3.Dot(d, w), f = Vector3.Dot(axis, w);
            float den = a * c - b * b;
            if (Mathf.Abs(den) < 1e-12f) return false;
            float s = (b * f - c * e) / den, t = (a * f - b * e) / den;
            if (t < 0f || t > Length) return false;
            return ((o + d * s) - (head + axis * t)).sqrMagnitude < Radius * Radius;
        }

        /// <summary>
        /// along the stack (the container's ColumnAxis) from the top round: each of the first rounds at the steps added
        /// up, and each round past them at the last step plus the control's own distance from its round of that index
        /// </summary>
        static void Lengths(SelfTestRun run, Magazine m, Pose[] p1, Pose[] p0)
        {
            var axis = m.RoundContainers[m.CurrentRoundContainerIndex].ColumnAxis.normalized;
            float Along(Pose[] p, int k) => Vector3.Dot(p[k].position - p[0].position, axis);
            if (!run.Check($"{Mag} full: it and the control draw all their rounds", p1.Length == 17 && p0.Length == 17, $"{p1.Length} and {p0.Length}")) return;
            var off = new List<string>();
            float sum = 0f;
            for (int k = 1; k < p1.Length; k++)
            {
                float want = k <= Steps.Length ? (sum += Steps[k - 1]) : sum + Along(p0, k) - Along(p0, Steps.Length);
                float got = Along(p1, k);
                if (Mathf.Abs(got - want) > 0.0001f) off.Add($"round {k + 1} at {got * 1000f:F2} mm, not {want * 1000f:F2}");
            }
            run.Check($"{Mag} full: the rounds under the top one at the steps, and below them at the game's steps (0.1 mm)", off.Count == 0,
                      off.Count == 0 ? "all at their places" : string.Join("; ", off.Take(4).ToArray()));
        }

        /// <summary>each drawn round display at a place of the poses, by one offset for all (0.5 mm)</summary>
        static void Drawn(SelfTestRun run, GameObject go, Magazine m, int held)
        {
            var poses = Poses(m);
            var shown = go.GetComponentsInChildren<MeshRenderer>(false).Where(r => r.enabled && r.name.ToLowerInvariant().Contains("round display")).ToList();
            if (!run.Check(Mag + ": its rounds are drawn", held == 9 && poses.Length == 9 && shown.Count > 0, $"holds {held}, {poses.Length} places, {shown.Count} drawn parts")) return;
            var offs = poses.Select(p =>
            {
                var at = go.transform.TransformPoint(p.position);
                var near = shown.OrderBy(r => (r.transform.position - at).sqrMagnitude).First();
                return Quaternion.Inverse(p.rotation) * (go.transform.InverseTransformPoint(near.transform.position) - p.position);
            }).ToList();
            float worst = offs.Max(o => (o - offs[0]).magnitude) * 1000f;
            run.Check(Mag + ": each drawn round sits at its place, the top steps' places included (0.5 mm)", worst <= 0.5f, $"the offsets differ by {worst:F2} mm at most");
        }

        static string List(List<int> a) => a.Count == 0 ? "none" : string.Join(", ", a.Select(x => x.ToString()).ToArray());
    }
}
