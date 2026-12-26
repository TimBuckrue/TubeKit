// The wrist menu module's start, called once from Kit.Start: on a RETUBED with its own wrist page TubeKit becomes its
// client and stops here (WristClient). Else it checks every game member the module needs, patches the wrist menu's start
// once for every mod, gives the Settings module its second book (the wrist menus), and sets
// TubeFeatures.WristMenu. A missing member turns the module unavailable with one sentence that names it, and the VendO's
// ConfiguR app keeps every settings page. Owner: the wrist menu module.
using System;
using System.Reflection;

namespace TubeKit.Backend
{
    internal static class WristMenuBoot
    {
        internal static void Boot()
        {
            var f = TubeFeatures.WristMenu;
            // a RETUBED that draws its own wrist page: TubeKit is its client and draws no tab (WristClient.cs)
            bool client = false;
            try { client = WristClient.Start(); }
            catch (Exception e) { KitLog.Warning("TubeKit could not look for RETUBED's wrist page, so it draws its own tab: " + e.GetType().Name + ": " + e.Message); }
            if (client)
            {
                // the game members TubeKit reads of the wrist menu (the live menu, its tabs) are found as without a host:
                // the self-test's hold and its reads use them
                string unread = null;
                try { unread = WristMenus.Probe(); }
                catch (Exception e) { unread = e.GetType().Name + ": " + e.Message; }
                if (unread != null) KitLog.Detail("wrist menu: the self-test cannot read the game's wrist menu: " + unread);
                f.SetAvailable();
                Lifecycle.SceneLoaded += _ => SettingsHub.RefreshNow(null);
                WristButtonHub.UpdateAll();
                return;
            }
            string missing;
            try { missing = WristMenus.Probe(); }
            catch (Exception e) { missing = e.GetType().Name + ": " + e.Message; }
            if (missing == null)
            {
                var h = new HarmonyLib.Harmony(WristMenus.HarmonyId);
                try { WristMenus.Patch(h); }
                catch (Exception e)
                {
                    try { h.UnpatchSelf(); } catch (Exception) { }
                    var inner = e is TargetInvocationException && e.InnerException != null ? e.InnerException : e;
                    missing = inner.GetType().Name + ": " + inner.Message;
                    KitLog.Debug(inner.ToString());
                }
            }
            if (missing != null)
            {
                f.SetUnavailable("this game build's wrist menu is not as TubeKit knows it (" + missing + ")");
                KitLog.Warning("TubeKit's wrist menu module is off: " + f.Reason + ". Mod settings stay on the VendO and the Mods page.");
                WristButtonHub.UpdateAll();
                return;
            }
            var book = new SettingsBook<object, SettingsPage, SettingsRow>(WristMenus.Instance, SettingsHub.Compare);
            foreach (var p in SettingsHub.AllPages()) book.AddPage(p);
            SettingsHub.WristBook = book;
            f.SetAvailable();
            // a new scene: rows locked in one place and not another are shown again, and wrist menus already up get the tab
            Lifecycle.SceneLoaded += _ =>
            {
                SettingsHub.RefreshNow(null);
                Host.Post(() => WristMenus.LatePass(false));
                WristMenus.RequestRefresh();
            };
            Host.Post(() => WristMenus.LatePass(true));
            WristButtonHub.UpdateAll();
        }
    }
}
