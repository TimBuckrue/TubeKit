// COPY of src\Items\Backend\Templates\MagazineStack.cs (TubeKit). Do not edit here: edit the original and run tools\sync_unity_shared.py.
// The stack rule of a magazine made from a template, in one place for the run time and for TubeKit for Unity's round
// preview. Unity-free: the offline test (tests\stack) compiles it on .NET and checks it against a Python reference on
// the same vectors, and the Unity package has a copy (tools\sync_unity_shared.py).
//
// Three parts:
// - What a package changes on the template's round list (MagazineTemplates.Edit calls these): the capacity, the stack
//   lengthened to it, the spacing, the straight length, the curve, the step per round, the rounds drawn, the top
//   round moved (for a fit of the package's own, and from format 9 for any fit), and format 9's lean of the stack's
//   line.
// - Format 4's top steps (MagazineSteps calls these): the length along the stack from the top round to round k, the
//   game's and the package's, and when a stack takes them.
// - The game's own placing of a round list's rounds, its follower, and its dummy rounds for a number of rounds loaded,
//   in TubeKit's words: the preview draws with it, and the templates-preview suite checks it against the game's
//   Magazine.CalcRoundPoses on built magazines. The run time never places rounds itself: the game does.
//
// How the game places them, for a round list of one column or two (the arrangements 0, 1, and 2):
// - n rounds loaded, and the follower's d dummy rounds (rounds the follower carries, drawn under the last round) placed
//   as if at least DummyStart rounds were loaded. The rounds placed are the loaded ones, then the dummy ones: t of them.
// - Round i sits s(i) along the stack from the top round: s(0) = 0, and each step is the spacing, times the cosine of
//   round i's angle across to its column on two columns. Up to the straight length the stack runs along Axis, then it
//   bends about Curve Axis x Axis at the curvature (1 / radius, its sign the side), and the rounds turn with the bend.
// - On two columns each round steps across, along Curve Axis x Axis, by half the spacing times the sine of its angle,
//   to one side or the other by turns. The side of the top round goes by whether t is odd, and by Start Side. Two
//   columns that feed from the middle keep the first Straight Rounds below the top in line, then blend to the full
//   angle over Blend Rounds.
// - The step per round is added i times, in each round's turned frame, and its turn after each step.
// - Only the top Visible Rounds of the loaded ones are drawn.
// - The follower, when it moves by the stack: its rest pose plus its first round offset, carried along the stack by
//   the last placed round's length (or the next one's, with By Last Round) plus its column offset, and turned by the
//   bend about the top round. With nothing placed it stays at rest.
// - The follower's rest pose is taken in its parent's frame, which is the magazine's own frame for a follower that is a
//   direct child of the magazine. From v200609 the game reads followerInitialPose in the magazine's frame for a
//   follower under any other object, and turns CalcRoundPoses' follower back into the parent's frame, so for such a
//   follower the two builds differ and this rule follows the older one. No magazine of v200609 has such a follower:
//   every follower is a direct child of the object its Magazine is on, and a package's magazine keeps its template's
//   follower (magazine.follower only draws a node under it). Should a build add one, the rule must follow the running
//   build for that case.
//
// A rotation is a quaternion [x, y, z, w] in Unity's order, a place is [x, y, z] in meters, in the magazine's frame.
using System;

