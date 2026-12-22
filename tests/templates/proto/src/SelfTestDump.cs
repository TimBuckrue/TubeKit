// Suite "dump": facts about the real templates, read from the lead's own game. Each template is loaded as the game
// loads it (ItemDef.Prefab.GetHandle), copied under an inactive holder so nothing of it runs, written out, and
// destroyed. Then the calibers, the container types, and every gun from the item database. The files describe the
// lead's own game: they stay in the output folder and are never committed. Developer build only.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Footlong;
using Footlong.Content;
using Footlong.FirearmModules;
using TubeKit;
using UnityEngine;

namespace TubeKitTemplateProto
{
    internal static class DumpSuite
    {
        static readonly string[] Templates =
        {
            "G17Gen3", "M4A1", "R1022Classic", "GPistol_9mm_17rd_Magazine", "Magazine_PM_30rd", "M1911A1_7rd_Magazine",
            "Round_9x19mm_FMJ_115gr", "Round_556x45mm_FMJ_M855",
        };

        public static IEnumerator Run(SelfTestRun run)
        {
            var rep = new Report(run, "dump_results.json");
            var st = new Steps(rep);
            yield return Suites.LoadRange(run, rep, _ => { });

            foreach (var id in Templates)
            {
                run.Stage("dump " + id, 180f);
                var j = rep.Stage("dump " + id);
                yield return st.Co("dump " + id, DumpOne(run, st, id, j));
                rep.Save();
                yield return null;
            }

            run.Stage("calibers", 300f);
            st.Do("dump_calibers.json", () =>
            {
                var list = Calibers();
                Report.WriteFile(run, "dump_calibers.json", new J { ["count"] = list.Count, ["calibers"] = list });
                rep.Stage("calibers")["count"] = list.Count;
                run.Check("every caliber written", list.Count > 0, list.Count + " calibers");
            });
            yield return null;

            run.Stage("container types", 300f);
            st.Do("dump_containers.json", () =>
            {
                var list = Containers();
                Report.WriteFile(run, "dump_containers.json", new J { ["count"] = list.Count, ["containerTypes"] = list });
                rep.Stage("containers")["count"] = list.Count;
                run.Check("every container type written", list.Count > 0, list.Count + " container types");
            });
            yield return null;

            run.Stage("firearms", 1200f);
            var fj = rep.Stage("firearms");
            var guns = new List<object>();
            yield return st.Co("dump_firearms.json", Firearms(guns, fj));
            Report.WriteFile(run, "dump_firearms.json", new J { ["count"] = guns.Count, ["firearms"] = guns });
            run.Check("every gun written", guns.Count > 0, guns.Count + " guns");
            rep.Save();
        }

        static IEnumerator DumpOne(SelfTestRun run, Steps st, string id, J j)
        {
            var def = Suites.Need(run, id);
            if (def == null) yield break;
            var file = new J { ["requested"] = id, ["id"] = def.RefId.RefId };
            file["itemDef"] = st.Do("the ItemDef of " + id, () => Dumper.ItemDef(def), null);
            var handle = st.Do("loading the prefab of " + id, () => def.Prefab.GetHandle(), null);
            if (handle == null || handle.Object == null)
            {
                run.Check(id + ": its prefab loads", false, "no prefab");
                Report.WriteFile(run, "dump_" + id + ".json", file);
                yield break;
            }
            var holder = new GameObject("TemplateProto dump holder");
            holder.SetActive(false);
            try
            {
                var copy = UnityEngine.Object.Instantiate(handle.Object, holder.transform, false);
                file["prefabName"] = handle.Object.name;
                file["copyActiveInHierarchy"] = copy.activeInHierarchy;
                var pj = st.Do("the prefab tree of " + id, () => Dumper.Prefab(copy), null);
                file["prefab"] = pj;
                var sum = new J
                {
                    ["objects"] = copy.GetComponentsInChildren<Transform>(true).Length,
                    ["renderers"] = copy.GetComponentsInChildren<Renderer>(true).Length,
                    ["skinnedRenderers"] = copy.GetComponentsInChildren<SkinnedMeshRenderer>(true).Length,
                    ["lodGroups"] = copy.GetComponentsInChildren<LODGroup>(true).Length,
                    ["colliders"] = copy.GetComponentsInChildren<Collider>(true).Count(c => !c.isTrigger),
                    ["triggers"] = copy.GetComponentsInChildren<Collider>(true).Count(c => c.isTrigger),
                    ["joints"] = copy.GetComponentsInChildren<Joint>(true).Length,
                    ["gameComponents"] = copy.GetComponentsInChildren<MonoBehaviour>(true).Where(m => m != null && (m.GetType().Namespace ?? "").StartsWith("Footlong"))
                                             .GroupBy(m => m.GetType().Name).OrderBy(g => g.Key).Select(g => (object)(g.Key + " x" + g.Count())).ToList(),
                };
                var fb = copy.GetComponent<FirearmBase>();
                if (fb != null)
                {
                    sum["gunClass"] = fb.GetType().FullName;
                    st.Do("the module summary of " + id, () => sum["modules"] = ModuleSummary(fb, copy.transform));
                }
                var mag = copy.GetComponent<Magazine>();
                if (mag != null) st.Do("the magazine summary of " + id, () => sum["magazine"] = MagazineSummary(mag, copy.transform));
                var round = copy.GetComponent<Round>();
                if (round != null) st.Do("the round summary of " + id, () => sum["round"] = RoundSummary(round, copy.transform));
                file["summary"] = sum;
                j["summary"] = sum;
                run.Check(id + ": dumped", pj != null, $"{sum["objects"]} objects, {sum["renderers"]} renderers, {sum["colliders"]} colliders, class {sum["gunClass"] ?? (mag != null ? "Magazine" : round != null ? "Round" : "?")}");
            }
            finally
            {
                UnityEngine.Object.Destroy(holder);
                handle.Release();
            }
            Report.WriteFile(run, "dump_" + id + ".json", file);
            yield return null;
        }

