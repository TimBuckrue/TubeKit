// Kind muzzleDevice (item package format 10): TubeKit Muzzle Device on the item's root, a TubeKit Point with Muzzle for
// where the shot leaves, a TubeKit Point with Rail and a Rail Name for each of the template's mounts it moves, and a
// TubeKit Mount on a node for a rail of its own. The other half of ItemPass, as ItemPassMelee is for melee weapons: every
// mistake the reader would refuse is found here first, with the object to select.
using TubeKit.Backend;
using UnityEngine;

namespace TubeKit.Unity.Editor
{
    internal sealed partial class ItemPass
    {
        void DoMuzzleDevice()
        {
            var d = device;
            var pm = new PkgMuzzleDevice { Template = TemplateId(d.template, "muzzle device", "MuzzleDevice_A2FlashHider") };
            if (pm.Template.Length > 0) DeviceTemplateCheck(pm.Template, d);
            pm.Colliders = Colliders(d.colliders);
            if (d.suppressed.set) pm.Suppressed = d.suppressed.value;
            pm.FlashSuppression = Fraction(d.flashSuppression, "Flash Suppression", d);
            pm.SmokeSuppression = Fraction(d.smokeSuppression, "Smoke Suppression", d);
            if (d.inaccuracy.set)
            {
                if (!Finite(d.inaccuracy.value) || d.inaccuracy.value < 0f)
                    Error("The Inaccuracy must be 0 or more MOA. Turn it off for the template's.", d);
                else pm.InaccuracyMOA = d.inaccuracy.value;
            }
            foreach (var kv in devicePoints) pm.Points[kv.Key] = kv.Value.Key.Name;
            Pkg.MuzzleDevice = pm;
        }

        float? Fraction(OptionalFloat v, string label, Component c)
        {
            if (!v.set) return null;
            if (!Finite(v.value) || v.value < 0f || v.value > 1f)
            {
                Error("The " + label + " must be from 0 to 1. Turn it off for the template's.", c);
                return null;
            }
            return v.value;
        }

        /// <summary>
        /// The template against the game's content list, when it lists muzzle devices: a game item of another kind, or a
        /// muzzle device that cannot be a template (its reason), is an error. One the list does not have is a warning. No
        /// list, or one older than muzzle devices: not checked here, and TubeKit checks it in the game.
        /// </summary>
        void DeviceTemplateCheck(string id, TubeKitMuzzleDevice d)
        {
            var listed = Ui.Try(() => ContentList.ItemsOfKind(ContentList.MuzzleDevice), null);
            if (listed == null || listed.Count == 0) return;
            string kind = Ui.Try(() => ContentList.ItemField(id, "kind"), null);
            bool known = Ui.Try(() => ContentList.Label(ContentList.Items, id), null) != null || kind != null;
            if (kind == ContentList.MuzzleDevice)
            {
                if (Ui.Try(() => ContentList.IsTemplate(id), null) == false)
                {
                    string why = (Ui.Try(() => ContentList.ItemField(id, "templateWhy"), null) ?? "").Trim().TrimEnd('.');
                    Error("The template " + id + " cannot be a muzzle device's template" + (why.Length > 0 ? ": " + why : "") + ". Choose another game muzzle device.", d);
                }
                return;
            }
            if (kind != null || known)
                Error("The template " + id + " is not a muzzle device. Choose a game muzzle device, such as MuzzleDevice_A2FlashHider.", d);
            else
                Warn("The template " + id + " is not in the game's content list. Choose a game muzzle device, or refresh the list in the TubeKit window.", d);
        }

        /// <summary>The checks of a muzzle device that need its template's sheet. Warnings only.</summary>
        void SheetMuzzleDevice(TemplateSheet sheet)
        {
            var m = sheet.MuzzleDevice;
            if (m == null) return;
            foreach (var kv in devicePoints)
            {
                if (kv.Key == "muzzle") continue;
                string name = kv.Key.Substring(PackageReader.RailPoint.Length);
                if (!m.Mounts.Contains(name))
                    Warn("The template " + sheet.Id + " has no mount " + name + ", so the Rail point on " + Who(kv.Value.Key.Go) + " is not used."
                         + (m.Mounts.Count > 0 ? " Its mounts: " + string.Join(", ", m.Mounts) + "." : ""), kv.Value.Value);
            }
        }
    }
}
