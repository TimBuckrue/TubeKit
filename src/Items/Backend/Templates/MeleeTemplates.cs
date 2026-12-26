// Kind melee (item package format 10): a knife, a club, a tool, or brass knuckles made from a game melee item. The
// mod's definition is made as every template kind's is (TemplateDefs.MakeDef): it keeps the template's properties, its
// ItemMeleeWeaponDef among them, and its VendO type. The copy is the template's prefab, made by TemplateCopy as a
// magazine's is, and changed here while it is switched off, before its MeleeWeapon wakes:
//   hideTemplate  all: every renderer of the template off, so the package's nodes are its look
//   blades        MeleeWeapon.blades[index]: its transform put at the node's pose in the item's frame (the cut runs
//                 from the blade's origin along its own axes), length, width, and sharpness set, and with the item's
//                 colliders from its nodes, the blade's colliders those of its colliders node and the nodes under it
//   blunts        with the item's colliders from its nodes, each MeleeWeapon.blunts entry takes every node collider no
//                 blade took
//   bluntDamage   MeleeWeapon.bluntDamageMultiplier
//   grip          the template's grab points (not one on the root) moved together, as one, so the first of them sits
//                 at the node
// Refused (TemplateDefs.NotATemplate and Check): the enemies' melee items (SosigMelee_*), a bayonet (an Attachment on
// the root), and an item without a MeleeWeapon on its root.
//
// Game side (v200609): MeleeWeapon (blades, blunts, bluntDamageMultiplier), MeleeBlade (length, width, sharpness,
// colliders), MeleeBlunt (colliders), GrabPoint, Attachment, ItemMeleeWeaponDef.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Footlong;
using Footlong.Content;
using UnityEngine;

namespace TubeKit.Backend
{
    internal static class MeleeTemplates
    {
        /// <summary>the prefix of the enemies' melee items, which are refused</summary>
        internal const string EnemyPrefix = "SosigMelee_";

        /// <summary>null when the game has what a melee weapon needs, else what is missing (ItemsBoot)</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static string Probe()
        {
            foreach (var f in new[] { "blades", "blunts", "bluntDamageMultiplier" })
                if (TemplateFields.Field(typeof(MeleeWeapon), f) == null) return "MeleeWeapon." + f;
            foreach (var f in new[] { "length", "width", "sharpness", "colliders" })
                if (TemplateFields.Field(typeof(MeleeBlade), f) == null) return "MeleeBlade." + f;
            if (TemplateFields.Field(typeof(MeleeBlunt), "colliders") == null) return "MeleeBlunt.colliders";
            return null;
        }

        // ------------------------------------------------------------------------------------------------ the template
        /// <summary>null when the game item can be a melee weapon's template by its definition, else why not (TemplateDefs.NotATemplate)</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static string NotMelee(ItemDef tpl, string asked)
        {
            string id = VendoMath.Tail(tpl.RefId.RefId ?? asked);
            if (id.StartsWith(EnemyPrefix, StringComparison.Ordinal) || id.StartsWith("Item/" + EnemyPrefix, StringComparison.Ordinal))
                return asked + " is an enemy's weapon, which a player cannot hold. Choose a melee item from the VendO, such as KitchenKnife";
            if (tpl.HasProperty<ItemFirearmDef>() || tpl.HasProperty<ItemRoundContainerDef>() || tpl.HasProperty<ItemRoundDef>())
                return asked + " is not a melee item";
            return null;
        }

        /// <summary>TemplateCopy's check of the template's prefab: null when it is a melee weapon TubeKit makes, else why not</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static string Check(TemplateItem t, GameObject go)
        {
            if (go.GetComponent<MeleeWeapon>() == null) return "the template " + t.Asked + " has no MeleeWeapon on its root, so it is not a melee item";
            if (go.GetComponent<Attachment>() != null) return "the template " + t.Asked + " is also an attachment (a bayonet), which this TubeKit version does not make";
            return null;
        }

        /// <summary>
        /// the template's blades in the hierarchy's order (the package's index): the weapon's MeleeBlade components. Read
        /// from the hierarchy, not MeleeWeapon.blades, since each blade joins that list only as it wakes: the copy is
        /// changed before it wakes, and the order of waking is Unity's
        /// </summary>
        internal static List<MeleeBlade> Blades(GameObject root)
        {
            var list = new List<MeleeBlade>();
            var mw = root != null ? root.GetComponent<MeleeWeapon>() : null;
            if (mw == null) return list;
            foreach (var b in root.GetComponentsInChildren<MeleeBlade>(true))
                if (b != null && b.GetComponentInParent<MeleeWeapon>(true) == mw) list.Add(b);
            return list;
        }

        /// <summary>a melee weapon's blade frames in its own frame, in the package's index order, or null when it is not one</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static List<Pose> BladePoses(GameObject item)
        {
            if (item == null || item.GetComponent<MeleeWeapon>() == null) return null;
            var rt = item.transform;
            var list = new List<Pose>();
            foreach (var b in Blades(item))
                list.Add(b == null ? new Pose(Vector3.zero, Quaternion.identity)
                                   : new Pose(rt.InverseTransformPoint(b.transform.position), Quaternion.Inverse(rt.rotation) * b.transform.rotation));
            return list;
        }

