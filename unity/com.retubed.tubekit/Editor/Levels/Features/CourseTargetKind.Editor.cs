// TubeKit for Unity's part of the spawn kind "courseTarget" (the reading part is Editor\Shared\CourseTargetKind.cs): the
// target's type, shape, motion, and signals on TubeKit Spawn's inspector, the checks with their fixes, and the fields in
// levels.json.
using System;
using TubeKit.Unity;
using TubeKit.Unity.Editor;
using UnityEditor;
using UnityEngine;

namespace TubeKit.Backend
{
    internal sealed partial class CourseTargetKind
    {
        /// <summary>each type's name a maker reads, in the order of Types</summary>
        internal static readonly string[] TypeLabels = { "Paper", "No-Shoot", "Animated Paper", "Steel", "Spinner", "Plate Rack", "Hand Plinth", "Climb Handle" };

        /// <summary>a variant's name a maker reads</summary>
        internal static string VariantLabel(string v)
        {
            switch (v)
            {
                case "full": return "Full";
                case "diagonalLeft": return "Hard Cover, Diagonal Left";
                case "diagonalRight": return "Hard Cover, Diagonal Right";
                case "halfLeft": return "Hard Cover, Left Half";
                case "halfRight": return "Hard Cover, Right Half";
                case "halfUp": return "Hard Cover, Upper Half";
                case "tuxedo": return "Tuxedo";
                case "popper": return "Popper";
                case "popperMini": return "Mini Popper";
                case "plate20": return "Plate, 20 cm";
                case "plate30": return "Plate, 30 cm";
                case "pepper": return "Pepper Popper";
                case "pepperMini": return "Mini Pepper Popper";
                case "texasStar3": return "Texas Star, 3 Plates";
                case "texasStar4": return "Texas Star, 4 Plates";
                case "texasStar5": return "Texas Star, 5 Plates";
                case "texasStar6": return "Texas Star, 6 Plates";
                case "plateRack4": return "Plate Rack Spinner, 4 Plates";
                case "plateRack6": return "Plate Rack Spinner, 6 Plates";
                case "plateRack8": return "Plate Rack Spinner, 8 Plates";
                case "stand": return "Stand";
                case "left": return "Left Hand";
                case "right": return "Right Hand";
                case "long": return "0.8 m";
                case "short": return "0.2 m";
                default: return v;
            }
        }

        /// <summary>the motions' names, the game's own: left and right are the shooter's, as measured in the game</summary>
        internal static readonly string[] MotionLabels = { "Slide Up", "Slide Left", "Slide Right", "Swing Left", "Swing Right" };

        /// <summary>each motion in one line, under the Motion field</summary>
        internal static readonly string[] MotionTips =
        {
            "Slides 1 m up.",
            "Slides 1 m to the shooter's left.",
            "Slides 1 m to the shooter's right.",
            "Swings to the shooter's left and ends 0.6 m to the side and 0.6 m lower.",
            "Swings to the shooter's right and ends 0.6 m to the side and 0.6 m lower.",
        };

        internal override string MenuName => "Course Target";

        // ------------------------------------------------------------------------------------------ the inspector
        internal override void Inspector(SpawnInspector i)
        {
            var s = i.Spawn;
            int type = Math.Max(0, Array.IndexOf(Types, s.targetType));
            Popup(i, "targetType", "Type", Types, TypeLabels, type);
            string t = Types[Math.Max(0, Array.IndexOf(Types, s.targetType))];
            var variants = Variants[t];
            if (variants.Length > 1)
            {
                var labels = new string[variants.Length];
                for (int k = 0; k < labels.Length; k++) labels[k] = VariantLabel(variants[k]);
                int v = Array.IndexOf(variants, s.targetVariant);
                Popup(i, "targetVariant", "Shape", variants, labels, v < 0 ? 0 : v);
            }
            if (t == "animated")
            {
                int mi = Math.Max(0, Array.IndexOf(Motions, s.targetMotion));
                Popup(i, "targetMotion", "Motion", Motions, MotionLabels, mi, MotionTips);
                EditorGUILayout.LabelField(" ", MotionTips[mi], EditorStyles.miniLabel);
                i.Prop("targetStartsOn", "Starts On Signal");
            }
            if (t == "steel") i.Prop("targetSends", "Sends When Down");
            if (t == "plinth")
            {
                i.Prop("targetSends", "Sends While Held");
                i.Prop("targetSendsOff", "Sends When Let Go");
            }
        }

