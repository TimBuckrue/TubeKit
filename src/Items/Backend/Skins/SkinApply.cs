// Skins put on the game's items as they spawn (SkinRegistry says which). Every item the game spawns goes through
// Items.SetupSpawnedItem(GameObject, ObjectHandle<GameObject>, ItemDef), from SpawnItem and SpawnItemAsync, and so do the
// items a save brings back (ObjectSerialization.RestoreObjects calls SpawnItem). A Harmony postfix on it, found by name
// and then by shape, and installed only when a game item has a skin, looks the ItemDef up in one dictionary. For an item
// with a skin:
//  renderers  the item's own MeshRenderers and SkinnedMeshRenderers, inactive ones too, but none under a child that is an
//             item of its own to the game's saves (SaveBoundary), such as an attachment on a gun
//  materials  each sharedMaterials entry the skin names, by the game's material name, is replaced by ONE copy per
//             (original material, skin), shared by every copy of the item: never a new material per spawned object. The
//             copy has the skin's maps and values (GameTextures.CopyWith). In overlay mode its base map is the game's
//             with the skin's laid over it (SkinMaps), made once per (game base map, skin map)
//  restore    a copy is mapped back to its original, so "Default" and a change of choice put the game's materials back
//  check      at an item's first copy, each material the skin names is looked for on the item: one it does not have, one
//             on another shader than the standard one, or a map for one with no base map leaves the skin out on the item
//             with one line in the mod's log, and the next skin is chosen
//  free       at each level change and each change of choice, copies no living item draws with are destroyed, and the
//             textures only they used
// Nothing throws into the game's spawn: the postfix catches everything and logs once per kind of failure.
//
// Game side (v200599): Items.SetupSpawnedItem (private static), Items._spawnedObjects (List<SpawnedItem>: ItemDef,
// Instance), Singleton<Items>.I. The save component is read through SaveBoundary.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using Footlong;
using Footlong.Content;
using HarmonyLib;
using UnityEngine;

namespace TubeKit.Backend
{
    internal static class SkinApply
    {
        internal const string StandardShader = MaterialRules.StandardShader;
        const int FileWait = 5000;
        static MethodInfo setup;
        static FieldInfo spawnedList;
        static bool installed;

        sealed class Copy
        {
            internal Material Mat, Orig;
            internal readonly List<string> Textures = new List<string>();
        }

        /// <summary>the copies by "original's instance ID|skin key"</summary>
        static readonly Dictionary<string, Copy> copies = new Dictionary<string, Copy>(StringComparer.Ordinal);
        /// <summary>each copy's original</summary>
        static readonly Dictionary<Material, Material> originals = new Dictionary<Material, Material>();
        /// <summary>a skin's own maps ("map|skin|path") and the overlays made ("over|game texture's ID|skin|path")</summary>
        static readonly Dictionary<string, Texture2D> textures = new Dictionary<string, Texture2D>(StringComparer.Ordinal);
        static readonly List<Renderer> rbuf = new List<Renderer>();

        /// <summary>for the tests: items skinned at spawn, copies made, overlays made, copies and textures freed</summary>
        internal static int Applied, CopiesMade, Overlays, Freed;
        internal static int CopyCount => copies.Count;
        internal static int TextureCount => textures.Count;

        sealed class SkinFailure : Exception
        {
            internal readonly bool Lasting;
            internal SkinFailure(string m, bool lasting) : base(m) { Lasting = lasting; }
        }

