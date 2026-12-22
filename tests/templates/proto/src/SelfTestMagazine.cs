// Suite "magazine": GPistol_9mm_17rd_Magazine copied by the procedure of MAGAZINES.md (target a: the same fit), once
// unchanged as the control and once holding 33 rounds, its column lengthened and its body drawn stretched to match.
// Each is filled, checked, seated in a game G17Gen3, and fired until dry. Developer build only.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Footlong;
using Footlong.Content;
using TubeKit;
using UnityEngine;

namespace TubeKitTemplateProto
{
    internal static class MagazineSuite
    {
        const string MagId = "GPistol_9mm_17rd_Magazine", Gun = "G17Gen3", RoundId = "Round_9x19mm_FMJ_115gr", Wrong = "Round_556x45mm_FMJ_M855";
        const int Big = 33;

        public static IEnumerator Run(SelfTestRun run)
        {
            var rep = new Report(run, "magazine_results.json");
            var st = new Steps(rep);
            run.Stage("definitions", 60f);
            var mdef = Suites.Need(run, MagId);
            var rdef = Suites.Need(run, RoundId);
            var wrong = Suites.Need(run, Wrong);
            Suites.Need(run, Gun);
            if (mdef == null || rdef == null) { rep.Save(); yield break; }
            var tcont = mdef.GetProperty<ItemRoundContainerDef>();
            var ctype = tcont.Type;
            rep.Root["template"] = new J { ["id"] = mdef.RefId.RefId, ["containerType"] = ctype != null ? ctype.RefId.RefId : null, ["capacity"] = tcont.Capacity, ["properties"] = mdef.GetAllProperties().Select(p => (object)p.GetType().Name).ToList() };
            Action<ItemDef> noLoot = d => { if (d.TryGetProperty<ItemLootDef>(out var l)) R.Set(l, "_incidence", 0f); };
            var ctrlDef = st.Do("the control's ItemDef", () => Defs.MakeItem(mdef, "ProtoMag17", "Prototype magazine 17", rep.Stage("definition control"), noLoot), null);
            var bigDef = st.Do("the 33-round ItemDef", () => Defs.MakeItem(mdef, "ProtoMag33", "Prototype magazine 33", rep.Stage("definition 33"), d =>
            {
                noLoot(d);
                R.Set(d.GetProperty<ItemRoundContainerDef>(), "_capacity", (float)Big);
            }), null);
            Defs.ApplyNowAndOnEveryInit();
            run.Check("the definitions are in the content tables and the item database is rebuilt", Defs.LastApplyError == null, Defs.LastApplyError ?? "ok");
            st.Do("ItemDb lists them under the container type", () =>
            {
                var list = ItemDb.GetRoundContainerTypeContainers(ctype);
                var j = rep.Stage("itemDb");
                j["containersOfTheType"] = list.Select(x => (object)(x.Item != null ? x.Item.RefId.RefId + " " + x.Capacity : null)).ToList();
                run.Check("ItemDb lists both copies under the template's container type", ctrlDef != null && bigDef != null && list.Any(x => x.Item == ctrlDef) && list.Any(x => x.Item == bigDef), list.Count + " containers");
            });

            Place place = null;
            yield return Suites.LoadRange(run, rep, p => place = p);
            var gunPos = place.Front(0.9f);
            var rot = place.Facing;

            // ---- the control: an unchanged copy
            float pitch = -1f;
            J control = null;
            if (ctrlDef != null)
            {
                run.Stage("control: an unchanged copy", 420f);
                control = rep.Stage("control");
                yield return st.Co("the control", One(run, st, "control", mdef, ctrlDef, ctype, rdef, wrong, 0, -1f, place, gunPos, rot, control, p => pitch = p));
                rep.Save();
            }
            // ---- 33 rounds
            if (bigDef != null)
            {
                run.Stage("33 rounds", 420f);
                var j = rep.Stage("33 rounds");
                if (pitch <= 0f) j["pitchNote"] = "no pitch measured on the control: 0.55 x the round diameter is used";
                yield return st.Co("33 rounds", One(run, st, "33 rounds", mdef, bigDef, ctype, rdef, wrong, Big, pitch, place, gunPos, rot, j, null));
                if (control != null)
                {
                    var c = (control["fired"] as J)?["summary"] as J;
                    var m = (j["fired"] as J)?["summary"] as J;
                    run.Check("33 rounds: the hold-open acts as with the control", c != null && m != null && Equals(c["holdOpen"], m["holdOpen"]), $"control {c?["holdOpen"]}, 33 {m?["holdOpen"]}");
                    var cf = (control["fired"] as J)?["magazine"] as J;
                    var mf = (j["fired"] as J)?["magazine"] as J;
                    run.Check("33 rounds: the first round sits where the control's does (the bolt's pickup)", cf != null && mf != null && Json.Write(cf["firstRoundPose"]) == Json.Write(mf["firstRoundPose"]),
                              $"control {Json.Write(cf?["firstRoundPose"]).Trim()}, 33 {Json.Write(mf?["firstRoundPose"]).Trim()}");
                }
                rep.Save();
            }
        }

