// Hand shapes (docs\ITEM_PACKAGE.md, "Hand shapes"): each TubeKit Hand Shapes of the
// item becomes entries of handShapes, as HandShapeModel writes them, with the checks the reader would refuse and a few
// of the editor's own. With the item's hand sheet (docs\HAND_SHEET.md) in the project's hand folder, a grab point or a
// blend ID the game item does not have is a warning. Without one, nothing is said of them.
//
// - HandItemSheets: the project's hand sheets, UserSettings\TubeKit\hands, one <item>.handitem.json per game item,
//   read again when a file changes.
// - ItemPass.DoHandShapes: the export and the checks.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using TubeKit.Backend;
using UnityEditor;
using UnityEngine;

namespace TubeKit.Unity.Editor
{
    /// <summary>The hand sheets of game items in the project, by item ID. A sheet is the author's own and is never shipped.</summary>
    internal static class HandItemSheets
    {
        const string OverrideKey = "TubeKit.HandSheetFolder";

        sealed class Entry
        {
            internal DateTime Stamp;
            internal double LookedAt;
            internal HandItemSheet Sheet;
        }

        static readonly Dictionary<string, Entry> cache = new Dictionary<string, Entry>(StringComparer.OrdinalIgnoreCase);

        /// <summary>UserSettings\TubeKit\hands in the project, where `tubekit.py hands` writes in a Unity project.</summary>
        internal static string DefaultFolder => Path.Combine(TubeKitSettings.ProjectFolder, "UserSettings", "TubeKit", "hands");

        /// <summary>Another folder for this session, for tests. Empty: the project's own.</summary>
        internal static string FolderOverride
        {
            get { return SessionState.GetString(OverrideKey, ""); }
            set
            {
                SessionState.SetString(OverrideKey, value ?? "");
                Changed();
            }
        }

        internal static string Folder
        {
            get
            {
                string o = FolderOverride;
                return string.IsNullOrEmpty(o) ? DefaultFolder : o;
            }
        }

        /// <summary>The sheet file of a game item, or null when the value names none.</summary>
        internal static string FileOf(string itemId)
        {
            string id = TemplateSheets.IdOf(itemId);
            return id.Length == 0 ? null : Path.Combine(Folder, id + HandItemSheet.Suffix);
        }

        /// <summary>The game item's hand sheet when there is one and it reads. Else null. Read again when the file changed.</summary>
        internal static HandItemSheet Get(string itemId)
        {
            string file = FileOf(itemId);
            if (file == null) return null;
            double now = EditorApplication.timeSinceStartup;
            if (cache.TryGetValue(file, out var e) && now - e.LookedAt < 1.0) return e.Sheet;
            DateTime stamp;
            try { stamp = File.Exists(file) ? File.GetLastWriteTimeUtc(file) : DateTime.MinValue; }
            catch (Exception) { stamp = DateTime.MinValue; }
            if (e != null && e.Stamp == stamp)
            {
                e.LookedAt = now;
                return e.Sheet;
            }
            if (e != null) ExportCache.Bump();          // a sheet changed: the cached checks are stale
            e = new Entry { Stamp = stamp, LookedAt = now };
            if (stamp != DateTime.MinValue)
            {
                var r = HandSheetReader.ReadItemFile(file);
                e.Sheet = r != null && r.Error == null ? r.Value : null;
            }
            cache[file] = e;
            return e.Sheet;
        }

        /// <summary>Forgets every sheet read, after sheets were made or the folder changed.</summary>
        internal static void Changed()
        {
            cache.Clear();
            ExportCache.Bump();
        }
    }

    internal sealed partial class ItemPass
    {
        /// <summary>the TubeKit Hand Shapes of the item, in the order of the walk, the root's first</summary>
        readonly List<TubeKitHandShapes> handComponents = new List<TubeKitHandShapes>();
        /// <summary>the component of each entry of Pkg.HandShapes, by index</summary>
        readonly List<TubeKitHandShapes> writtenHands = new List<TubeKitHandShapes>();

