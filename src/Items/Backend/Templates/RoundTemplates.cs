// Kind round (the prototype's round and caliber suites, ROUNDS.md): the load
// definition's changes, a copy of the projectile when the package changes it (edited in the frame it is made, before
// the game bakes it), and a prefab of the session: a copy of the template round under an inactive holder that never
// wakes, served by the game's own loader from a content entry, so the game spawns, ejects, and draws the round in
// magazines and chambers with no patch. Its drawn parts are replaced by the package's nodes once the game's shader is
// loaded (at registration, at each scene load, or at the first build), with meshes and materials kept for the session.
//
// Game side (v200596): ItemRoundDef (_displayName, _parentType, _projectileDef, _numProjectiles, _baseProjectileSpread,
// _inaccuracyMOA, _baseProjectileVelocity, _basePressurePSI, _recoilMultiplier), ProjectileDefinition (RefId, Shape,
// DamageSettings, ProjectileOverrides), Round (itemDef, unfiredState, firedState), Round.VisualState (gameObjects,
// _filters, _renderers), ContentLoadManager.AssetLoadData (AssetName, RefCount, LoadedObject), AssetsByGuid,
// InternalReference (_assetGuid, _subAssetName, _subAssetType), RoundModelCache (static Cache).
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Serialization;
using Footlong;
using Footlong.Ballistics.Content;
using Footlong.Content;
using Footlong.Serialization;
using UnityEngine;
using UnityEngine.Rendering;

namespace TubeKit.Backend
{
    internal static class RoundTemplates
    {
        static GameObject holder;
        static Type loadDataType;

        /// <summary>null when the game has what a round's prefab entry needs, else what is missing (ItemsBoot)</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static string Probe()
        {
            loadDataType = typeof(ContentLoadManager).GetNestedType("AssetLoadData", BindingFlags.NonPublic | BindingFlags.Public);
            if (loadDataType == null) return "ContentLoadManager.AssetLoadData";
            foreach (var f in new[] { "AssetName", "RefCount", "LoadedObject" })
                if (TemplateFields.Field(loadDataType, f) == null) return "ContentLoadManager.AssetLoadData." + f;
            foreach (var f in new[] { "_assetGuid", "_subAssetName", "_subAssetType" })
                if (TemplateFields.Field(typeof(InternalReference<GameObject>), f) == null) return "InternalReference." + f;
            foreach (var f in new[] { "_parentType", "_projectileDef", "_numProjectiles", "_baseProjectileSpread", "_inaccuracyMOA", "_baseProjectileVelocity", "_basePressurePSI", "_recoilMultiplier", "_displayName" })
                if (TemplateFields.Field(typeof(ItemRoundDef), f) == null) return "ItemRoundDef." + f;
            if (TemplateFields.Field(typeof(RoundModelCache), "Cache") == null) return "RoundModelCache.Cache";
            return null;
        }

        // ------------------------------------------------------------------------------------------------ the definition
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Define(TemplateItem t, ItemDef def)
        {
            var r = t.Data.Round;
            var rd = def.GetProperty<ItemRoundDef>();
            string tplCal = TemplateFields.RefIdOf(TemplateFields.Get(rd, "_parentType"));
            if (string.IsNullOrEmpty(tplCal)) throw new TemplateDefs.TemplateException("the template " + t.Asked + " has no caliber");
            t.CaliberId = TemplateOwn.ResolveOne(t, r.Caliber, tplCal, true);
            if (t.CaliberId != tplCal) ContentTables.SetField(rd, "_parentType", ExternalReference<RoundTypeDef>.Create(t.CaliberId));
            ContentTables.SetField(rd, "_displayName", t.Data.Name ?? t.Pi.Id);
            if (r.Projectiles.HasValue) ContentTables.SetField(rd, "_numProjectiles", r.Projectiles.Value);
            float vel = TemplateFields.Get(rd, "_baseProjectileVelocity", 0f);
            if (r.Velocity.HasValue) vel = r.Velocity.Value;
            else if (r.VelocityScale.HasValue) vel *= r.VelocityScale.Value;
            ContentTables.SetField(rd, "_baseProjectileVelocity", vel);
            if (r.PressureScale.HasValue) ContentTables.SetField(rd, "_basePressurePSI", TemplateFields.Get(rd, "_basePressurePSI", 0f) * r.PressureScale.Value);
            if (r.RecoilScale.HasValue) ContentTables.SetField(rd, "_recoilMultiplier", TemplateFields.Get(rd, "_recoilMultiplier", 1f) * r.RecoilScale.Value);
            if (r.Spread.HasValue) ContentTables.SetField(rd, "_baseProjectileSpread", r.Spread.Value);
            if (r.Inaccuracy.HasValue) ContentTables.SetField(rd, "_inaccuracyMOA", r.Inaccuracy.Value);
            if (r.Projectile != null) Projectile(t, rd);

            // the prefab of the session and its content entry
            t.Guid = "tubekit-round:" + t.ContentId;
            MakePrefab(t);
            ContentTables.SetField(def, "_prefab", PrefabRef(t.Guid));
            Skin(t);
        }

