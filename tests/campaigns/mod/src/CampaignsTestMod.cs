// TubeKit's test mod for custom Facility campaigns. It reads the item package
// and campaigns.json beside its DLL (items\):
//   Gauntlet   the banner gauntlet_banner.png, three loadouts (Breacher: 100 Money, a G17, two of its magazines, and two
//              of this mod's CampMag, with its own picture; Bare, free; the game's Scavenger), and four stages:
//                1  Upper Reach, label "Gauntlet Gate", fixed seed 1804289383, container, a key card door to stage 3 (L1)
//                2  Upper Reach or Infected Reach, random seed, none, next stage 4 (stage 3 is skipped)
//                3  Infected Reach, fixed seed 1189641421, everything (reached by the key card door only)
//                4  Upper Reach again, random seed, everything, the last stage
//   Proving    one stage of Upper Reach and TubeKit's plain banner, with a free loadout of nothing
//   Locked     from player level 20, no banner, the game's Scavenger, one stage of Habs with seed 99
// Everything it checks lives in the self-test suites (SelfTest*.cs), which the release build leaves out: in a release
// build this plugin only adds the campaigns.
using BepInEx;
using TubeKit;

namespace TubeKitCampaignsTest
{
    [BepInPlugin(ModInfo.Guid, ModInfo.Name, ModInfo.Version)]
    [BepInDependency(TubeKitInfo.Guid, ModInfo.TubeKit)]
    public partial class CampaignsTestMod : BaseUnityPlugin
    {
        internal static CampaignsTestMod I;
        internal TubeMod Mod;
        internal ItemPackage Package;

        void Awake()
        {
            I = this;
            Mod = TubeMod.Register(this);
            Package = Mod.Items.LoadPackage("items");
            Mod.Vendo.AddPackage(Package);
            Mod.Campaigns.LoadFile("items/campaigns.json");
            AddSuites();
        }

        partial void AddSuites();
    }
}
