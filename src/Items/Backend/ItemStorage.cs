// Storage for built items: a built item a hand can hold goes into pockets, quick
// belt slots, and storage grids as the game item its first grab point copies (grab.copyFrom), the donor.
//
// What the game asks: a hand stores what it holds only when the item has a Storable (InteractionHand.HoldingStorable,
// from Throwable.Storable). A pocket takes it when Pocket.IsCompatible says so (Storable.GetAllowPocket, and
// GetPocketSize at most the pocket's size), a grid by Storable.GetGridSize, and the B press over a pocket asks
// CanSpawnLock and CanHarness. All of these read Storable.Def, the ItemStorableDef that Storable.Awake takes from the
// item's SerializableObjectRoot. A built item has none and keeps none, so its Storable is given a definition of its own:
// a copy of the donor's ItemStorableDef on a stand-in ItemDef with the donor's view axis, never registered, with no ID.
// The game reads a compound body's children's Def without a check in Storable.CanSpawnLock and Storable.CanHarness
// (Player.GetAllStoredItems checks it for null), so a built item never has a Storable without a definition.
//
// Saves: every save goes through ObjectSerialization, which takes only objects with
// an enabled SerializableObjectRoot. A built item's is switched off (BuiltRoots.cs), and the Storable's definition was
// set before it was added, so the game's files still leave it out: a pocket holding one saves as empty (Pocket.SaveState:
// contents null), a grid cell saves with no contents, which GridStorage.RestoreState skips, and the loose-item store and
// the scene save leave it out. TubeKit's own full pass keeps it (stage 3, with [Saves] ModItemsInVault on). The spawn
// lock hands out a copy made through the game's save, which would be nothing: Items.Storage's prefix on
// Storable.CanSpawnLock says no for a built item on its own. A gun that carries one keeps the donor's answer and is
// copied without it, as before. Without the prefix the stand-in says no instead, and a gun carrying one cannot be locked.
//
// A hand takes a stored item out by its Throwable.preferredGrabPoint ("removing from storage"): a built item gets the
// copy of the donor's when the donor has one.
//
// Game side (v200596): Storable (Def with a private setter, PocketOrigin, compound, CanSpawnLock), ItemStorableDef
// (allowPocket, pocketSize, allowSpawnLock, allowHarness, gridSize, forceFaceForwardInGrid), ItemDef (_viewAxis,
// TryGetProperty, AddProperty), Throwable.preferredGrabPoint, LocalPoint.
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using Footlong;
using Footlong.Content;
using HarmonyLib;
using UnityEngine;

namespace TubeKit.Backend
{
    internal static class ItemStorage
    {
        /// <summary>built items go into the player's storage as their donors do</summary>
        internal static Feature Status = new Feature("Items.Storage", FeatureState.NotImplemented, TubeFeatures.NotYet);
        /// <summary>the prefix that keeps the spawn lock off a built item on its own is in</summary>
        internal static bool LockGuard;
        static MethodInfo defSetter;
        static FieldInfo viewAxis, allowSpawnLock;
        static FieldInfo[] storableFields;
        /// <summary>each donor's ItemDef to its stand-in's ItemStorableDef (typed loosely, so this class loads without them)</summary>
        static readonly Dictionary<ScriptableObject, ScriptableObject> standIns = new Dictionary<ScriptableObject, ScriptableObject>();
        static int standInsInit = -1;

