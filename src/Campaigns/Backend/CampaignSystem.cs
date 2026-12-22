// Every mod's custom campaigns: checked once against the game's content, built as the game's own campaign data at every
// content initialization, and listed after the game's campaign.
//
// What a campaign is in the game, built here as plain data (nothing of the game's own is changed):
//   FacilityCampaign   the row: name, description, one biome. Listed by type, after the game's (the panel lists by type)
//   FacilityBiome      the stages, in order: each a FacilityBiome.Stage with its level, or its levels as variations of
//                      equal weight for a random pick, and its key card door as a warp with the game's SecLockDef
//   FacilityLoadout    each own loadout, with a LootGroup of its items (a count n is the group's minCount n, maxCount
//                      n + 1: the game's draw excludes the max). A game loadout is the game's own asset, or a copy with
//                      the campaign's price
//   FacilityGameMode   TubeKit's two: a copy of the game's campaign mode (campaign progress and save and quit off, its
//                      pause text) and of its free play mode, each with TubeKit's extension (the difficulty and the hooks)
// Only the campaign is listed by type. The rest resolve by reference only, so the game's own lists never see them.
//
// Part 2 (loot and enemies per stage, CampaignStageGame) plugs in at StageOf: every hook that changes a stage finds it
// there, by the run's stage pointer (a campaign run) or the config's stage (free play), never by level asset.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using Footlong;
using Footlong.Content;
using HarmonyLib;
using UnityEngine;

namespace TubeKit.Backend
{
    internal sealed class LoadoutEntry
    {
        internal CampaignEntry Campaign;
        internal LoadoutSpec Spec;
        internal FacilityLoadout Asset;
        internal LootGroup Group;
        /// <summary>the asset is TubeKit's (an own loadout, or a game loadout with the campaign's price)</summary>
        internal bool Ours;
        /// <summary>the price in Money, shown and charged by the game's own code as for its own loadouts</summary>
        internal int Price;
        internal Sprite Picture;
        internal string ContentId;
    }

    internal sealed class CampaignEntry
    {
        internal TubeMod Mod;
        internal CampaignHandle Handle;
        internal CampaignSpec Spec;
        internal string Folder;
        internal int Order;
        /// <summary>the route was checked against the game's levels (once)</summary>
        internal bool Checked;
        internal string RouteError;
        internal string Invalid;
        internal FacilityCampaign Campaign;
        internal FacilityBiome Biome;
        internal readonly List<LoadoutEntry> Loadouts = new List<LoadoutEntry>();
        internal Sprite Banner;
        internal bool BannerTried;
        internal readonly HashSet<string> Told = new HashSet<string>(StringComparer.Ordinal);
        internal string ContentId => Handle.ContentId;
        internal string BiomeId => Mod.ContentId("FacilityBiome", Spec.Id);
        internal StageSpec Stage(int number) => number >= 1 && number <= Spec.Stages.Count ? Spec.Stages[number - 1] : null;

        internal void Say(CampaignSeverity sev, string text)
        {
            if (!Told.Add(sev + " " + text)) return;
            lock (Handle.messages) Handle.messages.Add(new CampaignMessage(sev, text).ToString());
            if (sev == CampaignSeverity.Error) Mod.Log.Error(text);
            else if (sev == CampaignSeverity.Warning) Mod.Log.Warning(text);
            else Mod.Log.Info(text);
        }
    }

    /// <summary>what a run of TubeKit's is: its campaign, free play or not, and the stage it plays</summary>
    internal sealed class RunInfo
    {
        internal CampaignEntry Entry;
        internal bool FreePlay;
        internal int Stage;
        internal StageSpec Spec => Entry.Stage(Stage);
    }

    internal static class CampaignSystem
    {
        internal const string CampaignModeId = "extref://" + TubeKitInfo.Guid + "/FacilityGameMode/Campaign";
        internal const string FreePlayModeId = "extref://" + TubeKitInfo.Guid + "/FacilityGameMode/FreePlay";
        internal const string GameCampaignMode = "FGM_Campaign", GameFreePlayMode = "FGM_FreePlay";
        internal const string PauseText = "Returning to the Hub ends this campaign run and loses what you have not extracted.";

