// TubeKit's start: the host, the lifecycle hooks, the environment check, and each module's probe. Runs once, from
// TubeKitPlugin.Awake or from the first TubeMod.Register, whichever comes first (a mod without [BepInDependency] can
// load before TubeKit's own plugin).
using System;
using UnityEngine;

namespace TubeKit.Backend
{
    internal static class Kit
    {
        static bool started;

        internal static void Start(GameObject host = null)
        {
            if (started) return;
            started = true;
            if (host == null)
            {
                host = new GameObject("TubeKit host");
                UnityEngine.Object.DontDestroyOnLoad(host);
                host.hideFlags = HideFlags.HideAndDontSave;
            }
            Host.Attach(host);
            var info = TubeGame.Info;
            KitLog.Info($"TubeKit {TubeKitInfo.Version} for game build {TubeKitInfo.BuiltForGameBuild}: {info.Summary}");
            if (!info.IsRetubed)
                KitLog.Warning("TubeKit runs outside RETUBED. Features that need RETUBED report themselves unavailable.");
            else if (!info.IsKnownGameBuild)
                KitLog.Warning($"TubeKit {TubeKitInfo.Version} was made for game build {TubeKitInfo.BuiltForGameBuild}. This is {info.GameBuild ?? "an unknown build"}. Features that do not fit report themselves unavailable.");
            else if (info.RetubedVersion != null && !info.RetubedAtLeast(TubeKitInfo.MinRetubed))
                KitLog.Warning($"TubeKit {TubeKitInfo.Version} needs RETUBED {TubeKitInfo.MinRetubed} or newer. This is {info.RetubedVersion}. Update RETUBED.");
            Lifecycle.Install();
            string tables = ContentTables.Probe();
            if (tables != null)
                KitLog.Warning("the game's content tables are not as TubeKit knows them: " + tables);
            Boot("Settings", SettingsBoot.Boot);
            Boot("WristMenu", WristMenuBoot.Boot);
            Boot("Vendo", VendoBoot.Boot);
            Boot("Levels", LevelsBoot.Boot);
            Boot("Campaigns", CampaignsBoot.Boot);
            Boot("Items", ItemsBoot.Boot);
            Boot("Bundles", BundlesBoot.Boot);
            Boot("Tasks", TasksBoot.Boot);
            Boot("Import", ImportBoot.Boot);
            Boot("SelfTest", SelfTestBoot.Boot);
            Boot("Sounds", SoundsBoot.Boot);
            foreach (var f in TubeFeatures.All) KitLog.Detail("feature " + f);
        }

        static void Boot(string module, Action boot)
        {
            try { boot(); }
            catch (Exception e)
            {
                var f = TubeFeatures.Get(module);
                f?.SetUnavailable("TubeKit's " + module + " module failed to start (" + e.GetType().Name + ": " + e.Message + ")");
                KitLog.Error($"TubeKit's {module} module failed to start: {e.GetType().Name}: {e.Message}");
                KitLog.Debug(e.ToString());
            }
        }
    }
}