        static void Popup(SpawnInspector i, string field, string label, string[] words, string[] labels, int index, string[] tips = null)
        {
            var p = i.Find(field);
            if (p == null) return;
            EditorGUI.showMixedValue = p.hasMultipleDifferentValues;
            EditorGUI.BeginChangeCheck();
            var options = new GUIContent[labels.Length];
            for (int k = 0; k < labels.Length; k++) options[k] = new GUIContent(labels[k], tips != null && k < tips.Length ? tips[k] : null);
            int n = EditorGUILayout.Popup(new GUIContent(label, p.tooltip), index, options);
            if (EditorGUI.EndChangeCheck() && n >= 0 && n < words.Length) p.stringValue = words[n];
            EditorGUI.showMixedValue = false;
        }

        // ------------------------------------------------------------------------------------------ the export
        internal override bool Export(SpawnExport e, TubeKitSpawn spawn, LvlSpawn s)
        {
            string who = "The course target " + spawn.name;
            string type = (spawn.targetType ?? "").Trim();
            if (Array.IndexOf(Types, type) < 0)
            {
                var i = e.Error(who + " has no type TubeKit knows (\"" + type + "\"). Choose one in its Type field.", spawn);
                i.FixLabel = "Make it paper";
                i.Fix = () => ExportFix.Change("Make it paper", spawn, () => spawn.targetType = "paper");
                return false;
            }
            var variants = Variants[type];
            string variant = (spawn.targetVariant ?? "").Trim();
            if (variant.Length == 0 || Array.IndexOf(variants, variant) < 0)
            {
                if (variant.Length > 0)
                {
                    var i = e.Warning(who + " has the shape \"" + variant + "\", which a " + TypeLabels[Array.IndexOf(Types, type)].ToLowerInvariant() + " does not have, so it exports as " + VariantLabel(variants[0]) + ".", spawn);
                    string first = variants[0];
                    i.FixLabel = "Use " + VariantLabel(first);
                    i.Fix = () => ExportFix.Change("Set the shape", spawn, () => spawn.targetVariant = first);
                }
                variant = variants[0];
            }
            var t = new CourseTarget { Type = type, Variant = variant };
            if (type == "animated")
            {
                t.Motion = Array.IndexOf(Motions, spawn.targetMotion) >= 0 ? spawn.targetMotion : Motions[0];
                t.On = Signal(e, spawn, spawn.targetStartsOn, "Starts On Signal");
            }
            if (type == "steel" || type == "plinth") t.Send = Signal(e, spawn, spawn.targetSends, type == "steel" ? "Sends When Down" : "Sends While Held");
            if (type == "plinth") t.SendOff = Signal(e, spawn, spawn.targetSendsOff, "Sends When Let Go");
            if ((type == "paper" || type == "noShoot" || type == "animated") && MotionFeature.Moves(spawn.gameObject))
            {
                // paper on a moving part rides the nearest node above it, which the part's clip moves
                for (var p = spawn.transform.parent; p != null; p = p.parent)
                {
                    int node = e.Level.NodeIndex(p.gameObject);
                    if (node < 0) continue;
                    t.Rides = node;
                    break;
                }
                if (!t.Rides.HasValue) e.Warning("The course target " + spawn.name + " is under a moving part, but nothing above it is exported, so it stands still.", spawn);
            }
            s.Parts.Set(t);
            return true;
        }

