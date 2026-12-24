// Where the author starts shaping: Shape Hands on a grab point (its inspector's button and its component menu), and
// on a round, a magazine, or a gun made from a template (the component menu), which makes a child node for the
// template's main grip with a TubeKit Hand Shapes on it.
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace TubeKit.Unity.Editor
{
    internal static class HandMenus
    {
        internal const string Label = "Shape Hands";

        [MenuItem("CONTEXT/TubeKitGrabPoint/Shape Hands")]
        static void OnPoint(MenuCommand m)
        {
            // on a round, a magazine, or a gun the grab point is left out: hand shapes take its place (GunGrips)
            var g = m.context as TubeKitGrabPoint;
            var kind = GunGrips.KindOf(g);
            Select(kind != null && !(kind is TubeKitGloves) ? GunGrips.ToHandShapes(g) : AddTo(g));
        }

        [MenuItem("CONTEXT/TubeKitFirearm/Shape Hands")]
        static void OnGun(MenuCommand m) => Select(AddFor(m.context as Component, null));

        [MenuItem("CONTEXT/TubeKitMagazine/Shape Hands")]
        static void OnMagazine(MenuCommand m) => Select(AddFor(m.context as Component, null));

        [MenuItem("CONTEXT/TubeKitRound/Shape Hands")]
        static void OnRound(MenuCommand m) => Select(AddFor(m.context as Component, null));

        static void Select(Component c)
        {
            if (c != null) Selection.activeGameObject = c.gameObject;
        }

        /// <summary>The grab point inspector's button: Shape Hands when the grab point has no hand shapes yet.</summary>
        internal static void GrabPointButton(TubeKitGrabPoint g)
        {
            if (g == null || g.GetComponent<TubeKitHandShapes>() != null) return;
            if (GUILayout.Button(new GUIContent(Label, "Adds a TubeKit Hand Shapes here, to shape the hands on this grab point in the Scene view.")))
                Ui.Later(() => Select(AddTo(g)));
        }

        /// <summary>
        /// The button at the end of a round's, a magazine's, or a gun's inspector: the same as Shape Hands in the
        /// component's menu, which makers do not find by themselves. It adds the hands of the template's main grip as a
        /// child, or selects them when they are there. Read Hands is on that child.
        /// </summary>
        internal static void KindButton(Component kind)
        {
            if (kind == null) return;
            EditorGUILayout.Space(4f);
            if (GUILayout.Button(new GUIContent(Label, "Adds the hands of the main grip as a child, or selects them. Shape them there, and read them from the game with Read Hands.")))
                Ui.Later(() => Select(AddFor(kind, null)));
        }

        // ------------------------------------------------------------------------------------------------ another grip
        internal const string AnotherLabel = "Add Another Grip";
        internal const string ChangeTitle = "Change the grip?";

        /// <summary>The first three of a list in words, then how many more.</summary>
        internal static string Few(IList<string> ids)
        {
            if (ids.Count <= 3) return HandShapeModel.Words(ids);
            return ids[0] + ", " + ids[1] + ", " + ids[2] + ", and " + (ids.Count - 3) + " more";
        }

        /// <summary>The poses these hand shapes hold that the grab point `to` of the item does not have. Empty when unknown.</summary>
        internal static List<string> PosesNotOf(TubeKitHandShapes c, HandContext ctx, string to)
        {
            var lost = new List<string>();
            if (c == null || c.shapes == null || ctx == null || ctx.ItemSheet == null || ctx.Sheet == null) return lost;
            var point = HandContext.Find(ctx.ItemSheet, to, false);
            if (point == null) return lost;
            var ids = HandGrip.Of(ctx.Sheet, point).BlendIds();
            foreach (var s in c.shapes)
            {
                string id = s != null ? (s.shape ?? "").Trim() : "";
                if (id.Length == 0 || id == HandShape.Main || ids.Contains(id) || lost.Contains(id)) continue;
                lost.Add(id);
            }
            return lost;
        }

        /// <summary>What the box says before a change of grab point that would leave poses behind.</summary>
        internal static string ChangeText(string to, IList<string> lost) =>
            "These hand shapes hold poses that " + to + " does not have: " + Few(lost) + ". The game skips them there.\n\n"
            + AnotherLabel + " keeps these hand shapes and makes new ones for " + to + ".";

        /// <summary>Asks, then adds hand shapes for the grab point, changes this one's grab point, or does nothing.</summary>
        internal static void AskChange(TubeKitHandShapes c, Component kind, string to, List<string> lost)
        {
            if (c == null) return;
            int a = EditorUtility.DisplayDialogComplex(ChangeTitle, ChangeText(to, lost), AnotherLabel, "Cancel", "Change Anyway");
            if (a == 0) Select(AddFor(kind, to));
            else if (a == 2)
            {
                Undo.RecordObject(c, "Change Grip");
                c.grabPoint = to;
                EditorUtility.SetDirty(c);
            }
        }

        /// <summary>The item's grab points, by the value a TubeKit Hand Shapes names them with, that have no hand shapes yet.</summary>
        internal static List<int> FreePoints(HandContext ctx, IList<string> values)
        {
            var free = new List<int>();
            if (ctx == null || ctx.Kind == null || ctx.ItemSheet == null) return free;
            var taken = new HashSet<HandItemGrabPoint>();
            foreach (var h in ctx.Kind.GetComponentsInChildren<TubeKitHandShapes>(true))
            {
                var point = HandContext.Find(ctx.ItemSheet, (h.grabPoint ?? "").Trim(), false);
                if (point != null) taken.Add(point);
            }
            for (int i = 0; i < values.Count && i < ctx.ItemSheet.GrabPoints.Count; i++)
                if (!taken.Contains(ctx.ItemSheet.GrabPoints[i])) free.Add(i);
            return free;
        }

        /// <summary>
        /// The button under Grip: a list of the item's grab points that have no hand shapes yet. Choosing one adds a
        /// child with a TubeKit Hand Shapes for it, as Shape Hands does for the main grip, and selects it.
        /// </summary>
        internal static void AnotherGripButton(HandContext ctx, IList<string> values, IList<string> shown)
        {
            if (ctx == null || ctx.Kind == null) return;
            var free = FreePoints(ctx, values);
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.FlexibleSpace();
                using (new EditorGUI.DisabledScope(free.Count == 0))
                {
                    string tip = free.Count == 0 ? "Every grab point of the item has its hand shapes."
                                                 : "Makes hand shapes for another grab point of the item. A grab point has one TubeKit Hand Shapes.";
                    if (GUILayout.Button(new GUIContent(AnotherLabel, tip), GUILayout.Width(130f)))
                    {
                        var kind = ctx.Kind;
                        var menu = new GenericMenu();
                        foreach (int i in free)
                        {
                            string value = values[i];
                            menu.AddItem(new GUIContent(shown[i]), false, () => Ui.Later(() => Select(AddFor(kind, value))));
                        }
                        menu.ShowAsContext();
                    }
                }
            }
        }

        /// <summary>A TubeKit Hand Shapes on the grab point's GameObject, with undo.</summary>
        internal static TubeKitHandShapes AddTo(TubeKitGrabPoint g)
        {
            if (g == null) return null;
            var have = g.GetComponent<TubeKitHandShapes>();
            if (have != null) return have;
            return Undo.AddComponent<TubeKitHandShapes>(g.gameObject);
        }

        /// <summary>
        /// A child node of a template item with a TubeKit Hand Shapes naming one of the template's grab points: the one
        /// given, else the main grip of the item's hand sheet, else its first, else _MainGrip.
        /// </summary>
        internal static TubeKitHandShapes AddFor(Component kind, string point)
        {
            if (kind == null) return null;
            if (string.IsNullOrEmpty(point)) point = DefaultPoint(kind);
            foreach (var have in kind.GetComponentsInChildren<TubeKitHandShapes>(true))
                if (have.grabPoint == point) return have;
            var go = new GameObject("Hands " + point.Replace('/', ' ').Trim('_', ' '));
            Undo.RegisterCreatedObjectUndo(go, Label);
            go.transform.SetParent(kind.transform, false);
            var c = Undo.AddComponent<TubeKitHandShapes>(go);
            c.grabPoint = point;
            HandData.Changed(c);
            return c;
        }

        internal static string DefaultPoint(Component kind)
        {
            string id = TemplateSheets.IdOf(TemplateSheets.TemplateOf(kind));
            var r = HandSheets.Item(id);
            if (r != null && r.Value != null && r.Value.GrabPoints.Count > 0)
            {
                foreach (var g in r.Value.GrabPoints) if (g.MainGrip) return g.Path.Length == 0 ? TubeKitHandShapes.RootPoint : g.Name;
                var first = r.Value.GrabPoints[0];
                return first.Path.Length == 0 ? TubeKitHandShapes.RootPoint : first.Name;
            }
            return kind is TubeKitRound ? TubeKitHandShapes.RootPoint : "_MainGrip";
        }
    }
}
