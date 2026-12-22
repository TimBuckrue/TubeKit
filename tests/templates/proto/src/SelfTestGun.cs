// Suites "gun" (G17Gen3) and "rifle" (M4A1): the game's own gun, then copies made by the procedure of GUNS.md, each
// through the same firing sequence (SelfTestHarness.cs), compared number by number. The changes of copies B to E are
// in GunEdits. Developer build only.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Footlong;
using Footlong.Content;
using Footlong.FirearmModules;
using Footlong.Serialization;
using TubeKit;
using UnityEngine;

namespace TubeKitTemplateProto
{
    internal static class GunSuite
    {
        const string Gun = "G17Gen3", Mag = "GPistol_9mm_17rd_Magazine", Round = "Round_9x19mm_FMJ_115gr";

        public static IEnumerator Run(SelfTestRun run)
        {
            var rep = new Report(run, "gun_results.json");
            var st = new Steps(rep);

            run.Stage("definitions", 60f);
            var gdef = Suites.Need(run, Gun);
            var rdef = Suites.Need(run, Round);
            Suites.Need(run, Mag);
            if (gdef == null || rdef == null) { rep.Save(); yield break; }
            var letters = new[] { "A", "B", "C", "D", "E" };
            var defs = new Dictionary<string, ItemDef>();
            foreach (var l in letters)
            {
                var dj = rep.Stage("definition " + l);
                Action<ItemDef> tweak = null;
                if (l == "E") tweak = d => R.Set(d, "_massGrams", gdef.MassGrams * 1.5f);
                var d0 = st.Do("the ItemDef of copy " + l, () => Defs.MakeItem(gdef, "ProtoG17_" + l, "Prototype G17 copy " + l, dj, tweak), null);
                if (d0 != null) defs[l] = d0;
            }
            Defs.ApplyNowAndOnEveryInit();
            run.Check("the definitions are in the content tables and the item database is rebuilt", Defs.LastApplyError == null, Defs.LastApplyError ?? "ok");
            foreach (var kv in defs) CheckResolves(run, kv.Key, kv.Value);
            rep.Save();

            Place place = null;
            yield return Suites.LoadRange(run, rep, p => place = p);
            var pos = place.Front(0.9f);
            var rot = place.Facing;
            Mesh cube = TemplateProto.Mod.Items.PrimitiveMesh(PrimitiveType.Cube);
            Material plain = st.Do("a plain material", () => TemplateProto.Mod.Items.GameMaterial(new MaterialDescription { Name = "Prototype plain", Color = new Color(0.85f, 0.45f, 0.15f), Roughness = 0.6f }), null);

            FireOptions Opts(string pic) => new FireOptions { MagazineId = Defs.Full(Mag), MagRound = rdef, Picture = pic };

            // ---- control: the game's own gun, spawned the game's way
            run.Stage("control: the game's G17Gen3", 300f);
            var control = rep.Stage("control");
            GameObject g = null;
            yield return run.Spawn(Defs.Full(Gun), pos, x => g = x, 60f);
            if (g != null) PlaceGun(g, pos, rot);
            yield return Wait.Game(0.5f);
            yield return st.Co("the control's sequence", Harness.FireSequence(run, st, "control", g, Opts("control"), control));
            Cleanup(g);
            rep.Save();

            // ---- copies
            var edits = new Dictionary<string, Action<GameObject, J>>
            {
                ["A"] = null,
                ["B"] = (c, j) => GunEdits.NewLook(c, j, cube, plain),
                ["C"] = (c, j) => GunEdits.MoveTogether(c, j, 0.02f),
                ["D"] = (c, j) => GunEdits.DrawnTravel(c, j, 0.7f),
                ["E"] = (c, j) => GunEdits.MassAndBox(c, j, 1.5f),
            };
            var what = new Dictionary<string, string>
            {
                ["A"] = "no changes", ["B"] = "new look", ["C"] = "chamber, slide, barrel, muzzle, and well moved 2 cm", ["D"] = "drawn slide travel 70 %",
                ["E"] = "mass 150 %, one box collider",
            };
            foreach (var l in letters)
            {
                if (!defs.ContainsKey(l)) continue;
                run.Stage("copy " + l + " (" + what[l] + ")", 300f);
                var j = rep.Stage("copy " + l);
                j["what"] = what[l];
                yield return st.Co("copy " + l, CopyAndFire(run, st, "copy " + l, gdef, defs[l], pos, rot, edits[l], Opts("copy" + l), j));
                j["compare"] = Harness.Compare(run, "copy " + l, control, j);
                if (l == "E") GunEdits.RecoilNote(control, j);
                rep.Save();
            }

            // ---- Clear Everything, the same level again, and copy A once more
            run.Stage("Clear Everything and a level reload", 700f);
            var rj = rep.Stage("reload");
            run.ClearEverything();
            yield return Wait.Game(0.5f);
            yield return st.Co("reloading the level", Suites.Reload(run, rj));
            rj["contentInitsSeen"] = TubeGame.ContentInitCount;
            rj["defsApplied"] = Defs.Applies;
            if (defs.TryGetValue("A", out var defA))
            {
                CheckResolves(run, "A after the reload", defA);
                run.Stage("copy A after the reload", 300f);
                var aj = rep.Stage("copy A after the reload");
                place = Place.Now();
                pos = place.Front(0.9f);
                rot = place.Facing;
                var o = Opts("copyA_after_reload");
                o.SemiShots = 3;
                o.SlowShot = false;
                o.FireToDry = false;
                yield return st.Co("copy A after the reload", CopyAndFire(run, st, "copy A after the reload", gdef, defA, pos, rot, null, o, aj));
                var sum = aj["summary"] as J;
                run.Check("copy A after the reload fires 3 shots", sum != null && sum["fires"] is int n && n == 3, sum != null ? "fires " + sum["fires"] : "no summary");
            }
            rep.Save();
        }