        /// <summary>a copy of the template's projectile, changed in the same frame it is made (it bakes on the next ones)</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        static void Projectile(TemplateItem t, ItemRoundDef rd)
        {
            var pr = t.Data.Round.Projectile;
            string tid = TemplateFields.RefIdOf(TemplateFields.Get(rd, "_projectileDef"));
            var tproj = SceneAssets.Lookup<ProjectileDefinition>(tid);
            if (tproj == null) throw new TemplateDefs.TemplateException("the template's projectile " + (tid ?? "(none)") + " is not in the game's content");
            var p = UnityEngine.Object.Instantiate(tproj);
            t.ProjectileId = t.Mod.ContentId("Projectile", t.Pi.Id);
            p.name = "TubeKit projectile " + t.Pi.Id;
            p.hideFlags = HideFlags.DontUnloadUnusedAsset;
            p.RefId = ExternalReference.Create(t.ProjectileId);
            var shape = p.Shape;
            float oldMm = shape.ReferenceDiameter;
            float lenM = shape.TotalLength * oldMm * 0.001f, noseM = shape.NoseLength * oldMm * 0.001f;
            float newMm = pr.Diameter.HasValue ? pr.Diameter.Value * 1000f : oldMm;
            if (pr.Length.HasValue) lenM = pr.Length.Value;
            if (newMm > 0f && (pr.Diameter.HasValue || pr.Length.HasValue))
            {
                // the shape's lengths are in calibers: the physical lengths kept for the new diameter
                shape.ReferenceDiameter = newMm;
                shape.TotalLength = lenM / (newMm * 0.001f);
                shape.NoseLength = Mathf.Min(noseM / (newMm * 0.001f), shape.TotalLength);
            }
            if (pr.Mass.HasValue) shape.MassKg = pr.Mass.Value;
            p.Shape = shape;
            if (pr.DamageScale.HasValue) { var ds = p.DamageSettings; ds.DamageMultiplier *= pr.DamageScale.Value; p.DamageSettings = ds; }
            if (pr.DragScale.HasValue) { var po = p.ProjectileOverrides; po.AirDragMultiplier *= pr.DragScale.Value; p.ProjectileOverrides = po; }
            t.Projectile = p;
            ContentTables.SetField(rd, "_projectileDef", ExternalReference<ProjectileDefinition>.Create(t.ProjectileId));
        }

