// The Skins page: TubeKit's own page on the wrist menu's RETUBED tab, beside the mods' pages, made by the Settings module
// as any page, on the wrist only (the default).
// One choice row for each game item that has at least one skin, labeled with the item's name as the VendO shows it,
// with Default and each skin's name. A skin's name another skin of the item also has gets its mod's name after it. No
// page while no game item has a skin. Rows are added as items get their first skin. A row reads and writes the item's
// entry in TubeKit's config (SkinRegistry), so the choice is the same everywhere and kept between sessions.
using System;
using System.Collections.Generic;
using BepInEx.Configuration;

namespace TubeKit.Backend
{
    internal static class SkinPage
    {
        internal const string Title = "Skins", Key = "tubekit.skins";
        static SettingsPage page;
        static readonly Dictionary<string, SettingsRow> rows = new Dictionary<string, SettingsRow>(StringComparer.Ordinal);

        /// <summary>the page, or null while no game item has a skin (the tests read it)</summary>
        internal static SettingsPage Page => page;

        /// <summary>TubeKit's own config file, or null before TubeKit's plugin woke</summary>
        internal static ConfigFile Config() => TubeKitPlugin.Instance != null ? TubeKitPlugin.Instance.Config : null;

        /// <summary>the row of each item that has a skin and no row yet</summary>
        internal static void Build(ICollection<SkinnedItem> items)
        {
            if (items.Count == 0) return;
            if (page == null)
            {
                if (TubeKitPlugin.Instance == null)
                {
                    KitLog.WarningOnce("tk-skin-page", "TubeKit's Skins page cannot be made before TubeKit's plugin starts. Each item uses its first skin.");
                    return;
                }
                var own = TubeMod.Own(TubeKitPlugin.Instance);
                page = own.Settings.AddPage(Title, new SettingsPageOptions { Key = Key });
            }
            var sorted = new List<SkinnedItem>(items);
            sorted.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
            foreach (var si in sorted)
            {
                if (rows.ContainsKey(si.ContentId)) continue;
                rows[si.ContentId] = Row(si);
            }
        }

        static SettingsRow Row(SkinnedItem si)
        {
            var skins = si.Skins.ToArray();
            var labels = new string[skins.Length + 1];
            labels[0] = SkinRegistry.Default;
            for (int i = 0; i < skins.Length; i++)
            {
                string n = skins[i].Data.Name;
                bool twice = false;
                for (int k = 0; k < skins.Length; k++) if (k != i && skins[k].Data.Name == n) twice = true;
                labels[i + 1] = twice ? n + " (" + skins[i].Mod.Name + ")" : n;
            }
            var key = si.ContentId;
            return page.ChoiceRow(si.Choice, si.Name, labels, ChoiceStyle.Auto,
                () =>
                {
                    var now = Current(key);
                    if (now == null || now.Chosen == null) return 0;
                    int at = Array.IndexOf(skins, now.Chosen);
                    return at < 0 ? 0 : at + 1;
                },
                i =>
                {
                    var now = Current(key);
                    if (now == null || i < 0 || i > skins.Length) return false;
                    var want = i == 0 ? null : skins[i - 1];
                    if (want == now.Chosen && now.Choice != null && now.Choice.Value == (want == null ? SkinRegistry.Default : want.Key)) return false;
                    SkinRegistry.Store(now, want);
                    return true;
                });
        }

        static SkinnedItem Current(string contentId)
        {
            foreach (var si in SkinRegistry.ByDef.Values) if (si.ContentId == contentId) return si;
            return null;
        }
    }
}
