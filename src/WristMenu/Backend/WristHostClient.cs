// TubeKit as a client of RETUBED's own wrist page (the RETUBED tab a RETUBED with the host draws itself). The host is
// RETUBED's class Retubed.WristHandshake in its assembly PortTest.Game, found by reflection only, so TubeKit loads and
// works on a RETUBED without it (0.3.0): there TubeKit draws its own tab as before (WristMenus).
//
// With the host, TubeKit claims (it draws no tab of its own), and every mod's settings page, row, and wrist button goes
// to the host's menus through the handshake: plain .NET types only, the host's objects passed as object. What stays
// TubeKit's: the Settings module's book (which pages and rows are built in which menu, late ones, mods turned off,
// failures), the places, the Facility lock, ShownWhen, EnabledWhen, the buttons' ShowIn and AvailableWhen. The host
// orders the list (its sections, then the buttons, then the pages by title) and draws every row.
//
// The rules:
//   - a host is used only when every member TubeKit calls is there with its signature and its Version is 1 or more.
//     Anything less is no host, with the reason in one log line, and TubeKit draws its own tab;
//   - one host page per mod page and menu, shown only while the page has rows (as TubeKit's own list does);
//   - a row reads and writes through TubeKit's delegates, so a value changed elsewhere shows at the host's next look;
//   - the reason a dimmed row shows is set again on every refresh of the row: "Not during a run" while it is locked in
//     this place, none while it is only dimmed (EnabledWhen, Enabled false);
//   - many refreshes in one frame are one Refresh of the host at the next frame;
//   - a button shows while TubeKit says it is wanted here (ShowIn, AvailableWhen, its mod on). Buttons are added to a
//     menu in TubeKit's order. With version 2 each button's place in TubeKit's order is sent as its order (SetOrder),
//     again whenever a late button changes it, so the host keeps TubeKit's rule (Order, then when it was added).
//     Before version 2 a late button comes after the others;
//   - version 2's members are optional, each used only when it is there with its signature: ShowPage (a button that
//     opens a settings page), SetOrder, and SetEnabledReason (the reason asked each time the row is drawn, so it is not
//     set again on refresh).
// This file needs neither Unity, BepInEx, nor the game: tests\wristmenu\ compiles it with SettingsBook.cs and a stand-in
// of the handshake on plain .NET and runs it (System only, C# 9).
using System;
using System.Collections.Generic;
using System.Reflection;

namespace TubeKit.Backend
{
    /// <summary>RETUBED's wrist handshake, bound by reflection. Null from Bind when the running RETUBED has none</summary>
    internal sealed class WristHandshake
    {
        /// <summary>where the host is: RETUBED's PC layer</summary>
        internal const string TypeName = "Retubed.WristHandshake", AssemblyName = "PortTest.Game";

        /// <summary>the name TubeKit claims with: its assembly's simple name</summary>
        internal const string ClientName = "TubeKit";

        /// <summary>the oldest handshake TubeKit can use</summary>
        internal const int MinVersion = 1;

        internal int Version { get; private set; }

        Action<string, string> claim;
        Action<Action<object>> onMenu;
        Func<object, string, string, object> addPage;
        Func<object, string, string, Func<string[]>, Func<int>, Action<int>, Action, object> addRow;
        Action<object, Func<bool>> setShown;
        Action<object, Func<bool>, string> setEnabled;
        Func<object, string, string, Action, object> addButton;
        Action<object> remove;
        Action refresh;
        // version 2, optional
        Func<object, object, bool> showPage;
        Action<object, int> setOrder;
        Action<object, Func<bool>, Func<string>> setEnabledReason;

        /// <summary>the host opens a page from a button (version 2)</summary>
        internal bool CanShowPage => showPage != null;
        /// <summary>the host takes each button's order (version 2)</summary>
        internal bool CanOrder => setOrder != null;
        /// <summary>the host asks a dimmed row's reason each time it draws it (version 2)</summary>
        internal bool CanAskReason => setEnabledReason != null;

        /// <summary>the host type among these assemblies, or null</summary>
        internal static Type Find(IEnumerable<Assembly> assemblies)
        {
            if (assemblies == null) return null;
            foreach (var a in assemblies)
            {
                if (a == null) continue;
                string name;
                try { name = a.GetName().Name; } catch (Exception) { continue; }
                if (name != AssemblyName) continue;
                try { var t = a.GetType(TypeName, false); if (t != null) return t; } catch (Exception) { }
            }
            return null;
        }

