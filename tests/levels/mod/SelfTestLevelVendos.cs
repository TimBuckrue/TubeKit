// The suite "levels-vendos", a probe for more than one VendO in a level (found by its method AddFeatureSuites_Vendos),
// on the level "Test VendO Yard" of package_vendos (make_package_vendos.py): the level's own VendO at its VendO place,
// and the game's VendO item placed twice more as item spawns.
//   - after the load there are three VendOs, each where it was placed, upright
//   - what each one says of itself is logged: its synth coil, its shelf, its screen, and whether it is a saved item
//   - a vault scene saved and restored in the level: the save holds no VendO (it is no saved item), and three stand
//     after it. The restore removes their synth coils, the level's own too, which is logged
//   - after a reload from inside the level, and on a second visit from the Hub: three again, none left in the Hub
// Every measure is logged. Pictures: levels-vendos_yard.png, levels-vendos_second.png, levels-vendos_after-restore.png.
//
// Start it with: RETUBED.exe --play --desktop -- -tubekit-selftest tubekit.test.levels:levels-vendos
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Footlong.Serialization;
using TubeKit;
using UnityEngine;

namespace TubeKitLevelsTest
{
    public partial class LevelsTestMod
    {
        const string VendoItem = "extref://footlong.base/VendO";
        static readonly Vector3 VendoOwnAt = new Vector3(-4f, 0f, 3f), VendoSecondAt = new Vector3(0f, 0f, 6f), VendoThirdAt = new Vector3(4f, 0f, 3f);

        internal ItemPackage VendoItems;
        internal LevelHandle VendoYard;

        void AddFeatureSuites_Vendos()
        {
            VendoItems = Mod.Items.LoadPackage("package_vendos");
            var file = Mod.Levels.AddPackage(VendoItems);
            VendoYard = file.Level("VendoYard");
            if (!Mod.SelfTest.Requested) return;
            Mod.SelfTest.Suite("levels-vendos", Vendos, new SelfTestOptions { TimeLimitSeconds = 1500f });
        }

        static List<Footlong.Vendo> LiveVendos()
        {
            var list = new List<Footlong.Vendo>();
            foreach (var v in UnityEngine.Object.FindObjectsByType<Footlong.Vendo>(FindObjectsSortMode.None))
                if (v != null && v.gameObject.activeInHierarchy && v.gameObject.scene.isLoaded) list.Add(v);
            return list;
        }

        static string Try(Func<object> f)
        {
            try { var o = f(); return o == null ? "null" : o.ToString(); }
            catch (Exception e) { return "(" + e.GetType().Name + ")"; }
        }

        static object Field(object o, string name)
        {
            var f = o.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            return f != null ? f.GetValue(o) : null;
        }

        static string Describe(Footlong.Vendo v)
        {
            var t = v.transform;
            var root = v.GetComponentInParent<SerializableObjectRoot>();
            var os = Field(v, "_vendOS") as Component;
            var rb = v.GetComponent<Rigidbody>();
            return $"{t.name} under {(t.parent != null ? t.parent.name : "(no parent)")} at ({t.position.x:F2}, {t.position.y:F2}, {t.position.z:F2}), up {t.up.y:F2}"
                   + $", coil there {Try(() => v.SynthCoilExists)}, coil broken {Try(() => v.SynthCoilBroken)}, works {Try(() => v.HasFunctionalSynthCoil)}"
                   + $", chips {Try(() => v.AttachedCHIPs.Length)}, shelf out {Try(() => v.SpawnShelfExtended)}"
                   + $", screen {(os != null ? (os.gameObject.activeInHierarchy ? "on" : "off") : "none")}"
                   + $", body {(rb != null ? (rb.isKinematic ? "kinematic" : "free") : "none")}"
                   + $", saved item {(root != null ? Try(() => root.ItemDef.RefId) : "no")}";
        }

        void CheckVendos(SelfTestRun run, string when, bool coils = true)
        {
            var all = LiveVendos();
            run.Log($"{when}: {all.Count} VendOs");
            foreach (var v in all) run.Log($"{when}: " + Describe(v));
            run.Check($"{when}: three VendOs stand in the level", all.Count == 3, all.Count + " found");
            foreach (var kv in new[] { new KeyValuePair<string, Vector3>("the level's own", VendoOwnAt), new KeyValuePair<string, Vector3>("the second", VendoSecondAt), new KeyValuePair<string, Vector3>("the third", VendoThirdAt) })
            {
                int near = 0;
                bool upright = true, works = true;
                foreach (var v in all)
                {
                    var p = v.transform.position;
                    if (new Vector2(p.x - kv.Value.x, p.z - kv.Value.z).magnitude > 0.5f || Mathf.Abs(p.y - kv.Value.y) > 0.6f) continue;
                    near++;
                    if (v.transform.up.y < 0.98f) upright = false;
                    try { if (!v.HasFunctionalSynthCoil) works = false; } catch (Exception) { works = false; }
                }
                run.Check($"{when}: {kv.Key} VendO stands at its place, once", near == 1, near + " there");
                if (near > 0)
                {
                    run.Check($"{when}: {kv.Key} VendO is upright", upright, "");
                    if (coils) run.Check($"{when}: {kv.Key} VendO has a working synth coil", works, "");
                    else run.Log($"{when}: {kv.Key} VendO has a working synth coil: {works}");
                }
            }
        }