        static string Signal(SpawnExport e, TubeKitSpawn spawn, string value, string field)
        {
            string v = (value ?? "").Trim();
            if (v.Length == 0) return null;
            if (!MotionFeature.IsSignalName(v))
            {
                e.Error("The course target " + spawn.name + "'s " + field + " \"" + v + "\" is not a signal's name: 1 to 40 letters, digits, spaces, hyphens, or underscores.", spawn);
                return null;
            }
            return v;
        }

        internal override void Write(JsonOut.Obj o, LvlSpawn s)
        {
            var t = s.Parts.Get<CourseTarget>();
            if (t == null) return;
            o.Add("type", JsonOut.Text(t.Type));
            if (t.Variant != Variants[t.Type][0]) o.Add("variant", JsonOut.Text(t.Variant));
            if (t.Type == "animated" && t.Motion != Motions[0]) o.Add("motion", JsonOut.Text(t.Motion));
            if (t.On != null) o.Add("on", JsonOut.Text(t.On));
            if (t.Send != null) o.Add("send", JsonOut.Text(t.Send));
            if (t.SendOff != null) o.Add("sendOff", JsonOut.Text(t.SendOff));
            if (t.Rides.HasValue) o.Add("rides", JsonOut.Int(t.Rides.Value));
        }
        // ------------------------------------------------------------------------------------------ every spawn together
        internal override void ExportAll(SpawnExport e, System.Collections.Generic.List<System.Collections.Generic.KeyValuePair<TubeKitSpawn, LvlSpawn>> mine)
        {
            if (mine.Count == 0 || CourseFeature.IsCourseScene(e.Level.Scene)) return;
            var level = e.Level.Level;
            var i = e.Warning("The level has " + mine.Count + " course target" + (mine.Count == 1 ? "" : "s") + ", and it is no course, so they are left out. A level with TubeKit Course is a course.", mine[0].Key);
            i.FixLabel = "Make It a Course";
            i.Fix = () => CourseFeature.MakeCourse(level);
        }

        // ------------------------------------------------------------------------------------------ the Scene view
        // Each target at its true size, as the game's own: paper 0.45 x 0.57 m with its A, C, and D zones from their sizes,
        // its front (the side the shooter sees) marked by an arrow. Steel and spinners take the size the game content list
        // gives, else a stand-in.
        internal const float PaperWidth = 0.45f, PaperHeight = 0.57f;
        static readonly Color PaperColor = new Color(0.86f, 0.72f, 0.5f, 1f), ZoneColor = new Color(0.55f, 0.35f, 0.2f, 1f),
            NoShootColor = new Color(1f, 1f, 1f, 1f), CrossColor = new Color(0.95f, 0.2f, 0.2f, 1f), SteelColor = new Color(0.6f, 0.65f, 0.72f, 1f),
            CoverColor = new Color(0.15f, 0.15f, 0.15f, 1f), PlinthColor = new Color(0.3f, 0.7f, 1f, 1f), ClimbColor = new Color(1f, 0.85f, 0.2f, 1f),
            MotionColor = new Color(1f, 0.55f, 0.1f, 1f);

        static string TypeOf(TubeKitSpawn s) => Array.IndexOf(Types, s.targetType) >= 0 ? s.targetType : "paper";

        static string VariantOf(TubeKitSpawn s)
        {
            var v = Variants[TypeOf(s)];
            return Array.IndexOf(v, s.targetVariant) >= 0 ? s.targetVariant : v[0];
        }

        static Bounds? ItemBox(TubeKitSpawn s)
        {
            if (!ItemIds.TryGetValue(TypeOf(s) + "/" + VariantOf(s), out var id)) return null;
            var g = SpawnContent.Item(id);
            return g != null ? g.Box : null;
        }