        /// <summary>the handshake of this type, or null with why not (no type, an old version, a member missing)</summary>
        internal static WristHandshake Bind(Type t, out string why)
        {
            why = null;
            if (t == null) { why = "this RETUBED has no wrist page of its own"; return null; }
            const BindingFlags S = BindingFlags.Public | BindingFlags.Static;
            var h = new WristHandshake();
            var vf = t.GetField("Version", S);
            if (vf == null) { why = "RETUBED's wrist handshake has no Version"; return null; }
            try { h.Version = Convert.ToInt32(vf.IsLiteral ? vf.GetRawConstantValue() : vf.GetValue(null)); }
            catch (Exception e) { why = "RETUBED's wrist handshake has an unreadable Version (" + e.GetType().Name + ")"; return null; }
            if (h.Version < MinVersion) { why = $"RETUBED's wrist handshake is version {h.Version}, TubeKit needs {MinVersion}"; return null; }
            try
            {
                h.claim = Make<Action<string, string>>(t, "Claim");
                h.onMenu = Make<Action<Action<object>>>(t, "OnMenu");
                h.addPage = Make<Func<object, string, string, object>>(t, "AddPage");
                h.addRow = Make<Func<object, string, string, Func<string[]>, Func<int>, Action<int>, Action, object>>(t, "AddRow");
                h.setShown = Make<Action<object, Func<bool>>>(t, "SetShown");
                h.setEnabled = Make<Action<object, Func<bool>, string>>(t, "SetEnabled");
                h.addButton = Make<Func<object, string, string, Action, object>>(t, "AddButton");
                h.remove = Make<Action<object>>(t, "Remove");
                h.refresh = Make<Action>(t, "Refresh");
            }
            catch (MissingMemberException e) { why = e.Message; return null; }
            if (h.Version >= 2)
            {
                h.showPage = Optional<Func<object, object, bool>>(t, "ShowPage");
                h.setOrder = Optional<Action<object, int>>(t, "SetOrder");
                h.setEnabledReason = Optional<Action<object, Func<bool>, Func<string>>>(t, "SetEnabledReason");
            }
            return h;
        }

        static T Optional<T>(Type t, string name) where T : Delegate
        {
            try { return Make<T>(t, name); }
            catch (MissingMemberException) { return null; }
        }

        /// <summary>a delegate of the static method of this name whose parameters and result are the delegate's</summary>
        static T Make<T>(Type t, string name) where T : Delegate
        {
            var invoke = typeof(T).GetMethod("Invoke");
            var ps = invoke.GetParameters();
            var types = new Type[ps.Length];
            for (int i = 0; i < ps.Length; i++) types[i] = ps[i].ParameterType;
            // exact types only: the default binder would take a method whose parameters merely accept these
            var m = t.GetMethod(name, BindingFlags.Public | BindingFlags.Static | BindingFlags.ExactBinding, null, types, null);
            bool exact = m != null && m.ReturnType == invoke.ReturnType;
            if (exact)
            {
                var mp = m.GetParameters();
                for (int i = 0; i < mp.Length; i++) exact &= mp[i].ParameterType == types[i];
            }
            if (!exact) throw new MissingMemberException($"RETUBED's wrist handshake has no {name} as TubeKit knows it");
            try { return (T)Delegate.CreateDelegate(typeof(T), m); }
            catch (ArgumentException) { throw new MissingMemberException($"RETUBED's wrist handshake has no {name} as TubeKit knows it"); }
        }

        /// <summary>a host menu is still there: its public Alive, true when it has none</summary>
        internal static bool Alive(object menu)
        {
            if (menu == null) return false;
            var p = menu.GetType().GetProperty("Alive", BindingFlags.Public | BindingFlags.Instance);
            if (p == null || p.PropertyType != typeof(bool)) return true;
            try { return (bool)p.GetValue(menu); }
            catch (Exception) { return false; }
        }

        internal void Claim(string version) => claim(ClientName, version);
        internal void OnMenu(Action<object> built) => onMenu(built);
        internal object AddPage(object menu, string key, string title) => addPage(menu, key, title);
        internal object AddRow(object page, string kind, string label, Func<string[]> options, Func<int> get, Action<int> set, Action press) =>
            addRow(page, kind, label, options, get, set, press);
        internal void SetShown(object item, Func<bool> shown) => setShown(item, shown);
        internal void SetEnabled(object row, Func<bool> enabled, string reason) => setEnabled(row, enabled, reason);
        internal object AddButton(object menu, string id, string title, Action press) => addButton(menu, id, title, press);
        internal void Remove(object item) => remove(item);
        internal void Refresh() => refresh();
        internal bool ShowPage(object menu, object page) => showPage != null && showPage(menu, page);
        internal void SetOrder(object button, int order) => setOrder?.Invoke(button, order);
        internal void SetEnabledReason(object row, Func<bool> enabled, Func<string> reason) => setEnabledReason(row, enabled, reason);
    }