        internal static Feature Status => TubeFeatures.Campaigns;
        static readonly List<CampaignEntry> entries = new List<CampaignEntry>();
        static readonly Dictionary<string, CampaignEntry> byId = new Dictionary<string, CampaignEntry>(StringComparer.Ordinal);
        static readonly Dictionary<FacilityCampaign, CampaignEntry> byAsset = new Dictionary<FacilityCampaign, CampaignEntry>();
        static readonly Dictionary<FacilityLoadout, LoadoutEntry> loadouts = new Dictionary<FacilityLoadout, LoadoutEntry>();
        static readonly ConditionalWeakTable<FacilityRun.Config, RunInfo> configStages = new ConditionalWeakTable<FacilityRun.Config, RunInfo>();
        static int order;
        static bool hooked;

        internal static FacilityGameMode CampaignMode, FreePlayMode;
        /// <summary>the game's assets as the last content initialization had them</summary>
        internal static Content Last;

        /// <summary>a Facility level by asset name, or null</summary>
        internal static FacilityLevel LevelAsset(string name) => name != null && Last != null && Last.Levels.TryGetValue(name, out var l) ? l : null;
        static Sprite plainBanner;

        // ------------------------------------------------------------------------------------------------ for the tests
        /// <summary>for the tests: the content IDs the last starting equipment held, in order</summary>
        internal static readonly List<string> LastEquipment = new List<string>();
        /// <summary>for the tests: gates skipped (everything), Hub exits closed (none), lines kept out of the statistics and the run history, guarded writes</summary>
        internal static int GatesSkipped, HubExitsClosed, StatsKeptOut, HistoryKeptOut, PrefsGuarded, InProgressKeptOut;
        /// <summary>for the tests: the last run's stage seeds TubeKit set, "stage:seed:level"</summary>
        internal static readonly List<string> LastSeeds = new List<string>();

        // ------------------------------------------------------------------------------------------------ boot
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Boot()
        {
            if (TubeFeatures.Content.State == FeatureState.Unavailable)
            {
                Status.SetUnavailable("the game's content system is not as TubeKit knows it");
                return;
            }
            var h = new Harmony(TubeKitInfo.Guid + "/campaigns");
            try
            {
                CampaignHooks.Patch(h);
                Status.SetAvailable();
            }
            catch (Exception e)
            {
                try { h.UnpatchSelf(); } catch (Exception) { }
                var inner = e is System.Reflection.TargetInvocationException && e.InnerException != null ? e.InnerException : e;
                Status.SetUnavailable("this game build is not as TubeKit knows it (" + inner.GetType().Name + ": " + inner.Message + ")");
                KitLog.Warning("Custom campaigns are off: " + Status.Reason + ". The game's own campaign works as before.");
                KitLog.Debug(inner.ToString());
            }
            Lifecycle.WhenContentReady(null, "TubeKit: listing custom campaigns", ListAll);
            Lifecycle.SceneLoaded += _ => CampaignHooks.SceneChanged();
            hooked = true;
        }

        // ------------------------------------------------------------------------------------------------ adding
        internal static void Add(TubeMod mod, CampaignHandle handle, CampaignSpec spec, string folder, List<CampaignMessage> msgs)
        {
            var e = new CampaignEntry { Mod = mod, Handle = handle, Spec = spec, Folder = folder };
            lock (entries)
            {
                e.Order = order++;
                entries.Add(e);
            }
            foreach (var m in msgs) e.Say(m.Severity, m.Text);
            if (!spec.Valid)
            {
                var first = msgs.FirstOrDefault(m => m.Severity == CampaignSeverity.Error);
                e.Invalid = first != null ? first.Text : "the campaign has a mistake";
                handle.Status.SetUnavailable(e.Invalid);
                return;
            }
            WatchMod(mod);
            if (!hooked) return;
            if (TubeGame.IsMainThread) { if (Lifecycle.ContentUp) Safe.Run(mod.Log, "listing a custom campaign", ListAll); }
            else Host.Post(() => { if (Lifecycle.ContentUp) Safe.Run(mod.Log, "listing a custom campaign", ListAll); });
        }

        static readonly HashSet<TubeMod> watched = new HashSet<TubeMod>();

