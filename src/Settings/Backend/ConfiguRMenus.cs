// Every touch of the game's ConfiguR app and its widgets. RETUBED's ConfiguR (port repairs #400 and #402) raises the
// static event PortPagesRequested after its own tabs and rows exist, and offers PortAddPage, PortAddRow<T>, the row
// prefabs, PortTabs, PortCurrentTab, and PortShowCurrentTab. Those are reached by reflection only, so TubeKit compiles
// and starts on a game build without them: the probe then turns TubeFeatures.Settings unavailable with the reason.
//
// Game members used (v200596 with RETUBED 0.2.14):
//   Footlong.VendOS.ConfiguR.ConfiguR   PortPagesRequested, PortAddPage, PortAddRow<T>, PortTogglePrefab,
//                                       PortFreeSliderPrefab, PortFixedSliderPrefab, PortSettingButtonPrefab, PortTabs,
//                                       PortCurrentTab, PortShowCurrentTab, PortHomeTab (optional)
//   Footlong.VendOS.UI.VendOSToggle      SetValues, OnChange, IsOn, private RefreshValue
//   Footlong.VendOS.UI.FreeVendOSSlider  SetOptions, RoundToInt, OnChange, private _valueText and RefreshValue
//   Footlong.VendOS.UI.FixedVendOSSlider SetOptions, OnChange, private RefreshValue
// and Unity UI's Slider, Button, Selectable, Graphic, CanvasGroup, and TextMeshPro's TMP_Text.
//
// The methods that name a game type are their own methods and never inlined: when a game update removed the type, the
// JIT throws as the method is first called, inside a guard, and the feature says why.
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using Footlong.VendOS.UI;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using ConfiguRApp = Footlong.VendOS.ConfiguR.ConfiguR;

namespace TubeKit.Backend
{
    internal sealed class ConfiguRMenus : IMenuOps<MonoBehaviour, SettingsPage, SettingsRow>
    {
        const BindingFlags Pub = BindingFlags.Public | BindingFlags.Instance;
        const BindingFlags Priv = BindingFlags.NonPublic | BindingFlags.Instance;

        static EventInfo pagesRequested;
        static MethodInfo addPage, addRow, showCurrentTab, toggleRefresh, freeRefresh, fixedRefresh;
        static PropertyInfo togglePrefab, freePrefab, fixedPrefab, buttonPrefab, tabsProp, currentTabProp, homeTabProp;
        static FieldInfo freeValueText;
        static Delegate handler;
        /// <summary>the postfix on ConfiguR.LoadTab is in, so rows with a ShownWhen can be hidden. Off: they always show</summary>
        internal static bool ShownWhenWorks;
        static readonly Dictionary<Type, MethodInfo> addRowOf = new Dictionary<Type, MethodInfo>();

        internal static readonly ConfiguRMenus Instance = new ConfiguRMenus();

        // ---- the probe and the hook

