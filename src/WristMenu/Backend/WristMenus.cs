// Every touch of the game's wrist menu: TubeKit's RETUBED tab and page in each wrist menu (one WristMenuStateHandler), the
// list of the mods' buttons and settings pages on it, and each settings page's rows. The Settings module's SettingsBook
// decides which pages and rows are built in which wrist menu (late ones, mods turned off, failures), through this
// IMenuOps, as it does for the VendO's ConfiguR app.
//
// Living beside other mods' wrist entries:
//   - TubeKit adds one tab and one page per handler, never more, and never to the game's Game page;
//   - its state value is the first free one from 0x54420000 (WristMenuRules.PickState), stored per handler, and its page
//     is found again by reference, never by value;
//   - the page is a new empty object with a plain WristMenuPage. Only single game buttons that the game itself wired (a
//     persistent call to a WristMenuScenePage method) and the field prefabs of MenuLinkedObjectController are copied, so
//     nothing another mod added to the game's pages comes along;
//   - tabs and pages are found by type, handler, and state, never by position, and TubeKit only appends its own page;
//   - the tab is copied under an inactive holder and gets its state before anything can see it as a Scene tab;
//   - TubeKit moves only its own tab. A prefix on WristMenuStateHandler.Start with a low priority builds before the game
//     first shows a page, and a late pass builds in handlers that started before TubeKit could see them, so the result is
//     the same whichever patch runs first.
//
// Game members used (v200596): WristMenuStateHandler (Start, CurrentState, private _pages), WristMenuStateButton (private
// _wristMenuStateHandler, _wristMenuState), WristMenuPage (State, Show, Hide), WristMenuScenePage (its methods, private
// _buttons for the report), MenuLinkedObjectController (private _wristMenuStateHandler, _labelPrefab,
// _floatIntFieldPrefab, _floatIntArrayFieldPrefab), WristMenuManager (private wristMenuOpen for the report and the
// self-test's hold), SharedUI.ReactiveButton (OnClick).
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using Footlong;
using Footlong.SharedUI;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using Handler = Footlong.WristMenuStateHandler;
using State = Footlong.WristMenuStateHandler.WristMenuState;

namespace TubeKit.Backend
{
    internal sealed class WristMenus : IMenuOps<object, SettingsPage, SettingsRow>
    {
        internal const string HarmonyId = TubeKitInfo.Guid + "/wrist-menu";
        const BindingFlags Inst = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

        internal static readonly WristMenus Instance = new WristMenus();

        static FieldInfo fPages, fTabHandler, fTabState, fSceneButtons, fCtrlHandler, fLabelPrefab, fFloatIntPrefab, fArrayPrefab, fOpen;
        internal static FieldInfo ManagerOpen => fOpen;

        // ------------------------------------------------------------------------------------------------ one wrist menu

        internal sealed class View
        {
            internal SettingsPage Page;
            internal GameObject Root;            // the page's screen: title, rows, controls
            internal Component Entry;            // its button on the list
            internal Transform Controls;
            internal Component BackButton, PrevButton, NextButton;
            internal TMP_Text Counter;
            internal readonly List<TubeKitWristRow> Rows = new List<TubeKitWristRow>();
            internal int Screen;
            internal bool Hidden;
        }

        internal sealed class Screen
        {
            internal Handler Handler;
            internal int State;
            internal GameObject Tab;
            internal string TabLeftOut;          // why the tab is not there, or null
            internal RectTransform GameRow;      // the game's tab row (never changed by TubeKit)
            internal RectTransform Row;          // TubeKit's own holder beside it, that holds the RETUBED tab
            internal string Band;                // the side of the game's row: "right" or "left"
            internal bool Pending;               // the game's row is not laid out yet: placed when it is
            internal string RowSignature;        // the game's tabs as measured at the last placing
            internal readonly Dictionary<TMP_Text, WristTabFit.Saved> Fitted = new Dictionary<TMP_Text, WristTabFit.Saved>();   // labels of a crowded row
            internal WristMenuPage Page;
            internal RectTransform Content;
            internal GameObject List;
            internal Transform ListControls;
            internal Component ListPrev, ListNext;
            internal TMP_Text ListCounter;
            internal int ListScreen;
            internal View Current;               // the settings page shown, or null for the list
            internal readonly Dictionary<SettingsPage, View> Views = new Dictionary<SettingsPage, View>();
            internal readonly Dictionary<WristButton, Component> Buttons = new Dictionary<WristButton, Component>();
            internal readonly List<object> Shown = new List<object>();   // the list's entries in order (pages and buttons)
            internal ReactiveButton ButtonTemplate;
            internal GameObject LabelPrefab, FloatIntPrefab, ArrayPrefab;
            internal TMP_FontAsset Font;
            internal string Measured;            // the tab row as measured at the build, for the report
            internal bool Late;
        }

        static readonly List<Screen> screens = new List<Screen>();
        static bool refreshPosted;

        internal static IList<Screen> Screens
        {
            get { screens.RemoveAll(s => s.Handler == null); return screens.ToArray(); }
        }

        internal static Screen ScreenOf(MonoBehaviour h)
        {
            foreach (var s in screens) if (s.Handler != null && s.Handler == h) return s;
            return null;
        }

        // ------------------------------------------------------------------------------------------------ the probe and the patches

