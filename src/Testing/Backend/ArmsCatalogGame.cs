// The game's side of ArmsCatalog: the content listing's own reading of rounds, magazines, and guns
// (ContentList.ReadArms: each item's caliber, fit, calibers, fits, capacity, container, and action as IDs), put into the
// catalog by ContentArms.FillCatalog, so TubeKit keeps one copy of that reading. Read once per self-test run.
//
// Read here, from the definitions' public properties, and only what the listing does not hold: a gun's listed capacity,
// default rounds, and firing modes, a magazine's default round, and a round's projectiles and base velocity.
//
// Game side (v200596): ContentTables.ByType (ItemDef), ItemDef.TryGetProperty, ItemFirearmDef (Capacity, DefaultRounds,
// FiringModes), ItemRoundContainerDef.DefaultRound, ItemRoundDef (NumProjectiles, BaseProjectileVelocity).
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Footlong.Content;

namespace TubeKit.Backend
{
    internal static class ArmsCatalogGame
    {
        /// <summary>the catalog of the game's items now. Null with why when it cannot be read. Never throws</summary>
        internal static ArmsCatalog Build(out string why)
        {
            why = null;
            try
            {
                var info = TubeGame.Info;
                var notes = new ContentListFile(TubeKitInfo.Version, info.RetubedVersion, info.GameBuild, info.UnityVersion);
                var modules = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (var m in TubeMod.All) modules[m.ContentModule] = m.Name;
                var arms = ContentList.ReadArms(notes, modules);
                var catalog = new ArmsCatalog();
                arms.FillCatalog(catalog);
                if (catalog.Count == 0) { why = "the game lists no rounds, magazines, or guns"; return null; }
                Extras(catalog);
                return catalog;
            }
            catch (Exception e)
            {
                why = "the game's items could not be read (" + e.GetType().Name + ": " + e.Message + ")";
                return null;
            }
        }

        /// <summary>the fields only the catalog reads, on the entries the listing made</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        static void Extras(ArmsCatalog catalog)
        {
            if (!ContentTables.ByType.TryGetValue(typeof(ItemDef), out var items) || items == null) return;
            foreach (var a in items)
            {
                if (!(a is ItemDef item)) continue;
                try
                {
                    string id = item.RefId.RefId;
                    var e = string.IsNullOrEmpty(id) ? null : catalog.Find(id, out _);
                    if (e == null || e.Id != id) continue;
                    if (item.TryGetProperty(out ItemFirearmDef gun) && gun != null)
                    {
                        e.ListedCapacity = gun.Capacity;
                        if (gun.DefaultRounds != null)
                            foreach (var r in gun.DefaultRounds) if (r != null && !e.DefaultRounds.Contains(r.RefId.RefId)) e.DefaultRounds.Add(r.RefId.RefId);
                        if (gun.FiringModes != null)
                            foreach (var m in gun.FiringModes) if (!e.Modes.Contains(m.ToString())) e.Modes.Add(m.ToString());
                    }
                    if (item.TryGetProperty(out ItemRoundContainerDef mag) && mag != null && mag.DefaultRound != null)
                        e.DefaultRound = mag.DefaultRound.RefId.RefId;
                    if (item.TryGetProperty(out ItemRoundDef round) && round != null)
                    {
                        e.Projectiles = round.NumProjectiles;
                        e.BaseVelocity = round.BaseProjectileVelocity;
                    }
                }
                catch (Exception) { }
            }
        }
    }
}
