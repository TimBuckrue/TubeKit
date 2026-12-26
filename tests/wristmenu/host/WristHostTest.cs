// The client of RETUBED's wrist page, offline: compiled by test_wristmenu.py with src\WristMenu\Backend\WristHostClient.cs
// and src\Settings\Backend\SettingsBook.cs on plain .NET, against the stand-in handshake (PortTest.Game.dll, beside it).
// Exit 0 when every check passed.
using System;
using System.Collections.Generic;
using System.Linq;
using TubeKit.Backend;
using H = Retubed.WristHandshake;

namespace Retubed.Broken
{
    // a handshake without Refresh: the client must refuse it
    public static class WristHandshake
    {
        public const int Version = 1;
        public static void Claim(string client, string version) { }
        public static void OnMenu(Action<object> built) { }
        public static object AddPage(object menu, string key, string title) => null;
        public static object AddRow(object page, string kind, string label, Func<string[]> options, Func<int> get, Action<int> set, Action press) => null;
        public static void SetShown(object item, Func<bool> shown) { }
        public static void SetEnabled(object row, Func<bool> enabled, string reason) { }
        public static object AddButton(object menu, string id, string title, Action press) => null;
        public static void Remove(object item) { }
    }
}

namespace Retubed.V1
{
    // the version 1 surface over the same stand-in: the client must work without the version 2 members
    public static class WristHandshake
    {
        public const int Version = 1;
        public static void Claim(string client, string version) => Retubed.WristHandshake.Claim(client, version);
        public static void OnMenu(Action<object> built) => Retubed.WristHandshake.OnMenu(built);
        public static object AddPage(object menu, string key, string title) => Retubed.WristHandshake.AddPage(menu, key, title);
        public static object AddRow(object page, string kind, string label, Func<string[]> options, Func<int> get, Action<int> set, Action press) =>
            Retubed.WristHandshake.AddRow(page, kind, label, options, get, set, press);
        public static void SetShown(object item, Func<bool> shown) => Retubed.WristHandshake.SetShown(item, shown);
        public static void SetEnabled(object row, Func<bool> enabled, string reason) => Retubed.WristHandshake.SetEnabled(row, enabled, reason);
        public static object AddButton(object menu, string id, string title, Action press) => Retubed.WristHandshake.AddButton(menu, id, title, press);
        public static void Remove(object item) => Retubed.WristHandshake.Remove(item);
        public static void Refresh() => Retubed.WristHandshake.Refresh();
        // a version 2 member on a version 1 handshake: not used
        public static bool ShowPage(object menu, object page) => throw new InvalidOperationException("not on version 1");
    }
}

namespace Retubed.OddOrder
{
    // version 2 whose SetOrder takes another type: the client binds the rest and leaves the order out
    public static class WristHandshake
    {
        public const int Version = 2;
        public static void Claim(string client, string version) { }
        public static void OnMenu(Action<object> built) { }
        public static object AddPage(object menu, string key, string title) => null;
        public static object AddRow(object page, string kind, string label, Func<string[]> options, Func<int> get, Action<int> set, Action press) => null;
        public static void SetShown(object item, Func<bool> shown) { }
        public static void SetEnabled(object row, Func<bool> enabled, string reason) { }
        public static object AddButton(object menu, string id, string title, Action press) => null;
        public static void Remove(object item) { }
        public static void Refresh() { }
        public static bool ShowPage(object menu, object page) => false;
        public static void SetOrder(object button, long order) { }
        public static void SetEnabledReason(object row, Func<bool> enabled, Func<string> reason) { }
    }
}

namespace Retubed.Old
{
    public static class WristHandshake
    {
        public const int Version = 0;
    }
}

namespace Retubed.Changed
{
    // AddPage with another result type: refused, not called
    public static class WristHandshake
    {
        public const int Version = 2;
        public static void Claim(string client, string version) { }
        public static void OnMenu(Action<object> built) { }
        public static string AddPage(object menu, string key, string title) => null;
        public static object AddRow(object page, string kind, string label, Func<string[]> options, Func<int> get, Action<int> set, Action press) => null;
        public static void SetShown(object item, Func<bool> shown) { }
        public static void SetEnabled(object row, Func<bool> enabled, string reason) { }
        public static object AddButton(object menu, string id, string title, Action press) => null;
        public static void Remove(object item) { }
        public static void Refresh() { }
    }
}

static class WristHostTest
{
    static int passed, failed;