        internal static void CheckResolves(SelfTestRun run, string label, ItemDef def)
        {
            ItemDef back = null;
            try { back = ExternalReference<ItemDef>.Create(def.RefId.RefId).GetAsset(); } catch (Exception) { }
            bool inDb = false;
            try { inDb = ItemDb.GetAllItems().Contains(def); } catch (Exception) { }
            run.Check(label + ": the mod's ItemDef resolves by its content ID and is in the item database", back == def && inDb, $"{def.RefId.RefId}: resolves {back == def}, in ItemDb {inDb}");
        }

        internal static void PlaceGun(GameObject g, Vector3 pos, Quaternion rot)
        {
            var rb = g.GetComponent<Rigidbody>();
            if (rb != null) { rb.isKinematic = true; rb.position = pos; rb.rotation = rot; }
            g.transform.SetPositionAndRotation(pos, rot);
            Physics.SyncTransforms();
        }

        internal static void Cleanup(GameObject gun)
        {
            if (Harness.LastMagazine != null) Suites.Remove(Harness.LastMagazine.gameObject);
            Harness.LastMagazine = null;
            Suites.Remove(gun);
        }

        /// <summary>a copy made by the procedure, its checks, the firing sequence, and the copy removed</summary>
        internal static IEnumerator CopyAndFire(SelfTestRun run, Steps st, string label, ItemDef template, ItemDef mod, Vector3 pos, Quaternion rot,
                                                Action<GameObject, J> edit, FireOptions o, J j)
        {
            var cj = j.Obj("copy");
            var go = Copier.Make(template, mod, pos, rot, cj, st, edit);
            run.Check(label + ": made by the procedure and switched on", go != null && go.activeInHierarchy, cj["error"] as string ?? (go != null ? go.name : "null"));
            if (go == null) yield break;
            PlaceGun(go, pos, rot);
            yield return Wait.Game(0.5f);
            var fb = go.GetComponent<FirearmBase>();
            var sor = go.GetComponent<SerializableObjectRoot>();
            ItemDef seen = null;
            st.Do(label + ": FirearmBase.itemDef", () => seen = fb != null ? fb.itemDef : null);
            run.Check(label + ": the gun reads the mod's ItemDef through its switched-off root", seen == mod && sor != null && !sor.enabled,
                      $"itemDef {(seen != null ? seen.RefId.RefId : "null")}, root enabled {(sor != null ? sor.enabled.ToString() : "none")}");
            run.Check(label + ": registered as a spawned item (handle, wrist menu list)", go.GetComponent<SpawnedFromReference>() != null && Copier.InSpawnedList(go),
                      $"SpawnedFromReference {go.GetComponent<SpawnedFromReference>() != null}, in Items._spawnedObjects {Copier.InSpawnedList(go)}");
            st.Do(label + ": storage definition", () =>
            {
                var s = go.GetComponent<Storable>();
                cj["storableDef"] = s != null ? (object)(R.Prop(typeof(Storable), "Def")?.GetValue(s) != null) : "no Storable";
            });
            yield return st.Co(label + ": the sequence", Harness.FireSequence(run, st, label, go, o, j));
            Cleanup(go);
        }
    }

