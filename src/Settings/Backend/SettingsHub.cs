// The Settings module's state across every mod: the pages in their order, the bookkeeping of which ConfiguR shows what
// (SettingsBook), the config entries the rows show, refreshes on the main thread, and the held-back save of a drag.
// No game types here: everything that touches ConfiguR and its widgets is in ConfiguRMenus.
using System;
using System.Collections;
using System.Collections.Generic;
using BepInEx.Configuration;
using UnityEngine;

namespace TubeKit.Backend
{
    internal static class SettingsHub
    {
        static readonly object gate = new object();
        static readonly List<SettingsPage> all = new List<SettingsPage>();
        static readonly Dictionary<ConfigEntryBase, List<SettingsPage>> pagesOfEntry = new Dictionary<ConfigEntryBase, List<SettingsPage>>();
        static readonly HashSet<ConfigFile> watched = new HashSet<ConfigFile>();
        static readonly HashSet<SettingsPage> pending = new HashSet<SettingsPage>();
        static bool refreshPosted;
        static long seq;

        /// <summary>the menus: null until the probe found ConfiguR's page hook</summary>
        internal static SettingsBook<MonoBehaviour, SettingsPage, SettingsRow> Book;

        /// <summary>the wrist menus (WristMenus): null until the wrist menu module started</summary>
        internal static SettingsBook<object, SettingsPage, SettingsRow> WristBook;  // TubeKit's own wrist menus (Handler) or RETUBED's (WristClient)

        /// <summary>true while TubeKit itself sets widgets: the widgets' change events are then not the player's</summary>
        internal static bool Refreshing;

        internal static long NextSeq()
        {
            lock (gate) return ++seq;
        }

        internal static int Compare(SettingsPage a, SettingsPage b) => SettingsRules.ComparePages(a.Order, a.Seq, b.Order, b.Seq);

        /// <summary>the page of a ConfiguR tab key, or null for a tab that is not TubeKit's</summary>
        internal static SettingsPage PageByKey(string key)
        {
            if (key == null) return null;
            lock (gate)
                foreach (var p in all)
                    if (p.Key == key) return p;
            return null;
        }

        /// <summary>a key no other mod's page has (a clash is one warning in the mod's log)</summary>
        internal static string Claim(TubeMod mod, string key, string title)
        {
            lock (gate)
            {
                string k = SettingsRules.Unique(key, x =>
                {
                    foreach (var p in all)
                        if (p.Key == x) return true;
                    return false;
                });
                if (k != key)
                    mod.Log.Warning($"The settings page \"{title}\" uses the key \"{key}\", which another mod's page has. It uses \"{k}\" instead.");
                return k;
            }
        }

        internal static void PageAdded(SettingsPage page)
        {
            int inConfiguR = 0;
            lock (gate)
            {
                all.Add(page);
                foreach (var p in all)
                    if (p.Mod == page.Mod && (p.OnConfiguR || !p.OnWristMenu)) inConfiguR++;
            }
            // a soft note, never a limit: the owner's aim is a short ConfiguR, one tab a mod at most
            if (inConfiguR > 1)
                page.Mod.Log.InfoOnce("tubekit-settings-configur-pages",
                    $"{page.Mod.Name} puts {inConfiguR} pages in ConfiguR. Settings belong on the wrist menu: keep one ConfiguR page at most, for what needs a VendO.");
            if (!TubeFeatures.Settings.IsAvailable)
                page.Mod.Log.WarningOnce("tubekit-settings-unavailable",
                    $"The settings page \"{page.Title}\" is not shown in the ConfiguR app: {TubeFeatures.Settings.Reason}. Its settings are on the Mods page.");
            OnMain(() => Book?.AddPage(page));
            OnMain(() => WristBook?.AddPage(page));
        }

        internal static void RowAdded(SettingsRow row)
        {
            if (row.Entry != null) Watch(row.Entry, row.Page);
            OnMain(() => Book?.AddRow(row.Page, row));
            OnMain(() => WristBook?.AddRow(row.Page, row));
        }

