// Suite "round": a new load of the 9x19 caliber by the procedure of ROUNDS.md. The prefab is a copy of the template's
// kept for the session under an inactive holder, served by the game's own loader from a content entry (approach A);
// the ItemDef is made fresh; a changed projectile is a copy of the template's, edited in the frame it was made. Two
// variants: the template's values, and a projectile 30 % heavier at 15 % less base velocity. Developer build only.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Footlong;
using Footlong.Ballistics;
using Footlong.Ballistics.Content;
using Footlong.Content;
using Footlong.Serialization;
using TubeKit;
using UnityEngine;

namespace TubeKitTemplateProto
{
    internal static class RoundSuite
    {
        const string RoundId = "Round_9x19mm_FMJ_115gr", Gun = "G17Gen3", Mag = "GPistol_9mm_17rd_Magazine", Wrong = "Round_556x45mm_FMJ_M855";
        static GameObject holder;
        static readonly List<IObjectHandle> keep = new List<IObjectHandle>();

        sealed class Variant
        {
            public string Id, Name, Guid;
            public ItemDef Def;
            public ItemRoundDef RoundDef;
            public ProjectileDefinition Projectile;   // null: the template's
            public GameObject Prefab;
            public Material Mat;
            public float VelocityScale = 1f;
        }

        public static IEnumerator Run(SelfTestRun run)
        {
            var rep = new Report(run, "round_results.json");
            var st = new Steps(rep);
            run.Stage("definitions", 60f);
            var tdef = Suites.Need(run, RoundId);
            Suites.Need(run, Gun);
            Suites.Need(run, Mag);
            var wrong = Suites.Need(run, Wrong);
            if (tdef == null) { rep.Save(); yield break; }
            var trd = tdef.GetProperty<ItemRoundDef>();
            var caliber = trd.ParentType;
            var tproj = st.Do("the template's projectile", () => ((ExternalReference<ProjectileDefinition>)R.Get(trd, "_projectileDef")).GetAsset(), null);
            rep.Root["template"] = new J
            {
                ["id"] = tdef.RefId.RefId, ["caliber"] = caliber != null ? caliber.RefId.RefId : null,
                ["velocity"] = R.Get(trd, "_baseProjectileVelocity"), ["projectile"] = tproj != null ? tproj.RefId.RefId : null,
                ["projectileMassKg"] = tproj != null ? tproj.Shape.MassKg : -1f, ["properties"] = tdef.GetAllProperties().Select(p => (object)p.GetType().Name).ToList(),
            };

            Place place = null;
            yield return Suites.LoadRange(run, rep, p => place = p);

            // ---- before: the caches and tables a new load touches
            run.Stage("the new loads", 120f);
            var before = rep.Stage("before");
            Snapshot(st, before, caliber, null);
            var same = new Variant { Id = "ProtoRound9_Same", Name = "Prototype 9x19 (template values)", Guid = "tubekit-templateproto-round-same", VelocityScale = 1f };
            var heavy = new Variant { Id = "ProtoRound9_Heavy", Name = "Prototype 9x19 (heavy, slow)", Guid = "tubekit-templateproto-round-heavy", VelocityScale = 0.85f };
            same.Mat = st.Do("material 1", () => TemplateProto.Mod.Items.GameMaterial(new MaterialDescription { Name = "Prototype round orange", Color = new Color(1f, 0.45f, 0.1f), Roughness = 0.4f }), null);
            heavy.Mat = st.Do("material 2", () => TemplateProto.Mod.Items.GameMaterial(new MaterialDescription { Name = "Prototype round blue", Color = new Color(0.15f, 0.4f, 1f), Roughness = 0.4f }), null);
            var vj = rep.Stage("made");
            foreach (var v in new[] { same, heavy })
                st.Do("making " + v.Id, () => Make(tdef, tproj, v, vj.Obj(v.Id), v == heavy));
            Defs.ApplyNowAndOnEveryInit();
            run.Check("the loads, the projectile, and the prefab entries are registered and ItemDb rebuilt", Defs.LastApplyError == null, Defs.LastApplyError ?? "ok");
            var after = rep.Stage("after registering");
            Snapshot(st, after, caliber, new[] { same, heavy });
            rep.Save();

            // ---- control: the template's own round from a game G17
            var pos = place.Front(0.9f);
            var rot = place.Facing;
            run.Stage("control: the template round", 300f);
            var control = rep.Stage("control");
            yield return st.Co("the control", FireWith(run, st, "control", tdef, pos, rot, control));
            rep.Save();

            foreach (var v in new[] { same, heavy })
            {
                if (v.Def == null) continue;
                run.Stage("variant " + v.Id, 420f);
                var j = rep.Stage(v.Id);
                yield return st.Co(v.Id, Test(run, st, v, caliber, wrong, place, j));
                yield return st.Co(v.Id + " fired", FireWith(run, st, v.Id, v.Def, pos, rot, j.Obj("fired")));
                Judge(run, v, control, j);
                rep.Save();
            }

            run.Stage("side effects", 120f);
            var fx = rep.Stage("side effects");
            Snapshot(st, fx, caliber, new[] { same, heavy });
            st.Do("loot", () =>
            {
                fx["templateLoot"] = tdef.TryGetProperty<ItemLootDef>(out var tl) ? new J { ["level"] = tl.ItemLevel, ["incidence"] = tl.Incidence } : (object)"none (counts as level 0, incidence 1)";
                fx["modLoot"] = same.Def != null && same.Def.TryGetProperty<ItemLootDef>(out var ml) ? new J { ["level"] = ml.ItemLevel, ["incidence"] = ml.Incidence } : (object)"none (counts as level 0, incidence 1)";
                fx["lootNote"] = "a mod load in ItemDb's caliber list is a loot candidate unless its ItemLootDef weighs 0 or a patch refuses it (ROUNDS.md 9.4)";
            });
            st.Do("the prefab entries", () =>
            {
                foreach (var v in new[] { same, heavy })
                {
                    var d = Defs.LoadDataOf(v.Guid);
                    fx.Obj("prefabEntries")[v.Id] = d == null ? null : new J { ["refCount"] = R.Get(d, "RefCount"), ["loadedObject"] = (R.Get(d, "LoadedObject") as UnityEngine.Object)?.name, ["bundle"] = R.Get(d, "Bundle") == null ? "none" : "set" };
                }
            });
            rep.Save();
        }