        /// <summary>null when everything the module needs is there, else why not, as one sentence</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static string Probe()
        {
            var t = typeof(ConfiguRApp);
            pagesRequested = t.GetEvent("PortPagesRequested", BindingFlags.Public | BindingFlags.Static);
            if (pagesRequested == null) return "this RETUBED's ConfiguR app has no page hook";
            addPage = t.GetMethod("PortAddPage", Pub, null, new[] { typeof(string), typeof(string) }, null);
            addRow = t.GetMethod("PortAddRow", Pub);
            showCurrentTab = t.GetMethod("PortShowCurrentTab", Pub, null, Type.EmptyTypes, null);
            togglePrefab = t.GetProperty("PortTogglePrefab", Pub);
            freePrefab = t.GetProperty("PortFreeSliderPrefab", Pub);
            fixedPrefab = t.GetProperty("PortFixedSliderPrefab", Pub);
            buttonPrefab = t.GetProperty("PortSettingButtonPrefab", Pub);
            tabsProp = t.GetProperty("PortTabs", Pub);
            currentTabProp = t.GetProperty("PortCurrentTab", Pub);
            homeTabProp = t.GetProperty("PortHomeTab", Pub);
            string missing = Missing(
                ("PortAddPage", addPage), ("PortAddRow", addRow != null && addRow.IsGenericMethodDefinition ? addRow : null),
                ("PortShowCurrentTab", showCurrentTab), ("PortTogglePrefab", togglePrefab), ("PortFreeSliderPrefab", freePrefab),
                ("PortFixedSliderPrefab", fixedPrefab), ("PortSettingButtonPrefab", buttonPrefab), ("PortTabs", tabsProp),
                ("PortCurrentTab", currentTabProp));
            if (missing != null) return "this RETUBED's ConfiguR app has no " + missing;

            toggleRefresh = typeof(VendOSToggle).GetMethod("RefreshValue", Priv, null, Type.EmptyTypes, null);
            freeRefresh = typeof(FreeVendOSSlider).GetMethod("RefreshValue", Priv, null, Type.EmptyTypes, null);
            fixedRefresh = typeof(FixedVendOSSlider).GetMethod("RefreshValue", Priv, null, Type.EmptyTypes, null);
            freeValueText = typeof(FreeVendOSSlider).GetField("_valueText", Priv);
            missing = Missing(
                ("VendOSToggle.RefreshValue", toggleRefresh), ("VendOSToggle.SetValues", typeof(VendOSToggle).GetMethod("SetValues", Pub)),
                ("VendOSToggle.OnChange", typeof(VendOSToggle).GetField("OnChange", Pub)),
                ("FreeVendOSSlider.RefreshValue", freeRefresh), ("FreeVendOSSlider._valueText", freeValueText),
                ("FreeVendOSSlider.SetOptions", typeof(FreeVendOSSlider).GetMethod("SetOptions", Pub)),
                ("FreeVendOSSlider.RoundToInt", typeof(FreeVendOSSlider).GetField("RoundToInt", Pub)),
                ("FreeVendOSSlider.OnChange", typeof(FreeVendOSSlider).GetField("OnChange", Pub)),
                ("FixedVendOSSlider.RefreshValue", fixedRefresh),
                ("FixedVendOSSlider.SetOptions", typeof(FixedVendOSSlider).GetMethod("SetOptions", Pub)),
                ("FixedVendOSSlider.OnChange", typeof(FixedVendOSSlider).GetField("OnChange", Pub)));
            if (missing != null) return "the game's settings widgets have no " + missing;
            return null;
        }

        static string Missing(params (string name, MemberInfo m)[] members)
        {
            foreach (var x in members)
                if (x.m == null) return x.name;
            return null;
        }

        /// <summary>subscribes to the page hook (once; a second call changes nothing)</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Hook()
        {
            if (handler == null)
                handler = Delegate.CreateDelegate(pagesRequested.EventHandlerType,
                    typeof(ConfiguRMenus).GetMethod(nameof(OnPagesRequested), BindingFlags.NonPublic | BindingFlags.Static));
            pagesRequested.RemoveEventHandler(null, handler);
            pagesRequested.AddEventHandler(null, handler);
            if (!ShownWhenWorks)
            {
                try
                {
                    var load = typeof(ConfiguRApp).GetMethod("LoadTab", Priv, null, new[] { typeof(string) }, null);
                    if (load == null) throw new MissingMethodException("ConfiguR", "LoadTab");
                    new HarmonyLib.Harmony(TubeKitInfo.Guid + "/settings.shownwhen").Patch(load,
                        postfix: new HarmonyLib.HarmonyMethod(typeof(ConfiguRMenus).GetMethod(nameof(AfterLoadTab), BindingFlags.NonPublic | BindingFlags.Static)));
                    ShownWhenWorks = true;
                }
                catch (Exception e) { KitLog.Debug("settings: rows shown only sometimes always show (" + e.GetType().Name + ": " + e.Message + ")"); }
            }
        }

