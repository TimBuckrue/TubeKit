// TubeKit's own joint limits. The game has none: a shape may turn any joint any way. These keep a handle or a slider
// from bending a finger the wrong way. One switch in the tool turns them off for an odd grip.
//
// Each limit is measured against the rest shape (the open hand of the hand sheet), in the joint's own frame, where the
// bone runs along z toward the next joint and the palm is on the -y side:
//   flex    the turn about x: positive closes the finger toward the palm
//   spread  the turn about y: the knuckle's sideways turn, positive toward the little finger on the right hand
//   twist   the turn about z, along the bone
// in degrees, for the right hand. The left hand is its mirror: its spread and twist turn the other way, so its own
// numbers are negated before the check. A joint is turned twist first, then swing (flex and spread together).
//
// The ranges take in the game's own grips with a little room, and stop the joints going where a finger cannot. A joint the author has not turned yet may already be
// outside: a limit then stretches to where the joint is, so a handle never makes it jump.
using System;
using TubeKit.Backend;

namespace TubeKit.Unity.Editor
{
    internal struct JointLimit
    {
        internal double FlexMin, FlexMax, SpreadMin, SpreadMax, TwistMin, TwistMax;

        internal JointLimit(double flexMin, double flexMax, double spreadMin, double spreadMax, double twistMin, double twistMax)
        {
            FlexMin = flexMin; FlexMax = flexMax;
            SpreadMin = spreadMin; SpreadMax = spreadMax;
            TwistMin = twistMin; TwistMax = twistMax;
        }
    }

    internal static class HandLimits
    {
        // ------------------------------------------------------------------------------------------------ the data
        /// <summary>By joint index (HandJoints). Degrees against the rest shape, right-hand signs.</summary>
        internal static readonly JointLimit[] Table =
        {
            // palm: a frame of the hand, not a joint that bends. A degree each way, no more.
            new JointLimit(-1, 1, -1, 1, -1, 1),
            // wrist: moved and turned by its own handle, never by a limit.
            new JointLimit(-180, 180, -180, 180, -180, 180),

            // thumb1, the thumb's base: it moves two ways, across the palm (flex) and away from it (spread), with some
            // roll as it crosses.
            new JointLimit(-40, 40, -45, 35, -45, 40),
            // thumb2, the thumb's knuckle: closes far, barely opens past the rest shape, with some sideways play.
            new JointLimit(-10, 85, -25, 50, -40, 45),
            // thumb3, the thumb's end joint: a hinge that opens a little past the rest shape and closes far.
            new JointLimit(-35, 105, -25, 12, -25, 8),
            // thumb4, the tip: no joint.
            new JointLimit(0, 0, 0, 0, 0, 0),

            // index1, in the palm: moves a few degrees with the hand's arch.
            new JointLimit(-10, 12, -8, 18, -12, 20),
            // index2, the knuckle: closes 90, opens 15 past straight, spreads both ways.
            new JointLimit(-15, 90, -35, 20, -25, 12),
            // index3, the middle joint: a hinge, nearly straight at rest, so it opens only a little.
            new JointLimit(-5, 110, -12, 12, -6, 24),
            // index4, the end joint: a hinge, a little open at rest, so it closes further than the others.
            new JointLimit(-5, 118, -12, 30, -8, 26),
            // index5, the tip: no joint.
            new JointLimit(0, 0, 0, 0, 0, 0),

            // middle1, in the palm: barely moves.
            new JointLimit(-5, 12, -8, 18, -10, 18),
            // middle2, the knuckle: spreads least of the four.
            new JointLimit(-15, 90, -18, 18, -27, 18),
            // middle3: a hinge. The rest shape is partly closed, so it opens back to straight.
            new JointLimit(-32, 82, -10, 14, -10, 10),
            // middle4: a hinge, partly closed at rest.
            new JointLimit(-25, 80, -6, 22, -3, 21),
            // middle5, the tip: no joint.
            new JointLimit(0, 0, 0, 0, 0, 0),

            // ring1, in the palm: a little more than the middle one, as the hand cups.
            new JointLimit(-6, 12, -6, 16, -10, 21),
            // ring2, the knuckle: turns sideways mostly toward the middle finger.
            new JointLimit(-15, 88, -25, 12, -29, 18),
            // ring3: a hinge, well closed at rest, so it opens a long way back to straight.
            new JointLimit(-48, 65, -4, 10, -7, 11),
            // ring4: a hinge, partly closed at rest.
            new JointLimit(-35, 70, -8, 7, -7, 6),
            // ring5, the tip: no joint.
            new JointLimit(0, 0, 0, 0, 0, 0),

            // little1: the little finger's palm bone moves most of the four, cupping the hand.
            new JointLimit(-15, 15, -10, 18, -37, 15),
            // little2, the knuckle: spreads most of the four.
            new JointLimit(-16, 88, -40, 14, -47, 18),
            // little3: a hinge, well closed at rest.
            new JointLimit(-42, 62, -15, 18, -20, 13),
            // little4: a hinge, well closed at rest.
            new JointLimit(-45, 60, -3, 32, -3, 36),
            // little5, the tip: no joint.
            new JointLimit(0, 0, 0, 0, 0, 0),
        };

