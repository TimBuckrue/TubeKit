// The Vendo module's start, called once from Kit.Start. It checks every game member the module needs, patches the spawn
// methods, Clear Everything, and the VendO's pictures once for every mod, hooks the content system, and sets
// TubeFeatures.Vendo. A missing member turns the module unavailable with one sentence that names it.
// Owner: the Vendo module.
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace TubeKit.Backend
{
    internal static class VendoBoot
    {
        internal const string HarmonyId = TubeKitInfo.Guid + "/vendo";

        internal static void Boot()
        {
            var f = TubeFeatures.Vendo;
            if (TubeFeatures.Content.State == FeatureState.Unavailable)
            {
                f.SetUnavailable("the game's content system is not as TubeKit knows it");
                return;
            }
            string missing = null;
            try { missing = Probe(); }
            catch (Exception e) { missing = e.GetType().Name + ": " + e.Message; }
            if (missing == null) missing = ContentTables.Probe();
            if (missing != null)
            {
                f.SetUnavailable("this game build is not as TubeKit knows it (" + missing + ")");
                KitLog.Warning("TubeKit's VendO module is off: " + f.Reason + ". Mods cannot add VendO items.");
                return;
            }
            var h = new HarmonyLib.Harmony(HarmonyId);
            try
            {
                VendoSpawning.Patch(h);
                VendoIcons.Patch(h);
            }
            catch (Exception e)
            {
                try { h.UnpatchSelf(); } catch (Exception) { }
                var inner = e is TargetInvocationException && e.InnerException != null ? e.InnerException : e;
                f.SetUnavailable("this game build is not as TubeKit knows it (" + inner.GetType().Name + ": " + inner.Message + ")");
                KitLog.Warning("TubeKit's VendO module is off: " + f.Reason + ".");
                KitLog.Debug(inner.ToString());
                return;
            }
            f.SetAvailable();
            VendoBackend.Hook();
            VendoIcons.HookAhead();
            // mod items in the Hub and the Facility: their own patches. A failure there leaves them sandbox only
            try { HubBackend.Boot(); }
            catch (Exception e) { KitLog.Warning("TubeKit's Hub and Facility items are off: " + e.GetType().Name + ": " + e.Message + "."); }
            // the RecyclR's guard for mod items it cannot read: its own patches. A failure leaves the RecyclR as the game's
            try { RecycleStrays.Boot(); }
            catch (Exception e) { KitLog.Warning("TubeKit's RecyclR guard is off: " + e.GetType().Name + ": " + e.Message + "."); }
            // the main page buttons: their own probe and patches. A failure there turns only the buttons off
            try { VendoHome.Boot(); }
            catch (Exception e)
            {
                KitLog.Warning("TubeKit's VendO buttons are off: " + e.GetType().Name + ": " + e.Message + ".");
                KitLog.Debug(e.ToString());
            }
        }

        /// <summary>the first game member the module needs that this build lacks, or null</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        static string Probe()
        {
            const BindingFlags any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;
            var checks = new List<(Type type, string member)>
            {
                (typeof(Footlong.Content.ItemDef), "_prefab"), (typeof(Footlong.Content.ItemDef), "_icon"),
                (typeof(Footlong.Content.ItemDef), "_massGrams"), (typeof(Footlong.Content.ItemDef), "_bounds"),
                (typeof(Footlong.Content.ItemDef), "AddProperty"),
                (typeof(Footlong.Content.ItemSpawnerDef), "_itemName"), (typeof(Footlong.Content.ItemSpawnerDef), "_itemType"),
                (typeof(Footlong.Content.ItemSpawnerDef), "_folders"), (typeof(Footlong.Content.ItemSpawnerDef), "_spriteRef"),
                (typeof(Footlong.Content.ItemSpawnerDef), "_relatedItems"), (typeof(Footlong.Content.ItemSpawnerDef), "_isHidden"),
                (typeof(Footlong.Content.ItemSpawnerDef), "_description"),
                (typeof(Footlong.Content.ItemSpawnerFolder), "_parent"), (typeof(Footlong.Content.ItemSpawnerFolder), "_name"),
                (typeof(Footlong.Content.ItemSpawnerFolder), "_localizedName"),
                (typeof(Footlong.Content.ItemDb), "GetAllItems"), (typeof(Footlong.Content.ItemDb), "GetItemSpawnerFolderChildFolders"),
                (typeof(Footlong.Content.ItemDb), "RegenerateDb"),
                (typeof(Footlong.Items), "SpawnItemAsync"), (typeof(Footlong.Items), "SpawnItem"), (typeof(Footlong.Items), "ClearUnequippedItems"),
                (typeof(Footlong.Vendo), "SpawnPosition"),
                (typeof(Footlong.CompoundBodyUtility), "IsPlayerWearingOrHoldingObject"),
                (typeof(Footlong.VendOS.ItemSpawner.ItemSpawnerItem), "SetItem"), (typeof(Footlong.VendOS.ItemSpawner.ItemSpawnerItem), "_itemIcon"),
                (typeof(Footlong.VendOS.ItemSpawner.ItemItemSpawnerPage), "SetItemInternal"),
                (typeof(Footlong.VendOS.ItemSpawner.ItemItemSpawnerPage), "_image"),
                (typeof(Footlong.VendOS.ItemSpawner.ItemRelatedItem), "SetItem"), (typeof(Footlong.VendOS.ItemSpawner.ItemRelatedItem), "_icon"),
            };
            foreach (var (type, member) in checks)
                if (type.GetMember(member, any).Length == 0) return type.Name + "." + member + " is missing";
            // the generic types the module uses
            _ = typeof(UnityEngine.AwaitableCompletionSource<UnityEngine.GameObject>);
            _ = typeof(Footlong.Content.InternalReference<UnityEngine.Sprite>);
            _ = typeof(Footlong.Content.ExternalReference<Footlong.Content.ItemSpawnerFolder>);
            return null;
        }
    }
}