        /// <summary>null when every game member the module needs is there, else the first one missing</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static string Probe()
        {
            fPages = typeof(Handler).GetField("_pages", Inst);
            fTabHandler = typeof(WristMenuStateButton).GetField("_wristMenuStateHandler", Inst);
            fTabState = typeof(WristMenuStateButton).GetField("_wristMenuState", Inst);
            fSceneButtons = typeof(WristMenuScenePage).GetField("_buttons", Inst);
            fCtrlHandler = typeof(MenuLinkedObjectController).GetField("_wristMenuStateHandler", Inst);
            fLabelPrefab = typeof(MenuLinkedObjectController).GetField("_labelPrefab", Inst);
            fFloatIntPrefab = typeof(MenuLinkedObjectController).GetField("_floatIntFieldPrefab", Inst);
            fArrayPrefab = typeof(MenuLinkedObjectController).GetField("_floatIntArrayFieldPrefab", Inst);
            fOpen = typeof(WristMenuManager).GetField("wristMenuOpen", Inst);
            var checks = new (string name, object member)[]
            {
                ("WristMenuStateHandler._pages", fPages), ("WristMenuStateHandler.Start", typeof(Handler).GetMethod("Start", Inst)),
                ("WristMenuStateButton._wristMenuStateHandler", fTabHandler), ("WristMenuStateButton._wristMenuState", fTabState),
                ("WristMenuScenePage._buttons", fSceneButtons), ("MenuLinkedObjectController._wristMenuStateHandler", fCtrlHandler),
                ("MenuLinkedObjectController._labelPrefab", fLabelPrefab), ("MenuLinkedObjectController._floatIntFieldPrefab", fFloatIntPrefab),
                ("MenuLinkedObjectController._floatIntArrayFieldPrefab", fArrayPrefab), ("WristMenuManager.wristMenuOpen", fOpen),
                ("ReactiveButton.OnClick", typeof(ReactiveButton).GetField("OnClick")),
            };
            foreach (var (name, member) in checks)
                if (member == null) return name + " is missing";
            if (!typeof(IList).IsAssignableFrom(fPages.FieldType)) return "WristMenuStateHandler._pages is not a list";
            if (Enum.GetValues(typeof(State)).Length != WristMenuRules.GameStates) return "the wrist menu has another number of tabs than TubeKit knows";
            if (Convert.ToInt32(Enum.Parse(typeof(State), "Scene")) != WristMenuRules.SceneState) return "the wrist menu's Scene tab has another value";
            return TubeKitWristRow.Probe();
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Patch(HarmonyLib.Harmony h)
        {
            var start = typeof(Handler).GetMethod("Start", Inst);
            h.Patch(start, prefix: new HarmonyLib.HarmonyMethod(typeof(WristMenus), nameof(BeforeStart)) { priority = HarmonyLib.Priority.Low });
        }

        /// <summary>before a wrist menu first shows a page: TubeKit's tab and page join it</summary>
        static void BeforeStart(Handler __instance)
        {
            try { if (__instance != null && ScreenOf(__instance) == null) Attach(__instance, false); }
            catch (Exception e)
            {
                KitLog.WarningOnce("wrist-start", "TubeKit could not add the RETUBED tab to a wrist menu: " + e.GetType().Name + ": " + e.Message);
                KitLog.Debug(e.ToString());
            }
        }

        /// <summary>
        /// the late pass: wrist menus that started before TubeKit could see them. A menu that is shown has started (or
        /// starts this frame, and the prefix then finds it built). includeOff, at TubeKit's own start only: also menus that
        /// are off now, which may have started and closed before TubeKit was there. A menu that never started gets the tab
        /// from the prefix instead
        /// </summary>
        internal static void LatePass(bool includeOff)
        {
            if (!TubeFeatures.WristMenu.IsAvailable || WristClient.Active) return;
            Safe.Run(null, "adding the RETUBED tab to the wrist menus already up", () =>
            {
                foreach (var h in UnityEngine.Object.FindObjectsByType<Handler>(includeOff ? FindObjectsInactive.Include : FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                    if (h != null && h.gameObject.scene.IsValid() && (includeOff || h.isActiveAndEnabled) && ScreenOf(h) == null) Attach(h, true);
            });
        }

        // ------------------------------------------------------------------------------------------------ building

        static string PathOf(Transform t)
        {
            var parts = new List<string>();
            for (; t != null; t = t.parent) parts.Add(t.name);
            parts.Reverse();
            return string.Join("/", parts);
        }

        static IList PagesOf(Handler h) => fPages.GetValue(h) as IList;

        static int StateOf(WristMenuStateButton b) => Convert.ToInt32(fTabState.GetValue(b));

        internal static int StateValue(WristMenuStateButton b) => StateOf(b);

        static Handler HandlerOf(WristMenuStateButton b) => fTabHandler.GetValue(b) as Handler;

        /// <summary>every tab of the handler, any mod's included, found by type and handler</summary>
        internal static List<WristMenuStateButton> TabsOf(Handler h)
        {
            var list = new List<WristMenuStateButton>();
            foreach (var b in UnityEngine.Object.FindObjectsByType<WristMenuStateButton>(FindObjectsInactive.Include, FindObjectsSortMode.InstanceID))
                if (b != null && HandlerOf(b) == h) list.Add(b);
            return list;
        }

        /// <summary>a component that comes from a mod, TubeKit included: its assembly was loaded from BepInEx's plugins</summary>
        static bool FromAMod(Component c)
        {
            if (c == null) return false;
            var asm = c.GetType().Assembly;
            if (asm == typeof(WristMenus).Assembly) return true;
            string loc;
            try { loc = asm.Location; } catch (Exception) { return false; }
            if (string.IsNullOrEmpty(loc)) return false;
            string plugins = BepInEx.Paths.PluginPath;
            return !string.IsNullOrEmpty(plugins) && loc.StartsWith(plugins, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>the object and everything under it holds only the game's, Unity's, and TextMeshPro's components</summary>
        static bool GameOnly(GameObject g)
        {
            foreach (var c in g.GetComponentsInChildren<Component>(true))
                if (c == null || FromAMod(c)) return false;
            return true;
        }

        /// <summary>the object holds a component of a mod (TubeKit's own aside): another mod made or changed it</summary>
        internal static bool ModMade(GameObject g)
        {
            g.GetComponents(components);
            bool made = false;
            foreach (var c in components)
                if (c != null && FromAMod(c) && c.GetType().Assembly != typeof(WristMenus).Assembly) { made = true; break; }
            components.Clear();
            return made;
        }

        static readonly List<Component> components = new List<Component>();

        static bool IsLocalization(Component c) => c != null && c.GetType().Name.IndexOf("Locali", StringComparison.OrdinalIgnoreCase) >= 0;

        /// <summary>the game's own Scene page of the handler, found by state</summary>
        static WristMenuPage ScenePageOf(Handler h)
        {
            WristMenuPage any = null;
            foreach (var o in PagesOf(h))
            {
                var p = o as WristMenuPage;
                if (p == null || p.State != State.Scene) continue;
                if (p is WristMenuScenePage) return p;
                if (any == null) any = p;
            }
            return any;
        }

        /// <summary>the tab to copy: the handler's Scene tab that holds only the game's components, first in sibling order</summary>
        static WristMenuStateButton TabTemplate(Handler h)
        {
            WristMenuStateButton best = null;
            foreach (var b in TabsOf(h))
            {
                if (StateOf(b) != (int)State.Scene || !GameOnly(b.gameObject)) continue;
                if (best == null || (b.transform.parent == best.transform.parent && b.transform.GetSiblingIndex() < best.transform.GetSiblingIndex())) best = b;
            }
            return best;
        }

        /// <summary>
        /// a button the game itself wired: a ReactiveButton on the Scene page whose click calls a Scene page method. Among
        /// several, one with a text and the fewest pictures under it (an icon would show on every copy), first in order
        /// </summary>
        static ReactiveButton ButtonTemplate(WristMenuPage scene)
        {
            if (scene == null) return null;
            ReactiveButton best = null;
            int bestScore = int.MaxValue;
            foreach (var b in scene.GetComponentsInChildren<ReactiveButton>(true))
            {
                if (b == null || b.OnClick == null || !GameOnly(b.gameObject)) continue;
                bool wired = false;
                for (int i = 0; i < b.OnClick.GetPersistentEventCount(); i++)
                    wired |= b.OnClick.GetPersistentTarget(i) is WristMenuScenePage && !string.IsNullOrEmpty(b.OnClick.GetPersistentMethodName(i));
                if (!wired) continue;
                int pictures = 0;
                foreach (var g in b.GetComponentsInChildren<Image>(true)) if (g.gameObject != b.gameObject) pictures++;
                int score = (b.GetComponentInChildren<TMP_Text>(true) != null ? 0 : 1000) + pictures;
                if (score < bestScore) { best = b; bestScore = score; }
            }
            return best;
        }

        /// <summary>the controller of the handler's LinkedObject page (its prefabs are the wrist's own fields)</summary>
        static MenuLinkedObjectController ControllerOf(Handler h)
        {
            MenuLinkedObjectController any = null;
            foreach (var c in UnityEngine.Object.FindObjectsByType<MenuLinkedObjectController>(FindObjectsInactive.Include, FindObjectsSortMode.InstanceID))
            {
                if (c == null) continue;
                if (fCtrlHandler.GetValue(c) as Handler == h) return c;
                if (any == null) any = c;
            }
            return any;
        }

        /// <summary>copies an object under an inactive holder, so nothing of the copy runs before it is ready</summary>
        static GameObject CopyQuiet(GameObject original, out GameObject holder)
        {
            holder = new GameObject("TubeKit holder");
            holder.SetActive(false);
            return UnityEngine.Object.Instantiate(original, holder.transform, false);
        }

        /// <summary>a copy of a game button: its click events cleared, its localization taken off, the text set</summary>
        internal static ReactiveButton CopyButton(Screen s, Transform parent, string name, string text, UnityAction onClick)
        {
            var go = CopyQuiet(s.ButtonTemplate.gameObject, out var holder);
            go.name = name;
            var rb = go.GetComponent<ReactiveButton>();
            rb.OnClick = new UnityEvent();
            foreach (var b in go.GetComponentsInChildren<Button>(true)) b.onClick = new Button.ButtonClickedEvent();
            foreach (var c in go.GetComponentsInChildren<Component>(true))
                if (IsLocalization(c)) UnityEngine.Object.DestroyImmediate(c);
            SetText(go, text);
            if (onClick != null) rb.OnClick.AddListener(onClick);
            go.transform.SetParent(parent, false);
            go.SetActive(true);
            UnityEngine.Object.Destroy(holder);
            return rb;
        }

        /// <summary>
        /// TubeKit's own tab label on one line: the tab is as wide as one of the game's tabs, and RETUBED is longer than
        /// their texts. No wrapping, sized down only as far as needed and never below TabFit's floor, cut with an ellipsis
        /// below that. Only TubeKit's copy: the game's tabs are never touched
        /// </summary>
        static void FitOwnLabel(GameObject tab)
        {
            var t = tab.GetComponentInChildren<TMP_Text>(true);
            if (t == null) return;
            float size = TabFit.BaseSize(t.enableAutoSizing, t.fontSize, t.fontSizeMax);
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.enableAutoSizing = true;
            t.fontSizeMax = size;
            t.fontSizeMin = TabFit.Floor(size);
            t.overflowMode = TextOverflowModes.Ellipsis;
        }

        /// <summary>for the log: the tab label's size as drawn, its own size, and its width against the room it has</summary>
        static string OwnLabelReport(Screen s)
        {
            var t = s.Tab != null ? s.Tab.GetComponentInChildren<TMP_Text>(true) : null;
            if (t == null) return "tab label not found";
            try { t.ForceMeshUpdate(); } catch (Exception) { }
            return string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "tab label '{0}' at size {1:F2} of {2:F2} (floor {3:F2}), {4} line(s), text {5:F1} wide in {6:F1}{7}",
                t.text, t.fontSize, t.fontSizeMax, t.fontSizeMin, t.textInfo != null ? t.textInfo.lineCount : 0,
                t.textBounds.size.x, t.rectTransform.rect.width, t.isTextOverflowing ? ", cut" : "");
        }

        internal static void SetText(GameObject g, string text)
        {
            var t = g.GetComponentInChildren<TMP_Text>(true);
            if (t != null) t.text = text ?? "";
        }

        static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            return rt;
        }

        static void Stretch(RectTransform rt, float pad)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(pad, pad);
            rt.offsetMax = new Vector2(-pad, -pad);
        }

        static VerticalLayoutGroup Column(RectTransform rt, float spacing)
        {
            var v = rt.gameObject.AddComponent<VerticalLayoutGroup>();
            v.childAlignment = TextAnchor.UpperCenter;
            v.childControlWidth = true;
            v.childForceExpandWidth = true;
            v.childControlHeight = false;
            v.childForceExpandHeight = false;
            v.spacing = spacing;
            return v;
        }

        /// <summary>a row of controls: Previous, the counter, Next (and Back on a settings page), as high as a button</summary>
        static Transform Controls(Screen s, Transform parent, out Component back, out Component prev, out TMP_Text counter, out Component next,
                                  bool withBack, Action onBack, Action onPrev, Action onNext)
        {
            var row = NewRect("TubeKit_Controls", parent);
            row.sizeDelta = new Vector2(0f, ((RectTransform)s.ButtonTemplate.transform).rect.height);
            var hl = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            hl.childControlWidth = true;
            hl.childForceExpandWidth = false;
            hl.childControlHeight = true;
            hl.childForceExpandHeight = true;
            hl.spacing = 4f;
            back = withBack ? CopyButton(s, row, "TubeKit_Back", WristMenuRules.Back, () => Safe.Run(null, "the wrist menu's Back", onBack)) : null;
            prev = CopyButton(s, row, "TubeKit_Previous", WristMenuRules.Previous, () => Safe.Run(null, "the wrist menu's Previous", onPrev));
            var ct = NewRect("TubeKit_Counter", row);
            var t = ct.gameObject.AddComponent<TextMeshProUGUI>();
            // the buttons' own text: their font and color, and their size once they are shown (SyncCounter), on one line
            var like = s.ButtonTemplate.GetComponentInChildren<TMP_Text>(true);
            if (like != null) { t.font = like.font; t.color = like.color; t.fontSize = like.enableAutoSizing ? System.Math.Max(like.fontSize, like.fontSizeMin) : like.fontSize; }
            else { if (s.Font != null) t.font = s.Font; t.color = Color.white; }
            t.enableAutoSizing = false;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.overflowMode = TextOverflowModes.Overflow;
            t.alignment = TextAlignmentOptions.Center;
            t.raycastTarget = false;
            ct.gameObject.AddComponent<LayoutElement>().flexibleWidth = 0f;
            counter = t;
            next = CopyButton(s, row, "TubeKit_Next", WristMenuRules.Next, () => Safe.Run(null, "the wrist menu's Next", onNext));
            // the buttons share what the counter leaves: they get narrower, the counter never smaller (our copies only)
            foreach (var b in new[] { back, prev, next })
            {
                if (b == null) continue;
                var le = b.GetComponent<LayoutElement>() ?? b.gameObject.AddComponent<LayoutElement>();
                le.minWidth = 0f;
                le.preferredWidth = 0f;
                le.flexibleWidth = 1f;
            }
            return row;
        }

        /// <summary>
        /// the counter as large as the paging buttons' text drawn now (a button's text may size itself), in a slot as wide
        /// as "10/10" at that size
        /// </summary>
        internal static void SyncCounter(TMP_Text counter, Component button)
        {
            if (counter == null) return;
            var like = button != null ? button.GetComponentInChildren<TMP_Text>(true) : null;
            if (like != null)
            {
                if (like.gameObject.activeInHierarchy) like.ForceMeshUpdate();
                // never smaller than the game button's own text (a narrower button may size its text down)
                if (like.fontSize > counter.fontSize) counter.fontSize = like.fontSize;
            }
            var le = counter.GetComponent<LayoutElement>();
            if (le == null) return;
            float width = counter.GetPreferredValues(WristMenuRules.WidestCounter).x + counter.fontSize;
            le.minWidth = le.preferredWidth = width;
        }

        /// <summary>
        /// builds TubeKit's tab and page in a handler. late: the handler started already, so the page is hidden at once.
        /// Throws on a failure: nothing of TubeKit stays in the handler then
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static Screen Attach(Handler h, bool late)
        {
            var pages = PagesOf(h);
            var scene = ScenePageOf(h);
            var tabTemplate = TabTemplate(h);
            var buttonTemplate = ButtonTemplate(scene);
            var ctrl = ControllerOf(h);
            string missing = pages == null ? "no page list" : scene == null ? "no Game page" : tabTemplate == null ? "no Game tab of the game's own"
                : buttonTemplate == null ? "no button of the game's own on its Game page" : ctrl == null ? "no linked item page" : null;
            if (missing != null)
            {
                KitLog.WarningOnce("wrist-missing:" + missing, $"TubeKit adds no RETUBED tab to the wrist menu at {PathOf(h.transform)}: it has {missing}.");
                return null;
            }
            var s = new Screen
            {
                Handler = h, ButtonTemplate = buttonTemplate, Late = late,
                LabelPrefab = fLabelPrefab.GetValue(ctrl) as GameObject, FloatIntPrefab = fFloatIntPrefab.GetValue(ctrl) as GameObject,
                ArrayPrefab = fArrayPrefab.GetValue(ctrl) as GameObject,
            };
            s.Font = (tabTemplate.GetComponentInChildren<TMP_Text>(true) ?? buttonTemplate.GetComponentInChildren<TMP_Text>(true))?.font;
            var taken = new List<int>();
            foreach (var o in pages) if (o is WristMenuPage p && p != null) taken.Add((int)p.State);
            foreach (var b in TabsOf(h)) taken.Add(StateOf(b));
            s.State = WristMenuRules.PickState(taken);

            GameObject pageObject = null, tab = null, tabRow = null;
            try
            {
                // the page: a new empty object beside the Game page, as large, off until the handler shows it
                var srt = (RectTransform)scene.transform;
                var prt = NewRect(WristMenuRules.PageName, srt.parent);
                pageObject = prt.gameObject;
                pageObject.SetActive(false);
                prt.anchorMin = srt.anchorMin;
                prt.anchorMax = srt.anchorMax;
                prt.pivot = srt.pivot;
                prt.sizeDelta = srt.sizeDelta;
                prt.anchoredPosition = srt.anchoredPosition;
                prt.localRotation = srt.localRotation;
                prt.localScale = Vector3.one;
                s.Page = pageObject.AddComponent<WristMenuPage>();
                s.Page.State = (State)s.State;
                s.Content = NewRect("TubeKit_Content", prt);
                Stretch(s.Content, 4f);
                var list = NewRect("TubeKit_List", s.Content);
                Stretch(list, 0f);
                Column(list, 4f);
                s.List = list.gameObject;
                s.ListControls = Controls(s, list, out _, out s.ListPrev, out s.ListCounter, out s.ListNext, false, null,
                                          () => { s.ListScreen--; Relayout(s); }, () => { s.ListScreen++; Relayout(s); });

                // the tab: a copy of the game's Game tab, its state set before anything can see it
                var copy = CopyQuiet(tabTemplate.gameObject, out var holder);
                tab = copy;
                copy.name = WristMenuRules.TabName;
                var stateButton = copy.GetComponent<WristMenuStateButton>();
                fTabState.SetValue(stateButton, Enum.ToObject(typeof(State), s.State));
                fTabHandler.SetValue(stateButton, h);
                var rb = copy.GetComponent<ReactiveButton>();
                if (rb != null) rb.OnClick = new UnityEvent();
                foreach (var c in copy.GetComponentsInChildren<Component>(true))
                    if (IsLocalization(c)) UnityEngine.Object.DestroyImmediate(c);
                SetText(copy, WristMenuRules.TabText);
                FitOwnLabel(copy);
                // never a child of the game's row: a row of TubeKit's own beside it (PlaceTab puts both in place)
                s.GameRow = tabTemplate.transform.parent as RectTransform;
                s.Row = NewRect(WristMenuRules.RowName, s.GameRow.parent);
                tabRow = s.Row.gameObject;
                copy.transform.SetParent(s.Row, false);
                copy.SetActive(tabTemplate.gameObject.activeSelf);
                UnityEngine.Object.Destroy(holder);
                s.Tab = copy;
                s.Row.gameObject.AddComponent<TubeKitWristTabKeeper>().Screen = s;

                pages.Add(s.Page);
            }
            catch (Exception)
            {
                if (pageObject != null) UnityEngine.Object.Destroy(pageObject);
                if (tab != null) UnityEngine.Object.Destroy(tab);
                if (tabRow != null) UnityEngine.Object.Destroy(tabRow);
                if (s.Page != null) pages.Remove(s.Page);
                throw;
            }
            screens.Add(s);
            AddBacking(s);
            PlaceTab(s, true);
            if (late && (int)h.CurrentState != s.State) s.Page.Hide(false);
            KitLog.Detail($"wrist menu: {PathOf(h.transform)} has the RETUBED tab (state {s.State}{(late ? ", built late" : "")}). {s.Measured}");
            SettingsHub.WristBook?.MenuOpened(h);
            Relayout(s);
            return s;
        }

        // ------------------------------------------------------------------------------------------------ the tab's place

        /// <summary>the corners of a rect in another rect's space, as a box</summary>
        static Box BoxIn(RectTransform r, RectTransform space)
        {
            var c = new Vector3[4];
            r.GetWorldCorners(c);
            float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
            foreach (var w in c)
            {
                var p = space.InverseTransformPoint(w);
                x0 = System.Math.Min(x0, p.x); y0 = System.Math.Min(y0, p.y); x1 = System.Math.Max(x1, p.x); y1 = System.Math.Max(y1, p.y);
            }
            return new Box(x0, y0, x1 - x0, y1 - y0);
        }

        /// <summary>true when t is under (or is) the given transform</summary>
        static bool Under(Transform t, Transform root) => t != null && root != null && (t == root || t.IsChildOf(root));

        /// <summary>the object would show when the menu is open: it and its parents up to the handler are on</summary>
        static bool WouldShow(Transform t, Transform root)
        {
            for (; t != null; t = t.parent)
            {
                if (!t.gameObject.activeSelf) return false;
                if (t == root) return true;
            }
            return true;
        }

        /// <summary>
        /// what TubeKit's tab must not cover, in the space of the game's tab row's parent: every tab of the handler (shown or
        /// not, any mod's) and the bar each sits in, and every picture and text of the menu that would show, outside the
        /// pages (their content comes and goes with the tabs) and outside the game's row and TubeKit's own row. Decoration
        /// does not count: a plate or shadow at least as large as the whole tab row, or a picture nearly see-through
        /// (TabRow.Decoration). A hidden tab and its bar count, where the game shows them in normal use
        /// </summary>
        static List<Box> Obstacles(Screen s, RectTransform space, List<string> names)
        {
            var list = new List<Box>();
            var rowBox = BoxIn(s.GameRow, space);
            foreach (var b in TabsOf(s.Handler))
            {
                if (b == null || b.gameObject == s.Tab) continue;
                list.Add(BoxIn((RectTransform)b.transform, space));
                names?.Add("tab " + TabLabel(b));
                var bar = b.transform.parent as RectTransform;
                if (bar != null && bar != s.GameRow && bar != s.Row && bar != space)
                {
                    list.Add(BoxIn(bar, space));
                    names?.Add("bar " + bar.name);
                }
            }
            foreach (var g in s.Handler.GetComponentsInChildren<Graphic>(true))
            {
                if (g == null || !g.enabled || !WouldShow(g.transform, s.Handler.transform)) continue;
                if (Under(g.transform, s.GameRow) || (s.Row != null && Under(g.transform, s.Row))) continue;
                if (g.GetComponentInParent<WristMenuPage>(true) != null) continue;
                var box = BoxIn(g.rectTransform, space);
                if (box.W <= 0.1f || box.H <= 0.1f || TabRow.Decoration(box, rowBox, g.color.a)) continue;
                list.Add(box);
                names?.Add(g.name);
            }
            return list;
        }

        /// <summary>
        /// puts TubeKit's tab beside the game's tab row, at the row's height and a game tab's size, in the first free slot
        /// to the right, then to the left, within the menu (TabRow.Find). The tab never joins the game's row, so the game's
        /// tabs keep their size and place. No free slot: no tab and one line. This is the one place to change when the
        /// owner chooses otherwise. first: the build's own placing, which writes the measurement
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void PlaceTab(Screen s, bool first)
        {
            if (s.Tab == null || s.GameRow == null || s.Row == null) return;
            var space = s.GameRow.parent as RectTransform;
            if (space == null) return;
            // a row in a scene just loaded may not be laid out yet (its tabs measure 0 x 0): the layout the next frame would
            // give it is computed now, which changes nothing the player sees
            if (s.GameRow.GetComponent<LayoutGroup>() != null && s.GameRow.gameObject.activeInHierarchy) LayoutRebuilder.ForceRebuildLayoutImmediate(s.GameRow);
            var row = BoxIn(s.GameRow, space);
            var group = s.GameRow.GetComponent<HorizontalOrVerticalLayoutGroup>();
            float gap = group != null ? System.Math.Max(0.5f, group.spacing) : 1f;
            var gameBoxes = new List<Box>();
            foreach (var b in TabsOf(s.Handler))
                if (b != null && b.transform.parent == s.GameRow && StateOf(b) < WristMenuRules.GameStates)
                    gameBoxes.Add(BoxIn((RectTransform)b.transform, space));
            s.RowSignature = Signature(s);
            if (!TabRow.LaidOut(gameBoxes))
            {
                // not "no room": the row has no sizes yet. The keeper places the tab once it has
                s.Pending = true;
                if (s.Tab.activeSelf) s.Tab.SetActive(false);
                KitLog.Detail($"wrist menu: the game's tab row {s.GameRow.name} is not laid out yet ({gameBoxes.Count} tab(s)); the RETUBED tab waits for it");
                if (first) s.Measured = $"game tab row {s.GameRow.name} {row} not laid out yet at the build";
                return;
            }
            bool wasPending = s.Pending;
            s.Pending = false;
            int gameTabs = gameBoxes.Count;
            float tabH = 0f, tabY = float.MaxValue;
            foreach (var tb in gameBoxes)
            {
                tabH = System.Math.Max(tabH, tb.H);
                tabY = System.Math.Min(tabY, tb.Y);
            }
            float padding = group != null ? group.padding.left + group.padding.right : 0f;
            float w = TabRow.NaturalWidth(row.W, System.Math.Max(1, gameTabs), group != null ? group.spacing : 0f, padding);
            float h = tabH > 0.1f ? tabH : row.H;
            float y = tabY < float.MaxValue ? tabY : row.Y;
            var menu = BoxIn((RectTransform)s.Handler.transform, space);
            var names = new List<string>();
            var obstacles = Obstacles(s, space, names);
            var sb = new StringBuilder();
            sb.Append($"game tab row {s.GameRow.name} {row} ({(group != null ? "layout group " + group.GetType().Name : "no layout group")}, {gameTabs} game tab(s), " +
                      $"spacing {gap:F1}), menu {menu.X:F1} to {menu.X + menu.W:F1}, RETUBED {w:F1} x {h:F1} at y {y:F1}, {obstacles.Count} obstacle(s) near it:");
            for (int i = 0; i < obstacles.Count; i++)
                if (obstacles[i].Y < y + h + 2f && obstacles[i].Y + obstacles[i].H > y - 2f) sb.Append($" [{names[i]} {obstacles[i]}]");
            if (TabRow.Find(row, w, h, y, gap, menu.X, menu.X + menu.W, obstacles, out var slot, out string side, out string why))
            {
                var rrt = s.Row;
                rrt.anchorMin = rrt.anchorMax = rrt.pivot = new Vector2(0.5f, 0.5f);
                rrt.sizeDelta = new Vector2(slot.W, slot.H);
                rrt.localPosition = new Vector3(slot.X + slot.W * 0.5f, slot.Y + slot.H * 0.5f, 0f);
                rrt.localRotation = Quaternion.identity;
                rrt.localScale = Vector3.one;
                var own = (RectTransform)s.Tab.transform;
                own.anchorMin = own.anchorMax = own.pivot = new Vector2(0.5f, 0.5f);
                own.sizeDelta = new Vector2(slot.W, slot.H);
                own.localPosition = Vector3.zero;
                own.localRotation = Quaternion.identity;
                own.localScale = Vector3.one;
                s.Band = side;
                s.TabLeftOut = null;
                sb.Append($", RETUBED to the {side} of the row at {slot}");
            }
            else
            {
                s.TabLeftOut = why;
                s.Tab.SetActive(false);
                sb.Append(", no room: " + why);
                KitLog.Warning("TubeKit leaves the RETUBED tab out of a wrist menu: " + why + ". Mod settings stay on the VendO and the Mods page.");
                TubeFeatures.WristMenu.SetUnavailable("the wrist menu has no free place for the RETUBED tab");
            }
            sb.Append(", ").Append(OwnLabelReport(s));
            sb.Append($", button template {PathOf(s.ButtonTemplate.transform)}");
            if (first || wasPending) s.Measured = sb.ToString();
            if (!first) KitLog.Info("wrist menu: TubeKit placed its RETUBED tab again (the row was laid out, its tabs changed, or something came to sit on it). " + sb);
            if (wasPending) Relayout(s);
        }

        /// <summary>the game's tabs as they measure now: when it changes, the tab is placed again</summary>
        internal static string Signature(Screen s)
        {
            var space = s.GameRow != null ? s.GameRow.parent as RectTransform : null;
            if (space == null) return "";
            var sb = new StringBuilder();
            foreach (var b in TabsOf(s.Handler))
                if (b != null && b.transform.parent == s.GameRow && StateOf(b) < WristMenuRules.GameStates)
                    sb.Append(BoxIn((RectTransform)b.transform, space)).Append(';');
            return sb.ToString();
        }

        /// <summary>
        /// the backing of TubeKit's tab: outside the game's row it stands over the world, so it gets a plate of its own, a
        /// copy of the row's picture and color sized to the tab, behind its text (the game's row is not touched)
        /// </summary>
        static void AddBacking(Screen s)
        {
            Image bar = s.GameRow.GetComponent<Image>();
            for (var t = s.GameRow.parent; bar == null && t != null && t != s.Handler.transform; t = t.parent) bar = t.GetComponent<Image>();
            var rt = NewRect("TubeKit_Backing", s.Tab.transform);
            rt.SetAsFirstSibling();
            Stretch(rt, 0f);
            var img = rt.gameObject.AddComponent<Image>();
            if (bar != null)
            {
                img.sprite = bar.sprite;
                img.type = bar.type;
                img.color = bar.color;
                img.pixelsPerUnitMultiplier = bar.pixelsPerUnitMultiplier;
            }
            else img.color = new Color(0f, 0f, 0f, 0.75f);
            img.raycastTarget = false;
        }

        static string TabLabel(Component c) => c.GetComponentInChildren<TMP_Text>(true)?.text ?? c.name;

        /// <summary>true when another tab, its bar, or a picture of the menu that is shown now overlaps TubeKit's tab</summary>
        internal static bool Overlapped(Screen s)
        {
            if (s.Tab == null || !s.Tab.activeInHierarchy || s.GameRow == null) return false;
            var space = s.GameRow.parent as RectTransform;
            if (space == null) return false;
            var own = BoxIn((RectTransform)s.Tab.transform, space);
            var boxes = new List<Box>();
            foreach (var b in TabsOf(s.Handler))
                if (b != null && b.gameObject != s.Tab && b.gameObject.activeInHierarchy) boxes.Add(BoxIn((RectTransform)b.transform, space));
            return TabRow.Overlapped(own, boxes);
        }

        // ------------------------------------------------------------------------------------------------ the list and the pages

        internal static void RequestRefresh()
        {
            // RETUBED draws the page: the buttons go to its menus (WristClient)
            if (WristClient.Active) { WristClient.RequestUpdate(); return; }
            if (refreshPosted) return;
            refreshPosted = true;
            Host.Post(() =>
            {
                refreshPosted = false;
                Safe.Run(null, "refreshing the wrist menus", () => { foreach (var s in Screens) Relayout(s); });
            });
        }

        /// <summary>the list's entries in order: the buttons that show here, then the settings pages with rows</summary>
        static List<object> Entries(Screen s)
        {
            var list = new List<object>();
            int place = Places.Now();
            foreach (var b in WristButtonHub.Ordered())
                if (WristButtonHub.Wanted(b, place)) list.Add(b);
            var views = new List<View>(s.Views.Values);
            views.Sort((a, b) => SettingsHub.Compare(a.Page, b.Page));
            foreach (var v in views)
                if (!v.Hidden && v.Entry != null && v.Rows.Count > 0) list.Add(v.Page);
            return list;
        }

        /// <summary>shows the list's current screen, the tab when something is on it, and the page shown</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Relayout(Screen s)
        {
            if (s.Handler == null || s.Page == null) return;
            var entries = Entries(s);
            // buttons that show here get their entry now
            foreach (var o in entries)
                if (o is WristButton b && !s.Buttons.ContainsKey(b))
                {
                    var btn = b;
                    s.Buttons[b] = CopyButton(s, s.List.transform, "TubeKit_Entry " + b.Definition.Id, b.Definition.Name,
                                              () => WristButtonHub.Press(s, btn));
                }
            s.Shown.Clear();
            s.Shown.AddRange(entries);
            s.ListScreen = WristMenuRules.ClampScreen(s.ListScreen, entries.Count);
            WristMenuRules.Slice(entries.Count, s.ListScreen, out int first, out int count);
            var on = new HashSet<Component>();
            for (int i = 0; i < entries.Count; i++)
            {
                var c = EntryOf(s, entries[i]);
                if (c == null) continue;
                c.transform.SetSiblingIndex(i);
                if (i >= first && i < first + count) on.Add(c);
            }
            foreach (var kv in s.Buttons) if (kv.Value != null) kv.Value.gameObject.SetActive(on.Contains(kv.Value));
            foreach (var v in s.Views.Values) if (v.Entry != null) v.Entry.gameObject.SetActive(on.Contains(v.Entry));
            int screensN = WristMenuRules.Screens(entries.Count);
            s.ListControls.SetAsLastSibling();
            s.ListControls.gameObject.SetActive(screensN > 1);
            s.ListCounter.text = WristMenuRules.ScreenText(s.ListScreen, screensN);
            if (screensN > 1) SyncCounter(s.ListCounter, s.ListPrev);
            ConfiguRMenus.Dim(s.ListPrev, s.ListScreen > 0);
            ConfiguRMenus.Dim(s.ListNext, s.ListScreen < screensN - 1);
            int pagesShown = 0, buttonsShown = 0;
            foreach (var o in entries) if (o is SettingsPage) pagesShown++; else buttonsShown++;
            if (s.Current != null && (s.Current.Hidden || !entries.Contains(s.Current.Page))) s.Current = null;
            s.List.SetActive(s.Current == null);
            foreach (var v in s.Views.Values) if (v.Root != null) v.Root.SetActive(v == s.Current);
            if (s.Current != null) ShowRows(s, s.Current);
            bool tab = WristMenuRules.TabShows(pagesShown, buttonsShown) && s.TabLeftOut == null && !s.Pending;
            if (s.Tab != null && s.Tab.activeSelf != tab)
            {
                s.Tab.SetActive(tab);
                if (!tab && (int)s.Handler.CurrentState == s.State) s.Handler.CurrentState = State.Scene;
            }
        }

        static Component EntryOf(Screen s, object o)
        {
            if (o is WristButton b) return s.Buttons.TryGetValue(b, out var c) ? c : null;
            if (o is SettingsPage p) return s.Views.TryGetValue(p, out var v) ? v.Entry : null;
            return null;
        }

        /// <summary>shows a settings page's rows on the wrist (null: the list)</summary>
        internal static void Show(Screen s, View v)
        {
            s.Current = v;
            if (v != null) v.Screen = 0;
            Relayout(s);
        }

        /// <summary>the room the rows have on a page: the content's height less the title, the controls, and the spacing</summary>
        static float RowRoom(Screen s, View v)
        {
            float room = s.Content.rect.height;
            var title = v.Root.transform.childCount > 0 ? v.Root.transform.GetChild(0) as RectTransform : null;
            if (title != null) room -= title.rect.height + 4f;
            room -= ((RectTransform)v.Controls).rect.height + 4f;
            return room;
        }

        /// <summary>a settings page's current screen of rows, and its controls</summary>
        static void ShowRows(Screen s, View v)
        {
            var heights = new List<float>();
            var shown = new List<bool>();
            foreach (var r in v.Rows)
            {
                heights.Add(r != null ? ((RectTransform)r.transform).rect.height : 0f);
                // a row of TubeKit's own pages shown only sometimes (SettingsRow.ShownWhen) takes no room while hidden
                bool on = r != null && (r.Row == null || r.Row.ShownWhenSays());
                shown.Add(on);
                if (r != null) r.ShownNow = on;
            }
            var starts = WristMenuRules.RowScreens(heights, shown, RowRoom(s, v), 4f);
            v.Screen = System.Math.Max(0, System.Math.Min(v.Screen, starts.Count - 1));
            int from = starts[v.Screen], to = v.Screen + 1 < starts.Count ? starts[v.Screen + 1] : v.Rows.Count;
            for (int i = 0; i < v.Rows.Count; i++)
                if (v.Rows[i] != null) v.Rows[i].gameObject.SetActive(shown[i] && i >= from && i < to);
            v.Controls.SetAsLastSibling();
            bool paged = starts.Count > 1;
            v.PrevButton.gameObject.SetActive(paged);
            v.NextButton.gameObject.SetActive(paged);
            v.Counter.gameObject.SetActive(paged);
            v.Counter.text = WristMenuRules.ScreenText(v.Screen, starts.Count);
            if (paged) SyncCounter(v.Counter, v.PrevButton);
            ConfiguRMenus.Dim(v.PrevButton, v.Screen > 0);
            ConfiguRMenus.Dim(v.NextButton, v.Screen < starts.Count - 1);
        }

        // ------------------------------------------------------------------------------------------------ IMenuOps

        public bool Alive(object menu) => menu is MonoBehaviour b && b != null && ScreenOf(b) != null;

        public bool Wanted(SettingsPage page) => page.OnWristMenu && page.Mod.Status.State != FeatureState.Off;

        public IList<SettingsRow> RowsOf(SettingsPage page) => page.RowList;

        public object AddTab(object menu, SettingsPage page) => AddView((Handler)menu, page);

        [MethodImpl(MethodImplOptions.NoInlining)]
        static object AddView(Handler h, SettingsPage page)
        {
            var s = ScreenOf(h) ?? throw new InvalidOperationException("the wrist menu has no RETUBED page");
            var v = new View { Page = page };
            var root = NewRect("TubeKit_Settings " + page.Key, s.Content);
            Stretch(root, 0f);
            Column(root, 4f);
            v.Root = root.gameObject;
            v.Root.SetActive(false);
            if (s.LabelPrefab != null)
            {
                var title = UnityEngine.Object.Instantiate(s.LabelPrefab, root, false);
                title.name = "TubeKit_Title";
                title.GetComponentInChildren<TMP_Text>(true).text = page.Title;
            }
            v.Controls = Controls(s, root, out v.BackButton, out v.PrevButton, out v.Counter, out v.NextButton, true,
                                  () => Show(s, null), () => { v.Screen--; ShowRows(s, v); }, () => { v.Screen++; ShowRows(s, v); });
            v.Entry = CopyButton(s, s.List.transform, "TubeKit_Entry " + page.Key, page.Title, () => Show(s, v));
            s.Views[page] = v;
            return v.Entry;
        }

        public object AddRow(object menu, SettingsPage page, SettingsRow row)
        {
            bool was = SettingsHub.Refreshing;
            SettingsHub.Refreshing = true;
            try { return AddRowTo((Handler)menu, page, row); }
            finally { SettingsHub.Refreshing = was; }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static object AddRowTo(Handler h, SettingsPage page, SettingsRow row)
        {
            var s = ScreenOf(h) ?? throw new InvalidOperationException("the wrist menu has no RETUBED page");
            if (!s.Views.TryGetValue(page, out var v)) throw new InvalidOperationException("the page has no screen on the wrist menu");
            var kind = WristMenuRules.FieldOf((int)row.Look);
            GameObject go;
            TubeKitWristRow w;
            switch (kind)
            {
                case WristField.Options:
                case WristField.Steps:
                {
                    var prefab = kind == WristField.Options ? s.ArrayPrefab : s.FloatIntPrefab;
                    if (prefab == null) throw new InvalidOperationException("the wrist menu has no field to copy");
                    go = UnityEngine.Object.Instantiate(prefab, v.Root.transform, false);
                    w = go.AddComponent<TubeKitWristRow>();
                    if (kind == WristField.Options)
                    {
                        w.Field = go.GetComponent<LinkedObjectMenuField_FloatIntArray>();
                        w.ValueText = TubeKitWristRow.ArrayValue.GetValue(w.Field) as TMP_Text;
                    }
                    else
                    {
                        w.Field = go.GetComponent<LinkedObjectMenuField_FloatInt>();
                        w.ValueText = TubeKitWristRow.FloatIntValue.GetValue(w.Field) as TMP_Text;
                    }
                    if (w.Field == null) throw new InvalidOperationException("the wrist menu's field has no field component");
                    w.Link = new TubeKitWristLink { Owner = w };
                    break;
                }
                case WristField.Button:
                {
                    TubeKitWristRow holder = null;
                    var b = CopyButton(s, v.Root.transform, "TubeKit_Row", row.Label, () => holder?.Pressed());
                    go = b.gameObject;
                    w = holder = go.AddComponent<TubeKitWristRow>();
                    w.Field = b;
                    w.Text = go.GetComponentInChildren<TMP_Text>(true);
                    break;
                }
                default:
                {
                    if (s.LabelPrefab == null) throw new InvalidOperationException("the wrist menu has no label to copy");
                    go = UnityEngine.Object.Instantiate(s.LabelPrefab, v.Root.transform, false);
                    w = go.AddComponent<TubeKitWristRow>();
                    w.Text = go.GetComponentInChildren<TMP_Text>(true);
                    w.Field = w.Text;
                    if (w.Text != null) w.Text.text = row.Label;
                    break;
                }
            }
            go.name = "TubeKit_Row " + row.Label;
            w.Row = row;
            w.Kind = kind;
            v.Rows.Add(w);
            v.Controls.SetAsLastSibling();
            ConfiguRMenus.Dim(w, row.IsEnabledNow());
            // a row added to a page that is shown: its OnEnable ran before it knew its row
            if (go.activeInHierarchy) w.BindNow();
            return w;
        }

        public void Hide(object menu, SettingsPage page, object tab, IList<object> widgets)
        {
            var s = ScreenOf(menu as MonoBehaviour);
            if (s == null || !s.Views.TryGetValue(page, out var v)) return;
            v.Hidden = true;
            if (v.Entry != null) v.Entry.gameObject.SetActive(false);
            if (v.Root != null) v.Root.SetActive(false);
            if (s.Current == v) s.Current = null;
            Relayout(s);
        }

        public void Refresh(object menu, SettingsRow row, object widget)
        {
            if (!(widget is TubeKitWristRow w) || w == null) return;
            w.Refresh();
            // a row shown only sometimes that changed its mind: the page it is on is laid out again where it shows
            if (row.ShownWhen != null && row.ShownWhenSays() != w.ShownNow)
            {
                w.ShownNow = !w.ShownNow;
                var s = ScreenOf(menu as MonoBehaviour);
                if (s != null && s.Current != null && s.Current.Rows.Contains(w)) ShowRows(s, s.Current);
            }
        }

        public void Settle(object menu, bool late)
        {
            var s = ScreenOf(menu as MonoBehaviour);
            if (s != null) Relayout(s);
        }

        public void Failed(SettingsPage page, SettingsRow row, Exception e)
        {
            var inner = e is TargetInvocationException && e.InnerException != null ? e.InnerException : e;
            string why = inner.GetType().Name + ": " + inner.Message;
            if (row == null)
                page.Mod.Log.WarningOnce("tubekit-wrist-page:" + page.Key,
                    $"The settings page \"{page.Title}\" could not be added to the wrist menu ({why}). Its settings are on the VendO and the Mods page.");
            else
                page.Mod.Log.WarningOnce("tubekit-wrist-row:" + page.Key + ":" + row.Label,
                    $"The settings row \"{row.Label}\" could not be added to the wrist menu ({why}). Its setting is on the VendO and the Mods page.");
            page.Mod.Log.Debug(inner.ToString());
        }

        // ------------------------------------------------------------------------------------------------ the report

        /// <summary>what TubeKit measured of every wrist menu in the scene, for the self-test's log, one line each</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static string Report()
        {
            var sb = new StringBuilder();
            sb.Append($"scene {TubeGame.CurrentScene?.ToString() ?? "unknown"}, place {WristMenuRules.PlaceName(Places.Now())}");
            var live = LiveHandler();
            foreach (var m in UnityEngine.Object.FindObjectsByType<WristMenuManager>(FindObjectsInactive.Include, FindObjectsSortMode.InstanceID))
            {
                var open = fOpen.GetValue(m) as GameObject;
                var h = open != null ? open.GetComponentInChildren<Handler>(true) : null;
                sb.Append($"\nmanager {PathOf(m.transform)}: active {m.isActiveAndEnabled}, open menu {(open != null ? PathOf(open.transform) : "none")}, handler {(h != null ? PathOf(h.transform) : "none")}");
            }
            foreach (var h in UnityEngine.Object.FindObjectsByType<Handler>(FindObjectsInactive.Include, FindObjectsSortMode.InstanceID))
            {
                var s = ScreenOf(h);
                var states = new List<string>();
                foreach (var o in PagesOf(h)) if (o is WristMenuPage p && p != null) states.Add(((int)p.State).ToString(System.Globalization.CultureInfo.InvariantCulture) + (p.gameObject.activeSelf ? "*" : ""));
                sb.Append($"\nhandler {PathOf(h.transform)}{(h == live ? " (live)" : "")}: active {h.isActiveAndEnabled}, state {(int)h.CurrentState}, pages [{string.Join(" ", states.ToArray())}]");
                foreach (var b in TabsOf(h))
                    sb.Append($"\n  tab '{TabLabel(b)}' state {StateOf(b)} {(b.gameObject.activeInHierarchy ? "shown" : "off")} at {PathOf(b.transform)}");
                if (s != null) WristTabFit.Describe(s, sb);
                if (s != null) sb.Append($"\n  TubeKit: state {s.State}{(s.Late ? ", built late" : "")}, {s.Measured}{(s.TabLeftOut != null ? ", left out" : "")}, {s.Shown.Count} entries");
                else sb.Append("\n  TubeKit: not built in this handler");
                var scene = ScenePageOf(h);
                if (scene != null && fSceneButtons.GetValue(scene) is IList groups)
                    foreach (var g in groups)
                    {
                        if (g == null) continue;
                        var t = g.GetType();
                        var go = t.GetField("Buttons")?.GetValue(g) as GameObject;
                        string mode = "unknown";
                        try
                        {
                            var r = t.GetField("GameMode")?.GetValue(g);
                            var asset = r?.GetType().GetMethod("GetAsset", Type.EmptyTypes)?.Invoke(r, null) as UnityEngine.Object;
                            mode = asset != null ? asset.name : "none";
                        }
                        catch (Exception) { }
                        var names = new List<string>();
                        if (go != null) foreach (var rb in go.GetComponentsInChildren<ReactiveButton>(true)) names.Add(TabLabel(rb));
                        sb.Append($"\n  Game page group {mode}: {(go != null && go.activeSelf ? "shown" : "off")}, buttons [{string.Join(", ", names.ToArray())}]");
                    }
            }
            return sb.ToString();
        }

        /// <summary>the handler of the live wrist menu: the one of an active manager's open menu, else any shown one</summary>
        internal static Handler LiveHandler()
        {
            Handler any = null;
            foreach (var m in UnityEngine.Object.FindObjectsByType<WristMenuManager>(FindObjectsInactive.Exclude, FindObjectsSortMode.InstanceID))
            {
                if (m == null || !m.isActiveAndEnabled) continue;
                var open = fOpen.GetValue(m) as GameObject;
                var h = open != null ? open.GetComponentInChildren<Handler>(true) : null;
                if (h != null) return h;
            }
            foreach (var h in UnityEngine.Object.FindObjectsByType<Handler>(FindObjectsInactive.Include, FindObjectsSortMode.InstanceID))
                if (h != null && (any == null || h.isActiveAndEnabled)) any = h;
            return any;
        }

        /// <summary>the live manager of a handler</summary>
        internal static WristMenuManager ManagerOf(Handler h)
        {
            foreach (var m in UnityEngine.Object.FindObjectsByType<WristMenuManager>(FindObjectsInactive.Include, FindObjectsSortMode.InstanceID))
            {
                var open = fOpen.GetValue(m) as GameObject;
                if (open != null && h != null && h.transform.IsChildOf(open.transform)) return m;
            }
            return null;
        }
    }

    /// <summary>
    /// on TubeKit's holder beside the game's tab row: places the RETUBED tab, and only it, once the row is laid out, again
    /// when the game's tabs measure differently, and when something comes to sit on it
    /// </summary>
    internal sealed class TubeKitWristTabKeeper : MonoBehaviour
    {
        internal WristMenus.Screen Screen;
        float next;

        void OnEnable() => next = 0f;

        void LateUpdate()
        {
            if (Time.unscaledTime < next || Screen == null) return;
            next = Time.unscaledTime + WristMenuRules.KeepEverySeconds;
            // the labels of a crowded row first: fitting them changes no tab's rect, so the placing below is not disturbed
            try { WristTabFit.Keep(Screen); }
            catch (Exception e) { KitLog.WarningOnce("wrist-fit", "TubeKit could not fit the wrist menu's tab labels: " + e.Message); }
            try
            {
                if (Screen.Pending || WristMenus.Signature(Screen) != Screen.RowSignature || WristMenus.Overlapped(Screen))
                    WristMenus.PlaceTab(Screen, false);
            }
            catch (Exception e) { KitLog.WarningOnce("wrist-keep", "TubeKit could not keep its RETUBED tab in place beside the game's tabs: " + e.Message); }
        }
    }
}