    internal static class RifleSuite
    {
        const string Gun = "M4A1", Mag = "Magazine_PM_30rd", Round = "Round_556x45mm_FMJ_M855";

        public static IEnumerator Run(SelfTestRun run)
        {
            var rep = new Report(run, "rifle_results.json");
            var st = new Steps(rep);
            run.Stage("definitions", 60f);
            var gdef = Suites.Need(run, Gun);
            var rdef = Suites.Need(run, Round);
            Suites.Need(run, Mag);
            if (gdef == null || rdef == null) { rep.Save(); yield break; }
            var defA = st.Do("the ItemDef of copy A", () => Defs.MakeItem(gdef, "ProtoM4_A", "Prototype M4A1 copy A", rep.Stage("definition A")), null);
            Defs.ApplyNowAndOnEveryInit();
            run.Check("the definitions are in the content tables and the item database is rebuilt", Defs.LastApplyError == null, Defs.LastApplyError ?? "ok");
            if (defA != null) GunSuite.CheckResolves(run, "A", defA);

            Place place = null;
            yield return Suites.LoadRange(run, rep, p => place = p);
            var pos = place.Front(1.0f);
            var rot = place.Facing;
            FireOptions Opts(string pic) => new FireOptions { MagazineId = Defs.Full(Mag), MagRound = rdef, Picture = pic, AutoBurstSeconds = 0.5f };

            run.Stage("control: the game's M4A1", 360f);
            var control = rep.Stage("control");
            GameObject g = null;
            yield return run.Spawn(Defs.Full(Gun), pos, x => g = x, 60f);
            if (g != null) GunSuite.PlaceGun(g, pos, rot);
            yield return Wait.Game(0.5f);
            yield return st.Co("the control's sequence", Harness.FireSequence(run, st, "control", g, Opts("control"), control));
            GunSuite.Cleanup(g);
            rep.Save();

            if (defA != null)
            {
                run.Stage("copy A (no changes)", 360f);
                var j = rep.Stage("copy A");
                yield return st.Co("copy A", GunSuite.CopyAndFire(run, st, "copy A", gdef, defA, pos, rot, null, Opts("copyA"), j));
                j["compare"] = Harness.Compare(run, "copy A", control, j);
                var ca = control["auto"] as J;
                var ma = j["auto"] as J;
                run.Check("copy A: the automatic burst matches the control's within 1 shot and 10 % of the rate",
                          ca != null && ma != null && ca["shots"] is int cs && ma["shots"] is int ms && System.Math.Abs(cs - ms) <= 1 &&
                          ca["rpm"] is float cr && ma["rpm"] is float mr && cr > 0f && Mathf.Abs(mr - cr) / cr <= 0.1f,
                          $"control {ca?["shots"]} shots {ca?["rpm"]} rpm, copy {ma?["shots"]} shots {ma?["rpm"]} rpm");
                rep.Save();
            }
        }
    }

    /// <summary>the changes made to an inactive gun copy for copies B to E</summary>
    internal static class GunEdits
    {
        static Transform T(Component c) => c != null ? c.transform : null;

        /// <summary>copy B: the slide's and the frame's renderers drawn as boxes of their meshes' bounds, in a plain material</summary>
        public static void NewLook(GameObject copy, J ej, Mesh cube, Material mat)
        {
            var slf = copy.GetComponent<SelfLoadingFirearm>();
            var bolt = slf.GetCyclicBolt(0);
            var slide = bolt?.AnimTransform?.Transform;
            var parts = Parts.Referenced(copy);
            ej["slideTransform"] = Paths.Of(slide, copy.transform);
            ej["referencedParts"] = parts.Count;
            ej["material"] = mat != null ? mat.name + " / " + (mat.shader != null ? mat.shader.name : "?") : "none: boxes keep no material";
            var slideList = ej.Arr("slide");
            var frameList = ej.Arr("frame");
            var kept = ej.Arr("keptAsTheTemplate");
            foreach (var r in copy.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (r == null || !r.enabled) continue;
                var owner = Parts.Owner(r.transform, copy.transform, parts);
                string path = Paths.Of(r.transform, copy.transform);
                if (slide != null && owner == slide) { Parts.BoxOver(r, cube, mat); slideList.Add(path); }
                else if (owner == null) { Parts.BoxOver(r, cube, mat); frameList.Add(path); }
                else kept.Add(path + "  (part " + Paths.Of(owner, copy.transform) + ")");
            }
            ej["skinned"] = copy.GetComponentsInChildren<SkinnedMeshRenderer>(true).Select(s => (object)Paths.Of(s.transform, copy.transform)).ToList();
            ej["lodGroups"] = copy.GetComponentsInChildren<LODGroup>(true).Select(s => (object)Paths.Of(s.transform, copy.transform)).ToList();
        }