        static IEnumerator One(SelfTestRun run, Steps st, string label, ItemDef template, ItemDef def, RoundContainerTypeDef ctype, ItemDef round, ItemDef wrong, int cap,
                               float pitch, Place place, Vector3 gunPos, Quaternion rot, J j, Action<float> pitchOut)
        {
            var magPos = place.Front(0.7f, 0.3f, -0.15f);
            var cj = j.Obj("copy");
            var go = Copier.Make(template, def, magPos, rot, cj, st, (copy, ej) =>
            {
                var m = copy.GetComponent<Magazine>();
                if (m == null) throw new InvalidOperationException("the template has no Magazine");
                ej["isInternal"] = m.IsInternal;
                ej["compound"] = copy.GetComponent<CompoundMagazine>() != null;
                R.Set(m, "_containerType", ctype);
                ej["containerTypeSet"] = ctype != null ? ctype.RefId.RefId : null;
                if (cap > 0 && cap != m.RoundContainers[0].Capacity) Lengthen(copy, m, ej, cap, pitch);
            });
            run.Check(label + ": made by the procedure and switched on", go != null && go.activeInHierarchy, cj["error"] as string ?? (go != null ? go.name : "null"));
            if (go == null) yield break;
            var rb = go.GetComponent<Rigidbody>();
            if (rb != null) rb.isKinematic = true;
            yield return Wait.Game(0.3f);
            var mag = go.GetComponent<Magazine>();
            if (cap <= 0) cap = mag.RoundContainers[0].Capacity;

            // ---- the magazine alone
            var tj = j.Obj("alone");
            st.Do(label + ": its fit", () =>
            {
                tj["containerType"] = mag.ContainerType != null ? mag.ContainerType.RefId.RefId : null;
                tj["capacity"] = mag.RoundContainers[0].Capacity;
                tj["maxVisible"] = mag.RoundContainers[0].MaxVisibleRounds;
                tj["inSpawnedList"] = Copier.InSpawnedList(go);
            });
            run.Check(label + ": the template's container type and a capacity of " + cap, mag.ContainerType == ctype && mag.RoundContainers[0].Capacity == cap, $"{tj["containerType"]}, {tj["capacity"]}");
            tj["refusesTheWrongCaliber"] = wrong != null && !st.Do(label + ": LoadWithRound(wrong)", () => mag.LoadWithRound(wrong, 1), true);
            tj["loaded"] = st.Do(label + ": LoadWithRound", () => mag.LoadWithRound(round, -1), false);
            tj["count"] = mag.RoundCount();
            tj["oneMoreWhenFull"] = st.Do(label + ": TryLoad when full", () => mag.TryLoad(new RoundData(round), null, null), false);
            run.Check(label + ": refuses another caliber and takes " + cap + " rounds, not one more", (bool)tj["refusesTheWrongCaliber"] && (bool)tj["loaded"] && mag.RoundCount() == cap && !(bool)tj["oneMoreWhenFull"],
                      $"wrong refused {tj["refusesTheWrongCaliber"]}, loaded {tj["loaded"]}, {mag.RoundCount()} rounds, one more {tj["oneMoreWhenFull"]}");
            yield return null;
            yield return null;

            // what it shows, and where the rounds sit
            st.Do(label + ": the rounds shown", () =>
            {
                var displays = go.GetComponentsInChildren<MeshRenderer>(false).Where(r => r.name.IndexOf("round display", StringComparison.OrdinalIgnoreCase) >= 0).ToList();
                tj["roundDisplays"] = mag.RoundDisplays != null ? mag.RoundDisplays.Length : -1;
                tj["displayRenderersShown"] = displays.Count(r => r.enabled && r.GetComponent<MeshFilter>()?.sharedMesh != null);
                var poses = new List<Vector3>();
                for (int i = 0; i < mag.RoundCount(); i++)
                {
                    mag.GetRound(i, out var pose);
                    if (i == 0 || pose.position != Vector3.zero || pose.rotation != Quaternion.identity) poses.Add(pose.position);
                    else break;
                }
                tj["posesKnown"] = poses.Count;
                tj["firstMm"] = poses.Count > 0 ? Json.Mm(poses[0]) : null;
                tj["lastMm"] = poses.Count > 0 ? Json.Mm(poses[poses.Count - 1]) : null;
                var gaps = poses.Zip(poses.Skip(1), (a, b) => Vector3.Distance(a, b)).ToList();
                tj["minGapMm"] = gaps.Count > 0 ? gaps.Min() * 1000f : -1f;
                tj["maxGapMm"] = gaps.Count > 0 ? gaps.Max() * 1000f : -1f;
                var axis = mag.RoundContainers[0].ColumnAxis.normalized;
                if (poses.Count >= 2)
                {
                    float p = Mathf.Abs(Vector3.Dot(poses[poses.Count - 1] - poses[0], axis)) / (poses.Count - 1);
                    tj["pitchMm"] = p * 1000f;
                    pitchOut?.Invoke(p);
                }
                var b = Parts.Encapsulate(go.GetComponentsInChildren<MeshFilter>(false).Where(f => f.GetComponent<MeshRenderer>() != null && f.GetComponent<MeshRenderer>().enabled &&
                                          f.name.IndexOf("round display", StringComparison.OrdinalIgnoreCase) < 0).SelectMany(f => Parts.MeshCorners(f, go.transform)));
                tj["bodyBoundsMm"] = new J { ["center"] = Json.Mm(b.center), ["size"] = Json.Mm(b.size) };
                tj["lastRoundInsideBody"] = poses.Count > 0 && b.Contains(poses[poses.Count - 1]);
            });
            yield return st.Co(label + ": picture of the magazine", Harness.Picture(run, "mag_" + label.Replace(" ", "_"), go));

            // ---- in a game G17, until dry
            var fj = j.Obj("fired");
            GameObject g = null;
            yield return run.Spawn(Defs.Full(Gun), gunPos, x => g = x, 60f);
            if (g == null) { run.Check(label + ": a game G17", false, "not spawned"); Suites.Remove(go); yield break; }
            GunSuite.PlaceGun(g, gunPos, rot);
            yield return Wait.Game(0.5f);
            var o = new FireOptions { Magazine = go, MagRound = round, MagCount = -1, SlowShot = false, Picture = "gun_" + label.Replace(" ", "_") };
            yield return st.Co(label + ": the sequence", Harness.FireSequence(run, st, label, g, o, fj));
            var sum = fj["summary"] as J;
            int fires = sum != null && sum["fires"] is int n ? n : -1;
            fj["roundsFedFromTheMagazine"] = fires - 1;
            run.Check(label + ": feeds every round (fires = capacity + the chambered one)", fires == cap + 1, $"{fires} fires for {cap} + 1 rounds");

            // ---- Clear Everything's empty-magazine button removes it, as the game's own
            yield return Wait.Game(0.3f);
            bool empty = mag != null && mag.RoundCount() == 0 && !mag.IsInserted;
            st.Do(label + ": ClearUnequippedEmptyRoundContainers", () => Footlong.Items.ClearUnequippedEmptyRoundContainers());
            yield return null;
            yield return null;
            j["clearedByTheEmptyMagazinesButton"] = go == null;
            run.Check(label + ": the wrist menu's clear of empty magazines removes it", empty && go == null, $"empty and out {empty}, removed {go == null}");
            Harness.LastMagazine = null;
            GunSuite.Cleanup(g);
            Suites.Remove(go);
        }

