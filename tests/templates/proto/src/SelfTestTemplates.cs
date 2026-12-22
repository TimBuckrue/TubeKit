// The procedure under test: mod definitions made fresh from a template's (never by instantiating the template's
// ItemDef), registered in the game's content tables at every content initialization, a prefab entry the game's own
// loader serves for a mod round, and the copy procedure: an inactive copy of the template, changed, then switched on
// and given the game's spawn bookkeeping. Developer build only.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using Footlong;
using Footlong.Content;
using Footlong.FirearmModules;
using Footlong.Serialization;
using UnityEngine;

namespace TubeKitTemplateProto
{
    internal static class Defs
    {
        public const string Base = "extref://footlong.base/";

        // what this session registered, added again after every content initialization
        static readonly List<(ReferencableAsset asset, Type type, string id)> assets = new List<(ReferencableAsset, Type, string)>();
        static readonly List<(string guid, GameObject prefab, string name)> prefabs = new List<(string, GameObject, string)>();
        static readonly Dictionary<string, object> loadData = new Dictionary<string, object>();
        static bool hooked;
        public static int Applies;
        public static string LastApplyError;

        public static Dictionary<Type, List<ReferencableAsset>> ByType =>
            (Dictionary<Type, List<ReferencableAsset>>)R.Static(typeof(ContentLoadManager), "ReferencableAssetsByType");
        public static Dictionary<string, ReferencableAsset> ByExtRef =>
            (Dictionary<string, ReferencableAsset>)R.Static(typeof(ContentLoadManager), "ReferencableAssetsByExtRef");
        public static IDictionary ByGuid => (IDictionary)R.Static(typeof(ContentLoadManager), "AssetsByGuid");

        public static string Full(string id) => id.StartsWith("extref://") ? id : Base + id;

        public static ItemDef Item(string id)
        {
            var t = ByExtRef;
            if (t != null && t.TryGetValue(Full(id), out var a) && a is ItemDef d) return d;
            return null;
        }

        public static string IdOf(ReferencableAsset a) => a == null ? null : a.RefId.RefId;

        /// <summary>copies every serialized field (arrays and lists cloned, their elements shared)</summary>
        public static void CopyFields(object from, object to)
        {
            foreach (var f in Dumper.SerializedFieldsOf(from.GetType()))
            {
                var v = f.GetValue(from);
                if (v is Array arr) v = arr.Clone();
                else if (v is IList list && v.GetType().IsGenericType)
                {
                    var copy = (IList)Activator.CreateInstance(v.GetType());
                    foreach (var x in list) copy.Add(x);
                    v = copy;
                }
                f.SetValue(to, v);
            }
        }

        /// <summary>
        /// a new ItemDef for a copy of the template: its own content ID, the template's values, a fresh property of each
        /// of the template's property types with the template's values, a hidden VendO entry with the given name
        /// </summary>
        public static ItemDef MakeItem(ItemDef template, string id, string shownName, J rep, Action<ItemDef> tweak = null)
        {
            string contentId = TemplateProto.Mod.ContentId("Item", id);
            var def = ScriptableObject.CreateInstance<ItemDef>();
            def.name = "TemplateProto " + id;
            def.hideFlags = HideFlags.DontUnloadUnusedAsset;
            def.RefId = ExternalReference.Create(contentId);
            foreach (var f in new[] { "_prefab", "_massGrams", "_bounds", "_icon", "_viewAxis", "_spawnUpAxis" })
            {
                var fi = R.Field(typeof(ItemDef), f);
                if (fi != null) fi.SetValue(def, fi.GetValue(template));
            }
            var props = new List<object>();
            foreach (var p in template.GetAllProperties())
            {
                if (p == null) continue;
                var np = def.AddProperty(p.GetType());
                np.hideFlags = HideFlags.DontUnloadUnusedAsset;
                CopyFields(p, np);
                props.Add(p.GetType().Name);
            }
            if (def.TryGetProperty<ItemSpawnerDef>(out var sp))
            {
                R.Set(sp, "_itemName", shownName);
                R.Set(sp, "_isHidden", true);
                R.Set(sp, "_relatedItems", new ExternalReference<ItemDef>[0]);
            }
            else
            {
                sp = def.AddProperty<ItemSpawnerDef>();
                sp.hideFlags = HideFlags.DontUnloadUnusedAsset;
                R.Set(sp, "_itemName", shownName);
                R.Set(sp, "_isHidden", true);
                R.Set(sp, "_spriteRef", (InternalReference<Sprite>)FormatterServices.GetUninitializedObject(typeof(InternalReference<Sprite>)));
                props.Add("ItemSpawnerDef (made: the template has none)");
            }
            tweak?.Invoke(def);
            if (rep != null)
            {
                rep["contentId"] = contentId;
                rep["template"] = IdOf(template);
                rep["properties"] = props;
                rep["massGrams"] = def.MassGrams;
            }
            Register(def, typeof(ItemDef), contentId);
            return def;
        }

