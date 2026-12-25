// A small test mod of TubeKit's own that adds wrist menu entries the way a mod without TubeKit would, so the
// wrist-neighbors suites can show that TubeKit's RETUBED tab lives beside such entries in every load order. It uses no
// TubeKit at all. Written for these tests only.
//
// It adds, per wrist menu:
//   - a tab with the fixed state value 57 ("NEIGHBOR"): a copy of the Game tab placed one step after the rightmost tab,
//     and a page made by copying the Game page, its Game page component taken off, and its buttons with it;
//   - one button on the Game page ("NEIGHBOR BUTTON"), copied from a game button, with its own listener that counts
//     presses (Presses).
//
// The variant comes from the command line: -tubekit-wrist-neighbor first | last | late | absent
//   first   the tab is added by a Harmony prefix on WristMenuStateHandler.Start with priority First
//   last    the same with priority Last
//   late    the tab is added one frame after the handler started (a postfix that waits a frame)
//   long    as first, with a long label ("Neighbor Menu") that cannot fit a crowded tab even at the smallest size
//   absent  the mod does nothing (the default)
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using BepInEx;
using Footlong;
using Footlong.SharedUI;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace TubeKitWristNeighbor
{
    [BepInPlugin(Guid, "TubeKit Wrist Neighbor", "0.1.0")]
    public sealed class NeighborPlugin : BaseUnityPlugin
    {
        public const string Guid = "tubekit.test.wristneighbor";
        public const int State = 57;
        public const string TabText = "NEIGHBOR";
        public const string LongTabText = "Neighbor Menu";

        /// <summary>the label of the tab this variant adds</summary>
        public static string Label => Variant == "long" ? LongTabText : TabText;
        public const string ButtonText = "NEIGHBOR BUTTON";

        public static string Variant = "absent";
        public static int Presses;
        public static int TabsAdded;
        public static int ButtonsAdded;
        static NeighborPlugin instance;

        const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
        static readonly FieldInfo pagesField = typeof(WristMenuStateHandler).GetField("_pages", Any);
        static readonly FieldInfo tabHandler = typeof(WristMenuStateButton).GetField("_wristMenuStateHandler", Any);
        static readonly FieldInfo tabState = typeof(WristMenuStateButton).GetField("_wristMenuState", Any);
        static readonly FieldInfo groupsField = typeof(WristMenuScenePage).GetField("_buttons", Any);

        void Awake()
        {
            instance = this;
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i + 1 < args.Length; i++)
                if (string.Equals(args[i], "-tubekit-wrist-neighbor", StringComparison.OrdinalIgnoreCase)) Variant = args[i + 1].ToLowerInvariant();
            Logger.LogInfo("wrist neighbor: variant " + Variant);
            if (Variant != "first" && Variant != "last" && Variant != "late" && Variant != "long") return;
            var h = new Harmony(Guid);
            var start = typeof(WristMenuStateHandler).GetMethod("Start", Any);
            if (Variant == "late")
                h.Patch(start, postfix: new HarmonyMethod(typeof(NeighborPlugin), nameof(AfterHandlerStart)));
            else
                h.Patch(start, prefix: new HarmonyMethod(typeof(NeighborPlugin), nameof(BeforeHandlerStart))
                { priority = Variant == "last" ? Priority.Last : Priority.First });
            h.Patch(typeof(WristMenuScenePage).GetMethod("Start", Any), postfix: new HarmonyMethod(typeof(NeighborPlugin), nameof(AfterGamePageStart)));
        }

        static void BeforeHandlerStart(WristMenuStateHandler __instance)
        {
            try { AddTab(__instance, false); }
            catch (Exception e) { instance.Logger.LogWarning("wrist neighbor: no tab: " + e); }
        }

        static void AfterHandlerStart(WristMenuStateHandler __instance) => instance.StartCoroutine(OneFrameLate(__instance));

        static IEnumerator OneFrameLate(WristMenuStateHandler h)
        {
            yield return null;
            try { AddTab(h, true); }
            catch (Exception e) { instance.Logger.LogWarning("wrist neighbor: no tab: " + e); }
        }

        static string Text(Component c) => c.GetComponentInChildren<TMP_Text>(true)?.text;

        static void AddTab(WristMenuStateHandler h, bool started)
        {
            if (h == null) return;
            var pages = (IList)pagesField.GetValue(h);
            WristMenuPage game = null;
            foreach (var o in pages)
            {
                var p = o as WristMenuPage;
                if (p == null) continue;
                if ((int)p.State == State) return;   // already added to this menu
                if (p.State == WristMenuStateHandler.WristMenuState.Scene) game = p;
            }
            WristMenuStateButton gameTab = null;
            var tabs = new List<RectTransform>();
            foreach (var b in UnityEngine.Object.FindObjectsByType<WristMenuStateButton>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (b == null || tabHandler.GetValue(b) as WristMenuStateHandler != h) continue;
                tabs.Add((RectTransform)b.transform);
                if (gameTab == null && Convert.ToInt32(tabState.GetValue(b)) == (int)WristMenuStateHandler.WristMenuState.Scene) gameTab = b;
            }
            if (game == null || gameTab == null) return;

            // the page: a copy of the Game page without the Game page component and its buttons
            var pageCopy = UnityEngine.Object.Instantiate(game.gameObject, game.transform.parent);
            pageCopy.name = "Neighbor_Page";
            UnityEngine.Object.DestroyImmediate(pageCopy.GetComponent<WristMenuScenePage>());
            foreach (var rb in pageCopy.GetComponentsInChildren<ReactiveButton>(true)) UnityEngine.Object.Destroy(rb.gameObject);
            var page = pageCopy.AddComponent<WristMenuPage>();
            page.State = (WristMenuStateHandler.WristMenuState)State;
            pageCopy.AddComponent<NeighborMark>();
            var label = new GameObject("Neighbor_Label", typeof(RectTransform));
            label.transform.SetParent(pageCopy.transform, false);
            var t = label.AddComponent<TextMeshProUGUI>();
            t.text = "NEIGHBOR PAGE";
            t.alignment = TextAlignmentOptions.Center;
            pages.Add(page);
            if (started && h.CurrentState != page.State) page.Hide(false);

            // the tab: a copy of the Game tab, one step after the rightmost tab
            var tab = UnityEngine.Object.Instantiate(gameTab.gameObject, gameTab.transform.parent);
            tab.name = "Neighbor_Tab";
            tabState.SetValue(tab.GetComponent<WristMenuStateButton>(), (WristMenuStateHandler.WristMenuState)State);
            var click = tab.GetComponent<ReactiveButton>();
            if (click != null) click.OnClick = new UnityEvent();
            foreach (var c in tab.GetComponentsInChildren<Component>(true))
                if (c != null && c.GetType().Name.IndexOf("Locali", StringComparison.OrdinalIgnoreCase) >= 0) UnityEngine.Object.DestroyImmediate(c);
            foreach (var x in tab.GetComponentsInChildren<TMP_Text>(true)) x.text = Label;
            tab.AddComponent<NeighborMark>();
            var row = tab.transform.parent;
            if (row.GetComponent<LayoutGroup>() != null) tab.transform.SetAsLastSibling();
            else
            {
                tabs.Sort((a, b) => a.anchoredPosition.x.CompareTo(b.anchoredPosition.x));
                var last = tabs[tabs.Count - 1];
                float step = tabs.Count >= 2 ? last.anchoredPosition.x - tabs[tabs.Count - 2].anchoredPosition.x : last.rect.width;
                ((RectTransform)tab.transform).anchoredPosition = last.anchoredPosition + new Vector2(step, 0f);
            }
            TabsAdded++;
            instance.Logger.LogInfo($"wrist neighbor: tab added to {h.name} ({Variant}), {TabsAdded} in all");
        }

        static void AfterGamePageStart(WristMenuScenePage __instance)
        {
            try
            {
                foreach (var g in (IList)groupsField.GetValue(__instance))
                {
                    var group = g.GetType().GetField("Buttons").GetValue(g) as GameObject;
                    if (group == null || !group.activeSelf) continue;
                    ReactiveButton first = null, lowest = null;
                    foreach (var b in group.GetComponentsInChildren<ReactiveButton>(false))
                    {
                        if (first == null) first = b;
                        if (lowest == null || ((RectTransform)b.transform).anchoredPosition.y < ((RectTransform)lowest.transform).anchoredPosition.y) lowest = b;
                    }
                    if (first == null) return;
                    var copy = UnityEngine.Object.Instantiate(first.gameObject, first.transform.parent);
                    copy.name = "Neighbor_GameButton";
                    var rb = copy.GetComponent<ReactiveButton>();
                    rb.OnClick = new UnityEvent();
                    foreach (var b in copy.GetComponentsInChildren<Button>(true)) b.onClick = new Button.ButtonClickedEvent();
                    rb.OnClick.AddListener(() => Presses++);
                    foreach (var x in copy.GetComponentsInChildren<TMP_Text>(true)) x.text = ButtonText;
                    copy.AddComponent<NeighborMark>();
                    if (copy.transform.parent.GetComponent<LayoutGroup>() == null)
                    {
                        var rt = (RectTransform)copy.transform;
                        rt.anchoredPosition = ((RectTransform)lowest.transform).anchoredPosition - new Vector2(0f, ((RectTransform)lowest.transform).rect.height * 1.2f);
                    }
                    ButtonsAdded++;
                    return;
                }
            }
            catch (Exception e) { instance.Logger.LogWarning("wrist neighbor: no Game page button: " + e); }
        }
    }

    /// <summary>on everything the neighbor adds, so a test can tell its objects apart</summary>
    public sealed class NeighborMark : MonoBehaviour { }
}