        /// <summary>the column made for the new capacity, and the body drawn stretched along the column from its top</summary>
        static void Lengthen(GameObject copy, Magazine m, J ej, int cap, float pitch)
        {
            var rc = m.RoundContainers[0];
            var root = copy.transform;
            int old = rc.Capacity;
            ej["before"] = new J
            {
                ["capacity"] = old, ["maxVisible"] = rc.MaxVisibleRounds, ["arrangement"] = rc.Arrangement.ToString(), ["roundDiameter"] = rc.RoundDiameter,
                ["columnAxis"] = Json.V(rc.ColumnAxis), ["curvature"] = rc.ColumnCurvature, ["straightLength"] = rc.ColumnStraightLength, ["perRoundOffset"] = Dumper.Value(rc.PerRoundOffset, root, 1, new HashSet<object>()),
            };
            if (pitch <= 0f) pitch = rc.RoundDiameter * 0.55f;
            float extra = (cap - old) * pitch;
            rc.Capacity = cap;
            if (rc.ColumnCurvature != 0f) rc.ColumnStraightLength += extra;
            ej["pitchMm"] = pitch * 1000f;
            ej["extraLengthMm"] = extra * 1000f;
            ej["straightLengthAfter"] = rc.ColumnStraightLength;

            // the body: every renderer but the follower, its spring, and the dummy rounds
            var skip = new List<Transform> { m.FollowerTransform, m.FollowerSpringTransform };
            if (m.FollowerDummyRounds != null) skip.AddRange(m.FollowerDummyRounds);
            skip.RemoveAll(t => t == null);
            var body = copy.GetComponentsInChildren<MeshRenderer>(true).Where(r => r.enabled && !skip.Any(s => r.transform == s || r.transform.IsChildOf(s))).ToList();
            var axis = rc.ColumnAxis.normalized;
            int k = Mathf.Abs(axis.x) >= Mathf.Abs(axis.y) && Mathf.Abs(axis.x) >= Mathf.Abs(axis.z) ? 0 : Mathf.Abs(axis.y) >= Mathf.Abs(axis.z) ? 1 : 2;
            var dir = Vector3.zero;
            dir[k] = Mathf.Sign(axis[k]);
            var along = body.SelectMany(r => Parts.MeshCorners(r.GetComponent<MeshFilter>(), root)).Select(p => Vector3.Dot(p, dir)).ToList();
            if (along.Count == 0) { ej["stretch"] = "no body renderers"; return; }
            float top = along.Min(), bottom = along.Max(), len = bottom - top;
            float s = len > 0.001f ? (len + extra) / len : 1f;
            var stretch = new GameObject("TemplateProto stretched body");
            stretch.layer = copy.layer;
            stretch.transform.SetParent(root, false);
            stretch.transform.localPosition = dir * top;
            var scale = Vector3.one;
            scale[k] = s;
            stretch.transform.localScale = scale;
            var names = new List<object>();
            foreach (var r in body)
            {
                var mf = r.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;
                var c = new GameObject(r.name + " (stretched)");
                c.layer = r.gameObject.layer;
                c.transform.SetParent(stretch.transform, false);
                c.transform.localPosition = root.InverseTransformPoint(r.transform.position) - dir * top;
                c.transform.localRotation = Quaternion.Inverse(root.rotation) * r.transform.rotation;
                var ls = r.transform.lossyScale;
                var rs = root.lossyScale;
                c.transform.localScale = new Vector3(ls.x / rs.x, ls.y / rs.y, ls.z / rs.z);
                c.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
                var nr = c.AddComponent<MeshRenderer>();
                nr.sharedMaterials = r.sharedMaterials;
                r.enabled = false;
                names.Add(Paths.Of(r.transform, root));
            }
            ej["stretch"] = new J { ["axis"] = "xyz"[k].ToString() + (dir[k] > 0 ? "+" : "-"), ["topMm"] = top * 1000f, ["lengthMm"] = len * 1000f, ["factor"] = s, ["renderers"] = names };
            ej["collidersKept"] = "the template's colliders are kept as they are";
        }
    }
}
