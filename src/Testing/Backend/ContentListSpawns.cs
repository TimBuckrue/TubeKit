// What the content listing (ContentList.cs) writes for a level's spawns (src\Levels\Features\Spawns): each item's size,
// so TubeKit for Unity draws a placed item as a box of its size and checks that it stands on the ground, and each Sosig
// profile's shown name, family, role, and flags, so its search list of enemies can sort and mark them.
//
// Item sizes ("bounds" on items: [center x, y, z, size x, y, z] in meters, in the item's own space, from where the game
// puts its root): every item's prefab is loaded through the content system a few at a time and released, after the
// template pass. The box holds the meshes the prefab draws (its Mesh Renderers and Skinned Mesh Renderers that are on),
// or its colliders when it draws none. Without the prefab pass (-tubekit-content-no-prefabs) no sizes are written.
//
// Game side (v200599): ItemDef.Prefab (through TemplateCopy), SosigProfile (DisplayName, Family, Role,
// ShowInSosigSpawnGun, IsCivilian, AIEntity, SosigBody).
using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Footlong;
using Footlong.Content;
using UnityEngine;

namespace TubeKit.Backend
{
    internal static class ContentListSpawns
    {
        const int Window = 8;
        const float OneLimit = 30f, AllLimit = 600f;

        sealed class Load
        {
            internal string Id;
            internal ItemDef Def;
            internal object Request;
            internal float Started;
        }

        /// <summary>every item's size, from its prefab, a few at a time. Never throws</summary>
        internal static IEnumerator ItemBounds(ContentListFile file)
        {
            var todo = new List<Load>();
            try { Items(todo); }
            catch (Exception e)
            {
                file.AddProblem("the items' sizes could not be listed: " + e.GetType().Name + ": " + e.Message);
                yield break;
            }
            float t0 = Time.realtimeSinceStartup;
            KitLog.Info($"content listing: reading {todo.Count} prefabs for the items' sizes");
            var flying = new List<Load>();
            int next = 0, sized = 0;
            while ((next < todo.Count || flying.Count > 0) && Time.realtimeSinceStartup - t0 < AllLimit)
            {
                while (flying.Count < Window && next < todo.Count)
                {
                    var l = todo[next++];
                    try
                    {
                        l.Request = TemplateCopy.LoadAsync(l.Def);
                        if (l.Request == null) continue;
                        l.Started = Time.realtimeSinceStartup;
                        flying.Add(l);
                    }
                    catch (Exception) { }
                }
                for (int i = flying.Count - 1; i >= 0; i--)
                {
                    var l = flying[i];
                    bool done;
                    try { done = TemplateCopy.Completed(l.Request); }
                    catch (Exception) { done = true; }
                    if (!done && Time.realtimeSinceStartup - l.Started < OneLimit) continue;
                    flying.RemoveAt(i);
                    if (done && Size(file, l)) sized++;
                }
                yield return null;
            }
            if (next < todo.Count || flying.Count > 0)
                file.AddProblem($"{todo.Count - sized} items have no size: the listing stopped reading prefabs after {AllLimit:0} s");
            KitLog.Info($"content listing: {sized} items' sizes read in {Time.realtimeSinceStartup - t0:0.0} s");
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void Items(List<Load> into)
        {
            if (!ContentTables.ByType.TryGetValue(typeof(ItemDef), out var items) || items == null) return;
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var a in items)
            {
                if (!(a is ItemDef d) || d == null) continue;
                string id;
                try { id = d.RefId.RefId; } catch (Exception) { continue; }
                if (string.IsNullOrEmpty(id) || !seen.Add(id)) continue;
                into.Add(new Load { Id = id, Def = d });
            }
        }

        /// <summary>one prefab's size into the listing, then the prefab released. True when a size was written</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        static bool Size(ContentListFile file, Load l)
        {
            ObjectHandle<GameObject> handle = null;
            try
            {
                handle = TemplateCopy.HandleOf(l.Request);
                var prefab = handle?.Object;
                if (prefab == null) return false;
                var b = LocalBounds(prefab);
                if (!b.HasValue) return false;
                var c = b.Value.center;
                var s = b.Value.size;
                return file.Field("items", l.Id, "bounds", new[] { R(c.x), R(c.y), R(c.z), R(s.x), R(s.y), R(s.z) });
            }
            catch (Exception) { return false; }
            finally { TemplateCopy.Release(handle); }
        }

        static double R(float v) => System.Math.Round(v, 3);

        /// <summary>the box around what the object draws (or, when it draws nothing, its colliders), in its own space</summary>
        internal static Bounds? LocalBounds(GameObject root)
        {
            var toRoot = root.transform.worldToLocalMatrix;
            bool any = false;
            var box = new Bounds();
            void Add(Matrix4x4 m, Bounds local)
            {
                for (int i = 0; i < 8; i++)
                {
                    var corner = local.center + Vector3.Scale(local.extents, new Vector3((i & 1) != 0 ? 1 : -1, (i & 2) != 0 ? 1 : -1, (i & 4) != 0 ? 1 : -1));
                    var p = m.MultiplyPoint3x4(corner);
                    if (!any) { box = new Bounds(p, Vector3.zero); any = true; }
                    else box.Encapsulate(p);
                }
            }
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null || !r.enabled || !On(r.transform, root.transform)) continue;
                Mesh mesh = null;
                if (r is SkinnedMeshRenderer sk) mesh = sk.sharedMesh;
                else if (r is MeshRenderer) mesh = r.GetComponent<MeshFilter>() != null ? r.GetComponent<MeshFilter>().sharedMesh : null;
                if (mesh == null) continue;
                Add(toRoot * r.transform.localToWorldMatrix, mesh.bounds);
            }
            if (any) return box;
            foreach (var col in root.GetComponentsInChildren<Collider>(true))
            {
                if (col == null || !col.enabled || col.isTrigger || !On(col.transform, root.transform)) continue;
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

        /// <summary>
        /// each Sosig profile of the listing (CampaignContentList lists them): "displayName", "family", "role",
        /// "spawnable" (the game's own Sosig spawner offers it), "civilian", "perceives" (it has the senses of an enemy),
        /// and "body" (its body item's content ID). Never throws
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Profiles(ContentListFile file)
        {
            if (!ContentTables.ByType.TryGetValue(typeof(SosigProfile), out var all) || all == null) return;
            foreach (var a in all)
            {
                if (!(a is SosigProfile p) || p == null) continue;
                try
                {
                    string id = p.RefId.RefId;
                    if (string.IsNullOrEmpty(id) || !file.Has("sosig-profiles", id)) continue;
                    if (!string.IsNullOrEmpty(p.DisplayName)) file.Field("sosig-profiles", id, "displayName", p.DisplayName);
                    file.Field("sosig-profiles", id, "family", p.Family.ToString());
                    file.Field("sosig-profiles", id, "role", p.Role.ToString());
                    file.Field("sosig-profiles", id, "spawnable", p.ShowInSosigSpawnGun);
                    file.Field("sosig-profiles", id, "civilian", p.IsCivilian);
                    file.Field("sosig-profiles", id, "perceives", p.AIEntity);
                    string body = p.SosigBody.RefId;
                    if (!string.IsNullOrEmpty(body)) file.Field("sosig-profiles", id, "body", body);
                }
                catch (Exception e) { file.AddProblem("a Sosig profile could not be read: " + e.GetType().Name + ": " + e.Message); }
            }
        }

        /// <summary>true when the object and every parent up to the root are switched on</summary>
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
