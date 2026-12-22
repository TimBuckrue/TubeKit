// The mods' buttons on the VendO's main page. Each button is one of the game's own apps (the base App component, not a
// subclass) on a TubeKit object under the VendO's app container, one per VendO. The game then builds the button from its
// own launcher prefab, with its color, picture, sounds, and place in the main page's grid, and hides it with its own
// unlock rule. A press is caught before the VendO opens the app, and runs the button's action instead.
//
// Measured in the game (v200596, the probe of 2026-12-16): the main page is a scroll view (VScrollView, a ScrollRect,
// Viewport with a Mask, Content with a GridLayoutGroup of three 144 x 36 cells and a ContentSizeFitter), so a page with
// more buttons than it shows scrolls by itself. The game's pictures are 1024 x 256 with the app's name drawn in them.
// The Hub's onboarding VendO has no main page. A launcher click reaches VendOS.NavigateAppState through
// VendOSHome.LaunchApp, and a prefix there sees it. The item spawner builds its folder list in one frame.
//
// Game members used (v200596): Footlong.VendOS.VendOS (private ScrapeApps, Start, _appContainer, _allApps, _unlockedApps,
// _homeApp, NavigateAppState, NavigateHome, AllApps, CurrentApp, CurrentAppState, InHubMode, Vendo), App (private
// _appName, _appColor, _appIcon, _disabledByDefault, VendOS's internal setter, Init, Unlocked), Home.VendOSHome
// (private _appLauncher, _appGrid, _launchers), Home.AppLauncher (AppLogo, App, Initialize), ConfiguR.ConfiguR
// (SettingsAppState, ApplyState, RETUBED's PortInitialized and PortCurrentTab), ItemSpawner.ItemSpawner
// (ArmoryAppState, private _currentDirectoryProvider and _loading), ItemSpawnerFolderProvider (private
// _createdDirectoryMappings, Initialize), Footlong.Vendo.SpawnPosition, Singleton<Facility>.
//
// Every patch body and every call into mod code runs in a guard. Nothing of a button is saved: the app's name starts
// "tubekit:", which no CHIP holds.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using Footlong.Content;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using ConfiguRApp = Footlong.VendOS.ConfiguR.ConfiguR;
using FolderProvider = Footlong.VendOS.ItemSpawner.ItemSpawnerFolderProvider;
using GameApp = Footlong.VendOS.App;
using HomeApp = Footlong.VendOS.Home.VendOSHome;
using IDirectory = Footlong.VendOS.ItemSpawner.IItemSpawnerDirectory;
using Launcher = Footlong.VendOS.Home.AppLauncher;
using SpawnerApp = Footlong.VendOS.ItemSpawner.ItemSpawner;
using VendOSApp = Footlong.VendOS.VendOS;

namespace TubeKit.Backend
{
    internal static class VendoHome
    {
        internal const string HarmonyId = TubeKitInfo.Guid + "/vendo-home";
        const BindingFlags Inst = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
        const string NameObject = "TubeKit Name";

        static FieldInfo fContainer, fAllApps, fUnlocked, fHomeApp, fAppName, fAppColor, fAppIcon, fDisabled, fPrefab, fGrid,
                         fLaunchers, fProvider, fLoading, fMappings;
        static MethodInfo mVendOSSet;
        static PropertyInfo pPortInit, pPortTab;
        static bool booted;
        static string problem;

        internal sealed class Screen
        {
            internal VendOSApp V;
            internal HomeApp Home;
            internal Transform Container;
            internal int Place;
            internal bool Started;
            internal readonly Dictionary<VendoButton, GameApp> Apps = new Dictionary<VendoButton, GameApp>();
        }

        static readonly object gate = new object();
        static readonly List<VendoButton> all = new List<VendoButton>();
        static readonly List<Screen> screens = new List<Screen>();
        static readonly Dictionary<GameApp, KeyValuePair<Screen, VendoButton>> byApp = new Dictionary<GameApp, KeyValuePair<Screen, VendoButton>>();
        static readonly Dictionary<VendoButton, Sprite> pictures = new Dictionary<VendoButton, Sprite>();
        static readonly HashSet<VendoButton> picturesTried = new HashSet<VendoButton>();
        static readonly Dictionary<VendoButton, string> logged = new Dictionary<VendoButton, string>();
        static readonly Dictionary<VendoButton, VendoButtonPress> lastPress = new Dictionary<VendoButton, VendoButtonPress>();
        static long seq;
        static bool refreshPosted;
        static FolderProvider ownProvider;
        static int ownProviderInit = -1;

        /// <summary>true while the self-test clicks a button: its press says FromSelfTest</summary>
        internal static bool PressFromSelfTest;

        // ------------------------------------------------------------------------------------------------ start