        /// <summary>the prefab copy, its entry, the ItemDef, and for the heavy variant a projectile copy edited in the same frame</summary>
        static void Make(ItemDef tdef, ProjectileDefinition tproj, Variant v, J j, bool newProjectile)
        {
            var handle = tdef.Prefab.GetHandle();
            if (handle.Object == null) throw new InvalidOperationException("the template round's prefab did not load");
            keep.Add(handle);
            if (holder == null)
            {
                holder = new GameObject("TemplateProto round prefabs");
                holder.SetActive(false);
                UnityEngine.Object.DontDestroyOnLoad(holder);
            }
            var copy = UnityEngine.Object.Instantiate(handle.Object, holder.transform, false);
            copy.name = handle.Object.name + " (TemplateProto " + v.Id + ")";
            v.Prefab = copy;
            string contentId = TemplateProto.Mod.ContentId("Item", v.Id);
            var round = copy.GetComponent<Round>();
            if (round == null) throw new InvalidOperationException("the template round has no Round component");
            j["roundItemBefore"] = round.itemDef.RefId;
            round.itemDef = ExternalReference<ItemDef>.Create(contentId);
            var sor = copy.GetComponent<SerializableObjectRoot>();
            if (sor != null) R.Set(sor, "_itemDef", ExternalReference<ItemDef>.Create(contentId));
            j["serializableObjectRoot"] = sor != null ? "kept, named the mod's item, enabled" : "none";
            int swapped = 0;
            if (v.Mat != null)
                foreach (var go in round.unfiredState.gameObjects)
                {
                    var mr = go != null ? go.GetComponent<MeshRenderer>() : null;
                    if (mr == null) continue;
                    mr.sharedMaterials = Enumerable.Repeat(v.Mat, System.Math.Max(1, mr.sharedMaterials.Length)).ToArray();
                    swapped++;
                }
            j["unfiredObjectsRecolored"] = swapped;
            Defs.RegisterPrefab(v.Guid, copy, copy.name);

            if (newProjectile && tproj != null)
            {
                var p = UnityEngine.Object.Instantiate(tproj);
                string pid = TemplateProto.Mod.ContentId("Projectile", v.Id);
                p.name = "TemplateProto projectile " + v.Id;
                p.hideFlags = HideFlags.DontUnloadUnusedAsset;
                p.RefId = ExternalReference.Create(pid);
                var shape = p.Shape;
                shape.MassKg *= 1.3f;
                p.Shape = shape;
                v.Projectile = p;
                Defs.Register(p, typeof(ProjectileDefinition), pid);
                j["projectile"] = new J { ["id"] = pid, ["massKg"] = p.Shape.MassKg, ["templateMassKg"] = tproj.Shape.MassKg, ["bakedWhenEdited"] = ((IBakeEcs)p).PrefabCache != Unity.Entities.Entity.Null };
            }

            v.Def = Defs.MakeItem(tdef, v.Id, v.Name, j, d =>
            {
                R.Set(d, "_prefab", Defs.PrefabRef(v.Guid));
                var rd = d.GetProperty<ItemRoundDef>();
                float vel = R.Get(rd, "_baseProjectileVelocity", 0f);
                R.Set(rd, "_baseProjectileVelocity", vel * v.VelocityScale);
                R.Set(rd, "_displayName", v.Name);
                if (v.Projectile != null) R.Set(rd, "_projectileDef", ExternalReference<ProjectileDefinition>.Create(v.Projectile.RefId.RefId));
                j["velocity"] = vel * v.VelocityScale;
            });
            v.RoundDef = v.Def.GetProperty<ItemRoundDef>();
            j["prefabGuid"] = v.Guid;
        }

