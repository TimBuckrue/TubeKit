// Template's Points and Parts on TubeKit Firearm: the template's points (muzzle, action, grips, stock, rails, the well)
// and the objects its roles name (frame, slide, trigger, ...), each with its place and turn where the run time puts it
// once the gun's points move it (TemplatePlaces), in the gun root's frame: meters, and degrees from -180 to 180 as the
// fields show them. Each row has Copy, and a point's row Add Point, which makes a TubeKit Point of that role exactly
// there in one undo step. Read only otherwise, from the template's sheet.
using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEditor;
using UnityEngine;

namespace TubeKit.Unity.Editor
{
    internal static class TemplatePointList
    {
        internal const string OpenKey = "TubeKit.TemplatePointsOpen";
        internal const string Fold = "Template's Points and Parts";
        internal const string FoldTip = "The template's points and parts with their places and turns, in the gun's frame, where the game puts them.";
        internal const string NoSheet = "No sheet of the template. Make Sheets reads it.";

        /// <summary>One row: a point or a role's object.</summary>
        internal sealed class Row
        {
            internal string Label;
            /// <summary>The point's name or the role, and the role's object in parentheses or null: the label in two parts.</summary>
            internal string Head, Of;
            /// <summary>The point's sheet name, or null for a part.</summary>
            internal string Point;
            internal Vector3 Pos;
            internal Quaternion Rot;
        }

        /// <summary>The rows, points first, then the parts by role, as the run time places them for this gun.</summary>
        internal static List<Row> Rows(TubeKitFirearm gun, TemplateSheet sheet)
        {
            var rows = new List<Row>();
            if (sheet == null) return rows;
            var moved = TemplatePlaces.Move(sheet, TemplatePlaces.ItemPoints(gun), TemplatePlaces.Pivots(gun, sheet));
            foreach (var kv in sheet.Points)
            {
                if (!moved.Points.TryGetValue(kv.Key, out var at)) continue;
                rows.Add(new Row { Label = kv.Key, Head = kv.Key, Point = kv.Key, Pos = at.Pos, Rot = at.Rot });
            }
            foreach (var kv in sheet.Roles)
            {
                var o = sheet.ObjectAt(kv.Value);
                if (o == null || !moved.Objects.TryGetValue(o.Path, out var at)) continue;
                string of = "(" + (o.Path.Length == 0 ? "the root" : o.Name) + ")";
                rows.Add(new Row { Label = kv.Key + " " + of, Head = kv.Key, Of = of, Pos = at.Pos, Rot = at.Rot });
            }
            return rows;
        }

        static string N(float f) => f.ToString("0.####", CultureInfo.InvariantCulture);

        /// <summary>A place and a turn as the row shows them and Copy copies them.</summary>
        internal static string Text(Vector3 p, Quaternion r) => PosText(p) + "  " + RotText(r);

        /// <summary>A place in meters, as its field shows it.</summary>
        internal static string PosText(Vector3 p) => N(p.x) + ", " + N(p.y) + ", " + N(p.z);

        /// <summary>A turn in degrees from -180 to 180, as its field shows it.</summary>
        internal static string RotText(Quaternion r)
        {
            var e = OptionalDrawer.Angles(r);
            return N(e.x) + ", " + N(e.y) + ", " + N(e.z);
        }

        /// <summary>A TubeKit Point's line about the template's point of its role: where it is, how it is turned, and how far from this one.</summary>
        internal static string PointLine(Vector3 at, Quaternion atRot, Vector3 here, Quaternion hereRot)
        {
            float moved = (here - at).magnitude, turned = Quaternion.Angle(atRot, hereRot);
            var e = OptionalDrawer.Angles(atRot);
            string apart = moved < 0.0005f && turned < 0.05f ? ", where this one is."
                         : ", " + SheetMath.Mm(moved) + " mm and " + turned.ToString("0.#", CultureInfo.InvariantCulture) + " degrees from here.";
            return "The template's is at " + N3(at.x) + ", " + N3(at.y) + ", " + N3(at.z) + ", turned " + N3(e.x) + ", " + N3(e.y) + ", " + N3(e.z) + apart;
        }

        static string N3(float f) => f.ToString("0.###", CultureInfo.InvariantCulture);

        /// <summary>The point role and rail name of a sheet point's name, or false for a point no TubeKit Point stands for.</summary>
        internal static bool RoleOf(string key, out PointRole role, out string rail)
        {
            rail = "";
            role = PointRole.Muzzle;
            if (key.StartsWith(TubeKit.Backend.PackageReader.RailPoint, StringComparison.Ordinal))
            {
                role = PointRole.Rail;
                rail = key.Substring(TubeKit.Backend.PackageReader.RailPoint.Length);
                return true;
            }
            switch (key)
            {
                case "muzzle": role = PointRole.Muzzle; return true;
                case "action": role = PointRole.Action; return true;
                case "mainGrip": role = PointRole.MainGrip; return true;
                case "foreGrip": role = PointRole.ForeGrip; return true;
                case "stock": role = PointRole.Stock; return true;
                case "well": role = PointRole.Well; return true;
                default: return false;
            }
        }

