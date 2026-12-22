// TubeKit's test mod for rounds, magazines, and guns made from game templates. It reads two
// item packages beside its DLL and lists them in the VendO:
//   items\       a hot 9x19 load, a 33-round pistol magazine, a pistol on G17Gen3 drawn by boxes, and a plain M4A1 copy
//   items\own\   a caliber and a magazine fit of the mod's own, with a round, a magazine, and a pistol that use them
//   items\pivot\ a pistol whose trigger, slide stop, and magazine catch turn about the model's own pivots
//   items\well\  a pistol with a magazine well of its own place and a magazine of its own fit and top round
//   items\format4\ a magazine with top steps and its control, and a pistol on the M1911A1 with rails of its own and
//                  the same pistol without them, and a pistol on the G17Gen3 with a well path of its own
//   items\actions\ a gun on each kind of action that does not load itself: a pump gun, a bolt action, two break
//                  actions, a rolling block, and a revolver
// Everything it checks lives in the self-test suites (SelfTest*.cs), which the release build leaves out: in a release
// build this plugin only lists the items.
using System.IO;
using BepInEx;
using TubeKit;

namespace TubeKitTemplatesTest
{
    [BepInPlugin(ModInfo.Guid, ModInfo.Name, ModInfo.Version)]
    [BepInDependency(TubeKitInfo.Guid, ModInfo.TubeKit)]
    public partial class TemplatesTestMod : BaseUnityPlugin
    {
        internal static TemplatesTestMod I;
        internal TubeMod Mod;
        internal ItemPackage Package, Own, Pivot, Well, Format4, Actions;

        void Awake()
        {
            I = this;
            Mod = TubeMod.Register(this);
            Package = Mod.Items.LoadPackage("items");
            Mod.Vendo.AddPackage(Package);
            Own = Mod.Items.LoadPackage(Path.Combine(Path.GetDirectoryName(Info.Location), "items", "own"));
            Mod.Vendo.AddPackage(Own);
            Pivot = Mod.Items.LoadPackage(Path.Combine(Path.GetDirectoryName(Info.Location), "items", "pivot"));
            Mod.Vendo.AddPackage(Pivot);
            Well = Mod.Items.LoadPackage(Path.Combine(Path.GetDirectoryName(Info.Location), "items", "well"));
            Mod.Vendo.AddPackage(Well);
            Format4 = Mod.Items.LoadPackage(Path.Combine(Path.GetDirectoryName(Info.Location), "items", "format4"));
            Mod.Vendo.AddPackage(Format4);
            Actions = Mod.Items.LoadPackage(Path.Combine(Path.GetDirectoryName(Info.Location), "items", "actions"));
            Mod.Vendo.AddPackage(Actions);
            AddSuites();
        }

        partial void AddSuites();
    }
}
