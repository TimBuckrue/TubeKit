using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx.Configuration;
using TubeKit.Backend;

namespace TubeKit
{
    /// <summary>Options for a settings page. All are optional.</summary>
    public sealed class SettingsPageOptions
    {
        /// <summary>
        /// The page's key in ConfiguR. Null means one made from the mod's GUID and the title. Letters, digits, and
        /// underscores: other characters become underscores. Keep it the same between releases. Keys that start with
        /// "recomp" are RETUBED's and are refused with one warning, and a made key is used. A key another mod's page has
        /// gets a number added, with one warning.
        /// </summary>
        public string Key { get; set; }

        /// <summary>
        /// Where the page goes among the mods' pages: lower first, then in the order the pages were added. Every mod page
        /// comes after RETUBED's own pages. Default 0.
        /// </summary>
        public int Order { get; set; }

        /// <summary>
        /// True, the default: the page is on the wrist menu's RETUBED tab, so the player can change it mid-run without a
        /// VendO. False keeps it on the VendO's ConfiguR app only, for a page that makes no sense away from a VendO.
        /// </summary>
        public bool OnWristMenu { get; set; } = true;

        /// <summary>
        /// False, the default: the page is on the wrist menu's RETUBED tab only, so the VendO's ConfiguR app stays short.
        /// True also makes it a tab in ConfiguR, for a page that belongs at a VendO too. The page shows in ConfiguR anyway
        /// when the wrist cannot show it: when <see cref="OnWristMenu"/> is false, or <see cref="TubeFeatures.WristMenu"/>
        /// is unavailable (this game build's wrist menu is not as TubeKit knows it, or the RETUBED tab has no free place),
        /// and when a VendO button opens it (<see cref="VendoButtonAction.OpenSettings"/>).
        /// </summary>
        public bool OnConfiguR { get; set; }
    }

    /// <summary>
    /// A mod's settings pages: on the wrist menu's RETUBED tab, and as tabs of the VendO's ConfiguR app for a page that
    /// asks (<see cref="SettingsPageOptions.OnConfiguR"/>). Reach it as <c>mod.Settings</c>.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A row shows one entry of the mod's BepInEx config. The value lives in the config file, so the Mods page's
    /// <b>Settings</b> shows and edits it too, and a change on either side reaches the other: the page shows a value the
    /// mod sets in code, and BepInEx raises the entry's <c>SettingChanged</c> when the player changes the row.
    /// </para>
    /// <para>
    /// Add pages and rows at any time, best in <c>Awake</c> after binding the entries. TubeKit builds the page in every
    /// wrist menu, and in every ConfiguR the game makes (the Hub's VendO, each level's VendO) for a page that is there, and
    /// adds it to one that is already open. Call
    /// TubeKit on the main thread. A call from another thread takes effect at the next frame.
    /// </para>
    /// <para>
    /// When this RETUBED has no page hook (<see cref="TubeFeatures.Settings"/> is unavailable), no page is shown, every
    /// call still returns a page or row, and the settings stay in the config file and on the Mods page.
    /// </para>
    /// </remarks>
    /// <example>
    /// A page with one switch. The mod reads <c>on.Value</c> where it decides, and
    /// <c>on.SettingChanged</c> tells it about a change at once:
    /// <code>
    /// var mod = TubeMod.Register(this);
    /// var on = Config.Bind("General", "Enabled", true, "Scopes are never pulled to the eye.");
    /// mod.Settings.AddPage("No Eye Relief").Toggle(on, "No Eye Relief");
    /// </code>
    /// Config upkeep in <c>Awake</c>, for a mod that renamed itself and a section:
    /// <code>
    /// mod.Settings.AdoptConfigFile("yourname.oldname");   // first, before binding anything
    /// mod.Settings.MoveSection("Old Settings", "Settings"); // before binding the new section
    /// var shadows = Config.Bind("Settings", "Shadows", "Medium", ...);
    /// mod.Settings.RemoveOrphanedEntries();               // after binding everything
    /// </code>
    /// </example>
    public sealed class ModSettings
    {
        readonly TubeMod mod;
        readonly List<SettingsPage> pages = new List<SettingsPage>();

        internal ModSettings(TubeMod mod)
        {
            this.mod = mod;
            mod.Status.Changed += f =>
            {
                if (f.State == FeatureState.Off) SettingsHub.ModOff(mod);
            };
        }

        /// <summary>The mod this belongs to.</summary>
        public TubeMod Mod => mod;

        /// <summary>The pages added so far, in the order they were added.</summary>
        public IReadOnlyList<SettingsPage> Pages
        {
            get { lock (pages) return pages.ToArray(); }
        }