        // ------------------------------------------------------------------------------------------------ the angles
        /// <summary>
        /// A joint's turn against the rest shape as flex, spread, and twist in degrees, in right-hand signs: rel =
        /// swing * twist, twist about z, swing about an axis across the bone.
        /// </summary>
        internal static void Angles(Q4 rel, bool left, out double flex, out double spread, out double twist)
        {
            var q = rel.Normalized.Canonical;
            // the twist: q's part about z
            var t = new Q4(0, 0, q.Z, q.W);
            double tn = Math.Sqrt(t.Z * t.Z + t.W * t.W);
            t = tn < 1e-12 ? Q4.Identity : new Q4(0, 0, t.Z / tn, t.W / tn);
            var swing = (q * t.Inverse).Normalized.Canonical;
            var sv = swing.ToVector();
            const double deg = 180.0 / Math.PI;
            flex = sv.X * deg;
            spread = sv.Y * deg;
            twist = 2.0 * Math.Atan2(t.Z, t.W) * deg;
            if (twist > 180) twist -= 360;
            if (twist < -180) twist += 360;
            if (left) { spread = -spread; twist = -twist; }
        }

        /// <summary>The turn against the rest shape made of flex, spread, and twist in degrees, in right-hand signs.</summary>
        internal static Q4 FromAngles(double flex, double spread, double twist, bool left)
        {
            if (left) { spread = -spread; twist = -twist; }
            const double rad = Math.PI / 180.0;
            var swing = Q4.FromVector(new V3(flex * rad, spread * rad, 0));
            var tw = Q4.AxisAngle(V3.Forward, twist * rad);
            return (swing * tw).Normalized;
        }

        static double Clamp(double v, double lo, double hi, double from)
        {
            // a limit stretches to where the joint was, so it never jumps
            lo = Math.Min(lo, from);
            hi = Math.Max(hi, from);
            return v < lo ? lo : v > hi ? hi : v;
        }

        /// <summary>
        /// A joint's drawn rotation kept within its limit, against its rest rotation. from: the drawn rotation before
        /// the change, whose angles the limit stretches to take in. True when it had to be held back.
        /// </summary>
        internal static bool Hold(int joint, bool left, Q4 rest, Q4 from, ref Q4 drawn) => Hold(joint, left, rest, from, ref drawn, out _);

        /// <summary>
        /// The same, and which limit held it back, such as "index3 twist limit": the one it went furthest past. Null when
        /// none did.
        /// </summary>
        internal static bool Hold(int joint, bool left, Q4 rest, Q4 from, ref Q4 drawn, out string which)
        {
            which = null;
            if (joint < 0 || joint >= Table.Length || joint == HandJoints.Wrist) return false;
            var lim = Table[joint];
            var ri = rest.Inverse;
            Angles(ri * drawn, left, out double f, out double s, out double t);
            Angles(ri * from, left, out double f0, out double s0, out double t0);
            double cf = Clamp(f, lim.FlexMin, lim.FlexMax, f0), cs = Clamp(s, lim.SpreadMin, lim.SpreadMax, s0), ct = Clamp(t, lim.TwistMin, lim.TwistMax, t0);
            double df = Math.Abs(cf - f), ds = Math.Abs(cs - s), dt = Math.Abs(ct - t);
            if (df < 1e-9 && ds < 1e-9 && dt < 1e-9) return false;
            string axis = df >= ds && df >= dt ? "flex" : ds >= dt ? "spread" : "twist";
            which = HandJoints.Names[joint] + " " + axis + " limit";
            drawn = (rest * FromAngles(cf, cs, ct, left)).Normalized;
            return true;
        }

        /// <summary>True when the joint's drawn rotation is within its limit, within tolerance degrees.</summary>
        internal static bool Within(int joint, bool left, Q4 rest, Q4 drawn, double tolerance = 0.01)
        {
            if (joint < 0 || joint >= Table.Length || joint == HandJoints.Wrist) return true;
            var lim = Table[joint];
            Angles(rest.Inverse * drawn, left, out double f, out double s, out double t);
            return f >= lim.FlexMin - tolerance && f <= lim.FlexMax + tolerance && s >= lim.SpreadMin - tolerance && s <= lim.SpreadMax + tolerance
                   && t >= lim.TwistMin - tolerance && t <= lim.TwistMax + tolerance;
        }
    }
}