        /// <summary>True when the gun has a switched-on TubeKit Point for this sheet point already.</summary>
        internal static bool Has(TubeKitFirearm gun, string key)
        {
            if (!RoleOf(key, out var role, out var rail)) return true;
            foreach (var p in gun.GetComponentsInChildren<TubeKitPoint>(false))
                if (p.role == role && (role != PointRole.Rail || (p.railName ?? "").Trim() == rail)) return true;
            return false;
        }

        /// <summary>A TubeKit Point of the sheet point's role at the row's place and turn, a child of the gun's root, in one undo step.</summary>
        internal static GameObject AddPoint(TubeKitFirearm gun, Row row)
        {
            if (row.Point == null || !RoleOf(row.Point, out var role, out var rail) || Has(gun, row.Point)) return null;
            var go = new GameObject(role == PointRole.Rail ? rail : ObjectNames.NicifyVariableName(role.ToString()));
            Undo.RegisterCreatedObjectUndo(go, "Add Point");
            go.transform.SetParent(gun.transform, false);
            go.transform.localPosition = TopRoundHandle.Tidy(row.Pos);
            go.transform.localRotation = TopRoundHandle.Tidy(row.Rot);
            var p = go.AddComponent<TubeKitPoint>();
            p.role = role;
            p.railName = rail;
            Undo.RegisterCompleteObjectUndo(p, "Add Point");
            return go;
        }

        // ------------------------------------------------------------------------------------------------ the layout
        /// <summary>
        /// One row's rects, from x 0 and y 0, laid out by hand so no name and no number is ever cut, at any width from 300
        /// pixels. The first line holds the name and Copy and Add Point at its right end, always in view. A role's object
        /// goes beside the name when both fit, else on a line of its own under it. The numbers are fields of fixed widths
        /// that hold the longest value: on one line under the heading when both fit, else each on a line of its own with
        /// its own label, beside it or above it. A pure function of the widths, so a test measures it without a window, as ShapeRowLayout does.
        /// </summary>
        internal sealed class RowRects
        {
            internal Rect Head, Of, Copy, Add, Pos, Rot, PosLabel, RotLabel;
            /// <summary>True when the numbers share one line, under the list's heading; false when each has its own line and label.</summary>
            internal bool OneLine;
            internal float Height;
        }

        internal const float Gap = 4f, Indent = 16f, CopyWidth = 44f, AddWidth = 70f;
        /// <summary>The longest values a field may show: three places of 4 decimals, three turns of 3 decimals from -180 to 180.</summary>
        internal const string LongestPos = "-0.0000, -0.0000, -0.0000", LongestRot = "-180.000, -180.000, -180.000";
        internal const string PosHeading = "Position (m)", RotHeading = "Rotation (deg)";

        /// <summary>A text's width: Unity's label style when it can measure, else ShapeRowLayout's estimate.</summary>
        internal static float Width(string text) => ShapeRowLayout.Measure(text) + 4f;

        /// <summary>The fields' widths and the labels' width, from the longest values.</summary>
        internal static void FieldWidths(Func<string, float> measure, out float pos, out float rot, out float label)
        {
            pos = measure(LongestPos) + 6f;
            rot = measure(LongestRot) + 6f;
            label = Mathf.Max(measure(PosHeading), measure(RotHeading)) + Gap;
        }

        /// <summary>True when both numbers fit on one line of this width.</summary>
        internal static bool NumbersOnOneLine(float width, float pos, float rot) => Indent + pos + Gap + rot <= width;

        internal static RowRects Rects(float width, float headWidth, float ofWidth, float pos, float rot, float label, float line)
        {
            var r = new RowRects();
            float buttons = CopyWidth + Gap + AddWidth;
            r.Add = new Rect(width - AddWidth, 0f, AddWidth, line);
            r.Copy = new Rect(width - buttons, 0f, CopyWidth, line);
            float nameRoom = width - buttons - Gap;
            float y = 0f;
            bool beside = ofWidth <= 0f || headWidth + Gap + ofWidth <= nameRoom;
            r.Head = new Rect(0f, 0f, beside ? Mathf.Min(headWidth, nameRoom) : nameRoom, line);
            if (ofWidth > 0f)
            {
                if (beside) r.Of = new Rect(headWidth + Gap, 0f, Mathf.Min(ofWidth, nameRoom - headWidth - Gap), line);
                else
                {
                    y += line;
                    r.Of = new Rect(Indent, y, width - Indent, line);
                }
            }
            y += line + 2f;
            r.OneLine = NumbersOnOneLine(width, pos, rot);
            if (r.OneLine)
            {
                r.Pos = new Rect(Indent, y, pos, line);
                r.Rot = new Rect(Indent + pos + Gap, y, rot, line);
                y += line;
            }
            else
            {
                // each number with its label: beside it when both fit, else the label above it
                r.PosLabel = new Rect(Indent, y, label, line);
                if (Indent + label + pos <= width) r.Pos = new Rect(Indent + label, y, pos, line);
                else { y += line; r.Pos = new Rect(Indent, y, pos, line); }
                y += line;
                r.RotLabel = new Rect(Indent, y, label, line);
                if (Indent + label + rot <= width) r.Rot = new Rect(Indent + label, y, rot, line);
                else { y += line; r.Rot = new Rect(Indent, y, rot, line); }
                y += line;
            }
            r.Height = y + 4f;
            return r;
        }