        /// <summary>
        /// Adds a page with this title. Adding a page with a key already used by this mod returns that page.
        /// </summary>
        /// <param name="title">The tab's text, such as the mod's name. Keep it short: about 20 characters fit. Null or
        /// empty means the mod's name.</param>
        /// <param name="options">The key and the order. Null means the defaults.</param>
        /// <returns>The page. Never null.</returns>
        public SettingsPage AddPage(string title, SettingsPageOptions options = null)
        {
            options = options ?? new SettingsPageOptions();
            title = string.IsNullOrEmpty(title) ? mod.Name : title;
            string want = SettingsRules.Clean(options.Key);
            if (want != null && SettingsRules.IsReserved(want))
            {
                mod.Log.Warning($"The settings page \"{title}\" cannot use the key \"{options.Key}\": keys that start with \"recomp\" are RETUBED's. It uses a key of its own.");
                want = null;
            }
            string key = want ?? SettingsRules.MakeKey(mod.Guid, title);
            SettingsPage page;
            lock (pages)
            {
                foreach (var p in pages)
                    if (p.RequestedKey == key) return p;
                page = new SettingsPage(mod, key, SettingsHub.Claim(mod, key, title), title, options.Order, options.OnWristMenu, options.OnConfiguR);
                pages.Add(page);
            }
            SettingsHub.PageAdded(page);
            return page;
        }

        /// <summary>
        /// The value of a key as written in the config file, before BepInEx checks it against the entry's acceptable
        /// values. Null when the file or the key is not there. Use it to carry a value over that a new release no longer
        /// accepts. Safe on any thread.
        /// </summary>
        /// <param name="section">The section, such as "General".</param>
        /// <param name="key">The key.</param>
        /// <returns>The value as written in the file, or null when the file has no such entry.</returns>
        public string RawValue(string section, string key)
        {
            try { return ConfigUpkeep.RawValue(ConfigUpkeep.ReadLines(mod.Config?.ConfigFilePath), section, key); }
            catch (Exception) { return null; }
        }

        /// <summary>
        /// Moves the values of an old section to a new one, before the new entries are bound, so a renamed section keeps
        /// the player's values. A value the new section already has wins. Writes one line when it moved anything. The
        /// file shows the new section after its next save.
        /// </summary>
        /// <param name="from">The old section.</param>
        /// <param name="to">The new section.</param>
        /// <returns>How many values moved.</returns>
        public int MoveSection(string from, string to)
        {
            try
            {
                var orphans = Orphans();
                if (orphans == null) return 0;
                var cfg = mod.Config;
                var moved = ConfigUpkeep.MoveSection(orphans, from, to, d => d.Section, d => d.Key,
                    (s, k) => new ConfigDefinition(s, k), d => cfg.ContainsKey(d));
                if (moved.Count > 0)
                    mod.Log.Info($"Moved {ConfigUpkeep.Count(moved.Count, "setting", "settings")} from [{from}] to [{to}]: {string.Join(", ", moved.ToArray())}.");
                return moved.Count;
            }
            catch (Exception e)
            {
                mod.Log.Warning($"The settings in [{from}] could not be moved to [{to}] ({e.GetType().Name}: {e.Message}).");
                return 0;
            }
        }

        /// <summary>
        /// Drops entries from the config file that no bound entry reads any more (left by older releases), with one line.
        /// Call it after binding every entry. BepInEx itself keeps such entries forever.
        /// </summary>
        /// <returns>How many entries were dropped.</returns>
        public int RemoveOrphanedEntries()
        {
            try
            {
                var orphans = Orphans();
                if (orphans == null || orphans.Count == 0) return 0;
                var gone = new List<string>();
                foreach (var kv in orphans) gone.Add(kv.Key.Section + "." + kv.Key.Key);
                orphans.Clear();
                mod.Config.Save();
                mod.Log.Info($"Removed {ConfigUpkeep.Count(gone.Count, "setting", "settings")} no longer used from the config file: {string.Join(", ", gone.ToArray())}.");
                return gone.Count;
            }
            catch (Exception e)
            {
                mod.Log.Warning($"Settings no longer used could not be removed from the config file ({e.GetType().Name}: {e.Message}).");
                return 0;
            }
        }

        /// <summary>
        /// For a mod that changed its GUID: when <c>&lt;oldGuid&gt;.cfg</c> is there and the mod's own file is not, the old
        /// file becomes the mod's and is read again. Call it first in <c>Awake</c>, before binding anything. One line when
        /// it moved the file. When the file cannot be moved, it is copied and the old file stays.
        /// </summary>
        /// <param name="oldGuid">The GUID of the mod's earlier releases.</param>
        /// <returns>True when the old file was taken over.</returns>
        public bool AdoptConfigFile(string oldGuid)
        {
            string path = mod.Config?.ConfigFilePath;
            string old = ConfigUpkeep.OldPath(path, oldGuid);
            if (old == null) return false;
            try
            {
                if (!ConfigUpkeep.Adopt(path, old)) return false;
                mod.Config.Reload();
                mod.Log.Info($"The settings in {oldGuid}.cfg carried over to {System.IO.Path.GetFileName(path)}.");
                return true;
            }
            catch (Exception e)
            {
                mod.Log.Warning($"The settings in {oldGuid}.cfg could not be carried over ({e.Message}). The defaults are used.");
                return false;
            }
        }

        /// <summary>BepInEx's entries read from the file and not bound yet (not public in BepInEx 5)</summary>
        Dictionary<ConfigDefinition, string> Orphans()
        {
            var prop = typeof(ConfigFile).GetProperty("OrphanedEntries", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            if (prop == null)
            {
                mod.Log.WarningOnce("tubekit-orphans", "This BepInEx keeps no list of unused config entries. Config upkeep does nothing.");
                return null;
            }
            return prop.GetValue(mod.Config, null) as Dictionary<ConfigDefinition, string>;
        }
    }
}
