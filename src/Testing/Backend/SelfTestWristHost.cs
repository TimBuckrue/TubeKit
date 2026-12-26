// The self-test's view of RETUBED's own wrist page, for a TubeKit that is its client (WristClient): the same presses as
// on TubeKit's own tab (SelfTestWrist), through RETUBED's objects. RETUBED's page is in its PC layer (PortTest.RecompWrist
// and PortTest.RecompWristRow in PortTest.Game), read by reflection only, and only by the self-test: those classes are
// RETUBED's own and may change between its releases, so a member that is gone is one clear sentence, never a crash.
//
// Members read: RecompWrist.ScreenOf(WristMenuStateHandler) and its Screen (State, Page, List, Current, Views, Shown,
// Buttons, ListScreen, Tab), its View (Page, Entry, Rows), RecompWristRow (Row, ShownNow, Shown, SetIndex, FieldIndex,
// EnabledNow), and the public hook's WristMenu.Page (Key, Title) and Row (Label, Page).
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Footlong.SharedUI;
using UnityEngine;
using Handler = Footlong.WristMenuStateHandler;

namespace TubeKit.Backend
{
    internal static class SelfTestWristHost
    {
        const BindingFlags Inst = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

        static Type wrist, rowType;
        static MethodInfo screenOf;
        static string missing;

        /// <summary>null when RETUBED's page can be read, else what is missing</summary>
        internal static string Probe()
        {
            if (wrist != null || missing != null) return missing;
            var game = WristHandshake.Find(AppDomain.CurrentDomain.GetAssemblies())?.Assembly;
            wrist = game?.GetType("PortTest.RecompWrist");
            rowType = game?.GetType("PortTest.RecompWristRow");
            if (wrist == null || rowType == null) return missing = "RETUBED's wrist page classes are not there";
            foreach (var m in wrist.GetMethods(BindingFlags.Public | BindingFlags.Static))
                if (m.Name == "ScreenOf" && m.GetParameters().Length == 1 && m.GetParameters()[0].ParameterType == typeof(Handler)) screenOf = m;
            if (screenOf == null) return missing = "RETUBED's wrist page has no ScreenOf(WristMenuStateHandler)";
            return null;
        }

        internal static object Get(object o, string name)
        {
            if (o == null) return null;
            var t = o.GetType();
            var f = t.GetField(name, Inst);
            if (f != null) return f.GetValue(o);
            var p = t.GetProperty(name, Inst);
            if (p != null) return p.GetValue(o);
            throw new MissingMemberException($"RETUBED's wrist page has no {t.Name}.{name}");
        }

        static object Call(object o, string name, params object[] args)
        {
            var m = o?.GetType().GetMethod(name, Inst);
            if (m == null) throw new MissingMemberException($"RETUBED's wrist page has no {o?.GetType().Name}.{name}");
            return m.Invoke(o, args);
        }

        /// <summary>RETUBED's screen of a wrist menu, or null</summary>
        internal static object ScreenOf(Handler h)
        {
            if (h == null || Probe() != null) return null;
            return screenOf.Invoke(null, new object[] { h });
        }

        internal static int State(object s) => Convert.ToInt32(Get(s, "State"));
        internal static Component Page(object s) => Get(s, "Page") as Component;
        internal static GameObject List(object s) => Get(s, "List") as GameObject;
        internal static object Current(object s) => Get(s, "Current");
        internal static int ListScreen(object s) => Convert.ToInt32(Get(s, "ListScreen"));
        internal static IList Shown(object s) => Get(s, "Shown") as IList;
        internal static GameObject Tab(object s) => Get(s, "Tab") as GameObject;

        /// <summary>the host page of an entry: its key, or null</summary>
        internal static string KeyOf(object entry)
        {
            if (entry == null) return null;
            var p = entry.GetType().GetProperty("Key", Inst);
            return p != null ? p.GetValue(entry) as string : null;
        }