        /// <summary>each module of a self-loading gun with the transforms it moves and its travel values, read on the inactive copy</summary>
        static J ModuleSummary(FirearmBase fb, Transform root)
        {
            var j = new J();
            if (!(fb is SelfLoadingFirearm slf)) { j["note"] = "not a SelfLoadingFirearm: see the fields in the tree"; return j; }
            var bolts = j.Arr("bolts");
            foreach (var b in slf.GetCyclicBolts())
            {
                var at = b.AnimTransform;
                bolts.Add(new J
                {
                    ["type"] = b.Type.ToString(), ["recoil"] = b.RecoilType.ToString(), ["gas"] = b.GasType.ToString(),
                    ["massGrams"] = b.MassGrams, ["barrelMassGrams"] = b.BarrelMassGrams, ["cycleLength"] = b.CycleLengthMeters, ["openThreshold"] = b.OpenThreshold,
                    ["animTransform"] = at != null ? Paths.Of(at.Transform, root) : null,
                    ["customAnimation"] = at != null && at.UseCustomAnimation,
                    ["finalPose"] = at != null ? Dumper.Value(at.FinalPose, root, 1, new HashSet<object>()) : null,
                    ["boltAnimTransform"] = b.BoltAnimTransform != null ? Paths.Of(b.BoltAnimTransform.Transform, root) : null,
                    ["barrelAnimTransforms"] = (b.BarrelAnimTransforms ?? new CyclicBolt.AnimationTransform[0]).Select(x => (object)(x != null ? Paths.Of(x.Transform, root) : null)).ToList(),
                });
            }
            var barrels = j.Arr("barrels");
            foreach (var br in slf.GetBarrels())
                barrels.Add(new J
                {
                    ["muzzle"] = Paths.Of(br.muzzle, root),
                    ["muzzleInRoot"] = br.muzzle != null ? Json.Mm(root.InverseTransformPoint(br.muzzle.position)) : null,
                    ["chamber"] = br.chamber != null ? Paths.Of(br.chamber.transform, root) : null,
                    ["chamberInRoot"] = br.chamber != null && br.chamber.transform != null ? Json.Mm(root.InverseTransformPoint(br.chamber.transform.position)) : null,
                    ["calibers"] = br.chamber != null && br.chamber.compatibleRoundTypes != null ? br.chamber.compatibleRoundTypes.Select(r => (object)r.RefId).ToList() : null,
                    ["barrelLengthMillimeter"] = br.barrelLengthMillimeter, ["gasPort"] = br.hasGasPort, ["gasPortMm"] = br.gasPortLocationMillimeter, ["inaccuracyMOA"] = br.inaccuracyMOA,
                });
            j["wells"] = slf.GetMagazineWells().Select(w => (object)(w != null ? new J
            {
                ["path"] = Paths.Of(w.transform, root),
                ["inRoot"] = Json.Mm(root.InverseTransformPoint(w.transform.position)),
                ["containerTypes"] = (R.Get(w, "_compatibleContainerTypes") as Array)?.Cast<object>().Select(x => Dumper.Value(x, root, 1, new HashSet<object>())).ToList(),
            } : null)).ToList();
            j["boltCatches"] = slf.BoltCatches.Length;
            j["fcgType"] = slf.FireControlGroup != null ? slf.FireControlGroup.type.ToString() : null;
            j["selectors"] = slf.FireControlGroup?.Selectors?.Selectors?.Select(s => (object)string.Join(",", s.SelectorPositions.Select(p => p.Type.ToString()))).ToList();
            j["referencedTransforms"] = Parts.Referenced(fb.gameObject).Select(t => (object)Paths.Of(t, root)).OrderBy(x => (string)x).ToList();
            return j;
        }

