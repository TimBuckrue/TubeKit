// TubeKit for Unity's part of the spawn kind "item" (the reading part is Editor\Shared\ItemSpawnKind.cs): the Item field
// with its search list of the mod's own items and the game's items, the checks with their fixes, the field in
// levels.json, and the Scene view's box of the item's size with its name, with an arrow to the side a game steel
// target must be shot from where that side is measured.
//
// The checks: no item named; an ID that is neither one of the mod's items nor in the game content list; an item of the
// mod the game cannot place (the VendO does not list it); an enemy profile named as an item; and an item that stands
// inside a collider or has no ground within 5 m below it, with the fix that lifts it onto the ground below.
using System;
using System.Collections.Generic;
using TubeKit.Unity;
using TubeKit.Unity.Editor;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace TubeKit.Backend
{
    internal sealed partial class ItemSpawnKind
    {
        /// <summary>the farthest below an item the ground may be before the check warns, in meters</summary>
        internal const float GroundBelow = 5f;
        /// <summary>how far an item's box may sink into a collider before it counts as inside, in meters</summary>
        internal const float Sink = 0.01f;

        static readonly Color BoxColor = new Color(0.25f, 0.8f, 1f, 1f), MissingColor = new Color(1f, 0.35f, 0.3f, 1f);

        // ------------------------------------------------------------------------------------------ the inspector
        internal override void Inspector(SpawnInspector i)
        {
            var p = i.Find("item");
            if (p == null) return;
            var r = EditorGUILayout.GetControlRect(true, EditorGUIUtility.singleLineHeight);
            var label = EditorGUI.BeginProperty(r, new GUIContent("Item", p.tooltip), p);
            var field = new Rect(r.x, r.y, r.width - 28f, r.height);
            var btn = new Rect(field.xMax + 2f, r.y, 26f, r.height);
            EditorGUI.showMixedValue = p.hasMultipleDifferentValues;
            EditorGUI.BeginChangeCheck();
            var text = EditorGUI.DelayedTextField(field, label, p.stringValue ?? "");
            if (EditorGUI.EndChangeCheck()) p.stringValue = (text ?? "").Trim();
            EditorGUI.showMixedValue = false;
            var rows = Rows(i.Spawn);
            bool open = ContentIdField.PickButton(btn, rows.Count > 0, rows.Count > 0 ? "Choose one of this mod's items or a game item."
                : "No game content list and no items of this mod. Refresh the list in the TubeKit window, or add the level to a profile with items.");
            if ((open || (i.OpenPicker && rows.Count > 0)) && Event.current.type != EventType.Layout)
            {
                var targets = p.serializedObject.targetObjects;
                ContentIdPicker.Show(btn, rows, p.stringValue, v => ContentIdField.Apply(targets, "item", v));
            }
            EditorGUI.EndProperty();
            string what = Describe(i.Spawn);
            if (what != null) EditorGUILayout.LabelField(" ", what, EditorStyles.miniLabel);
        }

        /// <summary>the search list's rows: the mod's items first, then the game's, targets marked</summary>
        internal static List<PickRow> Rows(TubeKitSpawn spawn)
        {
            var rows = new List<PickRow>();
            foreach (var o in SpawnContent.OwnItems(spawn.gameObject.scene))
                rows.Add(new PickRow(o.Id, "This mod" + (o.Name != o.Id ? ": " + o.Name : "") + (o.Placeable ? "" : ", not in the VendO")));
            foreach (var g in SpawnContent.Items)
            {
                string tail = VendoMath.Tail(g.Id);
                string label = g.Name != tail ? g.Name : "";
                if (IsTarget(tail)) label = label.Length > 0 ? "Target, " + label : "Target";
                rows.Add(new PickRow(g.Id, label, g.Id.StartsWith("extref://" + VendoMath.GameModule + "/", StringComparison.Ordinal) ? tail : g.Id));
            }
            return rows;
        }

        static bool IsTarget(string name)
        {
            string n = name.ToLowerInvariant();
            return n.StartsWith("target_", StringComparison.Ordinal) || n.Contains("ballisticblock") || n.Contains("popsteel") || n.Contains("platerack");
        }

        /// <summary>the line under the field: the item's name and size, or null</summary>
        static string Describe(TubeKitSpawn spawn)
        {
            string id = (spawn.item ?? "").Trim();
            if (id.Length == 0) return null;
            var own = OwnItem(spawn, id);
            if (own != null) return own.Name + ", " + Size(own.Box.size);
            var g = SpawnContent.Item(id);
            if (g == null) return null;
            return g.Name + (g.Box.HasValue ? ", " + Size(g.Box.Value.size) : "");
        }

        static string Size(Vector3 s) => $"{s.x:0.##} x {s.y:0.##} x {s.z:0.##} m";

        static OwnItemInfo OwnItem(TubeKitSpawn spawn, string id)
        {
            foreach (var o in SpawnContent.OwnItems(spawn.gameObject.scene)) if (o.Id == id) return o;
            return null;
        }

        // ------------------------------------------------------------------------------------------ the export
        internal override bool Export(SpawnExport e, TubeKitSpawn spawn, LvlSpawn s)
        {
            string id = (spawn.item ?? "").Trim();
            string who = "The item spawn " + spawn.name;
            if (id.Length == 0)
            {
                Choose(e.Error(who + " names no item. Choose one with the search button.", spawn), spawn);
                return false;
            }
            if (id.StartsWith("extref://", StringComparison.Ordinal))
            {
                if (!SpawnsFeature.IsContentId(id))
                {
                    Choose(e.Error(who + " names " + id + ", which is not a content ID. Choose an item with the search button.", spawn), spawn);
                    return false;
                }
                s.Parts.Set(new ItemSpawn { Id = id });
                if (SpawnContent.Listed && SpawnContent.Item(id) == null)
                {
                    if (SpawnContent.Profile(id) != null)
                    {
                        var i = e.Error(who + " names " + VendoMath.Tail(id) + ", which is an enemy, not an item. Make it an Enemy Spawn.", spawn);
                        var enemy = SpawnKinds.Of("enemy");
                        if (enemy != null)
                        {
                            i.FixLabel = "Make it an Enemy Spawn";
                            i.Fix = () => ExportFix.Change("Make it an Enemy Spawn", spawn, () => SwitchToEnemy(spawn, id, enemy));
                        }
                        return false;
                    }
                    var near = SpawnContent.ItemByName(VendoMath.Tail(id));
                    if (near != null && near.Id != id)
                    {
                        var w = e.Warning(who + " names " + id + ", which the game content list does not have. The game's item of that name is " + near.Id + ".", spawn);
                        w.FixLabel = "Use " + near.Id;
                        w.Fix = () => ExportFix.Change("Use the game item", spawn, () => spawn.item = near.Id);
                    }
                    else Choose(e.Warning(who + " names " + id + ", which the game content list does not have, so the game may not place it. Choose another, or refresh the list in the TubeKit window.", spawn), spawn);
                }
                Placement(e, spawn, Box(spawn));
                return true;
            }
            OwnItemInfo own = null;
            foreach (var o in e.OwnItems) if (o.Id == id) { own = o; break; }
            if (own == null)
            {
                var g = SpawnContent.ItemByName(id);
                var i = e.Error(who + " names " + id + ", which is not one of this mod's items" + (g != null ? ". The game has an item of that name." : ". Choose an item with the search button."), spawn);
                if (g != null)
                {
                    i.FixLabel = "Use the game's " + id;
                    i.Fix = () => ExportFix.Change("Use the game item", spawn, () => spawn.item = g.Id);
                }
                else Choose(i, spawn);
                return false;
            }
            var pkgItem = OwnPkgItem(e, id);
            s.Parts.Set(new ItemSpawn { Id = id, Own = true, ContentId = pkgItem != null ? pkgItem.ContentId : null });
            if (!own.Placeable)
            {
                var i = e.Warning(who + " places " + own.Name + ", which the VendO does not list, so the game cannot place it. Turn on Listed in its VendO part.", spawn);
                var item = own.Item;
                i.FixLabel = "List it in the VendO";
                i.Fix = () => ExportFix.Change("List the item in the VendO", item, () =>
                {
                    if (item.vendo == null) item.vendo = new VendoSettings();
                    item.vendo.listed = true;
                    SpawnContent.ForgetOwnItems();
                });
            }
            Placement(e, spawn, own.Box);
            return true;
        }

        /// <summary>the item of the package being built, for its content ID, or null (the inspector's checks build none)</summary>
        static PkgItem OwnPkgItem(SpawnExport e, string id)
        {
            var b = e.Level.Build;
            if (b == null) return null;
            foreach (var it in b.Doc.Items) if (it.Id == id) return it;
            return null;
        }

        /// <summary>a check's fix that selects the spawn and opens its search list</summary>
        static void Choose(Issue i, TubeKitSpawn spawn)
        {
            i.FixLabel = "Choose an item";
            i.Fix = () => SpawnEditor.OpenPicker(spawn);
        }

        static void SwitchToEnemy(TubeKitSpawn spawn, string id, SpawnKind enemy)
        {
            spawn.kind = enemy.Word;
            spawn.item = "";
            spawn.enemy = id;
        }

        /// <summary>
        /// Whether the item stands: its box must not be inside a collider (it may rest on one), and there must be ground
        /// within GroundBelow under it. Both are warnings with the fix that lifts it onto the ground below
        /// </summary>
        void Placement(SpawnExport e, TubeKitSpawn spawn, Bounds? box)
        {
            var b = box ?? new Bounds(Vector3.up * SpawnContent.UnknownSize.y * 0.5f, SpawnContent.UnknownSize);
            var t = spawn.transform;
            Physics.SyncTransforms();
            string what = null;
            bool inside = box.HasValue && Inside(spawn, b, out what);
            WorldBox(t, b, out var center, out float bottom, out _);
            bool ground = Ground(spawn, new Vector3(center.x, bottom + Sink, center.z), GroundBelow + Sink, out _);
            if (!inside && ground) return;
            string who = "The item spawn " + spawn.name;
            var i = inside
                ? e.Warning(who + " stands inside " + what + ", so the item jumps out or falls through when the level loads. Lift it onto the ground below.", spawn)
                : e.Warning(who + " has no ground within " + GroundBelow.ToString("0") + " m below it, so the item falls when the level loads. Lift it onto the ground below.", spawn);
            if (Lift(spawn, b, out _))
            {
                i.FixLabel = "Lift it onto the ground below";
                i.Fix = () => { if (Lift(spawn, b, out float dy)) ExportFix.Change("Lift the item onto the ground", t, () => t.position += Vector3.up * dy); };
            }
        }

        /// <summary>the box's middle, lowest, and highest points in the world</summary>
        static void WorldBox(Transform t, Bounds b, out Vector3 center, out float bottom, out float top)
        {
            var m = Matrix4x4.TRS(t.position, t.rotation, Vector3.one);
            center = m.MultiplyPoint3x4(b.center);
            bottom = float.MaxValue;
            top = float.MinValue;
            for (int k = 0; k < 8; k++)
            {
                var c = m.MultiplyPoint3x4(b.center + Vector3.Scale(b.extents, new Vector3((k & 1) != 0 ? 1 : -1, (k & 2) != 0 ? 1 : -1, (k & 4) != 0 ? 1 : -1)));
                bottom = Mathf.Min(bottom, c.y);
                top = Mathf.Max(top, c.y);
            }
        }

        /// <summary>true when the box, made Sink smaller on every side, meets a solid collider of the level that is not the spawn's own</summary>
        internal static bool Inside(TubeKitSpawn spawn, Bounds b, out string what)
        {
            what = null;
            var t = spawn.transform;
            var half = b.extents - Vector3.one * Sink;
            if (half.x <= 0f || half.y <= 0f || half.z <= 0f) return false;
            var center = t.position + t.rotation * b.center;
            foreach (var c in Physics.OverlapBox(center, half, t.rotation, ~0, QueryTriggerInteraction.Ignore))
            {
                if (!Counts(spawn, c)) continue;
                what = c.name;
                return true;
            }
            return false;
        }

        /// <summary>the ground below a point, within the distance, that is a solid collider of the level's scene</summary>
        internal static bool Ground(TubeKitSpawn spawn, Vector3 from, float distance, out RaycastHit ground)
        {
            ground = default;
            float best = float.MaxValue;
            bool found = false;
            foreach (var h in Physics.RaycastAll(from, Vector3.down, distance, ~0, QueryTriggerInteraction.Ignore))
            {
                if (!Counts(spawn, h.collider) || h.distance >= best) continue;
                best = h.distance;
                ground = h;
                found = true;
            }
            return found;
        }

        /// <summary>a collider the level exports, in the spawn's scene, not under the spawn itself</summary>
        static bool Counts(TubeKitSpawn spawn, Collider c)
        {
            if (c == null || !c.enabled || c.isTrigger) return false;
            if (c.gameObject.scene != spawn.gameObject.scene || c.transform.IsChildOf(spawn.transform)) return false;
            if (!c.gameObject.activeInHierarchy || c.CompareTag("EditorOnly")) return false;
            for (var p = c.transform.parent; p != null; p = p.parent) if (p.CompareTag("EditorOnly")) return false;
            return true;
        }

        /// <summary>how far to move the spawn up (or down) so its box rests on the first ground below the box's top. False when there is none</summary>
        internal static bool Lift(TubeKitSpawn spawn, Bounds b, out float dy)
        {
            dy = 0f;
            WorldBox(spawn.transform, b, out var center, out float bottom, out float top);
            if (!Ground(spawn, new Vector3(center.x, top + 0.02f, center.z), 200f, out var hit)) return false;
            dy = hit.point.y + 0.005f - bottom;
            return true;
        }

        // ------------------------------------------------------------------------------------------ levels.json
        internal override void Write(JsonOut.Obj o, LvlSpawn s)
        {
            var i = s.Parts.Get<ItemSpawn>();
            if (i != null) o.Add("id", JsonOut.Text(i.Id));
        }

        // ------------------------------------------------------------------------------------------ the Scene view
        internal override Bounds? Box(TubeKitSpawn spawn)
        {
            string id = (spawn.item ?? "").Trim();
            if (id.Length == 0) return null;
            var own = OwnItem(spawn, id);
            if (own != null) return own.Box;
            return SpawnContent.Item(id)?.Box;
        }

        internal override void Gizmo(TubeKitSpawn spawn, bool selected)
        {
            string id = (spawn.item ?? "").Trim();
            var box = Box(spawn);
            bool known = box.HasValue;
            var b = box ?? new Bounds(Vector3.up * SpawnContent.UnknownSize.y * 0.5f, SpawnContent.UnknownSize);
            var t = spawn.transform;
            var old = Gizmos.matrix;
            Gizmos.matrix = Matrix4x4.TRS(t.position, t.rotation, Vector3.one);
            var c = id.Length == 0 ? MissingColor : BoxColor;
            Gizmos.color = new Color(c.r, c.g, c.b, selected ? 0.22f : 0.1f);
            Gizmos.DrawCube(b.center, b.size);
            Gizmos.color = new Color(c.r, c.g, c.b, known ? 0.95f : 0.6f);
            Gizmos.DrawWireCube(b.center, b.size);
            Gizmos.matrix = old;
            // a game steel target whose shooting side is measured: the arrow points to that side, as a course target's does
            var side = ShotFrom(id);
            if (side.HasValue)
            {
                var (from, to) = Arrow(b, side.Value);
                var p0 = t.position + t.rotation * from;
                var p1 = t.position + t.rotation * to;
                var dir = (p1 - p0).normalized;
                float head = Vector3.Distance(p0, p1) * 0.25f;
                var hc = Handles.color;
                Handles.color = ArrowColor;
                Handles.DrawAAPolyLine(6f, p0, p1 - dir * head * 0.5f);
                // a filled head: a cone, solid from every side the Scene camera looks
                Handles.ConeHandleCap(0, p1 - dir * head * 0.5f, Quaternion.LookRotation(dir), head, EventType.Repaint);
                Handles.color = hc;
            }
            var cam = SceneView.currentDrawingSceneView != null ? SceneView.currentDrawingSceneView.camera : Camera.current;
            if (!selected && cam != null && (cam.transform.position - t.position).sqrMagnitude > 20f * 20f) return;
            string name = id.Length == 0 ? "No item" : Name(spawn, id);
            var top = t.position + t.rotation * (b.center + Vector3.up * b.extents.y) + Vector3.up * 0.06f;
            Handles.Label(top, name, SpawnEditor.LabelStyle);
        }

        /// <summary>
        /// the game's steel targets whose shooting side is measured for a plain placed item (the suite levels-facing), and
        /// that side in the item's own space. The game's other steel is left out: its plain kinds are loose props that
        /// count no hits, and no arrow is better than one that may point the wrong way
        /// </summary>
        static readonly Dictionary<string, Vector3> MeasuredSides = new Dictionary<string, Vector3>(StringComparer.Ordinal)
        {
            // a 9 mm hit on its front drops it. A hit on its back is counted and does not drop it
            { "extref://footlong.base/Item/Target_PopSteelClassicNoReset", Vector3.forward },
        };

        /// <summary>the arrow's color: a warm yellow that stands out against the spawn's light blue box</summary>
        static readonly Color ArrowColor = new Color(1f, 0.82f, 0.2f, 1f);

        /// <summary>the shortest the arrow is, in meters</summary>
        internal const float ShortestArrow = 0.5f;

        /// <summary>
        /// the arrow to the shooting side, in the item's own space: from the box's face on that side at the box's middle
        /// height, outward, as long as the box is tall and never under ShortestArrow
        /// </summary>
        internal static (Vector3 from, Vector3 to) Arrow(Bounds box, Vector3 side)
        {
            var n = side.normalized;
            var from = box.center + Vector3.Scale(n, box.extents);
            return (from, from + n * Mathf.Max(ShortestArrow, box.size.y));
        }

        /// <summary>the side in the item's own space a shooter must stand on for a game steel target to fall, when it is measured, else null</summary>
        internal static Vector3? ShotFrom(string id)
        {
            return MeasuredSides.TryGetValue((id ?? "").Trim(), out var side) ? side : (Vector3?)null;
        }

        static string Name(TubeKitSpawn spawn, string id)
        {
            var own = OwnItem(spawn, id);
            if (own != null) return own.Name;
            var g = SpawnContent.Item(id);
            return g != null && g.Name != VendoMath.Tail(id) ? g.Name : VendoMath.Tail(id);
        }
    }
}
