// Format 4's magazine.stack.topSteps (docs\ITEM_PACKAGE.md, "A magazine"): the rounds just below the top one drawn at
// steps of the package's own. The game places round k of a straight stack at FirstRoundPos + ColumnAxis * L(k), plus a
// step across to its column, where L(k) is the sum of the steps above it: a whole RoundDiameter after a round that
// sits on the middle (the top round of a stack of two columns that feeds from the middle, and every round of one
// column), RoundDiameter * cos(angle) after a round at the columns' full angle, and a blend between for the rounds the
// container's SingleFeedStraightRounds and SingleFeedInterpolatedRounds name. A model whose witness holes were cut for
// a stack that starts closer under its top round reads high through them. No field of the game's container gives a
// first step shorter than the steps below it, so one postfix on Magazine.CalcRoundPoses moves each round k along
// ColumnAxis by L'(k) - L(k), where L'(k) is the package's steps added up for k up to their count, and past it the last
// of them plus the game's own steps from there (a constant move). The top round (k = 0) never moves, so the gun feeds
// from where it did. The follower, which rides under the last round (or under the follower's dummy rounds), and those
// dummy rounds move with the round they sit under. Feature Items.MagazineSteps, patched the first time a magazine
// with top steps is built.
//
// Only for a stack the move is exact on: one column or two that feed from the middle, straight (no curvature, no turn
// per round), its rounds spaced by RoundDiameter rather than by their own length. MagazineTemplates.Edit checks it on
// the copy and leaves the steps out with a warning otherwise.
//
// Game side (v200596): Magazine.CalcRoundPoses(int roundContainerIndex, out Pose followerPose, out float
// springCompression, out Pose[] dummyRoundPoses, int roundOffset, bool, bool), Magazine.RoundCount, RoundContainers,
// MagazineRoundContainer (Arrangement, RoundDiameter, ColumnAxis, ColumnCurvature, PerRoundOffset, ColumnUseRoundLength,
// DoubleColumnAngle, SingleFeedStraightRounds, SingleFeedInterpolatedRounds, FollowerDummyRoundStartIndex),
// SerializableObjectRoot._itemDef.
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using Footlong;
using Footlong.Content;
using Footlong.Serialization;
using HarmonyLib;
using UnityEngine;

namespace TubeKit.Backend
{
    internal static class MagazineSteps
    {
        internal static Feature Steps = new Feature("Items.MagazineSteps", FeatureState.Waiting);
        static bool tried;
        /// <summary>a magazine item's content ID to its top steps</summary>
        static readonly Dictionary<string, float[]> byItem = new Dictionary<string, float[]>(StringComparer.Ordinal);
        sealed class Box { internal float[] Steps; }
        static readonly ConditionalWeakTable<Magazine, Box> seen = new ConditionalWeakTable<Magazine, Box>();

        /// <summary>null when the container's stack takes top steps, else why not</summary>
        internal static string Refusal(Magazine.MagazineRoundContainer rc)
        {
            if (rc == null) return "the magazine has no round list";
            if (rc.Arrangement != Magazine.CartridgeArrangement.SingleColumn && rc.Arrangement != Magazine.CartridgeArrangement.DoubleColumnSingleFeed)
                return "its stack is " + rc.Arrangement + ", and top steps take one column or two that feed from the middle";
            if (rc.ColumnUseRoundLength) return "its rounds are spaced by their length";
            if (rc.ColumnCurvature != 0f) return "its stack curves, and top steps take a straight stack";
            if (Quaternion.Angle(rc.PerRoundOffset.rotation, Quaternion.identity) > 0.01f) return "its stack turns once per round, and top steps take a straight stack";
            if (rc.ColumnAxis.sqrMagnitude < 1e-8f) return "its stack has no direction";
            return null;
        }

        /// <summary>the item's steps, used from now on by every magazine of that content ID. Patches the game once</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static bool Use(string contentId, float[] steps)
        {
            if (!tried) Install();
            if (!Steps.IsAvailable) return false;
            lock (byItem) byItem[contentId] = steps;
            return true;
        }