        /// <summary>after the game switched every row of the tab on: TubeKit's page of that tab hides what it shows only sometimes</summary>
        static void AfterLoadTab(string tabName)
        {
            try { SettingsHub.RefreshNow(p => p.Key == tabName); }
            catch (Exception) { }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void OnPagesRequested(ConfiguRApp c)
        {
            if (c == null || SettingsHub.Book == null) return;
            Safe.Run(null, "adding TubeKit's settings pages to the ConfiguR app", () => SettingsHub.Book.MenuOpened(c));
            KitLog.Detail($"settings: the ConfiguR app on '{c.name}' (scene '{c.gameObject.scene.name}') shows {SettingsHub.Book.Pages.Count} mod page(s)");
        }

        // ---- IMenuOps

        public bool Alive(MonoBehaviour menu) => menu != null;

        public bool Wanted(SettingsPage page) => page.Mod.Status.State != FeatureState.Off && SettingsRules.InConfiguR(page.OnConfiguR, page.OnWristMenu, TubeFeatures.WristMenu.IsAvailable);

        public IList<SettingsRow> RowsOf(SettingsPage page) => page.RowList;

        public object AddTab(MonoBehaviour menu, SettingsPage page) => AddTabTo((ConfiguRApp)menu, page);

        [MethodImpl(MethodImplOptions.NoInlining)]
        static object AddTabTo(ConfiguRApp c, SettingsPage page)
        {
            var tabs = TabsOf(c);
            if (tabs != null && tabs.ContainsKey(page.Key))
                throw new InvalidOperationException($"the ConfiguR app already has a tab with the key \"{page.Key}\"");
            var tab = addPage.Invoke(c, new object[] { page.Key, page.Title }) as Button;
            if (tab == null) throw new InvalidOperationException("the ConfiguR app made no tab");
            var keeper = tab.gameObject.GetComponent<TubeKitTabOrder>() ?? tab.gameObject.AddComponent<TubeKitTabOrder>();
            keeper.Owner = c;
            return tab;
        }

        public object AddRow(MonoBehaviour menu, SettingsPage page, SettingsRow row)
        {
            bool was = SettingsHub.Refreshing;
            SettingsHub.Refreshing = true;
            try { return AddRowTo((ConfiguRApp)menu, page.Key, row); }
            finally { SettingsHub.Refreshing = was; }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static Component AddRowTo(ConfiguRApp c, string key, SettingsRow row)
        {
            Component w;
            switch (row.Look)
            {
                case RowLook.Toggle:
                {
                    var t = Add(c, key, (VendOSToggle)togglePrefab.GetValue(c));
                    t.SetValues(row.Label, row.OffText, row.OnText, () => SettingsHub.SafeIndex(row) > 0 ? 1f : 0f);
                    t.OnChange.AddListener(on => OnPlayer(row, t, on ? 1 : 0));
                    w = t;
                    break;
                }
                case RowLook.Labels:
                {
                    var f = Add(c, key, (FixedVendOSSlider)fixedPrefab.GetValue(c));
                    f.SetOptions(row.Label, row.Labels, () => SettingsHub.SafeIndex(row));
                    f.OnChange.AddListener(i => OnPlayer(row, f, i));
                    w = f;
                    break;
                }
                case RowLook.Steps:
                {
                    var s = Add(c, key, (FreeVendOSSlider)freePrefab.GetValue(c));
                    s.RoundToInt = true;
                    var slider = s.GetComponentInChildren<Slider>(true);
                    if (slider != null) slider.wholeNumbers = true;
                    s.SetOptions(row.Label, 0f, Math.Max(0, row.Count), () => SettingsHub.SafeIndex(row));
                    s.OnChange.AddListener(v => OnPlayer(row, s, Mathf.RoundToInt(v)));
                    var text = s.gameObject.AddComponent<TubeKitRowText>();
                    text.Row = row;
                    text.Slider = slider;
                    text.Text = freeValueText.GetValue(s) as TMP_Text;
                    text.Show();
                    w = s;
                    break;
                }
                case RowLook.Button:
                {
                    var b = Add(c, key, (Button)buttonPrefab.GetValue(c));
                    SetText(b, row.Label);
                    b.onClick.AddListener(() => OnPress(row, b));
                    w = b;
                    break;
                }
                default:
                {
                    var b = Add(c, key, (Button)buttonPrefab.GetValue(c));
                    SetText(b, row.Label);
                    MakeInert(b);
                    w = b;
                    break;
                }
            }
            Dim(w, row.IsEnabledNow());
            if (row.ShownWhen != null && ShownWhenWorks && !row.IsShownNow()) w.gameObject.SetActive(false);
            return w;
        }

        static T Add<T>(ConfiguRApp c, string key, T prefab) where T : Component
        {
            if (prefab == null) throw new InvalidOperationException("the ConfiguR app has no " + typeof(T).Name + " row to copy");
            if (!addRowOf.TryGetValue(typeof(T), out var m)) addRowOf[typeof(T)] = m = addRow.MakeGenericMethod(typeof(T));
            var row = m.Invoke(c, new object[] { key, prefab }) as T;
            if (row == null) throw new InvalidOperationException("the ConfiguR app made no row");
            return row;
        }

        public void Hide(MonoBehaviour menu, SettingsPage page, object tab, IList<object> widgets) => HideIn((ConfiguRApp)menu, page, tab, widgets);

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void HideIn(ConfiguRApp c, SettingsPage page, object tab, IList<object> widgets)
        {
            foreach (var w in widgets)
                if (w is Component row && row != null) row.gameObject.SetActive(false);
            if (tab is Component t && t != null) t.gameObject.SetActive(false);
            // the player looks at the page now: back to the home tab, as its button does
            if (currentTabProp.GetValue(c) as string != page.Key) return;
            var tabs = TabsOf(c);
            string home = homeTabProp?.GetValue(c) as string;
            if (tabs != null && home != null && tabs.TryGetValue(home, out var homeTab) && homeTab != null)
                homeTab.onClick.Invoke();
        }

        public void Refresh(MonoBehaviour menu, SettingsRow row, object widget) => RefreshWidget(menu as ConfiguRApp, row, widget as Component);

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void RefreshWidget(ConfiguRApp c, SettingsRow row, Component w)
        {
            if (w == null) return;
            bool was = SettingsHub.Refreshing;
            SettingsHub.Refreshing = true;
            try
            {
                if (w is VendOSToggle) toggleRefresh.Invoke(w, null);
                else if (w is FreeVendOSSlider) freeRefresh.Invoke(w, null);
                else if (w is FixedVendOSSlider) fixedRefresh.Invoke(w, null);
                w.GetComponent<TubeKitRowText>()?.Show();
                Dim(w, row.IsEnabledNow());
                // a row TubeKit shows only sometimes (SettingsRow.ShownWhen): drawn while it says so and its page is the
                // tab shown. The game's LoadTab switches every row of the tab on, and its postfix refreshes the page
                if (row.ShownWhen != null && ShownWhenWorks && c != null)
                {
                    bool want = row.IsShownNow() && currentTabProp.GetValue(c) as string == row.Page.Key;
                    if (w.gameObject.activeSelf != want) w.gameObject.SetActive(want);
                }
            }
            finally { SettingsHub.Refreshing = was; }
        }

        public void Settle(MonoBehaviour menu, bool late) => SettleIn((ConfiguRApp)menu, late);

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void SettleIn(ConfiguRApp c, bool late)
        {
            if (late) showCurrentTab.Invoke(c, null);
            Place(c);
        }

        public void Failed(SettingsPage page, SettingsRow row, Exception e)
        {
            var inner = e is TargetInvocationException && e.InnerException != null ? e.InnerException : e;
            string why = inner.GetType().Name + ": " + inner.Message;
            if (row == null)
            {
                page.Status.SetUnavailable("the page could not be added to the ConfiguR app (" + why + ")");
                page.Mod.Log.WarningOnce("tubekit-settings-page:" + page.Key,
                    $"The settings page \"{page.Title}\" could not be added to the ConfiguR app ({why}). Its settings are on the Mods page.");
            }
            else
            {
                page.Status.SetUnavailable($"the row \"{row.Label}\" could not be built ({why})");
                page.Mod.Log.WarningOnce("tubekit-settings-row:" + page.Key + ":" + row.Label,
                    $"The settings row \"{row.Label}\" could not be added to the ConfiguR app ({why}). Its setting is on the Mods page.");
            }
            page.Mod.Log.Debug(inner.ToString());
        }

        // ---- the player's side

        static void OnPlayer(SettingsRow row, Component w, int index)
        {
            if (SettingsHub.Refreshing) return;
            Safe.Run(row.Page.Mod.Log, $"the settings row \"{row.Label}\"", () =>
            {
                // a dimmed row ignores the pointer already. A press that still arrives (from code) is undone
                if (!row.IsEnabledNow()) { RefreshWidget(w != null ? w.GetComponentInParent<ConfiguRApp>(true) : null, row, w); return; }
                SettingsHub.PlayerSet(row, index);
            });
        }

        static void OnPress(SettingsRow row, Component w)
        {
            if (SettingsHub.Refreshing || !row.IsEnabledNow()) return;
            SettingsHub.PlayerPressed(row);
        }

        // ---- the look

        /// <summary>RETUBED's look for a row that does not apply: not interactable, no raycasts, alpha 0.35</summary>
        internal static void Dim(Component w, bool on)
        {
            if (w == null) return;
            var g = w.GetComponent<CanvasGroup>();
            if (g == null)
            {
                if (on) return;
                g = w.gameObject.AddComponent<CanvasGroup>();
            }
            g.interactable = on;
            g.blocksRaycasts = on;
            g.alpha = on ? 1f : SettingsRules.DimmedAlpha;
        }

        static void SetText(Component root, string text)
        {
            var t = root.GetComponentInChildren<TMP_Text>(true);
            if (t != null) t.text = text ?? "";
        }

        /// <summary>a button that reads as text: no Selectable, raycast target, or event handler left on</summary>
        static void MakeInert(Button b)
        {
            foreach (var s in b.GetComponentsInChildren<Selectable>(true)) s.enabled = false;
            foreach (var g in b.GetComponentsInChildren<Graphic>(true)) g.raycastTarget = false;
            foreach (var mb in b.GetComponentsInChildren<MonoBehaviour>(true))
                if (mb is IEventSystemHandler && !(mb is Selectable)) mb.enabled = false;
        }

        // ---- the tab order

        [MethodImpl(MethodImplOptions.NoInlining)]
        static IReadOnlyDictionary<string, Button> TabsOf(ConfiguRApp c) => tabsProp?.GetValue(c) as IReadOnlyDictionary<string, Button>;

        /// <summary>every mod tab right after RETUBED's last tab, sorted by Order and then by the order they were added</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Place(ConfiguRApp c)
        {
            var tabs = c != null ? TabsOf(c) : null;
            if (tabs == null) return;
            Transform container = null;
            var keyOf = new Dictionary<Transform, string>();
            foreach (var kv in tabs)
            {
                if (kv.Value == null) continue;
                keyOf[kv.Value.transform] = kv.Key;
                if (container == null && kv.Value.GetComponent<TubeKitTabOrder>() != null) container = kv.Value.transform.parent;
            }
            if (container == null) return;
            var children = new List<TabPlan.Child>(container.childCount);
            var transforms = new List<Transform>(container.childCount);
            for (int i = 0; i < container.childCount; i++)
            {
                var t = container.GetChild(i);
                keyOf.TryGetValue(t, out var key);
                var page = t.GetComponent<TubeKitTabOrder>() != null ? SettingsHub.PageByKey(key) : null;
                children.Add(new TabPlan.Child { Key = key, IsMod = page != null, Order = page?.Order ?? 0, Seq = page?.Seq ?? 0 });
                transforms.Add(t);
            }
            var plan = TabPlan.Plan(children);
            if (plan == null) return;
            for (int i = 0; i < plan.Length; i++) transforms[plan[i]].SetSiblingIndex(i);
        }
    }

    /// <summary>on each mod tab: keeps the tabs in their place, because RETUBED adds its PSVR2 tab later</summary>
    internal sealed class TubeKitTabOrder : MonoBehaviour
    {
        internal MonoBehaviour Owner;
        float next;

        void OnEnable() => next = 0f;

        void LateUpdate()
        {
            if (Time.unscaledTime < next) return;
            next = Time.unscaledTime + SettingsRules.PlaceEverySeconds;
            try { PlaceOwner(); }
            catch (Exception e) { KitLog.WarningOnce("settings-place", "TubeKit could not keep the mod tabs after RETUBED's tabs: " + e.Message); }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        void PlaceOwner() => ConfiguRMenus.Place(Owner as ConfiguRApp);
    }

    /// <summary>
    /// On a step row: writes the row's own text into the slider's value read-out. The game's slider writes its number
    /// there after each change, so the text is checked after every frame's updates and written again when it differs.
    /// </summary>
    internal sealed class TubeKitRowText : MonoBehaviour
    {
        internal SettingsRow Row;
        internal Slider Slider;
        internal TMP_Text Text;
        int shownIndex = int.MinValue;
        string want;

        internal void Show()
        {
            shownIndex = int.MinValue;
            LateUpdate();
        }

        void LateUpdate()
        {
            if (Slider == null || Text == null || Row == null) return;
            int i = Mathf.RoundToInt(Slider.value);
            if (i != shownIndex)
            {
                shownIndex = i;
                want = SettingsHub.SafeText(Row, i);
            }
            if (!string.Equals(Text.text, want, StringComparison.Ordinal)) Text.text = want;
        }
    }
}
