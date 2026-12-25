// Which pages and rows are built in which ConfiguR, and what happens when a page, a row, or a ConfiguR comes late. No
// Unity, BepInEx, or game types: the widget work is behind IMenuOps, so tests\settings\ runs this state machine on
// plain .NET with a fake menu.
//
// The rules:
//   - a menu (one ConfiguR) raises its page hook once, after its own tabs and rows exist: every wanted page is built in
//     it, in page order, then the menu settles (the game then shows its home tab);
//   - a page added later is built at once in every live menu, a row added later is added at once to every menu that
//     shows its page, and the menu then shows only its current tab's rows again (late = true);
//   - a menu whose ConfiguR was destroyed is dropped on the next pass;
//   - a page that is no longer wanted (its mod turned off) is hidden where it is built, and never built again;
//   - a failure builds nothing for that page or row in that menu, is reported once, and never stops the others.
using System;
using System.Collections.Generic;

namespace TubeKit.Backend
{
    internal interface IMenuOps<TMenu, TPage, TRow> where TMenu : class where TPage : class where TRow : class
    {
        /// <summary>the menu still exists</summary>
        bool Alive(TMenu menu);

        /// <summary>the page should show (its mod is not off)</summary>
        bool Wanted(TPage page);

        /// <summary>the page's rows now, in the order they were added</summary>
        IList<TRow> RowsOf(TPage page);

        /// <summary>adds the page's tab to the menu and returns it. Throws on failure</summary>
        object AddTab(TMenu menu, TPage page);

        /// <summary>adds the row to the page in the menu and returns its widget. Throws on failure</summary>
        object AddRow(TMenu menu, TPage page, TRow row);

        /// <summary>hides a page that is built in the menu</summary>
        void Hide(TMenu menu, TPage page, object tab, IList<object> widgets);

        /// <summary>shows the row's value and enabled state again</summary>
        void Refresh(TMenu menu, TRow row, object widget);

        /// <summary>after pages or rows were added: the tab order, and for late additions only the current tab's rows</summary>
        void Settle(TMenu menu, bool late);

        /// <summary>a page (row null) or a row could not be built in a menu</summary>
        void Failed(TPage page, TRow row, Exception e);
    }

    internal sealed class SettingsBook<TMenu, TPage, TRow> where TMenu : class where TPage : class where TRow : class
    {
        sealed class View
        {
            internal TPage Page;
            internal object Tab;
            internal bool Hidden;
            internal readonly List<TRow> Rows = new List<TRow>();
            internal readonly List<object> Widgets = new List<object>();
        }

        sealed class Menu
        {
            internal TMenu Owner;
            internal readonly List<View> Views = new List<View>();

            internal View Find(TPage p)
            {
                foreach (var v in Views)
                    if (ReferenceEquals(v.Page, p)) return v;
                return null;
            }
        }

        readonly IMenuOps<TMenu, TPage, TRow> ops;
        readonly Comparison<TPage> order;
        readonly List<TPage> pages = new List<TPage>();
        readonly List<TPage> gone = new List<TPage>();
        readonly List<Menu> menus = new List<Menu>();

        internal SettingsBook(IMenuOps<TMenu, TPage, TRow> ops, Comparison<TPage> order)
        {
            this.ops = ops;
            this.order = order;
        }

        /// <summary>the pages, sorted</summary>
        internal IList<TPage> Pages => pages.ToArray();

        /// <summary>the live menus</summary>
        internal int MenuCount
        {
            get { Prune(); return menus.Count; }
        }

        /// <summary>a page is registered: it is built in every live menu now and in every menu that opens later</summary>
        internal void AddPage(TPage page)
        {
            if (page == null || pages.Contains(page)) return;
            int at = pages.Count;
            while (at > 0 && order(pages[at - 1], page) > 0) at--;
            pages.Insert(at, page);
            Prune();
            foreach (var m in menus.ToArray())
            {
                if (Build(m, page)) ops.Settle(m.Owner, true);
            }
        }

        /// <summary>a row was added to a page: it is added to every live menu that shows the page</summary>
        internal void AddRow(TPage page, TRow row)
        {
            Prune();
            foreach (var m in menus.ToArray())
            {
                var v = m.Find(page);
                if (v == null || v.Hidden || v.Rows.Contains(row)) continue;
                AddRowTo(m, v, row);
                ops.Settle(m.Owner, true);
            }
        }

