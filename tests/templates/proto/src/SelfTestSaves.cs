// Suite "saves": what the game's own save writes when mod items are in the scene, and what loads back (design rule 5).
// It saves only through the game's calls (ObjectSerialization, VaultSystem) and only after it has checked that the
// game's data folder is the runner's private one (<output folder>\userdata, from -recomp-userdata). Otherwise it saves
// nothing and says why. Two passes: the game as it is, then with a patch that writes a mod round as its template's round
// wherever a holder saves its rounds. Each pass: save, read the file as text, load it back with the mod's IDs known, and
// load it back with them taken out of the content tables (as a game without the mod). Developer build only.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Footlong;
using Footlong.Content;
using Footlong.PortCompat;
using Footlong.Save;
using Footlong.Serialization;
using HarmonyLib;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using TubeKit;
using UnityEngine;

namespace TubeKitTemplateProto
{
    internal static class SavesSuite
    {
        const string GunId = "G17Gen3", MagId = "GPistol_9mm_17rd_Magazine", RoundId = "Round_9x19mm_FMJ_115gr";
        static readonly Dictionary<string, string> modToTemplate = new Dictionary<string, string>();
        static int rewrites;
        static string prefix;

        sealed class Scene
        {
            public GameObject GunA, MagA, MagB, GunC, MagC, LooseOn, LooseOff;
        }

