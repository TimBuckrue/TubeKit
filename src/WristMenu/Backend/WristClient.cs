// TubeKit on a RETUBED that draws its own wrist page: the client's sources (the Settings module's pages and rows, the
// mods' wrist buttons) and its start. The rules are in WristHostClient.cs. WristMenuBoot asks Start first: with a host,
// TubeKit's own tab, its Harmony hook, and its late pass are never used, and every page and button goes to the host.
// Without one (RETUBED 0.3.0, or a handshake TubeKit does not know), Start returns false and TubeKit draws its tab.
using System;
using System.Collections.Generic;

// read by RETUBED the moment TubeKit loads: TubeKit is a client of its wrist page, so RETUBED never gives its tab up for
// it. A TubeKit that still draws its own tab (no host found) is seen by its tab object, so there is never a second tab
[assembly: System.Reflection.AssemblyMetadata("RETUBED.WristClient", "1")]

namespace TubeKit.Backend
{
    internal static class WristClient
    {
        /// <summary>true when TubeKit is RETUBED's client: no tab of its own, every page and button on RETUBED's</summary>
        internal static bool Active { get; private set; }

        /// <summary>the start of every host key of a TubeKit page</summary>
        internal const string KeyPrefix = "tubekit:";

        internal static WristHandshake Host { get; private set; }
        internal static WristHostMenus<SettingsPage, SettingsRow> Menus { get; private set; }
        internal static WristHostButtons<WristButton> Buttons { get; private set; }

        /// <summary>RETUBED's menus seen so far that are still there (the self-test reads them)</summary>
        internal static readonly List<object> Seen = new List<object>();

        /// <summary>why TubeKit draws its own tab: the host's absence or what it lacks, or null when it is a client</summary>
        internal static string WhyNot { get; private set; }

        static bool updatePosted;

        /// <summary>from WristMenuBoot: true when the host is there and TubeKit became its client</summary>
        internal static bool Start()
        {
            var t = WristHandshake.Find(AppDomain.CurrentDomain.GetAssemblies());
            var h = WristHandshake.Bind(t, out string why);
            if (h == null)
            {
                WhyNot = why;
                if (t != null) KitLog.Warning("TubeKit draws its own wrist tab: " + why + ".");
                else KitLog.Detail("wrist menu: " + why + ", so TubeKit draws its own tab");
                return false;
            }
            Host = h;
            Menus = new WristHostMenus<SettingsPage, SettingsRow>(h, new SettingsRows());
            Buttons = new WristHostButtons<WristButton>(h, new ButtonSource());
            var book = new SettingsBook<object, SettingsPage, SettingsRow>(Menus, SettingsHub.Compare);
            foreach (var p in SettingsHub.AllPages()) book.AddPage(p);
            SettingsHub.WristBook = book;
            Active = true;
            try
            {
                h.Claim(TubeKitInfo.Version);
                // called at once for every menu RETUBED has, and for each later one
                h.OnMenu(MenuBuilt);
            }
            catch (Exception e)
            {
                KitLog.Warning("TubeKit could not join RETUBED's wrist page: " + e.GetType().Name + ": " + e.Message);
            }
            KitLog.Info($"wrist menu: RETUBED draws the RETUBED tab (handshake version {h.Version}). TubeKit's pages and buttons are on it");
            return true;
        }

        static void MenuBuilt(object menu)
        {
            Safe.Run(null, "adding TubeKit's pages to RETUBED's wrist page", () =>
            {
                Seen.RemoveAll(m => !WristHandshake.Alive(m));
                if (!Seen.Contains(menu)) Seen.Add(menu);
                SettingsHub.WristBook?.MenuOpened(menu);
                Buttons.MenuOpened(menu);
                KitLog.Detail($"wrist menu: RETUBED built a wrist menu, {SettingsHub.WristBook?.Pages.Count ?? 0} TubeKit page(s) and {WristButtonHub.Ordered().Length} button(s) go on it");
            });
        }

        /// <summary>buttons changed (one added, a mod turned off): the host's menus at the next frame</summary>
        internal static void RequestUpdate()
        {
            if (!Active || updatePosted) return;
            updatePosted = true;
            Host_Post(() =>
            {
                updatePosted = false;
                Safe.Run(null, "updating TubeKit's wrist buttons on RETUBED's wrist page", () =>
                {
                    Buttons.Update();
                    Menus.RequestRefresh();
                });
            });
        }

        static void Host_Post(Action a) => Backend.Host.Post(a);

        /// <summary>for the self-test's log: the handshake, RETUBED's menus, and what TubeKit put on each</summary>
        internal static string Report()
        {
            var sb = new System.Text.StringBuilder();
            sb.Append($"RETUBED draws the wrist page (handshake version {Host?.Version}), place {WristMenuRules.PlaceName(Places.Now())}");
            Seen.RemoveAll(m => !WristHandshake.Alive(m));
            sb.Append($", {Seen.Count} menu(s) of RETUBED's");
            foreach (var p in SettingsHub.AllPages())
                sb.Append($"\n  page {p.Title} ({KeyPrefix}{p.Key}): {p.RowList.Count} row(s), on {p.ShownOnWrist} menu(s){(p.OnWristMenu ? "" : ", kept off the wrist")}");
            foreach (var b in WristButtonHub.Ordered())
                sb.Append($"\n  button {b.Definition.Name} ({b.Mod.Guid}.{b.Definition.Id}): shown on {ShownIn(b)} menu(s), {b.Status}");
            var h = WristMenus.LiveHandler();
            var s = h != null ? SelfTestWristHost.ScreenOf(h) : null;
            if (s != null)
            {
                try { sb.Append("\n  RETUBED's list now: ").Append(string.Join(", ", ListTitles(s))); }
                catch (Exception e) { sb.Append("\n  RETUBED's list could not be read: " + e.Message); }
            }
            return sb.ToString();
        }

