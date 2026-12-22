// Suite "campaigns-stage": a stage's loot and enemies, in real runs with fixed seeds, proven from what the game spawned:
// the game's own room reports (every loot roll's asset and every item placed), the VendOs' chips, the rooms' and halls'
// Sosigs by profile, the live civilians, and the alert settings. Every run is Upper Reach with seed 1804289383, Gauntlet's
// first floor, so every floor has the same rooms and only the blocks differ.
//   A   Gauntlet's stage 1, no blocks: the game's own floor, the control
//   B   Stocked's stage 1 (items\stage_campaigns.json): its own loot only (base none, no weather loot: G17Gen3 for the
//       VendOs, and own:CampMag or the G17's magazine anywhere), room chance 0, no hall patrols, no civilians, no
//       repopulation. Its loot is only those three items, it has fewer Sosigs than A, no civilians, and the same rooms
//   C   Stocked's stage 2, the same level and seed with another table (the G17's magazine only) and no enemies block:
//       each stage has its own table, and its Sosigs are A's
//   D   Swapped's stage 1, made here in code from the game's own data: one encounter of another level for every room
//       and hall, one Sosig type of it swapped for another, and another alert pool and first count. Its loot is A's (no
//       loot block), its Sosigs are only the encounter's, swapped, and the alert is the stage's
//   E   Swapped's stage 2, Warehouses with boss false: no boss squad, and no Sosig of the boss's profile
//   A2  Gauntlet's stage 1 again after the custom runs: A again, so nothing of a stage stayed behind
// Runs are started as the game's own report starts one (Facility.StartRun with the campaign's config, then the scene
// change), stage 2 by the extraction room's next exit and the scoreboard's Continue. Every floor is written to
// stage_floors.json in the suite's output folder. Only in the runner's private save folder. This file is left out of a
// release build.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Footlong;
using Footlong.Content;
using Footlong.PCG;
using TubeKit;
using TubeKitCampaignsReport;
using UnityEngine;

namespace TubeKitCampaignsTest
{
    internal static class StageSuite
    {
        static SelfTestRun R;
        const string Warehouses = "FLevel_Bunker3_Warehouses";
        const int WarehousesSeed = 99;
        static SceneDef dest;
        static readonly Dictionary<string, Dictionary<string, object>> floors = new Dictionary<string, Dictionary<string, object>>();

        static List<string> L(Dictionary<string, object> f, string key) => f != null && f.TryGetValue(key, out var v) && v is List<object> l ? l.Select(x => x?.ToString()).ToList() : new List<string>();
        static string S(Dictionary<string, object> f, string key) => f != null && f.TryGetValue(key, out var v) ? v?.ToString() : null;
        static int N(Dictionary<string, object> f, string key) => f != null && f.TryGetValue(key, out var v) && v is int i ? i : -1;
        static int Count(string name) => (int)K.Static("CampaignStageGame", name);
        static string Path(string contentId) => ExternalReference.Create(contentId).ObjectPath;
        static string Few(IEnumerable<string> l) => string.Join(", ", l.GroupBy(x => x).Select(g => $"{g.Key} x{g.Count()}"));