        public static IEnumerator Run(SelfTestRun run)
        {
            var rep = new Report(run, "saves_results.json");
            var st = new Steps(rep);

            // ---- where the game writes: refuse to save anywhere but the runner's private folder
            run.Stage("where saves go", 30f);
            var wj = rep.Stage("where saves go");
            bool safe = false;
            st.Do("the save folder", () =>
            {
                string pdp = Path.GetFullPath(RecompPaths.PersistentDataPath).TrimEnd('\\', '/');
                string want = Path.GetFullPath(Path.Combine(run.OutputFolder ?? "", "userdata")).TrimEnd('\\', '/');
                string unity = Path.GetFullPath(Application.persistentDataPath).TrimEnd('\\', '/');
                var args = Environment.GetCommandLineArgs();
                int i = Array.FindIndex(args, a => string.Equals(a, RecompPaths.UserDataArg, StringComparison.OrdinalIgnoreCase));
                wj["persistentDataPath"] = pdp;
                wj["expected"] = want;
                wj["unityPersistentDataPath"] = unity;
                wj["redirected"] = RecompPaths.Redirected;
                wj["userDataArgument"] = i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
                wj["launcherVariableSet"] = !string.IsNullOrEmpty(Environment.GetEnvironmentVariable(RecompPaths.DataVariable));
                wj["vaultScenes"] = Path.Combine(pdp, "Vault/Scenes");
                safe = RecompPaths.Redirected && string.Equals(pdp, want, StringComparison.OrdinalIgnoreCase) && !string.Equals(pdp, unity, StringComparison.OrdinalIgnoreCase);
            });
            wj["safe"] = safe;
            run.Check("the game's data folder is the runner's private one (<output>\\userdata): saving is allowed", safe, $"{wj["persistentDataPath"]} (expected {wj["expected"]})");
            rep.Save();
            if (!safe) { run.Log("saves: nothing saved, the data folder is not the runner's private one"); yield break; }

            // ---- definitions: a mod round of 9x19, a magazine copy, a gun copy
            run.Stage("definitions", 60f);
            var gun = Suites.Need(run, GunId);
            var mag = Suites.Need(run, MagId);
            var r9 = Suites.Need(run, RoundId);
            if (gun == null || mag == null || r9 == null) { rep.Save(); yield break; }
            var dj = rep.Stage("definitions");
            var modRound = st.Do("the mod round", () => OwnKit.MakeRound(r9, "ProtoRound_Save", "Prototype round (saves)", null, dj.Obj("round"), false), null);
            var modMag = st.Do("the mod magazine", () => Defs.MakeItem(mag, "ProtoMag_Save", "Prototype magazine (saves)", dj.Obj("magazine")), null);
            var modGun = st.Do("the mod gun", () => Defs.MakeItem(gun, "ProtoGun_Save", "Prototype G17 (saves)", dj.Obj("gun")), null);
            if (modRound == null || modMag == null || modGun == null) { rep.Save(); yield break; }
            Defs.ApplyNowAndOnEveryInit();
            run.Check("the definitions are registered", Defs.LastApplyError == null, Defs.LastApplyError ?? "ok");
            modToTemplate[modRound.RefId.RefId] = r9.RefId.RefId;
            string sample = TemplateProto.Mod.ContentId("Item", "x");
            prefix = sample.Substring(0, sample.IndexOf('/', "extref://".Length) + 1);
            dj["modPrefix"] = prefix;
            dj["modIds"] = new List<object> { modRound.RefId.RefId, modMag.RefId.RefId, modGun.RefId.RefId };

            Place place = null;
            yield return Suites.LoadRange(run, rep, p => place = p);

            // ---- the holders the save code has, found by reading the game's types
            run.Stage("holders", 60f);
            var holders = st.Do("finding the holders", () => Holders(rep.Stage("holders")), new List<System.Reflection.MethodInfo>());

            var defs = (modRound, modMag, modGun, r9, gun, mag);
            foreach (var pass in new[] { "plain", "patched" })
            {
                Harmony h = null;
                if (pass == "patched")
                {
                    h = new Harmony("tubekit.test.templateproto.saves");
                    var pj = rep.Stage("the patch");
                    var list = pj.Arr("patched");
                    foreach (var m in holders)
                    {
                        try { h.Patch(m, postfix: new HarmonyMethod(typeof(SavesSuite), nameof(AfterSaveState))); list.Add(m.DeclaringType.FullName + "." + m.Name + ": ok"); }
                        catch (Exception e) { list.Add(m.DeclaringType.FullName + "." + m.Name + ": " + e.GetType().Name + ": " + e.Message); }
                    }
                    rewrites = 0;
                }
                run.Stage(pass + ": the objects", 300f);
                run.ClearEverything();
                yield return Wait.Game(0.5f);
                var scene = new Scene();
                yield return st.Co(pass + ": the objects", Build(run, st, place, scene, defs, rep.Stage(pass + ": the objects")));

                run.Stage(pass + ": saving", 120f);
                var sj = rep.Stage(pass + ": saved");
                st.Do(pass + ": the scene save", () => SaveScene(run, pass, sj.Obj("scene")));
                st.Do(pass + ": the vault saves", () =>
                {
                    foreach (var (name, go) in new[] { ("gunA", scene.GunA), ("magazineB", scene.MagB), ("modGunC", scene.GunC), ("looseRoundRootOn", scene.LooseOn), ("looseRoundRootOff", scene.LooseOff) })
                        SaveObject(run, pass, name, go, sj.Obj("vault " + name));
                });
                if (pass == "patched") sj["roundsRewrittenByThePatch"] = rewrites;
                var scj = sj["scene"] as J;
                if (scj != null)
                {
                    var mods = scj["modIds"] as J;
                    if (pass == "plain") run.Log("plain scene save: mod IDs " + Json.Write(mods).Trim());
                    else run.Check("patched: the scene save holds no mod round ID", mods != null && mods[modRound.RefId.RefId] == null, Json.Write(mods).Trim());
                }
                rep.Save();
                h?.UnpatchSelf();

                run.Stage(pass + ": loading with the mod", 180f);
                yield return st.Co(pass + ": loading with the mod", Restore(run, st, pass, true, defs, rep.Stage(pass + ": loaded with the mod")));
                rep.Save();
                run.Stage(pass + ": loading without the mod", 180f);
                yield return st.Co(pass + ": loading without the mod", Restore(run, st, pass, false, defs, rep.Stage(pass + ": loaded without the mod")));
                rep.Save();
            }
            run.ClearEverything();
            rep.Save();
        }