    static void Check(string what, bool ok, string detail = "")
    {
        if (ok) passed++;
        else
        {
            failed++;
            Console.WriteLine("FAIL " + what + (detail.Length > 0 ? ": " + detail : ""));
        }
    }

    static void Eq<T>(string what, T want, T got) => Check(what, EqualityComparer<T>.Default.Equals(want, got), $"want {want}, got {got}");

    // ---- TubeKit's side, faked: a page with rows of each kind

    sealed class FakePage
    {
        public string Key, Title;
        public bool Off;
        public readonly List<FakeRow> Rows = new List<FakeRow>();
    }

    sealed class FakeRow
    {
        public string Kind, Label;
        public string[] Options;
        public int Index;
        public int Presses, Sets;
        public bool Enabled = true, Locked;
        public Func<bool> Shown;
        public bool Fail;
    }

    sealed class RowSource : IWristHostRows<FakePage, FakeRow>
    {
        public readonly List<Action> Posted = new List<Action>();
        public readonly List<string> Failures = new List<string>();
        public string Key(FakePage p) => p.Key;
        public string Title(FakePage p) => p.Title;
        public bool Wanted(FakePage p) => !p.Off;
        public IList<FakeRow> Rows(FakePage p) => p.Rows.ToArray();
        public string Kind(FakeRow r) => r.Fail ? "nonsense" : r.Kind;
        public string Label(FakeRow r) => r.Label;
        public Func<string[]> Options(FakeRow r) => r.Options == null ? null : (Func<string[]>)(() => r.Options);
        public Func<int> Get(FakeRow r) => () => r.Index;
        public Action<int> Set(FakeRow r) => i => { if (!r.Enabled || r.Locked) return; r.Index = i; r.Sets++; };
        public Action Press(FakeRow r) => () => r.Presses++;
        public Func<bool> Shown(FakeRow r) => r.Shown;
        public Func<bool> Enabled(FakeRow r) => () => r.Enabled && !r.Locked;
        public string Reason(FakeRow r) => r.Locked ? "Not during a run" : null;
        public void Failed(FakePage p, FakeRow r, Exception e) => Failures.Add(p.Key + "/" + (r?.Label ?? "") + ": " + e.GetType().Name);
        public void Post(Action a) => Posted.Add(a);

        public void RunPosted()
        {
            var now = Posted.ToArray();
            Posted.Clear();
            foreach (var a in now) a();
        }
    }

    sealed class FakeButton
    {
        public string Id, Title;
        public int Order;
        public bool Wanted = true;
        public int Presses;
        public object PressedOn;
    }

    sealed class Buttons : IWristHostButtons<FakeButton>
    {
        public readonly List<FakeButton> All = new List<FakeButton>();
        public readonly List<string> Failures = new List<string>();
        public IList<FakeButton> Ordered() => All.OrderBy(b => b.Order).ToList();
        public string Id(FakeButton b) => "mod." + b.Id;
        public string Title(FakeButton b) => b.Title;
        public Action Press(FakeButton b, object menu) => () => { b.Presses++; b.PressedOn = menu; };
        public Func<bool> Shown(FakeButton b) => () => b.Wanted;
        public void Failed(FakeButton b, Exception e) => Failures.Add(b.Id);
    }

    static int Main()
    {
        Binding();
        Pages(typeof(Retubed.V1.WristHandshake), "version 1: ");
        H.Reset();
        Pages(typeof(H), "version 2: ");
        H.Reset();
        ButtonsOnMenus(typeof(Retubed.V1.WristHandshake), "version 1: ");
        H.Reset();
        ButtonsOnMenus(typeof(H), "version 2: ");
        Console.WriteLine($"wrist host client: {passed} passed, {failed} failed");
        return failed == 0 ? 0 : 1;
    }