        static void WatchMod(TubeMod mod)
        {
            lock (watched) if (!watched.Add(mod)) return;
            mod.Status.Changed += f => { if (f.State == FeatureState.Off) Safe.Run(null, "taking a mod's campaigns out", ListAll); };
        }

        internal static CampaignEntry[] Snapshot()
        {
            lock (entries) return entries.ToArray();
        }

        /// <summary>the listed campaigns, in the panel's order: by mod in load order, then in each mod's order</summary>
        internal static List<CampaignEntry> Listed()
        {
            var mods = TubeMod.All.ToList();
            return Snapshot().Where(e => e.Campaign != null && e.Invalid == null)
                .OrderBy(e => mods.IndexOf(e.Mod)).ThenBy(e => e.Order).ToList();
        }

        internal static CampaignEntry Of(FacilityCampaign c) => c != null && byAsset.TryGetValue(c, out var e) && e.Invalid == null ? e : null;

        internal static CampaignEntry OfId(string contentId) => contentId != null && byId.TryGetValue(contentId, out var e) && e.Invalid == null ? e : null;

        internal static LoadoutEntry Loadout(FacilityLoadout l) => l != null && loadouts.TryGetValue(l, out var e) ? e : null;

        /// <summary>the loadout as the campaign offers it (a game loadout without a price of the campaign's is the game's asset)</summary>
        internal static LoadoutEntry Loadout(CampaignEntry c, FacilityLoadout l) => c?.Loadouts.FirstOrDefault(x => x.Asset == l);

        internal static bool IsOurs(FacilityCampaign c) => Of(c) != null;

        // ------------------------------------------------------------------------------------------------ the runs
        /// <summary>the run's campaign and stage when it is a run of TubeKit's, else null</summary>
        internal static RunInfo RunOf(FacilityRun run)
        {
            var config = run?.config;
            if (config == null) return null;
            if (configStages.TryGetValue(config, out var fp)) return fp.Entry.Invalid == null ? fp : null;
            if (!config.isMultiLevelRun) return null;
            var e = OfId(config.campaign.RefId);
            if (e == null) return null;
            return new RunInfo { Entry = e, FreePlay = false, Stage = run.currentStage.stage + 1 };
        }

        /// <summary>the stage the run plays now: a stage's loot and enemy settings are read from here (CampaignStageGame)</summary>
        internal static RunInfo StageOf(FacilityRun run) => RunOf(run);

        /// <summary>the run of TubeKit's now being played in the Facility or ending at its scoreboard, else null</summary>
        internal static RunInfo Current() => CampaignHooks.InRunScene() ? RunOf(Facility.Run) : null;

        internal static void SetFreePlayStage(FacilityRun.Config config, CampaignEntry e, int stage)
        {
            configStages.Remove(config);
            configStages.Add(config, new RunInfo { Entry = e, FreePlay = true, Stage = stage });
        }

        // ------------------------------------------------------------------------------------------------ listing
        /// <summary>
        /// at every content initialization, and when a campaign is added later: every valid campaign checked against the
        /// game's content (once), built, and listed after the game's own, in the panel's order
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void ListAll()
        {
            var all = Snapshot();
            if (!Status.IsAvailable)
            {
                foreach (var e in all)
                    if (e.Invalid == null) e.Handle.Status.SetUnavailable("TubeKit's custom campaigns are off: " + Status.Reason);
                return;
            }
            var content = Content.Read();
            Last = content;
            // the game's campaigns stay first and in their order: TubeKit's come out and go back in after them
            if (ContentTables.ByType.TryGetValue(typeof(FacilityCampaign), out var listed))
                listed.RemoveAll(a => a is FacilityCampaign fc && byAsset.ContainsKey(fc));
            if (!BuildModes(content, out string why))
            {
                foreach (var e in all) if (e.Invalid == null) e.Handle.Status.SetUnavailable(why);
                KitLog.WarningOnce("tk-campaign-modes", "Custom campaigns are off: " + why + ".");
                return;
            }
            var mods = TubeMod.All.ToList();
            foreach (var e in all.OrderBy(x => mods.IndexOf(x.Mod)).ThenBy(x => x.Order))
            {
                if (!e.Spec.Valid) continue;
                if (e.Mod.Status.State == FeatureState.Off)
                {
                    e.Handle.Status.Set(FeatureState.Off, "its mod is off");
                    continue;
                }
                try
                {
                    string bad = Apply(e, content);
                    if (bad != null)
                    {
                        e.Invalid = bad;
                        e.Handle.Status.SetUnavailable(bad);
                        continue;
                    }
                    e.Invalid = null;
                    ContentTables.Add(e.Campaign, typeof(FacilityCampaign), e.ContentId);
                    e.Handle.Status.SetAvailable();
                }
                catch (Exception x)
                {
                    e.Invalid = "it could not be built (" + x.GetType().Name + ": " + x.Message + ")";
                    e.Handle.Status.SetUnavailable(e.Invalid);
                    e.Mod.Log.Error($"campaign {e.Spec.Id}: {e.Invalid}.");
                    KitLog.Debug(x.ToString());
                }
            }
            int n = all.Count(e => e.Invalid == null && e.Campaign != null);
            if (n > 0) KitLog.Info($"campaigns: {n} custom campaign(s) listed after the game's own");
        }