        /// <summary>the mod was turned off: its pages are taken out of every ConfiguR</summary>
        internal static void ModOff(TubeMod mod)
        {
            SettingsPage[] list;
            lock (gate) list = all.FindAll(p => p.Mod == mod).ToArray();
            foreach (var p in list)
            {
                p.Status.Set(FeatureState.Off, mod.Status.Reason);
                var page = p;
                OnMain(() => Book?.HidePage(page));
                OnMain(() => WristBook?.HidePage(page));
            }
        }

        /// <summary>the page is in ConfiguR now: it asks to be, a VendO button opens it, or the wrist cannot show it</summary>
        internal static bool InConfiguR(SettingsPage page) =>
            SettingsRules.InConfiguR(page.OnConfiguR || page.VendoOpens, page.OnWristMenu, TubeFeatures.WristMenu.IsAvailable);

        /// <summary>a page's place in ConfiguR may have changed: every ConfiguR app open now builds the pages it now wants</summary>
        internal static void ConfiguRWantedChanged() => OnMain(() => Book?.BuildWanted());

        internal static int ShownIn(SettingsPage page) => Book != null && TubeGame.IsMainThread ? Book.ShownIn(page) : 0;

        internal static int ShownOnWrist(SettingsPage page) => WristBook != null && TubeGame.IsMainThread ? WristBook.ShownIn(page) : 0;

        /// <summary>every page, in the order they were added</summary>
        internal static SettingsPage[] AllPages()
        {
            lock (gate) return all.ToArray();
        }

        static void OnMain(Action a)
        {
            if (Host.IsMainThread) Safe.Run(null, "TubeKit's settings pages", a);
            else Host.Post(() => Safe.Run(null, "TubeKit's settings pages", a));
        }

        // ---- the config entries the rows show

        static void Watch(ConfigEntryBase entry, SettingsPage page)
        {
            lock (gate)
            {
                if (!pagesOfEntry.TryGetValue(entry, out var list)) pagesOfEntry[entry] = list = new List<SettingsPage>();
                if (!list.Contains(page)) list.Add(page);
                var file = entry.ConfigFile;
                if (file == null || !watched.Add(file)) return;
                file.SettingChanged += OnSettingChanged;
                file.ConfigReloaded += OnConfigReloaded;
            }
        }

        static void OnSettingChanged(object sender, SettingChangedEventArgs e)
        {
            List<SettingsPage> list;
            lock (gate)
            {
                if (e?.ChangedSetting == null || !pagesOfEntry.TryGetValue(e.ChangedSetting, out list)) return;
                list = new List<SettingsPage>(list);
            }
            foreach (var p in list) RequestRefresh(p);
        }

        static void OnConfigReloaded(object sender, EventArgs e)
        {
            var file = sender as ConfigFile;
            var list = new List<SettingsPage>();
            lock (gate)
                foreach (var kv in pagesOfEntry)
                    if (kv.Key.ConfigFile == file)
                        foreach (var p in kv.Value)
                            if (!list.Contains(p)) list.Add(p);
            foreach (var p in list) RequestRefresh(p);
        }

        // ---- refresh: always on the main thread, at the next frame, once however many changes came in

        internal static void RequestRefresh(SettingsPage page)
        {
            if (page == null) return;
            lock (gate)
            {
                pending.Add(page);
                if (refreshPosted) return;
                refreshPosted = true;
            }
            Host.Post(RunPending);
        }

        static void RunPending()
        {
            HashSet<SettingsPage> now;
            lock (gate)
            {
                refreshPosted = false;
                now = new HashSet<SettingsPage>(pending);
                pending.Clear();
            }
            RefreshNow(p => now.Contains(p));
        }

        /// <summary>refreshes now on the main thread (which null: every page)</summary>
        internal static void RefreshNow(Func<SettingsPage, bool> which)
        {
            if (Book == null && WristBook == null) return;
            if (!Host.IsMainThread)
            {
                Host.Post(() => RefreshNow(which));
                return;
            }
            bool was = Refreshing;
            Refreshing = true;
            try
            {
                if (Book != null) Safe.Run(null, "refreshing TubeKit's settings pages", () => Book.Refresh(which));
                if (WristBook != null) Safe.Run(null, "refreshing TubeKit's settings pages on the wrist menu", () => WristBook.Refresh(which));
            }
            finally { Refreshing = was; }
        }

