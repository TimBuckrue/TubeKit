// The copy procedure every magazine, gun, and glove pickup of a template kind is made by (the prototype's
// Copier): the template's prefab loaded through the content system with a handle held for as long
// as the copy lives, the copy made under an inactive holder so nothing in it wakes, the package's nodes built and the
// kind's changes made, the save component pointed at the mod's definition and switched off, then the copy switched on
// and given the game's own spawn bookkeeping (Items.SetupSpawnedItem: the prefab handle, the spawned list the wrist
// menu clears, occlusion).
//
// Game side (v200596): ItemDef.Prefab (GetHandle, GetHandleAsync), IContentLoadRequest<GameObject> (Completed,
// Handle, WaitForCompletionSynchronously), ObjectHandle<GameObject> (Object, Release), SerializableObjectRoot._itemDef,
// private static Items.SetupSpawnedItem(GameObject, ObjectHandle<GameObject>, ItemDef), Interactable.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using Footlong;
using Footlong.Content;
using Footlong.Serialization;
using UnityEngine;

namespace TubeKit.Backend
{
    internal static class TemplateCopy
    {
        static MethodInfo setup;

        /// <summary>null when the game has what the copy procedure needs, else what is missing (ItemsBoot)</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static string Probe()
        {
            setup = typeof(Footlong.Items).GetMethod("SetupSpawnedItem", BindingFlags.NonPublic | BindingFlags.Static, null,
                new[] { typeof(GameObject), typeof(ObjectHandle<GameObject>), typeof(ItemDef) }, null);
            if (setup == null) return "Items.SetupSpawnedItem";
            if (TemplateFields.Field(typeof(SerializableObjectRoot), "_itemDef") == null) return "SerializableObjectRoot._itemDef";
            return null;
        }