        /// <summary>a menu raised its page hook: every wanted page is built in it</summary>
        internal void MenuOpened(TMenu owner)
        {
            if (owner == null) return;
            Prune();
            Menu m = null;
            foreach (var x in menus)
                if (ReferenceEquals(x.Owner, owner)) m = x;
            bool fresh = m == null;
            if (fresh)
            {
                m = new Menu { Owner = owner };
                menus.Add(m);
            }
            bool any = false;
            foreach (var p in pages.ToArray())
                any |= Build(m, p);
            if (fresh || any) ops.Settle(owner, !fresh);
        }

        /// <summary>a page that was not wanted may be now: every wanted page not built yet is built in every live menu</summary>
        internal void BuildWanted()
        {
            Prune();
            foreach (var m in menus.ToArray())
            {
                bool any = false;
                foreach (var p in pages.ToArray())
                    any |= Build(m, p);
                if (any) ops.Settle(m.Owner, true);
            }
        }

        /// <summary>the page is hidden everywhere and never built again</summary>
        internal void HidePage(TPage page)
        {
            if (page == null) return;
            pages.Remove(page);
            if (!gone.Contains(page)) gone.Add(page);
            Prune();
            foreach (var m in menus)
            {
                var v = m.Find(page);
                if (v == null || v.Hidden) continue;
                v.Hidden = true;
                ops.Hide(m.Owner, page, v.Tab, v.Widgets.ToArray());
            }
        }

        /// <summary>shows the values and states of the pages it is asked for again (null: every page)</summary>
        internal void Refresh(Func<TPage, bool> which)
        {
            Prune();
            foreach (var m in menus.ToArray())
                foreach (var v in m.Views.ToArray())
                {
                    if (v.Hidden || (which != null && !which(v.Page))) continue;
                    for (int i = 0; i < v.Rows.Count; i++)
                        if (v.Widgets[i] != null) ops.Refresh(m.Owner, v.Rows[i], v.Widgets[i]);
                }
        }

        /// <summary>how many live menus show the page</summary>
        internal int ShownIn(TPage page)
        {
            Prune();
            int n = 0;
            foreach (var m in menus)
            {
                var v = m.Find(page);
                if (v != null && !v.Hidden) n++;
            }
            return n;
        }

        /// <summary>the row's widgets in every live menu that shows it</summary>
        internal List<object> WidgetsOf(TPage page, TRow row)
        {
            Prune();
            var list = new List<object>();
            foreach (var m in menus)
            {
                var v = m.Find(page);
                if (v == null || v.Hidden) continue;
                int i = v.Rows.IndexOf(row);
                if (i >= 0 && v.Widgets[i] != null) list.Add(v.Widgets[i]);
            }
            return list;
        }

        /// <summary>
        /// for the self-test, reads only: the page's tab and its rows' widgets in one menu (a widget is null where its
        /// row could not be built). False when that menu does not show the page
        /// </summary>
        internal bool ViewIn(TMenu menu, TPage page, out object tab, out List<TRow> rows, out List<object> widgets)
        {
            tab = null;
            rows = null;
            widgets = null;
            foreach (var m in menus)
            {
                if (!ReferenceEquals(m.Owner, menu) || !ops.Alive(m.Owner)) continue;
                var v = m.Find(page);
                if (v == null || v.Hidden) return false;
                tab = v.Tab;
                rows = new List<TRow>(v.Rows);
                widgets = new List<object>(v.Widgets);
                return true;
            }
            return false;
        }

        void Prune() => menus.RemoveAll(m => m.Owner == null || !ops.Alive(m.Owner));

        bool Build(Menu m, TPage page)
        {
            if (gone.Contains(page) || m.Find(page) != null || !ops.Wanted(page)) return false;
            object tab;
            try { tab = ops.AddTab(m.Owner, page); }
            catch (Exception e)
            {
                ops.Failed(page, null, e);
                return false;
            }
            var v = new View { Page = page, Tab = tab };
            m.Views.Add(v);
            foreach (var r in ops.RowsOf(page))
                AddRowTo(m, v, r);
            return true;
        }

        void AddRowTo(Menu m, View v, TRow row)
        {
            object w = null;
            try { w = ops.AddRow(m.Owner, v.Page, row); }
            catch (Exception e) { ops.Failed(v.Page, row, e); }
            v.Rows.Add(row);
            v.Widgets.Add(w);
        }
    }
}
