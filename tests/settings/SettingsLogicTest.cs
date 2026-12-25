// The Settings module's offline test: compiled with src\Settings\Backend\SettingsLogic.cs and SettingsBook.cs on plain
// .NET (no Unity, BepInEx, or game) by test_settings.py, and run. Exit 0 when every check passed.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TubeKit.Backend;

static class SettingsLogicTest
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

    static int Main()
    {
        Keys();
        Choices();
        Sliders();
        Tabs();
        Config();
        Book();
        Console.WriteLine($"settings logic: {passed} passed, {failed} failed");
        return failed == 0 ? 0 : 1;
    }

    static void Keys()
    {
        Eq("made key", "mod_yourname_mymod_no_eye_relief", SettingsRules.MakeKey("yourname.mymod", "No Eye Relief"));
        Eq("made key keeps digits, drops case and symbols", "mod_a_b_rail_kit_45_", SettingsRules.MakeKey("A.B", "Rail-Kit 45!"));
        Eq("clean key", "railkit45", SettingsRules.Clean("railkit45"));
        Eq("clean key: other characters as underscores", "my_page_2", SettingsRules.Clean("my page-2"));
        Eq("clean key: empty is none", null, SettingsRules.Clean(""));
        Check("recomp keys are reserved", SettingsRules.IsReserved("recomp") && SettingsRules.IsReserved("recomp_graphics") && SettingsRules.IsReserved("Recomp_x"));
        Check("other keys are not", !SettingsRules.IsReserved("mod_x") && !SettingsRules.IsReserved("railkit45") && !SettingsRules.IsReserved(null));
        var taken = new HashSet<string> { "k", "k_2" };
        Eq("unique key: free", "q", SettingsRules.Unique("q", taken.Contains));
        Eq("unique key: numbered", "k_3", SettingsRules.Unique("k", taken.Contains));
        Check("pages sort by order", SettingsRules.ComparePages(-1, 9, 0, 1) < 0 && SettingsRules.ComparePages(1, 1, 0, 9) > 0);
        Check("then by the order they were added", SettingsRules.ComparePages(0, 1, 0, 2) < 0 && SettingsRules.ComparePages(0, 2, 0, 2) == 0);
    }

    static void Choices()
    {
        // style: 0 Auto, 1 Labels, 2 Steps, 3 Toggle
        Eq("auto, 2 options: labels", RowLook.Labels, SettingsRules.ChoiceLook(0, 2));
        Eq("auto, 4 options: labels", RowLook.Labels, SettingsRules.ChoiceLook(0, 4));
        Eq("auto, 5 options: steps", RowLook.Steps, SettingsRules.ChoiceLook(0, 5));
        Eq("labels kept for 7", RowLook.Labels, SettingsRules.ChoiceLook(1, 7));
        Eq("steps kept for 2", RowLook.Steps, SettingsRules.ChoiceLook(2, 2));
        Eq("toggle for 2", RowLook.Toggle, SettingsRules.ChoiceLook(3, 2));
        Eq("toggle for 3 falls back to auto", RowLook.Labels, SettingsRules.ChoiceLook(3, 3));
        Eq("toggle for 6 falls back to auto", RowLook.Steps, SettingsRules.ChoiceLook(3, 6));
        Eq("enum label", "Turbo Potato", SettingsRules.EnumLabel("Turbo_Potato"));
        Eq("a value in the list", 2, SettingsRules.IndexOrFirst(2, 3));
        Eq("a value not in the list shows as the first", 0, SettingsRules.IndexOrFirst(-1, 3));
        Eq("an index past the end shows as the first", 0, SettingsRules.IndexOrFirst(5, 3));
    }

    static void Sliders()
    {
        var f = SliderScale.For(null, null, 0, null, null, false);
        Check("float default: 0 to 1 in 100 steps", f.Min == 0 && f.Max == 1 && f.Steps == 100 && Math.Abs(f.Step - 0.01) < 1e-12, $"{f.Min} {f.Max} {f.Steps} {f.Step}");
        Eq("float default: 2 decimals", "0.37", f.Text(f.ValueAt(37)));
        var i = SliderScale.For(null, null, 0, null, null, true);
        Check("int default: 0 to 100 in steps of 1", i.Min == 0 && i.Max == 100 && i.Steps == 100 && i.Step == 1 && i.Decimals == 0);
        Eq("int text", "42", i.Text(i.ValueAt(42)));
        var r = SliderScale.For(null, null, 0, 500, 10000, false);
        Check("range from the entry's AcceptableValueRange", r.Min == 500 && r.Max == 10000 && r.Steps == 100);
        var o = SliderScale.For(0, 2, 0.05, 0.25, 4, false);
        Check("the row's own range wins", o.Min == 0 && o.Max == 2 && o.Steps == 40 && o.Decimals == 2, $"{o.Min} {o.Max} {o.Steps} {o.Decimals}");
        Eq("a whole number of steps above Min", 0.35, o.ValueAt(7));
        Eq("index of a value between steps", 7, o.IndexOf(0.36));
        Eq("index below the range", 0, o.IndexOf(-3));
        Eq("index above the range", 40, o.IndexOf(9));
        Eq("index of NaN", 0, o.IndexOf(double.NaN));
        var odd = SliderScale.For(0, 1, 0.3, null, null, false);
        Check("a range that is not a whole number of steps ends below Max", odd.Steps == 3 && Math.Abs(odd.ValueAt(3) - 0.9) < 1e-12, $"{odd.Steps} {odd.ValueAt(3)}");
        Eq("no floating noise", 0.3, odd.ValueAt(1));
        Eq("text with the step's decimals", "0.9", odd.Text(odd.ValueAt(3)));
        var rev = SliderScale.For(5, 1, 1, null, null, false);
        Check("min and max the wrong way round are swapped", rev.Min == 1 && rev.Max == 5 && rev.Steps == 4);
        var offset = SliderScale.For(0.05, 1, 0.1, null, null, false);
        Eq("decimals follow Min too", "0.15", offset.Text(offset.ValueAt(1)));
        var istep = SliderScale.For(0, 10, 2.6, null, null, true);
        Check("an int step is whole", istep.Step == 3 && istep.Steps == 3 && istep.ValueAt(3) == 9, $"{istep.Step} {istep.Steps}");
        var ifrac = SliderScale.For(0.5, 9.5, 0, null, null, true);
        Check("an int range is whole", ifrac.Min == 1 && ifrac.Max == 9 && ifrac.Steps == 8, $"{ifrac.Min} {ifrac.Max}");
        var flat = SliderScale.For(3, 3, 0, null, null, false);
        Check("an empty range has one value", flat.Steps == 0 && flat.ValueAt(0) == 3 && flat.IndexOf(7) == 0);
        var huge = SliderScale.For(0, 1e9, 1, null, null, false);
        Check("steps are capped", huge.Steps == SettingsRules.MaxSteps, huge.Steps.ToString());
        var neg = SliderScale.For(null, null, -1, -1, 1, false);
        Check("a step of 0 or less means the default", Math.Abs(neg.Step - 0.02) < 1e-12 && neg.Steps == 100);
        Check("same step", o.Same(0.35, 0.35000001) && !o.Same(0.35, 0.40));
        Eq("decimals of 0.25", 2, SliderScale.DecimalsOf(0.25));
        Eq("decimals of 1", 0, SliderScale.DecimalsOf(1));
        Eq("decimals of 0.1", 1, SliderScale.DecimalsOf(0.1));
        Eq("decimals are at most 6", 6, SliderScale.DecimalsOf(1e-9));
    }

    static TabPlan.Child G(string key) => new TabPlan.Child { Key = key };
    static TabPlan.Child M(string key, int order, long seq) => new TabPlan.Child { Key = key, IsMod = true, Order = order, Seq = seq };

    static string Apply(IList<TabPlan.Child> c, int[] plan) => string.Join(",", (plan ?? Enumerable.Range(0, c.Count).ToArray()).Select(x => c[x].Key ?? "-"));

    static void Tabs()
    {
        var c = new List<TabPlan.Child> { G("general"), G("graphics"), G("recomp"), G("recomp_spectator"), M("x", 0, 2), G("recomp_graphics"), M("y", -1, 3) };
        Eq("mod tabs after the last RETUBED tab, by order", "general,graphics,recomp,recomp_spectator,recomp_graphics,y,x", Apply(c, TabPlan.Plan(c)));
        var done = new List<TabPlan.Child> { G("general"), G("recomp"), M("a", 0, 1), M("b", 0, 2) };
        Check("a right order is left alone", TabPlan.Plan(done) == null);
        var psvr2 = new List<TabPlan.Child> { G("general"), G("recomp"), M("a", 0, 1), M("b", 0, 2), G("recomp_psvr2") };
        Eq("a RETUBED tab added later goes before the mods", "general,recomp,recomp_psvr2,a,b", Apply(psvr2, TabPlan.Plan(psvr2)));
        var seq = new List<TabPlan.Child> { G("recomp"), M("late", 0, 9), M("early", 0, 1) };
        Eq("same order: the one added first comes first", "recomp,early,late", Apply(seq, TabPlan.Plan(seq)));
        var none = new List<TabPlan.Child> { M("a", 0, 1), G("general"), G(null) };
        Eq("without RETUBED tabs: after everything", "general,-,a", Apply(none, TabPlan.Plan(none)));
        var other = new List<TabPlan.Child> { G("general"), G(null), G("recomp"), G("game_late"), M("a", 0, 1) };
        Eq("other children keep their place", "general,-,recomp,a,game_late", Apply(other, TabPlan.Plan(other)));
    }

    static void Config()
    {
        var lines = new[]
        {
            "## Settings file was created by plugin X", "", "[General]", "", "## Scopes are never pulled to the eye.",
            "# Setting type: Boolean", "# Default value: true", "Enabled = false", "", "[the original mod Settings]",
            "ShadowQuality = Potato", "Key With Spaces =  a value  ", "# Commented = 1", "[Other]", "Enabled = true",
        };
        Eq("raw value", "false", ConfigUpkeep.RawValue(lines, "General", "Enabled"));
        Eq("a value no longer offered, as written", "Potato", ConfigUpkeep.RawValue(lines, "the original mod Settings", "ShadowQuality"));
        Eq("spaces around keys and values", "a value", ConfigUpkeep.RawValue(lines, "the original mod Settings", "Key With Spaces"));
        Eq("the right section", "true", ConfigUpkeep.RawValue(lines, "Other", "Enabled"));
        Eq("a commented key is not there", null, ConfigUpkeep.RawValue(lines, "the original mod Settings", "Commented"));
        Eq("a missing key", null, ConfigUpkeep.RawValue(lines, "General", "Nope"));
        Eq("a missing section", null, ConfigUpkeep.RawValue(lines, "Nope", "Enabled"));
        Eq("no file", null, ConfigUpkeep.RawValue(null, "General", "Enabled"));

        string dir = Path.Combine(Path.GetTempPath(), "tubekit_settings_test_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            string now = Path.Combine(dir, "yourname.new.cfg");
            string old = ConfigUpkeep.OldPath(now, "yourname.old");
            Eq("the old file is next to the new one", Path.Combine(dir, "yourname.old.cfg"), old);
            Eq("a GUID that cannot be a file name", null, ConfigUpkeep.OldPath(now, "..\\evil"));
            Check("nothing to adopt", !ConfigUpkeep.Adopt(now, old));
            File.WriteAllText(old, "[General]\nEnabled = false\n");
            Check("adopted", ConfigUpkeep.Adopt(now, old) && File.Exists(now) && !File.Exists(old) && File.ReadAllText(now).Contains("Enabled = false"));
            File.WriteAllText(old, "[General]\nEnabled = true\n");
            Check("the mod's own file wins", !ConfigUpkeep.Adopt(now, old) && File.ReadAllText(now).Contains("Enabled = false") && File.Exists(old));
            Check("the same file", !ConfigUpkeep.Adopt(now, now));
        }
        finally { try { Directory.Delete(dir, true); } catch (Exception) { } }

        var orphans = new Dictionary<(string, string), string>
        {
            { ("Old", "A"), "1" }, { ("Old", "B"), "2" }, { ("Old", "C"), "3" }, { ("New", "B"), "20" }, { ("Keep", "A"), "x" },
        };
        var bound = new HashSet<(string, string)> { ("New", "C") };
        var moved = ConfigUpkeep.MoveSection(orphans, "Old", "New", d => d.Item1, d => d.Item2, (s, k) => (s, k), bound.Contains);
        Check("one value moved", moved.Count == 1 && moved[0] == "A = 1", string.Join("; ", moved));
        Check("moved under the new section", orphans.TryGetValue(("New", "A"), out var a) && a == "1");
        Check("a value the new section has wins", orphans[("New", "B")] == "20");
        Check("a bound entry wins", !orphans.ContainsKey(("New", "C")));
        Check("the old section is gone", !orphans.Keys.Any(k => k.Item1 == "Old"));
        Check("other sections stay", orphans[("Keep", "A")] == "x");
        Check("from and to the same section", ConfigUpkeep.MoveSection(orphans, "Keep", "Keep", d => d.Item1, d => d.Item2, (s, k) => (s, k), bound.Contains).Count == 0);
        Eq("one setting", "1 setting", ConfigUpkeep.Count(1, "setting", "settings"));
        Eq("two settings", "2 settings", ConfigUpkeep.Count(2, "setting", "settings"));
    }

    // ---- the state machine, with a fake menu

    sealed class FakeMenu
    {
        public string Name;
        public bool Alive = true;
        public readonly List<string> Tabs = new List<string>();
        public readonly List<string> Rows = new List<string>();
        public readonly List<string> Hidden = new List<string>();
        public int SettledEarly, SettledLate;
    }

    sealed class FakePage
    {
        public string Key;
        public int Order;
        public long Seq;
        public bool Wanted = true;
        public bool FailTab;
        public readonly List<FakeRow> Rows = new List<FakeRow>();
    }

    sealed class FakeRow
    {
        public string Name;
        public bool Fail;
        public int Refreshed;
    }

    sealed class Ops : IMenuOps<FakeMenu, FakePage, FakeRow>
    {
        public readonly List<string> Failures = new List<string>();
        public bool Alive(FakeMenu m) => m.Alive;
        public bool Wanted(FakePage p) => p.Wanted;
        public IList<FakeRow> RowsOf(FakePage p) => p.Rows.ToArray();

        public object AddTab(FakeMenu m, FakePage p)
        {
            if (p.FailTab) throw new InvalidOperationException("no tab");
            m.Tabs.Add(p.Key);
            return "tab:" + p.Key;
        }

        public object AddRow(FakeMenu m, FakePage p, FakeRow r)
        {
            if (r.Fail) throw new InvalidOperationException("no row");
            m.Rows.Add(p.Key + "/" + r.Name);
            return "w:" + r.Name;
        }

        public void Hide(FakeMenu m, FakePage p, object tab, IList<object> widgets) => m.Hidden.Add(p.Key + ":" + tab + ":" + widgets.Count);
        public void Refresh(FakeMenu m, FakeRow r, object w) => r.Refreshed++;

        public void Settle(FakeMenu m, bool late)
        {
            if (late) m.SettledLate++;
            else m.SettledEarly++;
        }

        public void Failed(FakePage p, FakeRow r, Exception e) => Failures.Add(p.Key + (r != null ? "/" + r.Name : "") + ": " + e.Message);
    }

    static long seq;

    static FakePage Page(string key, int order, params string[] rows)
    {
        var p = new FakePage { Key = key, Order = order, Seq = ++seq };
        foreach (var r in rows) p.Rows.Add(new FakeRow { Name = r });
        return p;
    }

    static void Book()
    {
        var ops = new Ops();
        var book = new SettingsBook<FakeMenu, FakePage, FakeRow>(ops, (x, y) => SettingsRules.ComparePages(x.Order, x.Seq, y.Order, y.Seq));
        var a = Page("a", 0, "a1", "a2");
        var b = Page("b", -1, "b1");
        book.AddPage(a);
        book.AddPage(b);
        Eq("registered before any menu: shown nowhere", 0, book.ShownIn(a));

        var m1 = new FakeMenu { Name = "hub" };
        book.MenuOpened(m1);
        Eq("the hook builds every page in page order", "b,a", string.Join(",", m1.Tabs));
        Eq("with their rows", "b/b1,a/a1,a/a2", string.Join(",", m1.Rows));
        Check("the hook settles once, not late", m1.SettledEarly == 1 && m1.SettledLate == 0);
        book.MenuOpened(m1);
        Eq("the same menu twice builds nothing twice", "b,a", string.Join(",", m1.Tabs));

        var c = Page("c", 5, "c1");
        book.AddPage(c);
        Eq("a page added later is built at once in the open menu", "b,a,c", string.Join(",", m1.Tabs));
        Check("and the menu settles late", m1.SettledLate == 1);
        Eq("the book keeps pages sorted", "b,a,c", string.Join(",", book.Pages.Select(p => p.Key)));

        var a3 = new FakeRow { Name = "a3" };
        a.Rows.Add(a3);
        book.AddRow(a, a3);
        Check("a row added later appears in the open menu", m1.Rows.Contains("a/a3") && m1.SettledLate == 2);
        book.AddRow(a, a3);
        Eq("a row is added once", 1, m1.Rows.Count(r => r == "a/a3"));

        var m2 = new FakeMenu { Name = "level" };
        book.MenuOpened(m2);
        Eq("a second menu gets every page", "b,a,c", string.Join(",", m2.Tabs));
        Check("with the late row", m2.Rows.Contains("a/a3"));
        Eq("shown in two menus", 2, book.ShownIn(a));

        m1.Alive = false;
        Eq("a dead menu is dropped", 1, book.ShownIn(a));
        Eq("live menus", 1, book.MenuCount);
        foreach (var r in a.Rows) r.Refreshed = 0;
        b.Rows[0].Refreshed = 0;
        book.Refresh(p => p == a);
        Check("a refresh reaches only the pages asked for, in live menus", a.Rows.All(r => r.Refreshed == 1) && b.Rows[0].Refreshed == 0,
            string.Join(",", a.Rows.Select(r => r.Refreshed)) + " / " + b.Rows[0].Refreshed);
        book.Refresh(null);
        Check("a refresh of every page", b.Rows[0].Refreshed == 1);

        var d = Page("d", 0, "d1");
        d.FailTab = true;
        book.AddPage(d);
        Check("a page that fails is reported", ops.Failures.Contains("d: no tab"), string.Join("; ", ops.Failures));
        Eq("and shown nowhere", 0, book.ShownIn(d));
        var e = Page("e", 9, "e1", "e2", "e3");
        e.Rows[1].Fail = true;
        book.AddPage(e);
        Check("a row that fails is reported", ops.Failures.Contains("e/e2: no row"));
        Check("the other rows are built", m2.Rows.Contains("e/e1") && m2.Rows.Contains("e/e3"));
        e.Rows[1].Refreshed = 0;
        book.Refresh(p => p == e);
        Check("a failed row is never refreshed", e.Rows[1].Refreshed == 0 && e.Rows[0].Refreshed == 1);

        var off = Page("off", 0, "o1");
        off.Wanted = false;
        book.AddPage(off);
        Check("a page that is not wanted is not built", !m2.Tabs.Contains("off"));
        int settled = m2.SettledLate;
        off.Wanted = true;
        book.BuildWanted();
        Check("a page wanted later is built at the next look", m2.Tabs.Contains("off") && m2.Rows.Contains("off/o1") && m2.SettledLate == settled + 1, string.Join(",", m2.Tabs));
        book.BuildWanted();
        Eq("and only once", 1, m2.Tabs.Count(t => t == "off"));

        // a wrist-only page (SettingsPageOptions.OnConfiguR false) is kept out of ConfiguR only while the wrist shows it
        Check("a page on ConfiguR is in ConfiguR", SettingsRules.InConfiguR(true, true, true) && SettingsRules.InConfiguR(true, false, false));
        Check("a wrist-only page is not, while the wrist menu is available", !SettingsRules.InConfiguR(false, true, true));
        Check("it is, while the wrist menu is unavailable", SettingsRules.InConfiguR(false, true, false));
        Check("a page that opted out of both is in ConfiguR", SettingsRules.InConfiguR(false, false, true));

        book.HidePage(a);
        Check("a page taken out is hidden where it is built", m2.Hidden.Count == 1 && m2.Hidden[0] == "a:tab:a:3", string.Join(";", m2.Hidden));
        Eq("and shown nowhere", 0, book.ShownIn(a));
        book.HidePage(a);
        Eq("hidden once", 1, m2.Hidden.Count);
        var m3 = new FakeMenu { Name = "next" };
        book.MenuOpened(m3);
        Check("and never built again", !m3.Tabs.Contains("a") && m3.Tabs.Contains("b") && m3.Tabs.Contains("c"), string.Join(",", m3.Tabs));
        book.AddRow(a, new FakeRow { Name = "late" });
        Check("rows of a hidden page are not added", !m2.Rows.Contains("a/late") && !m3.Rows.Contains("a/late"));
    }
}
