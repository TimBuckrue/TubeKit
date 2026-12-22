// TubeKit's test mod for items in the Hub and the Facility. It reads the
// item package beside its DLL and lists it in the VendO:
//   HubMag     a magazine at 60 Meat, 15 Mustard, and 70 Metal, unlocked at level 6, on a chip in every VendO of stage 1
//   HubRound   a free round, unlocked at level 1 (from the start)
//   HubPistol  a plain G17 copy at its template's price, unlocked at level 1, on a chip in every VendO of Offices only
//   HubHalf    a magazine on a chip in half the VendOs of every campaign level, not unlocked by level
//   LootMag    a magazine in the game's loot (inLoot) with no hub part: the leak stage 5a closes
//   HubCrate   a prop at 40 Meat, 10 Mustard, and 25 Metal, unlocked at level 3, on a chip in every VendO of stage 1
//   HubRail    a rail attachment at 30 Meat and 20 Metal, unlocked at level 1, on a chip in every VendO of Offices only
//   HubBox     a prop with no hub part: sandbox only, no price, recycled for nothing
//   HubCarbine an M4A1 copy with no hub part: a mod gun to mount HubRail on
// Everything it checks lives in the self-test suites (SelfTest*.cs), which the release build leaves out: in a release
// build this plugin only lists the items.
using BepInEx;
using TubeKit;

namespace TubeKitHubTest
{
    [BepInPlugin(ModInfo.Guid, ModInfo.Name, ModInfo.Version)]
    [BepInDependency(TubeKitInfo.Guid, ModInfo.TubeKit)]
    public partial class HubTestMod : BaseUnityPlugin
    {
        internal static HubTestMod I;
        internal TubeMod Mod;
        internal ItemPackage Package;

        void Awake()
        {
            I = this;
            Mod = TubeMod.Register(this);
            Package = Mod.Items.LoadPackage("items");
            Mod.Vendo.AddPackage(Package);
            AddSuites();
        }

        partial void AddSuites();
    }
}