        /// <summary>copy C: chamber, slide, bolt head, moving barrel, muzzle and its mount, magazine well and its triggers moved together along the bore</summary>
        public static void MoveTogether(GameObject copy, J ej, float meters)
        {
            var root = copy.transform;
            var slf = copy.GetComponent<SelfLoadingFirearm>();
            var bolt = slf.GetCyclicBolt(0);
            var barrel = slf.GetBarrel(0);
            var dir = barrel.muzzle.forward;
            ej["directionInRoot"] = Json.V(root.InverseTransformDirection(dir));
            var named = new List<(string role, Transform t)>
            {
                ("chamber", barrel.chamber != null ? barrel.chamber.transform : null),
                ("slide", bolt?.AnimTransform?.Transform),
                ("bolt head", bolt?.BoltAnimTransform?.Transform),
                ("muzzle", barrel.muzzle),
                ("muzzle mount", T(barrel.muzzleAttachmentMount)),
                ("magazine well", T(slf.GetMagazineWell(0))),
            };
            var bats = bolt?.BarrelAnimTransforms ?? new CyclicBolt.AnimationTransform[0];
            for (int i = 0; i < bats.Length; i++) named.Add(("moving barrel " + i, bats[i]?.Transform));
            foreach (var trg in copy.GetComponentsInChildren<MagazineWellTrigger>(true)) named.Add(("well trigger", trg.transform));
            foreach (var rel in copy.GetComponentsInChildren<MagazineRelease>(true)) named.Add(("magazine release", rel.transform));
            var top = Parts.Topmost(named.Select(n => n.t));
            var moved = ej.Arr("moved");
            foreach (var t in top)
            {
                var before = root.InverseTransformPoint(t.position);
                t.position += dir * meters;
                moved.Add(new J
                {
                    ["path"] = Paths.Of(t, root),
                    ["roles"] = string.Join(", ", named.Where(n => n.t == t).Select(n => n.role)),
                    ["beforeMm"] = Json.Mm(before), ["afterMm"] = Json.Mm(root.InverseTransformPoint(t.position)),
                });
            }
            ej["movedWithTheirParent"] = named.Where(n => n.t != null && !top.Contains(n.t)).Select(n => (object)(n.role + " " + Paths.Of(n.t, root))).ToList();
            ej["missing"] = named.Where(n => n.t == null).Select(n => (object)n.role).ToList();
            ej["ejectionPoint"] = "none: a case leaves from the breech's pose, made from the chamber and the bolt at start";
            ej["notMoved"] = "the bolt's LocalPoints (boltCenterOfMass, barrelCenterOfMass, springRecoilPoint) are in the gun's space and stay";
        }

        /// <summary>copy D: the slide drawn on a custom animation of another length; cycleLength (the physics) stays</summary>
        public static void DrawnTravel(GameObject copy, J ej, float factor)
        {
            var slf = copy.GetComponent<SelfLoadingFirearm>();
            var bolt = slf.GetCyclicBolt(0);
            var at = bolt.AnimTransform;
            float cl = bolt.CycleLengthMeters;
            ej["cycleLength"] = cl;
            ej["templateCustomAnimation"] = at.UseCustomAnimation;
            ej["templateFinalPose"] = Dumper.Value(at.FinalPose, copy.transform, 1, new HashSet<object>());
            ej["templateMiddlePoses"] = at.MiddlePoses != null ? at.MiddlePoses.Length : 0;
            if (at.UseCustomAnimation)
            {
                var fp = at.FinalPose;
                R.Set(at, "finalPose", new Pose(fp.position * factor, fp.rotation));
                var mids = (at.MiddlePoses ?? new CyclicBolt.AnimationTransform.TransformPose[0]).ToArray();
                for (int i = 0; i < mids.Length; i++) mids[i].position *= factor;
                R.Set(at, "middlePoses", mids);
                ej["how"] = "the template already draws a custom animation: its poses scaled by " + factor;
            }
            else
            {
                R.Set(at, "useCustomAnimation", true);
                R.Set(at, "middlePoses", new CyclicBolt.AnimationTransform.TransformPose[0]);
                R.Set(at, "finalPose", new Pose(new Vector3(0f, 0f, -cl * factor), Quaternion.identity));
                ej["how"] = "custom animation switched on: straight back along the parent's minus z, " + (cl * factor * 1000f).ToString("F1") + " mm";
            }
            ej["drawnTravelMm"] = cl * factor * 1000f;
            ej["finalPoseAfter"] = Dumper.Value(at.FinalPose, copy.transform, 1, new HashSet<object>());
        }

