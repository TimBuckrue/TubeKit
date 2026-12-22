using System;
using System.Collections.Generic;
using System.Linq;
using TubeKit.Backend;

namespace TubeKit
{
    /// <summary>
    /// A custom Facility campaign: a row on the Hub's Facility panel after the game's own, its loadouts with an entry
    /// price, and its stages in order. Add it with <see cref="ModCampaigns.Add"/>, or write it in <c>campaigns.json</c>
    /// and read that with <see cref="ModCampaigns.LoadFile"/>.
    /// </summary>
    /// <remarks>
    /// A campaign run is the game's campaign with the creator's route: the player brings their Hub kit, pays the
    /// loadout's price, gets the loadout in the first stage's container, and earns experience at the normal rate. It
    /// sets no unlock, finds no merchant, counts in no statistics or run history, and cannot be saved and quit: quitting
    /// ends the run. Upgrades use the game's defaults, as the game does outside its main campaign. The campaign is also
    /// listed in free play, where each stage is one level by free play's rules.
    /// </remarks>
    public sealed class CampaignDefinition
    {
        /// <summary>The campaign's ID: letters, digits, and underscores, unique in the mod. Keep it once released.</summary>
        public string Id { get; set; }

        /// <summary>The name on the row. Required.</summary>
        public string Name { get; set; }

        /// <summary>The line under the name. Two short lines fit.</summary>
        public string Description { get; set; } = "";

        /// <summary>
        /// The row's banner, a PNG or JPG file in the mod's folder (a path relative to it, or beside campaigns.json for a
        /// file's campaign). 1024 x 228 shows whole. Null: TubeKit's plain banner.
        /// </summary>
        public string BannerFile { get; set; }

        /// <summary>The player level, 1 to 30, from which the campaign can be played. Below it the row says so.</summary>
        public int MinPlayerLevel { get; set; } = 1;

        /// <summary>The damage settings of the run, as the game's three presets.</summary>
        public CampaignDifficulty Difficulty { get; set; } = CampaignDifficulty.Normal;

        /// <summary>
        /// The campaign seed the stages' seeds were baked from (<see cref="BakeSeeds"/>), kept as a record. The run never
        /// reads it: each stage plays its own <see cref="CampaignStage.Seed"/>.
        /// </summary>
        public int? Seed { get; set; }

        /// <summary>
        /// The game build the fixed floors were set on, such as "v200599". When the running build differs, one log line
        /// says the floors may look different. Null: not recorded.
        /// </summary>
        public string GameBuild { get; set; }

        /// <summary>The loadouts, 1 to 12. The first is selected by default.</summary>
        public IList<CampaignLoadout> Loadouts { get; } = new List<CampaignLoadout>();

        /// <summary>The stages, 1 to 99, in order. A level may be in several stages.</summary>
        public IList<CampaignStage> Stages { get; } = new List<CampaignStage>();

        /// <summary>Called when a run of the campaign starts, in a campaign run and in free play.</summary>
        public Action<CampaignRun> OnRunStart { get; set; }

        /// <summary>Called when the player leaves a stage alive, to the next stage or the Hub.</summary>
        public Action<CampaignRun> OnStageFinished { get; set; }

        /// <summary>Called when the run ends: the player died, or went home.</summary>
        public Action<CampaignRun> OnRunFinished { get; set; }

        /// <summary>
        /// Gives the stages seeds from one campaign seed, and keeps that seed in <see cref="Seed"/>. Each stage's number is
        /// its own after this, so inserting or moving a stage later changes no floor already chosen.
        /// </summary>
        /// <param name="campaignSeed">The campaign seed, 0 to 2147483646.</param>
        /// <param name="onlyRandom">True: only the stages left random get a seed.</param>
        public void BakeSeeds(int campaignSeed, bool onlyRandom = false)
        {
            if (campaignSeed < 0 || campaignSeed > CampaignRules.MaxSeed) throw new ArgumentOutOfRangeException(nameof(campaignSeed), "A campaign seed is 0 to 2147483646.");
            Seed = campaignSeed;
            for (int i = 0; i < Stages.Count; i++)
                if (Stages[i] != null && (!onlyRandom || !Stages[i].Seed.HasValue)) Stages[i].Seed = CampaignSeeds.StageSeed(campaignSeed, i + 1);
        }
    }

    /// <summary>The damage settings of a campaign's runs: the game's three presets.</summary>
    public enum CampaignDifficulty
    {
        /// <summary>The player takes less damage.</summary>
        Easy = 0,

        /// <summary>The game's normal damage.</summary>
        Normal = 1,