namespace TubeKit.Backend
{
    /// <summary>a round list's numbers, as the game's Magazine.MagazineRoundContainer has them, and its follower's</summary>
    internal sealed class StackColumn
    {
        /// <summary>0 one column, 1 two columns fed from the middle, 2 two columns fed from both sides, 3 places of its own</summary>
        internal int Arrangement;
        internal int Capacity, VisibleRounds;
        /// <summary>RoundDiameter: the step from one round to the next</summary>
        internal float Spacing;
        internal float[] TopPos = { 0, 0, 0 }, TopRot = { 0, 0, 0, 1 };
        internal float[] PerRoundPos = { 0, 0, 0 }, PerRoundRot = { 0, 0, 0, 1 };
        internal float[] Axis = { 0, -1, 0 }, CurveAxis = { 0, 0, 1 };
        internal float Curvature, Straight;
        /// <summary>ColumnUseRoundLength: the game steps by each loaded round's length. Placed here by Spacing</summary>
        internal bool RoundLength;
        /// <summary>degrees</summary>
        internal float DoubleAngle;
        internal bool StartSide;
        internal int StraightRounds, BlendRounds = 1;
        /// <summary>the follower moves by the stack (the game's FollowerAnimateMode.TransformAutomatic)</summary>
        internal bool FollowerMoves;
        /// <summary>the follower's rest pose, its local pose in its parent, or null for no follower</summary>
        internal float[] FollowerRestPos, FollowerRestRot;
        /// <summary>the follower's parent in the magazine's frame, or null when it is the magazine's root</summary>
        internal float[] FollowerParentPos, FollowerParentRot;
        internal float FollowerOffset;
        internal float[] FollowerPosePos = { 0, 0, 0 }, FollowerPoseRot = { 0, 0, 0, 1 };
        internal bool FollowerByLastRound;
        internal int Dummies, DummyStart;
        /// <summary>format 4's top steps the game uses on this stack, or null</summary>
        internal float[] TopSteps;

        internal StackColumn Copy()
        {
            var c = (StackColumn)MemberwiseClone();
            c.TopPos = C(TopPos); c.TopRot = C(TopRot); c.PerRoundPos = C(PerRoundPos); c.PerRoundRot = C(PerRoundRot);
            c.Axis = C(Axis); c.CurveAxis = C(CurveAxis); c.FollowerRestPos = C(FollowerRestPos); c.FollowerRestRot = C(FollowerRestRot);
            c.FollowerParentPos = C(FollowerParentPos); c.FollowerParentRot = C(FollowerParentRot);
            c.FollowerPosePos = C(FollowerPosePos); c.FollowerPoseRot = C(FollowerPoseRot); c.TopSteps = C(TopSteps);
            return c;
        }

        static float[] C(float[] a) => a == null ? null : (float[])a.Clone();

        /// <summary>the arrangement's number from the game's name of it, or -1</summary>
        internal static int ArrangementOf(string name)
        {
            switch (name)
            {
                case "SingleColumn": return 0;
                case "DoubleColumnSingleFeed": return 1;
                case "DoubleColumnDoubleFeed": return 2;
                case "Custom": return 3;
                default: return -1;
            }
        }

        internal static string ArrangementName(int a) =>
            a == 0 ? "SingleColumn" : a == 1 ? "DoubleColumnSingleFeed" : a == 2 ? "DoubleColumnDoubleFeed" : a == 3 ? "Custom" : a.ToString();
    }

    /// <summary>where a round list's rounds, dummy rounds, and follower are for a number of rounds loaded</summary>
    internal sealed class StackPlaces
    {
        /// <summary>the drawn rounds, top first</summary>
        internal float[][] RoundPos, RoundRot;
        internal float[][] DummyPos, DummyRot;
        /// <summary>the follower in the magazine's frame, or null when it does not move by the stack</summary>
        internal float[] FollowerPos, FollowerRot;
        /// <summary>the rounds the game places: the loaded ones and the dummy ones</summary>
        internal int Placed;
    }

    internal static class MagazineStack
    {
        /// <summary>Unity's Mathf.Deg2Rad</summary>
        internal const float Deg2Rad = 0.0174532924f;

        // ------------------------------------------------------------------------------------------------ the package
        /// <summary>the length one more round adds to a stack: the measured G-pistol double stack is 0.57 of the round's diameter</summary>
        internal static float Pitch(int arrangement, float spacing) => (uint)(arrangement - 1) < 2u ? spacing * 0.57f : spacing;

        /// <summary>the template's straight length with its stack lengthened to the capacity: a curved stack bends after its straight part</summary>
        internal static float Lengthened(float straight, float curvature, int old, int cap, int arrangement, float spacing)
        {
            if (cap > old && curvature != 0f) straight += (cap - old) * Pitch(arrangement, spacing);
            return straight;
        }

