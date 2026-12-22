// The second mod of TubeKit's sounds test. It registers with TubeKit and nothing more: TubeKit reads its sounds.json
// beside the DLL by itself, and the suite "sounds" of tests\sounds\mod registers replacements for it through its
// TubeMod (TubeMod.All) to check two mods that replace the same sound, and the mod switched off.
using BepInEx;
using TubeKit;

namespace TubeKitSoundsOther
{
    [BepInPlugin(ModInfo.Guid, ModInfo.Name, ModInfo.Version)]
    [BepInDependency(TubeKitInfo.Guid, ModInfo.TubeKit)]
    public class OtherPlugin : BaseUnityPlugin
    {
        void Awake() => TubeMod.Register(this);
    }
}