        /// <summary>an internal reference to a prefab entry of this session (its constructor refuses at run time)</summary>
        public static InternalReference<GameObject> PrefabRef(string guid)
        {
            var r = (InternalReference<GameObject>)FormatterServices.GetUninitializedObject(typeof(InternalReference<GameObject>));
            R.Set(r, "_assetGuid", guid);
            R.Set(r, "_subAssetName", "");
            R.Set(r, "_subAssetType", "");
            return r;
        }

        public static void Register(ReferencableAsset a, Type listedAs, string id)
        {
            if (!assets.Any(x => ReferenceEquals(x.asset, a))) assets.Add((a, listedAs, id));
        }

        /// <summary>a prefab the game's loader returns for the guid (ContentLoadManager.AssetsByGuid, an entry with no bundle)</summary>
        public static void RegisterPrefab(string guid, GameObject prefab, string name)
        {
            prefabs.RemoveAll(p => p.guid == guid);
            prefabs.Add((guid, prefab, name));
        }

        public static object LoadDataOf(string guid) => loadData.TryGetValue(guid, out var d) ? d : null;

        /// <summary>everything registered goes into the tables now and after every content initialization, then ItemDb is rebuilt</summary>
        public static void ApplyNowAndOnEveryInit()
        {
            if (hooked) { Apply(); return; }
            hooked = true;
            TemplateProto.Mod.WhenContentReady(Apply);
        }

        public static void Apply()
        {
            LastApplyError = null;
            try
            {
                var byType = ByType;
                var byExt = ByExtRef;
                foreach (var (asset, type, id) in assets)
                {
                    if (!byType.TryGetValue(type, out var list)) byType[type] = list = new List<ReferencableAsset>();
                    if (!list.Contains(asset)) list.Add(asset);
                    byExt[id] = asset;
                }
                var byGuid = ByGuid;
                var ldType = typeof(ContentLoadManager).GetNestedType("AssetLoadData", R.All);
                if (prefabs.Count > 0 && ldType == null) throw new MissingMemberException("ContentLoadManager.AssetLoadData");
                foreach (var (guid, prefab, name) in prefabs)
                {
                    if (!loadData.TryGetValue(guid, out var d))
                    {
                        d = Activator.CreateInstance(ldType, true);
                        R.Set(d, "AssetName", name);
                        R.Set(d, "RefCount", 1 << 24);
                        loadData[guid] = d;
                    }
                    R.Set(d, "LoadedObject", prefab);
                    byGuid[guid] = d;
                }
                var regen = R.Method(typeof(ItemDb), "RegenerateDb");
                if (regen == null) throw new MissingMethodException("ItemDb.RegenerateDb");
                regen.Invoke(null, null);
                Applies++;
            }
            catch (Exception e)
            {
                while (e is System.Reflection.TargetInvocationException && e.InnerException != null) e = e.InnerException;
                LastApplyError = e.GetType().Name + ": " + e.Message;
                TemplateProto.Mod.Log.Error("registering the prototype's definitions failed: " + LastApplyError + "\n" + e.StackTrace);
            }
        }
    }

