// Format 8's hands: TubeKit Firearm's Hands into firearm.hands, each control not As the template with its word. The
// template's sheet says which controls the template has, so one it does not have is found here, with a fix that sets
// it back to As the template.
using System.Collections.Generic;
using TubeKit.Backend;

namespace TubeKit.Unity.Editor
{
    internal sealed partial class ItemPass
    {
        /// <summary>the gun's hands into the package: null when every control is As the template</summary>
        void DoControlHands(PkgFirearm pf, TubeKitFirearm g)
        {
            Dictionary<string, string> hands = null;
            foreach (var c in PackageReader.HandControls)
            {
                string w = ControlHandsGui.Word(ControlHandsGui.Get(g.hands, c));
                if (w == null) continue;
                if (hands == null) hands = new Dictionary<string, string>();
                hands[c] = w;
            }
            pf.Hands = hands;
        }

        /// <summary>the sheet's check: a control the template does not have</summary>
        void SheetControlHands(TemplateSheet sheet)
        {
            var pf = Pkg.Firearm;
            var tpl = sheet.Firearm != null ? sheet.Firearm.Hands : null;
            if (pf == null || pf.Hands == null || tpl == null) return;
            foreach (var c in PackageReader.HandControls)
            {
                if (!pf.Hands.ContainsKey(c) || tpl.ContainsKey(c)) continue;
                var i = Warn("The template " + sheet.Id + " has no " + ControlWords(c) + ", so Hands: " + ControlHandsGui.Label(c) + " is not used. Set it to As the template.", gun);
                var g = gun;
                string control = c;
                i.FixLabel = "Set " + ControlHandsGui.Label(c) + " to As the template";
                i.Fix = () => ExportFix.Change(i.FixLabel, g, () => ControlHandsGui.Set(g.hands, control, ControlHand.Template));
            }
        }

        /// <summary>a control's words in a sentence, such as "magazine release"</summary>
        static string ControlWords(string c) => ControlHandsGui.Label(c).ToLowerInvariant();
    }
}