        static J MagazineSummary(Magazine m, Transform root)
        {
            var j = new J
            {
                ["isInternal"] = m.IsInternal, ["followerMode"] = m.FollowerMode.ToString(),
                ["follower"] = Paths.Of(m.FollowerTransform, root), ["followerSpring"] = Paths.Of(m.FollowerSpringTransform, root),
                ["dummyRounds"] = m.FollowerDummyRounds != null ? m.FollowerDummyRounds.Length : 0,
                ["activatesBoltHoldOpen"] = m.ActivatesBoltHoldOpen, ["blocksBoltWhenEmpty"] = m.BlocksBoltWhenEmpty, ["roundMagazineClearDistance"] = m.roundMagazineClearDistance,
                ["colliders"] = m.colliders != null ? m.colliders.Select(c => (object)(c != null ? Paths.Of(c.transform, root) + " " + c.GetType().Name : null)).ToList() : null,
            };
            var rcs = j.Arr("roundContainers");
            foreach (var rc in m.RoundContainers)
                rcs.Add(new J
                {
                    ["capacity"] = rc.Capacity, ["maxVisible"] = rc.MaxVisibleRounds, ["arrangement"] = rc.Arrangement.ToString(), ["roundDiameter"] = rc.RoundDiameter,
                    ["columnAxis"] = Json.V(rc.ColumnAxis), ["curvature"] = rc.ColumnCurvature, ["straightLength"] = rc.ColumnStraightLength,
                    ["doubleAngle"] = rc.DoubleColumnAngle, ["custom"] = rc.CustomArrangementPositions != null ? rc.CustomArrangementPositions.Length : 0,
                    ["calibers"] = rc.CompatibleRoundTypes.Select(r => (object)r.RefId).ToList(),
                });
            return j;
        }

        static J RoundSummary(Round r, Transform root)
        {
            J State(Round.VisualState s) => s == null ? null : new J
            {
                ["objects"] = s.gameObjects.Select(g => (object)(g != null ? new J
                {
                    ["path"] = Paths.Of(g.transform, root),
                    ["localPos"] = Json.Mm(g.transform.localPosition), ["localEuler"] = Json.V(g.transform.localEulerAngles), ["localScale"] = Json.V(g.transform.localScale),
                    ["mesh"] = Dumper.MeshInfo(g.GetComponent<MeshFilter>() != null ? g.GetComponent<MeshFilter>().sharedMesh : null),
                    ["materials"] = g.GetComponent<MeshRenderer>() != null ? g.GetComponent<MeshRenderer>().sharedMaterials.Select(m => (object)(m != null ? m.name : null)).ToList() : null,
                } : null)).ToList(),
            };
            return new J { ["itemDef"] = r.itemDef.RefId, ["unfired"] = State(r.unfiredState), ["fired"] = State(r.firedState) };
        }

        // ------------------------------------------------------------------------------------------------ the item database
        static object Ref(object extRef) => extRef == null ? null : Dumper.Value(extRef, null, 1, new HashSet<object>());

        static List<object> Calibers()
        {
            var list = new List<object>();
            foreach (var rt in ContentLoadManager.GetAssetsOfType<RoundTypeDef>())
            {
                if (rt == null) continue;
                var c = new J { ["id"] = rt.RefId.RefId, ["fields"] = Dumper.Fields(rt, null) };
                try
                {
                    c["loads"] = ItemDb.GetRoundTypeRounds(rt).Select(rd => (object)new J
                    {
                        ["id"] = rd.Item != null ? rd.Item.RefId.RefId : null,
                        ["displayName"] = R.Get(rd, "_displayName"),
                        ["velocity"] = R.Get(rd, "_baseProjectileVelocity"),
                        ["pressurePSI"] = R.Get(rd, "_basePressurePSI"),
                        ["projectiles"] = R.Get(rd, "_numProjectiles"),
                        ["projectile"] = Ref(R.Get(rd, "_projectileDef")),
                        ["velocityCurve"] = Ref(R.Get(rd, "_velMultCurve")),
                        ["tags"] = R.Get(rd, "_properties")?.ToString(),
                        ["massGrams"] = rd.Item != null ? rd.Item.MassGrams : -1f,
                    }).ToList();
                }
                catch (Exception e) { c["loads"] = "(" + e.GetType().Name + ": " + e.Message + ")"; }
                try { c["containers"] = ItemDb.GetRoundTypeContainers(rt).Select(x => (object)(x.Item != null ? x.Item.RefId.RefId : null)).ToList(); }
                catch (Exception e) { c["containers"] = "(" + e.GetType().Name + ")"; }
                try { c["firearms"] = ItemDb.GetRoundTypeFirearms(rt).Select(x => (object)(x.Item != null ? x.Item.RefId.RefId : null)).ToList(); }
                catch (Exception e) { c["firearms"] = "(" + e.GetType().Name + ")"; }
                try { c["shortestLoad"] = ItemDb.GetRoundTypeShortestRoundLength(rt); c["longestLoad"] = ItemDb.GetRoundTypeLongestRoundLength(rt); }
                catch (Exception e) { c["lengths"] = "(" + e.GetType().Name + ")"; }
                list.Add(c);
            }
            return list;
        }

