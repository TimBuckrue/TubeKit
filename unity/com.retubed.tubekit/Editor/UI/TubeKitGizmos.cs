// Scene view drawings of an item's parts, shown while the item or the part is selected: the attach point with the
// rail's direction and cross-section, the mount sensor's boxes, the grab points, the rail footprint, a gun's rail of its
// own with its length, its 10 mm steps, and its side, and a hand-size sphere when the item's inspector asks for it.
using UnityEditor;
using UnityEngine;

namespace TubeKit.Unity.Editor
{
    internal static class TubeKitGizmos
    {
        const GizmoType Shown = GizmoType.Selected | GizmoType.InSelectionHierarchy;
        static readonly Color AxisY = new Color(0.45f, 0.9f, 0.3f);
        static readonly Color AxisZ = new Color(0.3f, 0.6f, 1f);
        static readonly Color Rail = new Color(0.85f, 0.85f, 0.85f, 0.8f);
        static readonly Color Sensor = new Color(1f, 0.75f, 0.2f, 0.9f);
        static readonly Color Grab = new Color(0.95f, 0.4f, 0.85f);
        static readonly Color Footprint = new Color(1f, 0.35f, 0.25f);

        internal static bool HandSize
        {
            get { return EditorPrefs.GetBool("TubeKit.HandSize", false); }
            set { EditorPrefs.SetBool("TubeKit.HandSize", value); }
        }

        // A Picatinny rail's cross-section in millimeters, x across and y up, its top at the attach point: 21.2 mm at the
        // widest, 45 degree flanks, and a short stem below.
        static readonly Vector2[] picatinny =
        {
            new Vector2(-7.8f, 0f), new Vector2(7.8f, 0f), new Vector2(10.6f, -2.8f), new Vector2(8.0f, -5.4f),
            new Vector2(8.0f, -9.0f), new Vector2(-8.0f, -9.0f), new Vector2(-8.0f, -5.4f), new Vector2(-10.6f, -2.8f),
        };

        static Matrix4x4 Unscaled(Transform t)
        {
            return Matrix4x4.TRS(t.position, t.rotation, Vector3.one);
        }

        [DrawGizmo(Shown)]
        static void AttachPoint(TubeKitAttachPoint p, GizmoType type)
        {
            var old = Handles.matrix;
            Handles.matrix = Unscaled(p.transform);
            try
            {
                // y out of the mount
                Handles.color = AxisY;
                Handles.DrawLine(Vector3.zero, Vector3.up * 0.03f, 2f);
                Handles.ConeHandleCap(0, Vector3.up * 0.03f, Quaternion.LookRotation(Vector3.up), 0.006f, EventType.Repaint);
                // z along it
                Handles.color = AxisZ;
                Handles.DrawLine(Vector3.forward * -0.05f, Vector3.forward * 0.05f, 2f);
                Handles.ConeHandleCap(0, Vector3.forward * 0.05f, Quaternion.identity, 0.005f, EventType.Repaint);
                // the rail under it, at both ends of the z line
                Handles.color = Rail;
                foreach (float z in new[] { -0.05f, 0.05f })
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
                    Handles.DrawLine(new Vector3(v.x, v.y, -50f) * 0.001f, new Vector3(v.x, v.y, 50f) * 0.001f);

                var item = Ui.ItemOf(p.gameObject);
                if (item != null && item.kind == ItemKind.Attachment && item.attachment != null && !item.attachment.autoRailFootprint)
                {
                    Handles.color = Footprint;
                    float a = item.attachment.railFrom, b = item.attachment.railTo;
                    var from = new Vector3(0f, 0.0015f, a);
                    var to = new Vector3(0f, 0.0015f, b);
                    Handles.DrawLine(from, to, 4f);
                    Handles.DrawLine(from + Vector3.left * 0.006f, from + Vector3.right * 0.006f, 2f);
                    Handles.DrawLine(to + Vector3.left * 0.006f, to + Vector3.right * 0.006f, 2f);
                }
            }
            finally
            {
                Handles.matrix = old;
            }
        }

