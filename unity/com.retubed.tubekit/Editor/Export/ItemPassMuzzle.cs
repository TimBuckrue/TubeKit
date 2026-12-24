// Format 8's muzzle mounts and mount covers: TubeKit Firearm's Muzzle Mounts, Takes No Muzzle Device, and Muzzle Thread
// Length into firearm.muzzleMounts and firearm.muzzleThreadLength, and each TubeKit Mount Cover into its node's
// mountCover. The game's content list says which mount types are a muzzle's, and the template's sheet which types the
// template has and which rails, so a type that is no muzzle's and a cover whose mount the gun lacks are found here.
using System;
using System.Collections.Generic;
using TubeKit.Backend;
using UnityEngine;

namespace TubeKit.Unity.Editor
{
    internal sealed partial class ItemPass
    {
        /// <summary>the gun's muzzle mount types and thread length into the package</summary>
        void DoMuzzle(PkgFirearm pf, TubeKitFirearm g)
        {
            var list = new List<string>();
            foreach (var raw in g.muzzleMounts ?? new List<string>())
            {
                string s = (raw ?? "").Trim();
                if (s.Length == 0 || list.Contains(s)) continue;
                if (s.IndexOf(' ') >= 0 || s.StartsWith("own:", StringComparison.Ordinal))
                {
                    Error("The muzzle mount " + s + " must be a game mount type's ID or full content ID. Check it in the list of Muzzle Mounts.", g);
                    continue;
                }
                list.Add(s);
            }
            if (g.noMuzzleDevice)
            {
                if (list.Count > 0) Warn("Takes No Muzzle Device is on, so the checked Muzzle Mounts are not used. Turn one of the two off.", g);
                pf.MuzzleMounts = new List<string>();
            }
            else if (list.Count > 0) pf.MuzzleMounts = list;
            if (pf.MuzzleMounts != null && pf.MuzzleMounts.Count > 0 && ContentList.KnowsMuzzleMounts)
                foreach (var id in pf.MuzzleMounts)
                {
                    if (ContentList.MuzzleShape(id) != null) continue;
                    var listed = ContentList.Ids(ContentList.Mounts);
                    bool known = false;
                    foreach (var x in listed) if (x == id || x.EndsWith("/" + id, StringComparison.Ordinal)) { known = true; break; }
                    if (known && ContentList.MuzzleShape(Full(id, listed)) != null) continue;
                    Warn(known ? id + " is not a muzzle mount type of the game, so no muzzle device goes on it. Uncheck it."
                               : id + " is not a mount type of the game's content list. Uncheck it, or refresh the list in the TubeKit window.", g);
                }
            if (g.muzzleThreadLength.set)
            {
                float v = g.muzzleThreadLength.value;
                if (!(v > 0f) || v > PackageReader.MaxThreadLength || !Finite(v))
                    Error("Muzzle Thread Length must be above 0 and at most 0.1 meters. Turn it off for the template's.", g);
                else pf.MuzzleThreadLength = v;
            }
        }

        /// <summary>a mount type's full content ID in the listing, for a short ID</summary>
        static string Full(string id, IReadOnlyList<string> listed)
        {
            foreach (var x in listed) if (x.EndsWith("/" + id, StringComparison.Ordinal)) return x;
            return id;
        }

        /// <summary>each TubeKit Mount Cover into its node's mountCover</summary>
        void DoMountCovers()
        {
            // The root is a node only when it draws or holds something itself, so a cover on it is looked for by itself
            var onRoot = Root.GetComponent<TubeKitMountCover>();
            if (onRoot != null)
            {
                if (!firearm) Warn("The TubeKit Mount Cover on " + Who(Root) + " works on a gun only, so the part is always drawn. Add a TubeKit Firearm to the root, or remove it.", onRoot);
                else Error("TubeKit Mount Cover works on a child of the gun, not on its root. Move it to the part it hides or shows.", onRoot);
            }
            foreach (var n in Nodes)
            {
                if (n.IsRoot) continue;
                var mc = n.Go.GetComponent<TubeKitMountCover>();
                if (mc == null) continue;
                if (!firearm)
                {
                    Warn("The TubeKit Mount Cover on " + Who(n.Go) + " works on a gun only, so the part is always drawn. Add a TubeKit Firearm to the root, or remove it.", mc);
                    continue;
                }
                string mount = PackageReader.MuzzleMount;
                if (mc.mount == CoverMount.Rail)
                {
                    string rail = (mc.railName ?? "").Trim();
                    if (rail.Length == 0)
                    {
                        Error("The TubeKit Mount Cover on " + Who(n.Go) + " follows a rail with no name. Choose a rail in Rail Name.", mc);
                        continue;
                    }
                    mount = PackageReader.RailPoint + rail;
                }
                n.Pkg.MountCover = new PkgMountCover { Mount = mount, WhileMounted = mc.whileMounted == WhileMounted.Show ? "show" : "hide" };
            }
        }

        /// <summary>the sheet's checks: a list on a template with no muzzle, a cover whose mount the gun does not have</summary>
        void SheetMuzzle(TemplateSheet sheet)
        {
            var pf = Pkg.Firearm;
            if (pf == null) return;
            bool hasMuzzle = sheet.Point("muzzle") != null;
            if (!hasMuzzle && (pf.MuzzleMounts != null || pf.MuzzleThreadLength.HasValue))
                Warn("The template " + sheet.Id + " has no muzzle, so Muzzle Mounts and Muzzle Thread Length are not used.", gun);
            var tpl = sheet.Firearm != null ? sheet.Firearm.MuzzleMounts : null;
            bool muzzleMount = pf.MuzzleMounts != null ? pf.MuzzleMounts.Count > 0 : tpl == null || tpl.Count > 0;
            foreach (var n in Nodes)
            {
                var mc = n.Go.GetComponent<TubeKitMountCover>();
                if (mc == null || n.Pkg.MountCover == null) continue;
                string m = n.Pkg.MountCover.Mount;
                if (m == PackageReader.MuzzleMount)
                {
                    // a template's mount with its types taken away keeps the part as with nothing on. With no mount at all it is drawn
                    bool kept = pf.MuzzleMounts != null && pf.MuzzleMounts.Count == 0 && (tpl == null || tpl.Count > 0);
                    if (!muzzleMount)
                        Warn("The gun takes no muzzle device, so the TubeKit Mount Cover on " + Who(n.Go) + " is always "
                             + (kept && mc.whileMounted == WhileMounted.Show ? "hidden" : "drawn") + ". Check a Muzzle Mount on TubeKit Firearm, or remove it.", mc);
                    continue;
                }
                string rail = m.Substring(PackageReader.RailPoint.Length);
                if (sheet.Point(m) == null && !pf.Rails.Exists(r => r.Name == rail))
                    Warn("The gun has no rail " + rail + ", so the TubeKit Mount Cover on " + Who(n.Go) + " is always drawn. Choose one of its rails in Rail Name.", mc);
            }
        }
    }
}