    /// <summary>the copy procedure of GUNS.md and MAGAZINES.md: inactive holder, changes, switch on, the game's bookkeeping</summary>
    internal static class Copier
    {
        /// <summary>
        /// a live copy of the template for the mod's ItemDef, or null. edit runs on the inactive copy. The copy holds its
        /// own handle on the template's prefab (released when it is destroyed), as the game's spawn does
        /// </summary>
        public static GameObject Make(ItemDef template, ItemDef mod, Vector3 pos, Quaternion rot, J rep, Steps st, Action<GameObject, J> edit, bool disableRoot = true)
        {
            float t0 = Time.realtimeSinceStartup;
            ObjectHandle<GameObject> handle = st.Do("loading the template's prefab", () => template.Prefab.GetHandle(), null);
            if (handle == null || handle.Object == null)
            {
                rep["error"] = "the template's prefab did not load";
                handle?.Release();
                return null;
            }
            var holder = new GameObject("TemplateProto inactive holder");
            holder.SetActive(false);
            GameObject copy = null;
            try
            {
                copy = UnityEngine.Object.Instantiate(handle.Object, holder.transform, false);
                copy.name = handle.Object.name + " (TemplateProto " + Defs.IdOf(mod).Split('/').Last() + ")";
                rep["prefab"] = handle.Object.name;
                rep["inactiveInHierarchy"] = !copy.activeInHierarchy;

                // the copy's root names the mod's ItemDef, switched off so saves skip it
                var sor = copy.GetComponent<SerializableObjectRoot>();
                rep["hasSerializableObjectRoot"] = sor != null;
                if (sor != null)
                {
                    rep["rootItemBefore"] = sor.ItemDef.RefId;
                    R.Set(sor, "_itemDef", ExternalReference<ItemDef>.Create(Defs.IdOf(mod)));
                    if (disableRoot) sor.enabled = false;
                    rep["rootItemAfter"] = sor.ItemDef.RefId;
                    rep["rootEnabled"] = sor.enabled;
                }
                // other references to the template's own item on the copy's components (rounds name themselves)
                var named = rep.Arr("otherReferencesToTemplateItem");
                foreach (var mb in copy.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    if (mb == null || mb is SerializableObjectRoot) continue;
                    foreach (var f in Dumper.SerializedFieldsOf(mb.GetType()))
                        if (f.FieldType == typeof(ExternalReference<ItemDef>) && ((ExternalReference<ItemDef>)f.GetValue(mb)).RefId == Defs.IdOf(template))
                            named.Add(mb.GetType().Name + "." + f.Name + " @ " + Paths.Of(mb.transform, copy.transform));
                }
                if (edit != null) st.Do("changing the inactive copy", () => edit(copy, rep.Obj("edits")));

                // switch on: placed while inactive, then moved to the scene root, where Awake and OnEnable run
                copy.transform.SetPositionAndRotation(pos, rot);
                copy.transform.SetParent(null, true);
                rep["activeAfterSwitchOn"] = copy.activeInHierarchy;
            }
            catch (Exception e)
            {
                st.Fail("making the copy", e);
            }
            finally
            {
                UnityEngine.Object.Destroy(holder);
            }
            if (copy == null || !copy.activeInHierarchy)
            {
                handle.Release();
                if (copy != null) UnityEngine.Object.Destroy(copy);
                return null;
            }
            Bookkeep(copy, handle, mod, rep, st);
            rep["msToMake"] = (Time.realtimeSinceStartup - t0) * 1000f;
            return copy;
        }

        /// <summary>what Items.SetupSpawnedItem does: the prefab handle, the spawned list for the wrist menu's clears, occlusion</summary>
        public static void Bookkeep(GameObject go, IObjectHandle handle, ItemDef def, J rep, Steps st)
        {
            st.Do("SpawnedFromReference.Add", () => SpawnedFromReference.Add(go, handle));
            st.Do("Items._spawnedObjects", () =>
            {
                var list = R.Field(typeof(Footlong.Items), "_spawnedObjects")?.GetValue(Singleton<Footlong.Items>.I) as List<SpawnedItem>;
                if (list == null) throw new InvalidOperationException("Items._spawnedObjects not found or not a List<SpawnedItem>");
                list.Add(new SpawnedItem(def, go));
                rep["spawnedListCount"] = list.Count;
            });
            st.Do("PROccludable", () =>
            {
                bool exists = Footlong.PROcclusion.PROcclusion.Exists;
                rep["occlusionExists"] = exists;
                if (exists && go.GetComponent<Footlong.PROcclusion.PROccludable>() == null)
                {
                    var o = go.AddComponent<Footlong.PROcclusion.PROccludable>();
                    o.dynamic = true;
                    o.GetRenderersFromChildren(false);
                    o.CalculateInRooms();
                }
            });
        }

        public static bool InSpawnedList(GameObject go)
        {
            var list = R.Field(typeof(Footlong.Items), "_spawnedObjects")?.GetValue(Singleton<Footlong.Items>.I) as List<SpawnedItem>;
            return list != null && list.Any(s => s.Instance == go);
        }
    }

    /// <summary>finding a gun's parts on a copy (before or after it is switched on)</summary>
    internal static class Parts
    {
        /// <summary>every transform the gun's module data and its game components point at</summary>
        public static HashSet<Transform> Referenced(GameObject gun)
        {
            var set = new HashSet<Transform>();
            var seen = new HashSet<object>(RefEq<object>.I);
            foreach (var mb in gun.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (mb == null || !(mb.GetType().Namespace ?? "").StartsWith("Footlong")) continue;
                if (mb.transform != gun.transform) set.Add(mb.transform);
                foreach (var f in Dumper.SerializedFieldsOf(mb.GetType()))
                {
                    object v;
                    try { v = f.GetValue(mb); } catch (Exception) { continue; }
                    Collect(v, set, seen, 1);
                }
            }
            set.Remove(gun.transform);
            return set;
        }

