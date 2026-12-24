// TubeKit's test mod for a grip moved to the hand and for a palmed magazine. It reads the item package beside its DLL
// and lists it in the VendO:
//   TestBullpup        an M4A1 whose fore grip a Fore Grip point moves 30 cm back, as a bullpup's
//   TestBullpupFloat   the same distance made by moving the hand in its shape, not by a point: the control
//   TestForegrip       a vertical foregrip whose grip copies the game's, placed and turned as item-foregrip.md says
//   TestMug            the mug of item-grab-points.md, its grip placed and turned as the page says
//   TestPalmMag        a magazine on the G17's, its body lower than the template's, its palm grip shaped
// Everything it checks lives in the self-test suites (SelfTestHandGrips.cs), which the release build leaves out: in a
// release build this plugin only lists the items.
using BepInEx;
using TubeKit;

namespace TubeKitHandGripsTest
{
    [BepInPlugin(ModInfo.Guid, ModInfo.Name, ModInfo.Version)]
    [BepInDependency(TubeKitInfo.Guid, ModInfo.TubeKit)]
    public partial class HandGripsTestMod : BaseUnityPlugin
    {
        internal static HandGripsTestMod I;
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
