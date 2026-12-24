// MagazineStack's numbers read from the game's magazines: the template sheet writes a template's round list with them
// (TemplateSheetRead), so TubeKit for Unity's round preview places rounds from the same numbers, and the templates
// suite's preview checks compare MagazineStack.Places with the game's own Magazine.CalcRoundPoses on built magazines
// (Compare, called by reflection from tests\templates). Nothing here changes a magazine.
//
// Game side (v200599): Magazine (RoundContainers, FollowerTransform, FollowerMode, private followerDummyRounds and
// followerInitialPose, RoundCount, CalcRoundPoses), Magazine.MagazineRoundContainer (Arrangement, Capacity,
// MaxVisibleRounds, RoundDiameter, FirstRoundPos, PerRoundOffset, ColumnAxis, ColumnCurvatureAxis, ColumnCurvature,
// ColumnStraightLength, ColumnUseRoundLength, DoubleColumnAngle, DoubleColumnStartSide, SingleFeedStraightRounds,
// SingleFeedInterpolatedRounds, FollowerFirstRoundColumnOffset, FollowerFirstRoundPoseOffset, FollowerOffsetByLastRound,
// FollowerDummyRoundStartIndex), SerializableObjectRoot._itemDef.
using System;
using System.Globalization;
using System.Runtime.CompilerServices;
using Footlong;
using Footlong.Content;
using Footlong.Serialization;
using UnityEngine;

namespace TubeKit.Backend
{
    internal static class MagazineStackGame
    {
        /// <summary>
        /// a round list's numbers in the magazine's frame. live: the magazine woke, so the follower's rest pose is the
        /// one it read then, else the follower's pose as it lies (a prefab or a copy that did not wake). Null when the
        /// list is missing
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static StackColumn ColumnOf(Magazine mag, int list, bool live)
        {
            var rcs = mag != null ? mag.RoundContainers : null;
            if (rcs == null || list < 0 || list >= rcs.Length || rcs[list] == null) return null;
            var rc = rcs[list];
            var first = rc.FirstRoundPos;
            var c = new StackColumn
            {
                Arrangement = (int)rc.Arrangement,
                Capacity = rc.Capacity,
                VisibleRounds = rc.MaxVisibleRounds,
                Spacing = rc.RoundDiameter,
                TopPos = first != null ? V(first.localPosition) : new float[] { 0, 0, 0 },
                TopRot = first != null ? Q(first.localRotation) : new float[] { 0, 0, 0, 1 },
                PerRoundPos = V(rc.PerRoundOffset.position),
                PerRoundRot = Q(rc.PerRoundOffset.rotation),
                Axis = V(rc.ColumnAxis),
                CurveAxis = V(rc.ColumnCurvatureAxis),
                Curvature = rc.ColumnCurvature,
                Straight = rc.ColumnStraightLength,
                RoundLength = rc.ColumnUseRoundLength,
                DoubleAngle = rc.DoubleColumnAngle,
                StartSide = rc.DoubleColumnStartSide,
                StraightRounds = rc.SingleFeedStraightRounds,
                BlendRounds = rc.SingleFeedInterpolatedRounds,
                FollowerMoves = mag.FollowerMode == Magazine.FollowerAnimateMode.TransformAutomatic,
                FollowerOffset = rc.FollowerFirstRoundColumnOffset,
                FollowerPosePos = V(rc.FollowerFirstRoundPoseOffset.position),
                FollowerPoseRot = Q(rc.FollowerFirstRoundPoseOffset.rotation),
                FollowerByLastRound = rc.FollowerOffsetByLastRound,
                Dummies = (TemplateFields.Get<Transform[]>(mag, "followerDummyRounds", null) ?? new Transform[0]).Length,
                DummyStart = rc.FollowerDummyRoundStartIndex,
            };
            var f = mag.FollowerTransform;
            if (f != null)
            {
                var rest = live ? TemplateFields.Get(mag, "followerInitialPose", new Pose(f.localPosition, f.localRotation)) : new Pose(f.localPosition, f.localRotation);
                c.FollowerRestPos = V(rest.position);
                c.FollowerRestRot = Q(rest.rotation);
                var mt = mag.transform;
                if (f.parent != null && f.parent != mt)
                {
                    c.FollowerParentPos = V(mt.InverseTransformPoint(f.parent.position));
                    c.FollowerParentRot = Q(Quaternion.Inverse(mt.rotation) * f.parent.rotation);
                }
            }
            return c;
        }

