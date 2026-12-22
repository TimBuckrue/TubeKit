using System.Collections.Generic;

namespace TubeKit
{
    /// <summary>
    /// What a stage's floors can hold: the stage's own loot table, made from the game's table for the stage's level
    /// (<see cref="FromGame"/>) or from nothing, for the VendOs and the rooms alike. The game's own tables never change:
    /// TubeKit hands the level generator a table of its own while the stage generates. The <c>loot</c> block of
    /// <c>campaigns.json</c> in code (docs\CAMPAIGNS.md, "Loot").
    /// </summary>
    /// <remarks>
    /// The steps run in this order: the game's entries (or none), the weather's own loot, <see cref="Presets"/>,
    /// <see cref="Remove"/>, <see cref="Weights"/>, then <see cref="Add"/>. Game assets are named by asset name, content
    /// path, or content ID. A mod item is <c>own:&lt;id&gt;</c> or another mod's content ID, and needs
    /// <c>[Saves] ModItemsInVault</c>, as every mod item in the Facility does.
    /// </remarks>
    /// <example>
    /// <code>
    /// var loot = new StageLoot { FromGame = true, TotalBudgetTimes = 1.2 };
    /// loot.Presets.Add(LootPreset.MoreAmmo);
    /// loot.Remove.Add(new LootRule { Loot = "LP_FIrearmBase_2-6_Sparse", ItemSource = "LF_Revolvers" });
    /// var hot9 = new LootEntry { Loot = "LP_FIrearmBase_2-6_Sparse", Weight = 1.5 };
    /// hot9.Places.Add(LootPlaces.VendO);
    /// hot9.Items.Add(WeightedId.Of("own:Hot9", 2));
    /// hot9.Items.Add(WeightedId.Of("G17Gen3"));
    /// loot.Add.Add(hot9);
    /// stage.Loot = loot;
    /// </code>
    /// </example>
    public sealed class StageLoot
    {
        /// <summary>True (the default): start from the game's loot table for the stage's level. False: from no entry.</summary>
        public bool FromGame { get; set; } = true;

        /// <summary>The level's whole budget, 0 to 1000000. Null: the game table's, times <see cref="TotalBudgetTimes"/>.</summary>
        public int? TotalBudget { get; set; }

        /// <summary>The budget of one roll, 1 to 1000000. Null: the game table's, times <see cref="PerRollBudgetTimes"/>.</summary>
        public int? PerRollBudget { get; set; }

        /// <summary>A multiplier on the game table's whole budget, above 0 and up to 100. Not with <see cref="TotalBudget"/>.</summary>
        public double? TotalBudgetTimes { get; set; }

        /// <summary>A multiplier on the game table's budget of one roll, above 0 and up to 100. Not with <see cref="PerRollBudget"/>.</summary>
        public double? PerRollBudgetTimes { get; set; }

        /// <summary>True (the default): the run's weather adds its own loot, as the game's does (cryo grenades, gas masks).</summary>
        public bool WeatherLoot { get; set; } = true;

        /// <summary>Changes by loot class, applied to the game's entries before <see cref="Remove"/>.</summary>
        public IList<LootPreset> Presets { get; } = new List<LootPreset>();

        /// <summary>The game's entries to take out. Each rule takes out every entry it matches.</summary>
        public IList<LootRule> Remove { get; } = new List<LootRule>();

        /// <summary>The game's entries to give a new weight. Each rule sets <see cref="LootRule.Weight"/> on every entry it matches.</summary>
        public IList<LootRule> Weights { get; } = new List<LootRule>();

        /// <summary>The entries of the stage's own.</summary>
        public IList<LootEntry> Add { get; } = new List<LootEntry>();
    }

    /// <summary>A change by loot class to the game's entries of a stage's loot table.</summary>
    public enum LootPreset
    {
        /// <summary>The weights of ammunition entries times 2.</summary>
        MoreAmmo = 0,

        /// <summary>The weights of firearm entries times 0.5.</summary>
        FewerGuns = 1,

        /// <summary>No explosive entry.</summary>
        NoExplosives = 2,

        /// <summary>No powerup entry.</summary>
        NoPowerups = 3,

        /// <summary>No firearm entry, and the weights of melee entries times 2.</summary>
        MeleeOnly = 4,

        /// <summary>Both budgets times 1.5.</summary>
        Rich = 5,

