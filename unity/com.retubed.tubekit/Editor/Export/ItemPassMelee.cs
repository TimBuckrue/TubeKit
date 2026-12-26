// Kind melee (item package format 10): TubeKit Melee on the item's root, a TubeKit Blade on each node that moves one of
// the template's blades, and a TubeKit Point with Grip for the hold. The other half of ItemPass, as ItemPassGloves is for
// gloves: every mistake the reader would refuse is found here first, with the object to select.
using System;
using System.Collections.Generic;
using TubeKit.Backend;
using UnityEngine;

namespace TubeKit.Unity.Editor
{
    internal sealed partial class ItemPass
    {
        /// <summary>the blades written, by their index, for the sheet's checks</summary>
        readonly Dictionary<int, TubeKitBlade> writtenBlades = new Dictionary<int, TubeKitBlade>();

        void DoMelee()
        {
            var me = melee;
            var pm = new PkgMelee { Template = TemplateId(me.template, "melee item", "KitchenKnife") };
            if (pm.Template.Length > 0) MeleeTemplateCheck(pm.Template, me);
            pm.Colliders = Colliders(me.colliders);
            bool nodeColliders = me.colliders == ColliderSource.Nodes
                                 || (me.colliders == ColliderSource.Auto && Nodes.Exists(n => n.Colliders.Count > 0));
            if (me.bluntDamage.set)
            {
                if (!Finite(me.bluntDamage.value) || me.bluntDamage.value < 0f)
                    Error("The Blunt Damage must be 0 or more. Turn it off for the template's.", me);
                else pm.BluntDamage = me.bluntDamage.value;
            }
            foreach (var n in Nodes)
            {
                var tb = n.Go.GetComponent<TubeKitBlade>();
                if (tb == null) continue;
                if (n.IsRoot)
                {
                    Error("The root has a TubeKit Blade. Put it on a child: the blade's frame is that child's place and turn.", tb);
                    continue;
                }
                if (tb.blade < 0)
                {
                    Error(Who(n.Go) + "'s Blade must be 0 or more: the template's blade, as its sheet numbers it.", tb);
                    continue;
                }
                if (writtenBlades.TryGetValue(tb.blade, out var other))
                {
                    Error(Who(n.Go) + " and " + Who(other.gameObject) + " are both the template's blade " + tb.blade + ". Give each its own Blade.", tb);
                    continue;
                }
                writtenBlades[tb.blade] = tb;
                var pb = new PkgBlade { Index = tb.blade, Node = n.Name };
                if (tb.length.set)
                {
                    if (!(tb.length.value > 0f)) Error(Who(n.Go) + "'s Length must be above 0 meters. Turn it off for the template's.", tb);
                    else pb.Length = tb.length.value;
                }
                if (tb.width.set)
                {
                    if (!(tb.width.value > 0f)) Error(Who(n.Go) + "'s Width must be above 0 meters. Turn it off for the template's.", tb);
                    else pb.Width = tb.width.value;
                }
                if (tb.sharpness.set)
                {
                    if (!Finite(tb.sharpness.value) || tb.sharpness.value < 0f) Error(Who(n.Go) + "'s Sharpness must be 0 or more. Turn it off for the template's.", tb);
                    else pb.Sharpness = tb.sharpness.value;
                }
                if (tb.collidersFromThisNode)
                {
                    if (!nodeColliders)
                        Warn(Who(n.Go) + " has Colliders From This Node, and the item takes its template's colliders, so it is not used. Set Colliders on TubeKit Melee to Nodes, or turn it off.", tb);
                    else if (!Nodes.Exists(x => x.Colliders.Count > 0 && Under(x, n)))
                        Error(Who(n.Go) + " has Colliders From This Node, and neither it nor a child has a collider. Add a collider, or turn it off.", tb);
                    else pb.Colliders = n.Name;
                }
                else if (nodeColliders)
                {
                    var i = Error(Who(n.Go) + " needs Colliders From This Node: the item takes its colliders from its nodes, so the blade cuts with this node's.", tb);
                    var blade = tb;
                    i.FixLabel = "Turn on Colliders From This Node";
                    i.Fix = () => ExportFix.Change("Colliders From This Node", blade, () => blade.collidersFromThisNode = true);
                }
                pm.Blades.Add(pb);
            }
            if (meleeGrip != null) pm.Grip = meleeGrip.Name;
            Pkg.Melee = pm;
        }

        /// <summary>true when the node is n or below it</summary>
        static bool Under(Node node, Node n)
        {
            for (var cur = node; cur != null; cur = cur.Parent) if (cur == n) return true;
            return false;
        }

        /// <summary>
        /// The template against the game's content list, when it lists melee items: a game item of another kind, or a melee
        /// item that cannot be a template (its reason), is an error. One the list does not have is a warning. No list, or one
        /// older than melee weapons: not checked here, and TubeKit checks it in the game.
        /// </summary>
        void MeleeTemplateCheck(string id, TubeKitMelee me)
        {
            var listed = Ui.Try(() => ContentList.ItemsOfKind(ContentList.Melee), null);
            if (listed == null || listed.Count == 0) return;
            string kind = Ui.Try(() => ContentList.ItemField(id, "kind"), null);
            bool known = Ui.Try(() => ContentList.Label(ContentList.Items, id), null) != null || kind != null;
            if (kind == ContentList.Melee)
            {
                if (Ui.Try(() => ContentList.IsTemplate(id), null) == false)
                {
                    string why = (Ui.Try(() => ContentList.ItemField(id, "templateWhy"), null) ?? "").Trim().TrimEnd('.');
                    Error("The template " + id + " cannot be a melee weapon's template" + (why.Length > 0 ? ": " + why : "") + ". Choose another game melee item.", me);
                }
                return;
            }
            if (kind != null || known)
                Error("The template " + id + " is not a melee item. Choose a game melee item, such as KitchenKnife.", me);
            else
                Warn("The template " + id + " is not in the game's content list. Choose a game melee item, or refresh the list in the TubeKit window.", me);
        }

        /// <summary>The checks of a melee weapon that need its template's sheet. Warnings only.</summary>
        void SheetMelee(TemplateSheet sheet)
        {
            var m = sheet.Melee;
            if (m == null) return;
            foreach (var kv in writtenBlades)
                if (m.Blade(kv.Key) == null)
                    Warn("The template " + sheet.Id + " has " + m.Blades.Count + " blade" + (m.Blades.Count == 1 ? "" : "s")
                         + ", so " + Who(kv.Value.gameObject) + "'s Blade " + kv.Key + " is not used." + (m.Blades.Count > 0 ? " Set it from 0 to " + (m.Blades.Count - 1) + "." : ""), kv.Value);
            if (meleeGrip != null && m.GripOnRoot)
                Warn("The template " + sheet.Id + " has its grab point on its root, so the Grip on " + Who(meleeGrip.Go) + " is not used. Shape the hands with TubeKit Hand Shapes instead.", meleeGrip.Go);
        }
    }
}