    static void Binding()
    {
        var t = WristHandshake.Find(AppDomain.CurrentDomain.GetAssemblies().Concat(new[] { typeof(H).Assembly }));
        Check("the host is found in PortTest.Game", t == typeof(H), t?.AssemblyQualifiedName ?? "none");
        Eq("and only there: an assembly of another name is not searched", null,
           WristHandshake.Find(new[] { typeof(WristHostTest).Assembly }));
        var h = WristHandshake.Bind(t, out string why);
        Check("it binds", h != null && why == null, why ?? "");
        Eq("its version", 2, h?.Version ?? -1);
        Check("version 2's members are bound", h.CanShowPage && h.CanOrder && h.CanAskReason);
        var v1 = WristHandshake.Bind(typeof(Retubed.V1.WristHandshake), out why);
        Check("a version 1 handshake binds, without version 2's members, a ShowPage it has aside", v1 != null && !v1.CanShowPage && !v1.CanOrder && !v1.CanAskReason, why ?? "");
        var odd = WristHandshake.Bind(typeof(Retubed.OddOrder.WristHandshake), out why);
        Check("an optional member of another signature is left out, the rest bound", odd != null && odd.CanShowPage && !odd.CanOrder && odd.CanAskReason, why ?? "");
        WristHandshake.Bind(null, out why);
        Check("no host: the reason says RETUBED has no wrist page", why != null && why.Contains("no wrist page"), why ?? "");
        Check("a handshake without Refresh is refused, naming it",
              WristHandshake.Bind(typeof(Retubed.Broken.WristHandshake), out why) == null && why.Contains("Refresh"), why ?? "");
        Check("an old version is refused", WristHandshake.Bind(typeof(Retubed.Old.WristHandshake), out why) == null && why.Contains("version 0"), why ?? "");
        Check("a member with another result type is refused", WristHandshake.Bind(typeof(Retubed.Changed.WristHandshake), out why) == null && why.Contains("AddPage"), why ?? "");
        h.Claim("1.4.0");
        Check("Claim names TubeKit and its version", H.Claims.Contains("TubeKit 1.4.0"), string.Join(", ", H.Claims));
        Check("a menu object without Alive counts as alive, null does not", WristHandshake.Alive(new object()) && !WristHandshake.Alive(null));
        var m = new H.Menu { Alive = false };
        Check("a menu's own Alive is read", !WristHandshake.Alive(m));
    }

    static FakePage Page(string key, string title)
    {
        var p = new FakePage { Key = key, Title = title };
        p.Rows.Add(new FakeRow { Kind = "toggle", Label = "Flag", Options = new[] { "Off", "On" } });
        p.Rows.Add(new FakeRow { Kind = "choice", Label = "Quality", Options = new[] { "Low", "Medium", "High" }, Index = 1 });
        p.Rows.Add(new FakeRow { Kind = "steps", Label = "Volume", Options = new[] { "0 %", "50 %", "100 %" }, Index = 2 });
        p.Rows.Add(new FakeRow { Kind = "button", Label = "Press Me" });
        p.Rows.Add(new FakeRow { Kind = "label", Label = "A note." });
        return p;
    }

    static string Reason(H.Row r) => r.ReasonAsked != null ? r.ReasonAsked() : r.Reason;

