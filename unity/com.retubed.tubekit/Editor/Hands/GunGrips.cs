// A TubeKit Grab Point on an item made from a template: a round, a magazine, a gun, or a glove skin keeps the
// template's grab points, so the exporter leaves the component out (ItemPass.DoGrab). What the author wanted instead,
// one button each, on the grab point's inspector and on the check's line:
//   - TubeKit Hand Shapes on the same GameObject, to shape the hand on one of the template's grips. Its Grip is set
//     to the template's grab point whose name is the GameObject's, when exactly one has it and no other hand shapes
//     name it. Else it is left for the author to choose.
//   - On a gun, TubeKit Point with Role Fore Grip or Main Grip, to move that grip here. Only a role the gun has no
//     point of yet. A round and a magazine take no grip point (PointRole: Main Grip and Fore Grip are a gun's).
// Each is one undo step. The GameObject and its children stay. A prefab asset is changed in its prefab contents.
using System;
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace TubeKit.Unity.Editor
{
    internal static class GunGrips
    {
        internal const string HandShapesLabel = "Replace With Hand Shapes";
        internal const string RemoveLabel = "Remove Grab Point";

        internal static string PointLabel(PointRole role) => "Replace With " + (role == PointRole.ForeGrip ? "Fore Grip" : "Main Grip") + " Point";

        /// <summary>The round, magazine, gun, or glove skin the grab point's item is made from a template with, or null.</summary>
        internal static Component KindOf(TubeKitGrabPoint g) => g == null ? null : TemplateGhost.KindOf(Ui.ItemOf(g.gameObject));

        static string KindWord(Component kind) =>
            kind is TubeKitRound ? "round" : kind is TubeKitMagazine ? "magazine" : kind is TubeKitFirearm ? "gun" : "glove skin";

        /// <summary>The grip roles a TubeKit Point may take here: on a gun, Fore Grip and Main Grip that it has no point of yet. Else none.</summary>
        internal static List<PointRole> Roles(Component kind)
        {
            var roles = new List<PointRole>();
            if (!(kind is TubeKitFirearm)) return roles;
            bool fore = false, main = false;
            foreach (var p in kind.GetComponentsInChildren<TubeKitPoint>(true))
            {
                if (p.role == PointRole.ForeGrip) fore = true;
                if (p.role == PointRole.MainGrip) main = true;
            }
            if (!fore) roles.Add(PointRole.ForeGrip);
            if (!main) roles.Add(PointRole.MainGrip);
            return roles;
        }

        /// <summary>What the inspector's box says. Null when the grab point is on a prop or an attachment.</summary>
        internal static string Warning(TubeKitGrabPoint g)
        {
            var kind = KindOf(g);
            if (kind == null) return null;
            if (kind is TubeKitGloves) return "A glove skin has no grab points, so this TubeKit Grab Point is left out. Remove it.";
            string text = "A " + KindWord(kind) + " keeps its template's grab points, so this TubeKit Grab Point is left out. "
                          + "To shape the hand on one of them, use TubeKit Hand Shapes.";
            if (kind is TubeKitFirearm) text += " To move a grip to this place, use TubeKit Point.";
            return text;
        }

        /// <summary>The check's line for the grab points of a template item, the first named.</summary>
        internal static string CheckText(Component kind, string kindLabel, string who, bool more)
        {
            string left = (more ? " and the others are" : " is") + " left out.";
            if (kind is TubeKitGloves) return "A glove skin has no grab points, so the TubeKit Grab Point " + who + left + " Remove " + (more ? "them." : "it.");
            string text = "A " + kindLabel + " keeps the template's grab points, so the TubeKit Grab Point " + who + left
                          + " Use TubeKit Hand Shapes to shape the hand on one of them";
            return text + (kind is TubeKitFirearm ? ", or TubeKit Point to move a grip." : ".");
        }

        // ------------------------------------------------------------------------------------------------ the inspector
        /// <summary>The box and its buttons at the top of the grab point's inspector. True when they were drawn.</summary>
        internal static bool Box(TubeKitGrabPoint g)
        {
            string text = Warning(g);
            if (text == null) return false;
            var kind = KindOf(g);
            EditorGUILayout.HelpBox(text, MessageType.Warning);
            bool asset = EditorUtility.IsPersistent(g);
            if (asset) PartGui.Help("Open the prefab, or put it in a scene, to change it.");
            using (new EditorGUI.DisabledScope(asset))
            {
                if (kind is TubeKitGloves)
                {
                    if (GUILayout.Button(new GUIContent(RemoveLabel, "Removes this component. The GameObject and its children stay.")))
                        Ui.Later(() => Remove(g));
                    return true;
                }
                if (GUILayout.Button(new GUIContent(HandShapesLabel, "Puts a TubeKit Hand Shapes here in place of this component, to shape the hand on one of the template's grips. The GameObject and its children stay.")))
                    Ui.Later(() => Select(ToHandShapes(g)));
                foreach (var role in Roles(kind))
                {
                    var r = role;
                    string grip = r == PointRole.ForeGrip ? "fore grip" : "main grip";
                    if (GUILayout.Button(new GUIContent(PointLabel(r), "Puts a TubeKit Point here in place of this component, which moves the gun's " + grip + " to this place. The GameObject and its children stay.")))
                        Ui.Later(() => Select(ToPoint(g, r)));
                }
            }
            EditorGUILayout.Space(4f);
            return true;
        }

        static void Select(Component c)
        {
            if (c != null) Selection.activeGameObject = c.gameObject;
        }

        // ------------------------------------------------------------------------------------------------ the changes
        /// <summary>Replaces the grab point with a TubeKit Hand Shapes on its GameObject, or keeps the one there. One undo step.</summary>
        internal static TubeKitHandShapes ToHandShapes(TubeKitGrabPoint g) => Run(g, HandShapesLabel, (gp, undo) => HandShapesFor(gp, undo));

        /// <summary>Replaces the grab point with a TubeKit Point of the role. One undo step. Null for a role that does not fit.</summary>
        internal static TubeKitPoint ToPoint(TubeKitGrabPoint g, PointRole role)
        {
            if (g == null || !Roles(KindOf(g)).Contains(role)) return null;
            return Run(g, PointLabel(role), (gp, undo) => PointFor(gp, role, undo));
        }

        /// <summary>Removes the grab point. The GameObject and its children stay. One undo step.</summary>
        internal static void Remove(TubeKitGrabPoint g) => Run<Component>(g, RemoveLabel, (gp, undo) => { Drop(gp, undo); return null; });

        /// <summary>Each grab point to TubeKit Hand Shapes, as one undo step: the check's fix for all of them.</summary>
        internal static void AllToHandShapes(IList<TubeKitGrabPoint> points)
        {
            var scene = new List<TubeKitGrabPoint>();
            foreach (var g in points)
            {
                if (g == null) continue;
                if (EditorUtility.IsPersistent(g)) ToHandShapes(g);
                else scene.Add(g);
            }
            if (scene.Count == 0) return;
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName(HandShapesLabel);
            foreach (var g in scene) if (g != null) HandShapesFor(g, true);
            Undo.CollapseUndoOperations(group);
            ExportCache.Bump();
        }

        /// <summary>
        /// Runs a change on the grab point: in the scene or prefab mode as one undo step, on a prefab asset in its
        /// prefab contents, saved.
        /// </summary>
        static T Run<T>(TubeKitGrabPoint g, string what, Func<TubeKitGrabPoint, bool, T> change) where T : Component
        {
            if (g == null) return null;
            if (EditorUtility.IsPersistent(g))
            {
                string path = AssetDatabase.GetAssetPath(g);
                if (string.IsNullOrEmpty(path)) return null;
                string rel = PathUnder(g.transform, g.transform.root);
                var root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    var t = rel.Length == 0 ? root.transform : root.transform.Find(rel);
                    var there = t != null ? t.GetComponent<TubeKitGrabPoint>() : null;
                    if (there == null) return null;
                    change(there, false);
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
                ExportCache.Bump();
                return null;
            }
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName(what);
            var made = change(g, true);
            Undo.CollapseUndoOperations(group);
            ExportCache.Bump();
            return made;
        }

        static string PathUnder(Transform t, Transform root)
        {
            var parts = new List<string>();
            for (; t != null && t != root; t = t.parent) parts.Add(t.name);
            parts.Reverse();
            return string.Join("/", parts);
        }

        static TubeKitHandShapes HandShapesFor(TubeKitGrabPoint g, bool undo)
        {
            var go = g.gameObject;
            var kind = KindOf(g);
            string name = g.pointName;
            var c = go.GetComponent<TubeKitHandShapes>();
            Drop(g, undo);
            if (c == null) c = undo ? Undo.AddComponent<TubeKitHandShapes>(go) : go.AddComponent<TubeKitHandShapes>();
            if (string.IsNullOrEmpty((c.grabPoint ?? "").Trim()))
            {
                string point = MatchByName(kind, c, go.name, name);
                if (point != null) Set(c, point, undo);
            }
            if (undo) HandData.Changed(c);
            return c;
        }

        static TubeKitPoint PointFor(TubeKitGrabPoint g, PointRole role, bool undo)
        {
            var go = g.gameObject;
            var kind = KindOf(g);
            Drop(g, undo);
            var p = undo ? Undo.AddComponent<TubeKitPoint>(go) : go.AddComponent<TubeKitPoint>();
            if (undo) Undo.RecordObject(p, PointLabel(role));
            p.role = role;
            EditorUtility.SetDirty(p);
            if (PrefabUtility.IsPartOfPrefabInstance(p)) PrefabUtility.RecordPrefabInstancePropertyModifications(p);
            // hand shapes already here, for no grip yet: the grip this point moves, when the hand sheet says which it is
            var c = go.GetComponent<TubeKitHandShapes>();
            if (c != null && string.IsNullOrEmpty((c.grabPoint ?? "").Trim()))
            {
                string point = MatchByRole(kind, c, role);
                if (point != null) Set(c, point, undo);
                if (undo) HandData.Changed(c);
            }
            return p;
        }

        static void Drop(TubeKitGrabPoint g, bool undo)
        {
            if (undo) Undo.DestroyObjectImmediate(g);
            else UnityEngine.Object.DestroyImmediate(g, true);
        }

        static void Set(TubeKitHandShapes c, string point, bool undo)
        {
            if (undo) Undo.RecordObject(c, "Set Grip");
            c.grabPoint = point;
            EditorUtility.SetDirty(c);
        }

        // ------------------------------------------------------------------------------------------------ the grip it is for
        /// <summary>The value TubeKit Hand Shapes names each of the hand sheet's grab points with, as its Grip list shows them.</summary>
        internal static List<string> Values(HandItemSheet sheet)
        {
            var values = new List<string>();
            if (sheet == null) return values;
            var names = new Dictionary<string, int>();
            foreach (var g in sheet.GrabPoints) names[g.Name] = names.TryGetValue(g.Name, out int n) ? n + 1 : 1;
            foreach (var g in sheet.GrabPoints)
                values.Add(g.Path.Length == 0 ? TubeKitHandShapes.RootPoint : names[g.Name] > 1 ? g.Path : g.Name);
            return values;
        }

        static HandItemSheet SheetOf(Component kind)
        {
            if (kind == null || kind is TubeKitGloves) return null;
            var r = HandSheets.Item(TemplateSheets.IdOf(TemplateSheets.TemplateOf(kind)));
            return r != null ? r.Value : null;
        }

        /// <summary>True when another TubeKit Hand Shapes of the item names the grab point already.</summary>
        static bool Taken(Component kind, TubeKitHandShapes self, HandItemSheet sheet, HandItemGrabPoint point)
        {
            foreach (var h in kind.GetComponentsInChildren<TubeKitHandShapes>(true))
                if (h != self && HandContext.Find(sheet, (h.grabPoint ?? "").Trim(), false) == point) return true;
            return false;
        }

        /// <summary>Letters and digits only, lower case: _ForeGrip, Fore Grip, and foregrip are one name.</summary>
        internal static string Plain(string s)
        {
            var b = new StringBuilder();
            foreach (char ch in s ?? "") if (char.IsLetterOrDigit(ch)) b.Append(char.ToLowerInvariant(ch));
            return b.ToString();
        }

        /// <summary>The template's grab point whose name is the GameObject's or the grab point's own, when exactly one is and it is free. Else null.</summary>
        internal static string MatchByName(Component kind, TubeKitHandShapes self, params string[] names)
        {
            var sheet = SheetOf(kind);
            if (sheet == null) return null;
            var values = Values(sheet);
            foreach (var n in names)
            {
                string want = Plain(n);
                if (want.Length == 0) continue;
                int found = -1, count = 0;
                for (int i = 0; i < sheet.GrabPoints.Count; i++)
                    if (Plain(sheet.GrabPoints[i].Name) == want) { found = i; count++; }
                if (count == 1) return Taken(kind, self, sheet, sheet.GrabPoints[found]) ? null : values[found];
                if (count > 1) return null;
            }
            return null;
        }

        /// <summary>
        /// The template's grab point a grip point moves: for Main Grip the one the hand sheet marks as the main grip, for
        /// Fore Grip the only one at or under the template's fore grip object. Null when that is not certain or it is taken.
        /// </summary>
        internal static string MatchByRole(Component kind, TubeKitHandShapes self, PointRole role)
        {
            var sheet = SheetOf(kind);
            if (sheet == null || !(kind is TubeKitFirearm gun)) return null;
            var values = Values(sheet);
            int found = -1, count = 0;
            if (role == PointRole.MainGrip)
            {
                for (int i = 0; i < sheet.GrabPoints.Count; i++)
                    if (sheet.GrabPoints[i].MainGrip) { found = i; count++; }
            }
            else
            {
                var t = TemplateSheets.Get(gun.template, "firearm");
                var at = t != null ? t.Point("foreGrip") : null;
                if (at == null || string.IsNullOrEmpty(at.Path)) return null;
                for (int i = 0; i < sheet.GrabPoints.Count; i++)
                    if (SheetMath.Under(sheet.GrabPoints[i].Path, at.Path)) { found = i; count++; }
            }
            if (count != 1 || Taken(kind, self, sheet, sheet.GrabPoints[found])) return null;
            return values[found];
        }
    }
}