        [DrawGizmo(Shown)]
        static void MountSensor(TubeKitMountSensor s, GizmoType type)
        {
            var old = Gizmos.matrix;
            Gizmos.color = Sensor;
            try
            {
                foreach (var box in s.GetComponents<BoxCollider>())
                {
                    Gizmos.matrix = s.transform.localToWorldMatrix;
                    Gizmos.DrawWireCube(box.center, box.size);
                    Gizmos.color = new Color(Sensor.r, Sensor.g, Sensor.b, 0.12f);
                    Gizmos.DrawCube(box.center, box.size);
                    Gizmos.color = Sensor;
                }
            }
            finally { Gizmos.matrix = old; }
        }

        [DrawGizmo(Shown)]
        static void GrabPoint(TubeKitGrabPoint g, GizmoType type)
        {
            var t = g.transform;
            float size = 0.008f;
            Handles.color = Grab;
            Handles.DrawWireDisc(t.position, t.up, size);
            Handles.DrawWireDisc(t.position, t.right, size);
            Handles.DrawLine(t.position, t.position + t.forward * size * 2.5f, 2f);
            if (g.shape == GrabShape.Edge && g.edgeLength > 0f)
                Handles.DrawLine(t.position - t.forward * g.edgeLength * 0.5f, t.position + t.forward * g.edgeLength * 0.5f, 3f);
            var label = string.IsNullOrEmpty(g.pointName) ? g.gameObject.name : g.pointName;
            Handles.Label(t.position + t.up * size * 1.6f, label, EditorStyles.miniBoldLabel);
            if (HandSize) HandSphere(t.position);
        }

        /// <summary>A named point: its axes and its meaning, so it can be set on the template's point of the same name.</summary>
        [DrawGizmo(Shown)]
        static void Point(TubeKitPoint p, GizmoType type)
        {
            var t = p.transform;
            float len = Mathf.Clamp(HandleUtility.GetHandleSize(t.position) * 0.15f, 0.005f, 0.04f);
            Handles.color = Handles.xAxisColor;
            Handles.DrawLine(t.position, t.position + t.right * len, 3f);
            Handles.color = Handles.yAxisColor;
            Handles.DrawLine(t.position, t.position + t.up * len, 3f);
            Handles.color = Handles.zAxisColor;
            Handles.DrawLine(t.position, t.position + t.forward * len, 3f);
            if (p.role == PointRole.Rail && p.ownRail)
            {
                OwnRail(p);
                return;
            }
            if (p.role == PointRole.Well || p.role == PointRole.WellEntry) DrawWellPath(p);
            string label = p.role == PointRole.Rail ? "rail " + (p.railName ?? "").Trim() : ObjectNames.NicifyVariableName(p.role.ToString()).ToLowerInvariant();
            // the Scene view's template labels a point it has, with the template's name for it
            if (!TemplateGhost.LabelsPoint(p)) Handles.Label(t.position - t.up * len * 0.5f, label, EditorStyles.miniBoldLabel);
        }

        /// <summary>The item's Well and Well Entry points, when it has both: the path's length and its angle from the well's y axis.</summary>
        internal static (Transform well, Transform entry, float length, float degrees)? WellPath(GameObject root)
        {
            Transform well = null, entry = null;
            foreach (var pt in root.GetComponentsInChildren<TubeKitPoint>(true))
            {
                if (pt.role == PointRole.Well && well == null) well = pt.transform;
                if (pt.role == PointRole.WellEntry && entry == null) entry = pt.transform;
            }
            if (well == null || entry == null) return null;
            var run = well.position - entry.position;
            return (well, entry, run.magnitude, run.sqrMagnitude > 1e-12f ? Vector3.Angle(run, well.up) : 0f);
        }