        /// <summary>the template's grab points that are not on its root, in the hierarchy's order</summary>
        internal static List<GrabPoint> GrabPoints(GameObject root)
        {
            var list = new List<GrabPoint>();
            foreach (var g in root.GetComponentsInChildren<GrabPoint>(true))
                if (g != null && g.transform != root.transform) list.Add(g);
            return list;
        }

        /// <summary>true when the template's only grab points are on its root (the brass knuckles)</summary>
        internal static bool GripOnRoot(GameObject root) => GrabPoints(root).Count == 0 && root.GetComponent<GrabPoint>() != null;

        // ------------------------------------------------------------------------------------------------ the copy
        /// <summary>TemplateCopy's changes of the inactive copy</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Edit(TemplateCopy.Copy c)
        {
            var m = c.Item.Data.Melee;
            if (m == null) return;
            if ((m.HideTemplate ?? "all") == "all") TemplateCopy.Hide(c, r => true);
            var root = c.Root;
            var mw = root.GetComponent<MeleeWeapon>();
            var rt = root.transform;

            // the grip first, so a blade node is read in the same frame as the template's parts
            if (m.Grip != null && c.Nodes.TryGetValue(m.Grip, out var gripNode))
            {
                var gps = GrabPoints(root);
                if (gps.Count == 0) c.Warn("griproot", "the template's grab point is on its root, so points.grip is not used. Its hand shapes say how it is held");
                else
                {
                    var first = gps[0].transform;
                    var move = Pose(gripNode) * Matrix4x4.Inverse(Pose(first));
                    var moved = new List<Transform>();
                    foreach (var g in gps)
                    {
                        var tr = g.transform;
                        if (TemplateCopy.Under(tr, moved)) continue;     // moved with its parent
                        var w = move * Pose(tr);
                        tr.SetPositionAndRotation(w.GetColumn(3), w.rotation);
                        moved.Add(tr);
                    }
                }
            }

            // the blades
            var blades = Blades(root);
            var taken = new HashSet<Collider>();
            foreach (var b in m.Blades)
            {
                if (b.Index < 0 || b.Index >= blades.Count || blades[b.Index] == null)
                {
                    c.Warn("blade" + b.Index, "the template has " + blades.Count + " blade" + (blades.Count == 1 ? "" : "s") + ", so melee.blades index " + b.Index + " is not used");
                    continue;
                }
                var blade = blades[b.Index];
                if (b.Node != null && c.Nodes.TryGetValue(b.Node, out var node))
                    blade.transform.SetPositionAndRotation(node.position, node.rotation);
                if (b.Length.HasValue) TemplateFields.Set(blade, "length", b.Length.Value);
                if (b.Width.HasValue) TemplateFields.Set(blade, "width", b.Width.Value);
                if (b.Sharpness.HasValue) TemplateFields.Set(blade, "sharpness", b.Sharpness.Value);
                if (c.UseNodeColliders && b.Colliders != null && c.Nodes.TryGetValue(b.Colliders, out var cn))
                {
                    var own = CollidersOf(c, cn);
                    foreach (var col in own) taken.Add(col);
                    TemplateFields.Set(blade, "colliders", own.ToArray());
                }
            }
            // with the colliders from the nodes, a blade the package did not name keeps no template collider that is off
            if (c.UseNodeColliders && c.NodeColliders.Count > 0)
            {
                var rest = new List<Collider>();
                foreach (var col in c.NodeColliders) if (!taken.Contains(col)) rest.Add(col);
                if (TemplateFields.Get<object>(mw, "blunts", null) is IList blunts)
                    foreach (var bl in blunts)
                        if (bl != null) TemplateFields.Set(bl, "colliders", rest.ToArray());
                for (int k = 0; k < blades.Count; k++)
                    if (blades[k] != null && !m.Blades.Exists(b => b.Index == k))
                        c.Warn("bladecol" + k, "the item takes its colliders from its nodes and names none for the template's blade " + k + ", so that blade cannot cut");
            }
            if (m.BluntDamage.HasValue) TemplateFields.Set(mw, "bluntDamageMultiplier", m.BluntDamage.Value);
        }

        /// <summary>the colliders built for a node and the nodes under it</summary>
        static List<Collider> CollidersOf(TemplateCopy.Copy c, Transform node)
        {
            var nodes = new HashSet<Transform>(c.Nodes.Values);
            var list = new List<Collider>();
            foreach (var col in c.NodeColliders)
            {
                if (col == null) continue;
                var t = col.transform;
                while (t != null && !nodes.Contains(t)) t = t.parent;
                if (t != null && (t == node || t.IsChildOf(node))) list.Add(col);
            }
            return list;
        }

        static Matrix4x4 Pose(Transform t) => Matrix4x4.TRS(t.position, t.rotation, Vector3.one);
    }
}