        /// <summary>an internal reference to a prefab entry (its constructor refuses at run time). A glove's worn prefab uses it too</summary>
        internal static InternalReference<GameObject> PrefabRef(string guid)
        {
            var r = (InternalReference<GameObject>)FormatterServices.GetUninitializedObject(typeof(InternalReference<GameObject>));
            ContentTables.SetField(r, "_assetGuid", guid);
            ContentTables.SetField(r, "_subAssetName", "");
            ContentTables.SetField(r, "_subAssetType", "");
            return r;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void MakePrefab(TemplateItem t)
        {
            var handle = TemplateCopy.LoadNow(t.TemplateDef);
            if (handle == null || handle.Object == null)
            {
                TemplateCopy.Release(handle);
                throw new TemplateDefs.TemplateException("the template's prefab did not load");
            }
            if (handle.Object.GetComponent<Round>() == null)
            {
                TemplateCopy.Release(handle);
                throw new TemplateDefs.TemplateException("the template " + t.Asked + " has no round on its prefab");
            }
            t.PrefabHandle = handle;   // kept for the session: the copy shares the template's meshes until it is drawn as the mod's
            var copy = SessionCopy(t, handle.Object);
            var round = copy.GetComponent<Round>();
            round.itemDef = ExternalReference<ItemDef>.Create(t.ContentId);
            var sor = copy.GetComponent<SerializableObjectRoot>();
            if (sor != null) ContentTables.SetField(sor, "_itemDef", ExternalReference<ItemDef>.Create(t.ContentId));
            TemplateCopy.Repoint(copy, t);
            // the prefab's grab points shaped once: each spawn is a copy of the prefab, with blend settings of its own
            HandShapes.Template(t.Mod, t.What, copy, t.Data.HandShapes);
        }

        /// <summary>
        /// the prefab of the session: a copy of a loaded prefab under an inactive holder that never wakes, kept as the
        /// item's SessionPrefab with the load data of its content entry (t.Guid). A round's prefab and a glove's worn prefab
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static GameObject SessionCopy(TemplateItem t, GameObject source)
        {
            if (holder == null)
            {
                holder = new GameObject("TubeKit session prefabs");
                holder.SetActive(false);
                UnityEngine.Object.DontDestroyOnLoad(holder);
            }
            var copy = UnityEngine.Object.Instantiate(source, holder.transform, false);
            copy.name = source.name + " (" + t.Pi.Id + ")";
            t.SessionPrefab = copy;
            var d = Activator.CreateInstance(loadDataType, true);
            ContentTables.SetField(d, "AssetName", copy.name);
            ContentTables.SetField(d, "RefCount", 1 << 24);
            ContentTables.SetField(d, "LoadedObject", copy);
            t.LoadData = d;
            return copy;
        }

        /// <summary>the prefab entry, again at every content initialization (the table is cleared then). A round's or a glove's</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void PutEntry(TemplateItem t)
        {
            if (t.LoadData == null || t.SessionPrefab == null) return;
            ContentTables.SetField(t.LoadData, "LoadedObject", t.SessionPrefab);
            if (TemplateFields.Get(t.LoadData, "RefCount", 0) < 1 << 20) ContentTables.SetField(t.LoadData, "RefCount", 1 << 24);
            ContentTables.ByGuid[t.Guid] = t.LoadData;
        }

        /// <summary>the round model cache's entry for a mod round dropped: the next draw reads the prefab again</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void ForgetCached(TemplateItem t)
        {
            if (t.Def == null || !t.Def.TryGetProperty<ItemRoundDef>(out var rd)) return;
            var cache = TemplateFields.Field(typeof(RoundModelCache), "Cache")?.GetValue(null) as IDictionary;
            if (cache == null || !cache.Contains(rd)) return;
            if (cache[rd] is RoundModelCache.CachedRoundModels m && m.PrefabHandle != null) Safe.Run(null, "releasing a round's cached prefab", m.PrefabHandle.Release);
            cache.Remove(rd);
        }

        // ------------------------------------------------------------------------------------------------ the look
        internal static void SkinAll()
        {
            foreach (var t in TemplateDefs.All())
                if (t.Kind == ItemKind.Round && !t.Skinned && t.SessionPrefab != null && t.Why == null) Skin(t);
        }

        /// <summary>
        /// the prefab's drawn parts replaced by the package's nodes, once: each live node a state object at the round's
        /// origin with its mesh and one material (the round display reads only those), the template's state objects kept
        /// under the first new one for their colliders, with nothing drawn. False while the files or the shader are not ready
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static bool Skin(TemplateItem t)
        {
            if (t.Skinned) return true;
            if (t.SessionPrefab == null) return false;
            var r = t.Data.Round;
            var spent = r.SpentNodes;
            var live = r.LiveNodes;
            if (live == null)
            {
                live = new List<string>();
                foreach (var n in t.Data.Nodes)
                    if ((n.Mesh.HasValue || n.Primitive != null) && (spent == null || !spent.Contains(n.Name))) live.Add(n.Name);
            }
            var liveParts = Packages.SessionParts(t.Pi, live, out var why, out bool fatal);
            List<Packages.SessionPart> spentParts = null;
            if (liveParts != null && spent != null) spentParts = Packages.SessionParts(t.Pi, spent, out why, out fatal);
            if (liveParts == null || (spent != null && spentParts == null))
            {
                t.SkinWhy = why;
                if (fatal) { TemplateDefs.Fail(t, why); TemplateDefs.RequestApply(); }
                return false;
            }
            var round = t.SessionPrefab.GetComponent<Round>();
            Replace(t.SessionPrefab, round.unfiredState, liveParts);
            if (spentParts != null) Replace(t.SessionPrefab, round.firedState, spentParts);
            t.Skinned = true;
            t.SkinWhy = null;
            ForgetCached(t);
            KitLog.Detail($"items: {t.What} is drawn with its own model ({liveParts.Count} live part(s))");
            return true;
        }

        static void Replace(GameObject prefab, Round.VisualState vs, List<Packages.SessionPart> parts)
        {
            if (parts.Count == 0) return;
            var olds = vs.gameObjects ?? new GameObject[0];
            bool active = olds.Length == 0 || olds[0] == null || olds[0].activeSelf;
            var made = new GameObject[parts.Count];
            for (int i = 0; i < parts.Count; i++)
            {
                var p = parts[i];
                var go = new GameObject(p.Name) { layer = olds.Length > 0 && olds[0] != null ? olds[0].layer : prefab.layer };
                go.transform.SetParent(prefab.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = p.Mesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = p.Material;
                mr.shadowCastingMode = p.Shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
                go.SetActive(active);
                made[i] = go;
            }
            foreach (var old in olds)
            {
                if (old == null) continue;
                var omr = old.GetComponent<MeshRenderer>();
                if (omr != null) UnityEngine.Object.DestroyImmediate(omr);
                var omf = old.GetComponent<MeshFilter>();
                if (omf != null) UnityEngine.Object.DestroyImmediate(omf);
                old.transform.SetParent(made[0].transform, true);
                old.SetActive(true);
            }
            vs.gameObjects = made;
            foreach (var f in new[] { "_filters", "_renderers" })
                if (TemplateFields.Field(vs.GetType(), f) != null) ContentTables.SetField(vs, f, null);
        }

        /// <summary>an inert copy of the round for a picture: the live parts shown</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static GameObject Inert(TemplateItem t)
        {
            Skin(t);
            if (t.SessionPrefab == null) return null;
            var round = t.SessionPrefab.GetComponent<Round>();
            var shown = new List<string>();
            foreach (var go in round.firedState?.gameObjects ?? new GameObject[0]) if (go != null) shown.Add(Path(go.transform, t.SessionPrefab.transform));
            var copy = ItemBuilder.MakeInert(t.SessionPrefab);
            foreach (var p in shown)
            {
                var x = copy.transform.Find(p);
                if (x != null) x.gameObject.SetActive(false);
            }
            foreach (var go in round.unfiredState?.gameObjects ?? new GameObject[0])
                if (go != null) { var x = copy.transform.Find(Path(go.transform, t.SessionPrefab.transform)); if (x != null) x.gameObject.SetActive(true); }
            copy.transform.position = new Vector3(0f, -6000f, 0f);
            return copy;
        }

        static string Path(Transform t, Transform root)
        {
            var s = t.name;
            for (var x = t.parent; x != null && x != root; x = x.parent) s = x.name + "/" + s;
            return s;
        }
    }
}