        /// <summary>
        /// The well's insertion as the game runs it: the magazine's root slides from the Well Entry point to the Well
        /// point, turned as the well all the way. A line with an arrow into the well, ticks every 10 mm, a ghost of the
        /// well's axes at the entry, and the length and the angle from the well's y axis
        /// </summary>
        static void DrawWellPath(TubeKitPoint p)
        {
            var root = Ui.ItemOf(p.gameObject);
            if (root == null) return;
            var path = WellPath(root.gameObject);
            if (!path.HasValue) return;
            var (well, entry, length, degrees) = path.Value;
            if (length < 1e-5f) return;
            var dir = (well.position - entry.position) / length;
            Handles.color = WellColor;
            Handles.DrawLine(entry.position, well.position, 3f);
            Handles.ConeHandleCap(0, well.position - dir * 0.006f, Quaternion.LookRotation(dir), 0.006f, EventType.Repaint);
            var side = Vector3.Cross(dir, well.forward).normalized * 0.003f;
            for (float d = 0.01f; d < length; d += 0.01f)
            {
                var at = entry.position + dir * d;
                Handles.DrawLine(at - side, at + side, 2f);
            }
            // the magazine keeps the well's turn along the path: the well's axes drawn at the entry too
            Handles.color = new Color(WellColor.r, WellColor.g, WellColor.b, 0.5f);
            Handles.DrawLine(entry.position, entry.position + well.up * 0.02f, 2f);
            Handles.DrawLine(entry.position, entry.position + well.forward * 0.015f, 2f);
            Handles.Label(entry.position - side * 4f, "well path " + (length * 1000f).ToString("0") + " mm, "
                          + degrees.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " deg from the well's y", EditorStyles.miniBoldLabel);
        }

        static readonly Color WellColor = new Color(0.35f, 0.85f, 0.95f);

        /// <summary>
        /// A rail of the gun's own as the game builds it: the rail's cross-section at both ends of its length along z,
        /// a tick at each 10 mm place an attachment snaps to, and an arrow out of the rail on its +y side, where an
        /// attachment sits
        /// </summary>
        static void OwnRail(TubeKitPoint p)
        {
            var old = Handles.matrix;
            Handles.matrix = Unscaled(p.transform);
            try
            {
                float half = Mathf.Max(0f, p.railLength) * 0.5f;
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
                // the places an attachment snaps to: every 10 mm from the middle, as the game steps a rail
                Handles.color = AxisZ;
                Handles.DrawLine(new Vector3(0f, 0f, -half - 0.01f), new Vector3(0f, 0f, half + 0.01f), 2f);
                Handles.ConeHandleCap(0, new Vector3(0f, 0f, half + 0.01f), Quaternion.identity, 0.005f, EventType.Repaint);
                for (int k = -Mathf.FloorToInt(half / 0.01f + 1e-4f); k <= Mathf.FloorToInt(half / 0.01f + 1e-4f); k++)
                    Handles.DrawLine(new Vector3(-0.004f, 0.0005f, k * 0.01f), new Vector3(0.004f, 0.0005f, k * 0.01f), 2f);
                // out of the rail, where an attachment sits
                Handles.color = AxisY;
                Handles.DrawLine(Vector3.zero, Vector3.up * 0.03f, 2f);
                Handles.ConeHandleCap(0, Vector3.up * 0.03f, Quaternion.LookRotation(Vector3.up), 0.006f, EventType.Repaint);
                string name = (p.railName ?? "").Trim();
                Handles.Label(Vector3.up * 0.034f, "own rail " + (name.Length > 0 ? name : p.gameObject.name) + ", " + (p.railLength * 1000f).ToString("0") + " mm",
                              EditorStyles.miniBoldLabel);
            }
            finally
            {
                Handles.matrix = old;
            }
        }

        [DrawGizmo(Shown)]
        static void Item(TubeKitItem item, GizmoType type)
        {
            if (!HandSize) return;
            if (item.GetComponentInChildren<TubeKitGrabPoint>(true) != null) return;   // drawn at each grab point
            var b = Parts.LocalBounds(item.gameObject);
            HandSphere(item.transform.TransformPoint(b.center));
        }

        static void HandSphere(Vector3 at)
        {
            var old = Gizmos.color;
            Gizmos.color = new Color(1f, 1f, 1f, 0.35f);
            Gizmos.DrawWireSphere(at, 0.045f);
            Gizmos.color = old;
        }
    }
}
