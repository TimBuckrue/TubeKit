// The labels of a crowded wrist menu tab row. The game's tab row is a layout group sized for its three tabs, and its
// labels wrap. When another mod puts a tab of its own in that row, every tab gets narrower and the labels break in two
// ("Wor" / "k"). Only then, and only while [WristMenu] FitCrowdedTabs is on in TubeKit's config, the keeper beside the
// row fits every label in it on one line: no wrapping, sized down only as far as needed and never below 60 percent of
// the label's own size, and cut with an ellipsis rather than wrapped. Each label's settings are recorded before the
// first change and put back exactly once the row is no longer crowded (the other tab gone or hidden) or the switch is
// turned off. With no other mod's tab in the row, TubeKit changes nothing (TabFit's rules, WristMenuRules.cs).
//
// It runs from TubeKitWristTabKeeper, every KeepEverySeconds, inside the keeper's guard. A label another mod destroyed is
// skipped (Unity's null check).
using System;
using System.Collections.Generic;
using System.Text;
using BepInEx.Configuration;
using TMPro;
using UnityEngine;

namespace TubeKit.Backend
{
    internal static class WristTabFit
    {
        internal const string Section = "WristMenu", Key = "FitCrowdedTabs";
        static ConfigEntry<bool> entry;

        /// <summary>a label's text settings as they were before TubeKit fitted it</summary>
        internal struct Saved
        {
            internal bool Auto;
            internal float Size, Min, Max;
            internal TextWrappingModes Wrap;
            internal TextOverflowModes Overflow;

            internal static Saved Of(TMP_Text t) => new Saved
            {
                Auto = t.enableAutoSizing, Size = t.fontSize, Min = t.fontSizeMin, Max = t.fontSizeMax,
                Wrap = t.textWrappingMode, Overflow = t.overflowMode,
            };

            public override string ToString() => string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "wrap {0}, auto-size {1}, size {2:F2}, min {3:F2}, max {4:F2}, overflow {5}", Wrap, Auto, Size, Min, Max, Overflow);
        }

        /// <summary>from TubeKitPlugin.Awake: the switch in TubeKit's own config file</summary>
        internal static void Bind(ConfigFile config)
        {
            try
            {
                entry = config.Bind(Section, Key, true,
                    "Fit the wrist menu's tab labels on one line when another mod's tab crowds the tab row, that mod's label included.");
            }
            catch (Exception e) { KitLog.Warning("TubeKit could not read its WristMenu setting, so crowded tab labels are fitted: " + e.Message); }
        }

        internal static bool On => entry == null || entry.Value;

        // reused on every look, so a look allocates nothing while the row stays as it is
        static readonly List<TMP_Text> labels = new List<TMP_Text>();
        static readonly List<TMP_Text> gone = new List<TMP_Text>();

        /// <summary>one look at the game's tab row: fit, put back, or nothing</summary>
        internal static void Keep(WristMenus.Screen s)
        {
            var row = s.GameRow;
            if (row == null) return;
            int others = 0;
            labels.Clear();
            for (int i = 0; i < row.childCount; i++)
            {
                var child = row.GetChild(i);
                if (child == null || !child.gameObject.activeInHierarchy) continue;
                // only tabs count and only tabs' labels are fitted: the row also holds the game's dividers, which are no
                // tab. A tab is the game's when its state is one of the game's four and nothing of a mod is on it
                var b = child.GetComponent<Footlong.WristMenuStateButton>();
                bool modTab = TabFit.Foreign(b != null, b != null ? WristMenus.StateValue(b) : -1, WristMenus.ModMade(child.gameObject));
                if (b == null && !modTab) continue;
                if (modTab) others++;
                var t = child.GetComponentInChildren<TMP_Text>(false);
                if (t != null) labels.Add(t);
            }
            switch (TabFit.Step(TabFit.Crowded(others), On, s.Fitted.Count > 0))
            {
                case FitStep.Fit:
                    foreach (var t in labels)
                    {
                        if (!s.Fitted.TryGetValue(t, out var saved)) s.Fitted[t] = saved = Saved.Of(t);
                        Fit(t, saved);
                    }
                    break;
                case FitStep.Restore:
                    Restore(s);
                    break;
            }
        }

        static void Fit(TMP_Text t, Saved saved)
        {
            float size = TabFit.BaseSize(saved.Auto, saved.Size, saved.Max);
            float floor = TabFit.Floor(size);
            if (t.textWrappingMode != TextWrappingModes.NoWrap) t.textWrappingMode = TextWrappingModes.NoWrap;
            if (!t.enableAutoSizing) t.enableAutoSizing = true;
            if (!Mathf.Approximately(t.fontSizeMax, size)) t.fontSizeMax = size;
            if (!Mathf.Approximately(t.fontSizeMin, floor)) t.fontSizeMin = floor;
            if (t.overflowMode != TextOverflowModes.Ellipsis) t.overflowMode = TextOverflowModes.Ellipsis;
        }

        /// <summary>every label TubeKit fitted gets back the settings it had</summary>
        internal static void Restore(WristMenus.Screen s)
        {
            gone.Clear();
            foreach (var kv in s.Fitted)
            {
                gone.Add(kv.Key);
                var t = kv.Key;
                if (t == null) continue;   // another mod destroyed its tab
                var v = kv.Value;
                t.enableAutoSizing = v.Auto;
                t.fontSizeMin = v.Min;
                t.fontSizeMax = v.Max;
                t.fontSize = v.Size;
                t.textWrappingMode = v.Wrap;
                t.overflowMode = v.Overflow;
            }
            foreach (var t in gone) s.Fitted.Remove(t);
            gone.Clear();
        }

        /// <summary>for the report: each label of the row, its settings now, and what TubeKit recorded (or none)</summary>
        internal static void Describe(WristMenus.Screen s, StringBuilder sb)
        {
            var row = s.GameRow;
            if (row == null) return;
            sb.Append($"\n  tab row children:");
            for (int i = 0; i < row.childCount; i++)
            {
                var c = row.GetChild(i);
                var b = c.GetComponent<Footlong.WristMenuStateButton>();
                bool foreign = TabFit.Foreign(b != null, b != null ? WristMenus.StateValue(b) : -1, WristMenus.ModMade(c.gameObject));
                sb.Append($" [{c.name}: {(b != null ? "tab state " + WristMenus.StateValue(b) : "no tab")}, {(c.gameObject.activeInHierarchy ? "shown" : "off")}{(foreign ? ", another mod's" : "")}]");
            }
            sb.Append($"\n  tab labels (fitted by TubeKit: {s.Fitted.Count}, FitCrowdedTabs {On}):");
            for (int i = 0; i < row.childCount; i++)
            {
                var t = row.GetChild(i).GetComponentInChildren<TMP_Text>(true);
                if (t == null) continue;
                var rt = t.rectTransform;
                var tab = (RectTransform)row.GetChild(i);
                sb.Append($"\n  label '{t.text}' now {Saved.Of(t)}, margins {t.margin}, label rect {rt.rect.width:F1} x {rt.rect.height:F1} in a tab of " +
                          $"{tab.rect.width:F1} x {tab.rect.height:F1}, recorded {(s.Fitted.TryGetValue(t, out var v) ? v.ToString() : "none")}");
            }
        }
    }
}