        /// <summary>the middle of the target in the spawn's space, where a shot aims</summary>
        internal static Vector3 Middle(TubeKitSpawn s)
        {
            switch (TypeOf(s))
            {
                case "steel":
                case "plateRack": return ItemBox(s)?.center ?? new Vector3(0f, 0.4f, 0f);
                case "spinner": return ItemBox(s)?.center ?? new Vector3(0f, 1.1f, 0f);
                default: return Vector3.zero;
            }
        }

        internal override Bounds? Box(TubeKitSpawn s)
        {
            switch (TypeOf(s))
            {
                case "paper":
                case "noShoot":
                case "animated": return new Bounds(Vector3.zero, new Vector3(PaperWidth, PaperHeight, 0.02f));
                case "plinth": return new Bounds(Vector3.zero, new Vector3(0.4f, 0.4f, 0.4f));
                case "climb": return new Bounds(Vector3.zero, new Vector3(VariantOf(s) == "short" ? 0.2f : 0.8f, 0.06f, 0.06f));
                default: return ItemBox(s) ?? new Bounds(Middle(s), new Vector3(0.4f, 0.8f, 0.3f));
            }
        }

        static Vector3[] Octagon(float shrink = 1f)
        {
            float w = PaperWidth * 0.5f * shrink, h = PaperHeight * 0.5f * shrink, cut = 0.1f * shrink;
            return new[]
            {
                new Vector3(-w + cut, h, 0f), new Vector3(w - cut, h, 0f), new Vector3(w, h - cut, 0f), new Vector3(w, -h + cut, 0f),
                new Vector3(w - cut, -h, 0f), new Vector3(-w + cut, -h, 0f), new Vector3(-w, -h + cut, 0f), new Vector3(-w, h - cut, 0f),
            };
        }

        static void Loop(Matrix4x4 m, Vector3[] pts)
        {
            for (int k = 0; k < pts.Length; k++) Handles.DrawLine(m.MultiplyPoint3x4(pts[k]), m.MultiplyPoint3x4(pts[(k + 1) % pts.Length]));
        }

        static void Rect(Matrix4x4 m, float cx, float cy, float w, float h)
        {
            Loop(m, new[] { new Vector3(cx - w / 2, cy - h / 2), new Vector3(cx + w / 2, cy - h / 2), new Vector3(cx + w / 2, cy + h / 2), new Vector3(cx - w / 2, cy + h / 2) });
        }

        static void Fill(Matrix4x4 m, Vector3[] pts, Color c)
        {
            var w = new Vector3[pts.Length];
            for (int k = 0; k < pts.Length; k++) w[k] = m.MultiplyPoint3x4(pts[k]);
            Handles.color = c;
            Handles.DrawAAConvexPolygon(w);
        }