        static void Install()
        {
            tried = true;
            var h = new Harmony(TubeKitInfo.Guid + "/" + Steps.Name);
            try
            {
                var m = AccessTools.Method(typeof(Magazine), "CalcRoundPoses");
                if (m == null) throw new MissingMethodException("Magazine", "CalcRoundPoses");
                foreach (var p in new[] { "roundContainerIndex", "followerPose", "dummyRoundPoses", "roundOffset" })
                    if (Array.Find(m.GetParameters(), x => x.Name == p) == null) throw new MissingMemberException("Magazine.CalcRoundPoses", p);
                h.Patch(m, postfix: new HarmonyMethod(typeof(MagazineSteps), nameof(AfterPoses)));
                Steps.SetAvailable();
            }
            catch (Exception e)
            {
                try { h.UnpatchSelf(); } catch (Exception) { }
                var inner = e is TargetInvocationException && e.InnerException != null ? e.InnerException : e;
                Steps.SetUnavailable("this game build is not as TubeKit knows it (" + inner.GetType().Name + ": " + inner.Message + ")");
                KitLog.Warning($"{Steps.Name} is off: {Steps.Reason}. Magazines draw the game's stack in place of their top steps.");
                KitLog.Debug(inner.ToString());
            }
        }

        /// <summary>the magazine's steps, or null: looked up by its item's content ID once per magazine</summary>
        static float[] StepsOf(Magazine mag)
        {
            if (seen.TryGetValue(mag, out var box)) return box.Steps;
            float[] steps = null;
            var sor = mag.GetComponent<SerializableObjectRoot>();
            var def = sor != null ? TemplateFields.Get<object>(sor, "_itemDef", null) : null;
            string id = def is ExternalReference<ItemDef> r ? r.RefId : null;
            if (id != null) lock (byItem) byItem.TryGetValue(id, out steps);
            seen.Add(mag, new Box { Steps = steps });
            return steps;
        }

        /// <summary>the game's length along the stack from the top round to round k (L(k) above)</summary>
        internal static float GameLength(Magazine.MagazineRoundContainer rc, int k)
        {
            float d = rc.RoundDiameter;
            if (rc.Arrangement == Magazine.CartridgeArrangement.SingleColumn) return k * d;
            float full = rc.DoubleColumnAngle * Mathf.Deg2Rad;
            int s = rc.SingleFeedStraightRounds, n = rc.SingleFeedInterpolatedRounds;
            float len = 0f;
            for (int j = 0; j < k; j++)
            {
                float a = j > s ? (j == 0 || n + s < j ? full : full * ((float)(j - s) / (n + 1))) : 0f;
                len += d * Mathf.Cos(a);
            }
            return len;
        }

        /// <summary>the package's length along the stack from the top round to round k (L'(k) above)</summary>
        internal static float StepLength(Magazine.MagazineRoundContainer rc, float[] steps, int k)
        {
            int m = System.Math.Min(k, steps.Length);
            float len = 0f;
            for (int j = 0; j < m; j++) len += steps[j];
            if (k > steps.Length) len += GameLength(rc, k) - GameLength(rc, steps.Length);
            return len;
        }

        static float Move(Magazine.MagazineRoundContainer rc, float[] steps, int k) =>
            k <= 0 ? 0f : StepLength(rc, steps, k) - GameLength(rc, k);

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void AfterPoses(Magazine __instance, int roundContainerIndex, int roundOffset, ref Pose followerPose, ref Pose[] dummyRoundPoses, Pose[] __result)
        {
            try
            {
                if (__instance == null || __result == null || byItem.Count == 0) return;
                var steps = StepsOf(__instance);
                if (steps == null) return;
                var list = __instance.RoundContainers;
                if (list == null || roundContainerIndex < 0 || roundContainerIndex >= list.Length) return;
                var rc = list[roundContainerIndex];
                if (Refusal(rc) != null) return;
                var axis = rc.ColumnAxis;
                for (int k = 1; k < __result.Length; k++) __result[k].position += axis * Move(rc, steps, k);
                int count = System.Math.Max(0, __instance.RoundCount() + roundOffset);
                int dummies = dummyRoundPoses != null ? dummyRoundPoses.Length : 0;
                int first = dummies > 0 ? System.Math.Max(count, rc.FollowerDummyRoundStartIndex) : count;
                for (int j = 0; j < dummies; j++) dummyRoundPoses[j].position += axis * Move(rc, steps, first + j);
                int last = first + dummies - 1;
                if (last >= 1) followerPose.position += axis * Move(rc, steps, last);
            }
            catch (Exception e)
            {
                KitLog.WarningOnce("tk-magsteps", "TubeKit could not draw a magazine's top steps: " + e.GetType().Name + ": " + e.Message);
            }
        }
    }
}