        /// <summary>the curvature a package's stack leaves: none when straightened, 1 / radius on the template's side, else the template's</summary>
        internal static float Curvature(float old, PkgStack s)
        {
            if (s.Straighten) return 0f;
            if (s.CurveRadius.HasValue && s.CurveRadius.Value > 0f) return (old < 0f ? -1f : 1f) / s.CurveRadius.Value;
            return old;
        }

        /// <summary>the step per round a package's stack leaves: each part the package sets, else the template's</summary>
        internal static void PerRound(PkgStack s, float[] pos, float[] rot, out float[] newPos, out float[] newRot)
        {
            newPos = s.PerRoundPos != null ? new[] { s.PerRoundPos[0], s.PerRoundPos[1], s.PerRoundPos[2] } : new[] { pos[0], pos[1], pos[2] };
            newRot = s.PerRoundRot != null ? Norm(new[] { s.PerRoundRot[0], s.PerRoundRot[1], s.PerRoundRot[2], s.PerRoundRot[3] }) : new[] { rot[0], rot[1], rot[2], rot[3] };
        }

        /// <summary>the rounds drawn: the package's, else every round of the new capacity for a template that draws all it holds</summary>
        internal static int Visible(int? set, int oldMax, int old, int cap) => set ?? (oldMax >= old ? cap : Math.Min(oldMax, cap));

        /// <summary>ItemBuilder.Norm's rule: length 1, or no rotation for a quaternion of almost no length</summary>
        internal static float[] Norm(float[] q)
        {
            float m = (float)Math.Sqrt(q[0] * q[0] + q[1] * q[1] + q[2] * q[2] + q[3] * q[3]);
            return m < 1e-6f ? new float[] { 0, 0, 0, 1 } : new[] { q[0] / m, q[1] / m, q[2] / m, q[3] / m };
        }

        /// <summary>
        /// the round list as a package leaves it, from the template's (not changed). ownFit: the magazine has a fit of the
        /// package's own, so a top round of its own is used. topIgnored is true when the package sets a top round the
        /// template's fit keeps. stepsNo is why top steps are not used, or null
        /// </summary>
        internal static StackColumn Apply(StackColumn template, PkgMagazine m, bool ownFit, out bool topIgnored, out string stepsNo)
        {
            var c = template.Copy();
            topIgnored = false;
            stepsNo = null;
            int old = c.Capacity;
            int cap = m.Capacity ?? old;
            if (m.Stack == null) c.Straight = Lengthened(c.Straight, c.Curvature, old, cap, c.Arrangement, c.Spacing);
            else
            {
                var s = m.Stack;
                if (s.Spacing.HasValue) c.Spacing = s.Spacing.Value;
                if (s.Straight.HasValue) c.Straight = s.Straight.Value;
                c.Curvature = Curvature(c.Curvature, s);
                if (s.PerRoundPos != null || s.PerRoundRot != null)
                {
                    PerRound(s, c.PerRoundPos, c.PerRoundRot, out var pp, out var pr);
                    c.PerRoundPos = pp;
                    c.PerRoundRot = pr;
                }
            }
            c.Capacity = cap;
            c.VisibleRounds = Visible(m.VisibleRounds, c.VisibleRounds, old, cap);
            if (m.Stack != null && (m.Stack.TopPos != null || m.Stack.TopRot != null))
            {
                if (!ownFit && !m.Stack.TopAnyFit) topIgnored = true;
                else MoveTop(c, m.Stack.TopPos, m.Stack.TopRot);
            }
            if (m.Stack?.Lean != null) Lean(c, m.Stack.Lean.Value);
            c.TopSteps = null;
            if (m.Stack?.TopSteps != null)
            {
                stepsNo = StepsRefusal(c.Arrangement, c.RoundLength, c.Curvature, c.PerRoundRot, c.Axis);
                if (stepsNo == null) c.TopSteps = (float[])m.Stack.TopSteps.Clone();
            }
            return c;
        }