        /// <summary>the game's assets TubeKit names, by asset name, read once per content initialization</summary>
        internal sealed class Content
        {
            internal readonly Dictionary<string, FacilityLevel> Levels = new Dictionary<string, FacilityLevel>(StringComparer.Ordinal);
            internal readonly Dictionary<string, FacilityLoadout> Loadouts = new Dictionary<string, FacilityLoadout>(StringComparer.Ordinal);
            internal readonly Dictionary<string, FacilityGameMode> Modes = new Dictionary<string, FacilityGameMode>(StringComparer.Ordinal);
            internal readonly List<SecLockDef> Locks = new List<SecLockDef>();

            internal static Content Read()
            {
                var c = new Content();
                foreach (var a in ContentTables.ByExtRef.Values)
                {
                    if (a == null) continue;
                    if (a is FacilityLevel l) { if (!c.Levels.ContainsKey(l.name)) c.Levels.Add(l.name, l); }
                    else if (a is FacilityLoadout fl) { if (!loadouts.ContainsKey(fl) && !c.Loadouts.ContainsKey(fl.name)) c.Loadouts.Add(fl.name, fl); }
                    else if (a is FacilityGameMode m) { if (!c.Modes.ContainsKey(m.name)) c.Modes.Add(m.name, m); }
                    else if (a is SecLockDef s) c.Locks.Add(s);
                }
                c.Locks.Sort((x, y) => string.CompareOrdinal(x.name, y.name));
                return c;
            }

            /// <summary>the game's lock a card opens exactly, or null</summary>
            internal SecLockDef Lock(string card)
            {
                foreach (var s in Locks)
                {
                    var id = s.id;
                    if (card == "WRH" ? id.type == SecID.Type.Special && id.specialID == "WRH"
                                      : id.type == SecID.Type.Numbered && "L" + id.numberLevel == card) return s;
                }
                return null;
            }
        }

        /// <summary>TubeKit's two game modes, copied from the game's at every content initialization</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        static bool BuildModes(Content content, out string why)
        {
            why = null;
            if (!content.Modes.TryGetValue(GameCampaignMode, out var campaign) || !content.Modes.TryGetValue(GameFreePlayMode, out var free))
            {
                why = "the game has no " + GameCampaignMode + " or " + GameFreePlayMode + " game mode";
                return false;
            }
            CampaignMode = CopyMode(campaign, CampaignModeId, "TubeKit Campaign", CampaignMode);
            CampaignMode.campaignProgress = false;
            CampaignMode.canSaveAndQuit = false;
            CampaignMode.pauseMenuRequireConfirmation = true;
            CampaignMode.pauseMenuReturnToHubDesc = PauseText;
            FreePlayMode = CopyMode(free, FreePlayModeId, "TubeKit Free Play", FreePlayMode);
            FreePlayMode.campaignProgress = false;
            FreePlayMode.canSaveAndQuit = false;
            return true;
        }

        static FacilityGameMode CopyMode(FacilityGameMode from, string id, string name, FacilityGameMode old)
        {
            if (old != null) UnityEngine.Object.Destroy(old);
            var m = UnityEngine.Object.Instantiate(from);
            m.name = name;
            m.hideFlags = HideFlags.DontUnloadUnusedAsset;
            m.RefId = ExternalReference.Create(id);
            m.extension = new CampaignModeExtension();
            ContentTables.AddRef(m, id);
            return m;
        }