        /// <summary>Both budgets times 0.7.</summary>
        Lean = 6,
    }

    /// <summary>
    /// Matches entries of the game's loot table: by <see cref="Loot"/>, and by <see cref="ItemSource"/> and
    /// <see cref="Places"/> when they are set.
    /// </summary>
    public sealed class LootRule
    {
        /// <summary>The places (<see cref="LootPlaces"/>) whose entries it matches. Empty: every entry.</summary>
        public IList<string> Places { get; } = new List<string>();

        /// <summary>The entry's game loot asset, such as "LP_FIrearmBase_2-6_Sparse". Required.</summary>
        public string Loot { get; set; }

        /// <summary>The entry's game item source, such as "LF_Revolvers". Null: any.</summary>
        public string ItemSource { get; set; }

        /// <summary>For <see cref="StageLoot.Weights"/>: the new weight, above 0 and up to 1000.</summary>
        public double? Weight { get; set; }
    }

    /// <summary>
    /// An entry of a stage's loot table: one item (<see cref="Item"/>), one of a weighted list of items
    /// (<see cref="Items"/>), or a game loot asset (<see cref="Loot"/>) with an item source of the game's
    /// (<see cref="ItemSource"/>) or a list of items (<see cref="Items"/>).
    /// </summary>
    public sealed class LootEntry
    {
        /// <summary>Where it can roll (<see cref="LootPlaces"/>): a VendO, rooms of a loot class, or any. One at least.</summary>
        public IList<string> Places { get; } = new List<string>();

        /// <summary>The weight among the entries that can roll there, above 0 and up to 1000.</summary>
        public double Weight { get; set; } = 1;

        /// <summary>The roll's budget times this, above 0 and up to 100. A costly item needs more.</summary>
        public double BudgetTimes { get; set; } = 1;

        /// <summary>One item: a game item, <c>own:&lt;id&gt;</c>, or another mod's content ID. Not with <see cref="Loot"/> or <see cref="Items"/>.</summary>
        public string Item { get; set; }

        /// <summary>A game loot asset: a pattern such as "LP_FIrearmBase_2-6_Sparse" (a gun and its magazines), a loot table, a loot group, or money.</summary>
        public string Loot { get; set; }

        /// <summary>A game item source for <see cref="Loot"/>, such as "LF_Revolvers". Not with <see cref="Items"/>.</summary>
        public string ItemSource { get; set; }

        /// <summary>Items with weights (1 to 64): one is picked, alone, or by the pattern of <see cref="Loot"/>.</summary>
        public IList<WeightedId> Items { get; } = new List<WeightedId>();
    }

    /// <summary>The place words of a loot entry, as campaigns.json writes them.</summary>
    public static class LootPlaces
    {
        /// <summary>Every place: VendOs and every room.</summary>
        public const string Any = "any";
        /// <summary>The VendOs' chips.</summary>
        public const string VendO = "vendo";
        /// <summary>Rooms that take firearms.</summary>
        public const string Firearm = "firearm";
        /// <summary>Rooms that take melee weapons.</summary>
        public const string Melee = "melee";
        /// <summary>Rooms that take ammunition.</summary>
        public const string Ammunition = "ammunition";
        /// <summary>Rooms that take attachments.</summary>
        public const string Attachment = "attachment";
        /// <summary>Rooms that take explosives.</summary>
        public const string Explosive = "explosive";
        /// <summary>Rooms that take powerups.</summary>
        public const string Powerup = "powerup";
        /// <summary>Rooms that take tools.</summary>
        public const string Tool = "tool";
        /// <summary>Rooms that take resources and money.</summary>
        public const string Resource = "resource";
        /// <summary>Rooms that take key cards.</summary>
        public const string Security = "security";
        /// <summary>Rooms that take wearables.</summary>
        public const string Wearable = "wearable";
        /// <summary>Rooms that take belts.</summary>
        public const string Belt = "belt";
        /// <summary>Rooms that take chest rigs.</summary>
        public const string ChestRig = "chestRig";
        /// <summary>Rooms that take backpacks.</summary>
        public const string Backpack = "backpack";
        /// <summary>Rooms that take helmets.</summary>
        public const string Helmet = "helmet";
        /// <summary>Rooms that take cosmetics.</summary>
        public const string Cosmetic = "cosmetic";
    }

