// TubeKit's own page on the wrist menu's RETUBED tab, beside the mods' pages: the switch of mod items in saves ([Saves]
// ModItemsInVault, SaveSwitch.cs), so a player turns it on without opening the config file. The row writes the same
// config entry, so the file and the page always agree. The default stays off. The page is on the wrist only, so the
// VendO's ConfiguR stays short. It shows in ConfiguR while the wrist cannot show it (SettingsPageOptions.OnConfiguR).
// It is listed last on the tab: mods' pages come first.
//
// It takes effect when the game starts again, on and off alike: the vault part and the player's part install at start
// (the player's part is read when the Hub starts), the level rewards and the VendOs' lists are made before a change
// could reach them, and turning it off live could leave mod items in the hands, the pockets, and the vault with no
// pass to keep them. So the page says so, in one line shown only while the switch differs from what this session runs.
// The wrist has no row descriptions: what the switch does is a label row under it.
using System;

namespace TubeKit.Backend
{
    internal static class SavesPage
    {
        // the settings module keeps letters, digits, and underscores in a key and turns any other character into an
        // underscore, so the key is written as it ends up
        internal const string Title = "TubeKit", Key = "tubekit_main";
        internal const string SwitchLabel = "Mod Items in Hub and Facility";
        // the wrist's label rows are as wide as its fields: saves-switch checks each label fits its row
        internal const string Description = "Sold in the Hub and on Facility chips";
        internal const string RestartLine = "Restart the game to apply";

        /// <summary>the page, the switch's row, and the line about the restart, or null before Build (the tests read them)</summary>
        internal static SettingsPage Page;
        internal static SettingsRow SwitchRow, DescriptionRow, RestartRow;

        /// <summary>true while the switch shows another state than this session runs: it acts at the next start</summary>
        internal static bool WaitsForRestart
        {
            get
            {
                var e = SaveSwitch.Entry;
                return e != null && e.Value != SaveSwitch.VaultBooted;
            }
        }

        /// <summary>the page with its three rows, once, from ItemsBoot after the switch was read</summary>
        internal static void Build()
        {
            if (Page != null) return;
            var entry = SaveSwitch.Entry;
            if (entry == null || TubeKitPlugin.Instance == null) return;
            var own = TubeMod.Own(TubeKitPlugin.Instance);
            Page = own.Settings.AddPage(Title, new SettingsPageOptions { Key = Key, Order = int.MaxValue, OnWristMenu = true, OnConfiguR = false });
            SwitchRow = Page.Toggle(entry, SwitchLabel);
            DescriptionRow = Page.Label(Description);
            RestartRow = Page.Label(RestartLine);
            RestartRow.ShownWhen = () => WaitsForRestart;
            SwitchRow.Changed += row =>
            {
                KitLog.Info("items: mod items in the Hub and the Facility set " + (entry.Value ? "on" : "off") + " on TubeKit's page"
                            + (WaitsForRestart ? ", from the next start" : ""));
                Page.Refresh();
            };
        }
    }
}
