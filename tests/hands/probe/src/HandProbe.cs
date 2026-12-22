// TubeKit's hand probe: a developer-only test mod. It reads how the game draws the player's hands and how its items
// shape them, before TubeKit's hand shaping is designed. Everything it does lives in the self-test suites (SelfTest*.cs),
// which the release build leaves out: this plugin alone does nothing.
// Suites: rig, shapes, picture, build. See SelfTestSuites.cs.
using BepInEx;
using TubeKit;

namespace TubeKitHandProbe
{
    [BepInPlugin(ModInfo.Guid, ModInfo.Name, ModInfo.Version)]
    [BepInDependency(TubeKitInfo.Guid, ModInfo.TubeKit)]
    public partial class HandProbe : BaseUnityPlugin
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
