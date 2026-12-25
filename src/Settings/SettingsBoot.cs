// The Settings module's start, called once from Kit.Start: it checks ConfiguR's page hook and the widgets, sets
// TubeFeatures.Settings, and subscribes to the hook. Owner: the Settings module.
using System;

namespace TubeKit.Backend
{
    internal static class SettingsBoot
    {
        internal static void Boot()
        {
            SettingsHub.Book = null;
            string why;
            try { why = ConfiguRMenus.Probe(); }
            catch (Exception e) { why = "the game's ConfiguR app is not as TubeKit knows it (" + e.GetType().Name + ": " + e.Message + ")"; }
            if (why != null)
            {
                TubeFeatures.Settings.SetUnavailable(why);
                KitLog.Warning($"TubeKit cannot add settings pages: {why}. Mod settings stay on the Mods page.");
                return;
            }
            ConfiguRMenus.Hook();
            SettingsHub.Book = new SettingsBook<UnityEngine.MonoBehaviour, SettingsPage, SettingsRow>(ConfiguRMenus.Instance, SettingsHub.Compare);
            TubeGame.Quitting += SettingsHub.FlushDrags;
            // a page kept out of ConfiguR comes back to it when the wrist menu goes away (ConfiguRMenus.Wanted)
            TubeFeatures.WristMenu.Changed += f =>
            {
                if (!f.IsAvailable) Host.Post(() => Safe.Run(null, "adding the wrist-only settings pages to ConfiguR", () => SettingsHub.Book?.BuildWanted()));
            };
            TubeFeatures.Settings.SetAvailable();
        }
    }
}