        public static IEnumerator Run(SelfTestRun run)
        {
            R = run;
            floors.Clear();
            run.Stage("the Hub", 600f);
            yield return run.WaitForHub();
            string why = K.SafeFolder(run);
            run.Check("the game's data folder is the runner's private one: runs may be saved", why == null, why ?? "");
            if (why != null) yield break;
            K.SwitchOn(run);
            K.SetLevel(1);
            FacilityPanel panel = null;
            yield return K.FindPanel(run, p => panel = p);
            if (panel == null) yield break;
            dest = K.F(panel, "_destination") as SceneDef;
            if (!run.Check("the panel names the Facility scene", dest != null, "no _destination")) yield break;

            run.Stage("the campaigns", 120f);
            var stocked = CampaignsTestMod.I.Mod.Campaigns.LoadFile("items/stage_campaigns.json");
            Swapped plan = null;
            try { plan = Swapped.Make(); }
            catch (Exception e) { run.Check("the game's data gives an encounter, a swap, and an alert pool for Swapped", false, e.GetType().Name + ": " + e.Message); }
            if (plan == null) yield break;
            run.Log(plan.ToString());
            var swapped = CampaignsTestMod.I.Mod.Campaigns.Add(plan.Definition);
            for (int i = 0; i < 30; i++) yield return null;
            run.Check("Stocked is listed from its file, with no error", stocked.Count == 1 && stocked[0].Status.IsAvailable && !stocked[0].Messages.Any(m => m.StartsWith("error")),
                      string.Join(" | ", stocked.SelectMany(h => new[] { h.Status.ToString() }.Concat(h.Messages))));
            run.Check("Swapped is listed from code, with no error, and warns that Warehouses without its boss has no WRH key card",
                      swapped.Status.IsAvailable && !swapped.Messages.Any(m => m.StartsWith("error")) && swapped.Messages.Any(m => m.StartsWith("warning") && m.Contains("WRH key card")),
                      swapped.Status + " | " + string.Join(" | ", swapped.Messages));

            yield return run.Guard("A, the game's own floor", Play("A", "Gauntlet", "Bare"));
            var a = Floor("A");
            if (!run.Check("the game's own floor was written down, with its room reports", a != null && N(a, "reports") > 0, a == null ? "none" : N(a, "reports") + " room reports")) yield break;
            yield return run.Guard("B and C, Stocked", Stocked(a));
            yield return run.Guard("D and E, Swapped", SwappedRuns(a, plan));
            yield return run.Guard("A2, the game's own floor again", Play("A2", "Gauntlet", "Bare"));
            var a2 = Floor("A2");
            if (a2 != null)
                foreach (var key in new[] { "layout", "lootAssets", "itemSources", "placed", "chips", "sosigs" })
                    R.Check($"after the custom runs, the game's own floor has the same {key} as before them", Same(a, a2, key), Differ(a, a2, key));
            string path = System.IO.Path.Combine(run.OutputFolder, "stage_floors.json");
            File.WriteAllText(path, Newtonsoft.Json.JsonConvert.SerializeObject(floors, Newtonsoft.Json.Formatting.Indented), new System.Text.UTF8Encoding(false));
            run.Log("every floor: " + path);
            run.Stage("back to the Hub", 300f);
            yield return run.ReturnToHub(240f);
        }

        static Dictionary<string, object> Floor(string name) => floors.TryGetValue(name, out var f) ? f : null;

        static bool Same(Dictionary<string, object> x, Dictionary<string, object> y, string key) =>
            key == "layout" ? S(x, key) == S(y, key) && S(x, key) != "no layout" : L(x, key).SequenceEqual(L(y, key));

        static string Differ(Dictionary<string, object> x, Dictionary<string, object> y, string key)
        {
            if (key == "layout") return S(x, key) == S(y, key) ? S(x, key) : S(x, key) + " || " + S(y, key);
            var p = L(x, key);
            var q = L(y, key);
            if (p.SequenceEqual(q)) return p.Count + " the same";
            int i = 0;
            while (i < p.Count && i < q.Count && p[i] == q[i]) i++;
            return $"{p.Count} and {q.Count}, first differ at {i}: {(i < p.Count ? p[i] : "end")} || {(i < q.Count ? q[i] : "end")}";
        }

        // ------------------------------------------------------------------------------------------------ a run
        /// <summary>a run of a campaign of the test mod from its first stage, written down as floor name, then the floor's checks</summary>
        static IEnumerator Play(string name, string campaign, string loadout)
        {
            R.Stage(name + ": " + campaign + " stage 1", 600f);
            if (Singleton<Facility>.I != null) yield return R.ReturnToHub(240f);
            var c = new FacilityRun.Config
            {
                mode = ExternalReference.Create(K.CampaignMode), isMultiLevelRun = true, campaign = ExternalReference.Create(K.CampaignId(campaign)),
                loadout = ExternalReference.Create(K.LoadoutId(campaign, loadout)), randomizeSeed = false, seed = 4242, randomizeWeather = true,
            };
            GameReport.WatchFloor();
            try
            {
                Facility.StartRun(c);
                FLSceneManager.SceneTransitionAsync(dest, false, true);
            }
            catch (Exception e)
            {
                R.Check($"{name}: the run starts", false, e.GetType().Name + ": " + e.Message);
                yield break;
            }
            bool ok = false;
            yield return K.WaitPlaying(R, $"{name}: {campaign}'s stage 1 is generated and played", x => ok = x);
            if (ok) Write(name);
        }

        /// <summary>the floor now played, written down; and the stage table TubeKit built for it, if any</summary>
        static void Write(string name)
        {
            var f = GameReport.Floor();
            f["level"] = K.LevelName();
            f["seed"] = K.Current()?.seed ?? -1;
            f["stage"] = K.StageOf(K.Current());
            f["tableEntries"] = ((List<string>)K.Static("CampaignStageGame", "LastEntries")).Cast<object>().ToList();
            f["swaps"] = ((List<string>)K.Static("CampaignStageGame", "LastSwaps")).Cast<object>().ToList();
            floors[name] = f;
            R.Log($"{name}: {S(f, "level")} seed {S(f, "seed")}, {N(f, "reports")} room reports, placed {Few(L(f, "placed"))}; chips {string.Join(" | ", L(f, "chips"))}; "
                  + $"Sosigs {Few(L(f, "sosigs"))}; {N(f, "civilians")} civilians");
        }