        // ------------------------------------------------------------------------------------------------ one campaign
        /// <summary>builds and resolves one campaign. Returns why it cannot be listed, or null</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        static string Apply(CampaignEntry e, Content content)
        {
            var s = e.Spec;
            string at = "campaign " + s.Id;
            if (e.Mod.Status.State == FeatureState.Off) return "its mod is off";
            if (!e.Checked)
            {
                e.Checked = true;
                var msgs = new List<CampaignMessage>();
                bool ok = CampaignRules.Check(s, l => content.Levels.ContainsKey(l), msgs);
                foreach (var m in msgs) e.Say(m.Severity, m.Text);
                if (!ok) e.RouteError = msgs.First(m => m.Severity == CampaignSeverity.Error).Text;
                string build = CampaignRules.BuildProblem(s, TubeGame.Info.GameBuild);
                if (build != null) e.Say(CampaignSeverity.Warning, build);
                if (ok && s.Stages.Any(x => x.Loot != null || x.Enemies != null)) CampaignStageGame.Check(e, content);
            }
            if (e.RouteError != null) return e.RouteError;
            foreach (var st in s.Stages)
                foreach (var l in st.Levels)
                    if (!content.Levels.ContainsKey(l)) return $"{at}: {l} is not a Facility level of this game.";
            // the biome, its stages, and the campaign
            if (e.Biome == null)
            {
                e.Biome = ScriptableObject.CreateInstance<FacilityBiome>();
                e.Biome.hideFlags = HideFlags.DontUnloadUnusedAsset;
                e.Biome.name = s.Id;
                e.Biome.RefId = ExternalReference.Create(e.BiomeId);
            }
            e.Biome.displayName = s.Name;
            e.Biome.preview = ContentTables.EmptyReference<InternalReference<Texture2D>>();
            var first = content.Levels[s.Stages[0].Levels[0]];
            e.Biome.area = first.biome.TryGetAsset(out FacilityBiome gameBiome) ? gameBiome.area : default;
            var stages = new FacilityBiome.Stage[s.Stages.Count];
            for (int i = 0; i < stages.Length; i++) stages[i] = Stage(e, i + 1, content);
            e.Biome.stages = stages;
            ContentTables.AddRef(e.Biome, e.BiomeId);
            if (e.Campaign == null)
            {
                e.Campaign = ScriptableObject.CreateInstance<FacilityCampaign>();
                e.Campaign.hideFlags = HideFlags.DontUnloadUnusedAsset;
                e.Campaign.name = s.Id;
                e.Campaign.RefId = ExternalReference.Create(e.ContentId);
                byAsset[e.Campaign] = e;
            }
            byId[e.ContentId] = e;
            e.Campaign.displayName = s.Name;
            e.Campaign.description = s.Description ?? "";
            e.Campaign.preview = ContentTables.EmptyReference<InternalReference<Texture2D>>();
            e.Campaign.biomes = new[] { ExternalReference<FacilityBiome>.Create(e.BiomeId) };
            // the banner, once
            if (!e.BannerTried)
            {
                e.BannerTried = true;
                if (s.Banner != null)
                {
                    e.Banner = Picture(e, s.Banner, "banner", "TubeKit's plain banner is used");
                }
            }
            // the loadouts
            foreach (var old in e.Loadouts) if (old.Asset != null) loadouts.Remove(old.Asset);
            var kept = new List<LoadoutEntry>();
            foreach (var ls in s.Loadouts)
            {
                var le = e.Loadouts.FirstOrDefault(x => x.Spec == ls) ?? new LoadoutEntry { Campaign = e, Spec = ls };
                if (BuildLoadout(e, le, content)) kept.Add(le);
            }
            e.Loadouts.Clear();
            e.Loadouts.AddRange(kept);
            if (kept.Count == 0) return at + ": no loadout is left.";
            foreach (var le in kept) loadouts[le.Asset] = le;
            return null;
        }

