// COPY of src\Vendo\Backend\HubMath.cs (TubeKit). Do not edit here: edit the original and run tools\sync_unity_shared.py.
// The Unity-free rules of mod items in the Hub and the Facility: the chip's
// extra roll, which Facility levels an author's list names, the level unlock, and the RecyclR's share of a price. The
// offline test (tests\vendo\HubOffline.cs) compiles this file on .NET, and TubeKit for Unity has a copy
// (tools\sync_unity_shared.py) for the item profile's recycle line. Keep the roll's numbers: a change gives every run
// another chip.
//
//  the roll     one draw per opted-in mod item and VendO, from TubeKit's own generator: SplitMix64 of the VendO's seed
//               (the seed the game's VendoSpawner.SpawnAt gets) mixed into the FNV-1a hash of the item's content ID.
//               The game's own random is never drawn, so the game's chips of a run are the same with and without mods
//  the recycle  the game's RecyclR (VendOS\RecyclR\RecyclR.cs): an object's own price plus the price of every unfired
//               round loaded in it, then each resource times the efficiency in single precision, cut toward zero
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace TubeKit.Backend
{
    internal static class HubMath
    {
        // ------------------------------------------------------------------------------------------------ the campaign
        /// <summary>the campaign's Facility levels by asset name, in their order, and whether a VendO stands in them</summary>
        internal static readonly string[] CampaignLevels =
        {
            "FLevel_Bunker1_UpperReach", "FLevel_Bunker1_InfectedReach", "FLevel_Bunker2_Offices", "FLevel_Bunker3_Warehouses",
            "FLevel_Bunker4_Habs", "FLevel_Bunker5_Stilts", "FLevel_Bunker6_Bridge",
        };

        /// <summary>the one campaign level with no VendO</summary>
        internal const string NoVendoLevel = "FLevel_Bunker6_Bridge";

        /// <summary>the word for every campaign level with a VendO</summary>
        internal const string All = "all";

        /// <summary>the RecyclR's efficiency before any upgrade, and at the last of the ten (the game's RecyclerEfficiency)</summary>
        internal const float StartEfficiency = 0.135f, LastEfficiency = 0.5f;

        /// <summary>the chance when the author gives none</summary>
        internal const float DefaultChance = 0.25f;

        /// <summary>the package reader's limits (PackageReader.cs, the same numbers): unlock levels and the largest price</summary>
        internal const int MinUnlockLevel = 1, MaxUnlockLevel = 30, MaxPrice = 30000;

        /// <summary>the mistake for a prop or an attachment with no price, in code (the package reader says it of hub.price)</summary>
        internal const string PriceRequired = "is required for a prop or an attachment, with at least one of Meat, Mustard, and Metal.";

        /// <summary>a Facility level's asset name from a full content ID (the part after the last "/") or from a name</summary>
        internal static string AssetName(string level)
        {
            if (string.IsNullOrEmpty(level)) return "";
            int i = level.LastIndexOf('/');
            return i >= 0 ? level.Substring(i + 1) : level;
        }

        /// <summary>
        /// true when the author's list names the level the VendO stands in: by its asset name, by its full content ID in
        /// either of the game's forms, or with "all" when it is a campaign level with a VendO
        /// </summary>
        internal static bool Names(IList<string> levels, string assetName, string contentId)
        {
            if (levels == null || string.IsNullOrEmpty(assetName)) return false;
            foreach (var l in levels)
            {
                if (string.IsNullOrEmpty(l)) continue;
                if (l == All)
                {
                    if (Array.IndexOf(CampaignLevels, assetName) >= 0 && assetName != NoVendoLevel) return true;
                    continue;
                }
                if (l == assetName || (contentId != null && l == contentId)) return true;
                if (l.StartsWith("extref://", StringComparison.Ordinal) && AssetName(l) == assetName) return true;
            }
            return false;
        }

        /// <summary>
        /// null when an entry of chip.levels names a campaign level with a VendO (or is "all"), else the warning's end:
        /// "names X, which ...". gameLevels are the game's Facility levels by asset name
        /// </summary>
        internal static string LevelProblem(string entry, ICollection<string> gameLevels)
        {
            if (entry == All) return null;
            string name = AssetName(entry);
            if (gameLevels == null || !gameLevels.Contains(name)) return "names " + entry + ", which is not a Facility level of this game. It is left out.";
            if (name == NoVendoLevel) return "names " + entry + ", which has no VendO, so no chip turns up there.";
            if (Array.IndexOf(CampaignLevels, name) < 0) return "names " + entry + ", which is not in the campaign.";
            return null;
        }

        // ------------------------------------------------------------------------------------------------ the roll
        /// <summary>the seed of one item's draw at one VendO</summary>
        internal static ulong Seed(int vendoSeed, string contentId)
        {
            ulong h = 14695981039346656037UL;
            foreach (var b in Encoding.UTF8.GetBytes(contentId ?? ""))
            {
                h ^= b;
                h *= 1099511628211UL;
            }
            return h ^ ((ulong)(uint)vendoSeed * 0x9E3779B97F4A7C15UL);
        }

        /// <summary>SplitMix64's output for a state</summary>
        internal static ulong Mix(ulong z)
        {
            z += 0x9E3779B97F4A7C15UL;
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            return z ^ (z >> 31);
        }

        /// <summary>the draw, from 0 up to but not 1</summary>
        internal static double Draw(int vendoSeed, string contentId) => (Mix(Seed(vendoSeed, contentId)) >> 11) * (1.0 / 9007199254740992.0);

        /// <summary>true when the item goes onto this VendO's chip: the draw is below the chance (a chance of 1 always)</summary>
        internal static bool Wins(int vendoSeed, string contentId, float chance)
        {
            if (!(chance > 0f)) return false;
            if (chance >= 1f) return true;
            return Draw(vendoSeed, contentId) < chance;
        }

        // ------------------------------------------------------------------------------------------------ the unlock
        /// <summary>
        /// true when a player of this level sees the item: an unlock level at most the player's. The game's level is never
        /// below 1 (ExperienceManager.GetLevelAndRemainder), so an unlock level of 1 is no gate at all
        /// </summary>
        internal static bool Unlocked(int? unlockLevel, int playerLevel) => unlockLevel.HasValue && unlockLevel.Value <= Math.Max(1, playerLevel);

        // ------------------------------------------------------------------------------------------------ the recycle
        /// <summary>what the RecyclR pays for one object: its price and its unfired rounds' prices, times the efficiency</summary>
        internal static int[] Recycle(int meat, int mustard, int metal, float efficiency, IEnumerable<int[]> unfiredRounds = null)
        {
            if (unfiredRounds != null)
                foreach (var r in unfiredRounds)
                {
                    if (r == null || r.Length < 3) continue;
                    meat += r[0];
                    mustard += r[1];
                    metal += r[2];
                }
            return new[] { (int)(efficiency * (float)meat), (int)(efficiency * (float)mustard), (int)(efficiency * (float)metal) };
        }

        /// <summary>the item profile's line under the price in TubeKit for Unity</summary>
        internal static string RecycleLine(int meat, int mustard, int metal)
        {
            var a = Recycle(meat, mustard, metal, StartEfficiency);
            var b = Recycle(meat, mustard, metal, LastEfficiency);
            return "Recycles for " + Three(a) + " at the start and " + Three(b) + " at the last upgrade";
        }

        static string Three(int[] v) => string.Join(", ", Array.ConvertAll(v, x => x.ToString(CultureInfo.InvariantCulture)));

        // ------------------------------------------------------------------------------------------------ code-made options
        /// <summary>
        /// the hub options a mod set in code, checked as the package reader checks the hub block: null when they hold,
        /// else the first mistake as "path: what". needsPrice: a prop or an attachment, which has no template to take a
        /// price from, so at least one of the three must be given
        /// </summary>
        internal static string Check(int? meat, int? mustard, int? metal, int? unlockLevel, IList<string> levels, float chance, bool needsPrice = false)
        {
            if (needsPrice && !meat.HasValue && !mustard.HasValue && !metal.HasValue) return "Price: " + PriceRequired;
            foreach (var kv in new[] { new KeyValuePair<string, int?>("meat", meat), new KeyValuePair<string, int?>("mustard", mustard), new KeyValuePair<string, int?>("metal", metal) })
            {
                if (!kv.Value.HasValue) continue;
                if (kv.Value.Value < 0) return "Price." + Cap(kv.Key) + ": must be a whole number, 0 or more.";
                if (kv.Value.Value > MaxPrice)
                    return "Price." + Cap(kv.Key) + ": is above " + MaxPrice + ", more than a player can ever hold, so the item could never be bought.";
            }
            if (unlockLevel.HasValue && (unlockLevel.Value < MinUnlockLevel || unlockLevel.Value > MaxUnlockLevel))
                return "UnlockLevel: must be a whole number from " + MinUnlockLevel + " to " + MaxUnlockLevel + ".";
            if (levels != null)
                foreach (var l in levels)
                    if (string.IsNullOrEmpty(l) || l.IndexOf(' ') >= 0) return "Chip.Levels: must be Facility levels' asset names, full content IDs, or all.";
            if (!(chance > 0f) || chance > 1f || float.IsNaN(chance)) return "Chip.Chance: must be above 0 and at most 1.";
            return null;
        }

        static string Cap(string s) => char.ToUpperInvariant(s[0]) + s.Substring(1);
    }
}