        /// <summary>the next exit of the floor now played, the scoreboard's Continue, and the next floor written down</summary>
        static IEnumerator Next(string name)
        {
            R.Stage(name + ": the next stage", 600f);
            FacilityScoreboard board = null;
            yield return K.Leave(R, K.NextExit(K.MainRoom()), $"{name}: the next exit ends the level at the scoreboard", b => board = b);
            if (board == null) yield break;
            GameReport.WatchFloor();
            bool ok = false;
            yield return K.Continue(R, board, $"{name}: the scoreboard's Continue leads to stage 2, generated and played", x => ok = x);
            if (ok) Write(name);
        }

        // ------------------------------------------------------------------------------------------------ Stocked
        static IEnumerator Stocked(Dictionary<string, object> a)
        {
            string g17 = "G17Gen3", mag = "GPistol_9mm_17rd_Magazine";
            string camp = Path(CampaignsTestMod.I.Package.Item("CampMag").ContentId);
            var allowed = new HashSet<string> { g17, mag, camp };
            R.Check("the game's own floor holds loot other than Stocked's three items, so the checks below can fail",
                    L(a, "placed").Any(x => !allowed.Contains(x)), Few(L(a, "placed")));
            int rooms = Count("RoomGroupsSwapped"), halls = Count("HallsSwapped"), civ = Count("CiviliansSkipped"), repop = Count("RepopulationKeptOff");
            yield return Play("B", "Stocked", "Bare");
            var b = Floor("B");
            if (b == null) yield break;
            R.Check("B has the very same rooms as A: a loot or enemies block changes no room", Same(a, b, "layout"), Differ(a, b, "layout"));
            var tableLoot = L(b, "tableEntries").Select(x => x.Split('|')[1]).Select(Path).ToList();
            R.Check("B's table is the stage's own: G17Gen3 for VendOs, and its list anywhere, nothing of the game's",
                    tableLoot.Count == 2 && tableLoot[0] == g17 && L(b, "tableEntries")[0].StartsWith("1073741824|") && L(b, "tableEntries")[1].StartsWith("0|"),
                    string.Join(" | ", L(b, "tableEntries")));
            R.Check("B's rooms rolled only the stage's entries (the game's room reports)", N(b, "reports") > 0 && L(b, "lootAssets").Count > 0 && L(b, "lootAssets").All(tableLoot.Contains),
                    $"{N(b, "reports")} reports: {Few(L(b, "lootAssets"))}");
            R.Check("B's rooms hold loot, and only G17Gen3, CampMag, and the G17's magazine", L(b, "placed").Count > 0 && L(b, "placed").All(allowed.Contains), Few(L(b, "placed")));
            R.Check("B's rooms hold CampMag, the mod's own magazine", L(b, "placed").Contains(camp), Few(L(b, "placed")));
            var chips = L(b, "chips").SelectMany(x => x.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)).ToList();
            R.Check("B's VendO chips hold only the stage's items", chips.Count > 0 && chips.All(allowed.Contains), string.Join(" | ", L(b, "chips")));
            R.Check("B: room chance 0 and no hall patrols leave fewer Sosigs than A (rooms the game always fills keep theirs)",
                    L(b, "sosigs").Count < L(a, "sosigs").Count && Count("RoomGroupsSwapped") > rooms && Count("HallsSwapped") > halls,
                    $"{L(b, "sosigs").Count} against {L(a, "sosigs").Count}; room groups swapped {Count("RoomGroupsSwapped") - rooms}, halls {Count("HallsSwapped") - halls}");
            R.Check("B: no civilians", N(b, "civilians") == 0 && (N(a, "civilians") == 0 || Count("CiviliansSkipped") > civ),
                    $"{N(b, "civilians")} civilians, A had {N(a, "civilians")}, spawners skipped {Count("CiviliansSkipped") - civ}");
            R.Check("B: repopulation was kept off for its start, and the run's setting is back as it was",
                    Count("RepopulationKeptOff") == repop + 1 && !K.Run.config.disableRepopulation, $"{Count("RepopulationKeptOff") - repop} kept off, setting {K.Run.config.disableRepopulation}");

