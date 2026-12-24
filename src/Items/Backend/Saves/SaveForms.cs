// The two passes of a save. The game's pass is the game's own save
// call in the form the game can read: template items' save components off, mod rounds written as their base rounds. When a
// mod item took part in it, the full pass runs the same call again at once, with every switched-off save component of a
// template item switched on (SerializableObjectRoot has no Unity message, so no game code runs) and the round rewrite
// held off, then puts both back. The full result is the twin of the game's result, kept in memory only
// (a ConditionalWeakTable): nothing about it is ever written into the game's objects or files.
//
// Stage 2a runs the full pass for the vault's three saves (VaultListItemSpawnerPage.SaveObject, SaveScene,
// SaveLoadout). Stage 4 adds the player's own save and a storage grid's: the outermost
// Player.SaveState gets the full SavedPlayerState as its twin, and the outermost GridStorage.SaveState gives each cell
// whose full form differs from the game's its full cell as a twin (the game changes a saved page in place, so the page
// itself is no anchor). SaveProfiles.cs writes them beside the profile files and puts them back at restore.
// Stage 3 (BuiltRoots.cs): a built item's save component is switched off as a template item's is, so the same full pass
// keeps props and attachments too.
//
//  outermost  the first of the game's save entry points on the stack (SaveObjectState, SaveSceneState,
//             Player.SaveWearables, Player.SaveState, GridStorage.SaveState): a save inside it (a pocket's contents) is
//             part of its pass
//  touched    a prefix on the private ObjectSerialization.CollectObjectsRecursively sees a switched-off save component
//             of a template item, or TemplateGuards rewrote a mod round, or a rootOnly save's root is a template item
//  all-mod    a SaveObjectState whose game result is null and whose full result is not: kept for the vault page, which
//             writes such an entry into TubeKit's own folder (SaveCompanions.cs)
//
// Game side (v200596): ObjectSerialization (SaveObjectState, SaveSceneState, CollectObjectsRecursively),
// Player (SaveWearables, SaveState), GridStorage.SaveState and its SavedState.items, SerializableObjectRoot (enabled,
// ItemDef), VaultListItemSpawnerPage (SaveObject, SaveScene, SaveLoadout).
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using Footlong;
using Footlong.Serialization;
using Footlong.VendOS.ItemSpawner;
using HarmonyLib;
using UnityEngine;

namespace TubeKit.Backend
{
    internal static class SaveForms
    {
        internal static Feature Status = new Feature("Items.Saves", FeatureState.NotImplemented, TubeFeatures.NotYet);
        /// <summary>full passes made this session: for the tests</summary>
        internal static int Passes;
        /// <summary>twins made this session for the player's saves and for storage grid cells: for the tests</summary>
        internal static int PlayerTwins, CellTwins;
        /// <summary>tests only: above 0, no full pass runs (the game's pass alone)</summary>
        [ThreadStatic] static int Off;

