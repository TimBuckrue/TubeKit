// TubeKit's test mod for hand shapes. It reads the item package beside its DLL and
// lists it in the VendO:
//   items\   a block whose grip copies a game laser's hold with two fingers and the wrist changed for each hand, and a
//            pistol on G17Gen3 whose main grip has a changed main shape and a trigger state of its own
// Everything it checks lives in the self-test suite (SelfTestHands.cs), which the release build leaves out: in a
// release build this plugin only lists the items.
using BepInEx;
using TubeKit;

namespace TubeKitHandsTest
{
    [BepInPlugin(ModInfo.Guid, ModInfo.Name, ModInfo.Version)]
    [BepInDependency(TubeKitInfo.Guid, ModInfo.TubeKit)]
    public partial class HandsTestMod : BaseUnityPlugin
    {
        internal static HandsTestMod I;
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
