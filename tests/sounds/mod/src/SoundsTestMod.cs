// TubeKit's test mod for replacing the game's sounds (docs\SOUNDS.md). It reads its item package beside its DLL (a pistol
// on the G17Gen3, so it plays the G17's own sounds) and lists it in the VendO. TubeKit reads its items\sounds.json by
// itself. Its companion tests\sounds\other is a second mod with a sounds.json beside its DLL. Everything it checks lives
// in the suite "sounds" (SelfTestSounds.cs), which a release build leaves out. The suite needs the game's sound banks,
// so it runs with sound:
//
//   python tools\tubekit.py test-kit --only sounds --sound --tubekit build\TubeKit.dll --retubed C:\RETUBED
using BepInEx;
using TubeKit;

namespace TubeKitSoundsTest
{
    [BepInPlugin(ModInfo.Guid, ModInfo.Name, ModInfo.Version)]
    [BepInDependency(TubeKitInfo.Guid, ModInfo.TubeKit)]
    public partial class SoundsTestMod : BaseUnityPlugin
    {
        internal static SoundsTestMod I;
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