        /// <summary>
        /// MagazineTemplates.MoveTop's rule on the numbers: the top round to its new place and turn, the stack's direction
        /// turned with it, and the follower's rest pose moved by the same move about the old top round
        /// </summary>
        internal static void MoveTop(StackColumn c, float[] topPos, float[] topRot)
        {
            var oldPos = c.TopPos;
            var oldRot = c.TopRot;
            var newPos = topPos != null ? new[] { topPos[0], topPos[1], topPos[2] } : (float[])oldPos.Clone();
            var newRot = topRot != null ? Norm(topRot) : (float[])oldRot.Clone();
            var turn = Mul(newRot, Conj(oldRot));
            float[] P(float[] p) => Add(newPos, Rotate(turn, Sub(p, oldPos)));
            c.TopPos = P(oldPos);
            c.TopRot = Mul(turn, oldRot);
            c.Axis = Rotate(turn, c.Axis);
            c.CurveAxis = Rotate(turn, c.CurveAxis);
            if (c.FollowerRestPos == null) return;
            if (c.FollowerParentPos == null)
            {
                c.FollowerRestPos = P(c.FollowerRestPos);
                c.FollowerRestRot = Mul(turn, c.FollowerRestRot);
                return;
            }
            // the follower below another object: moved in the magazine's frame, its rest the new pose in its parent's
            var rootPos = Add(c.FollowerParentPos, Rotate(c.FollowerParentRot, c.FollowerRestPos));
            var rootRot = Mul(c.FollowerParentRot, c.FollowerRestRot);
            var inv = Conj(c.FollowerParentRot);
            c.FollowerRestPos = Rotate(inv, Sub(P(rootPos), c.FollowerParentPos));
            c.FollowerRestRot = Mul(inv, Mul(turn, rootRot));
        }

        /// <summary>
        /// format 9's lean: the turn that leans a stack's direction toward the top round's forward (+z of its turn) by
        /// degrees, about the top round. Null when the stack runs along the round, so it has no side to lean to
        /// </summary>
        internal static float[] LeanTurn(float[] topRot, float[] axis, float degrees)
        {
            var forward = Rotate(topRot, new float[] { 0, 0, 1 });
            var side = Cross(axis, forward);
            float al = (float)Math.Sqrt(axis[0] * axis[0] + axis[1] * axis[1] + axis[2] * axis[2]);
            float sl = (float)Math.Sqrt(side[0] * side[0] + side[1] * side[1] + side[2] * side[2]);
            if (al < 1e-6f || sl < al * 0.01f) return null;
            return AngleAxis(degrees, side);
        }

        /// <summary>
        /// MagazineTemplates.Lean's rule on the numbers: the stack's direction and its bend's direction turned by the
        /// lean. The rounds keep their turn, and the follower travels along the leaned line. False when there is no side
        /// </summary>
        internal static bool Lean(StackColumn c, float degrees)
        {
            if (degrees == 0f) return true;
            var turn = LeanTurn(c.TopRot, c.Axis, degrees);
            if (turn == null) return false;
            c.Axis = Rotate(turn, c.Axis);
            c.CurveAxis = Rotate(turn, c.CurveAxis);
            return true;
        }

        // ------------------------------------------------------------------------------------------------ top steps
        /// <summary>null when a stack takes top steps, else why not (MagazineSteps.Refusal's words)</summary>
        internal static string StepsRefusal(int arrangement, bool roundLength, float curvature, float[] perRoundRot, float[] axis)
        {
            if (arrangement != 0 && arrangement != 1)
                return "its stack is " + StackColumn.ArrangementName(arrangement) + ", and top steps take one column or two that feed from the middle";
            if (roundLength) return "its rounds are spaced by their length";
            if (curvature != 0f) return "its stack curves, and top steps take a straight stack";
            if (TurnDegrees(perRoundRot) > 0.01f) return "its stack turns once per round, and top steps take a straight stack";
            if (axis[0] * axis[0] + axis[1] * axis[1] + axis[2] * axis[2] < 1e-8f) return "its stack has no direction";
            return null;
        }

        /// <summary>Unity's Quaternion.Angle from no rotation, in degrees</summary>
        static float TurnDegrees(float[] q)
        {
            float dot = Math.Min(Math.Abs(q[3]), 1f);
            return dot > 1f - 0.000001f ? 0f : (float)Math.Acos(dot) * 2f * 57.29578f;
        }

