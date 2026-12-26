// A stand-in of RETUBED's wrist handshake (Retubed.WristHandshake in PortTest.Game), with the surface the design note
// defines and nothing of the game: test_wristmenu.py compiles it as PortTest.Game.dll, so TubeKit's client finds it
// as it finds the real one. It records every call and keeps the menus, pages, rows, and buttons as plain objects.
using System;
using System.Collections.Generic;

namespace Retubed
{
    public static class WristHandshake
    {
        public const int Version = 2;

        public sealed class Menu
        {
            public bool Alive { get; set; } = true;
            public Page Current;
            public readonly List<Page> Pages = new List<Page>();
            public readonly List<Button> Buttons = new List<Button>();
        }

        public sealed class Page
        {
            public Menu Menu;
            public string Key, Title;
            public Func<bool> Shown;
            public bool Removed;
            public readonly List<Row> Rows = new List<Row>();
        }

        public sealed class Row
        {
            public Page Page;
            public string Kind, Label, Reason;
            public Func<string[]> Options;
            public Func<int> Get;
            public Action<int> Set;
            public Action Press;
            public Func<bool> Shown, Enabled;
            public Func<string> ReasonAsked;
            public int EnabledCalls;
        }

        public sealed class Button
        {
            public Menu Menu;
            public string Id, Title;
            public Action Press;
            public Func<bool> Shown;
            public bool Removed;
            public int Order;
        }

        public static readonly List<string> Claims = new List<string>();
        public static readonly List<Menu> Menus = new List<Menu>();
        static readonly List<Action<object>> built = new List<Action<object>>();
        public static int Refreshes;
        public static string FailButtonId;

        /// <summary>a new menu, as a scene's wrist menu the host builds: every OnMenu callback hears of it</summary>
        public static Menu Build()
        {
            var m = new Menu();
            Menus.Add(m);
            foreach (var b in built.ToArray()) b(m);
            return m;
        }

        public static void Claim(string client, string version) => Claims.Add(client + " " + version);

        public static void OnMenu(Action<object> b)
        {
            built.Add(b);
            foreach (var m in Menus) if (m.Alive) b(m);
        }

        public static object AddPage(object menu, string key, string title)
        {
            var m = (Menu)menu;
            foreach (var p in m.Pages) if (!p.Removed && p.Key == key) return p;
            var np = new Page { Menu = m, Key = key, Title = title };
            m.Pages.Add(np);
            return np;
        }

        public static object AddRow(object page, string kind, string label, Func<string[]> options, Func<int> get, Action<int> set, Action press)
        {
            var p = (Page)page;
            if (kind != "toggle" && kind != "choice" && kind != "steps" && kind != "button" && kind != "label")
                throw new ArgumentException("no wrist row kind " + kind);
            var r = new Row { Page = p, Kind = kind, Label = label, Options = options, Get = get, Set = set, Press = press };
            p.Rows.Add(r);
            return r;
        }

        public static void SetShown(object item, Func<bool> shown)
        {
            switch (item)
            {
                case Row r: r.Shown = shown; break;
                case Page p: p.Shown = shown; break;
                case Button b: b.Shown = shown; break;
                default: throw new ArgumentException("not a wrist row, page, or button");
            }
        }

        public static void SetEnabled(object row, Func<bool> enabled, string reason)
        {
            var r = (Row)row;
            r.Enabled = enabled;
            r.Reason = reason;
            r.EnabledCalls++;
        }

        public static object AddButton(object menu, string id, string title, Action press)
        {
            if (id == FailButtonId) throw new InvalidOperationException("no room");
            var m = (Menu)menu;
            foreach (var b in m.Buttons) if (!b.Removed && b.Id == id) return b;
            var nb = new Button { Menu = m, Id = id, Title = title, Press = press };
            m.Buttons.Add(nb);
            return nb;
        }

        public static void Remove(object item)
        {
            switch (item)
            {
                case Page p: p.Removed = true; break;
                case Button b: b.Removed = true; break;
                default: throw new ArgumentException("not a wrist page or button");
            }
        }

        public static void Refresh() => Refreshes++;

        // ---- version 2

        public static bool ShowPage(object menu, object page)
        {
            if (!(menu is Menu m) || !(page is Page p) || p.Menu != m || p.Removed || (p.Shown != null && !p.Shown())) return false;
            m.Current = p;
            return true;
        }

        public static void SetOrder(object button, int order) => ((Button)button).Order = order;

        public static void SetEnabledReason(object row, Func<bool> enabled, Func<string> reason)
        {
            var r = (Row)row;
            r.Enabled = enabled;
            r.ReasonAsked = reason;
            r.EnabledCalls++;
        }

        /// <summary>for the test: no menus and no listeners, as at a new start</summary>
        public static void Reset()
        {
            Menus.Clear();
            built.Clear();
            Claims.Clear();
            FailButtonId = null;
        }
    }
}