        /// <summary>Enemies take less damage.</summary>
        Hard = 2,
    }

    /// <summary>
    /// A loadout of a campaign: one of the game's (<see cref="Game"/>), or the campaign's own with its items. The items
    /// come in the first stage's container, as the game's loadouts do.
    /// </summary>
    public sealed class CampaignLoadout
    {
        /// <summary>The loadout's ID in the campaign: letters, digits, and underscores. Not used for a game loadout.</summary>
        public string Id { get; set; }

        /// <summary>A game loadout by asset name, such as "FLoadout_0_Scavenger". Null: the campaign's own loadout.</summary>
        public string GameLoadout { get; set; }

        /// <summary>The name on the loadout's tile. Required for an own loadout.</summary>
        public string Name { get; set; }

        /// <summary>The line on the tile.</summary>
        public string Description { get; set; } = "";

        /// <summary>A square PNG or JPG in the mod's folder for the tile, 512 x 512. Null: the game's plain picture.</summary>
        public string PictureFile { get; set; }

        /// <summary>
        /// The entry price in Money, 0 or more, like the game's own loadouts. The game shows it on the tile and charges it
        /// when the run starts and again at a restart. Null: free for an own loadout, the game's own price for a game
        /// loadout. Free play never charges.
        /// </summary>
        public int? Price { get; set; }

        /// <summary>The items. Empty: the player starts with what they bring.</summary>
        public IList<LoadoutItem> Items { get; } = new List<LoadoutItem>();

        /// <summary>True: the first stage's level rolls the loadout, as the game's Randomized loadout does. No items then.</summary>
        public bool Randomized { get; set; }

        /// <summary>A game loadout in the campaign.</summary>
        /// <param name="assetName">The game loadout's asset name, such as "FLoadout_0_Scavenger".</param>
        /// <param name="price">A price in Money of the campaign's own, or null for the game's.</param>
        /// <returns>The loadout.</returns>
        public static CampaignLoadout Game(string assetName, int? price = null) => new CampaignLoadout { GameLoadout = assetName, Price = price };
    }

    /// <summary>An item of a loadout, given <see cref="Count"/> times.</summary>
    public sealed class LoadoutItem
    {
        /// <summary>
        /// A game item, loot table, or loot group by its content path ("G17Gen3", "LootTable/FLoadout_1_ShotgunTable") or
        /// full content ID, or <c>own:&lt;id&gt;</c> for the mod's own item.
        /// </summary>
        public string Item { get; set; }

        /// <summary>How many, 1 to 99.</summary>
        public int Count { get; set; } = 1;

        /// <summary>A game item, loot table, or loot group.</summary>
        /// <param name="contentPath">Its content path or full content ID.</param>
        /// <param name="count">How many, 1 to 99.</param>
        /// <returns>The item.</returns>
        public static LoadoutItem Game(string contentPath, int count = 1) => new LoadoutItem { Item = contentPath, Count = count };

        /// <summary>The mod's own item, by its ID in the mod.</summary>
        /// <param name="id">The item's ID.</param>
        /// <param name="count">How many, 1 to 99.</param>
        /// <returns>The item.</returns>
        public static LoadoutItem Own(string id, int count = 1) => new LoadoutItem { Item = CampaignRules.OwnPrefix + id, Count = count };
    }

    /// <summary>One stage of a campaign: a level, how the player may leave it, its seed, and what its floors hold.</summary>
    public sealed class CampaignStage
    {
        /// <summary>The value of <see cref="Next"/> that ends the run there.</summary>
        public const int End = 0;

        /// <summary>
        /// The stage's level by asset name (<see cref="FacilityLevels"/>), or several for a random pick each run, with
        /// equal chances.
        /// </summary>
        public IList<string> Levels { get; } = new List<string>();

        /// <summary>The stage's one level. Setting it replaces <see cref="Levels"/>.</summary>
        public string Level
        {
            get => Levels.Count > 0 ? Levels[0] : null;
            set { Levels.Clear(); if (value != null) Levels.Add(value); }
        }

        /// <summary>The label on the title card and on the exit signs. Null: the campaign's name and the stage number.</summary>
        public string Label { get; set; }

        /// <summary>
        /// The stage's seed, 0 to 2147483646: the same floor, loot, enemies, and weather every run, for one game build.
        /// Null: random every run.
        /// </summary>
        public int? Seed { get; set; }

        /// <summary>What the extraction room lets the player take home.</summary>
        public ExtractRule Extract { get; set; } = ExtractRule.Container;