            yield return Next("C");
            var c = Floor("C");
            if (c == null) yield break;
            R.Check("C is stage 2: Upper Reach with the same seed, so the same rooms", N(c, "stage") == 2 && Same(a, c, "layout"), $"stage {N(c, "stage")}; " + Differ(a, c, "layout"));
            R.Check("C's rooms hold loot, and only the G17's magazine: the same level twice, each stage with its own table",
                    L(c, "placed").Count > 0 && L(c, "placed").All(x => x == mag), Few(L(c, "placed")));
            var cchips = L(c, "chips").SelectMany(x => x.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)).ToList();
            R.Check("C's VendO chips hold only the G17's magazine", cchips.All(x => x == mag), string.Join(" | ", L(c, "chips")));
            R.Check("C has no enemies block: its Sosigs are A's, one for one", Same(a, c, "sosigs"), Differ(a, c, "sosigs"));
        }

        // ------------------------------------------------------------------------------------------------ Swapped
        static IEnumerator SwappedRuns(Dictionary<string, object> a, Swapped plan)
        {
            int swaps = Count("SosigsSwapped"), alerts = Count("AlertsSet"), squads = Count("SquadsSkipped");
            yield return Play("D", "Swapped", "Bare");
            var d = Floor("D");
            if (d == null) yield break;
            R.Check("D has the same rooms as A", Same(a, d, "layout"), Differ(a, d, "layout"));
            foreach (var key in new[] { "lootAssets", "placed", "chips" })
                R.Check($"D has no loot block: its {key} are A's, one for one", Same(a, d, key), Differ(a, d, key));
            var sosigs = L(d, "sosigs");
            R.Check($"D's rooms and halls spawn only {plan.Encounter}'s Sosigs, with {plan.From} swapped for {plan.To}",
                    sosigs.Count > 0 && sosigs.All(plan.Allowed.Contains) && !sosigs.Contains(plan.From), $"{Few(sosigs)}; allowed {string.Join(", ", plan.Allowed)}");
            R.Check($"D: every {plan.From} became {plan.To}, by the stage's swap", L(d, "swaps").Count > 0 && L(d, "swaps").All(x => x == plan.From + ">" + plan.To)
                    && Count("SosigsSwapped") >= swaps + L(d, "swaps").Count && sosigs.Contains(plan.To), Few(L(d, "swaps")));
            var sec = Singleton<SecuritySystem>.I;
            R.Check($"D's alert calls in {plan.Pool}, first {plan.First}", sec != null && sec.responseSosigs.RefId == plan.PoolId && sec.firstResponderCount == plan.First && Count("AlertsSet") == alerts + 1,
                    sec == null ? "no security system" : $"{sec.responseSosigs.RefId}, first {sec.firstResponderCount}");

            yield return Next("E");
            var e = Floor("E");
            if (e == null) yield break;
            var ai = Singleton<AIManager>.I;
            int bosses = ai == null ? -1 : ai.sosigs.Count(x => x != null && x.profile != null && x.profile.name == plan.Boss);
            R.Check($"E is Warehouses with boss false: no boss squad, and no Sosig of the boss's profile {plan.Boss}",
                    S(e, "level") == Warehouses && Count("SquadsSkipped") == squads + 1 && bosses == 0, $"{S(e, "level")}, squads skipped {Count("SquadsSkipped") - squads}, {bosses} of {plan.Boss}");
        }

        /// <summary>the code-made campaign Swapped, from the game's own data: what it names and what its floors may hold</summary>
        sealed class Swapped
        {
            internal CampaignDefinition Definition;
            internal string Encounter, From, To, Pool, PoolId, Boss;
            internal int First;
            internal HashSet<string> Allowed = new HashSet<string>();

            public override string ToString() => $"Swapped: rooms and halls {Encounter}, {From} becomes {To}, alert {Pool} first {First}, Warehouses' boss {Boss}";

            const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

            static IEnumerable<object> Fields(object creator, Type type)
            {
                for (var t = creator?.GetType(); t != null && t != typeof(ScriptableObject); t = t.BaseType)
                    foreach (var f in t.GetFields(Any | BindingFlags.DeclaredOnly))
                        if (f.FieldType == type) yield return f.GetValue(creator);
            }

            static IEnumerable<EnemyEncounter> Encounters(LevelLayoutUtils.EnemyEncounterGroup g) =>
                g?.choices?.Where(c => c != null).Select(c => c.encounter.GetAsset()).Where(x => x != null) ?? Enumerable.Empty<EnemyEncounter>();

            /// <summary>an encounter's Sosig profiles, and whether it always spawns exactly those (no random choice, probability 1)</summary>
            static (List<SosigProfile> all, bool fixedSet) Profiles(EnemyEncounter e)
            {
                var all = new List<SosigProfile>();
                bool fix = e.enemies != null && e.enemies.Length > 0;
                foreach (var p in e.enemies ?? new EnemyEncounter.PotentialEnemy[0])
                {
                    if (p == null) continue;
                    var enemies = p.randomChoice ? (p.choices ?? new EnemyEncounter.PotentialEnemy.Choice[0]).Select(c => c?.enemy) : new[] { p.enemy };
                    if (p.randomChoice || p.probability < 1f) fix = false;
                    foreach (var en in enemies)
                    {
                        if (en == null || en.type != EnemyEncounter.Enemy.Type.Sosig) { fix = false; continue; }
                        var sp = en.sosig.GetAsset();
                        if (sp != null) all.Add(sp);
                    }
                }
                return (all, fix && all.Count > 0);
            }

            internal static Swapped Make()
            {
                var levels = ContentLoadManager.GetAssetsOfType<FacilityLevel>().ToList();
                var ur = levels.First(l => l.name == K.UpperReach);
                var wh = levels.First(l => l.name == Warehouses);
                var own = new HashSet<EnemyEncounter>();
                foreach (var g in Fields(ur.layout, typeof(LevelLayoutUtils.EnemyEncounterGroup))) own.UnionWith(Encounters(g as LevelLayoutUtils.EnemyEncounterGroup));
                foreach (var h in Fields(ur.layout, typeof(LevelLayoutUtils.HallEnemies))) own.UnionWith(Encounters(((LevelLayoutUtils.HallEnemies)h).enemies));
                var all = ContentLoadManager.GetAssetsOfType<EnemyEncounter>().Where(x => x != null).OrderBy(x => x.name, StringComparer.Ordinal).ToList();
                var pick = all.Where(x => !own.Contains(x)).Select(x => (x, p: Profiles(x))).Where(t => t.p.all.Count > 0).OrderBy(t => t.p.fixedSet ? 0 : 1).ThenBy(t => t.x.name, StringComparer.Ordinal).First();
                var enc = pick.x;
                var from = pick.p.all[0];
                var used = new HashSet<SosigProfile>(pick.p.all);
                var to = all.SelectMany(x => Profiles(x).all).Where(p => !used.Contains(p)).OrderBy(p => p.name, StringComparer.Ordinal).First();
                var pool = ContentLoadManager.GetAssetsOfType<SosigProfilePool>().Where(p => p != null && p.RefId.RefId != ur.alertResponseSosigs.RefId && p.RefId.RefId != ur.repopulateReplacePool.RefId)
                                             .OrderBy(p => p.name, StringComparer.Ordinal).First();
                int first = Mathf.Clamp(ur.firstAlertResponderCount + 1, 0, 10);
                var squad = Fields(wh.layout, typeof(ExternalReference<SosigSquadDef>)).Select(r => ((ExternalReference<SosigSquadDef>)r).GetAsset()).FirstOrDefault(x => x != null);
                if (squad == null) throw new InvalidOperationException("Warehouses has no boss squad in its layout");
                var s = new Swapped
                {
                    Encounter = enc.name, From = from.name, To = to.name, Pool = pool.name, PoolId = pool.RefId.RefId, First = first,
                    Boss = squad.Leader.GetAsset()?.name ?? "none",
                };
                s.Allowed.UnionWith(pick.p.all.Select(p => p.name));
                s.Allowed.Remove(from.name);
                s.Allowed.Add(to.name);
                var d = new CampaignDefinition { Id = "Swapped", Name = "Swapped", Description = "Made in code by the stage suite. For TubeKit's tests." };
                var bare = new CampaignLoadout { Id = "Bare", Name = "Bare" };
                bare.Items.Add(LoadoutItem.Game("G17Gen3"));
                d.Loadouts.Add(bare);
                var foes = new StageEnemies { RoomChance = 1, AlertPool = pool.name, AlertFirst = first };
                foes.RoomEncounters.Add(WeightedId.Of(enc.name));
                foes.HallEncounters.Add(WeightedId.Of(enc.name));
                var swap = new SosigSwap { From = from.name };
                swap.To.Add(WeightedId.Of(to.name));
                foes.Replace.Add(swap);
                d.Stages.Add(new CampaignStage { Level = K.UpperReach, Seed = K.GauntletSeed1, Enemies = foes });
                d.Stages.Add(new CampaignStage { Level = Warehouses, Seed = WarehousesSeed, Enemies = new StageEnemies { Boss = false } });
                s.Definition = d;
                return s;
            }
        }
    }
}