        // ------------------------------------------------------------------------------------------------ the holders
        static bool StateHasItemRef(Type t, int depth, HashSet<Type> seen)
        {
            if (t == null || depth > 4 || !seen.Add(t)) return false;
            if (t == typeof(ExternalReference) || t == typeof(ExternalReference<ItemDef>)) return true;
            if (t.IsArray) return StateHasItemRef(t.GetElementType(), depth + 1, seen);
            if (t.IsPrimitive || t.IsEnum || t == typeof(string) || typeof(UnityEngine.Object).IsAssignableFrom(t)) return false;
            if (t.IsGenericType && typeof(IList).IsAssignableFrom(t)) return t.GetGenericArguments().Any(a => StateHasItemRef(a, depth + 1, seen));
            foreach (var f in t.GetFields(R.All))
                if (!f.IsStatic && StateHasItemRef(f.FieldType, depth + 1, seen)) return true;
            return false;
        }

        /// <summary>every SaveState of the game whose saved state holds an item reference (rounds are saved by item ID)</summary>
        static List<System.Reflection.MethodInfo> Holders(J j)
        {
            var found = new List<System.Reflection.MethodInfo>();
            var rows = j.Arr("saveStateMethodsWithItemReferences");
            var asm = typeof(Magazine).Assembly;
            Type[] types;
            try { types = asm.GetTypes(); } catch (System.Reflection.ReflectionTypeLoadException e) { types = e.Types.Where(t => t != null).ToArray(); }
            foreach (var t in types)
            {
                if (t.IsInterface || t.ContainsGenericParameters) continue;
                foreach (var m in t.GetMethods(R.All | System.Reflection.BindingFlags.DeclaredOnly))
                {
                    if (m.Name != "SaveState" || m.IsAbstract || m.ReturnType == typeof(void)) continue;
                    var cands = new List<Type> { m.ReturnType };
                    cands.AddRange(t.GetNestedTypes(R.All).Where(n => n.Name == "SavedState" || typeof(SavedStateBase).IsAssignableFrom(n)));
                    if (!cands.Any(c => StateHasItemRef(c, 0, new HashSet<Type>()))) continue;
                    if (t == typeof(SerializableObjectRoot)) continue;
                    found.Add(m);
                    rows.Add(t.FullName + "." + m.Name + "(" + string.Join(", ", m.GetParameters().Select(p => p.ParameterType.Name)) + ") -> " + m.ReturnType.Name);
                }
            }
            j["note"] = "found by reflection over the game's own types: SaveState methods whose saved state can hold an ExternalReference to an item";
            return found;
        }

        /// <summary>the patch under test: a mod round written as its template's round in any saved state</summary>
        static void AfterSaveState(object __result)
        {
            try { Rewrite(__result, 0); } catch (Exception e) { TemplateProto.Mod.Log.Warning("saves patch: " + e.Message); }
        }

        static object Rewrite(object o, int depth)
        {
            if (o == null || depth > 5) return o;
            if (o is ExternalReference er)
                return er.RefId != null && modToTemplate.TryGetValue(er.RefId, out var t) ? Count(ExternalReference.Create(t)) : o;
            if (o is ExternalReference<ItemDef> eg)
                return eg.RefId != null && modToTemplate.TryGetValue(eg.RefId, out var t2) ? Count(ExternalReference<ItemDef>.Create(t2)) : o;
            var type = o.GetType();
            if (type.IsPrimitive || type.IsEnum || o is string || o is UnityEngine.Object || o is Delegate) return o;
            if (o is Array arr)
            {
                for (int i = 0; i < arr.Length; i++) arr.SetValue(Rewrite(arr.GetValue(i), depth + 1), i);
                return o;
            }
            if (o is IList list)
            {
                for (int i = 0; i < list.Count; i++) list[i] = Rewrite(list[i], depth + 1);
                return o;
            }
            if (!(type.Namespace ?? "").StartsWith("Footlong")) return o;
            foreach (var f in type.GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance))
            {
                if (f.IsInitOnly && !type.IsValueType) { var v0 = f.GetValue(o); if (v0 is IList || v0 is Array) Rewrite(v0, depth + 1); continue; }
                var v = f.GetValue(o);
                var nv = Rewrite(v, depth + 1);
                if (!ReferenceEquals(v, nv) || (v != null && v.GetType().IsValueType)) f.SetValue(o, nv);
            }
            return o;
        }

        static object Count(object o) { rewrites++; return o; }

