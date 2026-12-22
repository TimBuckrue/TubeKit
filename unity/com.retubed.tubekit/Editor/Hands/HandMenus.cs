// Where the author starts shaping: Shape Hands on a grab point (its inspector's button and its component menu), and
// on a round, a magazine, or a gun made from a template (the component menu), which makes a child node for the
// template's main grip with a TubeKit Hand Shapes on it.
using UnityEditor;
using UnityEngine;

namespace TubeKit.Unity.Editor
{
    internal static class HandMenus
    {
        internal const string Label = "Shape Hands";

        [MenuItem("CONTEXT/TubeKitGrabPoint/Shape Hands")]
        static void OnPoint(MenuCommand m) => Select(AddTo(m.context as TubeKitGrabPoint));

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