        /// <summary>
        /// A GameObject that only holds hand shapes: TubeKit Hand Shapes and its Transform, no children. It is not a node
        /// of the package. On a template kind it is where the shapes of one of the template's grab points sit.
        /// </summary>
        internal static bool IsHandHolder(GameObject go)
        {
            if (go == null || go.transform.childCount > 0 || go.GetComponent<TubeKitHandShapes>() == null) return false;
            foreach (var c in go.GetComponents<Component>())
                if (c == null || !(c is Transform || c is TubeKitHandShapes)) return false;
            return true;
        }

        static string HandWord(bool left) => left ? "left" : "right";

        void DoHandShapes()
        {
            var rootShapes = Root.GetComponent<TubeKitHandShapes>();
            if (rootShapes != null) handComponents.Insert(0, rootShapes);
            if (handComponents.Count == 0) return;

            HandItemSheet templateSheet = null;
            if (template && KindComponent != null)
            {
                try { templateSheet = HandItemSheets.Get(TemplateSheets.TemplateOf(KindComponent)); }
                catch (Exception e) { Debug.LogException(e); }
            }

            var firstFor = new Dictionary<string, TubeKitHandShapes>(StringComparer.Ordinal);
            foreach (var c in handComponents)
            {
                if (c == null) continue;
                string who = Who(c.gameObject);
                string point = (c.grabPoint ?? "").Trim();
                string pointName;
                HandItemGrabPoint copied = null;
                HandItemSheet sheet = null;
                if (!template)
                {
                    if (point.Length > 0)
                    {
                        var i = Error("The hand shapes on " + who + " name the grab point " + point + ". On a " + KindLabel
                                      + ", hand shapes are for the TubeKit Grab Point on their own GameObject. Clear Grip.", c);
                        var target = c;
                        i.FixLabel = "Clear Grip";
                        i.Fix = () => ExportFix.Change("Clear Grip", target, () => target.grabPoint = "");
                        continue;
                    }
                    var gp = c.GetComponent<TubeKitGrabPoint>();
                    if (gp == null)
                    {
                        Error("The hand shapes on " + who + " have no grab point. On a " + KindLabel
                              + ", put TubeKit Hand Shapes on the GameObject of the TubeKit Grab Point it shapes.", c);
                        continue;
                    }
                    int k = WrittenGrips.FindIndex(g => g.Point == gp);
                    if (k < 0) continue;            // the grab point is left out, and its own line says why
                    var pkgPoint = Pkg.Grab.Points[k];
                    pointName = pkgPoint.Name;
                    try
                    {
                        sheet = HandItemSheets.Get(pkgPoint.CopyFrom);
                        if (sheet != null) copied = HandShapeModel.CopiedPoint(sheet, pkgPoint.CopyPoint);
                    }
                    catch (Exception e) { Debug.LogException(e); }
                }
                else
                {
                    if (point.Length == 0)
                    {
                        Error("The hand shapes on " + who + " name no grab point. On a " + KindLabel
                              + ", set Grip to the template's grab point by its object name, such as _MainGrip, its path, or (root).", c);
                        continue;
                    }
                    pointName = point;
                }

                if (firstFor.TryGetValue(pointName, out var first))
                {
                    Error("The hand shapes on " + Who(first.gameObject) + " and " + who + " are both for the grab point " + pointName
                          + ". A grab point has one TubeKit Hand Shapes. Remove one.", c);
                    continue;
                }
                firstFor[pointName] = c;

                // the template's grab point and its blend IDs, from the hand sheet
                List<string> blendIds = null;
                string others = null;        // another grab point of the template that has every pose these hand shapes hold
                if (template && templateSheet != null)
                {
                    var found = HandShapeModel.SheetPoints(templateSheet, pointName);
                    if (found.Count == 0)
                    {
                        var names = HandShapeModel.SheetPointNames(templateSheet);
                        Warn("The template " + templateSheet.Id + " has no grab point " + pointName + ", so the game skips the hand shapes on " + who + "."
                             + (names.Count > 0 ? " Its grab points: " + HandShapeModel.Words(names) + "." : " It has no grab points."), c);
                    }
                    else
                    {
                        blendIds = HandShapeModel.BlendIds(found);
                        others = OtherPointOf(c, templateSheet, pointName, blendIds);
                    }
                }
                else if (!template && copied != null) blendIds = HandShapeModel.BlendIds(new[] { copied });

                HandComponent(c, who, pointName, blendIds, others);
            }
        }