        IEnumerator EnterVendoYard(SelfTestRun run)
        {
            yield return run.LoadLevel(VendoYard.ContentId);
            yield return Until(() => VendoYard.IsBuilt || VendoYard.FailReason != null, 30f);
            yield return run.WaitGame(4f);
            run.Check("the VendO yard was built", VendoYard.IsBuilt, VendoYard.FailReason ?? "");
        }

        IEnumerator Vendos(SelfTestRun run)
        {
            var log = new List<string>();
            Application.LogCallback catcher = (text, stack, type) => { if (type != LogType.Log) lock (log) log.Add(type + ": " + text); };
            Application.logMessageReceived += catcher;
            try
            {
                run.Stage("listing", 660f);
                yield return run.WaitForHub();
                yield return run.WaitGame(2f);
                run.Check("the VendO yard is listed", VendoYard != null, "");
                if (VendoYard == null) yield break;
                int hub = LiveVendos().Count;
                run.Log($"in the Hub before: {hub} VendOs");
                foreach (var v in LiveVendos()) run.Log("in the Hub before: " + Describe(v));

                run.Stage("the first visit", 320f);
                lock (log) log.Clear();
                yield return EnterVendoYard(run);
                if (!VendoYard.IsBuilt) yield break;
                CheckVendos(run, "after the load");
                yield return run.WaitGame(6f);
                CheckVendos(run, "ten seconds in");
                List<string> lines;
                lock (log) lines = new List<string>(log);
                run.Log($"warnings, errors, and exceptions since the load began: {lines.Count}");
                for (int i = 0; i < lines.Count && i < 25; i++) run.Log("log: " + (lines[i].Length > 300 ? lines[i].Substring(0, 300) : lines[i]));
                yield return run.Picture("yard", new Vector3(0f, 1.7f, -3f), new Vector3(0f, 1f, 5f), 75f);
                yield return run.Picture("second", new Vector3(0f, 1.6f, 3.8f), new Vector3(0f, 1.2f, 6f));

                run.Stage("a vault scene saved and restored", 200f);
                SavedSceneState state = SceneSaves.Game(out string thrown, out int saveable);
                SceneSaves.Throws(run, thrown, state, saveable);
                if (state == null)
                    try { state = SceneSaves.ByRoots(); }
                    catch (Exception e) { run.Log("saving the scene failed: " + e.GetType().Name + ": " + e.Message); }
                // a VendO is no saved item, so this scene's save holds nothing: that is the finding, not a failure
                run.Check("the vault scene was saved", state != null, state != null ? state.ObjectsInScene.Count + " group(s)" : "");
                if (state != null)
                {
                    int inSave = 0;
                    foreach (var c in state.ObjectsInScene)
                        foreach (var o in c.Objects)
                        {
                            string id;
                            try { id = o.ItemDef.RefId; } catch (Exception) { continue; }
                            if (id == VendoItem) inSave++;
                        }
                    run.Log($"the save holds {inSave} VendO item(s)");
                    foreach (var v in LiveVendos()) run.Log($"the Saves backend keeps {v.transform.name} at x {v.transform.position.x:F1}: {Try(() => KeptInVault(v.gameObject))}");
                    bool restored = false;
                    try { RestoreScene(state, () => restored = true); }
                    catch (Exception e) { run.Log("restoring the scene failed: " + e.GetType().Name + ": " + e.Message); }
                    yield return Until(() => restored, 30f);
                    yield return run.WaitGame(5f);
                    run.Check("the vault scene was restored", restored, "");
                    // the restore of a scene saved with nothing in it removes every item, the synth coils of every VendO too, the
                    // level's own as well: the coils are logged, not checked
                    CheckVendos(run, "after the restore", false);
                    yield return run.Picture("after-restore", new Vector3(0f, 1.7f, -3f), new Vector3(0f, 1f, 5f), 75f);
                }

                run.Stage("a reload from inside the level", 320f);
                yield return EnterVendoYard(run);
                if (VendoYard.IsBuilt) CheckVendos(run, "after a reload");

                run.Stage("back to the Hub and a second visit", 400f);
                yield return run.ReturnToHub();
                yield return Until(() => !VendoYard.IsCurrent, 30f);
                yield return run.WaitGame(2f);
                run.Check("after the first visit, the Hub has as many VendOs as before", LiveVendos().Count == hub, LiveVendos().Count + " now, " + hub + " before");
                yield return EnterVendoYard(run);
                if (VendoYard.IsBuilt) CheckVendos(run, "on the second visit");
                yield return run.ReturnToHub();
                yield return Until(() => !VendoYard.IsCurrent, 30f);
                yield return run.WaitGame(2f);
                run.Check("after the second visit, the Hub has as many VendOs as before", LiveVendos().Count == hub, LiveVendos().Count + " now, " + hub + " before");
            }
            finally
            {
                Application.logMessageReceived -= catcher;
            }
        }
    }
}