        /// <summary>copy E: 1.5 times the mass, the solid colliders switched off and one box around them</summary>
        public static void MassAndBox(GameObject copy, J ej, float factor)
        {
            var root = copy.transform;
            var vrb = copy.GetComponent<VirtualRigidbody>();
            float m = R.Get(vrb, "_mass", -1f);
            ej["virtualMassBefore"] = m;
            if (m > 0f) R.Set(vrb, "_mass", m * factor);
            bool ov = R.Get(vrb, "overrideItemMass", false);
            ej["overrideItemMass"] = ov;
            if (ov)
            {
                float im = R.Get(vrb, "itemMassOverride", 0f);
                ej["itemMassOverrideBefore"] = im;
                R.Set(vrb, "itemMassOverride", im * factor);
            }
            ej["overrideCenterOfMass"] = R.Get(vrb, "overrideCenterOfMass");
            var rb = copy.GetComponent<Rigidbody>();
            if (rb != null) { ej["rigidbodyMassBefore"] = rb.mass; rb.mass *= factor; }

            var solid = copy.GetComponentsInChildren<Collider>(true).Where(c => c.enabled && !c.isTrigger).ToList();
            ej["collidersOff"] = solid.Select(c => (object)(Paths.Of(c.transform, root) + " " + c.GetType().Name + " layer " + c.gameObject.layer)).ToList();
            if (solid.Count == 0) { ej["box"] = "no solid colliders"; return; }
            var b = Parts.Encapsulate(solid.SelectMany(c => Parts.ColliderCorners(c, root)));
            int layer = solid.GroupBy(c => c.gameObject.layer).OrderByDescending(gr => gr.Count()).First().Key;
            var surf = solid.Select(c => c.GetComponent<SurfaceMaterial>()).FirstOrDefault(s => s != null);
            foreach (var c in solid) c.enabled = false;
            var box = new GameObject("TemplateProto body box");
            box.layer = layer;
            box.transform.SetParent(root, false);
            box.transform.localPosition = b.center;
            box.transform.localRotation = Quaternion.identity;
            var bc = box.AddComponent<BoxCollider>();
            bc.size = b.size;
            if (surf != null)
            {
                var sm = box.AddComponent<SurfaceMaterial>();
                R.Set(sm, "_def", R.Get(surf, "_def"));
            }
            ej["box"] = new J { ["centerMm"] = Json.Mm(b.center), ["sizeMm"] = Json.Mm(b.size), ["layer"] = layer, ["surfaceFrom"] = surf != null ? Paths.Of(surf.transform, root) : null };
        }

        /// <summary>copy E's recoil against the control's: the same impulse on 1.5 times the mass</summary>
        public static void RecoilNote(J control, J copy)
        {
            var c = control?["summary"] as J;
            var m = copy?["summary"] as J;
            var cb = control?["body"] as J;
            var mb = copy?["body"] as J;
            if (c == null || m == null || cb == null || mb == null) return;
            float ci = c["recoilImpulseMean"] is float a ? a : 0f, mi = m["recoilImpulseMean"] is float b ? b : 0f;
            float cm = cb["virtualMass"] is float x ? x : 0f, mm = mb["virtualMass"] is float y ? y : 0f;
            copy["recoil"] = new J
            {
                ["impulseControl"] = ci, ["impulseCopy"] = mi, ["massControl"] = cm, ["massCopy"] = mm,
                ["velocityChangeControl"] = cm > 0f ? ci / cm : 0f, ["velocityChangeCopy"] = mm > 0f ? mi / mm : 0f,
                ["note"] = "impulse / mass: the gun's speed from one shot if nothing held it (the test holds it kinematic)",
            };
        }
    }
}