        static List<object> Containers()
        {
            var list = new List<object>();
            foreach (var ct in ContentLoadManager.GetAssetsOfType<RoundContainerTypeDef>())
            {
                if (ct == null) continue;
                var c = new J { ["id"] = ct.RefId.RefId, ["displayName"] = ct.DisplayName, ["kind"] = ct.Type.ToString() };
                try
                {
                    c["magazines"] = ItemDb.GetRoundContainerTypeContainers(ct).Select(x => (object)new J
                    {
                        ["id"] = x.Item != null ? x.Item.RefId.RefId : null,
                        ["capacity"] = x.Capacity,
                        ["capacityType"] = x.CapacityType.ToString(),
                        ["calibers"] = (R.Get(x, "_compatibleRoundTypes") as Array)?.Cast<object>().Select(Ref).ToList(),
                        ["defaultRound"] = Ref(R.Get(x, "_defaultRound")),
                    }).ToList();
                }
                catch (Exception e) { c["magazines"] = "(" + e.GetType().Name + ": " + e.Message + ")"; }
                try { c["firearms"] = ItemDb.GetContainerTypeFirearms(ct).Select(x => (object)(x.Item != null ? x.Item.RefId.RefId : null)).ToList(); }
                catch (Exception e) { c["firearms"] = "(" + e.GetType().Name + ")"; }
                list.Add(c);
            }
            return list;
        }

        static IEnumerator Firearms(List<object> guns, J rep)
        {
            var defs = ItemDb.GetItemsWithProperty<ItemFirearmDef>().ToList();
            rep["count"] = defs.Count;
            float t0 = Time.realtimeSinceStartup;
            int loaded = 0;
            foreach (var d in defs)
            {
                var g = new J { ["id"] = d.RefId.RefId };
                try
                {
                    var fd = d.GetProperty<ItemFirearmDef>();
                    g["firearmDef"] = Dumper.Fields(fd, null);
                    g["name"] = d.TryGetProperty<ItemSpawnerDef>(out var sp) ? R.Get(sp, "_itemName") : null;
                }
                catch (Exception e) { g["defError"] = e.GetType().Name + ": " + e.Message; }
                if (Time.realtimeSinceStartup - t0 < 900f)
                {
                    ObjectHandle<GameObject> h = null;
                    try
                    {
                        h = d.Prefab.GetHandle();
                        var fb = h.Object != null ? h.Object.GetComponent<FirearmBase>() : null;
                        g["class"] = fb != null ? fb.GetType().FullName : (h.Object != null ? "(no FirearmBase)" : "(no prefab)");
                        if (fb is SelfLoadingFirearm slf)
                        {
                            g["fcgType"] = slf.FireControlGroup != null ? slf.FireControlGroup.type.ToString() : null;
                            g["bolts"] = slf.GetCyclicBolts().Select(b => (object)$"{b.Type} {b.RecoilType} {b.GasType} cycle {b.CycleLengthMeters * 1000f:F1} mm, {b.MassGrams:F0} g").ToList();
                            g["barrels"] = slf.GetBarrels().Length;
                            g["wells"] = slf.GetMagazineWells().Length;
                            g["boltCatches"] = slf.BoltCatches.Length;
                            g["objects"] = h.Object.GetComponentsInChildren<Transform>(true).Length;
                        }
                        loaded++;
                    }
                    catch (Exception e) { g["prefabError"] = e.GetType().Name + ": " + e.Message; }
                    finally { h?.Release(); }
                }
                else g["class"] = "(not read: the time for prefabs ran out)";
                guns.Add(g);
                yield return null;
            }
            rep["prefabsRead"] = loaded;
            rep["seconds"] = Time.realtimeSinceStartup - t0;
        }
    }
}
