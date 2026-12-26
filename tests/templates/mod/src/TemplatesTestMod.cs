// TubeKit's test mod for rounds, magazines, and guns made from game templates. It reads two
// item packages beside its DLL and lists them in the VendO:
//   items\       a hot 9x19 load, a 33-round pistol magazine, a pistol on G17Gen3 drawn by boxes, and a plain M4A1 copy
//   items\own\   a caliber and a magazine fit of the mod's own, with a round, a magazine, and a pistol that use them
//   items\pivot\ a pistol whose trigger, slide stop, and magazine catch turn about the model's own pivots
//   items\well\  a pistol with a magazine well of its own place and a magazine of its own fit and top round
//   items\format4\ a magazine with top steps and its control, and a pistol on the M1911A1 with rails of its own and
//                  the same pistol without them, a pistol on the G17Gen3 with a well path of its own, one whose
//                  controls are limited to one hand (format 8's hands), and a pistol on the M1911A1 whose safety and
//                  trigger move by motions of their own (format 8's part motion)
//   items\actions\ a gun on each kind of action that does not load itself: a pump gun, a bolt action, two break
//                  actions, a rolling block, and a revolver
//   items\preview\ two magazines with stacks of their own, curved and turned per round, for the preview checks
//   items\topround\ format 9: a magazine with its top round moved on the template's fit, and one with a leaned stack
//   items\newguns\ the guns of game build v200609 as templates: a SPAS-12 with its pump, action lock lever, stock,
//                  and safety bound by role and its carrier release and action lock limited to one hand, an AKS-74U, a
//                  flattop AR-15, a Cortari, and a sawed-off coach gun
//   items\melee\  format 10: a kitchen knife with a longer blade of its own, a crowbar with both blades on nodes, and
//                  brass knuckles
//   items\muzzledevice\ format 10: a flash hider with its muzzle moved and a rail of its own, a suppressor with its
//                  values set, and a rail adapter with its rail moved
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
        internal ItemPackage Package, Own, Pivot, Well, Format4, Actions, Preview, TopRound, NewGuns, Melee, MuzzleDevices, ForeGrips;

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
            Preview = Mod.Items.LoadPackage(Path.Combine(Path.GetDirectoryName(Info.Location), "items", "preview"));
            Mod.Vendo.AddPackage(Preview);
            TopRound = Mod.Items.LoadPackage(Path.Combine(Path.GetDirectoryName(Info.Location), "items", "topround"));
            Mod.Vendo.AddPackage(TopRound);
            NewGuns = Mod.Items.LoadPackage(Path.Combine(Path.GetDirectoryName(Info.Location), "items", "newguns"));
            Mod.Vendo.AddPackage(NewGuns);
            Melee = Mod.Items.LoadPackage(Path.Combine(Path.GetDirectoryName(Info.Location), "items", "melee"));
            Mod.Vendo.AddPackage(Melee);
            MuzzleDevices = Mod.Items.LoadPackage(Path.Combine(Path.GetDirectoryName(Info.Location), "items", "muzzledevice"));
            Mod.Vendo.AddPackage(MuzzleDevices);
            ForeGrips = Mod.Items.LoadPackage(Path.Combine(Path.GetDirectoryName(Info.Location), "items", "foregrips"));
            Mod.Vendo.AddPackage(ForeGrips);
            AddSuites();
        }

        partial void AddSuites();
    }
}
