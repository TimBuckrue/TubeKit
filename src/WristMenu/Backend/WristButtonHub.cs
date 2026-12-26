// The mods' own buttons on the wrist menu's RETUBED tab: the registry, where each shows, the statuses, and the presses.
// The wrist menus (WristMenus) make each button's entry, a copy of a game wrist button, when it first shows in a menu.
// Every call into mod code runs in a guard: a press that throws is one line in the mod's log, and the next press works.
using System;
using System.Collections.Generic;

namespace TubeKit.Backend
{
    internal static class WristButtonHub
    {
        static readonly object gate = new object();
        static readonly List<WristButton> all = new List<WristButton>();
        static readonly Dictionary<WristButton, string> logged = new Dictionary<WristButton, string>();
        static readonly Dictionary<WristButton, WristButtonPress> lastPress = new Dictionary<WristButton, WristButtonPress>();
        static long seq;

        /// <summary>true while the self-test presses a button: its press says FromSelfTest</summary>
        internal static bool PressFromSelfTest;

        internal static WristButton Add(ModWristMenu owner, WristButtonDefinition definition)
        {
            WristButton b;
            lock (gate)
            {
                foreach (var x in all)
                    if (x.Owner == owner && x.Definition.Id == definition.Id) return x;
                b = new WristButton(owner, definition.Copy(), ++seq);
                all.Add(b);
            }
            UpdateStatus(b);
            WristMenus.RequestRefresh();
            return b;
        }

        internal static WristButton[] Of(ModWristMenu owner)
        {
            lock (gate) return all.FindAll(x => x.Owner == owner).ToArray();
        }

        internal static WristButton[] Ordered()
        {
            WristButton[] list;
            lock (gate) list = all.ToArray();
            Array.Sort(list, (x, y) => WristMenuRules.Compare(x.Definition.Order, x.Seq, y.Definition.Order, y.Seq));
            return list;
        }

        /// <summary>a mod was turned off or asked for a refresh: statuses and menus at the next frame</summary>
        internal static void ModChanged()
        {
            Host.Post(() => Safe.Run(null, "refreshing the mods' wrist buttons", () =>
            {
                foreach (var b in Ordered()) UpdateStatus(b);
                WristMenus.RequestRefresh();
            }));
        }

        /// <summary>whether the button shows in this place now: a good definition, its places, the mod on, AvailableWhen</summary>
        internal static bool Wanted(WristButton b, int place)
        {
            var d = b.Definition;
            if (WristMenuRules.Check(d.Id, d.Name, d.Press != null, (int)d.ShowIn) != null) return false;
            if (!WristMenuRules.ShowsIn((int)d.ShowIn, place) || b.Mod.Status.State == FeatureState.Off) return false;
            return d.AvailableWhen == null || Safe.Run(b.Mod.Log, $"the AvailableWhen of the wrist button {d.Name}", d.AvailableWhen, false);
        }

        internal static int ShownIn(WristButton b)
        {
            if (!Host.IsMainThread || !TubeFeatures.WristMenu.IsAvailable) return 0;
            if (WristClient.Active) return WristClient.ShownIn(b);
            int n = 0;
            foreach (var s in WristMenus.Screens)
                if (s.Shown.Contains(b) && s.TabLeftOut == null) n++;
            return n;
        }

        internal static void UpdateStatus(WristButton b)
        {
            var d = b.Definition;
            var f = TubeFeatures.WristMenu;
            string p = f.State == FeatureState.Unavailable ? "the wrist menu is unavailable: " + f.Reason : null;
            string bad = WristMenuRules.Check(d.Id, d.Name, d.Press != null, (int)d.ShowIn);
            if (p != null || bad != null)
            {
                string why = bad ?? p;
                b.Status.SetUnavailable(why);
                bool first;
                lock (gate)
                {
                    first = !logged.TryGetValue(b, out var was) || was != why;
                    logged[b] = why;
                }
                if (first) b.Mod.Log.Warning($"The wrist button {d.Name ?? d.Id} is not shown: {why}.");
                return;
            }
            if (b.Mod.Status.State == FeatureState.Off) { b.Status.Set(FeatureState.Off, b.Mod.Status.Reason); return; }
            if (d.AvailableWhen != null && !Safe.Run(b.Mod.Log, $"the AvailableWhen of the wrist button {d.Name}", d.AvailableWhen, false))
            {
                b.Status.Set(FeatureState.Off, "its AvailableWhen returns false");
                return;
            }
            if (f.State != FeatureState.Available) { b.Status.Set(FeatureState.Waiting, "TubeKit's wrist menu module has not started yet"); return; }
            b.Status.SetAvailable();
        }

        /// <summary>a press of a button's entry on a wrist menu (on RETUBED's wrist page s is null and hostMenu its menu)</summary>
        internal static void Press(WristMenus.Screen s, WristButton b, object hostMenu = null)
        {
            if (b == null) return;
            b.Presses++;
            var press = new WristButtonPress(b, (WristButtonPlaces)Places.Now(), PressFromSelfTest);
            lock (gate) lastPress[b] = press;
            KitLog.Detail($"wrist buttons: {b.Definition.Name} pressed: it {b.Definition.Press?.Describe() ?? "does nothing"}");
            switch (b.Definition.Press)
            {
                case WristButtonAction.RunAction r:
                    if (r.Code != null && !Safe.Run(b.Mod.Log, $"the wrist button {b.Definition.Name}", () => r.Code(press)))
                        press.Outcome = "its code failed";
                    break;
                case WristButtonAction.SettingsAction st:
                    if (st.Page == null) press.Outcome = "it names no settings page";
                    else if (WristClient.Active) press.Outcome = WristClient.ShowPage(hostMenu, st.Page);
                    else if (s == null || !s.Views.TryGetValue(st.Page, out var v) || v.Hidden || v.Rows.Count == 0)
                        press.Outcome = $"the wrist menu does not show the settings page {st.Page.Title}";
                    else WristMenus.Show(s, v);
                    if (press.Outcome != null) b.Mod.Log.Warning($"The wrist button {b.Definition.Name} did nothing: {press.Outcome}.");
                    break;
                default:
                    press.Outcome = "it has no press action";
                    break;
            }
            b.RaisePressed(press);
        }

        internal static WristButtonPress LastPress(WristButton b)
        {
            lock (gate) return b != null && lastPress.TryGetValue(b, out var p) ? p : null;
        }

        /// <summary>every button's status again (the module's state changed)</summary>
        internal static void UpdateAll()
        {
            foreach (var b in Ordered()) UpdateStatus(b);
        }
    }
}
