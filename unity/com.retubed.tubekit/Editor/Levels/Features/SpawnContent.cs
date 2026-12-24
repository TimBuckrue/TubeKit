// What TubeKit Spawn's search lists, Scene view boxes, and checks know of the things a spawn names: the game's items with
// their sizes and the game's Sosig profiles with their names, families, roles, and flags, both from the project's game
// content list (UserSettings\TubeKit\content.json, written by tubekit.py content from the author's own game), and the
// mod's own items, from the profiles that list the level's scene.
//
// The listing is read again when its file changes. A listing older than TubeKit 1.2.0 has no sizes and no profile
// fields: the lists still work, the boxes are drawn at a stand-in size, and the size checks are skipped.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using TubeKit.Backend;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TubeKit.Unity.Editor
{
    /// <summary>a game item of the listing</summary>
    internal sealed class GameItemInfo
    {
        internal string Id, Name;
        /// <summary>the box it takes in its own space, or null when the listing has no size</summary>
        internal Bounds? Box;
    }

    /// <summary>a Sosig profile of the listing</summary>
    internal sealed class ProfileInfo
    {
        internal string Id, Asset, DisplayName, Family, Role, Body;
        /// <summary>null when the listing does not say</summary>
        internal bool? Spawnable, Civilian, Perceives;
        internal string Shown => !string.IsNullOrEmpty(DisplayName) ? DisplayName : Asset ?? Id;
    }

    /// <summary>an item of the mod, from a profile that lists the level</summary>
    internal sealed class OwnItemInfo
    {
        internal string Id, Name;
        internal GameObject Prefab;
        internal TubeKitItem Item;
        /// <summary>true when the game can place it: the VendO lists it, or it is a round, magazine, or gun made from a game item</summary>
        internal bool Placeable;
        internal Bounds Box;
    }

    internal static class SpawnContent
    {
        /// <summary>the stand-in size of an item whose size is not known, in meters</summary>
        internal static readonly Vector3 UnknownSize = new Vector3(0.3f, 0.3f, 0.3f);

        /// <summary>for the tests: a listing file other than the project's. Null: the project's</summary>
        internal static string PathOverride;

        static string loadedFrom;
        static DateTime loadedStamp;
        static Dictionary<string, GameItemInfo> items;
        static Dictionary<string, ProfileInfo> profiles;
        static List<GameItemInfo> itemList;
        static List<ProfileInfo> profileList;

        static string ListingPath => PathOverride ?? ContentList.Path;

        /// <summary>true when there is a listing to choose from</summary>
        internal static bool Listed { get { Ensure(); return items != null; } }

        /// <summary>true when the listing has items' sizes (TubeKit 1.2.0 or newer)</summary>
        internal static bool HasSizes { get { Ensure(); return items != null && itemList.Exists(i => i.Box.HasValue); } }

        /// <summary>true when the listing has the profiles' names and flags (TubeKit 1.2.0 or newer)</summary>
        internal static bool HasProfileFields { get { Ensure(); return profiles != null && profileList.Exists(p => p.Spawnable.HasValue); } }

        /// <summary>the game's items, sorted by ID. Empty without a listing</summary>
        internal static IReadOnlyList<GameItemInfo> Items { get { Ensure(); return itemList ?? new List<GameItemInfo>(); } }

        /// <summary>the game's Sosig profiles, sorted by ID. Empty without a listing</summary>
        internal static IReadOnlyList<ProfileInfo> Profiles { get { Ensure(); return profileList ?? new List<ProfileInfo>(); } }

        /// <summary>a game item by its full content ID, or null</summary>
        internal static GameItemInfo Item(string id)
        {
            Ensure();
            return items != null && id != null && items.TryGetValue(id, out var i) ? i : null;
        }

        /// <summary>a Sosig profile by its full content ID, or null</summary>
        internal static ProfileInfo Profile(string id)
        {
            Ensure();
            return profiles != null && id != null && profiles.TryGetValue(id, out var p) ? p : null;
        }

        /// <summary>
        /// the game item whose ID ends in this name, such as Target_PopSteelPlate20cm, whatever the path before it
        /// (extref://footlong.base/Item/Target_PopSteelPlate20cm), the game's own first, or null
        /// </summary>
        internal static GameItemInfo ItemByName(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            GameItemInfo other = null;
            foreach (var i in Items)
            {
                if (VendoMath.Tail(i.Id) != name) continue;
                if (i.Id.StartsWith("extref://" + VendoMath.GameModule + "/", StringComparison.Ordinal)) return i;
                if (other == null) other = i;
            }
            return other;
        }

        internal static void Reload()
        {
            loadedFrom = null;
            lookedAt = -10;
            Ensure();
        }

        /// <summary>the listing's file is looked at again at most this often, in seconds: the drawings ask for every spawn</summary>
        const double LookEvery = 1.0;
        static double lookedAt = -10;

        static void Ensure()
        {
            double now = EditorApplication.timeSinceStartup;
            if (loadedFrom != null && now - lookedAt < LookEvery) return;
            lookedAt = now;
            EditorCost.ContentFileChecks++;
            string p;
            try { p = ListingPath; }
            catch (Exception) { return; }
            DateTime stamp = File.Exists(p) ? File.GetLastWriteTimeUtc(p) : DateTime.MinValue;
            if (loadedFrom == p && stamp == loadedStamp) return;
            loadedFrom = p;
            loadedStamp = stamp;
            items = null;
            profiles = null;
            itemList = null;
            profileList = null;
            if (stamp == DateTime.MinValue) return;
            try { Read(File.ReadAllText(p, Encoding.UTF8)); }
            catch (Exception)
            {
                items = null;
                profiles = null;
            }
        }

        static void Read(string text)
        {
            var doc = PackageJson.Parse(text);
            if (doc.Kind != JKind.Object) return;
            var kind = doc.Get("kind");
            var complete = doc.Get("complete");
            var kinds = doc.Get("kinds");
            if (kind == null || kind.Kind != JKind.String || kind.String != "tubekit-content") return;
            if (complete == null || complete.Kind != JKind.Bool || !complete.Bool) return;
            if (kinds == null || kinds.Kind != JKind.Object) return;
            var newItems = new Dictionary<string, GameItemInfo>(StringComparer.Ordinal);
            var newProfiles = new Dictionary<string, ProfileInfo>(StringComparer.Ordinal);
            var rows = kinds.Get(ContentList.Items);
            if (rows != null && rows.Kind == JKind.Array)
                foreach (var row in rows.Items)
                {
                    string id = Text(row, "id");
                    if (id == null || newItems.ContainsKey(id)) continue;
                    newItems[id] = new GameItemInfo { Id = id, Name = Text(row, "name") ?? VendoMath.Tail(id), Box = BoxOf(row.Get("bounds")) };
                }
            rows = kinds.Get("sosig-profiles");
            if (rows != null && rows.Kind == JKind.Array)
                foreach (var row in rows.Items)
                {
                    string id = Text(row, "id");
                    if (id == null || newProfiles.ContainsKey(id)) continue;
                    newProfiles[id] = new ProfileInfo
                    {
                        Id = id, Asset = Text(row, "asset") ?? Text(row, "name"), DisplayName = Text(row, "displayName"), Family = Text(row, "family"),
                        Role = Text(row, "role"), Body = Text(row, "body"), Spawnable = Flag(row, "spawnable"), Civilian = Flag(row, "civilian"),
                        Perceives = Flag(row, "perceives"),
                    };
                }
            items = newItems;
            profiles = newProfiles;
            itemList = new List<GameItemInfo>(newItems.Values);
            itemList.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));
            profileList = new List<ProfileInfo>(newProfiles.Values);
            profileList.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));
        }

        static string Text(JValue row, string key)
        {
            if (row == null || row.Kind != JKind.Object) return null;
            var v = row.Get(key);
            return v != null && v.Kind == JKind.String && v.String.Length > 0 ? v.String : null;
        }

        static bool? Flag(JValue row, string key)
        {
            var v = row != null && row.Kind == JKind.Object ? row.Get(key) : null;
            return v != null && v.Kind == JKind.Bool ? v.Bool : (bool?)null;
        }

        static Bounds? BoxOf(JValue v)
        {
            if (v == null || v.Kind != JKind.Array || v.Items.Count != 6) return null;
            var n = new float[6];
            for (int i = 0; i < 6; i++)
            {
                if (v.Items[i].Kind != JKind.Number) return null;
                n[i] = (float)v.Items[i].Number;
            }
            if (!(n[3] > 0f && n[4] > 0f && n[5] > 0f)) return null;
            return new Bounds(new Vector3(n[0], n[1], n[2]), new Vector3(n[3], n[4], n[5]));
        }

        // ------------------------------------------------------------------------------------------ the mod's items
        static int ownHandle, ownVersion = -1;
        static bool ownForgotten = true, ownWanted;
        static List<OwnItemInfo> ownList = new List<OwnItemInfo>();

        [InitializeOnLoadMethod]
        static void WatchOwnItems() => EditorApplication.update += () =>
        {
            if (!ownWanted || !LevelChecks.Settled) return;
            ownWanted = false;
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).handle == ownHandle) { OwnItems(SceneManager.GetSceneAt(i), true); break; }
        };

        /// <summary>
        /// The items of the profiles that list this scene, each once by ID, sorted by ID, as last read. Read at once for
        /// another scene or after ForgetOwnItems. After an editor change they are read again on the editor's update once the
        /// changes settle, never inside a draw. fresh: read them now (once per level check: SpawnExport)
        /// </summary>
        internal static List<OwnItemInfo> OwnItems(Scene scene, bool fresh = false)
        {
            int handle = scene.IsValid() ? scene.handle : 0;
            if (!fresh && handle == ownHandle && !ownForgotten)
            {
                if (ownVersion != ExportCache.Version) ownWanted = true;
                return ownList;
            }
            string path = scene.IsValid() ? scene.path : "";
            ownHandle = handle;
            ownVersion = ExportCache.Version;
            ownForgotten = false;
            EditorCost.OwnItemReads++;
            var list = new List<OwnItemInfo>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            if (path.Length > 0)
                foreach (var g in AssetDatabase.FindAssets("t:" + nameof(TubeKitModProfile)))
                {
                    var p = AssetDatabase.LoadAssetAtPath<TubeKitModProfile>(AssetDatabase.GUIDToAssetPath(g));
                    if (p == null || p.levels == null || p.items == null || !ListsScene(p, path)) continue;
                    foreach (var go in p.items)
                    {
                        var it = go != null ? go.GetComponent<TubeKitItem>() : null;
                        string id = it != null ? (it.id ?? "").Trim() : "";
                        if (id.Length == 0 || !seen.Add(id)) continue;
                        list.Add(new OwnItemInfo
                        {
                            Id = id, Name = string.IsNullOrWhiteSpace(it.displayName) ? id : it.displayName.Trim(), Prefab = go, Item = it,
                            Placeable = (it.vendo != null && it.vendo.listed) || go.GetComponent<TubeKitFirearm>() != null
                                        || go.GetComponent<TubeKitMagazine>() != null || go.GetComponent<TubeKitRound>() != null,
                            Box = LocalBox(go) ?? new Bounds(Vector3.up * UnknownSize.y * 0.5f, UnknownSize),
                        });
                    }
                }
            list.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));
            ownList = list;
            return list;
        }

        /// <summary>forgets the mod's items read, so the next call reads them again</summary>
        internal static void ForgetOwnItems() => ownForgotten = true;

        static bool ListsScene(TubeKitModProfile p, string scenePath)
        {
            foreach (var o in p.levels)
                if (o != null && AssetDatabase.GetAssetPath(o) == scenePath) return true;
            return false;
        }

        /// <summary>the box around what a prefab draws (else its colliders), in its root's space, or null when it has neither</summary>
        internal static Bounds? LocalBox(GameObject root)
        {
            if (root == null) return null;
            var toRoot = root.transform.worldToLocalMatrix;
            bool any = false;
            var box = new Bounds();
            void Add(Matrix4x4 m, Bounds local)
            {
                for (int i = 0; i < 8; i++)
                {
                    var corner = local.center + Vector3.Scale(local.extents, new Vector3((i & 1) != 0 ? 1 : -1, (i & 2) != 0 ? 1 : -1, (i & 4) != 0 ? 1 : -1));
                    var pt = m.MultiplyPoint3x4(corner);
                    if (!any) { box = new Bounds(pt, Vector3.zero); any = true; }
                    else box.Encapsulate(pt);
                }
            }
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                var mr = mf.GetComponent<MeshRenderer>();
                if (mf.sharedMesh == null || mr == null || !mr.enabled || !On(mf.transform, root.transform)) continue;
                Add(toRoot * mf.transform.localToWorldMatrix, mf.sharedMesh.bounds);
            }
            if (any) return box;
            foreach (var col in root.GetComponentsInChildren<Collider>(true))
            {
                if (!col.enabled || col.isTrigger || !On(col.transform, root.transform)) continue;
                var m = toRoot * col.transform.localToWorldMatrix;
                switch (col)
                {
                    case BoxCollider bc: Add(m, new Bounds(bc.center, bc.size)); break;
                    case SphereCollider sc: Add(m, new Bounds(sc.center, Vector3.one * sc.radius * 2f)); break;
                    case CapsuleCollider cc:
                        var size = Vector3.one * cc.radius * 2f;
                        size[cc.direction] = Mathf.Max(cc.height, cc.radius * 2f);
                        Add(m, new Bounds(cc.center, size));
                        break;
                    case MeshCollider mc when mc.sharedMesh != null: Add(m, mc.sharedMesh.bounds); break;
                }
            }
            return any ? box : (Bounds?)null;
        }

        static bool On(Transform t, Transform root)
        {
            for (var x = t; x != null; x = x.parent)
            {
                if (!x.gameObject.activeSelf) return false;
                if (x == root) break;
            }
            return true;
        }
    }
}