        // ------------------------------------------------------------------------------------------------ the objects
        static IEnumerator Build(SelfTestRun run, Steps st, Place place, Scene s, (ItemDef round, ItemDef mag, ItemDef gun, ItemDef r9, ItemDef gameGun, ItemDef gameMag) d, J j)
        {
            // A: a game G17, a mod magazine copy with 10 mod rounds in it, a mod round in the chamber
            var posA = place.Front(1.0f, -0.4f);
            yield return run.Spawn(Defs.Full(GunId), posA, x => s.GunA = x, 60f);
            if (s.GunA != null) { GunSuite.PlaceGun(s.GunA, posA, place.Facing); Pin.Hold(s.GunA); }
            s.MagA = Copier.Make(d.gameMag, d.mag, posA - Vector3.up * 0.3f, place.Facing, j.Obj("magazineA copy"), st, (c, e) => R.Set(c.GetComponent<Magazine>(), "_containerType", d.gameMag.GetProperty<ItemRoundContainerDef>().Type));
            yield return Wait.Game(0.3f);
            j["A"] = Load(st, "A", s.GunA, s.MagA, d.round, 10, d.round);

            // B: a game magazine with 10 mod rounds
            var posB = place.Front(1.0f, -0.1f);
            yield return run.Spawn(Defs.Full(MagId), posB, x => s.MagB = x, 60f);
            if (s.MagB != null)
            {
                var rb = s.MagB.GetComponent<Rigidbody>();
                if (rb != null) rb.isKinematic = true;
                s.MagB.transform.position = posB;
                j["B"] = new J { ["loaded"] = st.Do("B: LoadWithRound", () => s.MagB.GetComponent<Magazine>().LoadWithRound(d.round, 10), false), ["count"] = s.MagB.GetComponent<Magazine>().RoundCount() };
            }

            // C: a mod gun copy with a game magazine of game rounds in it
            var posC = place.Front(1.0f, 0.2f);
            s.GunC = Copier.Make(d.gameGun, d.gun, posC, place.Facing, j.Obj("gunC copy"), st, null);
            if (s.GunC != null) { GunSuite.PlaceGun(s.GunC, posC, place.Facing); Pin.Hold(s.GunC); }
            yield return run.Spawn(Defs.Full(MagId), posC - Vector3.up * 0.3f, x => s.MagC = x, 60f);
            yield return Wait.Game(0.3f);
            j["C"] = Load(st, "C", s.GunC, s.MagC, d.r9, 10, null);

            // D and E: loose mod rounds, one as spawned (its root on), one with its root switched off
            var posD = place.Front(0.8f, 0.45f, -0.3f);
            s.LooseOn = st.Do("D: Items.SpawnItem", () => Footlong.Items.SpawnItem(d.round, posD, Quaternion.identity), null);
            s.LooseOff = st.Do("E: Items.SpawnItem", () => Footlong.Items.SpawnItem(d.round, posD + place.Right * 0.06f, Quaternion.identity), null);
            yield return null;
            foreach (var go in new[] { s.LooseOn, s.LooseOff })
            {
                var rb = go != null ? go.GetComponent<Rigidbody>() : null;
                if (rb != null) rb.isKinematic = true;
            }
            if (s.LooseOff != null) { var sor = s.LooseOff.GetComponent<SerializableObjectRoot>(); if (sor != null) sor.enabled = false; }
            j["D"] = s.LooseOn != null ? Describe(s.LooseOn) : null;
            j["E"] = s.LooseOff != null ? Describe(s.LooseOff) : null;
            yield return Wait.Game(0.5f);
            j["world"] = World();
        }

        /// <summary>a magazine loaded and seated, and a round chambered when asked</summary>
        static J Load(Steps st, string label, GameObject gunGo, GameObject magGo, ItemDef round, int n, ItemDef chamber)
        {
            var j = new J();
            var gun = gunGo != null ? gunGo.GetComponent<FirearmBase>() : null;
            var mag = magGo != null ? magGo.GetComponent<Magazine>() : null;
            if (gun == null || mag == null) { j["error"] = $"gun {gun != null}, magazine {mag != null}"; return j; }
            var well = gun.GetMagazineWell(0);
            j["loaded"] = st.Do(label + ": LoadWithRound", () => mag.LoadWithRound(round, n), false);
            st.Do(label + ": the magazine at the well", () =>
            {
                var rb = magGo.GetComponent<Rigidbody>();
                if (rb != null) rb.isKinematic = false;
                magGo.transform.SetPositionAndRotation(well.transform.position, well.transform.rotation);
                Physics.SyncTransforms();
            });
            j["inserted"] = st.Do(label + ": TryInsertMagazine", () => well.TryInsertMagazine(mag, 1f, true), false);
            if (chamber != null) st.Do(label + ": LoadAllChambers", () => gun.LoadAllChambers(new RoundData(chamber)));
            j["chamber"] = gun.GetBarrel(0)?.chamber?.LoadedRound()?.def?.RefId.RefId;
            return j;
        }