        /// <summary>the game's length along the stack from the top round to round k</summary>
        internal static float GameLength(int arrangement, float spacing, float doubleAngle, int straightRounds, int blendRounds, int k)
        {
            float d = spacing;
            if (arrangement == 0) return k * d;
            float full = doubleAngle * Deg2Rad;
            int s = straightRounds, n = blendRounds;
            float len = 0f;
            for (int j = 0; j < k; j++)
            {
                float a = j > s ? (j == 0 || n + s < j ? full : full * ((float)(j - s) / (n + 1))) : 0f;
                len += d * (float)Math.Cos(a);
            }
            return len;
        }

        /// <summary>the package's length along the stack from the top round to round k: its steps, then the game's</summary>
        internal static float StepLength(int arrangement, float spacing, float doubleAngle, int straightRounds, int blendRounds, float[] steps, int k)
        {
            int m = Math.Min(k, steps.Length);
            float len = 0f;
            for (int j = 0; j < m; j++) len += steps[j];
            if (k > steps.Length)
                len += GameLength(arrangement, spacing, doubleAngle, straightRounds, blendRounds, k) - GameLength(arrangement, spacing, doubleAngle, straightRounds, blendRounds, steps.Length);
            return len;
        }

        /// <summary>how far round k moves along the stack's direction for the steps (the top round never moves)</summary>
        internal static float StepMove(int arrangement, float spacing, float doubleAngle, int straightRounds, int blendRounds, float[] steps, int k) =>
            k <= 0 ? 0f : StepLength(arrangement, spacing, doubleAngle, straightRounds, blendRounds, steps, k) - GameLength(arrangement, spacing, doubleAngle, straightRounds, blendRounds, k);