        static Sprite Picture(CampaignEntry e, string file, string what, string fallback)
        {
            string at = "campaign " + e.Spec.Id;
            var sprite = VendoIcons.FromFile(Path.Combine(e.Folder, file), false, e.Spec.Id + " " + what, out string why);
            if (sprite == null)
            {
                e.Say(CampaignSeverity.Warning, $"{at}: {what} {file} cannot be used: {why}. {fallback}.");
                return null;
            }
            if (sprite.texture.width > 2048 || sprite.texture.height > 2048)
            {
                e.Say(CampaignSeverity.Warning, $"{at}: {what} {file} is {sprite.texture.width} x {sprite.texture.height}, larger than 2048 on a side. {fallback}.");
                return null;
            }
            return sprite;
        }

        static FacilityBiome.Stage Stage(CampaignEntry e, int number, Content content)
        {
            var spec = e.Stage(number);
            var stage = new FacilityBiome.Stage();
            var main = content.Levels[spec.Levels[0]];
            ContentTables.SetField(stage, "level", ExternalReference<FacilityLevel>.Create(main.RefId.RefId));
            ContentTables.SetField(stage, "hasVariations", spec.Levels.Count > 1);
            var vars = new FacilityBiome.Stage.LevelVariation[spec.Levels.Count - 1];
            for (int i = 1; i < spec.Levels.Count; i++)
                vars[i - 1] = new FacilityBiome.Stage.LevelVariation
                {
                    level = ExternalReference<FacilityLevel>.Create(content.Levels[spec.Levels[i]].RefId.RefId),
                    probabilityWeight = 1f,
                    minPlayCount = 0,
                    minPlayerLevel = 0,
                };
            ContentTables.SetField(stage, "levelVariants", vars);
            var warps = new List<FacilityBiome.Stage.Warp>();
            if (spec.DoorTo.HasValue)
            {
                var lk = content.Lock(spec.DoorCard);
                if (lk == null)
                    e.Say(CampaignSeverity.Warning, $"campaign {e.Spec.Id}, stage {number}: this game has no lock for keycardDoor.card {spec.DoorCard}, so keycardDoor is left out.");
                else
                    warps.Add(new FacilityBiome.Stage.Warp { toOtherBiome = false, toStage = spec.DoorTo.Value - 1, doorLock = ExternalReference<SecLockDef>.Create(lk.RefId.RefId) });
            }
            stage.warps = warps.ToArray();
            return stage;
        }

        // ------------------------------------------------------------------------------------------------ loadouts
        [MethodImpl(MethodImplOptions.NoInlining)]
        static bool BuildLoadout(CampaignEntry e, LoadoutEntry le, Content content)
        {
            var ls = le.Spec;
            string at = $"campaign {e.Spec.Id}, loadout {ls.Key}";
            le.ContentId = e.Mod.ContentId("FacilityLoadout", e.Spec.Id + "." + ls.Key);
            if (ls.Game != null)
            {
                if (!content.Loadouts.TryGetValue(ls.Game, out var game))
                {
                    e.Say(CampaignSeverity.Warning, $"{at}: {ls.Game} is not a loadout of this game, so it is left out.");
                    return false;
                }
                if (ls.Price == null)
                {
                    le.Asset = game;
                    le.Ours = false;
                    le.Price = game.paid ? game.cost : 0;
                    return true;
                }
                if (le.Asset == null || !le.Ours)
                {
                    le.Asset = UnityEngine.Object.Instantiate(game);
                    le.Asset.hideFlags = HideFlags.DontUnloadUnusedAsset;
                    le.Asset.name = e.Spec.Id + "." + ls.Key;
                    le.Asset.RefId = ExternalReference.Create(le.ContentId);
                }
                le.Ours = true;
                le.Price = ls.Price.Value;
                le.Asset.paid = le.Price > 0;
                le.Asset.cost = le.Price;
                le.Asset.forGameModes = Modes();
                ContentTables.AddRef(le.Asset, le.ContentId);
                return true;
            }
            if (le.Asset == null || !le.Ours)
            {
                le.Asset = ScriptableObject.CreateInstance<FacilityLoadout>();
                le.Asset.hideFlags = HideFlags.DontUnloadUnusedAsset;
                le.Asset.name = e.Spec.Id + "." + ls.Key;
                le.Asset.RefId = ExternalReference.Create(le.ContentId);
                le.Group = ScriptableObject.CreateInstance<LootGroup>();
                le.Group.hideFlags = HideFlags.DontUnloadUnusedAsset;
                le.Group.name = e.Spec.Id + "." + ls.Key;
                le.Group.RefId = ExternalReference.Create(e.Mod.ContentId("LootGroup", e.Spec.Id + "." + ls.Key));
                if (ls.Picture != null) le.Picture = Picture(e, ls.Picture, "picture of loadout " + ls.Key, "The game's plain loadout picture is used");
            }
            le.Ours = true;
            le.Price = ls.Price ?? 0;
            var a = le.Asset;
            a.displayName = ls.Name;
            a.description = ls.Description ?? "";
            a.previewSprite = ContentTables.EmptyReference<InternalReference<Sprite>>();
            a.source = ls.Randomized ? FacilityLoadout.Source.Procedural : FacilityLoadout.Source.LootGroup;
            a.loot = ExternalReference<LootGroup>.Create(le.Group.RefId.RefId);
            a.paid = le.Price > 0;
            a.cost = le.Price;
            a.unlockFlag = default;
            a.forGameModes = Modes();
            FillGroup(le);
            ContentTables.AddRef(a, le.ContentId);
            ContentTables.AddRef(le.Group, le.Group.RefId.RefId);
            return true;
        }