        // ------------------------------------------------------------------------------------------------ saving
        static J Analyze(string text, string prettyFile, SelfTestRun run, J j)
        {
            string pretty;
            try { pretty = JToken.Parse(text).ToString(Formatting.Indented); }
            catch (Exception e) { pretty = text; j["prettyError"] = e.Message; }
            Report.WriteText(run, prettyFile, pretty);
            j["file"] = prettyFile;
            j["bytes"] = text.Length;
            var ids = new Dictionary<string, int>();
            foreach (Match m in Regex.Matches(text, "extref://[^\"\\\\\\s]+")) ids[m.Value] = ids.TryGetValue(m.Value, out var c) ? c + 1 : 1;
            var all = new J();
            foreach (var kv in ids.OrderBy(k => k.Key)) all[kv.Key] = kv.Value;
            var mods = new J();
            foreach (var kv in ids.Where(k => k.Key.StartsWith(prefix)).OrderBy(k => k.Key)) mods[kv.Key] = kv.Value;
            j["ids"] = all;
            j["modIds"] = mods;
            var lines = pretty.Split('\n');
            var rel = j.Arr("modLines");
            for (int i = 0; i < lines.Length && rel.Count < 300; i++)
                if (lines[i].Contains(prefix)) rel.Add((i + 1) + ": " + lines[i].TrimEnd());
            return j;
        }

        static void SaveScene(SelfTestRun run, string pass, J j)
        {
            var state = ObjectSerialization.SaveSceneState();
            if (state == null) { j["error"] = "SaveSceneState returned null (no scene settings)"; return; }
            j["inMemory"] = DescribeState(state.ObjectsInScene);
            string name = "TemplateProto_" + pass;
            VaultSystem.SaveScene(state, name);
            string path = Path.Combine(RecompPaths.PersistentDataPath, "Vault/Scenes", name + ".json.gz");
            j["path"] = path;
            Analyze(CompressionUtils.ReadCompressedFile(path), "saves_scene_" + pass + ".json", run, j);
        }

        static void SaveObject(SelfTestRun run, string pass, string what, GameObject root, J j)
        {
            if (root == null) { j["error"] = "no object"; return; }
            var state = ObjectSerialization.SaveObjectState(root);
            if (state == null) { j["saved"] = false; j["note"] = "SaveObjectState returned null: nothing of it is saved (see the warning in gameLogErrors/LogOutput)"; return; }
            j["saved"] = true;
            j["inMemory"] = DescribeState(new List<CompoundObjectState> { state });
            string name = "TemplateProto_" + pass + "_" + what;
            VaultSystem.SaveObject(state, name);
            string path = Path.Combine(RecompPaths.PersistentDataPath, "Vault/Objects", name + ".json.gz");
            j["path"] = path;
            Analyze(CompressionUtils.ReadCompressedFile(path), "saves_vault_" + pass + "_" + what + ".json", run, j);
        }

        static List<object> DescribeState(List<CompoundObjectState> states)
        {
            return states.Select(c => (object)new J
            {
                ["objects"] = c.Objects.Select(o => (object)new J { ["item"] = o.ItemDef.RefId, ["components"] = o.Components != null ? o.Components.Select(x => (object)x.Id).ToList() : null }).ToList(),
                ["affixments"] = c.Affixments.Select(a => (object)string.Join(",", a.ObjectIndices ?? new int[0])).ToList(),
            }).ToList();
        }