    /// <summary>An item, encounter, or Sosig profile by name, with a weight.</summary>
    public sealed class WeightedId
    {
        /// <summary>The name: a game asset's name, content path, or content ID, or <c>own:&lt;id&gt;</c> for an item of the mod.</summary>
        public string Id { get; set; }

        /// <summary>The weight, above 0 and up to 1000.</summary>
        public double Weight { get; set; } = 1;

        /// <summary>A name with a weight.</summary>
        /// <param name="id">The name.</param>
        /// <param name="weight">The weight, above 0 and up to 1000.</param>
        /// <returns>The pair.</returns>
        public static WeightedId Of(string id, double weight = 1) => new WeightedId { Id = id, Weight = weight };
    }

    /// <summary>
    /// Which enemies a stage's floors spawn, each setting starting from the level's own. The game's assets never change:
    /// TubeKit hands the level generator groups of its own while the stage generates. The <c>enemies</c> block of
    /// <c>campaigns.json</c> in code (docs\CAMPAIGNS.md, "Enemies").
    /// </summary>
    /// <remarks>
    /// Rooms and halls are the level's own encounter groups (Habs has two of each, and a setting applies to both).
    /// Encounters, Sosig profiles, and profile pools are the game's, by asset name, content path, or content ID.
    /// </remarks>
    /// <example>
    /// <code>
    /// var enemies = new StageEnemies { CountTimes = 1.25, Repopulate = false };
    /// enemies.RoomEncounters.Add(WeightedId.Of("EE_Bunker_GreyDogLargeMix"));
    /// var swap = new SosigSwap { From = "SProfile_Greydog_Basic_Melee" };
    /// swap.To.Add(WeightedId.Of("SProfile_Greydog_Fast"));
    /// enemies.Replace.Add(swap);
    /// stage.Enemies = enemies;
    /// </code>
    /// </example>
    public sealed class StageEnemies
    {
        /// <summary>The chance that a room spawns an encounter, 0 to 1. Null: the level's.</summary>
        public double? RoomChance { get; set; }

        /// <summary>The rooms' encounters with weights (1 to 32), in place of the level's. Empty: the level's.</summary>
        public IList<WeightedId> RoomEncounters { get; } = new List<WeightedId>();

        /// <summary>Hall patrols per hall tile, 0 to 10. Null: the level's.</summary>
        public double? HallDensity { get; set; }

        /// <summary>The fewest patrols in a patrol hall, 0 to 20. Null: the level's.</summary>
        public int? HallMin { get; set; }

        /// <summary>The most patrols in a patrol hall, 0 to 20. Null: the level's.</summary>
        public int? HallMax { get; set; }

        /// <summary>The hall patrols' encounters with weights (1 to 32), in place of the level's. Empty: the level's.</summary>
        public IList<WeightedId> HallEncounters { get; } = new List<WeightedId>();

        /// <summary>A multiplier, 0 to 10, on the room chance (at most 1) and the hall density. Null: 1.</summary>
        public double? CountTimes { get; set; }

        /// <summary>Sosig types the rooms and halls spawn as others, and those repopulation brings back.</summary>
        public IList<SosigSwap> Replace { get; } = new List<SosigSwap>();

        /// <summary>False: no civilians. Null or true: the level's.</summary>
        public bool? Civilians { get; set; }

        /// <summary>False: no boss squad (Warehouses only, whose boss carries the WRH key card). Null or true: the level's.</summary>
        public bool? Boss { get; set; }

        /// <summary>The game's Sosig profile pool that alerts call in. Null: the level's.</summary>
        public string AlertPool { get; set; }

        /// <summary>How many Sosigs the first alert calls in, 0 to 10. Null: the level's.</summary>
        public int? AlertFirst { get; set; }

        /// <summary>False: repopulation is off. Null or true: the level's.</summary>
        public bool? Repopulate { get; set; }
    }

    /// <summary>A Sosig type a stage spawns as one of others, picked by weight.</summary>
    public sealed class SosigSwap
    {
        /// <summary>The game's Sosig profile to replace, such as "SProfile_SoSecGuard_T0".</summary>
        public string From { get; set; }

        /// <summary>The profiles it becomes, with weights (1 to 16). It may name <see cref="From"/> itself to keep some.</summary>
        public IList<WeightedId> To { get; } = new List<WeightedId>();
    }
}