        static ExternalReference<FacilityGameMode>[] Modes() => new[]
        {
            ExternalReference<FacilityGameMode>.Create(CampaignModeId), ExternalReference<FacilityGameMode>.Create(FreePlayModeId),
        };

        /// <summary>
        /// the loadout's loot group from its items, each resolved now: game items by content ID, the mod's own items while
        /// TubeKit keeps mod items in saves. An item that does not resolve is left out with one line
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void FillGroup(LoadoutEntry le)
        {
            if (le.Group == null) return;
            var e = le.Campaign;
            string at = $"campaign {e.Spec.Id}, loadout {le.Spec.Key}";
            var list = new List<LootGroup.LootGroupEntry>();
            foreach (var it in le.Spec.Items)
            {
                string id = CampaignRules.ItemContentId(it.Item);
                if (id == null)
                {
                    string own = it.Item.Substring(CampaignRules.OwnPrefix.Length);
                    var item = e.Mod.Vendo.Items.FirstOrDefault(x => x.Definition != null && x.Definition.Id == own);
                    if (item == null)
                    {
                        e.Say(CampaignSeverity.Warning, $"{at}: {it.Item} is not an item of this mod, so it is left out.");
                        continue;
                    }
                    if (!SaveSwitch.VaultBooted)
                    {
                        e.Say(CampaignSeverity.Warning, $"{at}: mod items need [Saves] ModItemsInVault, so {it.Item} was left out.");
                        continue;
                    }
                    id = item.ContentId;
                }
                ExternalReference<ILootAsset> r;
                try { r = ExternalReference<ILootAsset>.Create(id); }
                catch (Exception) { e.Say(CampaignSeverity.Warning, $"{at}: {it.Item} is not a content ID, so it is left out."); continue; }
                if (!r.TryGetAsset(out ILootAsset _))
                {
                    e.Say(CampaignSeverity.Warning, $"{at}: {it.Item} is not an item, loot table, or loot group of this game, so it is left out.");
                    continue;
                }
                list.Add(new LootGroup.LootGroupEntry { loot = r, probability = 1f, multiple = it.Count > 1, minCount = it.Count, maxCount = it.Count + 1 });
            }
            le.Group.loot = list.ToArray();
        }

        // ------------------------------------------------------------------------------------------------ pictures
        /// <summary>TubeKit's plain banner, 1024 x 228: a dark slate band with a thin line of brass at its foot</summary>
        internal static Sprite PlainBanner()
        {
            if (plainBanner != null) return plainBanner;
            const int w = 1024, h = 228;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, true) { name = "TubeKit plain banner", wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float t = (float)x / (w - 1);
                    byte r = (byte)(30 + 14 * t), g = (byte)(38 + 14 * t), b = (byte)(46 + 16 * t);
                    if (y < 6) { r = 176; g = 140; b = 64; }
                    px[y * w + x] = new Color32(r, g, b, 255);
                }
            tex.SetPixels32(px);
            tex.Apply(true, true);
            tex.hideFlags = HideFlags.DontUnloadUnusedAsset;
            plainBanner = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
            plainBanner.name = "TubeKit plain banner";
            plainBanner.hideFlags = HideFlags.DontUnloadUnusedAsset;
            return plainBanner;
        }