        /// <summary>tests only: saves on this thread with the game's pass alone (on), or with the full pass again (off)</summary>
        internal static void SetOff(bool on) => Off = on ? Off + 1 : System.Math.Max(0, Off - 1);
        [ThreadStatic] static int depth, full, vault, rewrites0;
        [ThreadStatic] static bool touched;
        /// <summary>the all-mod results of the current vault save, in the order the game tried them</summary>
        [ThreadStatic] static List<KeyValuePair<GameObject, CompoundObjectState>> allMod;
        static readonly ConditionalWeakTable<object, object> twins = new ConditionalWeakTable<object, object>();
        static FieldInfo copying;
        static HashSet<string> templateIds;
        static int templateIdsInit = -1;

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Boot()
        {
            var h = new Harmony(TubeKitInfo.Guid + "/Items.Saves");
            try
            {
                copying = typeof(TemplateGuards).GetField("copying", BindingFlags.Static | BindingFlags.NonPublic);
                if (copying == null) throw new MissingFieldException("TemplateGuards", "copying");
                var os = typeof(ObjectSerialization);
                Entry(h, AccessTools.Method(os, nameof(ObjectSerialization.SaveObjectState), new[] { typeof(GameObject), typeof(bool) }), nameof(AfterSaveObject));
                Entry(h, AccessTools.Method(os, nameof(ObjectSerialization.SaveSceneState), Type.EmptyTypes), nameof(AfterSaveScene));
                Entry(h, AccessTools.Method(typeof(Player), nameof(Player.SaveWearables), Type.EmptyTypes), nameof(AfterWearables));
                Entry(h, AccessTools.Method(typeof(Player), nameof(Player.SaveState), new[] { typeof(bool) }), nameof(AfterPlayer));
                Entry(h, AccessTools.Method(typeof(GridStorage), nameof(GridStorage.SaveState), Type.EmptyTypes), nameof(AfterGrid));
                var collect = AccessTools.Method(os, "CollectObjectsRecursively",
                    new[] { typeof(HashSet<GameObject>), typeof(List<SerializableObjectRoot>), typeof(GameObject), typeof(VirtualRigidbody) });
                if (collect == null) throw new MissingMethodException("ObjectSerialization", "CollectObjectsRecursively");
                h.Patch(collect, prefix: new HarmonyMethod(typeof(SaveForms), nameof(Touch)));
                foreach (var name in new[] { nameof(VaultListItemSpawnerPage.SaveObject), nameof(VaultListItemSpawnerPage.SaveScene), nameof(VaultListItemSpawnerPage.SaveLoadout) })
                {
                    var m = AccessTools.Method(typeof(VaultListItemSpawnerPage), name, Type.EmptyTypes);
                    if (m == null) throw new MissingMethodException("VaultListItemSpawnerPage", name);
                    h.Patch(m, prefix: new HarmonyMethod(typeof(SaveForms), nameof(VaultIn)), finalizer: new HarmonyMethod(typeof(SaveForms), nameof(VaultOut)));
                }
                Status.SetAvailable();
            }
            catch (Exception e)
            {
                try { h.UnpatchSelf(); } catch (Exception) { }
                var inner = e is TargetInvocationException && e.InnerException != null ? e.InnerException : e;
                Status.SetUnavailable("this game build is not as TubeKit knows it (" + inner.GetType().Name + ": " + inner.Message + ")");
                KitLog.Warning("Items.Saves is off: " + Status.Reason + ". Mod items are saved as before: not at all.");
            }
        }

        static void Entry(Harmony h, MethodInfo m, string postfix)
        {
            if (m == null) throw new MissingMethodException("a save entry point for " + postfix);
            h.Patch(m, prefix: new HarmonyMethod(typeof(SaveForms), nameof(Enter)),
                    postfix: new HarmonyMethod(typeof(SaveForms), postfix),
                    finalizer: new HarmonyMethod(typeof(SaveForms), nameof(Leave)));
        }

        // ------------------------------------------------------------------------------------------------ twins
        internal static void Twin(object game, object fullForm)
        {
            if (game == null || fullForm == null) return;
            twins.Remove(game);
            twins.Add(game, fullForm);
        }

        internal static bool TryTwin(object game, out object fullForm)
        {
            fullForm = null;
            return game != null && twins.TryGetValue(game, out fullForm) && fullForm != null;
        }

        /// <summary>while the vault page saves: the all-mod results of its tries, oldest first</summary>
        internal static List<KeyValuePair<GameObject, CompoundObjectState>> AllMod => allMod ?? (allMod = new List<KeyValuePair<GameObject, CompoundObjectState>>());

        internal static bool InVaultSave => vault > 0;

