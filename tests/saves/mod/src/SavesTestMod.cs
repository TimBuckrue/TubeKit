// TubeKit's test mod for saves that name items that are not installed (src\Items\Backend\Saves). It adds no items: its
// suite "saves" (SelfTestSaves.cs) works on the game's own guns, magazines, and lasers, and on copies of their saves
// in which a part names a content ID that does not exist. The release build leaves the suite out, and this plugin then
// does nothing.
using BepInEx;
using TubeKit;

namespace TubeKitSavesTest
{
    [BepInPlugin(ModInfo.Guid, ModInfo.Name, ModInfo.Version)]
    [BepInDependency(TubeKitInfo.Guid, ModInfo.TubeKit)]
    public partial class SavesTestMod : BaseUnityPlugin
    {
        internal static SavesTestMod I;
        internal TubeMod Mod;

        void Awake()
        {
            I = this;
            Mod = TubeMod.Register(this);
            AddSuites();
        }

        partial void AddSuites();
    }
}