        // ---- a drag: the entry follows at once, the file is saved 0.5 s after the last change

        sealed class Drag
        {
            internal bool WasOn;
            internal float Due;
        }

        static readonly Dictionary<ConfigFile, Drag> drags = new Dictionary<ConfigFile, Drag>();
        static bool dragRunning;

        /// <summary>runs the write with the file's own saving held back until the drag stops</summary>
        internal static bool DuringDrag(ConfigFile file, Func<bool> write)
        {
            if (file == null) return write();
            if (!drags.TryGetValue(file, out var d))
            {
                d = new Drag { WasOn = file.SaveOnConfigSet };
                drags[file] = d;
                file.SaveOnConfigSet = false;
            }
            d.Due = Time.unscaledTime + SettingsRules.DragSaveSeconds;
            if (!dragRunning)
            {
                dragRunning = true;
                Host.Run(SaveWhenStill());
            }
            return write();
        }

        static IEnumerator SaveWhenStill()
        {
            try
            {
                while (drags.Count > 0)
                {
                    yield return null;
                    float now = Time.unscaledTime;
                    foreach (var kv in new List<KeyValuePair<ConfigFile, Drag>>(drags))
                        if (now >= kv.Value.Due) Finish(kv.Key, kv.Value);
                }
            }
            finally { dragRunning = false; }
        }

        static void Finish(ConfigFile file, Drag d)
        {
            drags.Remove(file);
            file.SaveOnConfigSet = d.WasOn;
            if (d.WasOn) Safe.Run(null, "saving " + System.IO.Path.GetFileName(file.ConfigFilePath ?? "a config file"), file.Save);
        }

        /// <summary>saves what a drag still holds back (the game is closing)</summary>
        internal static void FlushDrags()
        {
            foreach (var kv in new List<KeyValuePair<ConfigFile, Drag>>(drags)) Finish(kv.Key, kv.Value);
        }

        // ---- what a row shows and writes, read and written inside a guard

        internal static int SafeIndex(SettingsRow row)
        {
            if (row?.GetIndex == null) return 0;
            return Safe.Run(row.Page.Mod.Log, $"reading the settings row \"{row.Label}\"", row.GetIndex, 0);
        }

        internal static string SafeText(SettingsRow row, int index)
        {
            if (row?.TextOf == null) return index.ToString(System.Globalization.CultureInfo.InvariantCulture);
            try { return row.TextOf(index) ?? ""; }
            catch (Exception e)
            {
                row.Page.Mod.Log.WarningOnce("tubekit-settings-format:" + row.Page.Key + ":" + row.Label,
                    $"The settings row \"{row.Label}\" could not format its value ({e.GetType().Name}: {e.Message}). It shows the number.");
                return row.NumberText != null ? row.NumberText(index) : index.ToString(System.Globalization.CultureInfo.InvariantCulture);
            }
        }

        /// <summary>the player set the row to this index: writes the entry, raises Changed. False when nothing changed</summary>
        internal static bool PlayerSet(SettingsRow row, int index)
        {
            if (row?.SetIndex == null) return false;
            var log = row.Page.Mod.Log;
            bool changed;
            if (row.Drag && row.Entry != null)
                changed = DuringDrag(row.Entry.ConfigFile, () => Safe.Run(log, $"writing the settings row \"{row.Label}\"", () => row.SetIndex(index), false));
            else
                changed = Safe.Run(log, $"writing the settings row \"{row.Label}\"", () => row.SetIndex(index), false);
            if (changed) row.RaiseChanged();
            return changed;
        }

        /// <summary>the player pressed a button row</summary>
        internal static void PlayerPressed(SettingsRow row)
        {
            if (row == null) return;
            if (row.Press != null) Safe.Run(row.Page.Mod.Log, $"the settings button \"{row.Label}\"", row.Press);
            row.RaiseChanged();
            RequestRefresh(row.Page);
        }
    }
}