        // ------------------------------------------------------------------------------------------------ the prefab
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static object LoadAsync(ItemDef def) => def.Prefab.GetHandleAsync();

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static bool Completed(object req) => !(req is IContentLoadRequest<GameObject> r) || r.Completed;

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static ObjectHandle<GameObject> HandleOf(object req)
        {
            if (!(req is IContentLoadRequest<GameObject> r)) return null;
            if (!r.Completed) r.WaitForCompletionSynchronously();
            return r.Handle;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static ObjectHandle<GameObject> LoadNow(ItemDef def) => def.Prefab.GetHandle();

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Release(object handle)
        {
            if (handle is ObjectHandle<GameObject> h) Safe.Run(null, "releasing a template's prefab", h.Release);
        }

        /// <summary>the kind's check of the template's prefab (or a copy of it): null when it can be used, else why not</summary>
        internal static string CheckPrefab(TemplateItem t, ObjectHandle<GameObject> handle)
        {
            var prefab = handle?.Object;
            if (prefab == null) return "the template's prefab did not load";
            return CheckObject(t, prefab);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static string CheckObject(TemplateItem t, GameObject go)
        {
            if (go.GetComponent<SerializableObjectRoot>() == null) return "the template's prefab has no save component, which this TubeKit version needs";
            switch (t.Kind)
            {
                case ItemKind.Magazine: return MagazineTemplates.Check(t, go);
                case ItemKind.FirearmFromTemplate: return FirearmTemplates.Check(t, go);
                case ItemKind.Gloves: return GloveTemplates.Check(t, go);
                case ItemKind.Melee: return MeleeTemplates.Check(t, go);
                case ItemKind.MuzzleDevice: return MuzzleDeviceTemplates.Check(t, go);
                default: return "a " + t.Kind + " is not made by the copy procedure";
            }
        }

        // ------------------------------------------------------------------------------------------------ spawning
        /// <summary>
        /// a live copy at the place, or null with the reason. now: the prefab is loaded at once (Items.SpawnItem, a save's
        /// restore). Otherwise it loads over frames. done is called once
        /// </summary>
        internal static IEnumerator Spawn(TemplateItem t, Vector3 pos, Quaternion rot, bool now, Action<GameObject, string> done)
        {
            string why = TemplateDefs.Problem(t);
            if (why != null) { done(null, why); yield break; }
            ObjectHandle<GameObject> handle = null;
            if (now) handle = Safe.Run(t.Mod.Log, "loading the template of " + t.Pi.Id, () => LoadNow(t.TemplateDef), null);
            else
            {
                object req = Safe.Run(t.Mod.Log, "loading the template of " + t.Pi.Id, () => LoadAsync(t.TemplateDef), null);
                float t0 = Time.realtimeSinceStartup;
                while (req != null && !Completed(req) && Time.realtimeSinceStartup - t0 < 60f) yield return null;
                handle = req != null ? Safe.Run(t.Mod.Log, "loading the template of " + t.Pi.Id, () => HandleOf(req), null) : null;
            }
            if (handle == null || handle.Object == null)
            {
                Release(handle);
                done(null, "the template's prefab " + t.Asked + " did not load");
                yield break;
            }
            var go = Make(t, handle, pos, rot, false, out why);
            done(go, why);
        }

        /// <summary>Items.SpawnItem's answer: the copy at once</summary>
        internal static GameObject SpawnNow(TemplateItem t, Vector3 pos, Quaternion rot, out string why)
        {
            GameObject made = null;
            string w = null;
            VendoSpawning.RunToEnd(Spawn(t, pos, rot, true, (go, reason) => { made = go; w = reason; }), () => false);
            why = w ?? (made == null ? "the copy was not made" : null);
            return made;
        }

        /// <summary>an inert copy for a picture: the template's look with the package's nodes, no behaviour</summary>
        internal static GameObject Inert(TemplateItem t)
        {
            if (TemplateDefs.Problem(t) != null) return null;
            if (t.Kind == ItemKind.Round) return RoundTemplates.Inert(t);
            if (t.Kind == ItemKind.Gloves) return GloveTemplates.Inert(t);
            var handle = Safe.Run(t.Mod.Log, "loading the template of " + t.Pi.Id, () => LoadNow(t.TemplateDef), null);
            if (handle == null || handle.Object == null) { Release(handle); return null; }
            var go = Make(t, handle, new Vector3(0f, -6000f, 0f), Quaternion.identity, true, out var why);
            if (go == null && why != null) t.Mod.Log.WarningOnce("tk-tplicon:" + t.Pi.Id, $"{t.What}: its picture could not be drawn: {why}.");
            return go;
        }

        /// <summary>
        /// the picture's inert copy as a routine: the template's prefab loads over frames, so no frame waits for the disk,
        /// then the copy is made as Inert makes it. A round or glove copies its prefab of the session at once
        /// </summary>
        internal static IEnumerator InertRoutine(TemplateItem t, IconModelRequest r)
        {
            if (t == null) { r.Fail("it was not read as a template item"); yield break; }
            string why = TemplateDefs.Problem(t);
            if (why != null) { r.Fail(why); yield break; }
            if (t.Kind == ItemKind.Round || t.Kind == ItemKind.Gloves) { r.Done(Inert(t)); yield break; }
            object req = Safe.Run(t.Mod.Log, "loading the template of " + t.Pi.Id, () => LoadAsync(t.TemplateDef), null);
            float t0 = Time.realtimeSinceStartup;
            int frames = 0;
            while (req != null && !Completed(req) && Time.realtimeSinceStartup - t0 < 60f) { frames++; yield return null; }
            float waited = Time.realtimeSinceStartup - t0;
            var handle = req != null ? Safe.Run(t.Mod.Log, "loading the template of " + t.Pi.Id, () => HandleOf(req), null) : null;
            if (handle == null || handle.Object == null)
            {
                Release(handle);
                r.Fail("the template's prefab " + t.Asked + " did not load");
                yield break;
            }
            long c0 = System.Diagnostics.Stopwatch.GetTimestamp();
            var go = Make(t, handle, new Vector3(0f, -6000f, 0f), Quaternion.identity, true, out why);
            double ms = (System.Diagnostics.Stopwatch.GetTimestamp() - c0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
            KitLog.Detail($"vendo picture timing: {t.Pi.Id}: the template's prefab loaded over {frames} frame(s) ({waited * 1000f:F0} ms), the copy made in {ms:F1} ms");
            if (go == null)
            {
                if (why != null) t.Mod.Log.WarningOnce("tk-tplicon:" + t.Pi.Id, $"{t.What}: its picture could not be drawn: {why}.");
                r.Fail(why ?? "the copy was not made");
                yield break;
            }
            r.Done(go);
        }

        /// <summary>what the kinds' changes see while they change the inactive copy</summary>
        internal sealed class Copy
        {
            internal TemplateItem Item;
            internal GameObject Root;
            internal ItemSpec Spec;
            /// <summary>the package's nodes by name, built under the root at their authored poses</summary>
            internal readonly Dictionary<string, Transform> Nodes = new Dictionary<string, Transform>(StringComparer.Ordinal);
            /// <summary>the template's own renderers, before the nodes were added</summary>
            internal readonly List<Renderer> TemplateRenderers = new List<Renderer>();
            /// <summary>the colliders built from the nodes (empty when the template's are kept)</summary>
            internal readonly List<Collider> NodeColliders = new List<Collider>();
            internal bool UseNodeColliders;
            internal bool Inert;

            internal void Warn(string key, string text) => Item.Mod.Log.WarningOnce("tk-tpl:" + Item.Pi.Id + ":" + key, $"{Item.What}: {text}.");
        }

        /// <summary>the copy procedure. Null with the reason on a failure. The handle goes to the copy, or is released</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        static GameObject Make(TemplateItem t, ObjectHandle<GameObject> handle, Vector3 pos, Quaternion rot, bool inert, out string why)
        {
            why = null;
            var holder = new GameObject("TubeKit template holder");
            holder.SetActive(false);
            GameObject copy = null;
            bool handed = false;
            try
            {
                copy = UnityEngine.Object.Instantiate(handle.Object, holder.transform, false);
                copy.name = handle.Object.name + " (" + t.Pi.Id + ")";
                why = CheckObject(t, copy);
                if (why != null) return Drop(ref copy);
                var spec = t.Pi.Spec();
                if (spec == null) { why = t.Pi.Why ?? "its model could not be made"; return Drop(ref copy); }
                var c = new Copy { Item = t, Root = copy, Spec = spec, Inert = inert };
                foreach (var r in copy.GetComponentsInChildren<Renderer>(true)) if (r != null) c.TemplateRenderers.Add(r);

                // the save component names the mod's definition and is off: the game finds the definition, saves skip it
                var sor = copy.GetComponent<SerializableObjectRoot>();
                ContentTables.SetField(sor, "_itemDef", ExternalReference<ItemDef>.Create(t.ContentId));
                sor.enabled = false;
                Repoint(copy, t);

                // a glove's pickup takes its nodes' colliders when a node has one
                string colliders = t.Kind == ItemKind.Magazine ? t.Data.Magazine.Colliders : t.Kind == ItemKind.FirearmFromTemplate ? t.Data.Firearm.Colliders
                                 : t.Kind == ItemKind.Melee ? t.Data.Melee.Colliders : t.Kind == ItemKind.MuzzleDevice ? t.Data.MuzzleDevice.Colliders : null;
                bool anyCollider = System.Linq.Enumerable.Any(spec.Nodes, n => n.Colliders != null && n.Colliders.Count > 0);
                c.UseNodeColliders = !inert && (colliders == "nodes" || (colliders == null && anyCollider));
                BuildNodes(c);
                nodesOf.Remove(copy);
                nodesOf.Add(copy, c.Nodes);
                if (t.Kind == ItemKind.Magazine) MagazineTemplates.Edit(c);
                else if (t.Kind == ItemKind.Gloves) GloveTemplates.Edit(c);
                else if (t.Kind == ItemKind.Melee) MeleeTemplates.Edit(c);
                else if (t.Kind == ItemKind.MuzzleDevice) MuzzleDeviceTemplates.Edit(c);
                else FirearmTemplates.Edit(c);
                if (c.UseNodeColliders) SwapColliders(c);
                ScaleMass(c);
                // the package's own impact sound alone, the template's muted (ItemImpacts). Without one, the template's plays
                if (!inert && ItemImpacts.HasOwn(spec)) copy.AddComponent<TemplateImpactSound>().Spec = spec;
                // every grab point's blend settings of its own, and the package's hand shapes (Hands\HandShapes.cs)
                if (!inert) HandShapes.Template(t.Mod, t.What, copy, t.Data.HandShapes);

                if (inert)
                {
                    ItemBuilder.Strip(copy, keepColliders: false);
                    copy.transform.SetParent(null, false);
                    copy.transform.SetPositionAndRotation(pos, rot);
                    // the copy draws with the prefab's meshes and materials: the handle is held until the copy is
                    // destroyed, or a prefab nothing else holds is unloaded before the picture is taken (a gray card)
                    copy.AddComponent<PrefabHold>().Handle = handle;
                    handed = true;
                    return copy;
                }
                // switched on: placed while off, then moved to the scene's root, where Awake and OnEnable run
                copy.transform.SetPositionAndRotation(pos, rot);
                copy.transform.SetParent(null, true);
                if (!copy.activeInHierarchy) { why = "the copy did not switch on"; return Drop(ref copy); }
                setup.Invoke(null, new object[] { copy, handle, t.Def });
                handed = true;
                return copy;
            }
            catch (Exception e)
            {
                while (e is TargetInvocationException && e.InnerException != null) e = e.InnerException;
                why = "making the copy failed (" + e.GetType().Name + ": " + e.Message + ")";
                t.Mod.Log.Debug(e.ToString());
                if (copy != null && !handed) UnityEngine.Object.Destroy(copy);
                copy = null;
                return null;
            }
            finally
            {
                UnityEngine.Object.Destroy(holder);
                if (!handed) Release(handle);
            }
        }

        /// <summary>on an inert copy: the template prefab's handle, released when the copy is destroyed</summary>
        internal sealed class PrefabHold : MonoBehaviour
        {
            internal object Handle;

            void OnDestroy()
            {
                var h = Handle;
                Handle = null;
                Release(h);
            }
        }

        static GameObject Drop(ref GameObject copy)
        {
            if (copy != null) UnityEngine.Object.Destroy(copy);
            copy = null;
            return null;
        }

        /// <summary>other references on the copy's components to the template's own item, pointed at the mod's</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Repoint(GameObject copy, TemplateItem t)
        {
            string from = t.TemplateDef.RefId.RefId;
            foreach (var mb in copy.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (mb == null || mb is SerializableObjectRoot) continue;
                foreach (var f in TemplateFields.Serialized(mb.GetType()))
                    if (f.FieldType == typeof(ExternalReference<ItemDef>) && ((ExternalReference<ItemDef>)f.GetValue(mb)).RefId == from)
                        f.SetValue(mb, ExternalReference<ItemDef>.Create(t.ContentId));
            }
        }

        // ------------------------------------------------------------------------------------------------ the nodes
        /// <summary>the package's nodes under the root at their authored poses, with renderers, lights, and (when asked) colliders</summary>
        static void BuildNodes(Copy c)
        {
            var root = c.Root.transform;
            var made = new Dictionary<ItemNode, GameObject>();
            foreach (var n in c.Spec.Nodes)
            {
                var go = new GameObject(n.Name) { layer = c.Root.layer };
                made[n] = go;
                c.Nodes[n.Name] = go.transform;
            }
            foreach (var kv in made)
                kv.Value.transform.SetParent(kv.Key.Parent != null && c.Nodes.TryGetValue(kv.Key.Parent, out var p) ? p : root, false);
            int layer = SolidLayer(c);
            foreach (var kv in made)
            {
                var n = kv.Key;
                var tr = kv.Value.transform;
                tr.localPosition = n.Position;
                tr.localRotation = ItemBuilder.Norm(n.Rotation);
                tr.localScale = n.Scale;
                if (n.Mesh != null) ItemBuilder.AddRenderer(kv.Value, n.Mesh, n.Materials, n.CastShadows, c.Item.Pi.Id + "/" + n.Name, c.Item.Mod.Log);
                // a game part draws only: an item made from a template takes its colliders from its nodes or its template
                else if (n.GamePart != null) GameParts.Put(kv.Value, n.GamePart, false, c.Item.Mod.Log);
                if (n.Light != null && !c.Inert) ItemBuilder.AddLight(kv.Value, n.Light);
                if (!c.UseNodeColliders) continue;
                int k = 0;
                foreach (var ic in n.Colliders ?? new List<ItemCollider>())
                {
                    var col = ItemBuilder.AddCollider(tr, ic, k++, c.Item.Pi.Id + "/" + n.Name, c.Item.Mod.Log);
                    if (col == null) continue;
                    col.gameObject.layer = layer;
                    c.NodeColliders.Add(col);
                }
            }
        }

        /// <summary>the template's solid colliders: on, not triggers, and on the item's own body (not a part with its own)</summary>
        internal static List<Collider> SolidColliders(Copy c)
        {
            var list = new List<Collider>();
            var rootBody = c.Root.GetComponent<Rigidbody>();
            foreach (var col in c.Root.GetComponentsInChildren<Collider>(true))
            {
                if (col == null || !col.enabled || col.isTrigger || c.NodeColliders.Contains(col)) continue;
                var body = col.GetComponentInParent<Rigidbody>(true);
                if (body != null && body != rootBody) continue;
                list.Add(col);
            }
            return list;
        }

        static int SolidLayer(Copy c)
        {
            var counts = new Dictionary<int, int>();
            foreach (var col in SolidColliders(c))
                counts[col.gameObject.layer] = counts.TryGetValue(col.gameObject.layer, out var n) ? n + 1 : 1;
            int best = 0, most = -1;
            foreach (var kv in counts) if (kv.Value > most) { best = kv.Key; most = kv.Value; }
            return best;
        }

        /// <summary>the template's solid colliders switched off (not destroyed), the nodes' given the template's surface where they have none</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        static void SwapColliders(Copy c)
        {
            var solid = SolidColliders(c);
            if (c.NodeColliders.Count == 0) { c.Warn("nocol", "colliders from the nodes were asked for, and no node has one, so the template's are kept"); return; }
            SurfaceMaterial surface = null;
            foreach (var col in solid) { surface = col.GetComponent<SurfaceMaterial>(); if (surface != null) break; }
            foreach (var col in solid) col.enabled = false;
            if (surface == null) return;
            var def = TemplateFields.Get(surface, "_def");
            foreach (var col in c.NodeColliders)
                if (col.GetComponent<SurfaceMaterial>() == null)
                    ContentTables.SetField(col.gameObject.AddComponent<SurfaceMaterial>(), "_def", def);
        }

        /// <summary>the package's mass: the body's mass scaled by the same factor as the item's, the item mass a gun feels set</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        static void ScaleMass(Copy c)
        {
            var d = c.Item.Data;
            if (!d.HasMass) return;
            float tpl = c.Item.TemplateDef.MassGrams;
            float grams = d.Mass * 1000f;
            float factor = tpl > 0f ? grams / tpl : 1f;
            var vrb = c.Root.GetComponent<VirtualRigidbody>();
            if (vrb != null)
            {
                float m = TemplateFields.Get(vrb, "_mass", -1f);
                if (m > 0f) ContentTables.SetField(vrb, "_mass", m * factor);
                if (TemplateFields.Get(vrb, "overrideItemMass", false)) ContentTables.SetField(vrb, "itemMassOverride", grams);
            }
            var rb = c.Root.GetComponent<Rigidbody>();
            if (rb != null) rb.mass *= factor;
        }

        /// <summary>renderers hidden: every template renderer that the test picks</summary>
        internal static void Hide(Copy c, Func<Renderer, bool> pick)
        {
            foreach (var r in c.TemplateRenderers)
                if (r != null && pick(r)) r.enabled = false;
        }

        /// <summary>true when t is the transform or below one of the list</summary>
        internal static bool Under(Transform t, IEnumerable<Transform> list)
        {
            foreach (var x in list) if (x != null && (t == x || t.IsChildOf(x))) return true;
            return false;
        }

        // ------------------------------------------------------------------------------------------------ the built item
        /// <summary>a live template item as a BuiltItem: its nodes by name, the game's own interactable for held and button</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static BuiltItem Wrap(TemplateItem t, GameObject go)
        {
            var st = new ItemState { Mod = t.Mod, Interactable = go.GetComponent<Interactable>() };
            if (nodesOf.TryGetValue(go, out var nodes))
                foreach (var kv in nodes) if (kv.Value != null) st.Nodes[kv.Key] = kv.Value;
            var b = new BuiltItem(go, ItemMode.Live, t.Pi.Spec()) { State = st };
            st.Built = b;
            st.Spec = b.Spec;
            return b;
        }

        static readonly ConditionalWeakTable<GameObject, Dictionary<string, Transform>> nodesOf = new ConditionalWeakTable<GameObject, Dictionary<string, Transform>>();
    }
}