        // ------------------------------------------------------------------------------------------------ which items
        /// <summary>the content IDs of every registered template item, again after each content initialization</summary>
        static HashSet<string> TemplateIds()
        {
            if (templateIds == null || templateIdsInit != TubeGame.ContentInitCount)
            {
                var s = new HashSet<string>(StringComparer.Ordinal);
                foreach (var t in TemplateDefs.All())
                    if (t != null && t.Def != null && t.ContentId != null) s.Add(t.ContentId);
                templateIds = s;
                templateIdsInit = TubeGame.ContentInitCount;
            }
            return templateIds;
        }

        /// <summary>true inside TubeKit's full pass: the chip guard keeps mod items there (HubSaves)</summary>
        internal static bool InFullPass => full > 0;

        /// <summary>a guard of the game's pass left a mod item out (a chip's, HubSaves): the outermost save makes a full pass</summary>
        internal static void MarkTouched()
        {
            if (depth > 0 && full == 0) touched = true;
        }

        /// <summary>
        /// Whether a vault scene saved through the vault page keeps this object: the game's pass keeps an object whose save
        /// component is on (a game item), and the full pass keeps a mod item whose component is switched off (a built
        /// item naming its definition, a template item) only while the vault part is installed (SaveSwitch). False for an
        /// object with no save component. For a level's placed items (SpawnsFeature)
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static bool KeptInVaultScenes(GameObject go)
        {
            if (go == null || !go.TryGetComponent<SerializableObjectRoot>(out var s)) return false;
            if (s.enabled) return true;
            return SaveSwitch.VaultBooted && IsSwitchedOffModRoot(s);
        }

        static bool IsSwitchedOffModRoot(SerializableObjectRoot s)
        {
            if (s == null || s.enabled) return false;
            if (HubSaves.IsOwnChip(s)) return true;
            // a built item's (stage 3, BuiltRoots): kept while it names its definition, never an empty one
            if (BuiltRoots.IsBuilt(s)) return !s.ItemDef.IsEmpty;
            string id;
            try { id = s.ItemDef.RefId; } catch (Exception) { return false; }
            return id != null && TemplateIds().Contains(id);
        }

        static void Touch(GameObject obj)
        {
            if (depth == 0 || full > 0 || touched || obj == null) return;
            try { if (obj.TryGetComponent<SerializableObjectRoot>(out var s) && IsSwitchedOffModRoot(s)) touched = true; }
            catch (Exception) { }
        }

        // ------------------------------------------------------------------------------------------------ entry points
        static void VaultIn()
        {
            if (vault++ == 0) AllMod.Clear();
        }

        static Exception VaultOut(Exception __exception)
        {
            if (vault > 0) vault--;
            if (vault == 0) AllMod.Clear();
            return __exception;
        }

        static void Enter()
        {
            if (depth++ == 0 && full == 0)
            {
                touched = false;
                rewrites0 = TemplateGuards.Rewrites;
            }
        }

        static Exception Leave(Exception __exception)
        {
            if (depth > 0) depth--;
            if (depth == 0 && full == 0) touched = false;
            return __exception;
        }

        /// <summary>
        /// true at the outermost save, outside a full pass, when a mod item took part: inside a vault save, or for the
        /// player's and a grid's own saves (anyScope, stage 4) wherever they are made
        /// </summary>
        static bool WantsPass(bool anyScope = false)
        {
            if (depth != 1 || full > 0 || Off > 0 || !Status.IsAvailable) return false;
            if (!anyScope && vault == 0) return false;
            return touched || TemplateGuards.Rewrites != rewrites0;
        }

        /// <summary>the player's save: its full form is the twin of the game's (stage 4, the anchor SavedPlayerState)</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        static void AfterPlayer(Player __instance, bool saveHealth, SavedPlayerState __result)
        {
            try
            {
                if (__result == null || __instance == null || !WantsPass(true)) return;
                var f = Pass(() => __instance.SaveState(saveHealth));
                if (f == null) return;
                Twin(__result, f);
                PlayerTwins++;
            }
            catch (Exception e) { KitLog.WarningOnce("tk-fullpass-player", "TubeKit could not make the full form of the player's save: " + e.GetType().Name + ": " + e.Message); }
        }