        // ------------------------------------------------------------------------------------------------ boot
        /// <summary>null when the game has what skins need, else what is missing (ItemsBoot)</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static string Probe()
        {
            setup = FindSetup();
            if (setup == null) return "Items.SetupSpawnedItem";
            string boundary = SaveBoundary.Probe();
            if (boundary != null) return boundary;
            spawnedList = AccessTools.Field(typeof(Items), "_spawnedObjects");
            if (spawnedList != null && spawnedList.FieldType != typeof(List<SpawnedItem>)) spawnedList = null;
            if (spawnedList == null) KitLog.Info("skins: the game's list of spawned items was not found, so a skin of a package loaded late shows on items spawned after it");
            UnityEngine.SceneManagement.SceneManager.sceneUnloaded += _ => Host.Post(() => Safe.Run(null, "freeing the skins' materials", Sweep));
            return null;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static MethodInfo FindSetup()
        {
            var t = typeof(Items);
            var byName = AccessTools.Method(t, "SetupSpawnedItem");
            if (Fits(byName)) return byName;
            foreach (var m in t.GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                if (Fits(m)) return m;
            return null;
        }

        static bool Fits(MethodInfo m)
        {
            if (m == null || !m.IsStatic) return false;
            var p = m.GetParameters();
            return p.Length == 3 && p[0].ParameterType == typeof(GameObject) && p[2].ParameterType == typeof(ItemDef);
        }

        /// <summary>the spawn postfix, once, with the first game item that has a skin. A failure turns skins off</summary>
        internal static void Install()
        {
            if (installed || setup == null) return;
            installed = true;
            try
            {
                new Harmony(TubeKitInfo.Guid + "/Items.Skins").Patch(setup, postfix: new HarmonyMethod(typeof(SkinApply), nameof(AfterSetup)));
                KitLog.Detail("skins: the spawn postfix is in");
            }
            catch (Exception e)
            {
                ItemFeatures.Skins.SetUnavailable("the patch on Items.SetupSpawnedItem could not be installed (" + e.GetType().Name + ": " + e.Message + ")");
                KitLog.Warning("TubeKit's skins are off: " + ItemFeatures.Skins.Reason + ". Mods' skins are not put on the game's items, and the game's items look as they are.");
            }
        }

        // ------------------------------------------------------------------------------------------------ the spawn
        static void AfterSetup(object[] __args)
        {
            var map = SkinRegistry.ByDef;
            if (map.Count == 0 || __args == null || __args.Length < 3) return;
            try
            {
                if (!(__args[2] is ItemDef def) || !map.TryGetValue(def, out var si)) return;
                var go = __args[0] as GameObject;
                if (go == null) return;
                Seen(si, go);
                if (si.Chosen == null) return;
                Apply(go, si, si.Chosen);
                Applied++;
            }
            catch (Exception e)
            {
                KitLog.WarningOnce("tk-skin-spawn:" + e.GetType().Name, "TubeKit could not put a skin on an item as it spawned (" + e.GetType().Name + ": " + e.Message + "). It keeps the game's look.");
            }
        }

        static void Seen(SkinnedItem si, GameObject go)
        {
            if (si.Spawned.Count > 0 && si.Spawned.Count % 32 == 0) si.Spawned.RemoveAll(g => g == null);
            si.Spawned.Add(go);
        }

        /// <summary>the copies of an item already in the level, from the game's own list (a package loaded late)</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void FindSpawned(SkinnedItem si)
        {
            if (spawnedList == null) return;
            try
            {
                var items = Singleton<Items>.I;
                if (items == null || !(spawnedList.GetValue(items) is List<SpawnedItem> list)) return;
                foreach (var s in list)
                    if (s.ItemDef == si.Def && s.Instance != null && !si.Spawned.Contains(s.Instance)) si.Spawned.Add(s.Instance);
            }
            catch (Exception e) { KitLog.Debug("skins: reading the game's spawned items: " + e.Message); }
        }

        // ------------------------------------------------------------------------------------------------ applying
        /// <summary>the item's chosen skin on every copy in the level, then what is no longer used freed</summary>
        internal static void Rechoose(SkinnedItem si)
        {
            si.Chosen = SkinRegistry.Choose(si);
            ApplyAll(si);
            Sweep();
        }

        internal static void ApplyAll(SkinnedItem si)
        {
            si.Spawned.RemoveAll(g => g == null);
            foreach (var go in si.Spawned.ToArray())
            {
                try { Apply(go, si, si.Chosen); }
                catch (Exception e) { KitLog.WarningOnce("tk-skin-all:" + e.GetType().Name, "TubeKit could not change the skin of an item (" + e.GetType().Name + ": " + e.Message + ")."); }
            }
        }

        /// <summary>the game's own look back on every copy (its skins are gone)</summary>
        internal static void Restore(SkinnedItem si)
        {
            si.Chosen = null;
            ApplyAll(si);
        }

        /// <summary>
        /// the skin's copies on the item's renderers, in the place of the originals or of another skin's copies. Null: the
        /// originals back. A skin the item fails is left out on it, and the next usable one is put on instead
        /// </summary>
        internal static void Apply(GameObject go, SkinnedItem si, SkinEntry skin)
        {
            var rs = Renderers(go);
            for (int guard = 0; skin != null && guard < 64; guard++)
            {
                string why = null;
                if (!skin.Checked.Contains(si.Def))
                {
                    skin.Checked.Add(si.Def);
                    why = Check(rs, si, skin);
                }
                if (why == null)
                {
                    try
                    {
                        Put(rs, si, skin);
                        return;
                    }
                    catch (SkinFailure f)
                    {
                        if (!f.Lasting)
                        {
                            KitLog.Detail($"skins: {skin.Data.Id} is not on this {si.Id} yet: {f.Message}");
                            Put(rs, si, null);
                            return;
                        }
                        skin.Broken = f.Message;
                        why = f.Message;
                    }
                }
                if (skin.Broken == null) skin.LeftOut.Add(si.Def);
                SkinRegistry.LeaveOut(skin, si.Id, why);
                skin = SkinRegistry.Choose(si);
                si.Chosen = skin;
            }
            Put(rs, si, null);
        }

        /// <summary>
        /// the item's own renderers: MeshRenderers and SkinnedMeshRenderers, inactive ones too, none under a child that is
        /// an item of its own. Main thread
        /// </summary>
        static List<Renderer> Renderers(GameObject go)
        {
            rbuf.Clear();
            Collect(go.transform, true);
            return new List<Renderer>(rbuf);
        }

        static readonly List<Renderer> one = new List<Renderer>();

        static void Collect(Transform t, bool root)
        {
            if (!root && SaveBoundary.IsItemOfItsOwn(t)) return;
            t.GetComponents(one);
            foreach (var r in one)
                if (r is MeshRenderer || r is SkinnedMeshRenderer) rbuf.Add(r);
            for (int i = 0; i < t.childCount; i++) Collect(t.GetChild(i), false);
        }

        /// <summary>the material behind a copy of TubeKit's, else the material itself</summary>
        static Material OriginalOf(Material m) => m != null && originals.TryGetValue(m, out var o) && o != null ? o : m;

        /// <summary>the game's name of a material, without the " (Instance)" Unity adds to a material made for one renderer</summary>
        internal static string NameOf(Material m)
        {
            string n = m != null ? m.name ?? "" : "";
            return n.EndsWith(" (Instance)", StringComparison.Ordinal) ? n.Substring(0, n.Length - 11) : n;
        }

        static void Put(List<Renderer> rs, SkinnedItem si, SkinEntry skin)
        {
            foreach (var r in rs)
            {
                if (r == null) continue;
                var mats = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    var m = mats[i];
                    if (m == null) continue;
                    var orig = OriginalOf(m);
                    var want = skin != null && skin.ByMaterial.ContainsKey(NameOf(orig)) ? CopyOf(orig, si, skin) : orig;
                    if (want != m) { mats[i] = want; changed = true; }
                }
                if (changed) r.sharedMaterials = mats;
            }
        }

        /// <summary>null when the skin fits the item's materials, else why not</summary>
        static string Check(List<Renderer> rs, SkinnedItem si, SkinEntry skin)
        {
            var byName = new Dictionary<string, Material>(StringComparer.Ordinal);
            var names = new List<string>();
            foreach (var r in rs)
            {
                if (r == null) continue;
                foreach (var m in r.sharedMaterials)
                {
                    var o = OriginalOf(m);
                    if (o == null) continue;
                    string n = NameOf(o);
                    if (byName.ContainsKey(n)) continue;
                    byName[n] = o;
                    names.Add(n);
                }
            }
            foreach (var e in skin.Data.Materials)
            {
                if (!byName.TryGetValue(e.Material, out var m))
                    return si.Id + " has no material " + e.Material + ". Its materials: " + (names.Count == 0 ? "none" : And(names));
                string sh = m.shader != null ? m.shader.name : "(none)";
                if (sh != StandardShader)
                    return "the material " + e.Material + " of " + si.Id + " is on the shader " + sh + ", not the game's standard shader (" + StandardShader + "), so a skin cannot change its maps";
                bool maps = e.Base != null || e.Normal != null || e.Packed != null;
                if (maps && (!m.HasProperty(GameTextures.BaseMap) || m.GetTexture(GameTextures.BaseMap) == null))
                    return "the material " + e.Material + " of " + si.Id + " has no base map, so a skin can only tint it. Give it only a color";
            }
            return null;
        }

        internal static string And(IList<string> a)
        {
            if (a.Count == 1) return a[0];
            if (a.Count == 2) return a[0] + " and " + a[1];
            var parts = new string[a.Count];
            a.CopyTo(parts, 0);
            return string.Join(", ", parts, 0, parts.Length - 1) + ", and " + parts[parts.Length - 1];
        }

        // ------------------------------------------------------------------------------------------------ the copies
        /// <summary>the one copy of the original for the skin, made on first use. Throws a SkinFailure when a map fails</summary>
        static Material CopyOf(Material orig, SkinnedItem si, SkinEntry skin)
        {
            string key = orig.GetInstanceID() + "|" + skin.Key;
            if (copies.TryGetValue(key, out var have))
            {
                if (have.Mat != null) return have.Mat;
                copies.Remove(key);
            }
            var e = skin.ByMaterial[NameOf(orig)];
            int index = skin.Data.Materials.IndexOf(e);
            var c = new Copy { Orig = orig };
            Texture baseMap = null;
            if (e.Base != null)
            {
                var mine = Map(skin, e.Base, "materials[" + index + "].base", false, c);
                if (e.IsOverlay)
                {
                    var game = orig.HasProperty(GameTextures.BaseMap) ? orig.GetTexture(GameTextures.BaseMap) : null;
                    if (game == null) throw new SkinFailure("the material " + e.Material + " of " + si.Id + " has no base map, so a skin can only tint it. Give it only a color", true);
                    baseMap = OverlayOf(game, mine, skin, e.Base, c);
                }
                else baseMap = mine;
            }
            var normal = e.Normal != null ? Map(skin, e.Normal, "materials[" + index + "].normal", true, c) : null;
            var packed = e.Packed != null ? Map(skin, e.Packed, "materials[" + index + "].packed", true, c) : null;
            c.Mat = GameTextures.CopyWith(orig, orig.name + " (" + skin.Data.Id + ")", baseMap, normal, packed, e.Color, e.NormalScale, !e.IsOverlay);
            copies[key] = c;
            originals[c.Mat] = orig;
            CopiesMade++;
            return c.Mat;
        }

        /// <summary>a skin's own map, loaded once. A map of the wrong kind is used as it is, with one warning that says what to fix</summary>
        static Texture2D Map(SkinEntry skin, string path, string field, bool linear, Copy c)
        {
            string key = "map|" + skin.Key + "|" + path;
            c.Textures.Add(key);
            if (textures.TryGetValue(key, out var have) && have != null) return have;
            var tex = Packages.LooseTexture(skin.Package, path, FileWait, out bool isLinear, out string why, out bool fatal);
            if (tex == null) throw new SkinFailure(why, fatal);
            tex.hideFlags |= HideFlags.DontUnloadUnusedAsset;
            textures[key] = tex;
            string what = $"Skin {skin.Data.Id}: {field}: {path}";
            if (!linear && isLinear)
                skin.Mod.Log.WarningOnce("tk-skinmap:" + key, $"{what} is a linear map, such as a normal or packed map, and the base map is a color map. Export it as a color texture.");
            else if (linear && !isLinear)
                skin.Mod.Log.WarningOnce("tk-skinmap:" + key, field.EndsWith(".normal", StringComparison.Ordinal)
                    ? $"{what} is a color map, and a normal map is linear. Export it as a normal map."
                    : $"{what} is a color map, and a packed map is linear. Export it as a linear texture.");
            return tex;
        }

        /// <summary>the game's base map with the skin's overlay laid over it, made once per (game texture, skin map)</summary>
        static Texture2D OverlayOf(Texture game, Texture2D mine, SkinEntry skin, string path, Copy c)
        {
            string key = "over|" + game.GetInstanceID() + "|" + skin.Key + "|" + path;
            c.Textures.Add(key);
            if (textures.TryGetValue(key, out var have) && have != null) return have;
            Texture2D tex;
            try { tex = SkinMaps.Overlay(game, mine, game.name + " (" + skin.Data.Id + ")"); }
            catch (Exception e) { throw new SkinFailure("the overlay could not be laid over " + game.name + " (" + e.GetType().Name + ": " + e.Message + ")", true); }
            tex.hideFlags |= HideFlags.DontUnloadUnusedAsset;
            textures[key] = tex;
            Overlays++;
            return tex;
        }

        // ------------------------------------------------------------------------------------------------ freeing
        /// <summary>the copies no living item draws with destroyed, and the textures only they used</summary>
        internal static void Sweep()
        {
            if (copies.Count == 0 && textures.Count == 0) return;
            var drawn = new HashSet<Material>();
            foreach (var si in SkinRegistry.ByDef.Values)
            {
                si.Spawned.RemoveAll(g => g == null);
                foreach (var go in si.Spawned)
                    foreach (var r in Renderers(go))
                        if (r != null) foreach (var m in r.sharedMaterials) if (m != null) drawn.Add(m);
            }
            var used = new HashSet<string>(StringComparer.Ordinal);
            foreach (var kv in new List<KeyValuePair<string, Copy>>(copies))
            {
                var c = kv.Value;
                if (c.Mat != null && c.Orig != null && drawn.Contains(c.Mat))
                {
                    foreach (var t in c.Textures) used.Add(t);
                    continue;
                }
                copies.Remove(kv.Key);
                if (c.Mat != null)
                {
                    originals.Remove(c.Mat);
                    UnityEngine.Object.Destroy(c.Mat);
                }
                Freed++;
            }
            foreach (var m in new List<Material>(originals.Keys)) if (m == null) originals.Remove(m);
            foreach (var kv in new List<KeyValuePair<string, Texture2D>>(textures))
            {
                if (used.Contains(kv.Key)) continue;
                textures.Remove(kv.Key);
                if (kv.Value != null) UnityEngine.Object.Destroy(kv.Value);
                Freed++;
            }
        }

        /// <summary>tests: the original behind one of TubeKit's copies, or null when it is not one</summary>
        internal static Material OriginalForTests(Material copy) => copy != null && originals.TryGetValue(copy, out var o) ? o : null;
    }
}