        /// <summary>The heading's two labels over the numbers' columns, when the numbers share one line, else null.</summary>
        internal static Rect[] Heading(float width, float pos, float rot, float line)
        {
            if (!NumbersOnOneLine(width, pos, rot)) return null;
            return new[] { new Rect(Indent, 0f, pos, line), new Rect(Indent + pos + Gap, 0f, rot, line) };
        }

        static Rect At(Rect r, Rect row) => new Rect(row.x + r.x, row.y + r.y, r.width, r.height);

        /// <summary>Draws at the rects as laid out, without the inspector's indent moving them again.</summary>
        sealed class IndentZero : IDisposable
        {
            readonly int was = EditorGUI.indentLevel;
            internal IndentZero() { EditorGUI.indentLevel = 0; }
            public void Dispose() { EditorGUI.indentLevel = was; }
        }

        /// <summary>The foldout at the end of TubeKit Firearm's Parts and Points.</summary>
        internal static void Gui(TubeKitFirearm gun, TemplateSheet sheet)
        {
            bool open = EditorGUILayout.Foldout(EditorPrefs.GetBool(OpenKey, false), new GUIContent(Fold, FoldTip), true);
            EditorPrefs.SetBool(OpenKey, open);
            if (!open) return;
            using (new EditorGUI.IndentLevelScope())
            {
                if (sheet == null) { PartGui.Help(NoSheet); return; }
                var rows = Ui.Try(() => Rows(gun, sheet), null) ?? new List<Row>();
                float line = EditorGUIUtility.singleLineHeight;
                float width = Mathf.Max(100f, EditorGUIUtility.currentViewWidth - 24f - EditorGUI.indentLevel * 15f);
                float x0 = EditorGUI.indentLevel * 15f;
                FieldWidths(Width, out float pos, out float rot, out float label);
                var heading = Heading(width, pos, rot, line);
                if (heading != null)
                {
                    var h = GUILayoutUtility.GetRect(width, line);
                    h.x = x0;
                    using (new IndentZero())
                    {
                        EditorGUI.LabelField(At(heading[0], h), PosHeading, EditorStyles.miniBoldLabel);
                        EditorGUI.LabelField(At(heading[1], h), RotHeading, EditorStyles.miniBoldLabel);
                    }
                }
                foreach (var row in rows)
                {
                    var rr = Rects(width, Width(row.Head), row.Of != null ? Width(row.Of) : 0f, pos, rot, label, line);
                    var area = GUILayoutUtility.GetRect(width, rr.Height);
                    area.x = x0;
                    area.width = width;
                    using (new IndentZero())
                    {
                        EditorGUI.LabelField(At(rr.Head, area), new GUIContent(row.Head, row.Point != null ? "A point of the template." : "A part of the template, by its role."));
                        if (row.Of != null) EditorGUI.LabelField(At(rr.Of, area), row.Of);
                        if (!rr.OneLine)
                        {
                            EditorGUI.LabelField(At(rr.PosLabel, area), PosHeading, EditorStyles.miniLabel);
                            EditorGUI.LabelField(At(rr.RotLabel, area), RotHeading, EditorStyles.miniLabel);
                        }
                        EditorGUI.SelectableLabel(At(rr.Pos, area), PosText(row.Pos), EditorStyles.textField);
                        EditorGUI.SelectableLabel(At(rr.Rot, area), RotText(row.Rot), EditorStyles.textField);
                        if (GUI.Button(At(rr.Copy, area), new GUIContent("Copy", "Copies the place and the turn."), EditorStyles.miniButton))
                            EditorGUIUtility.systemCopyBuffer = Text(row.Pos, row.Rot);
                        using (new EditorGUI.DisabledScope(row.Point == null || Has(gun, row.Point)))
                            if (GUI.Button(At(rr.Add, area), new GUIContent("Add Point", row.Point == null ? "A part takes a TubeKit Part, not a point." : "Adds a TubeKit Point of this role here."),
                                           EditorStyles.miniButton))
                            {
                                var made = AddPoint(gun, row);
                                if (made != null) Selection.activeGameObject = made;
                            }
                    }
                }
            }
        }
    }
}