        /// <summary>
        /// a storage grid's save (the InVentO's pages): the two passes list the same stored items in the same order, and
        /// each cell whose full form differs from the game's gets its full cell as a twin (stage 4, the anchor SavedItem)
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        static void AfterGrid(GridStorage __instance, GridStorage.SavedState __result)
        {
            try
            {
                if (__result?.items == null || __instance == null || !WantsPass(true)) return;
                var f = Pass(() => __instance.SaveState());
                if (f?.items == null) return;
                if (f.items.Count != __result.items.Count)
                {
                    KitLog.WarningOnce("tk-fullpass-grid", "TubeKit's full form of a storage grid lists another number of items than the game's: its mod items are not kept");
                    return;
                }
                for (int i = 0; i < f.items.Count; i++)
                {
                    var g = __result.items[i];
                    var x = f.items[i];
                    if (g == null || x == null || x.contents == null) continue;
                    if (g.contents != null && SaveJson.Same(g.contents, x.contents)) continue;
                    Twin(g, x);
                    CellTwins++;
                }
            }
            catch (Exception e) { KitLog.WarningOnce("tk-fullpass-grid2", "TubeKit could not make the full form of a storage grid's save: " + e.GetType().Name + ": " + e.Message); }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void AfterSaveObject(CompoundObjectState __result, GameObject root, bool rootOnly)
        {
            try
            {
                if (depth != 1 || full > 0) return;
                if (rootOnly && !touched && root != null && root.TryGetComponent<SerializableObjectRoot>(out var s) && IsSwitchedOffModRoot(s)) touched = true;
                if (!WantsPass() || root == null) return;
                var f = Pass(() => ObjectSerialization.SaveObjectState(root, rootOnly));
                if (f == null) return;
                if (__result != null) Twin(__result, f);
                else AllMod.Add(new KeyValuePair<GameObject, CompoundObjectState>(root, f));
            }
            catch (Exception e) { KitLog.WarningOnce("tk-fullpass", "TubeKit could not make the full form of a save: " + e.GetType().Name + ": " + e.Message); }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void AfterSaveScene(SavedSceneState __result)
        {
            try
            {
                if (__result == null || !WantsPass()) return;
                var f = Pass(() => ObjectSerialization.SaveSceneState());
                if (f != null) Twin(__result, f);
            }
            catch (Exception e) { KitLog.WarningOnce("tk-fullpass", "TubeKit could not make the full form of a save: " + e.GetType().Name + ": " + e.Message); }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void AfterWearables(Player __instance, SavedPlayerState.SavedWearableSlot[] __result)
        {
            try
            {
                if (__result == null || __instance == null || !WantsPass()) return;
                var f = Pass(() => __instance.SaveWearables());
                if (f != null) Twin(__result, f);
            }
            catch (Exception e) { KitLog.WarningOnce("tk-fullpass", "TubeKit could not make the full form of a save: " + e.GetType().Name + ": " + e.Message); }
        }

        /// <summary>the same save with the template items' save components on and the round rewrite held off</summary>
        internal static T Pass<T>(Func<T> save) where T : class
        {
            var on = new List<SerializableObjectRoot>();
            int before = -1;
            full++;
            try
            {
                before = copying.GetValue(null) is int c ? c : 0;
                copying.SetValue(null, before + 1);
                foreach (var s in UnityEngine.Object.FindObjectsByType<SerializableObjectRoot>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    if (IsSwitchedOffModRoot(s)) { s.enabled = true; on.Add(s); }
                var r = save();
                Passes++;
                return r;
            }
            finally
            {
                foreach (var s in on) if (s != null) s.enabled = false;
                if (before >= 0) copying.SetValue(null, before);
                full--;
            }
        }
    }
}