        // ------------------------------------------------------------------------------------------------ the hooks
        static CampaignRun Info(FacilityRun run, RunInfo ri)
        {
            var lvl = run.GetCurrentLevel();
            int score = 0;
            try { score = run.GetTotalScore(); } catch (Exception) { }
            return new CampaignRun
            {
                Campaign = ri.Entry.Handle,
                Stage = ri.Stage,
                Level = lvl?.GetLevel()?.name,
                LevelSeed = lvl != null ? lvl.seed : 0,
                FreePlay = ri.FreePlay,
                Died = lvl?.results != null && lvl.results.endType == FacilityRun.Level.Results.End.Died,
                ReturningToHub = lvl?.results != null && lvl.results.returningToHub,
                Score = score,
            };
        }

        internal static void RunStarted(FacilityRun run)
        {
            var ri = RunOf(run);
            if (ri == null) return;
            // the loadout's items again, now: a mod item's state may have changed since the listing
            var le = Loadout(run.config.GetLoadout());
            if (le != null && le.Ours) Safe.Run(ri.Entry.Mod.Log, "the loadout's items", () => FillGroup(le));
            if (!ri.FreePlay) CampaignSaves.CountRun(ri.Entry.ContentId);
            KitLog.Info($"campaigns: a {(ri.FreePlay ? "free play" : "campaign")} run of {ri.Entry.Spec.Id} starts at stage {ri.Stage}");
            var hook = ri.Entry.Handle.Definition.OnRunStart;
            if (hook != null) Safe.Run(ri.Entry.Mod.Log, "OnRunStart", () => hook(Info(run, ri)));
        }

        internal static void StageFinished(FacilityRun run, FacilityRun.Level level)
        {
            var ri = RunOf(run);
            if (ri == null) return;
            var hook = ri.Entry.Handle.Definition.OnStageFinished;
            if (hook != null) Safe.Run(ri.Entry.Mod.Log, "OnStageFinished", () => hook(Info(run, ri)));
        }

        internal static void RunFinished(FacilityRun run)
        {
            var ri = RunOf(run);
            if (ri == null) return;
            var info = Info(run, ri);
            if (!ri.FreePlay)
            {
                bool finished = !info.Died && info.ReturningToHub && CampaignRules.NextOf(ri.Entry.Spec, ri.Stage) == 0;
                CampaignSaves.CountEnd(ri.Entry.ContentId, info.Died, finished, ri.Stage, info.Score);
            }
            var hook = ri.Entry.Handle.Definition.OnRunFinished;
            if (hook != null) Safe.Run(ri.Entry.Mod.Log, "OnRunFinished", () => hook(info));
        }

        internal static bool Difficulty(FacilityRun run, out DifficultyManager.Difficulty d)
        {
            d = DifficultyManager.Difficulty.Normal();
            var ri = RunOf(run);
            if (ri == null) return false;
            switch (ri.Entry.Spec.Difficulty)
            {
                case CampaignRules.DifficultyEasy: d = DifficultyManager.Difficulty.Easy(); break;
                case CampaignRules.DifficultyHard: d = DifficultyManager.Difficulty.Hard(); break;
                default: d = DifficultyManager.Difficulty.Normal(); break;
            }
            return true;
        }
    }

    /// <summary>TubeKit's extension of its two game modes: the campaign's difficulty, and the mod's hooks</summary>
    [Serializable]
    internal sealed class CampaignModeExtension : FacilityGameModeExtension
    {
        public override void OnRunStart(FacilityRun run) => CampaignSystem.RunStarted(run);

        public override void OnLevelFinished(FacilityRun run, FacilityRun.Level level) => CampaignSystem.StageFinished(run, level);

        public override void OnRunFinished(FacilityRun run) => CampaignSystem.RunFinished(run);

        public override bool OverrideDifficulty(FacilityRun run, out DifficultyManager.Difficulty difficulty) => CampaignSystem.Difficulty(run, out difficulty);
    }
}
