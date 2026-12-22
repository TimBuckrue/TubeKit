// The hand tool's math, Unity-free so the same code runs in the editor and in the offline checks: vectors, rotations
// in Unity's convention (a * b turns by b first, then by a, as Unity's Quaternion operator), places, and 4 x 4 matrices.
// Doubles throughout: a finger is a chain of small numbers, and the drag of a handle repeats every frame.
using System;

namespace TubeKit.Unity.Editor
{
    internal struct V3
    {
        internal double X, Y, Z;

        internal V3(double x, double y, double z) { X = x; Y = y; Z = z; }

        internal static readonly V3 Zero = new V3(0, 0, 0);
        internal static readonly V3 Right = new V3(1, 0, 0);
        internal static readonly V3 Up = new V3(0, 1, 0);
        internal static readonly V3 Forward = new V3(0, 0, 1);

        public static V3 operator +(V3 a, V3 b) => new V3(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
        public static V3 operator -(V3 a, V3 b) => new V3(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
        public static V3 operator -(V3 a) => new V3(-a.X, -a.Y, -a.Z);
        public static V3 operator *(V3 a, double s) => new V3(a.X * s, a.Y * s, a.Z * s);
        public static V3 operator *(double s, V3 a) => new V3(a.X * s, a.Y * s, a.Z * s);

        internal static double Dot(V3 a, V3 b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;
        internal static V3 Cross(V3 a, V3 b) => new V3(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X);
        internal double Length => Math.Sqrt(X * X + Y * Y + Z * Z);
        internal static double Distance(V3 a, V3 b) => (a - b).Length;
        internal static V3 Lerp(V3 a, V3 b, double t) => a + (b - a) * t;

        internal V3 Normalized
        {
            get
            {
                double n = Length;
                return n < 1e-12 ? Zero : new V3(X / n, Y / n, Z / n);
            }
        }

        internal static V3 Of(float[] a) => a != null && a.Length >= 3 ? new V3(a[0], a[1], a[2]) : Zero;
        internal float[] ToFloats() => new[] { (float)X, (float)Y, (float)Z };

        public override string ToString() => "(" + X.ToString("0.#####") + ", " + Y.ToString("0.#####") + ", " + Z.ToString("0.#####") + ")";
    }

    internal struct Q4
    {
        internal double X, Y, Z, W;

        internal Q4(double x, double y, double z, double w) { X = x; Y = y; Z = z; W = w; }

        internal static readonly Q4 Identity = new Q4(0, 0, 0, 1);

        /// <summary>a * b: b first, then a.</summary>
        public static Q4 operator *(Q4 a, Q4 b) => new Q4(
            a.W * b.X + a.X * b.W + a.Y * b.Z - a.Z * b.Y,
            a.W * b.Y + a.Y * b.W + a.Z * b.X - a.X * b.Z,
            a.W * b.Z + a.Z * b.W + a.X * b.Y - a.Y * b.X,
            a.W * b.W - a.X * b.X - a.Y * b.Y - a.Z * b.Z);

        /// <summary>The vector turned by the rotation.</summary>
        public static V3 operator *(Q4 q, V3 v)
        {
            // v + 2w (u x v) + 2 u x (u x v), u the vector part
            var u = new V3(q.X, q.Y, q.Z);
            var t = V3.Cross(u, v) * 2.0;
            return v + t * q.W + V3.Cross(u, t);
        }

        internal Q4 Inverse
        {
            get
            {
                double n = X * X + Y * Y + Z * Z + W * W;
                return n < 1e-24 ? Identity : new Q4(-X / n, -Y / n, -Z / n, W / n);
            }
        }

        internal Q4 Normalized
        {
            get
            {
                double n = Math.Sqrt(X * X + Y * Y + Z * Z + W * W);
                return n < 1e-12 ? Identity : new Q4(X / n, Y / n, Z / n, W / n);
            }
        }

        /// <summary>The same rotation with w 0 or more.</summary>
        internal Q4 Canonical => W < 0 ? new Q4(-X, -Y, -Z, -W) : this;

        internal static double Dot(Q4 a, Q4 b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z + a.W * b.W;

        /// <summary>A turn of radians about the axis (normalized here).</summary>
        internal static Q4 AxisAngle(V3 axis, double radians)
        {
            var n = axis.Normalized;
            if (n.Length < 0.5) return Identity;
            double s = Math.Sin(radians * 0.5);
            return new Q4(n.X * s, n.Y * s, n.Z * s, Math.Cos(radians * 0.5));
        }

        internal static Q4 Degrees(V3 axis, double degrees) => AxisAngle(axis, degrees * Math.PI / 180.0);

        /// <summary>A rotation vector (axis times radians) as a rotation.</summary>
        internal static Q4 FromVector(V3 v)
        {
            double a = v.Length;
            return a < 1e-12 ? Identity : AxisAngle(v, a);
        }

        /// <summary>The rotation as a rotation vector, axis times radians, the short way round.</summary>
        internal V3 ToVector()
        {
            var q = Normalized.Canonical;
            double s = Math.Sqrt(q.X * q.X + q.Y * q.Y + q.Z * q.Z);
            if (s < 1e-12) return V3.Zero;
            double a = 2.0 * Math.Atan2(s, q.W);
            return new V3(q.X / s * a, q.Y / s * a, q.Z / s * a);
        }

        /// <summary>The shortest turn that takes direction a to direction b.</summary>
        internal static Q4 FromTo(V3 a, V3 b)
        {
            var u = a.Normalized;
            var v = b.Normalized;
            if (u.Length < 0.5 || v.Length < 0.5) return Identity;
            double d = V3.Dot(u, v);
            if (d > 1 - 1e-12) return Identity;
            if (d < -1 + 1e-12)
            {
                var axis = V3.Cross(u, V3.Right);
                if (axis.Length < 1e-6) axis = V3.Cross(u, V3.Up);
                return AxisAngle(axis, Math.PI);
            }
            var c = V3.Cross(u, v);
            return new Q4(c.X, c.Y, c.Z, 1 + d).Normalized;
        }

        /// <summary>From a to b by t, the short way, as Unity's Quaternion.Slerp (t clamped to 0..1).</summary>
        internal static Q4 Slerp(Q4 a, Q4 b, double t)
        {
            t = t < 0 ? 0 : t > 1 ? 1 : t;
            double d = Dot(a, b);
            if (d < 0) { b = new Q4(-b.X, -b.Y, -b.Z, -b.W); d = -d; }
            if (d > 0.9995)
                return new Q4(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t, a.Z + (b.Z - a.Z) * t, a.W + (b.W - a.W) * t).Normalized;
            double th = Math.Acos(Math.Min(1.0, d));
            double s = Math.Sin(th);
            double wa = Math.Sin((1 - t) * th) / s, wb = Math.Sin(t * th) / s;
            return new Q4(a.X * wa + b.X * wb, a.Y * wa + b.Y * wb, a.Z * wa + b.Z * wb, a.W * wa + b.W * wb).Normalized;
        }

        /// <summary>The angle between two rotations in degrees, 0 to 180.</summary>
        internal static double Angle(Q4 a, Q4 b)
        {
            double d = Math.Abs(Dot(a.Normalized, b.Normalized));
            return 2.0 * Math.Acos(Math.Min(1.0, d)) * 180.0 / Math.PI;
        }

        internal static Q4 Of(float[] a) => a != null && a.Length >= 4 ? new Q4(a[0], a[1], a[2], a[3]).Normalized : Identity;
        internal float[] ToFloats() => new[] { (float)X, (float)Y, (float)Z, (float)W };

        public override string ToString() => "(" + X.ToString("0.#####") + ", " + Y.ToString("0.#####") + ", " + Z.ToString("0.#####") + ", " + W.ToString("0.#####") + ")";
    }

    /// <summary>A place: a position and a rotation.</summary>
    internal struct Frame
    {
        internal V3 P;
        internal Q4 R;

        internal Frame(V3 p, Q4 r) { P = p; R = r; }

        internal static readonly Frame Identity = new Frame(V3.Zero, Q4.Identity);

        /// <summary>A child's place given in this frame, as a place in the frame this one is in.</summary>
        internal Frame Then(V3 localPos, Q4 localRot) => new Frame(P + R * localPos, R * localRot);

        internal Frame Then(Frame local) => Then(local.P, local.R);

        internal V3 Point(V3 local) => P + R * local;

        internal V3 Direction(V3 local) => R * local;

        internal Frame Inverse
        {
            get
            {
                var ri = R.Inverse;
                return new Frame(ri * -P, ri);
            }
        }

        /// <summary>A place given in the frame this one is in, as a place in this frame.</summary>
        internal Frame Local(Frame world)
        {
            var ri = R.Inverse;
            return new Frame(ri * (world.P - P), ri * world.R);
        }

        internal M4 Matrix => M4.Of(this);
    }

    /// <summary>A 4 x 4 matrix, row by row, as a hand mesh file's bind poses.</summary>
    internal struct M4
    {
        internal double[] V;

        internal static M4 Of(float[] rowByRow, int offset)
        {
            var m = new M4 { V = new double[16] };
            for (int i = 0; i < 16; i++) m.V[i] = rowByRow[offset + i];
            return m;
        }

        internal static M4 Of(Frame f)
        {
            var q = f.R.Normalized;
            double x = q.X, y = q.Y, z = q.Z, w = q.W;
            var m = new M4 { V = new double[16] };
            m.V[0] = 1 - 2 * (y * y + z * z); m.V[1] = 2 * (x * y - z * w); m.V[2] = 2 * (x * z + y * w); m.V[3] = f.P.X;
            m.V[4] = 2 * (x * y + z * w); m.V[5] = 1 - 2 * (x * x + z * z); m.V[6] = 2 * (y * z - x * w); m.V[7] = f.P.Y;
            m.V[8] = 2 * (x * z - y * w); m.V[9] = 2 * (y * z + x * w); m.V[10] = 1 - 2 * (x * x + y * y); m.V[11] = f.P.Z;
            m.V[15] = 1;
            return m;
        }

        public static M4 operator *(M4 a, M4 b)
        {
            var m = new M4 { V = new double[16] };
            for (int r = 0; r < 4; r++)
                for (int c = 0; c < 4; c++)
                {
                    double s = 0;
                    for (int k = 0; k < 4; k++) s += a.V[r * 4 + k] * b.V[k * 4 + c];
                    m.V[r * 4 + c] = s;
                }
            return m;
        }

        internal V3 Point(V3 p) => new V3(
            V[0] * p.X + V[1] * p.Y + V[2] * p.Z + V[3],
            V[4] * p.X + V[5] * p.Y + V[6] * p.Z + V[7],
            V[8] * p.X + V[9] * p.Y + V[10] * p.Z + V[11]);

        internal V3 Direction(V3 p) => new V3(
            V[0] * p.X + V[1] * p.Y + V[2] * p.Z,
            V[4] * p.X + V[5] * p.Y + V[6] * p.Z,
            V[8] * p.X + V[9] * p.Y + V[10] * p.Z);
    }
}