        // ------------------------------------------------------------------------------------------------ loading
        static IEnumerator Restore(SelfTestRun run, Steps st, string pass, bool withMod, (ItemDef round, ItemDef mag, ItemDef gun, ItemDef r9, ItemDef gameGun, ItemDef gameMag) d, J j)
        {
            var removed = new List<object>();
            if (!withMod)
                st.Do("taking the mod's IDs out of the content tables", () =>
                {
                    var t = Defs.ByExtRef;
                    foreach (var def in new[] { d.round, d.mag, d.gun })
                        if (t.Remove(def.RefId.RefId)) removed.Add(def.RefId.RefId);
                });
            j["idsTakenOut"] = removed;
            SavedSceneState state = st.Do("reading the scene save", () => VaultSystem.GetSavedScene("TemplateProto_" + pass), null);
            j["read"] = state != null;
            if (state != null)
            {
                Awaitable<GameObject[]> aw = null;
                st.Do("RestoreScene", () => aw = ObjectSerialization.RestoreScene(state));
                if (aw != null)
                {
                    var awaiter = aw.GetAwaiter();
                    float r0 = Time.realtimeSinceStartup;
                    while (!awaiter.IsCompleted && Time.realtimeSinceStartup - r0 < 30f) yield return null;
                    j["completed"] = awaiter.IsCompleted;
                    if (awaiter.IsCompleted)
                    {
                        try
                        {
                            var objs = awaiter.GetResult();
                            j["restoredObjects"] = objs != null ? objs.Length : -1;
                            j["restoredNull"] = objs != null ? objs.Count(o => o == null) : -1;
                        }
                        catch (Exception e) { j["exception"] = e.GetType().Name + ": " + e.Message; j["stack"] = (e.StackTrace ?? "").Split('\n').Take(6).Select(x => (object)x.Trim()).ToList(); }
                    }
                }
                yield return Wait.Game(1f);
                j["world"] = World();
            }
            if (!withMod) { Defs.Apply(); j["idsPutBack"] = Defs.LastApplyError ?? "ok"; }
            run.Check(pass + (withMod ? ": loaded with the mod" : ": loaded without the mod") + " without an exception", j["exception"] == null && Equals(j["read"], true),
                      j["exception"] as string ?? ("restored " + j["restoredObjects"] + " objects, " + j["restoredNull"] + " missing"));
        }

        static J Describe(GameObject go)
        {
            var j = new J { ["name"] = go.name };
            var sor = go.GetComponent<SerializableObjectRoot>();
            if (sor != null) { j["item"] = sor.ItemDef.RefId; j["rootEnabled"] = sor.enabled; }
            try
            {
                var m = go.GetComponent<Magazine>();
                if (m != null)
                {
                    var rs = m.GetLoadedRounds();
                    j["magazineRounds"] = rs.GroupBy(r => r == null ? "(null)" : r.def != null ? r.def.RefId.RefId : "(no def)").Select(g => (object)(g.Key + " x" + g.Count())).ToList();
                    j["inserted"] = m.IsInserted;
                }
            }
            catch (Exception e) { j["magazineError"] = e.GetType().Name + ": " + e.Message; }
            try
            {
                var f = go.GetComponent<FirearmBase>();
                if (f != null)
                {
                    j["chamber"] = f.GetBarrel(0)?.chamber?.LoadedRound()?.def?.RefId.RefId ?? "(empty)";
                    var w = f.GetMagazineWell(0);
                    j["wellMagazine"] = w != null && w.CurrentMagazine != null ? w.CurrentMagazine.name : "(none)";
                }
            }
            catch (Exception e) { j["gunError"] = e.GetType().Name + ": " + e.Message; }
            try
            {
                var r = go.GetComponent<Round>();
                if (r != null) j["roundData"] = r.roundData?.def != null ? r.roundData.def.RefId.RefId : "(none)";
            }
            catch (Exception e) { j["roundError"] = e.GetType().Name + ": " + e.Message; }
            return j;
        }

        /// <summary>every saved-kind object in the scene now</summary>
        static List<object> World()
        {
            return UnityEngine.Object.FindObjectsByType<SerializableObjectRoot>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                .Where(s => s != null).Select(s => (object)Describe(s.gameObject)).ToList();
        }
    }
}