    /// <summary>the handshake's row kinds</summary>
    internal static class WristHostKind
    {
        internal const string Toggle = "toggle", Choice = "choice", Steps = "steps", Button = "button", Label = "label";
    }

    /// <summary>what the client reads of TubeKit's pages and rows (the Settings module's, or a test's)</summary>
    internal interface IWristHostRows<TPage, TRow> where TPage : class where TRow : class
    {
        string Key(TPage page);
        string Title(TPage page);
        bool Wanted(TPage page);
        IList<TRow> Rows(TPage page);
        /// <summary>one of WristHostKind</summary>
        string Kind(TRow row);
        string Label(TRow row);
        /// <summary>null for a button or a label</summary>
        Func<string[]> Options(TRow row);
        Func<int> Get(TRow row);
        Action<int> Set(TRow row);
        Action Press(TRow row);
        /// <summary>null when the row always shows</summary>
        Func<bool> Shown(TRow row);
        /// <summary>the row takes input now (not dimmed, not locked)</summary>
        Func<bool> Enabled(TRow row);
        /// <summary>the reason a dimmed row shows in place of its value now ("Not during a run"), or null</summary>
        string Reason(TRow row);
        void Failed(TPage page, TRow row, Exception e);
        /// <summary>runs the action at the next frame, on the main thread</summary>
        void Post(Action action);
    }

    /// <summary>the Settings module's second book when the host is there: its menus are the host's menu objects</summary>
    internal sealed class WristHostMenus<TPage, TRow> : IMenuOps<object, TPage, TRow> where TPage : class where TRow : class
    {
        readonly WristHandshake host;
        readonly IWristHostRows<TPage, TRow> src;
        readonly Dictionary<object, Dictionary<TPage, object>> pages = new Dictionary<object, Dictionary<TPage, object>>();
        readonly Dictionary<object, string> reasons = new Dictionary<object, string>();
        bool refreshPosted;

        internal WristHostMenus(WristHandshake host, IWristHostRows<TPage, TRow> src)
        {
            this.host = host;
            this.src = src;
        }

        /// <summary>how many host refreshes ran (for the test)</summary>
        internal int Refreshes { get; private set; }

        public bool Alive(object menu) => WristHandshake.Alive(menu);

        public bool Wanted(TPage page) => src.Wanted(page);

        public IList<TRow> RowsOf(TPage page) => src.Rows(page);

        public object AddTab(object menu, TPage page)
        {
            foreach (var dead in new List<object>(pages.Keys))
                if (!WristHandshake.Alive(dead)) pages.Remove(dead);
            var p = host.AddPage(menu, src.Key(page), src.Title(page));
            if (p == null) throw new InvalidOperationException("RETUBED's wrist page made no page");
            var who = page;
            host.SetShown(p, () => src.Rows(who).Count > 0);
            if (!pages.TryGetValue(menu, out var of)) pages[menu] = of = new Dictionary<TPage, object>();
            of[page] = p;
            return p;
        }

        public object AddRow(object menu, TPage page, TRow row)
        {
            if (!pages.TryGetValue(menu, out var of) || !of.TryGetValue(page, out var p))
                throw new InvalidOperationException("the page is not on RETUBED's wrist page");
            string kind = src.Kind(row);
            var r = host.AddRow(p, kind, src.Label(row), src.Options(row), src.Get(row), src.Set(row), src.Press(row));
            if (r == null) throw new InvalidOperationException("RETUBED's wrist page made no row");
            var shown = src.Shown(row);
            if (shown != null) host.SetShown(r, shown);
            if (kind != WristHostKind.Label)
            {
                if (host.CanAskReason)
                {
                    var who = row;
                    host.SetEnabledReason(r, src.Enabled(row), () => src.Reason(who));
                }
                else
                {
                    string reason = src.Reason(row);
                    host.SetEnabled(r, src.Enabled(row), reason);
                    reasons[r] = reason;
                }
            }
            return r;
        }

        /// <summary>the host's page of a page on a menu, or null</summary>
        internal object PageOn(object menu, TPage page) =>
            menu != null && pages.TryGetValue(menu, out var of) && of.TryGetValue(page, out var p) ? p : null;

        public void Hide(object menu, TPage page, object tab, IList<object> widgets)
        {
            if (tab != null) host.Remove(tab);
            if (pages.TryGetValue(menu, out var of)) of.Remove(page);
            if (widgets != null) foreach (var w in widgets) if (w != null) reasons.Remove(w);
        }