        internal override void Gizmo(TubeKitSpawn s, bool selected)
        {
            var t = s.transform;
            var m = Matrix4x4.TRS(t.position, t.rotation, Vector3.one);
            string type = TypeOf(s), variant = VariantOf(s);
            var old = Handles.color;
            switch (type)
            {
                case "paper":
                case "animated":
                    Fill(m, Octagon(), new Color(PaperColor.r, PaperColor.g, PaperColor.b, selected ? 0.45f : 0.3f));
                    Handles.color = PaperColor;
                    Loop(m, Octagon());
                    Handles.color = ZoneColor;
                    Rect(m, 0f, 0.09f, 0.14f, 0.32f);
                    Rect(m, 0f, 0.06f, 0.29f, 0.44f);
                    Cover(m, variant);
                    if (variant == "tuxedo") NoShoot(m, 0.6f, new Vector3(0f, -0.12f, 0.01f));
                    if (type == "animated") Motion(m, s.targetMotion);
                    break;
                case "noShoot":
                    NoShoot(m, 1f, Vector3.zero);
                    break;
                case "plinth":
                    var tilt = m * Matrix4x4.Rotate(Quaternion.Euler(60f, 0f, 0f));
                    Fill(tilt, new[] { new Vector3(-0.2f, -0.15f), new Vector3(0.2f, -0.15f), new Vector3(0.2f, 0.15f), new Vector3(-0.2f, 0.15f) }, new Color(PlinthColor.r, PlinthColor.g, PlinthColor.b, 0.35f));
                    Handles.color = PlinthColor;
                    Rect(tilt, 0f, 0f, 0.4f, 0.3f);
                    float side = variant == "right" ? 0.1f : -0.1f;
                    Handles.DrawWireDisc(tilt.MultiplyPoint3x4(new Vector3(side, 0f, 0f)), tilt.MultiplyVector(Vector3.forward), 0.06f);
                    break;
                case "climb":
                    float len = variant == "short" ? 0.2f : 0.8f;
                    Handles.color = ClimbColor;
                    var a = m.MultiplyPoint3x4(new Vector3(-len / 2, 0f, 0f));
                    var b = m.MultiplyPoint3x4(new Vector3(len / 2, 0f, 0f));
                    Handles.DrawAAPolyLine(6f, a, b);
                    break;
                default:
                    var box = Box(s).Value;
                    Gizmos.matrix = m * Matrix4x4.Rotate(Quaternion.Euler(0f, ItemTurn(type + "/" + variant), 0f));
                    Gizmos.color = new Color(SteelColor.r, SteelColor.g, SteelColor.b, selected ? 0.3f : 0.15f);
                    Gizmos.DrawCube(box.center, box.size);
                    Gizmos.color = SteelColor;
                    Gizmos.DrawWireCube(box.center, box.size);
                    Gizmos.matrix = Matrix4x4.identity;
                    if (type == "spinner")
                    {
                        int plates = 4;
                        int.TryParse(variant.Substring(variant.Length - 1), out plates);
                        float r = Mathf.Min(box.size.x, box.size.y) * 0.4f;
                        var hub = m.MultiplyPoint3x4(box.center + Vector3.forward * box.extents.z);
                        Handles.color = SteelColor;
                        for (int k = 0; k < plates; k++)
                        {
                            float ang = k * Mathf.PI * 2f / plates;
                            var tip = m.MultiplyPoint3x4(box.center + Vector3.forward * box.extents.z + new Vector3(Mathf.Cos(ang), Mathf.Sin(ang)) * r);
                            Handles.DrawLine(hub, tip);
                            Handles.DrawSolidDisc(tip, t.forward, 0.05f);
                        }
                    }
                    break;
            }
            // the front: the side the shooter sees
            Handles.color = new Color(1f, 1f, 1f, 0.8f);
            var mid = m.MultiplyPoint3x4(Middle(s));
            Handles.DrawLine(mid, mid + t.forward * 0.35f);
            Handles.ConeHandleCap(0, mid + t.forward * 0.35f, Quaternion.LookRotation(t.forward), 0.06f, EventType.Repaint);
            Handles.color = old;
            var cam = SceneView.currentDrawingSceneView != null ? SceneView.currentDrawingSceneView.camera : Camera.current;
            if (!selected && cam != null && (cam.transform.position - t.position).sqrMagnitude > 25f * 25f) return;
            string label = TypeLabels[Array.IndexOf(Types, type)] + (Variants[type].Length > 1 ? ", " + VariantLabel(variant) : "");
            if (type == "animated") label += ", " + MotionLabels[Math.Max(0, Array.IndexOf(Motions, s.targetMotion))] + (string.IsNullOrEmpty(s.targetStartsOn) ? ", with the run" : ", on " + s.targetStartsOn.Trim());
            if ((type == "steel" || type == "plinth") && !string.IsNullOrEmpty(s.targetSends)) label += ", sends " + s.targetSends.Trim();
            var bx = Box(s).Value;
            Handles.Label(t.position + t.rotation * (bx.center + Vector3.up * (bx.extents.y + 0.08f)), label, SpawnEditor.LabelStyle);
        }

