using System.Collections.Generic;

namespace TubeKit
{
    /// <summary>
    /// A VendO item in the Hub and the Facility: its price, the player level that unlocks it, and the Facility levels whose
    /// VendOs can carry it on a chip. Set it as <see cref="VendoItemDefinition.Hub"/>. Every kind is sold: rounds,
    /// magazines, and guns made from a game item, and props and attachments TubeKit builds, which need a
    /// <see cref="Price"/>. It works only while TubeKit keeps mod items in saves (<c>[Saves] ModItemsInVault</c> in
    /// TubeKit's config): with that off, the item stays sandbox only and one log line says why. An item without it is not
    /// in the Hub or the Facility.
    /// </summary>
    public sealed class HubOptions
    {
        /// <summary>
        /// The price in Meat, Mustard, and Metal. For an item made from a game item, null, or a resource left null, is the
        /// template's. A prop or an attachment needs a price with at least one resource, and a resource left null is 0.
        /// 0, 0, 0 is free. The RecyclR pays back the game's share of it, so there is no recycle value to set.
        /// </summary>
        public ResourcePrice Price { get; set; }

        /// <summary>
        /// The player level, 1 to 30, from which the Hub's VendO and the Facility's VendOs list the item. 1 lists it from
        /// the start. Null: no level unlock.
        /// </summary>
        public int? UnlockLevel { get; set; }

        /// <summary>The Facility levels whose VendOs can carry the item on a chip. Null: no chip.</summary>
        public ChipOptions Chip { get; set; }

        internal HubOptions Copy() => new HubOptions
        {
            Price = Price == null ? null : new ResourcePrice { Meat = Price.Meat, Mustard = Price.Mustard, Metal = Price.Metal },
            UnlockLevel = UnlockLevel,
            Chip = Chip == null ? null : new ChipOptions { Levels = new List<string>(Chip.Levels ?? new List<string>()), Chance = Chip.Chance },
        };
    }

    /// <summary>
    /// A price in the game's three resources. Each is 0 to 30,000. Null is the template's, or 0 for a prop or an attachment.
    /// </summary>
    public sealed class ResourcePrice
    {
        /// <summary>The Meat the VendO charges, 0 to 30,000. Null: the template's, or 0 for a prop or an attachment.</summary>
        public int? Meat { get; set; }

        /// <summary>The Mustard the VendO charges, 0 to 30,000. Null: the template's, or 0 for a prop or an attachment.</summary>
        public int? Mustard { get; set; }

        /// <summary>The Metal the VendO charges, 0 to 30,000. Null: the template's, or 0 for a prop or an attachment.</summary>
        public int? Metal { get; set; }
    }

    /// <summary>Where the item can turn up on a chip in a VendO of a Facility run.</summary>
    public sealed class ChipOptions
    {
        /// <summary>
        /// The Facility levels, by asset name (<see cref="FacilityLevels"/>) or full content ID, or
        /// <see cref="FacilityLevels.All"/> for every campaign level with a VendO. Empty: no chip.
        /// </summary>
        public IList<string> Levels { get; set; } = new List<string>();

        /// <summary>
        /// The chance, above 0 and at most 1, that one VendO of those levels carries the item. Default 0.25. The roll is
        /// TubeKit's own, on top of the game's loot, and the game's chips are the same with and without it.
        /// </summary>
        public float Chance { get; set; } = 0.25f;
    }

    /// <summary>The campaign's Facility levels by asset name, for <see cref="ChipOptions.Levels"/>.</summary>
    public static class FacilityLevels
    {
        /// <summary>Upper Reach, stage 1. One VendO.</summary>
        public const string UpperReach = "FLevel_Bunker1_UpperReach";

        /// <summary>Infected Reach, stage 1, a variant that can take Upper Reach's place. One VendO.</summary>
        public const string InfectedReach = "FLevel_Bunker1_InfectedReach";

        /// <summary>Offices, stage 2. Two or three VendOs.</summary>
        public const string Offices = "FLevel_Bunker2_Offices";

        /// <summary>Warehouses, stage 3. Two or three VendOs in each of its two parts.</summary>
        public const string Warehouses = "FLevel_Bunker3_Warehouses";

        /// <summary>Habs, stage 4. One or two VendOs.</summary>
        public const string Habs = "FLevel_Bunker4_Habs";

        /// <summary>Stilts, stage 5. One to three VendOs.</summary>
        public const string Stilts = "FLevel_Bunker5_Stilts";

        /// <summary>Bridge, stage 6. It has no VendO, so no chip turns up there.</summary>
        public const string Bridge = "FLevel_Bunker6_Bridge";

        /// <summary>Every campaign level with a VendO.</summary>
        public const string All = "all";
    }
}