        static List<string> ListTitles(object screen)
        {
            var list = new List<string>();
            foreach (var o in SelfTestWristHost.Shown(screen))
            {
                var p = o?.GetType().GetProperty("Title");
                list.Add(p != null ? p.GetValue(o) as string : o?.ToString());
            }
            return list;
        }

        /// <summary>
        /// a button's settings page opened on RETUBED's menu the press came from: null when it opened, else why not
        /// </summary>
        internal static string ShowPage(object menu, SettingsPage page)
        {
            if (!Active || Host == null) return "RETUBED's wrist page is not there";
            if (!Host.CanShowPage) return "this RETUBED's wrist page cannot open a settings page from a button";
            var hp = Menus.PageOn(menu, page);
            if (hp == null) return $"RETUBED's wrist page does not show the settings page {page.Title}";
            return Host.ShowPage(menu, hp) ? null : $"RETUBED's wrist page could not open the settings page {page.Title}";
        }

        /// <summary>how many of RETUBED's menus show the button now</summary>
        internal static int ShownIn(WristButton b) => Active && Buttons != null ? Buttons.ShownIn(b) : 0;

        // ---- the sources

        sealed class SettingsRows : IWristHostRows<SettingsPage, SettingsRow>
        {
            // apart from the keys of RETUBED's sections and of mods on RETUBED's own hook: the host returns the page a key has
            public string Key(SettingsPage page) => KeyPrefix + page.Key;
            public string Title(SettingsPage page) => page.Title;
            public bool Wanted(SettingsPage page) => page.OnWristMenu && page.Mod.Status.State != FeatureState.Off;
            public IList<SettingsRow> Rows(SettingsPage page) => page.RowList;

            public string Kind(SettingsRow row)
            {
                switch (WristMenuRules.FieldOf((int)row.Look))
                {
                    case WristField.Options: return row.Look == RowLook.Toggle ? WristHostKind.Toggle : WristHostKind.Choice;
                    case WristField.Steps: return WristHostKind.Steps;
                    case WristField.Button: return WristHostKind.Button;
                    default: return WristHostKind.Label;
                }
            }

            public string Label(SettingsRow row) => row.Label;

            public Func<string[]> Options(SettingsRow row)
            {
                switch (Kind(row))
                {
                    case WristHostKind.Toggle: return () => new[] { row.OffText, row.OnText };
                    case WristHostKind.Choice: return () => row.Labels ?? new[] { "" };
                    case WristHostKind.Steps:
                        return () =>
                        {
                            int n = System.Math.Max(0, row.Count);
                            var texts = new string[n + 1];
                            for (int i = 0; i <= n; i++) texts[i] = SettingsHub.SafeText(row, i);
                            return texts;
                        };
                    default: return null;
                }
            }

            public Func<int> Get(SettingsRow row) => () => SettingsHub.SafeIndex(row);

            public Action<int> Set(SettingsRow row) => i =>
            {
                // a dimmed or locked row takes no change. The host shows the value again at its next look
                if (SettingsHub.Refreshing || !row.IsEnabledNow()) return;
                SettingsHub.PlayerSet(row, i);
            };

            public Action Press(SettingsRow row) => () =>
            {
                if (!row.IsEnabledNow()) return;
                SettingsHub.PlayerPressed(row);
            };

            // always: a mod sets ShownWhen after the row is made, so after it reached RETUBED
            public Func<bool> Shown(SettingsRow row) => row.ShownWhenSays;
            public Func<bool> Enabled(SettingsRow row) => row.IsEnabledNow;
            public string Reason(SettingsRow row) => row.IsLockedHere() ? WristMenuRules.LockedText : null;

            public void Failed(SettingsPage page, SettingsRow row, Exception e)
            {
                string why = e.GetType().Name + ": " + e.Message;
                if (row == null)
                    page.Mod.Log.WarningOnce("tubekit-wrist-page:" + page.Key,
                        $"The settings page \"{page.Title}\" could not be added to RETUBED's wrist page ({why}). Its settings are on the VendO and the Mods page.");
                else
                    page.Mod.Log.WarningOnce("tubekit-wrist-row:" + page.Key + ":" + row.Label,
                        $"The settings row \"{row.Label}\" could not be added to RETUBED's wrist page ({why}). Its setting is on the VendO and the Mods page.");
                page.Mod.Log.Debug(e.ToString());
            }

            public void Post(Action action) => Host_Post(() => Safe.Run(null, "refreshing RETUBED's wrist page", action));
        }

        sealed class ButtonSource : IWristHostButtons<WristButton>
        {
            public IList<WristButton> Ordered() => WristButtonHub.Ordered();
            public string Id(WristButton b) => b.Mod.Guid + "." + b.Definition.Id;
            public string Title(WristButton b) => b.Definition.Name;
            public Action Press(WristButton b, object menu) => () => WristButtonHub.Press(null, b, menu);
            public Func<bool> Shown(WristButton b) => () => WristButtonHub.Wanted(b, Places.Now());

            public void Failed(WristButton b, Exception e)
            {
                b.Mod.Log.Warning($"The wrist button {b.Definition.Name ?? b.Definition.Id} could not be added to RETUBED's wrist page ({e.GetType().Name}: {e.Message}).");
                b.Mod.Log.Debug(e.ToString());
            }
        }
    }
}