        /// <summary>The stage the next level exit leads to: a later stage number, or <see cref="End"/>. Null: the following stage, and the end for the last.</summary>
        public int? Next { get; set; }

        /// <summary>The key card door's destination and card, on the five levels whose extraction room has one. Null: no door.</summary>
        public KeycardDoor KeycardDoor { get; set; }

        /// <summary>What the stage's VendOs and rooms can hold. Null: the game's loot for the level.</summary>
        public StageLoot Loot { get; set; }

        /// <summary>Which enemies the stage spawns. Null: the game's enemies for the level.</summary>
        public StageEnemies Enemies { get; set; }
    }

    /// <summary>What a stage's extraction room lets the player take home.</summary>
    public enum ExtractRule
    {
        /// <summary>The game's rule: the gate on the way home destroys what the player carries, and the container's contents come home.</summary>
        Container = 0,

        /// <summary>The gate is off: everything the player carries comes home.</summary>
        Everything = 1,

        /// <summary>No way home from this stage: go on or die.</summary>
        None = 2,
    }

    /// <summary>A stage's key card door: the stage it leads to, and the card that opens it.</summary>
    public sealed class KeycardDoor
    {
        /// <summary>A later stage number.</summary>
        public int To { get; set; }

        /// <summary>The card. A numbered card opens its level and every lower one.</summary>
        public Keycard Card { get; set; }
    }

    /// <summary>The game's key cards.</summary>
    public enum Keycard
    {
        /// <summary>Level 0.</summary>
        L0 = 0,
        /// <summary>Level 1.</summary>
        L1 = 1,
        /// <summary>Level 2.</summary>
        L2 = 2,
        /// <summary>Level 3.</summary>
        L3 = 3,
        /// <summary>Level 4.</summary>
        L4 = 4,
        /// <summary>Level 5.</summary>
        L5 = 5,
        /// <summary>Level 6.</summary>
        L6 = 6,
        /// <summary>Level 7.</summary>
        L7 = 7,
        /// <summary>The Warehouses' special card, carried by its boss.</summary>
        WRH = 8,
    }

    /// <summary>A campaign the mod added: its definition, its content ID, and whether it is on the Hub's panel.</summary>
    public sealed class CampaignHandle
    {
        internal CampaignHandle(TubeMod mod, CampaignDefinition definition, string contentId)
        {
            Mod = mod;
            Definition = definition;
            ContentId = contentId;
            Status = new Feature("campaign " + (definition.Name ?? definition.Id), FeatureState.Waiting, "the game's content system is not up yet");
        }

        /// <summary>The mod that added the campaign.</summary>
        public TubeMod Mod { get; }

        /// <summary>The definition as TubeKit read it.</summary>
        public CampaignDefinition Definition { get; }

        /// <summary>The campaign's content ID, <c>extref://&lt;module&gt;/FacilityCampaign/&lt;id&gt;</c>.</summary>
        public string ContentId { get; }

        /// <summary>
        /// <see cref="FeatureState.Available"/> when the campaign is on the panel, <see cref="FeatureState.Unavailable"/>
        /// with the first error when a mistake leaves it out, or when TubeKit's campaigns are off on this game build.
        /// </summary>
        public Feature Status { get; }

        /// <summary>Every message TubeKit wrote about the campaign, as "error: ...", "warning: ...", or "info: ...".</summary>
        public IReadOnlyList<string> Messages
        {
            get { lock (messages) return messages.ToArray(); }
        }

        internal readonly List<string> messages = new List<string>();

        /// <summary>The name and the content ID.</summary>
        public override string ToString() => (Definition.Name ?? Definition.Id) + " (" + ContentId + ")";
    }

    /// <summary>A run of a campaign, as its hooks see it.</summary>
    public sealed class CampaignRun
    {
        internal CampaignRun() { }

        /// <summary>The campaign being played.</summary>
        public CampaignHandle Campaign { get; internal set; }

        /// <summary>The stage being played or just left, 1 for the first.</summary>
        public int Stage { get; internal set; }

        /// <summary>The level's asset name.</summary>
        public string Level { get; internal set; }

        /// <summary>The seed the level was generated from.</summary>
        public int LevelSeed { get; internal set; }

        /// <summary>True for one stage played in free play.</summary>
        public bool FreePlay { get; internal set; }

        /// <summary>True in <see cref="CampaignDefinition.OnRunFinished"/> when the player died.</summary>
        public bool Died { get; internal set; }

        /// <summary>True when the player left the stage for the Hub.</summary>
        public bool ReturningToHub { get; internal set; }

        /// <summary>The run's total score so far.</summary>
        public int Score { get; internal set; }
    }
}
