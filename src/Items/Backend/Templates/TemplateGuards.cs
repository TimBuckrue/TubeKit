// By design, no save ever holds a mod's content ID. Magazines and guns of the template kinds
// are not saved at all: their save component is switched off, and every save path skips a switched-off root
// (ObjectSerialization.SaveObjectState with rootOnly, CollectObjectsRecursively, SaveSceneState). Rounds cannot be kept
// out that way (Round.UpdateDisplay switches a live round's save component back on, and the game's chambers, magazines,
// clips, and speedloaders write the rounds they hold by ID). So:
//
//  Items.RoundSaves     postfix on the private ObjectSerialization.SerializeObjectsInternal, the one method every
//                       object save goes through (SaveObjectState, SaveObjectStates, SaveSceneState, and through them
//                       Pocket.SaveState, GridStorage.SaveState, the player's hands, wearables, and pockets). It rewrites
//                       the finished CompoundObjectState: every ObjectState.ItemDef and every reference in every
//                       component's saved state that names a mod item becomes its template's ID. That covers, read in
//                       the game's code, Chamber.SaveState (LoadedRound: SelfLoadingFirearm, BoltActionFirearm,
//                       BreachLoadingFirearm, and Revolver chambers), CyclicBolt.SaveState (RoundsOnBreeches),
//                       BoltAction.SaveState (the breech rounds), Magazine's SaveState (LoadedRounds[].ItemDef, internal
//                       magazines included), StripperClip's (LoadedRounds[].ItemDef), RevolverSpeedloader's
//                       (LoadedRounds[].ItemDef), MagazineCarrierLifter's (RoundCarriers[].RoundItemDef), StoreBox's
//                       (contents), CHIP's (StoredItems), and a loose round's own entry.
//  Items.StoreSaves     postfix on Store.SaveState, which StoreManager writes outside ObjectSerialization (the boxes for
//                       sale, by ID): the same rewrite.
//  Items.PocketCopies   prefix and finalizer on the private Pocket.RemoveFromPocket: a spawn-locked pocket hands out a
//                       copy made by a save and a restore in memory (no file). While it runs the rewrite is skipped, so
//                       the copy keeps the mod's rounds. Without it the copy holds the template's rounds.
//
// Not applied, and why: the null-round filter on RoundHolder.SetRounds and the ID remap for missing mod rounds
// (ROUNDS.md 6) only matter for a save that holds a mod round's ID, which these patches prevent. The storage read without
// a check (MAGAZINES.md, Storable.Def) is guarded by giving every template definition an ItemStorableDef, and the loot
// pick by an incidence of 0, neither of which needs a patch.
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using Footlong;
using Footlong.Content;
using Footlong.Serialization;
using HarmonyLib;

namespace TubeKit.Backend
{
    internal static class TemplateGuards
    {
        internal static Feature RoundSaves = new Feature("Items.RoundSaves", FeatureState.NotImplemented, TubeFeatures.NotYet);
        internal static Feature StoreSaves = new Feature("Items.StoreSaves", FeatureState.NotImplemented, TubeFeatures.NotYet);
        internal static Feature PocketCopies = new Feature("Items.PocketCopies", FeatureState.NotImplemented, TubeFeatures.NotYet);
        internal static int Rewrites;
        [ThreadStatic] static int copying;

        /// <summary>each guard as its own feature: one the game build moved is off with the reason, the others stay</summary>
        internal static void Install()
        {
            RoundSaves = Try("Items.RoundSaves", h =>
            {
                var m = AccessTools.Method(typeof(ObjectSerialization), "SerializeObjectsInternal");
                if (m == null) throw new MissingMethodException("ObjectSerialization", "SerializeObjectsInternal");
                h.Patch(m, postfix: new HarmonyMethod(typeof(TemplateGuards), nameof(AfterSerialize)));
            });
            StoreSaves = Try("Items.StoreSaves", h =>
            {
                var m = AccessTools.Method(typeof(Store), "SaveState", Type.EmptyTypes);
                if (m == null) throw new MissingMethodException("Store", "SaveState");
                h.Patch(m, postfix: new HarmonyMethod(typeof(TemplateGuards), nameof(AfterStore)));
            });
            PocketCopies = Try("Items.PocketCopies", h =>
            {
                var m = AccessTools.Method(typeof(Pocket), "RemoveFromPocket");
                if (m == null) throw new MissingMethodException("Pocket", "RemoveFromPocket");
                h.Patch(m, prefix: new HarmonyMethod(typeof(TemplateGuards), nameof(BeforeRemove)),
                        finalizer: new HarmonyMethod(typeof(TemplateGuards), nameof(AfterRemove)));
            });
        }

        static Feature Try(string name, Action<Harmony> apply)
        {
            var f = new Feature(name, FeatureState.Waiting);
            var h = new Harmony(TubeKitInfo.Guid + "/" + name);
            try
            {
                apply(h);
                f.SetAvailable();
            }
            catch (Exception e)
            {
                try { h.UnpatchSelf(); } catch (Exception) { }
                var inner = e is TargetInvocationException && e.InnerException != null ? e.InnerException : e;
                f.SetUnavailable("this game build is not as TubeKit knows it (" + inner.GetType().Name + ": " + inner.Message + ")");
                KitLog.Warning($"{name} is off: {f.Reason}.");
                KitLog.Debug(inner.ToString());
            }
            return f;
        }

        // ------------------------------------------------------------------------------------------------ the rewrite
        /// <summary>every registered template item's content ID to its template's, or null when there is none</summary>
        static Dictionary<string, string> Map()
        {
            Dictionary<string, string> map = null;
            foreach (var t in TemplateDefs.All())
            {
                if (t.Def == null || t.TemplateDef == null) continue;
                map = map ?? new Dictionary<string, string>(StringComparer.Ordinal);
                map[t.ContentId] = t.TemplateDef.RefId.RefId;
            }
            return map;
        }

        static object Made(Type t, string id)
        {
            if (t == typeof(ExternalReference)) return ExternalReference.Create(id);
            if (t == typeof(ExternalReference<ItemDef>)) return ExternalReference<ItemDef>.Create(id);
            var create = t.GetMethod("Create", BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(string) }, null);
            return create?.Invoke(null, new object[] { id });
        }

        static void Rewrite(object state, string where)
        {
            if (state == null || copying > 0) return;
            var map = Map();
            if (map == null) return;
            int n = 0;
            TemplateFields.Rewrite(state, map, Made, 0, ref n);
            if (n == 0) return;
            Rewrites += n;
            KitLog.Detail($"items: a save of {where} names {n} mod item(s) by their templates' IDs");
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void AfterSerialize(CompoundObjectState __result)
        {
            try { Rewrite(__result, "objects"); }
            catch (Exception e) { KitLog.WarningOnce("tk-saveguard", "TubeKit could not check a save for mod items: " + e.GetType().Name + ": " + e.Message); }
        }

        static void AfterStore(object __result)
        {
            try { Rewrite(__result, "a store"); }
            catch (Exception e) { KitLog.WarningOnce("tk-storeguard", "TubeKit could not check a store's save for mod items: " + e.GetType().Name + ": " + e.Message); }
        }

        static void BeforeRemove() => copying++;

        static Exception AfterRemove(Exception __exception)
        {
            if (copying > 0) copying--;
            return __exception;
        }
    }
}