        /// <summary>
        /// When these hand shapes hold poses their grab point does not have, and another grab point of the template has
        /// every one of them, that grab point: the hand shapes were pointed elsewhere with their poses still on them.
        /// The template's main grip first. Null otherwise.
        /// </summary>
        static string OtherPointOf(TubeKitHandShapes c, HandItemSheet sheet, string pointName, List<string> blendIds)
        {
            if (c.shapes == null || sheet == null || blendIds == null) return null;
            var held = new List<string>();
            foreach (var s in c.shapes)
            {
                string id = s != null ? (s.shape ?? "").Trim() : "";
                if (id.Length > 0 && id != HandShape.Main && HandShapeModel.IsShapeId(id) && !held.Contains(id)) held.Add(id);
            }
            if (held.Count == 0 || held.TrueForAll(blendIds.Contains)) return null;
            string first = null;
            foreach (var name in HandShapeModel.SheetPointNames(sheet))
            {
                if (name == pointName) continue;
                var points = HandShapeModel.SheetPoints(sheet, name);
                var ids = HandShapeModel.BlendIds(points);
                if (!held.TrueForAll(ids.Contains)) continue;
                if (points.Exists(p => p.MainGrip)) return name;
                if (first == null) first = name;
            }
            return first;
        }

        /// <summary>One component's shapes: checked, cleaned, and added to Pkg.HandShapes.</summary>
        void HandComponent(TubeKitHandShapes c, string who, string pointName, List<string> blendIds, string others = null)
        {
            if (c.shapes == null) return;
            if (others != null)
            {
                // one line for all of them, with the way back, in place of one line for each pose
                var missing = new List<string>();
                foreach (var s in c.shapes)
                {
                    string sid = s != null ? (s.shape ?? "").Trim() : "";
                    if (sid.Length > 0 && sid != HandShape.Main && !blendIds.Contains(sid) && !missing.Contains(sid)) missing.Add(sid);
                }
                bool taken = false;
                foreach (var h in Root.GetComponentsInChildren<TubeKitHandShapes>(true))
                    if (h != c && (h.grabPoint ?? "").Trim() == others) taken = true;
                var w = Warn("The hand shapes on " + who + " hold poses of " + others + ", and their Grip is " + pointName + ", which has no "
                             + HandMenus.Few(missing) + ". The game skips those. Set Grip back to " + others + ", and press "
                             + HandMenus.AnotherLabel + " for " + pointName + ".", c);
                if (!taken)
                {
                    string back = others;
                    w.FixLabel = "Set Grip to " + back;
                    w.Fix = () => ExportFix.Change("Set Grip", c, () => c.grabPoint = back);
                }
            }
            var seen = new HashSet<string>(StringComparer.Ordinal);
            for (int k = 0; k < c.shapes.Count; k++)
            {
                var s = c.shapes[k];
                if (s == null) continue;
                string id = (s.shape ?? "").Trim();
                if (id.Length == 0)
                {
                    Error("Shape " + (k + 1) + " of the hand shapes on " + who + " has no ID. Set it to main or a blend ID, such as TRIGGER_PRESS.", c);
                    continue;
                }
                if (!HandShapeModel.IsShapeId(id))
                {
                    Error("The shape " + id + " of the hand shapes on " + who + " is neither main nor a blend ID. A blend ID has letters, digits, _, ., and -.", c);
                    continue;
                }
                if (!seen.Add(id))
                {
                    Error("The hand shapes on " + who + " have the shape " + id + " twice. Keep one.", c);
                    continue;
                }
                string what = (id == HandShape.Main ? "the main shape" : "the shape " + id) + " of the hand shapes on " + who;
                bool ok = true;
                var left = PkgHandOf(s.left, true, what, c, ref ok);
                var right = PkgHandOf(s.right, false, what, c, ref ok);
                if (!ok) continue;
                var clean = HandShapeModel.Clean(new PkgHandShape { GrabPoint = pointName, Shape = id, Left = left, Right = right });
                if (clean == null) continue;

                if (others == null && blendIds != null && id != HandShape.Main && !blendIds.Contains(id))
                    Warn("The grab point " + pointName + " has no state " + id + ", so the game skips " + what + "."
                         + (blendIds.Count > 0 ? " Its states: " + HandShapeModel.Words(blendIds) + "." : " It has no states."), c);

                Pkg.HandShapes.Add(clean);
                writtenHands.Add(c);
            }
        }