        /// <summary>the top steps the game draws on this magazine (MagazineSteps), or null</summary>
        internal static float[] StepsOf(Magazine mag) => MagazineSteps.Steps.IsAvailable ? MagazineSteps.StepsFor(mag) : null;

        /// <summary>
        /// the round list of a built magazine of a package as MagazineStack.Apply makes it from its template's: the
        /// template magazine's numbers (a woken copy of the game's own magazine) with the package's changes. Null when
        /// the magazine is not a package's
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static StackColumn FromTemplate(Magazine template, Magazine built, int list)
        {
            var t = ItemOf(built);
            if (t == null || t.Data?.Magazine == null) return null;
            var c = ColumnOf(template, list, true);
            if (c == null) return null;
            return MagazineStack.Apply(c, t.Data.Magazine, t.OwnFits, out _, out _);
        }

        /// <summary>
        /// MagazineStack.Places for the magazine's rounds now, against the game's own Magazine.CalcRoundPoses on its
        /// current round list: one line, and the worst distances (meters, degrees) over the rounds, the dummy rounds, and
        /// a follower that moves by the stack. ok is false when the counts differ or a place is past the limits
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static string Compare(Magazine mag, StackColumn column, float meters, float degrees, out bool ok)
        {
            ok = false;
            if (mag == null || column == null) return "no magazine or no numbers";
            int list = mag.CurrentRoundContainerIndex;
            Pose[] rounds, dummies;
            Pose follower;
            try { rounds = mag.CalcRoundPoses(list, out follower, out _, out dummies); }
            catch (Exception e) { return "the game's round poses: " + e.GetType().Name + ": " + e.Message; }
            int n = mag.RoundCount();
            var p = MagazineStack.Places(column, n);
            if (p == null) return "the rule does not place " + StackColumn.ArrangementName(column.Arrangement);
            if (p.RoundPos.Length != rounds.Length || p.DummyPos.Length != (dummies?.Length ?? 0))
                return $"{n} rounds: the game draws {rounds.Length} rounds and {dummies?.Length ?? 0} dummy rounds, the rule {p.RoundPos.Length} and {p.DummyPos.Length}";
            float worstM = 0f, worstD = 0f;
            string where = "";
            void Take(string what, Pose game, float[] pos, float[] rot)
            {
                float m = (game.position - new Vector3(pos[0], pos[1], pos[2])).magnitude;
                float d = Quaternion.Angle(game.rotation, new Quaternion(rot[0], rot[1], rot[2], rot[3]));
                if (m > worstM || d > worstD) where = what;
                worstM = System.Math.Max(worstM, m);
                worstD = System.Math.Max(worstD, d);
            }
            for (int k = 0; k < rounds.Length; k++) Take("round " + (k + 1), rounds[k], p.RoundPos[k], p.RoundRot[k]);
            for (int k = 0; k < p.DummyPos.Length; k++) Take("dummy round " + (k + 1), dummies[k], p.DummyPos[k], p.DummyRot[k]);
            var f = mag.FollowerTransform;
            if (p.FollowerPos != null && f != null)
            {
                // the game gives the follower's pose in its parent's frame: into the magazine's
                var mt = mag.transform;
                var parent = f.parent != null ? f.parent : mt;
                var pos = mt.InverseTransformPoint(parent.TransformPoint(follower.position));
                var rot = Quaternion.Inverse(mt.rotation) * parent.rotation * follower.rotation;
                Take("the follower", new Pose(pos, rot), p.FollowerPos, p.FollowerRot);
            }
            ok = worstM <= meters && worstD <= degrees;
            return string.Format(CultureInfo.InvariantCulture, "{0} rounds: {1} drawn, {2} dummy, follower {3}: worst {4:F3} mm and {5:F3} degrees{6}",
                                 n, rounds.Length, p.DummyPos.Length, p.FollowerPos != null ? "moves" : "does not move", worstM * 1000f, worstD,
                                 where.Length > 0 ? " (" + where + ")" : "");
        }

        static TemplateItem ItemOf(Magazine mag)
        {
            var sor = mag != null ? mag.GetComponent<SerializableObjectRoot>() : null;
            var def = sor != null ? TemplateFields.Get<object>(sor, "_itemDef", null) : null;
            string id = def is ExternalReference<ItemDef> r ? r.RefId : null;
            if (string.IsNullOrEmpty(id)) return null;
            foreach (var t in TemplateDefs.All())
                if (t.Kind == ItemKind.Magazine && t.ContentId == id) return t;
            return null;
        }

        static float[] V(Vector3 v) => new[] { v.x, v.y, v.z };

        static float[] Q(Quaternion q) => new[] { q.x, q.y, q.z, q.w };
    }
}
