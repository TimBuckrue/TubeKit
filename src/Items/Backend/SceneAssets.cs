// What the Items module holds for one scene: tracked assets, game item templates, rail-click profiles, and the small
// textures materials share. All of it goes when Unity unloads the scene: assets are destroyed, template handles released
// (a load still pending is completed first, so a handle never leaks).
//
// Game side: ExternalReference<ItemDef>.Create / GetAsset, ContentLoadManager.GetAssetsOfType<ItemDef>, ItemDef.Prefab
// (GetHandleAsync), IContentLoadRequest<GameObject> (Completed, Handle, WaitForCompletionSynchronously), ObjectHandle
// (Object, Release), Attachment._audioAttachment, AudioProfileAttachment._indexClick.
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Footlong;
using Footlong.Content;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TubeKit.Backend
{
    /// <summary>one game item's prefab, loaded through the content system for one scene</summary>
    internal sealed class TemplateEntry
    {
        internal string Asked;
        internal string RefId;
        internal Scene Scene;
        internal readonly Feature Status;
        internal GameObject Prefab;
        internal object Request;        // IContentLoadRequest<GameObject>
        internal object Handle;         // ObjectHandle<GameObject>
        internal bool Released;
        internal readonly List<Action> WhenDone = new List<Action>();

        internal TemplateEntry(string asked)
        {
            Asked = asked;
            Status = new Feature("game item " + asked, FeatureState.Waiting, "loading");
        }

        internal bool Done => Status.State != FeatureState.Waiting;
    }

    internal static class SceneAssets
    {
        sealed class Kit
        {
            internal Scene Scene;
            internal readonly List<UnityEngine.Object> Tracked = new List<UnityEngine.Object>();
            internal readonly Dictionary<string, TemplateEntry> Templates = new Dictionary<string, TemplateEntry>(StringComparer.Ordinal);
            internal readonly Dictionary<string, UnityEngine.Object> RailAudio = new Dictionary<string, UnityEngine.Object>(StringComparer.Ordinal);
            internal readonly Dictionary<string, Texture2D> Textures = new Dictionary<string, Texture2D>(StringComparer.Ordinal);
        }

        static readonly Dictionary<int, Kit> kits = new Dictionary<int, Kit>();
        static readonly Dictionary<string, ItemDef> itemsByName = new Dictionary<string, ItemDef>(StringComparer.Ordinal);
        static int itemsByNameInit = -1;
        static bool hooked;
        static Poller poller;

        internal static void Hook()
        {
            if (hooked) return;
            hooked = true;
            SceneManager.sceneUnloaded += OnSceneUnloaded;
        }

        static Kit Current()
        {
            var s = SceneManager.GetActiveScene();
            if (!kits.TryGetValue(s.handle, out var k))
            {
                k = new Kit { Scene = s };
                kits[s.handle] = k;
            }
            return k;
        }

        internal static Scene ActiveScene => SceneManager.GetActiveScene();

        static int untracked;
        static readonly Dictionary<string, Texture2D> sessionTextures = new Dictionary<string, Texture2D>(StringComparer.Ordinal);

        /// <summary>
        /// while the scope is open, assets made are kept for the session instead of the scene (a round's prefab outlives
        /// every scene). Main thread only
        /// </summary>
        internal static IDisposable Untracked()
        {
            untracked++;
            return new Scope();
        }

        sealed class Scope : IDisposable
        {
            bool done;
            public void Dispose() { if (!done) { done = true; untracked--; } }
        }

        internal static T Track<T>(T asset) where T : UnityEngine.Object
        {
            if (asset == null || untracked > 0) return asset;
            var k = Current();
            if (!k.Tracked.Contains(asset)) k.Tracked.Add(asset);
            return asset;
        }

        static void OnSceneUnloaded(Scene scene)
        {
            if (!kits.TryGetValue(scene.handle, out var k)) return;
            kits.Remove(scene.handle);
            foreach (var t in k.Templates.Values) Safe.Run(null, "releasing the game item " + t.Asked, () => Release(t));
            foreach (var o in k.Tracked) if (o != null) UnityEngine.Object.Destroy(o);
            foreach (var o in k.RailAudio.Values) if (o != null) UnityEngine.Object.Destroy(o);
            foreach (var o in k.Textures.Values) if (o != null) UnityEngine.Object.Destroy(o);
            k.Tracked.Clear();
            Packages.ForgetScene(scene);
            KitLog.Detail($"items: scene {scene.name} unloaded: {k.Templates.Count} game item template(s) released");
        }

        // ------------------------------------------------------------------------------------------ small textures
        /// <summary>a 4 x 4 texture of one color, shared in the scene (flat normals, packed values)</summary>
        internal static Texture2D Solid(string key, Color32 c, bool linear)
        {
            var k = Current();
            var dict = untracked > 0 ? sessionTextures : k.Textures;
            if (dict.TryGetValue(key, out var t) && t != null) return t;
            t = new Texture2D(4, 4, TextureFormat.RGBA32, false, linear) { name = "TubeKit " + key };
            var px = new Color32[16];
            for (int i = 0; i < 16; i++) px[i] = c;
            t.SetPixels32(px);
            t.Apply(false, true);
            if (untracked > 0) t.hideFlags = HideFlags.DontUnloadUnusedAsset;
            dict[key] = t;
            return t;
        }

        // ------------------------------------------------------------------------------------------ templates
        /// <summary>the scene's template for a game item, started on the first ask</summary>
        internal static TemplateEntry Template(string itemId)
        {
            var k = Current();
            string key = itemId ?? "";
            if (k.Templates.TryGetValue(key, out var e)) return e;
            e = new TemplateEntry(key) { Scene = k.Scene };
            k.Templates[key] = e;
            if (string.IsNullOrEmpty(itemId)) { e.Status.SetUnavailable("no game item was named"); return e; }
            if (!TubeFeatures.Items.IsAvailable) { e.Status.SetUnavailable(ItemsModule.Reason()); return e; }
            if (!TubeGame.IsContentReady) { e.Status.SetUnavailable("the game's content system is not up yet"); return e; }
            if (!Safe.Run(null, "loading the game item " + itemId, () => StartLoad(e)))
                e.Status.SetUnavailable("the game item " + itemId + " could not be loaded");
            if (!e.Done) EnsurePoller();
            return e;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void StartLoad(TemplateEntry e)
        {
            var def = FindItem(e.Asked);
            if (def == null)
            {
                e.Status.SetUnavailable("the game has no item " + e.Asked);
                return;
            }
            e.RefId = def.RefId.RefId;
            var req = def.Prefab.GetHandleAsync();
            e.Request = req;
            Poll(e);
        }

        /// <summary>a game item's definition by its full ID, its name, or the tail of its ID, or null</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static ItemDef FindItem(string name)
        {
            if (name.StartsWith("extref://", StringComparison.Ordinal)) return Lookup<ItemDef>(name);
            var direct = Lookup<ItemDef>("extref://footlong.base/" + name);
            if (direct != null) return direct;
            if (itemsByNameInit != TubeGame.ContentInitCount)
            {
                itemsByName.Clear();
                foreach (var d in ContentLoadManager.GetAssetsOfType<ItemDef>())
                {
                    if (d == null) continue;
                    if (!itemsByName.ContainsKey(d.name)) itemsByName[d.name] = d;
                    var rid = d.RefId.RefId;
                    if (rid != null)
                    {
                        var tail = rid.Substring(rid.LastIndexOf('/') + 1);
                        if (!itemsByName.ContainsKey(tail)) itemsByName[tail] = d;
                    }
                }
                itemsByNameInit = TubeGame.ContentInitCount;
            }
            return itemsByName.TryGetValue(name, out var x) ? x : null;
        }

        /// <summary>a content asset by its full ID, or null, without the error line the game writes for a missing one</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static T Lookup<T>(string refId) where T : ReferencableAsset
        {
            if (string.IsNullOrEmpty(refId)) return null;
            return ContentTables.ByExtRef.TryGetValue(refId, out var a) ? a as T : null;
        }

        /// <summary>a game surface by its name or full ID, or null</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static SurfaceMaterialDef Surface(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            if (name.StartsWith("extref://", StringComparison.Ordinal)) return Lookup<SurfaceMaterialDef>(name);
            if (surfacesInit != TubeGame.ContentInitCount)
            {
                surfaces.Clear();
                foreach (var s in ContentLoadManager.GetAssetsOfType<SurfaceMaterialDef>())
                {
                    if (s == null) continue;
                    if (!surfaces.ContainsKey(s.name)) surfaces[s.name] = s;
                    var rid = s.RefId.RefId;
                    if (rid != null)
                    {
                        var tail = rid.Substring(rid.LastIndexOf('/') + 1);
                        if (!surfaces.ContainsKey(tail)) surfaces[tail] = s;
                    }
                }
                surfacesInit = TubeGame.ContentInitCount;
            }
            return surfaces.TryGetValue(name, out var d) ? d : null;
        }

        static readonly Dictionary<string, SurfaceMaterialDef> surfaces = new Dictionary<string, SurfaceMaterialDef>(StringComparer.Ordinal);
        static int surfacesInit = -1;

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void Poll(TemplateEntry e)
        {
            if (e.Done || e.Released) return;
            var req = e.Request as IContentLoadRequest<GameObject>;
            if (req == null || !req.Completed) return;
            var h = req.Handle;
            e.Handle = h;
            e.Prefab = h != null ? h.Object : null;
            if (e.Prefab == null) e.Status.SetUnavailable("the prefab of " + e.Asked + " did not load");
            else
            {
                ReadMountTriggerLayer(e.Prefab);
                Safe.Run(null, "reading the game's mount layer", () => ItemMounts.ReadRailLayer(e.Prefab));
                e.Status.SetAvailable();
            }
            Finish(e);
        }

        /// <summary>finishes a pending load at once (a spawn that cannot wait)</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void WaitNow(TemplateEntry e)
        {
            if (e == null || e.Done || e.Released) return;
            if (e.Request is IContentLoadRequest<GameObject> req && !req.Completed) req.WaitForCompletionSynchronously();
            Poll(e);
        }

        static void Finish(TemplateEntry e)
        {
            var list = e.WhenDone.ToArray();
            e.WhenDone.Clear();
            foreach (var a in list) Safe.Run(null, "work waiting for the game item " + e.Asked, a);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void Release(TemplateEntry e)
        {
            if (e.Released) return;
            e.Released = true;
            if (e.Handle == null && e.Request is IContentLoadRequest<GameObject> req)
            {
                if (!req.Completed) req.WaitForCompletionSynchronously();
                e.Handle = req.Handle;
            }
            if (e.Handle is ObjectHandle<GameObject> h) h.Release();
            e.Handle = null;
            e.Prefab = null;
            if (e.Status.State == FeatureState.Available || e.Status.State == FeatureState.Waiting)
                e.Status.Set(FeatureState.Unavailable, "its scene was unloaded");
            e.WhenDone.Clear();
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void ReadMountTriggerLayer(GameObject prefab)
        {
            if (ItemsGame.MountTriggerLayerRead || prefab.GetComponent<Attachment>() == null) return;
            foreach (var c in prefab.GetComponentsInChildren<Collider>(true))
                if (c != null && c.isTrigger && c.gameObject != prefab)
                {
                    ItemsGame.MountTriggerLayer = c.gameObject.layer;
                    ItemsGame.MountTriggerLayerRead = true;
                    KitLog.Detail("items: the game's mount triggers are on layer " + c.gameObject.layer + " (from " + prefab.name + ")");
                    return;
                }
        }

        static void EnsurePoller()
        {
            if (poller != null) return;
            var host = Host.Instance;
            if (host == null) return;
            poller = host.gameObject.GetComponent<Poller>() ?? host.gameObject.AddComponent<Poller>();
        }

        internal static void PollAll()
        {
            foreach (var k in kits.Values)
                foreach (var e in k.Templates.Values)
                    if (!e.Done) Safe.Run(null, "loading the game item " + e.Asked, () => Poll(e));
        }

        internal sealed class Poller : MonoBehaviour
        {
            void Update() => PollAll();
        }

        // ------------------------------------------------------------------------------------------ rail clicks
        /// <summary>
        /// A runtime AudioProfileAttachment with only the game item's IndexClick (its attach and detach events stay empty,
        /// so the item's own sounds are the only ones), made once per item and scene. Null until the template is loaded or
        /// when it has none.
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static AudioProfileAttachment RailAudio(TemplateEntry e, out string why)
        {
            why = null;
            var k = Current();
            if (k.RailAudio.TryGetValue(e.Asked, out var have)) return have as AudioProfileAttachment;
            if (!e.Done) { why = "waiting"; return null; }
            AudioProfileAttachment made = null;
            if (e.Prefab == null) why = "the game item " + e.Asked + " did not load";
            else
            {
                var att = e.Prefab.GetComponent<Attachment>();
                if (att == null) why = "the game item " + e.Asked + " is not an attachment";
                else
                {
                    var r = (ExternalReference<AudioProfileAttachment>)ItemsGame.AttAudioRef.GetValue(att);
                    if (!r.TryGetAsset(out var game) || game == null) why = "the game item " + e.Asked + " has no attachment sounds";
                    else
                    {
                        made = ScriptableObject.CreateInstance<AudioProfileAttachment>();
                        made.name = "TubeKit rail clicks of " + e.Asked;
                        made.hideFlags = HideFlags.DontUnloadUnusedAsset;
                        ItemsGame.ProfileIndexClick.SetValue(made, game.IndexClick);
                    }
                }
            }
            k.RailAudio[e.Asked] = made;
            return made;
        }
    }
}
