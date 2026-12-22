// TubeKit's template prototype: a developer-only test mod. It proves or kills "items by template" (a game gun,
// magazine, or round copied at run time while switched off, changed, given its own ItemDef, and switched on) before
// TubeKit's real implementation is designed. Everything it does lives in the self-test suites (SelfTest*.cs), which the
// release build leaves out: this plugin alone does nothing.
// Suites: dump, gun, round, magazine, rifle. See SelfTestSuites.cs.
using BepInEx;
using TubeKit;

namespace TubeKitTemplateProto
{
    [BepInPlugin(ModInfo.Guid, ModInfo.Name, ModInfo.Version)]
    [BepInDependency(TubeKitInfo.Guid, ModInfo.TubeKit)]
    public partial class TemplateProto : BaseUnityPlugin
    {
        internal static TubeMod Mod;

        void Awake()
        {
            Mod = TubeMod.Register(this);
            AddSuites();
        }

        partial void AddSuites();
    }
}