    static void Pages(Type surface, string v)
    {
        void Check(string what, bool ok, string detail = "") => WristHostTest.Check(v + what, ok, detail);
        void Eq<T>(string what, T want, T got) => WristHostTest.Eq(v + what, want, got);
        var h = WristHandshake.Bind(surface, out _);
        var src = new RowSource();
        var ops = new WristHostMenus<FakePage, FakeRow>(h, src);
        var book = new SettingsBook<object, FakePage, FakeRow>(ops, (a, b) => 0);
        var main = Page("main", "My Mod");
        var empty = new FakePage { Key = "empty", Title = "Empty" };
        book.AddPage(main);
        book.AddPage(empty);
        var m1 = new H.Menu();
        H.Menus.Add(m1);
        h.OnMenu(menu => book.MenuOpened(menu));
        Eq("a menu the host has already gets the pages at once", 2, m1.Pages.Count);
        var hp = m1.Pages.FirstOrDefault(p => p.Key == "main");
        Check("one host page per page, with its key and title", hp != null && hp.Title == "My Mod" && hp.Rows.Count == 5, hp == null ? "none" : $"{hp.Title}, {hp.Rows.Count} rows");
        var he = m1.Pages.FirstOrDefault(p => p.Key == "empty");
        Check("a page without rows is hidden, a page with rows shown", he != null && he.Shown != null && !he.Shown() && hp.Shown != null && hp.Shown());
        Check("each row kind as the handshake names it", hp.Rows.Select(r => r.Kind).SequenceEqual(new[] { "toggle", "choice", "steps", "button", "label" }),
              string.Join(",", hp.Rows.Select(r => r.Kind)));
        Check("options come from TubeKit", hp.Rows[0].Options().SequenceEqual(new[] { "Off", "On" }) && hp.Rows[2].Options().Length == 3);
        Check("a button and a label have no options", hp.Rows[3].Options == null && hp.Rows[4].Options == null);
        Eq("get reads TubeKit's value", 1, hp.Rows[1].Get());
        hp.Rows[1].Set(2);
        Check("set writes TubeKit's value", main.Rows[1].Index == 2 && main.Rows[1].Sets == 1);
        main.Rows[1].Index = 0;
        Eq("a value changed elsewhere shows at the host's next look", 0, hp.Rows[1].Get());
        hp.Rows[3].Press();
        Eq("a button row's press reaches TubeKit", 1, main.Rows[3].Presses);
        Check("every row but the label has its enabled state", hp.Rows.Take(4).All(r => r.Enabled != null && Reason(r) == null) && hp.Rows[4].Enabled == null);
        Check(h.CanAskReason ? "the reason is asked when drawn" : "the reason is a fixed text", hp.Rows.Take(4).All(r => (r.ReasonAsked != null) == h.CanAskReason));
        Check("a row without ShownWhen has none", hp.Rows.All(r => r.Shown == null));

        // a row added late, one that hides, one locked in this place
        bool show = false;
        var hides = new FakeRow { Kind = "label", Label = "Restart the game to apply", Shown = () => show };
        main.Rows.Add(hides);
        book.AddRow(main, hides);
        var hr = hp.Rows.LastOrDefault();
        Check("a row added late appears on the host's page", hr != null && hr.Label == hides.Label && hp.Rows.Count == 6);
        Check("its ShownWhen goes to the host", hr.Shown != null && !hr.Shown());
        show = true;
        Check("and is read live", hr.Shown());
        var lockRow = new FakeRow { Kind = "toggle", Label = "Free Ammo", Options = new[] { "Off", "On" }, Locked = true };
        main.Rows.Add(lockRow);
        book.AddRow(main, lockRow);
        var hl = hp.Rows.Last();
        Check("a locked row is dimmed with the reason", hl.Enabled != null && !hl.Enabled() && Reason(hl) == "Not during a run");
        hl.Set(1);
        Check("and takes no change", lockRow.Index == 0 && lockRow.Sets == 0);
        lockRow.Locked = false;
        lockRow.Enabled = false;
        book.Refresh(null);
        Check("in a place where it is not locked but dimmed: no reason", Reason(hl) == null && !hl.Enabled(), Reason(hl) ?? "null");
        lockRow.Enabled = true;
        int calls = hl.EnabledCalls;
        book.Refresh(null);
        Check("an unchanged reason is not set again", hl.EnabledCalls == calls && hl.Enabled());
        if (h.CanAskReason) Check("with the reason asked when drawn, a refresh sets nothing", hl.EnabledCalls == 1, hl.EnabledCalls.ToString());

        // refreshes: one at the next frame
        src.RunPosted();
        int before = H.Refreshes;
        book.Refresh(null);
        book.Refresh(null);
        Eq("many refreshes in a frame post once", 1, src.Posted.Count);
        src.RunPosted();
        Eq("and refresh the host once", before + 1, H.Refreshes);
        book.Refresh(null);
        Eq("the next frame's refresh posts again", 1, src.Posted.Count);
        src.RunPosted();

        // a page added late, a menu built later, a mod turned off, a menu gone
        var late = Page("late", "Late Page");
        book.AddPage(late);
        Check("a page added late appears on every live menu", m1.Pages.Any(p => p.Key == "late" && p.Rows.Count == 5));
        var m2 = H.Build();
        Check("a menu built later gets every page with its rows", m2.Pages.Count == 3 && m2.Pages.First(p => p.Key == "main").Rows.Count == 7,
              string.Join(", ", m2.Pages.Select(p => p.Key + ":" + p.Rows.Count)));
        Eq("each menu shows the page", 2, book.ShownIn(main));
        var onM2 = ops.PageOn(m2, main);
        Check("the host's page of a page on a menu can be found", onM2 is H.Page pp && pp.Key == "main" && pp.Menu == m2);
        bool opened = h.ShowPage(m2, onM2);
        if (h.CanShowPage) Check("ShowPage opens it on that menu", opened && m2.Current == onM2);
        else Check("without ShowPage nothing opens", !opened && m2.Current == null);
        Check("a page of another menu does not open", !h.ShowPage(m1, onM2));
        late.Off = true;
        book.HidePage(late);
        Check("a page taken out is removed from every menu", m1.Pages.First(p => p.Key == "late").Removed && m2.Pages.First(p => p.Key == "late").Removed);
        m1.Alive = false;
        var lone = Page("lone", "Lone");
        book.AddPage(lone);
        Check("a menu that is gone gets nothing more", !m1.Pages.Any(p => p.Key == "lone") && m2.Pages.Any(p => p.Key == "lone"));
        Eq("and counts no more", 1, book.ShownIn(main));
        var bad = new FakePage { Key = "bad", Title = "Bad" };
        bad.Rows.Add(new FakeRow { Kind = "toggle", Label = "Good", Options = new[] { "Off", "On" } });
        bad.Rows.Add(new FakeRow { Kind = "toggle", Label = "Broken", Fail = true });
        book.AddPage(bad);
        Check("a row the host refuses is reported once, its page keeps the others",
              src.Failures.Count(f => f.StartsWith("bad/Broken")) == 1 && m2.Pages.First(p => p.Key == "bad").Rows.Count == 1, string.Join("; ", src.Failures));
    }