        static string TitleOf(object entry)
        {
            var p = entry?.GetType().GetProperty("Title", Inst);
            return p != null ? p.GetValue(entry) as string : null;
        }

        /// <summary>the index on the list of TubeKit's page, or -1</summary>
        internal static int IndexOfPage(object s, SettingsPage page)
        {
            var shown = Shown(s);
            string key = WristClient.KeyPrefix + page.Key;
            for (int i = 0; i < shown.Count; i++)
                if (KeyOf(shown[i]) == key) return i;
            return -1;
        }

        /// <summary>the index on the list of TubeKit's button, or -1</summary>
        internal static int IndexOfButton(object s, object hostButton)
        {
            var shown = Shown(s);
            for (int i = 0; i < shown.Count; i++)
                if (ReferenceEquals(shown[i], hostButton)) return i;
            return -1;
        }

        /// <summary>the page shown, as TubeKit knows it: TubeKit's key without the prefix, the title of another, null for the list</summary>
        internal static string CurrentKey(object s)
        {
            var v = Current(s);
            if (v == null) return null;
            var p = Get(v, "Page");
            return KeyOf(p);
        }

        internal static string CurrentTitle(object s)
        {
            var v = Current(s);
            return v == null ? null : TitleOf(Get(v, "Page"));
        }

        /// <summary>the entry texts on the list's screen shown, in order</summary>
        internal static List<string> ListShown(object s, Func<Component, string> label)
        {
            var list = new List<string>();
            var root = List(s);
            if (root == null || !root.activeInHierarchy) return list;
            foreach (Transform t in root.transform)
                if (t.gameObject.activeSelf && t.GetComponent<ReactiveButton>() != null && t.name.StartsWith("RETUBED_Entry", StringComparison.Ordinal))
                    list.Add(label(t));
            return list;
        }

        /// <summary>the row component of TubeKit's row on the page shown, or null with why</summary>
        internal static Component RowOf(object s, SettingsRow row, out string why)
        {
            why = null;
            var v = Current(s);
            string key = WristClient.KeyPrefix + row.Page.Key;
            if (v == null || KeyOf(Get(v, "Page")) != key)
            {
                why = $"RETUBED's wrist page does not show the page {row.Page.Title}: open it first with OpenWristSettings";
                return null;
            }
            var rows = Get(v, "Rows") as IList;
            var widgets = SettingsHub.WristBook != null ? SettingsHub.WristBook.WidgetsOf(row.Page, row) : new List<object>();
            foreach (var c in rows)
            {
                var hostRow = Get(c, "Row");
                if (hostRow != null && widgets.Contains(hostRow)) return c as Component;
            }
            why = $"RETUBED's wrist page has no field for the row \"{row.Label}\"";
            return null;
        }

        internal static bool ShownNow(Component rowComponent) => (bool)Get(rowComponent, "ShownNow");
        internal static string ShownText(Component rowComponent) => Call(rowComponent, "Shown") as string;
        internal static string SetIndex(Component rowComponent, int index) => Call(rowComponent, "SetIndex", index) as string;
        internal static int FieldIndex(Component rowComponent) => Convert.ToInt32(Call(rowComponent, "FieldIndex"));
        internal static bool EnabledNow(Component rowComponent) => (bool)Get(rowComponent, "EnabledNow");

        /// <summary>the kind of RETUBED's row, as its public hook names it ("Toggle", "Choice", "Steps", "Button", "Label")</summary>
        internal static string KindOf(Component rowComponent) => Get(Get(rowComponent, "Row"), "Kind")?.ToString();

        /// <summary>RETUBED's entry for TubeKit's button on this screen, or null</summary>
        internal static Component ButtonEntry(object s, object hostButton)
        {
            var d = Get(s, "Buttons") as IDictionary;
            return d != null && hostButton != null && d.Contains(hostButton) ? d[hostButton] as Component : null;
        }

        /// <summary>RETUBED's menu object of a screen</summary>
        internal static object Menu(object s) => Get(s, "Menu");
    }
}