        /// <summary>resolves, spawns both ways, a magazine takes and draws it, the round model cache</summary>
        static IEnumerator Test(SelfTestRun run, Steps st, Variant v, RoundTypeDef caliber, ItemDef wrong, Place place, J j)
        {
            string id = v.Def.RefId.RefId;
            ItemDef back = null;
            st.Do(v.Id + ": resolve", () => back = ExternalReference<ItemDef>.Create(id).GetAsset());
            run.Check(v.Id + ": resolves by its content ID", back == v.Def, id);
            run.Check(v.Id + ": its caliber is the template's", v.RoundDef != null && v.RoundDef.ParentType == caliber, v.RoundDef?.ParentType != null ? v.RoundDef.ParentType.RefId.RefId : "null");

            // the game's synchronous spawn (ejection and save restore use it)
            var spot = place.Front(0.7f, -0.25f, -0.2f);
            GameObject s1 = st.Do(v.Id + ": Items.SpawnItem", () => Footlong.Items.SpawnItem(v.Def, spot, Quaternion.identity), null);
            yield return null;
            yield return null;
            var r1 = s1 != null ? s1.GetComponent<Round>() : null;
            var sj = j.Obj("spawnItem");
            sj["object"] = s1 != null ? s1.name : null;
            sj["notThePrefabCopy"] = s1 != null && s1 != v.Prefab;
            sj["active"] = s1 != null && s1.activeInHierarchy;
            sj["roundDataDef"] = r1?.roundData?.def != null ? r1.roundData.def.RefId.RefId : null;
            sj["inSpawnedList"] = s1 != null && Copier.InSpawnedList(s1);
            sj["material"] = r1 != null ? FirstMaterial(r1.unfiredState) : null;
            run.Check(v.Id + ": Items.SpawnItem makes it from the prefab entry, with its own RoundData", s1 != null && s1 != v.Prefab && s1.activeInHierarchy && r1 != null && r1.roundData != null && r1.roundData.def == v.Def,
                      $"object {(s1 != null)}, round data {(r1?.roundData?.def != null ? r1.roundData.def.RefId.RefId : "none")}");
            if (s1 != null) s1.GetComponent<Rigidbody>()?.Sleep();

            // the game's asynchronous spawn (the VendO's)
            GameObject s2 = null;
            yield return run.Spawn(id, spot + place.Right * 0.08f, g => s2 = g, 30f);
            yield return null;
            var r2 = s2 != null ? s2.GetComponent<Round>() : null;
            run.Check(v.Id + ": Items.SpawnItemAsync makes it too", r2 != null && r2.roundData != null && r2.roundData.def == v.Def, s2 != null ? s2.name : "null");
            if (s1 != null || s2 != null) yield return st.Co(v.Id + ": picture of the loose rounds", run.Picture("loose_" + v.Id, spot - place.Fwd * 0.25f + Vector3.up * 0.12f + place.Right * 0.04f, spot + place.Right * 0.04f, 35f));

            // a game magazine takes it and draws it
            var mj = j.Obj("magazine");
            GameObject mg = null;
            yield return run.Spawn(Defs.Full(Mag), spot + place.Right * 0.25f, g => mg = g, 60f);
            var mag = mg != null ? mg.GetComponent<Magazine>() : null;
            if (mag != null)
            {
                var mrb = mg.GetComponent<Rigidbody>();
                if (mrb != null) mrb.isKinematic = true;
                mj["refusesTheWrongCaliber"] = wrong != null && !st.Do(v.Id + ": LoadWithRound(wrong caliber)", () => mag.LoadWithRound(wrong, 1), true);
                mj["loaded"] = st.Do(v.Id + ": LoadWithRound", () => mag.LoadWithRound(v.Def, 10), false);
                mj["count"] = mag.RoundCount();
                yield return null;
                yield return null;
                var displays = mg.GetComponentsInChildren<MeshRenderer>(false).Where(r => r.name.IndexOf("round display", StringComparison.OrdinalIgnoreCase) >= 0).ToList();
                mj["displayRenderers"] = displays.Count;
                mj["displaysWithTheModMaterial"] = displays.Count(r => r.sharedMaterial == v.Mat);
                mj["displayNames"] = displays.Select(r => (object)r.name).Distinct().ToList();
                st.Do(v.Id + ": RoundModelCache", () =>
                {
                    var cached = RoundModelCache.GetCachedRoundData(v.RoundDef);
                    mj["cache"] = new J
                    {
                        ["prefab"] = cached.PrefabHandle?.Object != null ? cached.PrefabHandle.Object.name : null,
                        ["unfired"] = cached.UnfiredModels.Select(m => (object)((m.Mesh != null ? m.Mesh.name : "null") + " / " + (m.Material != null ? m.Material.name : "null"))).ToList(),
                        ["fired"] = cached.FiredModels.Select(m => (object)((m.Mesh != null ? m.Mesh.name : "null") + " / " + (m.Material != null ? m.Material.name : "null"))).ToList(),
                    };
                    mj["cacheUsesTheModMaterial"] = cached.UnfiredModels.Any(m => m.Material == v.Mat);
                });
                run.Check(v.Id + ": a game magazine refuses another caliber, takes 10 of it, and draws them with its model",
                          (bool)mj["refusesTheWrongCaliber"] && (bool)mj["loaded"] && mag.RoundCount() == 10 && (int)mj["displaysWithTheModMaterial"] > 0,
                          $"wrong refused {mj["refusesTheWrongCaliber"]}, loaded {mj["loaded"]}, {mag.RoundCount()} rounds, {mj["displaysWithTheModMaterial"]} of {displays.Count} displays in its material");
                yield return st.Co(v.Id + ": picture of the magazine", run.Picture("magazine_" + v.Id, mg.transform.position - place.Fwd * 0.22f + Vector3.up * 0.08f, mg.transform.position, 35f));
                Suites.Remove(mg);
            }
            else run.Check(v.Id + ": a game magazine to load", false, "no magazine");
            Suites.Remove(s1);
            Suites.Remove(s2);

            st.Do(v.Id + ": ItemDb", () =>
            {
                var loads = ItemDb.GetRoundTypeRounds(caliber);
                j["inItemDbCaliberList"] = loads.Contains(v.RoundDef);
                j["caliberLoads"] = loads.Count;
            });
            run.Check(v.Id + ": the item database lists it under its caliber", j["inItemDbCaliberList"] is bool b && b, "loads of the caliber: " + j["caliberLoads"]);
        }

