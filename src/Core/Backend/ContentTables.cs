// Adding assets made at run time (SceneDef, ItemDef, ItemSpawnerFolder) to the game's content tables, for the Levels and
// Vendo modules. Shared here so both modules do it one way.
//
// Game-side (v200596, Footlong.Content.ContentLoadManager, all private static):
//   ReferencableAssetsByType  Dictionary<Type, List<ReferencableAsset>>  what GetAssetsOfType<T>() lists
//   ReferencableAssetsByExtRef Dictionary<string, ReferencableAsset>     what ExternalReference<T>.GetAsset() resolves
//   AssetsByGuid               IDictionary guid -> AssetLoadData         what a scene guid loads
// and ItemDb.RegenerateDb (private static), which rebuilds what the Vendo lists. Call only from a content-ready handler
// (Lifecycle.WhenContentReady): the tables are filled again on every re-initialization.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.Serialization;
using Footlong.Content;

namespace TubeKit.Backend
{
    internal static class ContentTables
    {
        const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;

        static object StaticField(Type t, string name)
        {
            var f = t.GetField(name, Any);
            if (f == null) throw new MissingFieldException(t.FullName, name);
            return f.GetValue(null);
        }

        internal static Dictionary<Type, List<ReferencableAsset>> ByType =>
            (Dictionary<Type, List<ReferencableAsset>>)StaticField(typeof(ContentLoadManager), "ReferencableAssetsByType");

        internal static Dictionary<string, ReferencableAsset> ByExtRef =>
            (Dictionary<string, ReferencableAsset>)StaticField(typeof(ContentLoadManager), "ReferencableAssetsByExtRef");

        internal static IDictionary ByGuid => (IDictionary)StaticField(typeof(ContentLoadManager), "AssetsByGuid");

        /// <summary>null when the tables are as TubeKit knows them, else why not (a probe at start)</summary>
        internal static string Probe()
        {
            try
            {
                _ = ByType; _ = ByExtRef; _ = ByGuid;
                if (typeof(ItemDb).GetMethod("RegenerateDb", Any) == null) return "ItemDb.RegenerateDb is missing";
                return null;
            }
            catch (Exception e) { return e.Message; }
        }

        /// <summary>lists the asset under its type and resolves its reference id. Safe to call again</summary>
        internal static void Add(ReferencableAsset asset, Type listedAs, string refId)
        {
            var byType = ByType;
            if (!byType.TryGetValue(listedAs, out var list))
            {
                list = new List<ReferencableAsset>();
                byType.Add(listedAs, list);
            }
            if (!list.Contains(asset)) list.Add(asset);
            if (!string.IsNullOrEmpty(refId)) ByExtRef[refId] = asset;
        }

        /// <summary>
        /// resolves the asset's reference id only, without listing it under a type: nothing that lists assets by type
        /// sees it (the custom campaigns' loadouts, biomes, and game modes)
        /// </summary>
        internal static void AddRef(ReferencableAsset asset, string refId)
        {
            if (!string.IsNullOrEmpty(refId)) ByExtRef[refId] = asset;
        }

        /// <summary>removes the asset from both tables (a mod that turned a registration off)</summary>
        internal static void Remove(ReferencableAsset asset, Type listedAs, string refId)
        {
            if (ByType.TryGetValue(listedAs, out var list)) list.Remove(asset);
            if (!string.IsNullOrEmpty(refId) && ByExtRef.TryGetValue(refId, out var a) && a == asset) ByExtRef.Remove(refId);
        }

        /// <summary>a new scene guid loads what an existing one loads (the same bundle and reference counts)</summary>
        internal static bool AliasGuid(string newGuid, string existingGuid)
        {
            var byGuid = ByGuid;
            if (!byGuid.Contains(existingGuid)) return false;
            byGuid[newGuid] = byGuid[existingGuid];
            return true;
        }

        /// <summary>rebuilds the Vendo's item lists from the content tables</summary>
        internal static void RegenerateItemDb()
        {
            var m = typeof(ItemDb).GetMethod("RegenerateDb", Any);
            if (m == null) throw new MissingMethodException("ItemDb.RegenerateDb");
            m.Invoke(null, null);
        }

        /// <summary>sets a field by name on the object or a base class (the game's definitions keep theirs private)</summary>
        internal static void SetField(object o, string name, object value)
        {
            for (var t = o.GetType(); t != null; t = t.BaseType)
            {
                var f = t.GetField(name, Any);
                if (f != null) { f.SetValue(o, value); return; }
            }
            throw new MissingFieldException(o.GetType().FullName, name);
        }

        /// <summary>an internal reference with no asset, which the game reads as "none" (its constructor cannot make one)</summary>
        internal static T EmptyReference<T>() where T : class => (T)FormatterServices.GetUninitializedObject(typeof(T));
    }
}