        /// <summary>null while the buttons work, else why not (every button's status says it)</summary>
        internal static string Problem()
        {
            if (booted) return problem;
            var f = TubeFeatures.Vendo;
            if (f.State == FeatureState.Unavailable || f.State == FeatureState.Off) return "TubeKit's VendO module is unavailable: " + VendoBackend.Plain(f.Reason);
            return null;
        }

        /// <summary>from VendoBoot, once the module works: checks the members, patches, and shows the buttons added so far</summary>
        internal static void Boot()
        {
            string missing;
            try { missing = Probe(); }
            catch (Exception e) { missing = e.GetType().Name + ": " + e.Message; }
            if (missing == null)
            {
                var h = new HarmonyLib.Harmony(HarmonyId);
                try { Patch(h); }
                catch (Exception e)
                {
                    try { h.UnpatchSelf(); } catch (Exception) { }
                    var inner = e is TargetInvocationException && e.InnerException != null ? e.InnerException : e;
                    missing = inner.GetType().Name + ": " + inner.Message;
                    KitLog.Debug(inner.ToString());
                }
            }
            booted = true;
            if (missing != null)
            {
                problem = "this game build's VendO main page is not as TubeKit knows it (" + missing + ")";
                KitLog.Warning("TubeKit's VendO buttons are off: " + problem + ". Mods cannot add buttons to the VendO's main page.");
            }
            else
            {
                problem = null;
                Lifecycle.SceneLoaded += _ => RequestRefresh();
            }
            RequestRefresh();
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static string Probe()
        {
            var v = typeof(VendOSApp);
            var a = typeof(GameApp);
            var home = typeof(HomeApp);
            fContainer = v.GetField("_appContainer", Inst);
            fAllApps = v.GetField("_allApps", Inst);
            fUnlocked = v.GetField("_unlockedApps", Inst);
            fHomeApp = v.GetField("_homeApp", Inst);
            fAppName = a.GetField("_appName", Inst);
            fAppColor = a.GetField("_appColor", Inst);
            fAppIcon = a.GetField("_appIcon", Inst);
            fDisabled = a.GetField("_disabledByDefault", Inst);
            fPrefab = home.GetField("_appLauncher", Inst);
            fGrid = home.GetField("_appGrid", Inst);
            fLaunchers = home.GetField("_launchers", Inst);
            fProvider = typeof(SpawnerApp).GetField("_currentDirectoryProvider", Inst);
            fLoading = typeof(SpawnerApp).GetField("_loading", Inst);
            fMappings = typeof(FolderProvider).GetField("_createdDirectoryMappings", Inst);
            mVendOSSet = a.GetProperty("VendOS", Inst)?.GetSetMethod(true);
            pPortInit = typeof(ConfiguRApp).GetProperty("PortInitialized", BindingFlags.Public | BindingFlags.Instance);
            pPortTab = typeof(ConfiguRApp).GetProperty("PortCurrentTab", BindingFlags.Public | BindingFlags.Instance);
            var checks = new (string name, object member)[]
            {
                ("VendOS.ScrapeApps", v.GetMethod("ScrapeApps", Inst)), ("VendOS.Start", v.GetMethod("Start", Inst)),
                ("VendOS.NavigateAppState", v.GetMethod("NavigateAppState", Inst)),
                ("VendOS._appContainer", fContainer), ("VendOS._allApps", fAllApps), ("VendOS._unlockedApps", fUnlocked),
                ("VendOS._homeApp", fHomeApp), ("App._appName", fAppName), ("App._appColor", fAppColor), ("App._appIcon", fAppIcon),
                ("App._disabledByDefault", fDisabled), ("App.VendOS", mVendOSSet), ("VendOSHome._appLauncher", fPrefab),
                ("VendOSHome._appGrid", fGrid), ("VendOSHome._launchers", fLaunchers),
                ("ItemSpawner._currentDirectoryProvider", fProvider), ("ItemSpawner._loading", fLoading),
                ("ItemSpawnerFolderProvider._createdDirectoryMappings", fMappings),
            };
            foreach (var (name, member) in checks)
                if (member == null) return name + " is missing";
            if (!typeof(IList).IsAssignableFrom(fAllApps.FieldType)) return "VendOS._allApps is not a list";
            if (!typeof(IDictionary).IsAssignableFrom(fLaunchers.FieldType)) return "VendOSHome._launchers is not a dictionary";
            if (!typeof(IDictionary).IsAssignableFrom(fMappings.FieldType)) return "ItemSpawnerFolderProvider._createdDirectoryMappings is not a dictionary";
            _ = typeof(ConfiguRApp.SettingsAppState);
            _ = typeof(SpawnerApp.ArmoryAppState);
            _ = typeof(Footlong.Singleton<Footlong.Facility>);
            return null;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void Patch(HarmonyLib.Harmony h)
        {
            var v = typeof(VendOSApp);
            h.Patch(v.GetMethod("ScrapeApps", Inst), prefix: new HarmonyLib.HarmonyMethod(typeof(VendoHome), nameof(BeforeScrape)));
            h.Patch(v.GetMethod("Start", Inst), postfix: new HarmonyLib.HarmonyMethod(typeof(VendoHome), nameof(AfterStart)));
            h.Patch(v.GetMethod("NavigateAppState", Inst), prefix: new HarmonyLib.HarmonyMethod(typeof(VendoHome), nameof(BeforeNavigate)));
        }

        // ------------------------------------------------------------------------------------------------ registrations

        internal static VendoButton Add(ModVendo owner, VendoButtonDefinition definition)
        {
            VendoButton b;
            lock (gate)
            {
                foreach (var x in all)
                    if (x.Owner == owner && x.Definition.Id == definition.Id) return x;
                b = new VendoButton(owner, definition.Copy(), ++seq);
                all.Add(b);
            }
            UpdateStatus(b);
            RequestRefresh();
            return b;
        }

        internal static VendoButton[] Of(ModVendo owner)
        {
            lock (gate) return all.FindAll(x => x.Owner == owner).ToArray();
        }

        static VendoButton[] Ordered()
        {
            VendoButton[] list;
            lock (gate) list = all.ToArray();
            Array.Sort(list, (x, y) => VendoHomeRules.Compare(x.Definition.Order, x.Seq, y.Definition.Order, y.Seq));
            return list;
        }

        /// <summary>shows, hides, and adds buttons at the next frame (once, however many calls come in a frame)</summary>
        internal static void RequestRefresh()
        {
            lock (gate)
            {
                if (refreshPosted) return;
                refreshPosted = true;
            }
            Host.Post(() =>
            {
                lock (gate) refreshPosted = false;
                Safe.Run(null, "refreshing the mods' VendO buttons", RefreshNow);
            });
        }

        static void RefreshNow()
        {
            var buttons = Ordered();
            if (Problem() == null && booted) RefreshScreens(buttons);
            foreach (var b in buttons) UpdateStatus(b);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void RefreshScreens(VendoButton[] buttons)
        {
            screens.RemoveAll(s => s.V == null);
            var dead = new List<GameApp>();
            foreach (var kv in byApp) if (kv.Key == null) dead.Add(kv.Key);
            foreach (var k in dead) byApp.Remove(k);
            // VendOs that started before a refresh could see them: the buttons are added the late way
            foreach (var v in UnityEngine.Object.FindObjectsByType<VendOSApp>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (v != null && ScreenOf(v) == null && v.AllApps.Count > 0) Attach(v, true);
            foreach (var s in screens)
            {
                if (!s.Started && s.V.AllApps.Count > 0) s.Started = true;
                if (!s.Started) continue;
                foreach (var b in buttons)
                {
                    if (!s.Apps.TryGetValue(b, out var app))
                    {
                        if (!Belongs(s, b)) continue;
                        app = AddLate(s, b);
                        if (app == null) continue;
                    }
                    Show(s, b, app);
                }
                Arrange(s);
            }
        }

        static Screen ScreenOf(VendOSApp v)
        {
            foreach (var s in screens) if (s.V == v) return s;
            return null;
        }

        // ------------------------------------------------------------------------------------------------ the patches

        /// <summary>before the VendO collects its apps: the buttons' apps join them, and the game builds their buttons</summary>
        static void BeforeScrape(VendOSApp __instance)
        {
            try
            {
                if (booted && problem == null && __instance != null && ScreenOf(__instance) == null) Attach(__instance, false);
            }
            catch (Exception e)
            {
                KitLog.WarningOnce("vendo-home-scrape", "TubeKit could not add the mods' buttons to a VendO: " + e.GetType().Name + ": " + e.Message);
                KitLog.Debug(e.ToString());
            }
        }

        /// <summary>after the VendO started: its buttons get their pictures or names and their order</summary>
        static void AfterStart(VendOSApp __instance)
        {
            try
            {
                var s = __instance != null ? ScreenOf(__instance) : null;
                if (s == null) return;
                s.Started = true;
                foreach (var kv in s.Apps) Show(s, kv.Key, kv.Value);
                Arrange(s);
            }
            catch (Exception e)
            {
                KitLog.WarningOnce("vendo-home-start", "TubeKit could not finish the mods' buttons on a VendO: " + e.GetType().Name + ": " + e.Message);
                KitLog.Debug(e.ToString());
            }
        }

        /// <summary>a press of a mod's button: its action runs, and the VendO does not open the (empty) app</summary>
        static bool BeforeNavigate(VendOSApp __instance, GameApp app)
        {
            try
            {
                if (app == null || !byApp.TryGetValue(app, out var hit)) return true;
                Press(hit.Key, hit.Value);
            }
            catch (Exception e)
            {
                KitLog.Error("A VendO button press failed: " + e.GetType().Name + ": " + e.Message);
                KitLog.Debug(e.ToString());
                return app == null || !byApp.ContainsKey(app);
            }
            return false;
        }

        // ------------------------------------------------------------------------------------------------ the apps

        static bool Onboarding(VendOSApp v)
        {
            var names = new List<string>();
            for (var t = v.transform; t != null; t = t.parent) names.Add(t.name);
            return VendoHomeRules.IsOnboarding(names);
        }

        static bool InFacilityRun()
        {
            try { return Footlong.Singleton<Footlong.Facility>.I != null && Footlong.Facility.Run != null; }
            catch (Exception) { return false; }
        }

        /// <summary>
        /// keeps a VendO's screen. late: the VendO started already, so the buttons are added as its main page adds the
        /// game's (at the next refresh). Else the apps are made now, before the VendO collects them
        /// </summary>
        static Screen Attach(VendOSApp v, bool late)
        {
            var home = fHomeApp.GetValue(v) as HomeApp;
            var container = fContainer.GetValue(v) as Transform;
            if (!VendoHomeRules.TakesButtons(home != null && container != null, Onboarding(v))) return null;
            var s = new Screen
            {
                V = v, Home = home, Container = container,
                Place = VendoHomeRules.PlaceOf(v.InHubMode, InFacilityRun()),
            };
            screens.Add(s);
            if (!late)
            {
                foreach (var b in Ordered())
                    if (Belongs(s, b)) MakeApp(s, b);
                // when Start stops early, the next refresh finishes the buttons
                RequestRefresh();
            }
            KitLog.Detail($"VendO buttons: the VendO at {PathOf(v.transform)} ({VendoHomeRules.PlaceName(s.Place)}) takes mod buttons, {s.Apps.Count} at its start");
            return s;
        }

        /// <summary>the button is made for this VendO: a good definition, and its places include the VendO's</summary>
        static bool Belongs(Screen s, VendoButton b)
        {
            var d = b.Definition;
            return VendoHomeRules.Check(d.Id, d.Name, d.Press != null, (int)d.ShowIn) == null && VendoHomeRules.ShowsIn((int)d.ShowIn, s.Place);
        }

        static GameApp MakeApp(Screen s, VendoButton b)
        {
            var go = new GameObject("TubeKit " + b.Mod.Guid + " " + b.Definition.Id, typeof(RectTransform));
            go.SetActive(false);
            go.layer = s.Container.gameObject.layer;
            var rt = (RectTransform)go.transform;
            rt.SetParent(s.Container, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            var app = go.AddComponent<GameApp>();
            fAppName.SetValue(app, VendoHomeRules.AppName(b.Mod.Guid, b.Definition.Id));
            fAppColor.SetValue(app, b.Definition.Color);
            fAppIcon.SetValue(app, PictureOf(b));
            fDisabled.SetValue(app, !Wanted(s, b));
            s.Apps[b] = app;
            byApp[app] = new KeyValuePair<Screen, VendoButton>(s, b);
            return app;
        }

        /// <summary>a button for a VendO that started already: what VendOS.Start and VendOSHome.Initialize do for the game's apps</summary>
        static GameApp AddLate(Screen s, VendoButton b)
        {
            var prefab = fPrefab.GetValue(s.Home) as Launcher;
            var grid = fGrid.GetValue(s.Home) as GridLayoutGroup;
            var launchers = fLaunchers.GetValue(s.Home) as IDictionary;
            var apps = fAllApps.GetValue(s.V) as IList;
            if (prefab == null || grid == null || launchers == null || apps == null) return null;
            var app = MakeApp(s, b);
            mVendOSSet.Invoke(app, new object[] { s.V });
            apps.Add(app);
            if (app.Unlocked)
            {
                app.Init();
                (fUnlocked.GetValue(s.V) as HashSet<GameApp>)?.Add(app);
            }
            var l = UnityEngine.Object.Instantiate(prefab, grid.transform);
            l.Initialize(s.Home);
            l.App = app;
            if (!app.Unlocked) l.gameObject.SetActive(false);
            launchers[app] = l;
            return app;
        }

        /// <summary>whether the button shows on this VendO now</summary>
        static bool Wanted(Screen s, VendoButton b)
        {
            var d = b.Definition;
            if (b.Mod.Status.State == FeatureState.Off || !Belongs(s, b)) return false;
            if (d.AvailableWhen != null && !Safe.Run(b.Mod.Log, $"the AvailableWhen of the VendO button {d.Name}", d.AvailableWhen, false)) return false;
            switch (d.Press)
            {
                case VendoButtonAction.SettingsAction _: return HasApp<ConfiguRApp>(s);
                case VendoButtonAction.FolderAction _:
                case VendoButtonAction.ItemAction _: return HasApp<SpawnerApp>(s);
            }
            return true;
        }

        static bool HasApp<T>(Screen s) where T : GameApp
        {
            if (s.V.AllApps.Count > 0)
            {
                foreach (var a in s.V.AllApps) if (a is T) return true;
                return false;
            }
            for (int i = 0; i < s.Container.childCount; i++)
                if (s.Container.GetChild(i).GetComponent<T>() != null) return true;
            return false;
        }

        static T Find<T>(VendOSApp v) where T : GameApp
        {
            foreach (var a in v.AllApps) if (a is T t) return t;
            return null;
        }

        internal static Launcher LauncherOf(Screen s, GameApp app)
        {
            var d = s?.Home != null ? fLaunchers.GetValue(s.Home) as IDictionary : null;
            return d != null && app != null && d.Contains(app) ? d[app] as Launcher : null;
        }

        /// <summary>shows or hides the button as Wanted says, through the game's own unlock rule, and draws it</summary>
        static void Show(Screen s, VendoButton b, GameApp app)
        {
            if (app == null) return;
            bool want = Wanted(s, b);
            fDisabled.SetValue(app, !want);
            var l = LauncherOf(s, app);
            if (l == null) return;
            if (l.gameObject.activeSelf != want) l.gameObject.SetActive(want);
            Draw(s, b, app, l);
        }

        /// <summary>the picture, or the name written in the VendO's own font when there is none</summary>
        static void Draw(Screen s, VendoButton b, GameApp app, Launcher l)
        {
            var sprite = PictureOf(b);
            if (sprite != null && app.AppIcon != sprite) fAppIcon.SetValue(app, sprite);
            var nameText = l.transform.Find(NameObject);
            if (sprite != null)
            {
                if (l.AppLogo != null)
                {
                    l.AppLogo.sprite = sprite;
                    l.AppLogo.enabled = true;
                }
                if (nameText != null) UnityEngine.Object.Destroy(nameText.gameObject);
                return;
            }
            if (l.AppLogo != null) l.AppLogo.enabled = false;
            if (nameText != null) return;
            var go = new GameObject(NameObject, typeof(RectTransform));
            go.layer = l.gameObject.layer;
            var rt = (RectTransform)go.transform;
            rt.SetParent(l.transform, false);
            var logo = l.AppLogo != null ? l.AppLogo.rectTransform : null;
            rt.anchorMin = logo != null ? logo.anchorMin : Vector2.zero;
            rt.anchorMax = logo != null ? logo.anchorMax : Vector2.one;
            rt.offsetMin = logo != null ? logo.offsetMin : new Vector2(4f, 4f);
            rt.offsetMax = logo != null ? logo.offsetMax : new Vector2(-4f, -4f);
            var t = go.AddComponent<TextMeshProUGUI>();
            var font = FontOf(s);
            if (font != null) t.font = font;
            t.text = b.Definition.Name;
            t.fontStyle = FontStyles.Bold;
            t.alignment = TextAlignmentOptions.Center;
            t.enableAutoSizing = true;
            t.fontSizeMin = 6f;
            t.fontSizeMax = 22f;
            t.color = Color.white;
            t.raycastTarget = false;
        }

        static TMP_FontAsset FontOf(Screen s)
        {
            foreach (var t in s.V.GetComponentsInChildren<TMP_Text>(true))
                if (t != null && t.font != null) return t.font;
            return null;
        }

        static Sprite PictureOf(VendoButton b)
        {
            if (b.Definition.Picture != null) return b.Definition.Picture;
            lock (gate)
                if (pictures.TryGetValue(b, out var have)) return have;
            if (string.IsNullOrEmpty(b.Definition.PictureFile)) return null;
            bool first;
            lock (gate) first = picturesTried.Add(b);
            if (!first) return null;
            var sprite = VendoIcons.FromFile(b.Definition.PictureFile, false, "button " + b.Definition.Id, out string why);
            if (sprite == null)
                b.Mod.Log.Warning($"The VendO button {b.Definition.Name} has no picture: {why}. It shows its name instead.");
            lock (gate) pictures[b] = sprite;
            return sprite;
        }

        /// <summary>the mods' buttons after the game's, by Order and then by the order they were added</summary>
        static void Arrange(Screen s)
        {
            foreach (var b in Ordered())
                if (s.Apps.TryGetValue(b, out var app))
                    LauncherOf(s, app)?.transform.SetAsLastSibling();
        }

        internal static int ShownIn(VendoButton b)
        {
            if (!Host.IsMainThread || !booted || problem != null) return 0;
            int n = 0;
            foreach (var s in screens)
            {
                if (s.V == null || !s.Apps.TryGetValue(b, out var app) || app == null) continue;
                var l = LauncherOf(s, app);
                if (l != null && l.gameObject.activeSelf) n++;
            }
            return n;
        }

        // ------------------------------------------------------------------------------------------------ statuses

        static void UpdateStatus(VendoButton b)
        {
            var d = b.Definition;
            string p = Problem();
            string bad = VendoHomeRules.Check(d.Id, d.Name, d.Press != null, (int)d.ShowIn);
            if (p != null || bad != null)
            {
                string why = p ?? bad;
                b.Status.SetUnavailable(why);
                bool first;
                lock (gate)
                {
                    first = !logged.TryGetValue(b, out var was) || was != why;
                    logged[b] = why;
                }
                if (first) b.Mod.Log.Warning($"The VendO button {d.Name ?? d.Id} is not shown: {why}.");
                return;
            }
            if (b.Mod.Status.State == FeatureState.Off) { b.Status.Set(FeatureState.Off, VendoBackend.Plain(b.Mod.Status.Reason)); return; }
            if (d.AvailableWhen != null && !Safe.Run(b.Mod.Log, $"the AvailableWhen of the VendO button {d.Name}", d.AvailableWhen, false))
            {
                b.Status.Set(FeatureState.Off, "its AvailableWhen returns false");
                return;
            }
            if (!booted) { b.Status.Set(FeatureState.Waiting, "TubeKit's VendO module has not started yet"); return; }
            b.Status.SetAvailable();
        }

        // ------------------------------------------------------------------------------------------------ presses

        static void Press(Screen s, VendoButton b)
        {
            b.Presses++;
            var vendo = s.V.Vendo;
            Transform where = vendo != null ? vendo.transform : s.V.transform;
            var spawn = vendo != null ? vendo.SpawnPosition : null;
            var press = new VendoButtonPress(b, where, spawn != null ? spawn.position : where.position, spawn != null ? spawn.rotation : where.rotation,
                                             (VendoButtonPlaces)s.Place, PressFromSelfTest, s);
            lock (gate) lastPress[b] = press;
            KitLog.Detail($"VendO buttons: {b.Definition.Name} pressed on the VendO at {PathOf(s.V.transform)}: it {b.Definition.Press.Describe()}");
            Act(press, b.Definition.Press);
            b.RaisePressed(press);
        }

        /// <summary>runs an action for a press: at once for code and home, as a routine on TubeKit's host for the others</summary>
        internal static void Act(VendoButtonPress press, VendoButtonAction action)
        {
            if (press == null) return;
            var s = press.Screen as Screen;
            var b = press.Button;
            if (s == null || s.V == null) { Finish(press, "the VendO is gone"); return; }
            string what = $"the VendO button {b.Definition.Name}";
            switch (action)
            {
                case VendoButtonAction.RunAction r:
                    bool ok = r.Code == null || Safe.Run(b.Mod.Log, what, () => r.Code(press));
                    Finish(press, ok ? null : "its code failed", quiet: true);
                    break;
                case VendoButtonAction.HomeAction _:
                    Finish(press, Safe.Run(b.Mod.Log, what + " going home", GoHome(s)) ? null : "the VendO did not go to its main page");
                    break;
                case VendoButtonAction.SettingsAction st:
                    Host.Run(Safe.Wrap(b.Mod.Log, what, OpenSettings(s, press, st.Page), e => Finish(press, "opening the settings page failed", quiet: true)));
                    break;
                case VendoButtonAction.FolderAction f:
                    Host.Run(Safe.Wrap(b.Mod.Log, what, OpenFolder(s, press, f.Folder), e => Finish(press, "opening the folder failed", quiet: true)));
                    break;
                case VendoButtonAction.ItemAction it:
                    Host.Run(Safe.Wrap(b.Mod.Log, what, OpenItem(s, press, it.Item), e => Finish(press, "opening the item failed", quiet: true)));
                    break;
                default:
                    Finish(press, "it has no press action");
                    break;
            }
        }

        static Action GoHome(Screen s) => () => s.V.NavigateHome();

        static void Finish(VendoButtonPress press, string why, bool quiet = false)
        {
            press.Outcome = why;
            press.Finished = true;
            if (why != null && !quiet) press.Button.Mod.Log.Warning($"The VendO button {press.Button.Definition.Name} did nothing: {why}.");
        }

        static IEnumerator OpenSettings(Screen s, VendoButtonPress press, SettingsPage page)
        {
            var v = s.V;
            var conf = Find<ConfiguRApp>(v);
            if (page == null) { Finish(press, "it names no settings page"); yield break; }
            if (conf == null) { Finish(press, "this VendO has no ConfiguR app"); yield break; }
            if (!TubeFeatures.Settings.IsAvailable) { Finish(press, "the mods' settings pages are unavailable: " + VendoBackend.Plain(TubeFeatures.Settings.Reason)); yield break; }
            var state = new ConfiguRApp.SettingsAppState(page.Key);
            v.NavigateAppState(conf, state);
            if (pPortInit == null) { Finish(press, null); yield break; }
            // the first open builds the app's pages over some frames and shows its first tab: the page's tab follows
            bool waited = false;
            float end = Time.realtimeSinceStartup + VendoHomeRules.ConfigureWaitSeconds;
            while (!(pPortInit.GetValue(conf) is bool init && init))
            {
                if (v == null || v.CurrentApp != conf) { Finish(press, null); yield break; }   // the player went elsewhere
                if (Time.realtimeSinceStartup > end) { Finish(press, $"the ConfiguR app did not finish building its pages in {VendoHomeRules.ConfigureWaitSeconds:F0} s"); yield break; }
                waited = true;
                yield return null;
            }
            if (waited && v.CurrentApp == conf && v.CurrentAppState == state) conf.ApplyState(state);
            yield return null;
            string tab = pPortTab?.GetValue(conf) as string;
            if (v != null && v.CurrentApp == conf && pPortTab != null && tab != page.Key)
                Finish(press, $"the ConfiguR app has no tab for the page {page.Title}");
            else Finish(press, null);
        }

        /// <summary>the item spawner's folder list, ready: the spawner is opened first when it has none yet</summary>
        static IEnumerator SpawnerReady(VendOSApp v, SpawnerApp sp, Action<object, string> done)
        {
            object prov = fProvider.GetValue(sp);
            if (prov == null || fLoading.GetValue(sp) is bool l0 && l0)
            {
                v.NavigateAppState(sp, null);
                float end = Time.realtimeSinceStartup + VendoHomeRules.SpawnerWaitSeconds;
                while ((prov = fProvider.GetValue(sp)) == null || fLoading.GetValue(sp) is bool l && l)
                {
                    if (v == null || v.CurrentApp != sp) { done(null, null); yield break; }   // the player went elsewhere
                    if (Time.realtimeSinceStartup > end) { done(null, $"the item spawner did not build its folder list in {VendoHomeRules.SpawnerWaitSeconds:F0} s"); yield break; }
                    yield return null;
                }
            }
            done(prov, null);
        }

        /// <summary>the folder's directory in a folder list: the spawner's own, else one TubeKit builds (the spawner's is
        /// made once, when it first opens, and lacks folders listed later)</summary>
        static IEnumerator DirectoryOf(object prov, ItemSpawnerFolder folder, Action<IDirectory> done)
        {
            var map = prov != null ? fMappings.GetValue(prov) as IDictionary : null;
            if (map != null && map.Contains(folder)) { done(map[folder] as IDirectory); yield break; }
            if (ownProvider == null || ownProviderInit != Lifecycle.ContentInits)
            {
                var p = new FolderProvider();
                var init = p.Initialize();
                float end = Time.realtimeSinceStartup + VendoHomeRules.SpawnerWaitSeconds;
                while (!init.IsCompleted && Time.realtimeSinceStartup < end) yield return null;
                if (!init.IsCompleted) { done(null); yield break; }
                ownProvider = p;
                ownProviderInit = Lifecycle.ContentInits;
            }
            map = fMappings.GetValue(ownProvider) as IDictionary;
            done(map != null && map.Contains(folder) ? map[folder] as IDirectory : null);
        }

        static IEnumerator OpenFolder(Screen s, VendoButtonPress press, VendoFolderRef folderRef)
        {
            var v = s.V;
            var sp = Find<SpawnerApp>(v);
            if (folderRef == null) { Finish(press, "it names no folder"); yield break; }
            if (sp == null) { Finish(press, "this VendO has no item spawner"); yield break; }
            var ids = VendoBackend.ResolveRef(press.Button.Mod, folderRef, out _);
            var folder = ids.Count > 0 && ContentTables.ByExtRef.TryGetValue(ids[0], out var a) ? a as ItemSpawnerFolder : null;
            if (folder == null) { Finish(press, $"the folder {folderRef} is not in the VendO"); yield break; }
            object prov = null;
            string why = null;
            yield return SpawnerReady(v, sp, (p, w) => { prov = p; why = w; });
            if (prov == null) { Finish(press, why); yield break; }
            IDirectory dir = null;
            yield return DirectoryOf(prov, folder, d => dir = d);
            if (dir == null) { Finish(press, $"the item spawner has no folder {VendoBackend.ShownName(folder)}"); yield break; }
            if (v == null) { Finish(press, "the VendO is gone"); yield break; }
            v.NavigateAppState(sp, new SpawnerApp.ArmoryAppState(dir, null));
            Finish(press, null);
        }

        static IEnumerator OpenItem(Screen s, VendoButtonPress press, VendoItem item)
        {
            var v = s.V;
            var sp = Find<SpawnerApp>(v);
            if (item == null) { Finish(press, "it names no item"); yield break; }
            if (sp == null) { Finish(press, "this VendO has no item spawner"); yield break; }
            var def = ContentTables.ByExtRef.TryGetValue(item.ContentId, out var a) ? a as ItemDef : null;
            ItemSpawnerDef entry = null;
            if (def == null || !def.TryGetProperty<ItemSpawnerDef>(out entry) || entry == null)
            { Finish(press, $"the item {item.Definition.Name} is not listed in the VendO ({VendoBackend.Plain(item.Status.Reason ?? item.Status.State.ToString())})"); yield break; }
            object prov = null;
            string why = null;
            yield return SpawnerReady(v, sp, (p, w) => { prov = p; why = w; });
            if (prov == null) { Finish(press, why); yield break; }
            IDirectory dir = null;
            try { dir = ((Footlong.VendOS.ItemSpawner.IItemSpawnerDirectoryProvider)prov).GetDirectoryForItem(entry); } catch (Exception) { }
            if (v == null) { Finish(press, "the VendO is gone"); yield break; }
            v.NavigateAppState(sp, new SpawnerApp.ArmoryAppState(dir, entry));
            Finish(press, null);
        }

        // ------------------------------------------------------------------------------------------------ for the self-test

        internal static VendoButtonPress LastPress(VendoButton b)
        {
            lock (gate) return b != null && lastPress.TryGetValue(b, out var p) ? p : null;
        }

        internal static Screen ScreenFor(VendOSApp v) => v != null ? ScreenOf(v) : null;

        internal static Launcher LauncherFor(VendoButton b, VendOSApp v)
        {
            var s = ScreenFor(v);
            return s != null && s.Apps.TryGetValue(b, out var app) ? LauncherOf(s, app) : null;
        }

        /// <summary>why the button is not on this VendO, when LauncherFor finds none</summary>
        internal static string WhyNotOn(VendoButton b, VendOSApp v)
        {
            if (Problem() != null) return Problem();
            var s = ScreenFor(v);
            if (s == null) return "the VendO takes no mod buttons (it has no main page, or it is the onboarding VendO)";
            if (!Belongs(s, b)) return $"the button does not show in a {VendoHomeRules.PlaceName(s.Place)} VendO";
            return "the VendO has not added it yet";
        }

        /// <summary>null when the VendO shows what the press asked for, else what it shows</summary>
        internal static string Check(VendoButtonPress press)
        {
            var s = press?.Screen as Screen;
            if (s == null || s.V == null) return "the VendO is gone";
            var v = s.V;
            string current = v.CurrentApp != null ? v.CurrentApp.AppName : "none";
            switch (press.Button.Definition.Press)
            {
                case VendoButtonAction.RunAction _:
                    return null;   // the code ran. What it did is the mod's to check
                case VendoButtonAction.SettingsAction st:
                {
                    if (!(v.CurrentApp is ConfiguRApp c)) return $"the VendO shows {current}, not the ConfiguR app";
                    string tab = pPortTab?.GetValue(c) as string;
                    return pPortTab == null || tab == st.Page.Key ? null : $"the ConfiguR app shows the tab {tab ?? "none"}, not {st.Page.Key}";
                }
                case VendoButtonAction.FolderAction f:
                {
                    if (!(v.CurrentApp is SpawnerApp)) return $"the VendO shows {current}, not the item spawner";
                    var st = v.CurrentAppState as SpawnerApp.ArmoryAppState;
                    var ids = VendoBackend.ResolveRef(press.Button.Mod, f.Folder, out _);
                    var folder = ids.Count > 0 && ContentTables.ByExtRef.TryGetValue(ids[0], out var a) ? a as ItemSpawnerFolder : null;
                    string want = VendoBackend.ShownName(folder);
                    string got = st?.Directory?.Name;
                    return st != null && st.Item == null && got != null && got == want ? null : $"the item spawner shows {got ?? "its first page"}, not the folder {want}";
                }
                case VendoButtonAction.ItemAction it:
                {
                    if (!(v.CurrentApp is SpawnerApp)) return $"the VendO shows {current}, not the item spawner";
                    var st = v.CurrentAppState as SpawnerApp.ArmoryAppState;
                    var def = ContentTables.ByExtRef.TryGetValue(it.Item.ContentId, out var a) ? a as ItemDef : null;
                    ItemSpawnerDef entry = null;
                    if (def != null) def.TryGetProperty<ItemSpawnerDef>(out entry);
                    return st != null && entry != null && st.Item == entry ? null : $"the item spawner does not show the item {it.Item.Definition.Name}";
                }
            }
            return null;
        }

        static string PathOf(Transform t)
        {
            var parts = new List<string>();
            for (; t != null; t = t.parent) parts.Add(t.name);
            parts.Reverse();
            return string.Join("/", parts);
        }
    }
}