        /// <summary>probes the members and installs the prefix; called once after the Items module is up</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Boot()
        {
            string missing;
            try { missing = Probe(); }
            catch (Exception e) { missing = e.GetType().Name + ": " + e.Message; }
            if (missing != null)
            {
                Status.SetUnavailable("this game build has no " + missing + ", which storing TubeKit's items needs");
                KitLog.Warning("TubeKit's items cannot be put into pockets, quick belt slots, or storage: " + Status.Reason + ".");
                return;
            }
            var h = new Harmony(TubeKitInfo.Guid + "/items.storage");
            try
            {
                var m = AccessTools.Method(typeof(Storable), nameof(Storable.CanSpawnLock));
                if (m == null) throw new MissingMethodException("Storable", "CanSpawnLock");
                h.Patch(m, prefix: new HarmonyMethod(typeof(ItemStorage), nameof(BeforeCanSpawnLock)));
                LockGuard = true;
            }
            catch (Exception e)
            {
                try { h.UnpatchSelf(); } catch (Exception) { }
                LockGuard = false;
                KitLog.Warning("TubeKit's items are stored without a spawn lock, and a gun that carries one cannot be spawn locked: " + e.GetType().Name + ": " + e.Message);
            }
            Status.SetAvailable();
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static string Probe()
        {
            var def = typeof(Storable).GetProperty("Def", ItemsGame.Any);
            defSetter = def != null && def.PropertyType == typeof(ItemStorableDef) ? def.GetSetMethod(true) : null;
            if (defSetter == null) return "Storable.Def";
            if (typeof(Storable).GetField("PocketOrigin") == null) return "Storable.PocketOrigin";
            if (typeof(Storable).GetField("compound") == null) return "Storable.compound";
            if (typeof(Throwable).GetField("preferredGrabPoint") == null) return "Throwable.preferredGrabPoint";
            viewAxis = typeof(ItemDef).GetField("_viewAxis", ItemsGame.Any);
            if (viewAxis == null) return "ItemDef._viewAxis";
            storableFields = typeof(ItemStorableDef).GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
            foreach (var n in new[] { "allowPocket", "pocketSize", "allowSpawnLock", "allowHarness", "gridSize" })
                if (Array.Find(storableFields, f => f.Name == n) == null) return "ItemStorableDef." + n;
            allowSpawnLock = Array.Find(storableFields, f => f.Name == "allowSpawnLock");
            return null;
        }

        /// <summary>
        /// gives a live item that a hand can hold a Storable when its donor has a storage definition. Called while the
        /// item is off, before activation. Nothing is added when the donor is not stored by the game.
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Add(TubeMod mod, ItemSpec spec, TubeKitItem item, Bounds body, bool anyBody)
        {
            if (!Status.IsAvailable || item == null || spec?.Grab == null) return;
            GrabPointSpec donorPoint = null;
            ItemDef donor = null;
            foreach (var gs in spec.Grab.GrabPoints ?? new List<GrabPointSpec>())
            {
                if (gs == null || string.IsNullOrEmpty(gs.CopyFrom)) continue;
                donor = SceneAssets.FindItem(gs.CopyFrom);
                if (donor != null) { donorPoint = gs; break; }
            }
            if (donor == null)
            {
                mod.Log.Verbose($"{spec.Name}: no grab point copies a game item, so it is not stored in pockets or storage.");
                return;
            }
            var def = StandIn(donor);
            if (def == null)
            {
                mod.Log.Verbose($"{spec.Name}: {donorPoint.CopyFrom} is not stored by the game, so neither is this item.");
                return;
            }
            var root = item.gameObject;
            var storable = root.AddComponent<Storable>();
            // the proxy in a pocket is centered on the item's colliders, turned as the donor's
            storable.PocketOrigin = new LocalPoint(anyBody ? body.center : Vector3.zero, Quaternion.identity);
            item.Storable = storable;
            item.StorableDef = def;
            var e = SceneAssets.Template(donorPoint.CopyFrom);
            item.StorableFrom = e;
            if (e.Done) TurnAsDonor(item, e);
            else e.WhenDone.Add(() => Safe.Run(mod.Log, spec.Name + ": turning its pocket picture", () => TurnAsDonor(item, e)));
        }

        /// <summary>
        /// true when a live item of this spec would go into the player's storage (Add gives it a Storable): a grab point
        /// copies a game item, and the first one that does copies an item the game stores
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static bool WouldStore(ItemSpec spec)
        {
            if (!Status.IsAvailable || spec?.Grab == null) return false;
            foreach (var gs in spec.Grab.GrabPoints ?? new List<GrabPointSpec>())
            {
                if (gs == null || string.IsNullOrEmpty(gs.CopyFrom)) continue;
                var donor = SceneAssets.FindItem(gs.CopyFrom);
                if (donor != null) return donor.TryGetProperty<ItemStorableDef>(out var d) && d != null;
            }
            return false;
        }

        /// <summary>
        /// the grip a hand takes the item by out of storage (Throwable.preferredGrabPoint), when the donor has one: the
        /// copy of the donor's own, else the item's first grab point. Called by AddGrab for each grab point's first copy.
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Prefer(TubeKitItem item, TemplateEntry e, GrabPoint src, GrabPoint made)
        {
            try
            {
                if (item == null || item.Storable == null || item.PreferredExact || made == null || item.StorableFrom?.Prefab == null) return;
                var donor = item.StorableFrom.Prefab.GetComponent<Throwable>();
                var thr = item.GetComponent<Throwable>();
                if (donor == null || donor.preferredGrabPoint == null || thr == null) return;
                bool exact = e == item.StorableFrom && src != null && (src == donor.preferredGrabPoint || src.name == donor.preferredGrabPoint.name);
                if (thr.preferredGrabPoint != null && !exact) return;
                thr.preferredGrabPoint = made;
                item.PreferredExact = exact;
            }
            catch (Exception x) { item?.State?.Mod?.Log.Debug("choosing the grip taken out of storage: " + x.Message); }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void TurnAsDonor(TubeKitItem item, TemplateEntry e)
        {
            if (item == null || item.Storable == null || e.Prefab == null) return;
            var src = e.Prefab.GetComponent<Storable>();
            if (src == null || src.PocketOrigin == null) return;
            var s = (Storable)item.Storable;
            s.PocketOrigin = new LocalPoint(s.PocketOrigin.localPosition, src.PocketOrigin.localRotation);
        }

        /// <summary>
        /// sets the Storable's definition once Storable.Awake has run (it reads none for a built item); from Build when
        /// the item is active, else from TubeKitItem.Start
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Fit(TubeKitItem item)
        {
            if (item == null || item.Storable == null || item.StorableDef == null) return;
            var s = (Storable)item.Storable;
            if (s.Def == (ItemStorableDef)item.StorableDef) return;
            try { defSetter.Invoke(s, new object[] { item.StorableDef }); }
            catch (Exception)
            {
                // a Storable without a definition breaks the game's checks of a gun it is mounted on: it goes
                item.Storable = null;
                UnityEngine.Object.DestroyImmediate(s);
                throw;
            }
        }

        /// <summary>the donor's storage on a stand-in ItemDef, one per donor and content initialization, or null</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        static ItemStorableDef StandIn(ItemDef donor)
        {
            if (standInsInit != TubeGame.ContentInitCount)
            {
                standIns.Clear();
                standInsInit = TubeGame.ContentInitCount;
            }
            if (standIns.TryGetValue(donor, out var made) && made != null) return (ItemStorableDef)made;
            if (!donor.TryGetProperty<ItemStorableDef>(out var src) || src == null) return null;
            var def = ScriptableObject.CreateInstance<ItemDef>();
            def.name = "TubeKit storage as " + donor.name;
            def.hideFlags = HideFlags.DontUnloadUnusedAsset;
            viewAxis.SetValue(def, viewAxis.GetValue(donor));
            var store = def.AddProperty<ItemStorableDef>();
            store.hideFlags = HideFlags.DontUnloadUnusedAsset;
            foreach (var f in storableFields) f.SetValue(store, f.GetValue(src));
            if (!LockGuard) allowSpawnLock.SetValue(store, false);
            standIns[donor] = store;
            return store;
        }

        /// <summary>a built item on its own is never spawn locked: the copy the lock hands out is made through a save</summary>
        static bool BeforeCanSpawnLock(Storable __instance, ref bool __result)
        {
            try
            {
                if (__instance == null || __instance.compound != null || __instance.GetComponent<TubeKitItem>() == null) return true;
                __result = false;
                return false;
            }
            catch (Exception) { return true; }
        }
    }
}
