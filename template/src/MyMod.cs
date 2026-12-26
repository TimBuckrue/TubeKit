// The mod's plugin. Its name, GUID, author, and version come from tubekit.json through ModInfo, which the build writes
// into obj\ModInfo.cs. Change them in tubekit.json, never here.
using BepInEx;
using BepInEx.Configuration;
using TubeKit;

namespace MyMod
{
    [BepInPlugin(ModInfo.Guid, ModInfo.Name, ModInfo.Version)]
    [BepInDependency(TubeKitInfo.Guid, ModInfo.TubeKit)]
    public class MyModPlugin : BaseUnityPlugin
    {
        internal static TubeMod Mod;
        internal static ConfigEntry<bool> Enabled;

        void Awake()
        {
            // first: TubeKit knows the mod from here on (its log, its folders, its settings, its self-test)
            Mod = TubeMod.Register(this);

            // a setting, saved in BepInEx\config\<GUID>.cfg, and a page for it on the wrist menu's RETUBED tab
            Enabled = Config.Bind("General", "Enabled", true, "Turns the mod's feature on or off.");
            Mod.Settings.AddPage(ModInfo.Name).Toggle(Enabled, "Enabled");
            Enabled.SettingChanged += (sender, args) => Mod.Log.Info("Enabled is now " + Enabled.Value);

#if !RELEASE
            // the desktop self-test: src\SelfTestMyMod.cs, left out of the players' build
            SelfTests.Add(Mod);
#endif
            Mod.Log.Info($"{ModInfo.Name} {ModInfo.Version} is ready. Enabled: {Enabled.Value}");
        }
    }
}
