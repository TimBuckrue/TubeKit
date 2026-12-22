// What every suite of the campaigns test mod shares: the suites' list, TubeKit's own parts reached by reflection (as a
// start of the game would reach them), the Hub's Facility panel and its rows, tiles, and screens, the player's level and
// resources, a run's layout, its extraction room and exits, and pictures whose pixels a check counts.
// This file is left out of a release build.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Footlong;
using Footlong.Content;
using Footlong.PortCompat;
using Footlong.Serialization;
using Newtonsoft.Json.Linq;
using TMPro;
using TubeKit;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TubeKitCampaignsTest
{
    public partial class CampaignsTestMod
    {
        partial void AddSuites()
        {
            Mod.SelfTest.Suite("campaigns", PanelSuite.Run, new SelfTestOptions { TimeLimitSeconds = 1200f });
            Mod.SelfTest.Suite("campaigns-run", RunSuite.Run, new SelfTestOptions { TimeLimitSeconds = 3000f });
            Mod.SelfTest.Suite("campaigns-free", FreeSuite.Run, new SelfTestOptions { TimeLimitSeconds = 1800f });
            Mod.SelfTest.Suite("campaigns-game", GameSuite.Run, new SelfTestOptions { TimeLimitSeconds = 1500f });
            Mod.SelfTest.Suite("campaigns-stage", StageSuite.Run, new SelfTestOptions { TimeLimitSeconds = 3600f });
            Mod.SelfTest.Suite("campaigns-saves", SavesSuite.Run, new SelfTestOptions { TimeLimitSeconds = 1500f });
            Mod.SelfTest.Suite("campaigns-quit", SavesSuite.Quit, new SelfTestOptions { TimeLimitSeconds = 1200f });
            Mod.SelfTest.Suite("campaigns-quit-restart", SavesSuite.QuitRestart, new SelfTestOptions { TimeLimitSeconds = 900f });
        }
    }

    internal static class K
    {
        internal const string Base = "extref://footlong.base/";
        internal const int GauntletSeed1 = 1804289383, GauntletSeed3 = 1189641421;
        internal const string UpperReach = "FLevel_Bunker1_UpperReach", InfectedReach = "FLevel_Bunker1_InfectedReach";
        internal const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;
        static readonly Assembly KitDll = typeof(TubeMod).Assembly;

        internal static TubeMod Mod => CampaignsTestMod.I.Mod;
        internal static string CampaignId(string id) => Mod.ContentId("FacilityCampaign", id);
        internal static string LoadoutId(string campaign, string key) => Mod.ContentId("FacilityLoadout", campaign + "." + key);
        internal const string CampaignMode = "extref://retubed.tubekit/FacilityGameMode/Campaign";
        internal const string FreePlayMode = "extref://retubed.tubekit/FacilityGameMode/FreePlay";

        // ------------------------------------------------------------------------------------------------ TubeKit's parts
        internal static Type T(string n) => KitDll.GetType("TubeKit.Backend." + n);
        internal static object Call(string type, string method, params object[] args) =>
            T(type).GetMethods(Any).Single(m => m.Name == method && m.GetParameters().Length == args.Length).Invoke(null, args);
        internal static object Static(string type, string name)
        {
            var t = T(type);
            var f = t?.GetField(name, Any);
            if (f != null) return f.GetValue(null);
            return t?.GetProperty(name, Any)?.GetValue(null);
        }
        internal static int Count(string name) => (int)Static("CampaignSystem", name);

        internal static object F(object o, string name)
        {
            for (var t = o?.GetType(); t != null; t = t.BaseType)
            {
                var f = t.GetField(name, Any | BindingFlags.DeclaredOnly);
                if (f != null) return f.GetValue(o);
                var p = t.GetProperty(name, Any | BindingFlags.DeclaredOnly);
                if (p != null && p.GetIndexParameters().Length == 0) return p.GetValue(o);
            }
            return null;
        }

        internal static object Invoke(object o, string name, params object[] args)
        {
            for (var t = o?.GetType(); t != null; t = t.BaseType)
            {
                var m = t.GetMethods(Any | BindingFlags.DeclaredOnly).FirstOrDefault(x => x.Name == name && !x.IsGenericMethodDefinition && x.GetParameters().Length == args.Length);
                if (m != null) return m.Invoke(o, args);
            }
            throw new MissingMethodException(o?.GetType().Name, name);
        }

        /// <summary>mod items in saves on for this run (the Breacher's CampMag needs it), as test-kit starts without it</summary>
        internal static void SwitchOn(SelfTestRun run)
        {
            Call("SaveSwitch", "TurnOnForTests");
            Call("VendoBackend", "Refresh");
            run.Check("TubeKit's custom campaigns are on", TubeFeatures.Campaigns.IsAvailable, TubeFeatures.Campaigns.ToString());
        }

        // ------------------------------------------------------------------------------------------------ the player
        internal static void SetLevel(int level)
        {
            var data = SaveManager.CurrentProfile.GetOrCreateComponent<ExperienceManager.ExperienceSaveData>("footlong.base", "Experience");
            data.Experience = level > 1 ? 125 * level * (level - 1) : 0;
        }

        internal static void Wallet(int money, int meat, int mustard, int metal)
        {
            EconomyManager.SubtractCurrency(EconomyManager.GetCurrencies());
            EconomyManager.AddCurrency(new Currencies { Money = money, Meat = meat, Mustard = mustard, Metal = metal });
        }

        internal static int[] Wallet()
        {
            var c = EconomyManager.GetCurrencies();
            return new[] { c.Money, c.Meat, c.Mustard, c.Metal };
        }

        internal static string Four(int[] a) => a == null ? "none" : $"{a[0]} Money, {a[1]} Meat, {a[2]} Mustard, {a[3]} Metal";

        /// <summary>null when the game's data folder is the runner's private one, else why not</summary>
        internal static string SafeFolder(SelfTestRun run)
        {
            try
            {
                string pdp = Path.GetFullPath(RecompPaths.PersistentDataPath).TrimEnd('\\', '/');
                string want = Path.GetFullPath(Path.Combine(run.OutputFolder ?? "", "userdata")).TrimEnd('\\', '/');
                string unity = Path.GetFullPath(Application.persistentDataPath).TrimEnd('\\', '/');
                if (!RecompPaths.Redirected) return "the game's data folder is not redirected";
                if (!string.Equals(pdp, want, StringComparison.OrdinalIgnoreCase)) return $"the data folder {pdp} is not the runner's {want}";
                if (string.Equals(pdp, unity, StringComparison.OrdinalIgnoreCase)) return "the data folder is the player's own";
                return null;
            }
            catch (Exception e) { return "the data folder cannot be read (" + e.GetType().Name + ": " + e.Message + ")"; }
        }

        /// <summary>a game file of the profile, decompressed, or null</summary>
        internal static string ProfileFile(string name)
        {
            try
            {
                string file = SaveManager.CurrentProfile.GetFilePath("footlong.base", name) + ".json.gz";
                if (!File.Exists(file)) return null;
                using (var fs = File.OpenRead(file))
                using (var gz = new System.IO.Compression.GZipStream(fs, System.IO.Compression.CompressionMode.Decompress))
                using (var sr = new StreamReader(gz)) return sr.ReadToEnd();
            }
            catch (Exception) { return null; }
        }

        /// <summary>the content IDs of modules other than the game's in a text</summary>
        internal static List<string> ModIds(string text) => text == null ? new List<string>() :
            System.Text.RegularExpressions.Regex.Matches(text, "extref://([^/\"\\\\]+)/[^\"\\\\\\s]*").Cast<System.Text.RegularExpressions.Match>()
                .Where(m => m.Groups[1].Value != "footlong.base").Select(m => m.Value).Distinct().ToList();

        /// <summary>the player's statistics as the game's file has them, without the play time (which counts in the Hub too)</summary>
        internal static string Stats()
        {
            try { Singleton<PlayStatsManager>.I.Stats.SaveImmediate(); } catch (Exception) { }
            string text = ProfileFile("PlayStats");
            if (text == null) return "no file";
            var j = JToken.Parse(text);
            foreach (var p in ((JContainer)j).Descendants().OfType<JProperty>().Where(p => p.Name == "PlaytimeSeconds").ToList()) p.Remove();
            return j.ToString(Newtonsoft.Json.Formatting.None);
        }

        /// <summary>the run history as the game reads it: one line per run</summary>
        internal static string History()
        {
            var runs = Facility.LoadRunHistory().Runs;
            return runs.Count + " run(s): " + string.Join(" | ", runs.Select(r => $"{r.depthBiome}.{r.depthLevel} died {r.died} score {r.score}"));
        }

        /// <summary>the unlock flags of every Facility level, as the game reads them</summary>
        internal static string Unlocks()
        {
            var parts = new List<string>();
            foreach (var l in ContentLoadManager.GetAssetsOfType<FacilityLevel>().OrderBy(x => x.name))
                parts.Add(l.name + "=" + (l.unlockFlag.TryGetAsset(out FacilityFlagDef f) ? FlagManager.GetFlagValue(f) : -1));
            return string.Join(" ", parts);
        }

        // ------------------------------------------------------------------------------------------------ the panel
        internal static IEnumerator FindPanel(SelfTestRun run, Action<FacilityPanel> done)
        {
            FacilityPanel panel = null;
            float t0 = Time.realtimeSinceStartup;
            while ((panel = UnityEngine.Object.FindFirstObjectByType<FacilityPanel>(FindObjectsInactive.Include)) == null && Time.realtimeSinceStartup - t0 < 120f)
                yield return null;
            if (!run.Check("the Hub has its Facility panel", panel != null, panel != null ? panel.name : "no FacilityPanel in 120 s")) { done(null); yield break; }
            var activated = new List<string>();
            for (var t = panel.transform; t != null; t = t.parent)
                if (!t.gameObject.activeSelf) { activated.Add(t.name); t.gameObject.SetActive(true); }
            if (activated.Count > 0) run.Log("activated the panel's objects, as the player walking up does: " + string.Join(" <- ", activated));
            for (int i = 0; i < 30; i++) yield return null;
            done(panel);
        }

        /// <summary>
        /// the player put where a player stands to use the panel, so the game's own UIVolume shows its canvas (it hides
        /// the canvas and fades its CanvasGroup to 0 while the player's head is away: activating the objects alone draws
        /// nothing, as the first run's pictures showed). done gets whether the panel is shown
        /// </summary>
        internal static IEnumerator StandAtPanel(SelfTestRun run, FacilityPanel panel, Action<bool> done)
        {
            var vols = UnityEngine.Object.FindObjectsByType<UIVolume>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            UIVolume uv = null;
            foreach (var v in vols)
            {
                var c = F(v, "canvas") as Canvas;
                if (c != null && (panel.transform.IsChildOf(c.transform) || c.transform.IsChildOf(panel.transform))) { uv = v; break; }
            }
            if (!run.Check("the panel has the game's UIVolume that shows it to a player standing at it", uv != null,
                           $"{vols.Length} UIVolume(s): " + string.Join(", ", vols.Select(v => v.name + " -> " + ((F(v, "canvas") as Canvas)?.name ?? "no canvas")))))
            { done(false); yield break; }
            var vol = uv.GetComponent<Volume>();
            var group = F(uv, "canvasGroup") as CanvasGroup;
            var target = vol.transform.TransformPoint(vol.shape == Volume.Shape.Box ? vol.boxBounds.center : vol.shapeCenter);
            var p = Singleton<Player>.I;
            var offset = p.Head.position - p.transform.position;
            var face = Vector3.ProjectOnPlane(panel.transform.position - target, Vector3.up);
            if (face.sqrMagnitude < 1e-4f) face = panel.transform.forward;
            try { p.Teleport(target - offset, face.normalized); } catch (Exception e) { run.Log("Teleport: " + e.Message); }
            float t0 = Time.realtimeSinceStartup;
            while (!(uv.canvasActive && (group == null || group.alpha > 0.99f)) && Time.realtimeSinceStartup - t0 < 10f) yield return null;
            for (int i = 0; i < 5; i++) yield return null;
            Canvas.ForceUpdateCanvases();
            var canvas = F(uv, "canvas") as Canvas;
            Camera head = null;
            try { head = Camera.main; } catch (Exception) { }
            bool shown = uv.canvasActive && (group == null || group.alpha > 0.99f);
            run.Check("standing at the panel, the game shows it: its canvas is on and fully faded in", shown,
                      $"head inside the volume {vol.ContainsPoint(p.Head.position)}, canvas {(canvas != null ? canvas.name + " on " + canvas.isActiveAndEnabled + ", layer " + LayerMask.LayerToName(canvas.gameObject.layer) : "none")}, "
                      + $"alpha {(group != null ? group.alpha.ToString("F2") : "no group")}, the head camera {(head != null && canvas != null ? ((head.cullingMask & (1 << canvas.gameObject.layer)) != 0 ? "draws" : "does not draw") + " its layer" : "unknown")}");
            done(shown);
        }

        internal static FacilityCampaignScreen CampaignScreen(FacilityPanel p) => F(p, "_campaignScreen") as FacilityCampaignScreen;
        internal static FacilityFreePlayScreen FreePlayScreen(FacilityPanel p) => F(p, "_freePlayScreen") as FacilityFreePlayScreen;
        internal static CampaignList Campaigns(Component screen) => F(screen, "_campaignList") as CampaignList;
        internal static LoadoutList Loadouts(Component screen) => F(screen, "_loadoutList") as LoadoutList;
        internal static LevelList Levels(Component screen) => F(screen, "_levelList") as LevelList;

        /// <summary>the rows of a campaign list, top to bottom</summary>
        internal static List<CampaignItem> Rows(CampaignList list)
        {
            var c = F(list, "_campaignContainer") as Transform;
            var rows = new List<CampaignItem>();
            if (c == null) return rows;
            for (int i = 0; i < c.childCount; i++)
            {
                var r = c.GetChild(i).GetComponent<CampaignItem>();
                if (r != null && r.gameObject.activeSelf) rows.Add(r);
            }
            return rows;
        }

        internal static FacilityCampaign Of(CampaignItem row) => F(row, "_campaign") as FacilityCampaign;
        internal static string IdOf(ReferencableAsset a) => a != null ? a.RefId.RefId : "none";
        internal static CampaignItem Row(CampaignList list, string id) => Rows(list).FirstOrDefault(r => IdOf(Of(r)) == CampaignId(id));
        internal static string Title(Component c) => (F(c, "TitleText") as TMP_Text)?.text;
        internal static string Text(Component c, string field) => (F(c, field) as TMP_Text)?.text;
        internal static List<LoadoutGridItem> Tiles(LoadoutList l) => (F(l, "SpawnedItems") as List<LoadoutGridItem>)?.Where(x => x != null).ToList() ?? new List<LoadoutGridItem>();
        internal static List<LevelGridItem> Tiles(LevelList l) => (F(l, "SpawnedItems") as List<LevelGridItem>)?.Where(x => x != null).ToList() ?? new List<LevelGridItem>();
        internal static FacilityCampaign Picked(Component screen) => F(screen, "_campaign") as FacilityCampaign;

        /// <summary>the tile's loadout, its title, whether it is locked, and its cost line as shown</summary>
        internal static string Describe(LoadoutGridItem t) =>
            $"{Title(t)} ({IdOf(F(t, "_loadout") as FacilityLoadout)}, locked {F(t, "_locked")}, cost {Cost(t) ?? "none"}, {Shape(t)})";

        /// <summary>
        /// the game's own cost line on a tile or the loadout button as shown, or null when it is hidden. The tile's own
        /// setting (activeSelf): the tiles sit in an overlay that is closed until the player opens it
        /// </summary>
        internal static string Cost(Component t)
        {
            var root = F(t, "_costRoot") as GameObject;
            return root != null && root.activeSelf ? (F(t, "_costText") as TMP_Text)?.text : null;
        }

        /// <summary>a tile's or button's children by name, in order: TubeKit adds nothing to the game's tiles</summary>
        internal static string Shape(Component t)
        {
            var names = new List<string>();
            foreach (Transform c in t.transform) names.Add(c.name);
            return string.Join("/", names);
        }

        /// <summary>a Money price as the game's own cost line writes it</summary>
        internal static string Money(int n) => n.ToString("N0");

        internal static void OpenLevels(params string[] names)
        {
            foreach (var l in ContentLoadManager.GetAssetsOfType<FacilityLevel>())
                if (names.Contains(l.name) && l.unlockFlag.TryGetAsset(out FacilityFlagDef f)) FlagManager.SetFlagValue(f, 1);
        }

        // ------------------------------------------------------------------------------------------------ a run
        internal static FacilityRun Run => Facility.Run;
        internal static bool Playing => Singleton<Facility>.I != null && Singleton<Facility>.I.State == Facility.GameState.Playing;

        internal static IEnumerator WaitPlaying(SelfTestRun run, string what, Action<bool> done, float seconds = 300f)
        {
            float t0 = Time.realtimeSinceStartup;
            while (!Playing && Time.realtimeSinceStartup - t0 < seconds) yield return new WaitForSecondsRealtime(0.5f);
            bool ok = Playing;
            run.Check(what, ok, ok ? $"generated and played in {Time.realtimeSinceStartup - t0:F0} s" : (Singleton<Facility>.I != null ? Singleton<Facility>.I.State.ToString() : "no Facility") + $" after {seconds:F0} s");
            if (ok) yield return run.WaitGame(2f);
            done(ok);
        }

        /// <summary>starts the run the panel's current screen is set for, by the panel's own GoToFacility, and waits for the level</summary>
        internal static IEnumerator Start(SelfTestRun run, FacilityPanel panel, string what, Action<bool> done)
        {
            string before = SceneManager.GetActiveScene().name;
            var old = Facility.Run;
            try { panel.GoToFacility(); }
            catch (Exception e) { run.Check("the panel starts the run", false, e.GetType().Name + ": " + e.Message); done(false); yield break; }
            float t0 = Time.realtimeSinceStartup;
            while ((Facility.Run == old || SceneManager.GetActiveScene().name == before) && Time.realtimeSinceStartup - t0 < 90f) yield return null;
            if (!run.Check("the panel started a run and the scene changed", Facility.Run != old && SceneManager.GetActiveScene().name != before,
                           $"run {(Facility.Run != old ? "new" : "none")}, scene {SceneManager.GetActiveScene().name}")) { done(false); yield break; }
            yield return WaitPlaying(run, what, done);
        }

        /// <summary>the level's layout: every room by profile, grid position, layer, and rotation, in the generator's order</summary>
        internal static string Layout()
        {
            var level = Singleton<Facility>.I?.levelGen?.level;
            var rooms = level?.layout?.rooms;
            if (rooms == null) return "no layout";
            return rooms.Count + " rooms: " + string.Join(" ", rooms.Select(r => $"{(r.profile != null ? r.profile.name : "none")}@{r.position.x},{r.position.y},{r.verticalPosition}r{r.rotation}"));
        }

        internal static FacilityRun.Level Current() => Run?.GetCurrentLevel();
        internal static string LevelName() => Current()?.GetLevel()?.name ?? "none";

        internal static FacilityExtractRoom MainRoom() =>
            UnityEngine.Object.FindObjectsByType<FacilityExtractRoom>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .FirstOrDefault(r => F(r, "roomType").ToString() == "Main");

        internal static FacilityLevelExit HubExit(FacilityExtractRoom r) => F(r, "hubExit") as FacilityLevelExit;
        internal static FacilityLevelExit NextExit(FacilityExtractRoom r) => F(r, "nextLevelExit") as FacilityLevelExit;
        internal static FacilityLevelExit[] Warps(FacilityExtractRoom r) => F(r, "warpExits") as FacilityLevelExit[] ?? new FacilityLevelExit[0];
        internal static FacilityRun.Level Dest(FacilityLevelExit e) => e == null ? null : F(e, "otherLevel") as FacilityRun.Level;
        internal static bool Locked(FacilityLevelExit e) => e == null || (F(e, "grinder") is SosigGrinder g && g.Locked);
        /// <summary>
        /// the gate on the way home: the exit's own field when the exit names it (Stilts), else the gate in the extraction
        /// room nearest the Hub exit (Upper Reach's room holds its gate apart from the exit)
        /// </summary>
        internal static ItemDestroyerGate Gate(FacilityLevelExit e)
        {
            if (e == null) return null;
            if (F(e, "itemDestroyerGate") is ItemDestroyerGate own && own != null) return own;
            var room = e.GetComponentInParent<FacilityExtractRoom>();
            var all = room != null ? room.GetComponentsInChildren<ItemDestroyerGate>(true)
                                   : UnityEngine.Object.FindObjectsByType<ItemDestroyerGate>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            return all.OrderBy(g => Vector3.Distance(g.transform.position, e.transform.position)).FirstOrDefault();
        }

        internal static string GateOf(FacilityLevelExit e)
        {
            var g = Gate(e);
            if (g == null) return "no gate in the room";
            return $"gate {g.name} {Vector3.Distance(g.transform.position, e.transform.position):F1} m from the Hub exit" + (F(e, "itemDestroyerGate") == null ? " (the exit does not name it)" : "");
        }

        // ------------------------------------------------------------------------------------------------ work orders
        /// <summary>the rewards of every work order completed since Watch, as the game's CompleteWorkOrder pays them</summary>
        internal static int WoXp, WoMoney, WoMeat, WoMustard, WoMetal, WoItems;
        internal static readonly List<string> WoNames = new List<string>();
        /// <summary>
        /// the level-up rewards paid since Watch (the game pays them in AwardExperience when experience crosses a level,
        /// whatever gave it, and shows them with ActivityTracker.ShowLevelReward): Money, Mustard, items, and the levels
        /// </summary>
        internal static int LvMoney, LvMustard, LvItems;
        internal static readonly List<int> LvLevels = new List<int>();
        static bool watching;

        internal static void WatchWorkOrders(SelfTestRun run)
        {
            WoXp = WoMoney = WoMeat = WoMustard = WoMetal = WoItems = 0;
            LvMoney = LvMustard = LvItems = 0;
            WoNames.Clear();
            LvLevels.Clear();
            if (watching) return;
            var m = typeof(WorkOrderManager).GetMethod("CompleteWorkOrder", Any, null, new[] { typeof(WorkOrderDefinition.WorkOrderData) }, null);
            var lv = typeof(ActivityTracker).GetMethod("ShowLevelReward", Any, null, new[] { typeof(int), typeof(Currencies), typeof(List<ItemDef>) }, null);
            var f = Mod.TryPatch("campaign tests: work order and level-up rewards", h =>
            {
                h.Patch(m ?? throw new MissingMethodException("WorkOrderManager", "CompleteWorkOrder"), prefix: new HarmonyLib.HarmonyMethod(typeof(K).GetMethod(nameof(BeforeWorkOrder), Any)));
                h.Patch(lv ?? throw new MissingMethodException("ActivityTracker", "ShowLevelReward"), prefix: new HarmonyLib.HarmonyMethod(typeof(K).GetMethod(nameof(BeforeLevelReward), Any)));
            });
            watching = f.IsAvailable;
            run.Check("the test sees the work orders' and level-ups' rewards", watching, f.ToString());
        }

        static void BeforeLevelReward(Currencies currencies, List<ItemDef> items)
        {
            LvMoney += currencies.Money;
            LvMustard += currencies.Mustard;
            LvItems += items?.Count ?? 0;
            try { LvLevels.Add(ExperienceManager.GetCurrentLevel()); } catch (Exception) { }
        }

        static void BeforeWorkOrder(WorkOrderDefinition.WorkOrderData workOrder)
        {
            try
            {
                var r = F(workOrder, "reward");
                WoXp += (int)F(r, "experienceReward");
                WoMoney += (int)F(r, "money");
                WoMeat += (int)F(r, "meat");
                WoMustard += (int)F(r, "mustard");
                WoMetal += (int)F(r, "metal");
                WoItems += (Invoke(r, "GetLootItems") as System.Collections.ICollection)?.Count ?? 0;
                WoNames.Add((string)F(workOrder, "workOrderName"));
            }
            catch (Exception e) { Mod.Log.Warning("work order reward: " + e.Message); }
        }

        internal static string WorkOrders() => $"{WoNames.Count} work order(s) completed ({string.Join(", ", WoNames)}): {WoXp} experience, {WoMoney} Money, {WoMeat} Meat, {WoMustard} Mustard, {WoMetal} Metal, {WoItems} item(s)"
            + (LvLevels.Count > 0 ? $"; level-up reward(s) of level {string.Join(", ", LvLevels)}: {LvMoney} Money, {LvMustard} Mustard, {LvItems} item(s)" : "; no level-up");

        internal static int Experience() => SaveManager.CurrentProfile.GetOrCreateComponent<ExperienceManager.ExperienceSaveData>("footlong.base", "Experience").Experience;

        /// <summary>the items the InVentO's pages hold</summary>
        internal static int InventoryItems()
        {
            try
            {
                var pages = SaveManager.CurrentProfile.GetOrCreateComponent<InventoryManager.InventorySaveData>("footlong.base", "Inventory").InventoryPages;
                return pages?.Sum(p => p?.items?.Count ?? 0) ?? 0;
            }
            catch (Exception) { return -1; }
        }
        internal static int StageOf(FacilityRun.Level l) => l == null ? 0 : l.pointer.stage + 1;

        internal static string Exits(FacilityExtractRoom r)
        {
            if (r == null) return "no extraction room";
            string One(FacilityLevelExit e) => e == null ? "none" : (Locked(e) ? "closed" : "open") + (Dest(e) != null ? " to stage " + StageOf(Dest(e)) : "");
            return $"Hub exit {One(HubExit(r))}, next {One(NextExit(r))}, key card doors [{string.Join(", ", Warps(r).Select(One))}]";
        }

        /// <summary>
        /// leaves the level by an exit as the player does when its grinder finishes (the exit's own PlayerEntered, which the
        /// grinder's event calls), waits for the game's scoreboard, and gives it
        /// </summary>
        internal static IEnumerator Leave(SelfTestRun run, FacilityLevelExit exit, string what, Action<FacilityScoreboard> done)
        {
            FacilityScoreboard board = null;
            try { Invoke(exit, "PlayerEntered"); }
            catch (Exception e) { run.Check(what, false, "the exit: " + (e.InnerException ?? e).Message); done(null); yield break; }
            float t0 = Time.realtimeSinceStartup;
            while ((board = UnityEngine.Object.FindFirstObjectByType<FacilityScoreboard>()) == null && Time.realtimeSinceStartup - t0 < 120f)
                yield return new WaitForSecondsRealtime(0.25f);
            run.Check(what, board != null, board != null ? "the game's scoreboard is up" : "no scoreboard in 120 s");
            if (board != null) yield return run.WaitGame(4f);
            done(board);
        }

        /// <summary>the scoreboard's Continue, as its button does, and the next level generated</summary>
        internal static IEnumerator Continue(SelfTestRun run, FacilityScoreboard board, string what, Action<bool> done)
        {
            try { board.ButtonContinue(); }
            catch (Exception e) { run.Check(what, false, "Continue: " + e.Message); done(false); yield break; }
            yield return WaitPlaying(run, what, done);
        }

        /// <summary>an item spawned and put in one of the player's own pockets, as the player stores it</summary>
        internal static IEnumerator Pocketed(SelfTestRun run, string contentId, Action<GameObject> done)
        {
            var p = Singleton<Player>.I;
            GameObject made = null;
            var at = p != null ? p.Head.position + p.Head.forward * 0.5f : Vector3.up;
            yield return run.Spawn(contentId, at, g => made = g);
            var s = made != null ? made.GetComponent<Storable>() ?? made.GetComponentInChildren<Storable>() : null;
            Pocket pocket = null;
            var tried = new List<string>();
            if (s != null)
                foreach (var q in p.pockets.AllPockets())
                {
                    if (q == null) continue;
                    tried.Add($"{q.name}{(q.virtualPocket ? " virtual" : "")}{(q.Occupied ? " occupied" : "")}");
                    if (!q.virtualPocket && !q.Occupied && q.CanStore(s, true)) { pocket = q; break; }
                }
            if (pocket != null) pocket.Store(s, false, true);
            yield return run.WaitGame(0.5f);
            run.Log($"pocketed {contentId}: made {made != null}, storable {s != null}, pocket {(pocket != null ? pocket.name : "none of " + string.Join(", ", tried))}");
            if (pocket == null && made != null) UnityEngine.Object.Destroy(made);
            done(pocket != null ? made : null);
        }

        /// <summary>the game's own content ID of an item by its asset name, or null</summary>
        internal static string ItemId(string name) =>
            ContentLoadManager.GetAssetsOfType<ItemDef>().FirstOrDefault(d => d != null && d.name == name)?.RefId.RefId;

        /// <summary>the cards a key card door's slots take, by the game's own rule (SecCardSlot.CanUnlockWith)</summary>
        internal static IEnumerator Cards(SelfTestRun run, FacilityLevelExit exit, string[] cards, Action<Dictionary<string, bool>> done)
        {
            var result = new Dictionary<string, bool>();
            var door = F(exit, "door");
            var group = door != null ? F(door, "secLocks") as SecLockGroup : null;
            var slots = group != null ? group.GetComponentsInChildren<SecCardSlot>(true) : new SecCardSlot[0];
            if (slots.Length == 0 && group != null && group.locks != null) slots = group.locks.Where(x => x != null).ToArray();
            run.Log($"the door's lock group {(group != null ? group.name : "none")}, {slots.Length} card slot(s)");
            foreach (var name in cards)
            {
                string id = ItemId(name);
                GameObject g = null;
                if (id != null) yield return run.Spawn(id, exit.transform.position + Vector3.up, x => g = x);
                var card = g != null ? g.GetComponentInChildren<SecCard>() : null;
                if (card != null && slots.Length > 0) result[name] = slots.All(s => s.CanUnlockWith(card));
                run.Log($"card {name}: item {id ?? "not found"}, spawned {g != null}, opens {(result.TryGetValue(name, out var o) ? o.ToString() : "unknown")}");
                if (g != null) UnityEngine.Object.Destroy(g);
            }
            done(result);
        }

        // ------------------------------------------------------------------------------------------------ pictures
        /// <summary>a picture of a part of the panel, straight on, the part filling the frame: run.PixelsIn counts on it</summary>
        internal static IEnumerator ScreenPicture(SelfTestRun run, string name, RectTransform part)
        {
            if (part == null) { run.Log("no screen part for the picture " + name); yield break; }
            yield return null;
            var c = new Vector3[4];
            part.GetWorldCorners(c);
            var center = (c[0] + c[2]) * 0.5f;
            float h = Vector3.Distance(c[0], c[1]), w = Vector3.Distance(c[1], c[2]);
            const float fov = 30f;
            float d = Mathf.Max(h, w * 9f / 16f) * 0.58f / Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad);
            var normal = Vector3.Cross(c[1] - c[0], c[3] - c[0]).normalized;
            if (Vector3.Dot(normal, part.forward) < 0f) normal = -normal;
            yield return run.Picture(name, center - normal * d, center, fov);
        }

        /// <summary>
        /// a pixel rule by hue, not by exact colour: the panel draws pictures through its own tint and lighting, so the
        /// test banner's magenta (210, 30, 190) comes out near (110, 0, 95). The channel named first must lead the others
        /// by a margin
        /// </summary>
        internal static Func<Color32, bool> Hue(string which, int margin = 40)
        {
            switch (which)
            {
                case "magenta": return q => q.r > q.g + margin && q.b > q.g + margin;
                case "green": return q => q.g > q.r + margin && q.g > q.b + margin;
                case "yellow": return q => q.r > q.b + margin && q.g > q.b + margin;
                case "blue": return q => q.b > q.r + margin && q.b > q.g + margin / 2;
                default: throw new ArgumentException(which);
            }
        }

        /// <summary>a pixel rule: within a distance of a colour (each channel)</summary>
        internal static Func<Color32, bool> Near(byte r, byte g, byte b, int within = 40) =>
            q => System.Math.Abs(q.r - r) <= within && System.Math.Abs(q.g - g) <= within && System.Math.Abs(q.b - b) <= within;
    }
}