        /// <summary>a game G17 with a game magazine of this round, the round chambered, 5 shots and until dry</summary>
        static IEnumerator FireWith(SelfTestRun run, Steps st, string label, ItemDef round, Vector3 pos, Quaternion rot, J j)
        {
            GameObject g = null;
            yield return run.Spawn(Defs.Full(Gun), pos, x => g = x, 60f);
            if (g == null) { run.Check(label + ": a game G17", false, "not spawned"); yield break; }
            GunSuite.PlaceGun(g, pos, rot);
            yield return Wait.Game(0.5f);
            var o = new FireOptions { MagazineId = Defs.Full(Mag), MagRound = round, MagCount = 10, SlowShot = false, Picture = null };
            int ejects0 = Probe.Ejects.Count;
            yield return st.Co(label + ": the sequence", Harness.FireSequence(run, st, label, g, o, j));
            yield return Wait.Game(0.3f);
            var cases = Probe.Ejects.Skip(ejects0).Where(e => e.Def == round.RefId.RefId && e.Fired).ToList();
            var live = cases.Select(e => e.Round).FirstOrDefault(r => r != null);
            j["spentCases"] = cases.Count;
            if (live != null)
            {
                j["spentCase"] = new J
                {
                    ["object"] = live.name, ["active"] = live.gameObject.activeInHierarchy, ["fired"] = live.roundData != null && live.roundData.fired,
                    ["firedStateShown"] = live.firedState?.gameObjects?.Any(x => x != null && x.activeInHierarchy),
                    ["unfiredStateShown"] = live.unfiredState?.gameObjects?.Any(x => x != null && x.activeInHierarchy),
                    ["material"] = FirstMaterial(live.firedState),
                };
            }
            run.Check(label + ": spent cases of this round are ejected", cases.Count > 0, cases.Count + " spent case(s)");
            GunSuite.Cleanup(g);
        }