        /// <summary>One hand as the package holds it before it is cleaned, or null when it is not given. Errors clear ok.</summary>
        PkgHand PkgHandOf(HandShapeHand h, bool left, string what, TubeKitHandShapes c, ref bool ok)
        {
            if (h == null || !h.given) return null;
            string where = "The " + HandWord(left) + " hand of " + what;
            var p = new PkgHand { Base = h.baseShape == HandBase.Rest ? PkgHand.Rest : PkgHand.Game };
            var joints = new HashSet<string>(StringComparer.Ordinal);
            if (h.joints != null)
                foreach (var j in h.joints)
                {
                    if (j == null) continue;
                    string name = (j.joint ?? "").Trim();
                    int index = Array.IndexOf(HandJoints.Names, name);
                    if (index == HandJoints.Wrist)
                    {
                        Error(where + " names the wrist as a joint. The wrist's change goes in Wrist Move and Wrist Turn.", c);
                        ok = false;
                        continue;
                    }
                    if (index < 0)
                    {
                        int game = HandJoints.IndexOf(name);
                        Error(where + ": " + (name.Length == 0 ? "a joint has no name" : name + " is not a joint's name")
                              + (game >= 0 && game != HandJoints.Wrist ? ". TubeKit's name for it is " + HandJoints.NameOf(game) + "." : ". Use " + PackageReader.JointNamesText + "."), c);
                        ok = false;
                        continue;
                    }
                    if (!joints.Add(name))
                    {
                        Error(where + " has the joint " + name + " twice. Keep one.", c);
                        ok = false;
                        continue;
                    }
                    var q = Q(j.rotation);
                    if (!HandShapeModel.IsRotation(q))
                    {
                        Error(where + ": the change of " + name + " is not a rotation. A rotation is 4 numbers of length 1.", c);
                        ok = false;
                        continue;
                    }
                    p.Joints.Add(new KeyValuePair<string, float[]>(name, q));
                }
            var move = V3(h.wristMove);
            if (!HandShapeModel.IsMove(move))
            {
                Error(where + ": Wrist Move is not 3 numbers.", c);
                ok = false;
            }
            else p.WristMove = move;
            var turn = Q(h.wristTurn);
            if (!HandShapeModel.IsRotation(turn))
            {
                Error(where + ": Wrist Turn is not a rotation. A rotation is 4 numbers of length 1.", c);
                ok = false;
            }
            else p.WristTurn = turn;
            return p;
        }

        static float[] Q(Quaternion q) => new[] { q.x, q.y, q.z, q.w };

        // ------------------------------------------------------------------------------------------ package paths
        static readonly Regex HandPath = new Regex(@"^handShapes\[(\d+)\]");

        /// <summary>The component behind a path of handShapes, or null when the path is not one of them.</summary>
        UnityEngine.Object ResolveHands(string path)
        {
            var m = HandPath.Match(path);
            if (!m.Success) return null;
            int k = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
            return k < writtenHands.Count && writtenHands[k] != null ? writtenHands[k] : (UnityEngine.Object)Root;
        }
    }
}
