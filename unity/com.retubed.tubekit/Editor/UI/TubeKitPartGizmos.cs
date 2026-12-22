// Format 6: Scene view drawings of a prop's or an attachment's working parts, shown while the item or the part is
// selected: a laser's beam direction, a sight's aim line along its lens +z, and a mount's rail as a gun's own rail is
// drawn (TubeKitGizmos.cs), with its length, its 10 mm steps, and its side.
using UnityEditor;
using UnityEngine;

namespace TubeKit.Unity.Editor
{
    internal static class TubeKitPartGizmos
    {
        const GizmoType Shown = GizmoType.Selected | GizmoType.InSelectionHierarchy;
        static readonly Color Beam = new Color(1f, 0.2f, 0.2f);
        static readonly Color Aim = new Color(0.3f, 1f, 0.6f);
        static readonly Color Rail = new Color(0.85f, 0.85f, 0.85f, 0.8f);
        static readonly Color AxisY = new Color(0.45f, 0.9f, 0.3f);
        static readonly Color AxisZ = new Color(0.3f, 0.6f, 1f);

        // a Picatinny rail's cross-section in millimeters, x across and y up, its top at the rail's origin (TubeKitGizmos)
        static readonly Vector2[] picatinny =
        {
            new Vector2(-7.8f, 0f), new Vector2(7.8f, 0f), new Vector2(10.6f, -2.8f), new Vector2(8.0f, -5.4f),
            new Vector2(8.0f, -9.0f), new Vector2(-8.0f, -9.0f), new Vector2(-8.0f, -5.4f), new Vector2(-10.6f, -2.8f),
        };

        /// <summary>The beam: a line from the origin along +z with an arrow, dashed past 30 cm.</summary>
        [DrawGizmo(Shown)]
        static void Laser(TubeKitLaser l, GizmoType type)
        {
            var t = l.transform;
            var dir = t.forward;
            Handles.color = l.color.set ? new Color(Mathf.Clamp01(l.color.value.r), Mathf.Clamp01(l.color.value.g), Mathf.Clamp01(l.color.value.b), 1f) : Beam;
            Handles.DrawLine(t.position, t.position + dir * 0.3f, 2f);
            Handles.ConeHandleCap(0, t.position + dir * 0.3f, Quaternion.LookRotation(dir), 0.008f, EventType.Repaint);
            Handles.DrawDottedLine(t.position + dir * 0.3f, t.position + dir * 1.5f, 4f);
            Handles.Label(t.position + dir * 0.31f, "laser", EditorStyles.miniBoldLabel);
        }

        [DrawGizmo(Shown)]
        static void Reflex(TubeKitReflexSight r, GizmoType type) { AimLine(r.transform, "reflex sight"); }

        [DrawGizmo(Shown)]
        static void Scope(TubeKitScope s, GizmoType type)
        {
            AimLine(s.transform, "scope");
            // the front lens and the ring: a line to each, so a wrong pick shows
            Handles.color = new Color(Aim.r, Aim.g, Aim.b, 0.5f);
            if (s.objective != null) Handles.DrawDottedLine(s.transform.position, s.objective.transform.position, 3f);
            if (s.ring != null)
            {
                var rt = s.ring.transform;
                Handles.DrawWireDisc(rt.position, rt.forward, 0.02f);
                Handles.DrawLine(rt.position, rt.position + rt.forward * 0.015f, 2f);
            }
        }

        /// <summary>A sight's aim: from the lens along +z, the way the eye looks through it.</summary>
        static void AimLine(Transform t, string label)
        {
            var dir = t.forward;
            Handles.color = Aim;
            Handles.DrawLine(t.position - dir * 0.05f, t.position + dir * 0.25f, 2f);
            Handles.ConeHandleCap(0, t.position + dir * 0.25f, Quaternion.LookRotation(dir), 0.008f, EventType.Repaint);
            Handles.DrawWireDisc(t.position, dir, 0.006f);
            Handles.Label(t.position + dir * 0.26f, label, EditorStyles.miniBoldLabel);
        }

        /// <summary>A mount: the rail's cross-section at both ends of its length, a tick at each 10 mm step, and its +y side.</summary>
        [DrawGizmo(Shown)]
        static void Mount(TubeKitMount m, GizmoType type)
        {
            var old = Handles.matrix;
            Handles.matrix = Matrix4x4.TRS(m.transform.position, m.transform.rotation, Vector3.one);
            try
            {
                float half = Mathf.Max(0f, m.length) * 0.5f;
                Handles.color = Rail;
                foreach (float z in new[] { -half, half })
                {
                    var pts = new Vector3[picatinny.Length + 1];
                    for (int i = 0; i <= picatinny.Length; i++)
                    {
                        var v = picatinny[i % picatinny.Length] * 0.001f;
                        pts[i] = new Vector3(v.x, v.y, z);
                    }
                    Handles.DrawPolyLine(pts);
                }
                foreach (var v in new[] { picatinny[0], picatinny[1], picatinny[2], picatinny[7] })
                    Handles.DrawLine(new Vector3(v.x * 0.001f, v.y * 0.001f, -half), new Vector3(v.x * 0.001f, v.y * 0.001f, half));
                Handles.color = AxisZ;
                Handles.DrawLine(new Vector3(0f, 0f, -half - 0.01f), new Vector3(0f, 0f, half + 0.01f), 2f);
                Handles.ConeHandleCap(0, new Vector3(0f, 0f, half + 0.01f), Quaternion.identity, 0.005f, EventType.Repaint);
                int steps = Mathf.FloorToInt(half / 0.01f + 1e-4f);
                for (int k = -steps; k <= steps; k++)
                    Handles.DrawLine(new Vector3(-0.004f, 0.0005f, k * 0.01f), new Vector3(0.004f, 0.0005f, k * 0.01f), 2f);
                Handles.color = AxisY;
                Handles.DrawLine(Vector3.zero, Vector3.up * 0.03f, 2f);
                Handles.ConeHandleCap(0, Vector3.up * 0.03f, Quaternion.LookRotation(Vector3.up), 0.006f, EventType.Repaint);
                string type2 = (m.mountType ?? "").Trim();
                Handles.Label(Vector3.up * 0.034f, "mount " + (type2.Length > 0 ? type2 : "Picatinny") + ", " + (m.length * 1000f).ToString("0") + " mm", EditorStyles.miniBoldLabel);
            }
            finally
            {
                Handles.matrix = old;
            }
        }
    }
}