        static void Collect(object o, HashSet<Transform> set, HashSet<object> seen, int depth)
        {
            if (o == null || depth > 8) return;
            if (o is UnityEngine.Object uo)
            {
                if (uo == null) return;
                if (uo is Transform tr) set.Add(tr);
                else if (uo is GameObject g) set.Add(g.transform);
                else if (uo is Component c) set.Add(c.transform);
                return;
            }
            var t = o.GetType();
            if (o is string || t.IsPrimitive || t.IsEnum) return;
            if (o is IList list)
            {
                foreach (var x in list) Collect(x, set, seen, depth + 1);
                return;
            }
            if (!t.IsValueType)
            {
                if (seen.Contains(o)) return;
                seen.Add(o);
            }
            if (!(t.IsSerializable || (t.Namespace ?? "").StartsWith("Footlong"))) return;
            foreach (var f in Dumper.SerializedFieldsOf(t))
            {
                object v;
                try { v = f.GetValue(o); } catch (Exception) { continue; }
                Collect(v, set, seen, depth + 1);
            }
        }

        /// <summary>the nearest transform at or above t (below the root) that is a referenced part, or null for the frame</summary>
        public static Transform Owner(Transform t, Transform root, HashSet<Transform> parts)
        {
            for (var x = t; x != null && x != root; x = x.parent)
                if (parts.Contains(x)) return x;
            return null;
        }

        /// <summary>the transforms of the set that have no ancestor in the set</summary>
        public static List<Transform> Topmost(IEnumerable<Transform> ts)
        {
            var set = new HashSet<Transform>(ts.Where(t => t != null));
            return set.Where(t =>
            {
                for (var x = t.parent; x != null; x = x.parent)
                    if (set.Contains(x)) return false;
                return true;
            }).ToList();
        }

        /// <summary>the 8 corners of a collider's own shape, in the root's space</summary>
        public static IEnumerable<Vector3> ColliderCorners(Collider c, Transform root)
        {
            Bounds b;
            switch (c)
            {
                case BoxCollider bc: b = new Bounds(bc.center, bc.size); break;
                case SphereCollider sc: b = new Bounds(sc.center, Vector3.one * sc.radius * 2f); break;
                case CapsuleCollider cc:
                    var size = Vector3.one * cc.radius * 2f;
                    size[cc.direction] = Mathf.Max(cc.height, cc.radius * 2f);
                    b = new Bounds(cc.center, size);
                    break;
                case MeshCollider mc when mc.sharedMesh != null: b = mc.sharedMesh.bounds; break;
                default: yield break;
            }
            for (int i = 0; i < 8; i++)
            {
                var corner = new Vector3((i & 1) == 0 ? b.min.x : b.max.x, (i & 2) == 0 ? b.min.y : b.max.y, (i & 4) == 0 ? b.min.z : b.max.z);
                yield return root.InverseTransformPoint(c.transform.TransformPoint(corner));
            }
        }

        /// <summary>a renderer's mesh corners in the root's space</summary>
        public static IEnumerable<Vector3> MeshCorners(MeshFilter mf, Transform root)
        {
            if (mf == null || mf.sharedMesh == null) yield break;
            var b = mf.sharedMesh.bounds;
            for (int i = 0; i < 8; i++)
            {
                var corner = new Vector3((i & 1) == 0 ? b.min.x : b.max.x, (i & 2) == 0 ? b.min.y : b.max.y, (i & 4) == 0 ? b.min.z : b.max.z);
                yield return root.InverseTransformPoint(mf.transform.TransformPoint(corner));
            }
        }

        public static Bounds Encapsulate(IEnumerable<Vector3> pts)
        {
            bool any = false;
            var b = new Bounds();
            foreach (var p in pts)
            {
                if (!any) { b = new Bounds(p, Vector3.zero); any = true; }
                else b.Encapsulate(p);
            }
            return b;
        }

        /// <summary>a box drawn where a renderer's mesh is, on a new child, the renderer switched off</summary>
        public static GameObject BoxOver(MeshRenderer r, Mesh cube, Material mat)
        {
            var mf = r.GetComponent<MeshFilter>();
            var b = mf != null && mf.sharedMesh != null ? mf.sharedMesh.bounds : new Bounds(Vector3.zero, Vector3.one * 0.01f);
            var go = new GameObject("TemplateProto look");
            go.layer = r.gameObject.layer;
            go.transform.SetParent(r.transform, false);
            go.transform.localPosition = b.center;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = new Vector3(Mathf.Max(b.size.x, 0.001f), Mathf.Max(b.size.y, 0.001f), Mathf.Max(b.size.z, 0.001f));
            go.AddComponent<MeshFilter>().sharedMesh = cube;
            var nr = go.AddComponent<MeshRenderer>();
            nr.sharedMaterial = mat;
            nr.shadowCastingMode = r.shadowCastingMode;
            r.enabled = false;
            return go;
        }
    }
}
