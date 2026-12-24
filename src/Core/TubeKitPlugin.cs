using BepInEx;
using BepInEx.Configuration;
using TubeKit.Backend;

namespace TubeKit
{
    /// <summary>
    /// TubeKit's own BepInEx plugin. Mods do not use this class. They use <see cref="TubeMod.Register"/>.
    /// </summary>
    [BepInPlugin(TubeKitInfo.Guid, TubeKitInfo.Name, TubeKitInfo.Version)]
    public sealed class TubeKitPlugin : BaseUnityPlugin
    {
        ConfigEntry<bool> verbose;

        /// <summary>the plugin, once it woke: its config is TubeKit's own settings file</summary>
        internal static TubeKitPlugin Instance { get; private set; }

        void Awake()
        {
            Instance = this;
            KitLog.Use(Logger);
            verbose = Config.Bind("Logging", "Verbose", false,
                "Write TubeKit's detail lines (every feature's state, every scene) to the log.");
            KitLog.Verbose = verbose.Value;
            verbose.SettingChanged += (s, e) => KitLog.Verbose = verbose.Value;
            SaveSwitch.Bind(Config);
            WristTabFit.Bind(Config);
            SoundsBoot.Bind(Config);
            Kit.Start(gameObject);
        }
    }
}
