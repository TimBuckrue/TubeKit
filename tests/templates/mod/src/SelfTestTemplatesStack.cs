// Checks of where a magazine made from a template draws its rounds and its follower, for any suite that has one filled:
// every round it holds is drawn, every drawn round below the top one has its middle inside the magazine's solid
// colliders (the model's own with colliders "nodes", so a stack that leaves the model through a wall fails), and a
// follower the package draws sits just under the last round. All from the game's own Magazine.CalcRoundPoses, in the
// magazine's frame. This file is left out of a release build.
using System;
using System.Linq;
using Footlong;
using TubeKit;
using UnityEngine;

namespace TubeKitTemplatesTest
{
    internal static class StackChecks
    {
        /// <summary>
        /// the checks on a magazine that holds rounds. roundLength: the rounds' length from the case head. inBody false
        /// leaves out the check against the colliders, for a magazine whose stack was moved off its body on purpose.
        /// inLips: rounds under the top one that top steps draw up beside it, in the feed lips above the body as the top
        /// round is: they are held to sit no higher than the top round instead
        /// </summary>
        public static void Check(SelfTestRun run, string label, GameObject mag, float roundLength, bool inBody = true, int inLips = 0)
        {
            var m = mag != null ? mag.GetComponent<Magazine>() : null;
            if (!run.Check(label + ": the magazine holds rounds for the stack checks", m != null && m.RoundCount() >= 2,
                           m != null ? m.RoundCount() + " rounds" : "no magazine component")) return;
            Pose[] poses;
            int list = m.CurrentRoundContainerIndex, held = m.RoundCount();
            float width;
            try
            {
                poses = m.CalcRoundPoses(list, out _, out _, out _);
                width = m.RoundContainers[list].RoundDiameter;
            }
            catch (Exception e) { run.Check(label + ": the game's round poses", false, e.GetType().Name + ": " + e.Message); return; }
            run.Check(label + ": every round it holds is drawn", poses.Length == held, $"{poses.Length} drawn of {held}");

            // the middle of each drawn round below the top one inside a solid collider of the magazine (1 mm). The top
            // round sits in the feed lips, above the body, as on the game's own magazines
            var solid = (m.colliders ?? new Collider[0]).Where(c => c != null && c.enabled && !c.isTrigger).ToList();
            if (inBody && run.Check(label + ": the magazine has solid colliders to hold the rounds", solid.Count > 0, solid.Count + " colliders"))
            {
                var axis = m.RoundContainers[list].ColumnAxis.normalized;
                var above = Enumerable.Range(1, System.Math.Min(inLips, poses.Length - 1)).Where(k => Vector3.Dot(poses[k].position - poses[0].position, axis) < -0.0001f)
                                      .Select(k => (k + 1).ToString()).ToList();
                if (inLips > 0)
                    run.Check(label + $": the {inLips} rounds under the top one that the top steps draw in the feed lips sit no higher than the top round", above.Count == 0,
                              above.Count == 0 ? "none higher" : "higher: round " + string.Join(", ", above));
                var outside = Enumerable.Range(1 + inLips, System.Math.Max(0, poses.Length - 1 - inLips)).Where(k =>
                {
                    var p = mag.transform.TransformPoint(poses[k].position + poses[k].rotation * new Vector3(0f, 0f, roundLength / 2f));
                    return solid.All(c => (c.ClosestPoint(p) - p).magnitude > 0.001f);
                }).Select(k => (k + 1).ToString()).ToList();
                run.Check(label + (inLips > 0 ? $": every drawn round below the feed lips has its middle inside the magazine's body" : ": every drawn round below the top one has its middle inside the magazine's body"), outside.Count == 0,
                          outside.Count == 0 ? $"{System.Math.Max(0, poses.Length - 1 - inLips)} inside" : "outside: round " + string.Join(", ", outside));
            }

            // a follower the package draws (a node under the template's follower): its middle, along the stack, under the
            // last round's middle by a third of a round width to three. A follower left at the top, or one that does not
            // follow the stack's direction, is outside that. Its middle and not its top: the corners of a raked follower's
            // box reach up past the round that sits on it
            var fol = m.FollowerTransform;
            var drawn = fol != null ? fol.GetComponentsInChildren<MeshRenderer>(false).Where(r => r.enabled).ToList() : null;
            if (drawn == null || drawn.Count == 0)
            {
                run.Log(label + ": it draws no follower, so its place is not checked");
                return;
            }
            var down = (poses[poses.Length - 1].position - poses[0].position).normalized;
            float last = Vector3.Dot(poses[poses.Length - 1].position, down);
            var all = drawn[0].bounds;
            foreach (var r in drawn) all.Encapsulate(r.bounds);
            float gap = (Vector3.Dot(mag.transform.InverseTransformPoint(all.center), down) - last) / width;
            run.Check(label + ": the drawn follower rides under the last round", gap >= 0.33f && gap <= 3f,
                      $"its middle {gap:F2} round widths under the last round's middle");
        }
    }
}