    static void ButtonsOnMenus(Type surface, string v)
    {
        void Check(string what, bool ok, string detail = "") => WristHostTest.Check(v + what, ok, detail);
        void Eq<T>(string what, T want, T got) => WristHostTest.Eq(v + what, want, got);
        var h = WristHandshake.Bind(surface, out _);
        var src = new Buttons();
        var hub = new WristHostButtons<FakeButton>(h, src);
        var run = new FakeButton { Id = "Run", Title = "TK Run", Order = 0 };
        var page = new FakeButton { Id = "Page", Title = "TK Page", Order = 2 };
        src.All.Add(page);
        src.All.Add(run);
        var m = H.Build();
        hub.MenuOpened(m);
        Check("buttons go on a menu in TubeKit's order", m.Buttons.Select(b => b.Title).SequenceEqual(new[] { "TK Run", "TK Page" }),
              string.Join(", ", m.Buttons.Select(b => b.Title)));
        Check("with ids no other mod has", m.Buttons.All(b => b.Id.StartsWith("mod.")));
        m.Buttons[0].Press();
        Eq("a press reaches the button", 1, run.Presses);
        Check("and knows the menu it came from", run.PressedOn == m);
        if (h.CanOrder) Check("each button's place in TubeKit's order is sent", m.Buttons.First(b => b.Title == "TK Run").Order == 0 && m.Buttons.First(b => b.Title == "TK Page").Order == 1);
        else Check("no order is sent without SetOrder", m.Buttons.All(b => b.Order == 0));
        Check("each shows while TubeKit wants it here", m.Buttons.All(b => b.Shown != null && b.Shown()));
        run.Wanted = false;
        Check("and hides when it does not", !m.Buttons[0].Shown());
        Eq("so it is shown on no menu", 0, hub.ShownIn(run));
        Eq("the other on one", 1, hub.ShownIn(page));
        var throws = new FakeButton { Id = "Throw", Title = "TK Throw", Order = 1 };
        src.All.Add(throws);
        hub.Update();
        Check("a late button is added after the others", m.Buttons.Last().Title == "TK Throw" && m.Buttons.Count == 3);
        if (h.CanOrder)
            Check("with SetOrder it takes its place in TubeKit's order, and the one after it moves",
                  m.Buttons.First(b => b.Title == "TK Throw").Order == 1 && m.Buttons.First(b => b.Title == "TK Page").Order == 2 && m.Buttons.First(b => b.Title == "TK Run").Order == 0,
                  string.Join(", ", m.Buttons.Select(b => b.Title + " " + b.Order)));
        hub.Update();
        Eq("and only once", 3, m.Buttons.Count);
        H.FailButtonId = "mod.Broken";
        var broken = new FakeButton { Id = "Broken", Title = "TK Broken" };
        src.All.Add(broken);
        hub.Update();
        hub.Update();
        Check("a button the host refuses is reported once and not tried again", src.Failures.Count == 1 && src.Failures[0] == "Broken");
        H.FailButtonId = null;
        var m2 = H.Build();
        hub.MenuOpened(m2);
        Check("a later menu gets the buttons in TubeKit's order", m2.Buttons.Select(b => b.Title).SequenceEqual(new[] { "TK Run", "TK Throw", "TK Page" }),
              string.Join(", ", m2.Buttons.Select(b => b.Title)));
        m.Alive = false;
        Eq("a menu that is gone counts no more", 1, hub.ShownIn(page));
        Check("the host's button on a menu can be read", hub.On(m2, page) is H.Button hb && hb.Title == "TK Page");
    }
}