        // ------------------------------------------------------------------------------------------------ the game's rule
        /// <summary>
        /// where the game places the rounds, the dummy rounds, and the follower of a round list with this many rounds
        /// loaded, top steps included. Null for places of its own (arrangement 3), which the rule does not cover
        /// </summary>
        internal static StackPlaces Places(StackColumn c, int loaded)
        {
            if (c.Arrangement < 0 || c.Arrangement > 2) return null;
            int n = Math.Max(0, loaded);
            int dummies = Math.Max(0, c.Dummies);
            int first = dummies > 0 ? Math.Max(n, c.DummyStart) : n;
            int total = first + dummies;
            int max = Math.Max(0, c.VisibleRounds);
            int shown = n >= max ? max : n;
            var r = new StackPlaces
            {
                RoundPos = new float[shown][], RoundRot = new float[shown][],
                DummyPos = new float[dummies][], DummyRot = new float[dummies][], Placed = total,
            };
            for (int j = 0; j < dummies; j++) { r.DummyPos[j] = new float[] { 0, 0, 0 }; r.DummyRot[j] = new float[] { 0, 0, 0, 1 }; }
            bool follower = c.FollowerMoves && c.FollowerRestPos != null;
            if (follower) { r.FollowerPos = (float[])c.FollowerRestPos.Clone(); r.FollowerRot = (float[])c.FollowerRestRot.Clone(); }
            if (total < 1) return r;

            float d = c.Spacing;
            float full = c.DoubleAngle * Deg2Rad;
            var across = Cross(c.CurveAxis, c.Axis);
            int odd = total & 1;
            var bendPos = new float[] { 0, 0, 0 };
            var bendRot = new float[] { 0, 0, 0, 1 };
            float s = 0f, next = 0f;
            for (int i = 0; i < total; i++)
            {
                float angle = 0f;
                if (c.Arrangement == 1)
                    angle = i > c.StraightRounds ? (c.BlendRounds + c.StraightRounds < i ? full : full * ((float)(i - c.StraightRounds) / (c.BlendRounds + 1))) : 0f;
                else if (c.Arrangement == 2) angle = full;
                if (i < max || i == total - 1 || i >= first)
                {
                    if (c.Straight < s) Bend(s - c.Straight, c.Curvature, c.Axis, c.CurveAxis, out bendPos, out bendRot);
                    float along = s < c.Straight ? s : c.Straight;
                    var pos = new[]
                    {
                        c.TopPos[0] + bendPos[0] + c.Axis[0] * along,
                        c.TopPos[1] + bendPos[1] + c.Axis[1] * along,
                        c.TopPos[2] + bendPos[2] + c.Axis[2] * along,
                    };
                    var rot = Mul(bendRot, c.TopRot);
                    if (c.Arrangement != 0)
                    {
                        float half = d * (float)Math.Sin(angle) * 0.5f;
                        bool plus = (odd != (c.StartSide ? 1 : 0)) ^ ((i & 1) == 1);
                        float side = plus ? half : -half;
                        pos = new[] { across[0] * side + pos[0], across[1] * side + pos[1], across[2] * side + pos[2] };
                    }
                    AddPerRound(i, c.PerRoundPos, c.PerRoundRot, ref pos, ref rot);
                    // only loaded rounds are drawn: a place the dummy rounds' start counts past them is not
                    if (i < first) { if (i < shown) { r.RoundPos[i] = pos; r.RoundRot[i] = rot; } }
                    else { r.DummyPos[i - first] = pos; r.DummyRot[i - first] = rot; }
                }
                next = c.Arrangement == 0 ? s + d : s + d * (float)Math.Cos(angle);
                if (i < total - 1) s = next;
            }

            if (follower)
            {
                // the follower: carried along the stack under the last placed round, turned by the bend about the top round
                var fp = Add(c.FollowerRestPos, c.FollowerPosePos);
                var fr = Mul(c.FollowerPoseRot, c.FollowerRestRot);
                float l = s;
                if (c.FollowerByLastRound || c.FollowerOffset != 0f)
                {
                    l = (c.FollowerByLastRound ? next : s) + c.FollowerOffset;
                    if (c.Straight < l) Bend(l - c.Straight, c.Curvature, c.Axis, c.CurveAxis, out bendPos, out bendRot);
                }
                float along = l < c.Straight ? l : c.Straight;
                var toTop = Sub(c.TopPos, c.FollowerRestPos);
                var turned = Rotate(bendRot, toTop);
                r.FollowerRot = Mul(bendRot, fr);
                r.FollowerPos = new[]
                {
                    fp[0] + bendPos[0] + c.Axis[0] * along - (turned[0] - toTop[0]),
                    fp[1] + bendPos[1] + c.Axis[1] * along - (turned[1] - toTop[1]),
                    fp[2] + bendPos[2] + c.Axis[2] * along - (turned[2] - toTop[2]),
                };
            }

            if (c.TopSteps != null && StepsRefusal(c.Arrangement, c.RoundLength, c.Curvature, c.PerRoundRot, c.Axis) == null)
            {
                // MagazineSteps' move along the stack's direction: each round under the top one, the dummy rounds, the follower
                float Move(int k) => StepMove(c.Arrangement, c.Spacing, c.DoubleAngle, c.StraightRounds, c.BlendRounds, c.TopSteps, k);
                for (int k = 1; k < shown; k++) r.RoundPos[k] = Add(r.RoundPos[k], Scale(c.Axis, Move(k)));
                for (int j = 0; j < dummies; j++) r.DummyPos[j] = Add(r.DummyPos[j], Scale(c.Axis, Move(first + j)));
                int last = first + dummies - 1;
                if (follower && last >= 1) r.FollowerPos = Add(r.FollowerPos, Scale(c.Axis, Move(last)));
            }
            return r;
        }

        /// <summary>the game's bend of a stack past its straight part: the place and turn at a length along the curve</summary>
        internal static void Bend(float distance, float curvature, float[] axis, float[] curveAxis, out float[] pos, out float[] rot)
        {
            float a = Math.Abs(curvature);
            if (Math.Abs(0f - curvature) < Math.Max(a * 1e-6f, float.Epsilon * 8f))
            {
                pos = new[] { axis[0] * distance, axis[1] * distance, axis[2] * distance };
                rot = new float[] { 0, 0, 0, 1 };
                return;
            }
            float radius = 1f / curvature;
            float angle = distance / radius;
            float sin = (float)Math.Sin(angle), cos = (float)Math.Cos(angle);
            float back = 0f - sin * radius;
            float side = radius * (cos + -1f);
            pos = new[]
            {
                curveAxis[0] * side - axis[0] * back,
                curveAxis[1] * side - axis[1] * back,
                curveAxis[2] * side - axis[2] * back,
            };
            rot = AngleAxis(angle * 57.29578f, Cross(curveAxis, axis));
        }