        /// <summary>a hard cover: the part of the paper that does not count, filled dark</summary>
        static void Cover(Matrix4x4 m, string variant)
        {
            float w = PaperWidth / 2, h = PaperHeight / 2;
            Vector3[] p = null;
            switch (variant)
            {
                case "halfLeft": p = new[] { new Vector3(-w, -h), new Vector3(0f, -h), new Vector3(0f, h), new Vector3(-w, h) }; break;
                case "halfRight": p = new[] { new Vector3(0f, -h), new Vector3(w, -h), new Vector3(w, h), new Vector3(0f, h) }; break;
                case "halfUp": p = new[] { new Vector3(-w, 0f), new Vector3(w, 0f), new Vector3(w, h), new Vector3(-w, h) }; break;
                case "diagonalLeft": p = new[] { new Vector3(-w, -h), new Vector3(w, -h), new Vector3(-w, h) }; break;
                case "diagonalRight": p = new[] { new Vector3(-w, -h), new Vector3(w, -h), new Vector3(w, h) }; break;
            }
            if (p == null) return;
            for (int k = 0; k < p.Length; k++) p[k].z = -0.012f;
            Fill(m, p, new Color(CoverColor.r, CoverColor.g, CoverColor.b, 0.85f));
        }

        static void NoShoot(Matrix4x4 m, float size, Vector3 at)
        {
            var mm = m * Matrix4x4.Translate(at) * Matrix4x4.Scale(Vector3.one * size);
            Fill(mm, Octagon(), new Color(1f, 1f, 1f, 0.55f));
            Handles.color = NoShootColor;
            Loop(mm, Octagon());
            Handles.color = CrossColor;
            Handles.DrawLine(mm.MultiplyPoint3x4(new Vector3(-0.12f, -0.12f)), mm.MultiplyPoint3x4(new Vector3(0.12f, 0.12f)));
            Handles.DrawLine(mm.MultiplyPoint3x4(new Vector3(-0.12f, 0.12f)), mm.MultiplyPoint3x4(new Vector3(0.12f, -0.12f)));
        }

        /// <summary>
        /// where animated paper goes when it starts, at the sizes measured in the game: slide up 1 m, a slide 1 m to the
        /// shooter's left or right as its name says, a swing that ends 0.6 m to the side and 0.6 m down. The target faces the
        /// shooter, so the shooter's left is the target's own +x
        /// </summary>
        static void Motion(Matrix4x4 m, string motion)
        {
            Handles.color = MotionColor;
            Vector3 from = Vector3.zero, to;
            switch (motion)
            {
                case "slideLeft": to = new Vector3(1f, 0f); break;
                case "slideRight": to = new Vector3(-1f, 0f); break;
                case "swingLeft":
                case "swingRight":
                    float side = motion == "swingLeft" ? 1f : -1f;
                    var pts = new Vector3[9];
                    for (int k = 0; k < pts.Length; k++)
                    {
                        float ang = k / 8f * 90f * Mathf.Deg2Rad;
                        pts[k] = m.MultiplyPoint3x4(new Vector3(side * Mathf.Sin(ang) * 0.6f, -(1f - Mathf.Cos(ang)) * 0.6f, 0f));
                    }
                    Handles.DrawAAPolyLine(3f, pts);
                    Handles.ConeHandleCap(0, pts[8], Quaternion.LookRotation(pts[8] - pts[7]), 0.05f, EventType.Repaint);
                    return;
                default: to = new Vector3(0f, 1f); break;
            }
            Handles.DrawAAPolyLine(3f, m.MultiplyPoint3x4(from), m.MultiplyPoint3x4(to));
            Handles.ConeHandleCap(0, m.MultiplyPoint3x4(to), Quaternion.LookRotation(m.MultiplyVector(to - from)), 0.05f, EventType.Repaint);
        }
    }
}
