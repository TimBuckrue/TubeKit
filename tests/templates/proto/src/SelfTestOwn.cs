// The second step: definitions of the mod's own. Suites "caliber" (a new caliber made from 9x19), "fit" (a new magazine
// fit made from the G-pistol fit), and "both" (a gun, a magazine, and a round that use a new caliber and a new fit
// together, as a mod with its own cartridge would). One routine runs all three, with what is new switched by two flags.
// Developer build only.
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
    /// <summary>holds a gun still without touching its action: its root's pose put back every physics step and frame</summary>
    internal sealed class Pin : MonoBehaviour
    {
        Vector3 pos;
        Quaternion rot;
        Rigidbody rb;
        public float MaxDrift, MaxTurn;

        public static Pin Hold(GameObject go)
        {
            var p = go.AddComponent<Pin>();
            p.pos = go.transform.position;
            p.rot = go.transform.rotation;
            p.rb = go.GetComponent<Rigidbody>();
            return p;
        }

        void FixedUpdate() => Put();
        void LateUpdate() => Put();

        void Put()
        {
            MaxDrift = Mathf.Max(MaxDrift, (transform.position - pos).magnitude);
            MaxTurn = Mathf.Max(MaxTurn, Quaternion.Angle(transform.rotation, rot));
            if (rb != null)
            {
                if (!rb.isKinematic) { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
                rb.position = pos;
                rb.rotation = rot;
            }
            transform.SetPositionAndRotation(pos, rot);
        }
    }

    /// <summary>definitions of the mod's own: a caliber, a magazine fit, a round of any caliber</summary>
    internal static class OwnKit
    {
        static GameObject holder;
        static readonly List<IObjectHandle> keep = new List<IObjectHandle>();

        public static ExternalReference<T> Ref<T>(ReferencableAsset a) where T : class, IReferencableAsset => ExternalReference<T>.Create(a.RefId.RefId);

        /// <summary>a caliber: a copy of the template's (it holds no references and has no OnEnable), its own ID and name</summary>
        public static RoundTypeDef MakeCaliber(RoundTypeDef template, string id, string name, J j)
        {
            var c = UnityEngine.Object.Instantiate(template);
            string cid = TemplateProto.Mod.ContentId("RoundType", id);
            c.name = "TemplateProto caliber " + id;
            c.hideFlags = HideFlags.DontUnloadUnusedAsset;
            c.RefId = ExternalReference.Create(cid);
            R.Set(c, "_displayName", name);
            Defs.Register(c, typeof(RoundTypeDef), cid);
            j["id"] = cid;
            j["template"] = template.RefId.RefId;
            j["fields"] = Dumper.Fields(c, null);
            return c;
        }

        /// <summary>a magazine fit: a copy of the template's container type, its own ID and name</summary>
        public static RoundContainerTypeDef MakeFit(RoundContainerTypeDef template, string id, string name, J j)
        {
            var c = UnityEngine.Object.Instantiate(template);
            string cid = TemplateProto.Mod.ContentId("RoundContainerType", id);
            c.name = "TemplateProto fit " + id;
            c.hideFlags = HideFlags.DontUnloadUnusedAsset;
            c.RefId = ExternalReference.Create(cid);
            R.Set(c, "_displayName", name);
            Defs.Register(c, typeof(RoundContainerTypeDef), cid);
            j["id"] = cid;
            j["template"] = template.RefId.RefId;
            j["fields"] = Dumper.Fields(c, null);
            return c;
        }

        /// <summary>a round as the round suite makes one (prefab copy kept for the session, a prefab entry, a fresh ItemDef), of the given caliber or the template's</summary>
        public static ItemDef MakeRound(ItemDef template, string id, string name, RoundTypeDef caliber, J j, bool listed)
        {
            var handle = template.Prefab.GetHandle();
            if (handle.Object == null) throw new InvalidOperationException("the template round's prefab did not load");
            keep.Add(handle);
            if (holder == null)
            {
                holder = new GameObject("TemplateProto own round prefabs");
                holder.SetActive(false);
                UnityEngine.Object.DontDestroyOnLoad(holder);
            }
            var copy = UnityEngine.Object.Instantiate(handle.Object, holder.transform, false);
            copy.name = handle.Object.name + " (TemplateProto " + id + ")";
            string contentId = TemplateProto.Mod.ContentId("Item", id);
            var round = copy.GetComponent<Round>();
            if (round == null) throw new InvalidOperationException("the template round has no Round component");
            round.itemDef = ExternalReference<ItemDef>.Create(contentId);
            var sor = copy.GetComponent<SerializableObjectRoot>();
            if (sor != null) R.Set(sor, "_itemDef", ExternalReference<ItemDef>.Create(contentId));
            string guid = "tubekit-templateproto-" + id.ToLowerInvariant();
            Defs.RegisterPrefab(guid, copy, copy.name);
            var def = Defs.MakeItem(template, id, name, j, d =>
            {
                R.Set(d, "_prefab", Defs.PrefabRef(guid));
                var rd = d.GetProperty<ItemRoundDef>();
                R.Set(rd, "_displayName", name);
                if (caliber != null) R.Set(rd, "_parentType", Ref<RoundTypeDef>(caliber));
            });
            if (listed) Unhide(def);
            j["prefabGuid"] = guid;
            j["caliber"] = caliber != null ? caliber.RefId.RefId : "the template's";
            return def;
        }

        public static void Unhide(ItemDef d)
        {
            if (d != null && d.TryGetProperty<ItemSpawnerDef>(out var sp)) R.Set(sp, "_isHidden", false);
        }

        /// <summary>every serialized reference of type T on the object's game components, as "Component.field.path = id"</summary>
        public static List<object> ScanRefs<T>(GameObject go) where T : class, IReferencableAsset
        {
            var list = new List<object>();
            var seen = new HashSet<object>(RefEq<object>.I);
            foreach (var mb in go.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (mb == null || !(mb.GetType().Namespace ?? "").StartsWith("Footlong")) continue;
                string at = mb.GetType().Name + " @ " + Paths.Of(mb.transform, go.transform);
                foreach (var f in Dumper.SerializedFieldsOf(mb.GetType()))
                {
                    object v;
                    try { v = f.GetValue(mb); } catch (Exception) { continue; }
                    Walk<T>(v, at + " ." + f.Name, list, seen, 1);
                }
            }
            return list;
        }

        static void Walk<T>(object o, string path, List<object> list, HashSet<object> seen, int depth) where T : class, IReferencableAsset
        {
            if (o == null || depth > 7 || list.Count > 200) return;
            if (o is ExternalReference<T> er) { list.Add(path + " = " + (er.RefId ?? "(empty)")); return; }
            if (o is UnityEngine.Object || o is string) return;
            var t = o.GetType();
            if (t.IsPrimitive || t.IsEnum) return;
            if (o is IList l)
            {
                for (int i = 0; i < l.Count; i++) Walk<T>(l[i], path + "[" + i + "]", list, seen, depth + 1);
                return;
            }
            if (!t.IsValueType) { if (seen.Contains(o)) return; seen.Add(o); }
            if (!(t.IsSerializable || (t.Namespace ?? "").StartsWith("Footlong"))) return;
            foreach (var f in Dumper.SerializedFieldsOf(t))
            {
                object v;
                try { v = f.GetValue(o); } catch (Exception) { continue; }
                Walk<T>(v, path + "." + f.Name, list, seen, depth + 1);
            }
        }

        public static List<string> Ids<T>(IEnumerable<T> xs) where T : ItemDefProperty => xs.Select(x => x != null && x.Item != null ? x.Item.RefId.RefId : "(null)").ToList();
    }

    internal static class OwnSuite
    {
        const string GunId = "G17Gen3", MagId = "GPistol_9mm_17rd_Magazine", RoundId = "Round_9x19mm_FMJ_115gr";

        public static IEnumerator Caliber(SelfTestRun run) => Run(run, "caliber", true, false);
        public static IEnumerator Fit(SelfTestRun run) => Run(run, "fit", false, true);
        public static IEnumerator Both(SelfTestRun run) => Run(run, "both", true, true);

        sealed class World
        {
            public ItemDef GameGun, GameMag, GameRound, Gun, Mag, Round;
            public RoundTypeDef GameCal, Cal;
            public RoundContainerTypeDef GameFit, Fit;
            public bool OwnCal, OwnFit;
        }

        static IEnumerator Run(SelfTestRun run, string suite, bool ownCal, bool ownFit)
        {
            var rep = new Report(run, suite + "_results.json");
            var st = new Steps(rep);
            var w = new World { OwnCal = ownCal, OwnFit = ownFit };

            // ---- definitions, all registered before the one rebuild
            run.Stage("definitions", 90f);
            w.GameGun = Suites.Need(run, GunId);
            w.GameMag = Suites.Need(run, MagId);
            w.GameRound = Suites.Need(run, RoundId);
            if (w.GameGun == null || w.GameMag == null || w.GameRound == null) { rep.Save(); yield break; }
            w.GameCal = w.GameRound.GetProperty<ItemRoundDef>().ParentType;
            w.GameFit = w.GameMag.GetProperty<ItemRoundContainerDef>().Type;
            var dj = rep.Stage("definitions");
            dj["gameCaliber"] = w.GameCal != null ? w.GameCal.RefId.RefId : null;
            dj["gameFit"] = w.GameFit != null ? w.GameFit.RefId.RefId : null;
            var learned = dj.Arr("placesThatLearned");
            if (ownCal)
            {
                w.Cal = st.Do("the caliber", () => OwnKit.MakeCaliber(w.GameCal, "ProtoCal_" + suite, "Prototype 9 mm (" + suite + ")", dj.Obj("caliber")), null);
                learned.Add("ContentLoadManager tables: RoundTypeDef list and the ID table (the caliber)");
                w.Round = st.Do("the round", () => OwnKit.MakeRound(w.GameRound, "ProtoRound_" + suite, "Prototype round (" + suite + ")", w.Cal, dj.Obj("round"), true), null);
                learned.Add("ItemRoundDef._parentType of the new round");
            }
            if (ownFit)
            {
                w.Fit = st.Do("the fit", () => OwnKit.MakeFit(w.GameFit, "ProtoFit_" + suite, "Prototype G-pistol fit (" + suite + ")", dj.Obj("fit")), null);
                learned.Add("ContentLoadManager tables: RoundContainerTypeDef list and the ID table (the fit)");
            }
            var cal = w.Cal ?? w.GameCal;
            var fit = w.Fit ?? w.GameFit;
            var round = w.Round ?? w.GameRound;
            if ((ownCal && (w.Cal == null || w.Round == null)) || (ownFit && w.Fit == null)) { rep.Save(); yield break; }
            w.Mag = st.Do("the magazine's ItemDef", () => Defs.MakeItem(w.GameMag, "ProtoMag_" + suite, "Prototype magazine (" + suite + ")", dj.Obj("magazine"), d =>
            {
                var c = d.GetProperty<ItemRoundContainerDef>();
                if (ownCal)
                {
                    R.Set(c, "_compatibleRoundTypes", new[] { OwnKit.Ref<RoundTypeDef>(cal) });
                    R.Set(c, "_defaultRound", OwnKit.Ref<ItemDef>(round));
                }
                if (ownFit) R.Set(c, "_type", OwnKit.Ref<RoundContainerTypeDef>(fit));
                if (d.TryGetProperty<ItemLootDef>(out var l)) R.Set(l, "_incidence", 0f);
            }), null);
            w.Gun = st.Do("the gun's ItemDef", () => Defs.MakeItem(w.GameGun, "ProtoGun_" + suite, "Prototype G17 (" + suite + ")", dj.Obj("gun"), d =>
            {
                var f = d.GetProperty<ItemFirearmDef>();
                if (ownCal)
                {
                    R.Set(f, "_roundTypes", new[] { OwnKit.Ref<RoundTypeDef>(cal) });
                    R.Set(f, "_defaultRounds", new[] { OwnKit.Ref<ItemDef>(round) });
                }
                if (ownFit) R.Set(f, "_compatibleContainers", new[] { OwnKit.Ref<RoundContainerTypeDef>(fit) });
            }), null);
            if (ownCal)
            {
                learned.Add("ItemRoundContainerDef._compatibleRoundTypes and _defaultRound of the new magazine");
                learned.Add("ItemFirearmDef._roundTypes and _defaultRounds of the new gun");
                learned.Add("Magazine.RoundContainers[].CompatibleRoundTypes on the magazine copy (before it wakes)");
                learned.Add("Chamber.compatibleRoundTypes of every barrel on the gun copy (before it wakes: Chamber.Init and the bore read it)");
            }
            if (ownFit)
            {
                learned.Add("ItemRoundContainerDef._type of the new magazine");
                learned.Add("ItemFirearmDef._compatibleContainers of the new gun");
                learned.Add("Magazine._containerType on the magazine copy (before it wakes)");
                learned.Add("MagazineWell._compatibleContainerTypes of every well on the gun copy (before it wakes)");
            }
            learned.Add("ItemDb.RegenerateDb after everything is in the tables");
            OwnKit.Unhide(w.Mag);
            OwnKit.Unhide(w.Gun);
            if (w.Mag == null || w.Gun == null) { rep.Save(); yield break; }
            Defs.ApplyNowAndOnEveryInit();
            run.Check("the own definitions are registered and the item database is rebuilt without an error", Defs.LastApplyError == null, Defs.LastApplyError ?? "ok");
            rep.Save();

            Place place = null;
            yield return Suites.LoadRange(run, rep, p => place = p);
            var pos = place.Front(0.9f);
            var rot = place.Facing;

            run.Stage("the item database", 60f);
            st.Do("the links", () => Links(run, w, rep.Stage("database"), ""));
            rep.Save();

            run.Stage("refusals", 300f);
            yield return st.Co("refusals", Refusals(run, st, w, place, rep.Stage("refusals")));
            rep.Save();

            run.Stage("control: the game's G17Gen3 and its magazine", 300f);
            var control = rep.Stage("control");
            GameObject g = null;
            yield return run.Spawn(Defs.Full(GunId), pos, x => g = x, 60f);
            if (g != null) GunSuite.PlaceGun(g, pos, rot);
            yield return Wait.Game(0.5f);
            yield return st.Co("the control", Harness.FireSequence(run, st, "control", g, new FireOptions { MagazineId = Defs.Full(MagId), MagRound = w.GameRound, SlowShot = false, Pin = true, Picture = "control" }, control));
            GunSuite.Cleanup(g);
            rep.Save();

            run.Stage("the new gun with the new magazine", 360f);
            var fj = rep.Stage("own");
            yield return st.Co("the own gun", FireOwn(run, st, w, pos, rot, fj, place, true));
            Judge(run, "own", control, fj);
            rep.Save();

            run.Stage("Clear Everything and a level reload", 700f);
            run.ClearEverything();
            yield return Wait.Game(0.5f);
            yield return st.Co("reloading the level", Suites.Reload(run, rep.Stage("reload")));
            place = Place.Now();
            pos = place.Front(0.9f);
            rot = place.Facing;
            run.Stage("after the reload", 420f);
            st.Do("the links after the reload", () => Links(run, w, rep.Stage("database after the reload"), " after the reload"));
            yield return st.Co("refusals after the reload", Refusals(run, st, w, place, rep.Stage("refusals after the reload")));
            var aj = rep.Stage("own after the reload");
            yield return st.Co("the own gun after the reload", FireOwn(run, st, w, pos, rot, aj, place, false));
            var sum = (aj["fired"] as J)?["summary"] as J;
            run.Check("after the reload: the new gun fires the new magazine to the end and holds open", sum != null && sum["fires"] is int n && n >= 18 && Equals(sum["holdOpen"], true),
                      $"fires {sum?["fires"]}, hold-open {sum?["holdOpen"]}");
            rep.Save();
        }

        static bool Has<T>(IEnumerable<T> xs, ItemDef d) where T : ItemDefProperty => d != null && xs != null && xs.Any(x => x != null && x.Item == d);

        /// <summary>the item database in both directions, and the VendO's related items</summary>
        static void Links(SelfTestRun run, World w, J j, string after)
        {
            var cal = w.Cal ?? w.GameCal;
            var fit = w.Fit ?? w.GameFit;
            var round = w.Round ?? w.GameRound;
            var rounds = ItemDb.GetRoundTypeRounds(cal);
            var calMags = ItemDb.GetRoundTypeContainers(cal);
            var calGuns = ItemDb.GetRoundTypeFirearms(cal);
            var fitMags = ItemDb.GetRoundContainerTypeContainers(fit);
            var fitGuns = ItemDb.GetContainerTypeFirearms(fit);
            j["caliber"] = cal.RefId.RefId;
            j["fit"] = fit.RefId.RefId;
            j["caliberLoads"] = OwnKit.Ids(rounds);
            j["caliberMagazines"] = OwnKit.Ids(calMags);
            j["caliberGuns"] = OwnKit.Ids(calGuns);
            j["fitMagazines"] = OwnKit.Ids(fitMags);
            j["fitGuns"] = OwnKit.Ids(fitGuns);
            run.Check("database" + after + ": the caliber lists the round, the magazine, and the gun", Has(rounds, round) && Has(calMags, w.Mag) && Has(calGuns, w.Gun),
                      $"round {Has(rounds, round)}, magazine {Has(calMags, w.Mag)}, gun {Has(calGuns, w.Gun)}");
            run.Check("database" + after + ": the fit lists the magazine and the gun", Has(fitMags, w.Mag) && Has(fitGuns, w.Gun), $"magazine {Has(fitMags, w.Mag)}, gun {Has(fitGuns, w.Gun)}");

            var gf = w.Gun.GetProperty<ItemFirearmDef>();
            var mc = w.Mag.GetProperty<ItemRoundContainerDef>();
            var rd = round.GetProperty<ItemRoundDef>();
            var gunCals = ((ExternalReference<RoundTypeDef>[])R.Get(gf, "_roundTypes") ?? new ExternalReference<RoundTypeDef>[0]).Select(x => x.GetAsset()).ToList();
            var gunFits = ((ExternalReference<RoundContainerTypeDef>[])R.Get(gf, "_compatibleContainers") ?? new ExternalReference<RoundContainerTypeDef>[0]).Select(x => x.GetAsset()).ToList();
            j["gunCalibers"] = gunCals.Select(x => (object)(x != null ? x.RefId.RefId : "(unresolved)")).ToList();
            j["gunFits"] = gunFits.Select(x => (object)(x != null ? x.RefId.RefId : "(unresolved)")).ToList();
            j["magazineFit"] = mc.Type != null ? mc.Type.RefId.RefId : "(unresolved)";
            j["magazineCalibers"] = mc.CompatibleRoundTypes.Select(x => (object)(x != null ? x.RefId.RefId : "(unresolved)")).ToList();
            j["roundCaliber"] = rd.ParentType != null ? rd.ParentType.RefId.RefId : "(unresolved)";
            run.Check("database" + after + ": the definitions name the caliber and the fit back", gunCals.Contains(cal) && gunFits.Contains(fit) && mc.Type == fit && mc.CompatibleRoundTypes.Contains(cal) && rd.ParentType == cal,
                      $"gun calibers {string.Join(",", (List<object>)j["gunCalibers"])}, gun fits {string.Join(",", (List<object>)j["gunFits"])}, magazine {j["magazineFit"]}, round {j["roundCaliber"]}");
            if (w.OwnCal)
            {
                bool apart = !Has(ItemDb.GetRoundTypeRounds(w.GameCal), round) && !Has(ItemDb.GetRoundTypeContainers(w.GameCal), w.Mag) && !Has(ItemDb.GetRoundTypeFirearms(w.GameCal), w.Gun);
                run.Check("database" + after + ": nothing of the new caliber is listed under 9x19", apart, apart ? "apart" : "listed under 9x19");
            }
            if (w.OwnFit)
            {
                bool apart = !Has(ItemDb.GetRoundContainerTypeContainers(w.GameFit), w.Mag) && !Has(ItemDb.GetContainerTypeFirearms(w.GameFit), w.Gun);
                run.Check("database" + after + ": nothing of the new fit is listed under the G-pistol fit", apart, apart ? "apart" : "listed under the game's fit");
            }
            // the VendO's related items, computed the way the VendO page does
            try
            {
                var gunRel = Footlong.VendOS.Extensions.GetAllRelatedItems(w.Gun, w.Gun.GetProperty<ItemSpawnerDef>());
                var magRel = Footlong.VendOS.Extensions.GetAllRelatedItems(w.Mag, w.Mag.GetProperty<ItemSpawnerDef>());
                j["gunRelated"] = gunRel.Select(x => (object)(x != null ? x.RefId.RefId : "(null)")).ToList();
                j["magazineRelated"] = magRel.Select(x => (object)(x != null ? x.RefId.RefId : "(null)")).ToList();
                run.Check("VendO" + after + ": the gun's related items hold the magazine and the round", gunRel.Contains(w.Mag) && gunRel.Contains(round), $"{gunRel.Count} related");
                run.Check("VendO" + after + ": the magazine's related items hold the gun", magRel.Contains(w.Gun), $"{magRel.Count} related");
            }
            catch (Exception e) { j["relatedError"] = e.GetType().Name + ": " + e.Message; run.Check("VendO" + after + ": related items read", false, (string)j["relatedError"]); }
            try
            {
                j["gunMetadata"] = Footlong.VendOS.Extensions.GetMetadata(w.Gun, null).Select(x => (object)(x.Item1 + ": " + x.Item2)).ToList();
                j["magazineMetadata"] = Footlong.VendOS.Extensions.GetMetadata(w.Mag, null).Select(x => (object)(x.Item1 + ": " + x.Item2)).ToList();
                j["roundMetadata"] = Footlong.VendOS.Extensions.GetMetadata(round, null).Select(x => (object)(x.Item1 + ": " + x.Item2)).ToList();
            }
            catch (Exception e) { j["metadataError"] = e.GetType().Name + ": " + e.Message; }
        }

        /// <summary>a magazine copy and a gun copy made with the own caliber and fit</summary>
        static GameObject MakeMag(Steps st, World w, Vector3 pos, Quaternion rot, J j)
        {
            var cal = w.Cal ?? w.GameCal;
            var fit = w.Fit ?? w.GameFit;
            var go = Copier.Make(w.GameMag, w.Mag, pos, rot, j, st, (copy, ej) =>
            {
                var m = copy.GetComponent<Magazine>();
                ej["callersBefore"] = OwnKit.ScanRefs<RoundTypeDef>(copy);
                if (w.OwnCal) foreach (var rc in m.RoundContainers) rc.CompatibleRoundTypes = new[] { OwnKit.Ref<RoundTypeDef>(cal) };
                R.Set(m, "_containerType", fit);
                ej["calibersAfter"] = OwnKit.ScanRefs<RoundTypeDef>(copy);
                ej["fitsAfter"] = OwnKit.ScanRefs<RoundContainerTypeDef>(copy);
            });
            var rb = go != null ? go.GetComponent<Rigidbody>() : null;
            if (rb != null) rb.isKinematic = true;
            return go;
        }

        static GameObject MakeGun(Steps st, World w, Vector3 pos, Quaternion rot, J j)
        {
            var cal = w.Cal ?? w.GameCal;
            var fit = w.Fit ?? w.GameFit;
            var go = Copier.Make(w.GameGun, w.Gun, pos, rot, j, st, (copy, ej) =>
            {
                var slf = copy.GetComponent<SelfLoadingFirearm>();
                ej["calibersBefore"] = OwnKit.ScanRefs<RoundTypeDef>(copy);
                ej["fitsBefore"] = OwnKit.ScanRefs<RoundContainerTypeDef>(copy);
                if (w.OwnCal) foreach (var b in slf.GetBarrels()) if (b.chamber != null) b.chamber.compatibleRoundTypes = new[] { OwnKit.Ref<RoundTypeDef>(cal) };
                if (w.OwnFit) foreach (var well in slf.GetMagazineWells()) if (well != null) R.Set(well, "_compatibleContainerTypes", new[] { OwnKit.Ref<RoundContainerTypeDef>(fit) });
                ej["calibersAfter"] = OwnKit.ScanRefs<RoundTypeDef>(copy);
                ej["fitsAfter"] = OwnKit.ScanRefs<RoundContainerTypeDef>(copy);
            });
            if (go != null) GunSuite.PlaceGun(go, pos, rot);
            return go;
        }

        /// <summary>a magazine offered to a well where it should be refused: placed at the well and inserted; taken out again if it went in</summary>
        static bool TryInsert(Steps st, SelfLoadingFirearm gun, Magazine mag, string label)
        {
            var well = gun.GetMagazineWell(0);
            bool ok = st.Do(label, () =>
            {
                mag.transform.SetPositionAndRotation(well.transform.position, well.transform.rotation);
                Physics.SyncTransforms();
                return well.TryInsertMagazine(mag, 1f, true);
            }, false);
            if (ok)
            {
                st.Do(label + ": taking it out", () =>
                {
                    R.Method(typeof(MagazineWell), "UnlockMagazine")?.Invoke(well, null);
                    well.RemoveMagazine(false, false, false);
                });
            }
            return ok;
        }

        static IEnumerator Refusals(SelfTestRun run, Steps st, World w, Place place, J j)
        {
            var round = w.Round ?? w.GameRound;
            GameObject gg = null, gm = null;
            yield return run.Spawn(Defs.Full(GunId), place.Front(0.9f, -0.35f), x => gg = x, 60f);
            yield return run.Spawn(Defs.Full(MagId), place.Front(0.7f, -0.35f, -0.4f), x => gm = x, 60f);
            if (gg != null) GunSuite.PlaceGun(gg, place.Front(0.9f, -0.35f), place.Facing);
            var ng = MakeGun(st, w, place.Front(0.9f, 0.35f), place.Facing, j.Obj("gunCopy"));
            var nm = MakeMag(st, w, place.Front(0.7f, 0.35f, -0.4f), place.Facing, j.Obj("magazineCopy"));
            yield return Wait.Game(0.5f);
            var gameGun = gg != null ? gg.GetComponent<SelfLoadingFirearm>() : null;
            var gameMag = gm != null ? gm.GetComponent<Magazine>() : null;
            var newGun = ng != null ? ng.GetComponent<SelfLoadingFirearm>() : null;
            var newMag = nm != null ? nm.GetComponent<Magazine>() : null;
            if (!run.Check("refusals: the game's gun and magazine and the copies are there", gameGun != null && gameMag != null && newGun != null && newMag != null,
                           $"game gun {gameGun != null}, game magazine {gameMag != null}, new gun {newGun != null}, new magazine {newMag != null}"))
            {
                Suites.Remove(gg); Suites.Remove(gm); Suites.Remove(ng); Suites.Remove(nm);
                yield break;
            }
            var gr = gm.GetComponent<Rigidbody>();
            if (gr != null) gr.isKinematic = true;
            if (w.OwnCal)
            {
                var r9 = new RoundData(w.GameRound);
                var rn = new RoundData(round);
                bool magRefuses9 = !st.Do("new magazine LoadWithRound(9x19)", () => newMag.LoadWithRound(w.GameRound, 1), true);
                bool chamberRefuses9 = !st.Do("new chamber CanLoadRound(9x19)", () => newGun.GetBarrel(0).chamber.CanLoadRound(r9), true);
                bool gameMagRefuses = !st.Do("game magazine LoadWithRound(new)", () => gameMag.LoadWithRound(round, 1), true);
                bool gameChamberRefuses = !st.Do("game chamber CanLoadRound(new)", () => gameGun.GetBarrel(0).chamber.CanLoadRound(rn), true);
                bool chamberTakes = st.Do("new chamber CanLoadRound(new)", () => newGun.GetBarrel(0).chamber.CanLoadRound(rn), false);
                bool magTakes = st.Do("new magazine LoadWithRound(new)", () => newMag.LoadWithRound(round, -1), false);
                j["caliber"] = new J
                {
                    ["newMagazineRefuses9x19"] = magRefuses9, ["newChamberRefuses9x19"] = chamberRefuses9, ["gameMagazineRefusesNew"] = gameMagRefuses,
                    ["gameChamberRefusesNew"] = gameChamberRefuses, ["newChamberTakesNew"] = chamberTakes, ["newMagazineTakesNew"] = magTakes, ["newMagazineCount"] = newMag.RoundCount(),
                    ["newGunBoreMm"] = newGun.GetBarrel(0).BoreDiameterMillimeters, ["gameGunBoreMm"] = gameGun.GetBarrel(0).BoreDiameterMillimeters,
                };
                run.Check("caliber: the game's 9x19 is refused by the new magazine and the new chamber", magRefuses9 && chamberRefuses9, $"magazine {magRefuses9}, chamber {chamberRefuses9}");
                run.Check("caliber: the new round is refused by the game's magazine and chamber", gameMagRefuses && gameChamberRefuses, $"magazine {gameMagRefuses}, chamber {gameChamberRefuses}");
                run.Check("caliber: the new round loads the new magazine and fits the new chamber", magTakes && chamberTakes && newMag.RoundCount() > 0, $"magazine {magTakes} ({newMag.RoundCount()}), chamber {chamberTakes}");
            }
            if (w.OwnFit)
            {
                var gameWell = gameGun.GetMagazineWell(0);
                var newWell = newGun.GetMagazineWell(0);
                bool newGunTypeRefuses = !newWell.CompatibleType(gameMag.ContainerType);
                bool gameGunTypeRefuses = !gameWell.CompatibleType(newMag.ContainerType);
                bool newGunTypeTakes = newWell.CompatibleType(newMag.ContainerType);
                bool newGunInsertRefuses = !TryInsert(st, newGun, gameMag, "the game's magazine into the new gun");
                yield return null;
                bool gameGunInsertRefuses = !TryInsert(st, gameGun, newMag, "the new magazine into the game's gun");
                yield return null;
                j["fit"] = new J
                {
                    ["newMagazineType"] = newMag.ContainerType != null ? newMag.ContainerType.RefId.RefId : null,
                    ["gameMagazineType"] = gameMag.ContainerType != null ? gameMag.ContainerType.RefId.RefId : null,
                    ["newWellRefusesGameType"] = newGunTypeRefuses, ["gameWellRefusesNewType"] = gameGunTypeRefuses, ["newWellTakesNewType"] = newGunTypeTakes,
                    ["newGunInsertRefused"] = newGunInsertRefuses, ["gameGunInsertRefused"] = gameGunInsertRefuses,
                };
                run.Check("fit: the game's magazine is refused by the new gun", newGunTypeRefuses && newGunInsertRefuses, $"type {newGunTypeRefuses}, insert {newGunInsertRefuses}");
                run.Check("fit: the new magazine is refused by the game's gun", gameGunTypeRefuses && gameGunInsertRefuses, $"type {gameGunTypeRefuses}, insert {gameGunInsertRefuses}");
                run.Check("fit: the new gun's well takes the new magazine's type", newGunTypeTakes, newGunTypeTakes.ToString());
            }
            Suites.Remove(gg); Suites.Remove(gm); Suites.Remove(ng); Suites.Remove(nm);
            yield return null;
        }

        static IEnumerator FireOwn(SelfTestRun run, Steps st, World w, Vector3 pos, Quaternion rot, J j, Place place, bool full)
        {
            var round = w.Round ?? w.GameRound;
            var gun = MakeGun(st, w, pos, rot, j.Obj("gunCopy"));
            var mag = MakeMag(st, w, place.Front(0.7f, 0.3f, -0.4f), rot, j.Obj("magazineCopy"));
            run.Check("the new gun and magazine are made" + (full ? "" : " after the reload"), gun != null && mag != null, $"gun {gun != null}, magazine {mag != null}");
            if (gun == null || mag == null) { Suites.Remove(gun); Suites.Remove(mag); yield break; }
            yield return Wait.Game(0.5f);
            var fj = j.Obj("fired");
            var o = new FireOptions { Magazine = mag, MagRound = round, MagCount = -1, SlowShot = false, Pin = true, Picture = full ? "own" : "own_after_reload", SemiShots = 5, FireToDry = true };
            yield return st.Co("the sequence", Harness.FireSequence(run, st, "own" + (full ? "" : " after the reload"), gun, o, fj));
            var magj = fj["magazine"] as J;
            run.Check("the new magazine seats and locks in the new gun" + (full ? "" : " after the reload"), magj != null && Equals(magj["locked"], true), magj != null ? "locked " + magj["locked"] : "no magazine");
            Harness.LastMagazine = null;
            GunSuite.Cleanup(gun);
            Suites.Remove(mag);
        }

        static void Judge(SelfTestRun run, string label, J control, J own)
        {
            var c = control["summary"] as J;
            var m = (own["fired"] as J)?["summary"] as J;
            float cs = c?["speedMean"] is float a ? a : 0f, ms = m?["speedMean"] is float b ? b : 0f;
            int cf = c?["fires"] is int x ? x : -1, mf = m?["fires"] is int y ? y : -2;
            run.Check(label + ": fires every round, as the control (17 + 1)", cf == mf && mf == 18, $"control {cf}, new {mf}");
            run.Check(label + ": the muzzle velocity is the control's within 3 %", cs > 0f && Mathf.Abs(ms - cs) / cs <= 0.03f, $"{cs:F1} / {ms:F1} m/s");
            run.Check(label + ": holds open on empty as the control", c != null && m != null && Equals(c["holdOpen"], m["holdOpen"]), $"control {c?["holdOpen"]}, new {m?["holdOpen"]}");
        }
    }
}