        static void Judge(SelfTestRun run, Variant v, J control, J j)
        {
            var c = control["summary"] as J;
            var m = (j["fired"] as J)?["summary"] as J;
            float cs = c?["speedMean"] is float a ? a : 0f, ms = m?["speedMean"] is float b ? b : 0f;
            float expected = cs * v.VelocityScale;
            j["speedControl"] = cs;
            j["speedExpected"] = expected;
            j["speedMeasured"] = ms;
            run.Check(v.Id + ": the muzzle velocity is the control's times " + v.VelocityScale + " within 3 %", expected > 0f && Mathf.Abs(ms - expected) / expected <= 0.03f,
                      $"control {cs:F1}, expected {expected:F1}, measured {ms:F1} m/s");
            run.Check(v.Id + ": every shot fired (the gun chambers and cycles it)", m != null && c != null && Equals(m["fires"], c["fires"]), $"fires {m?["fires"]} (control {c?["fires"]})");
            if (v.Projectile != null)
            {
                string want = "?";
                try { var e = ((IBakeEcs)v.Projectile).PrefabCache; want = e.Index + ":" + e.Version; } catch (Exception) { }
                var shotsJ = (j["fired"] as J)?["shots"] as List<object>;
                var ents = shotsJ?.OfType<J>().SelectMany(s => (s["projectileEntity"] as List<object> ?? new List<object>()).OfType<string>()).Distinct().ToList() ?? new List<string>();
                j["projectileEntityExpected"] = want;
                j["projectileEntitiesSeen"] = ents;
                run.Check(v.Id + ": the projectile fired is the copy's baked entity", ents.Count == 1 && ents[0] == want, $"seen {string.Join(", ", ents)}, the copy's {want}");
            }
        }

        static string FirstMaterial(Round.VisualState s)
        {
            var go = s?.gameObjects?.FirstOrDefault(x => x != null);
            var mr = go != null ? go.GetComponent<MeshRenderer>() : null;
            return mr != null && mr.sharedMaterial != null ? mr.sharedMaterial.name : null;
        }

        /// <summary>what a new load can change: ItemDb's caliber tables, the ammo dispensers' statics, the round model cache, the shortest and longest load</summary>
        static void Snapshot(Steps st, J j, RoundTypeDef caliber, Variant[] vs)
        {
            st.Do("snapshot: ItemDb", () =>
            {
                var loads = ItemDb.GetRoundTypeRounds(caliber);
                j["caliberLoads"] = loads.Select(r => (object)(r.Item != null ? r.Item.RefId.RefId : null)).ToList();
                j["shortestLoad"] = ItemDb.GetRoundTypeShortestRoundLength(caliber);
                j["longestLoad"] = ItemDb.GetRoundTypeLongestRoundLength(caliber);
                j["allItems"] = ItemDb.GetAllItems().Count;
                j["rounds"] = ItemDb.GetItemsWithProperty<ItemRoundDef>().Count;
            });
            st.Do("snapshot: SmartAmmoSpawner", () =>
            {
                var rounds = R.Static(typeof(SmartAmmoSpawner), "rounds") as System.Collections.ICollection;
                var lookup = R.Static(typeof(SmartAmmoSpawner), "roundLookup") as System.Collections.ICollection;
                j["smartAmmoRounds"] = rounds == null ? "null (not used yet this session)" : (object)rounds.Count;
                j["smartAmmoLookup"] = lookup == null ? "null" : (object)lookup.Count;
                if (vs != null && rounds is IEnumerable<ItemDef> list) j["smartAmmoListsAModLoad"] = vs.Any(v => v.Def != null && list.Contains(v.Def));
            });
            st.Do("snapshot: RoundModelCache", () =>
            {
                var cache = R.Static(typeof(RoundModelCache), "Cache") as IDictionary;
                j["roundModelCacheEntries"] = cache != null ? cache.Count : -1;
                if (vs != null && cache != null) j["roundModelCacheHasModLoads"] = vs.Where(v => v.RoundDef != null).Select(v => (object)(v.Id + ": " + cache.Contains(v.RoundDef))).ToList();
            });
            if (vs != null)
                st.Do("snapshot: projectiles", () =>
                {
                    foreach (var v in vs.Where(x => x.Projectile != null))
                    {
                        var e = ((IBakeEcs)v.Projectile).PrefabCache;
                        j.Obj("projectileBake")[v.Id] = e == Unity.Entities.Entity.Null ? "not baked" : e.Index + ":" + e.Version;
                    }
                });
        }
    }
}