        /// <summary>the step per round added index times, each in the round's turned frame, then its turn</summary>
        internal static void AddPerRound(int index, float[] stepPos, float[] stepRot, ref float[] pos, ref float[] rot)
        {
            if (index < 1) return;
            float dx = stepPos[0], dy = stepPos[1], dz = stepPos[2];
            bool samePos = dx * dx + dy * dy + dz * dz < 9.99999944E-11f;
            bool sameRot = stepRot[3] > 1f - 0.000001f;
            if (samePos && sameRot) return;
            if (stepRot[3] > 0.999999f)
            {
                var v = Rotate(rot, new[] { dx * index, dy * index, dz * index });
                pos = Add(pos, v);
                return;
            }
            for (int k = index; k >= 1; k--)
            {
                pos = Add(pos, Rotate(rot, stepPos));
                rot = Mul(rot, stepRot);
            }
        }

        // ------------------------------------------------------------------------------------------------ math
        /// <summary>a * b, as Unity's Quaternion operator: b first, then a</summary>
        internal static float[] Mul(float[] a, float[] b) => new[]
        {
            a[3] * b[0] + a[0] * b[3] + a[1] * b[2] - a[2] * b[1],
            a[3] * b[1] + a[1] * b[3] + a[2] * b[0] - a[0] * b[2],
            a[3] * b[2] + a[2] * b[3] + a[0] * b[1] - a[1] * b[0],
            a[3] * b[3] - a[0] * b[0] - a[1] * b[1] - a[2] * b[2],
        };

        internal static float[] Conj(float[] q) => new[] { -q[0], -q[1], -q[2], q[3] };

        /// <summary>a vector turned by a quaternion, as Unity's Quaternion * Vector3</summary>
        internal static float[] Rotate(float[] q, float[] v)
        {
            float x = q[0] * 2f, y = q[1] * 2f, z = q[2] * 2f;
            float xx = q[0] * x, yy = q[1] * y, zz = q[2] * z, xy = q[0] * y, xz = q[0] * z, yz = q[1] * z;
            float wx = q[3] * x, wy = q[3] * y, wz = q[3] * z;
            return new[]
            {
                (1f - (yy + zz)) * v[0] + (xy - wz) * v[1] + (xz + wy) * v[2],
                (xy + wz) * v[0] + (1f - (xx + zz)) * v[1] + (yz - wx) * v[2],
                (xz - wy) * v[0] + (yz + wx) * v[1] + (1f - (xx + yy)) * v[2],
            };
        }

        /// <summary>a turn of degrees about an axis, as Unity's Quaternion.AngleAxis. No turn about an axis of no length</summary>
        internal static float[] AngleAxis(float degrees, float[] axis)
        {
            float len = (float)Math.Sqrt(axis[0] * axis[0] + axis[1] * axis[1] + axis[2] * axis[2]);
            if (len < 1e-6f) return new float[] { 0, 0, 0, 1 };
            float half = degrees * Deg2Rad * 0.5f;
            float s = (float)Math.Sin(half) / len;
            return new[] { axis[0] * s, axis[1] * s, axis[2] * s, (float)Math.Cos(half) };
        }

        internal static float[] Cross(float[] a, float[] b) => new[] { a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0] };

        static float[] Add(float[] a, float[] b) => new[] { a[0] + b[0], a[1] + b[1], a[2] + b[2] };

        static float[] Sub(float[] a, float[] b) => new[] { a[0] - b[0], a[1] - b[1], a[2] - b[2] };

        static float[] Scale(float[] a, float k) => new[] { a[0] * k, a[1] * k, a[2] * k };
    }
}