        public void Refresh(object menu, TRow row, object widget)
        {
            // the lock depends on the place: its reason is set again when it changed
            if (widget != null && reasons.TryGetValue(widget, out var was))
            {
                string now = src.Reason(row);
                if (!string.Equals(was, now, StringComparison.Ordinal))
                {
                    host.SetEnabled(widget, src.Enabled(row), now);
                    reasons[widget] = now;
                }
            }
            RequestRefresh();
        }

        /// <summary>one Refresh of the host at the next frame, however many asked</summary>
        internal void RequestRefresh()
        {
            if (refreshPosted) return;
            refreshPosted = true;
            src.Post(() =>
            {
                refreshPosted = false;
                Refreshes++;
                host.Refresh();
            });
        }

        public void Settle(object menu, bool late) { }

        public void Failed(TPage page, TRow row, Exception e) => src.Failed(page, row, e);
    }

    /// <summary>what the client reads of TubeKit's wrist buttons</summary>
    internal interface IWristHostButtons<TButton> where TButton : class
    {
        /// <summary>every button in TubeKit's order</summary>
        IList<TButton> Ordered();
        /// <summary>an id no other mod's button has</summary>
        string Id(TButton button);
        string Title(TButton button);
        /// <summary>what a press of the button on this host menu does</summary>
        Action Press(TButton button, object menu);
        /// <summary>the button shows here now</summary>
        Func<bool> Shown(TButton button);
        void Failed(TButton button, Exception e);
    }

    /// <summary>TubeKit's wrist buttons on the host's menus</summary>
    internal sealed class WristHostButtons<TButton> where TButton : class
    {
        readonly WristHandshake host;
        readonly IWristHostButtons<TButton> src;
        readonly List<object> menus = new List<object>();
        readonly Dictionary<object, Dictionary<TButton, object>> added = new Dictionary<object, Dictionary<TButton, object>>();
        readonly HashSet<TButton> failed = new HashSet<TButton>();
        readonly Dictionary<object, int> orders = new Dictionary<object, int>();

        internal WristHostButtons(WristHandshake host, IWristHostButtons<TButton> src)
        {
            this.host = host;
            this.src = src;
        }

        void Prune()
        {
            for (int i = menus.Count - 1; i >= 0; i--)
                if (!WristHandshake.Alive(menus[i]))
                {
                    if (added.TryGetValue(menus[i], out var gone)) foreach (var hb in gone.Values) orders.Remove(hb);
                    added.Remove(menus[i]);
                    menus.RemoveAt(i);
                }
        }

        /// <summary>a host menu was built: every button goes on it</summary>
        internal void MenuOpened(object menu)
        {
            if (menu == null) return;
            Prune();
            if (!menus.Contains(menu)) menus.Add(menu);
            Update();
        }

        /// <summary>every live menu gets the buttons it has not got yet, in TubeKit's order</summary>
        internal void Update()
        {
            Prune();
            var list = src.Ordered();
            foreach (var m in menus)
            {
                if (!added.TryGetValue(m, out var on)) added[m] = on = new Dictionary<TButton, object>();
                for (int i = 0; i < list.Count; i++)
                {
                    var b = list[i];
                    if (b == null || failed.Contains(b)) continue;
                    try
                    {
                        if (!on.TryGetValue(b, out var hb))
                        {
                            hb = host.AddButton(m, src.Id(b), src.Title(b), src.Press(b, m));
                            if (hb == null) throw new InvalidOperationException("RETUBED's wrist page made no button");
                            host.SetShown(hb, src.Shown(b));
                            on[b] = hb;
                        }
                        // its place in TubeKit's order: sent when new or changed (a late button moves the others)
                        if (host.CanOrder && (!orders.TryGetValue(hb, out int was) || was != i))
                        {
                            host.SetOrder(hb, i);
                            orders[hb] = i;
                        }
                    }
                    catch (Exception e)
                    {
                        failed.Add(b);
                        src.Failed(b, e);
                    }
                }
            }
        }

        /// <summary>how many live menus have the button and show it now</summary>
        internal int ShownIn(TButton button)
        {
            Prune();
            int n = 0;
            var shown = src.Shown(button);
            foreach (var m in menus)
                if (added.TryGetValue(m, out var on) && on.ContainsKey(button) && (shown == null || Safe(shown))) n++;
            return n;
        }

        /// <summary>the host's button on a menu, or null (the self-test reads it)</summary>
        internal object On(object menu, TButton button) =>
            menu != null && added.TryGetValue(menu, out var on) && on.TryGetValue(button, out var hb) ? hb : null;

        static bool Safe(Func<bool> f)
        {
            try { return f(); }
            catch (Exception) { return false; }
        }
    }
}
