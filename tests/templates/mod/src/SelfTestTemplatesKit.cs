// What every suite of the templates test mod shares: the place in the Indoor Range, the level and its reload, finding
// what a spawn made, a gun made ready to fire with SelfTestArms, the firing checks against a control, and pictures.
// The game's classes are named here only to look at what TubeKit made. This file is left out of a release build.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Footlong;
using Footlong.Content;
using Footlong.Serialization;
using TubeKit;
using UnityEngine;
using VendoSpawner = Footlong.VendOS.ItemSpawner.ItemSpawner;

namespace TubeKitTemplatesTest
{
    public partial class TemplatesTestMod
    {
        partial void AddSuites()
        {
            Mod.SelfTest.Suite("templates", ItemsSuite.Run, new SelfTestOptions { TimeLimitSeconds = 900f });
            Mod.SelfTest.Suite("templates-pistol", PistolSuite.Run, new SelfTestOptions { TimeLimitSeconds = 1500f });
            Mod.SelfTest.Suite("templates-rifle", RifleSuite.Run, new SelfTestOptions { TimeLimitSeconds = 1800f });
            Mod.SelfTest.Suite("templates-save", SaveSuite.Run, new SelfTestOptions { TimeLimitSeconds = 1200f });
            Mod.SelfTest.Suite("own", OwnSuite.Run, new SelfTestOptions { TimeLimitSeconds = 1500f });
            Mod.SelfTest.Suite("templates-pivot", PivotSuite.Run, new SelfTestOptions { TimeLimitSeconds = 900f });
            Mod.SelfTest.Suite("templates-well", WellSuite.Run, new SelfTestOptions { TimeLimitSeconds = 900f });
            Mod.SelfTest.Suite("templates-vendo", VendoSuite.Run, new SelfTestOptions { TimeLimitSeconds = 1200f });
            Mod.SelfTest.Suite("templates-vendolag", VendoLagSuite.Run, new SelfTestOptions { TimeLimitSeconds = 1200f, FrameRate = 90 });
            Mod.SelfTest.Suite("templates-steps", StepsSuite.Run, new SelfTestOptions { TimeLimitSeconds = 1200f });
            Mod.SelfTest.Suite("templates-preview", PreviewSuite.Run, new SelfTestOptions { TimeLimitSeconds = 1500f });
            Mod.SelfTest.Suite("templates-topround", TopRoundSuite.Run, new SelfTestOptions { TimeLimitSeconds = 1800f });
            Mod.SelfTest.Suite("templates-pockets", PocketsSuite.Run, new SelfTestOptions { TimeLimitSeconds = 1500f });
            Mod.SelfTest.Suite("templates-impacts", ImpactsSuite.Run, new SelfTestOptions { TimeLimitSeconds = 600f });
            Mod.SelfTest.Suite("templates-rails", RailsSuite.Run, new SelfTestOptions { TimeLimitSeconds = 900f });
            Mod.SelfTest.Suite("templates-entry", EntrySuite.Run, new SelfTestOptions { TimeLimitSeconds = 900f });
            Mod.SelfTest.Suite("templates-hands", HandsSuite.Run, new SelfTestOptions { TimeLimitSeconds = 600f });
            Mod.SelfTest.Suite("templates-motion", MotionSuite.Run, new SelfTestOptions { TimeLimitSeconds = 600f });
            Mod.SelfTest.Suite("templates-player", PlayerSuite.Run, new SelfTestOptions { TimeLimitSeconds = 1500f });
            Mod.SelfTest.Suite("templates-player-restart", PlayerSuite.Restart, new SelfTestOptions { TimeLimitSeconds = 900f });
            Mod.SelfTest.Suite("templates-pump", ActionSuites.Pump, new SelfTestOptions { TimeLimitSeconds = 900f, FrameRate = 90 });
            Mod.SelfTest.Suite("templates-bolt", ActionSuites.Bolt, new SelfTestOptions { TimeLimitSeconds = 900f, FrameRate = 90 });
            Mod.SelfTest.Suite("templates-break", ActionSuites.Break, new SelfTestOptions { TimeLimitSeconds = 1200f, FrameRate = 90 });
            Mod.SelfTest.Suite("templates-rollingblock", ActionSuites.Rolling, new SelfTestOptions { TimeLimitSeconds = 900f, FrameRate = 90 });
            Mod.SelfTest.Suite("templates-revolver", ActionSuites.Revolver, new SelfTestOptions { TimeLimitSeconds = 900f, FrameRate = 90 });
            Mod.SelfTest.Suite("templates-newguns", NewGunsSuite.Run, new SelfTestOptions { TimeLimitSeconds = 1800f, FrameRate = 90 });
            Mod.SelfTest.Suite("templates-melee", MeleeSuite.Run, new SelfTestOptions { TimeLimitSeconds = 900f, FrameRate = 90 });
            Mod.SelfTest.Suite("templates-muzzledevice", MuzzleDeviceSuite.Run, new SelfTestOptions { TimeLimitSeconds = 1500f, FrameRate = 90 });
            Mod.SelfTest.Suite("templates-foregrips", ForeGripSuite.Run, new SelfTestOptions { TimeLimitSeconds = 600f, FrameRate = 90 });
            DesktopHands.InstallFor(ModInfo.Guid, "templates-player", "templates-player-restart");
        }
    }

    /// <summary>where a suite works: in front of the player</summary>
    internal sealed class Place
    {
        public Vector3 Head, Fwd, Right;
        public Vector3 Front(float along, float side = 0f, float up = -0.25f) => Head + Fwd * along + Right * side + Vector3.up * up;
        public Quaternion Facing => Quaternion.LookRotation(Fwd, Vector3.up);

        public static Place Now()
        {
            var head = Singleton<Player>.I != null ? Singleton<Player>.I.Head : null;
            var p = new Place { Head = head != null ? head.position : Vector3.up * 1.6f };
            p.Fwd = head != null ? Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized : Vector3.forward;
            if (p.Fwd.sqrMagnitude < 0.5f) p.Fwd = Vector3.forward;
            p.Right = Vector3.Cross(Vector3.up, p.Fwd).normalized;
            return p;
        }
    }

    internal static class Kit
    {
        internal const string IndoorRange = "extref://footlong.base/Scene/Sandbox_IndoorRange";
        internal const string G17 = "G17Gen3", G17Mag = "GPistol_9mm_17rd_Magazine", Round9 = "Round_9x19mm_FMJ_115gr";
        internal const string M4 = "M4A1", M4Mag = "Magazine_PM_30rd", Round556 = "Round_556x45mm_FMJ_M855";
        internal const string Base = "extref://footlong.base/";

        internal static TemplatesTestMod Plugin => TemplatesTestMod.I;
        internal static TubeMod Mod => TemplatesTestMod.I.Mod;

        internal static PackageItem Item(string id) => Plugin.Package.Item(id) ?? Plugin.Own.Item(id) ?? Plugin.Pivot?.Item(id) ?? Plugin.Well?.Item(id) ?? Plugin.Format4?.Item(id) ?? Plugin.Actions?.Item(id) ?? Plugin.Preview?.Item(id) ?? Plugin.TopRound?.Item(id) ?? Plugin.NewGuns?.Item(id) ?? Plugin.Melee?.Item(id) ?? Plugin.MuzzleDevices?.Item(id) ?? Plugin.ForeGrips?.Item(id);

        /// <summary>the content ID of a package item, or of a game item by its name</summary>
        internal static string Id(string id)
        {
            if (id.StartsWith("extref://", StringComparison.Ordinal)) return id;
            var it = Item(id);
            return it != null ? it.ContentId : Base + id;
        }

        internal static ItemDef Def(string id)
        {
            try { return ExternalReference<ItemDef>.Create(Id(id)).GetAsset(); }
            catch (Exception) { return null; }
        }

        internal static IEnumerator LoadRange(SelfTestRun run, Action<Place> done)
        {
            run.Stage("loading the Indoor Range", 420f);
            yield return run.LoadLevel(IndoorRange, 360f);
            yield return run.WaitGame(1f);
            done(Place.Now());
        }

        /// <summary>the same level again: in place when the game reloads it, else by way of the Hub</summary>
        internal static IEnumerator Reload(SelfTestRun run)
        {
            var marker = new GameObject("TubeKit templates test scene marker");
            yield return run.LoadLevel(IndoorRange, 360f);
            yield return run.WaitGame(1f);
            if (marker != null)
            {
                UnityEngine.Object.Destroy(marker);
                yield return run.ReturnToHub(180f);
                yield return run.LoadLevel(IndoorRange, 360f);
                yield return run.WaitGame(1f);
            }
        }

        /// <summary>a feature of TubeKit by its name, such as "Items.Rounds": one of TubeFeatures' members, or null</summary>
        internal static Feature Feature(string name)
        {
            foreach (var f in TubeFeatures.All) if (f != null && f.Name == name) return f;
            const System.Reflection.BindingFlags any = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static;
            foreach (var m in typeof(TubeFeatures).GetFields(any))
                if (m.GetValue(null) is Feature f && f.Name == name) return f;
            foreach (var m in typeof(TubeFeatures).GetProperties(any))
                if (m.GetIndexParameters().Length == 0 && m.GetValue(null) is Feature f && f.Name == name) return f;
            return null;
        }

        // ---- the scene's save. Game build v200609's own ObjectSerialization.SaveSceneState throws NullReferenceException
        // when the scene holds at least one object it saves: it serializes each compound with no root and reads that null root
        // before its fallback, in the game's own code, so the vault's scene save fails on Quest too. With nothing to save it
        // returns an empty save. The scene's loose items saved compound by compound with their roots (SaveObjectStates, the
        // path the Hub's loose-item store and RETUBED's save probe take) still works, through the same
        // SerializeObjectsInternal and TubeKit's guards. A save with a root stores each object's pose relative to that root,
        // so each compound's poses are turned back into the world's, as the scene save writes them and the scene load reads them

        /// <summary>the objects SaveSceneState saves: enabled save components, active, not in storage, not held or worn</summary>
        internal static List<SerializableObjectRoot> Saveable()
        {
            var list = new List<SerializableObjectRoot>();
            foreach (var x in UnityEngine.Object.FindObjectsByType<SerializableObjectRoot>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (x == null || !x.enabled || !x.gameObject.activeInHierarchy) continue;
                if (x.TryGetComponent<Footlong.Storable>(out var st) && st.IsInStorage) continue;
                if (Footlong.CompoundBodyUtility.IsPlayerWearingOrHoldingObject(x.gameObject)) continue;
                list.Add(x);
            }
            return list;
        }

        /// <summary>the game's own scene save: its state, or null with the exception's type name in thrown. saveable: how many objects it had to save</summary>
        internal static SavedSceneState GameSceneSave(out string thrown, out int saveable)
        {
            thrown = null;
            saveable = Saveable().Count;
            try { return ObjectSerialization.SaveSceneState(); }
            catch (Exception e) { thrown = e.GetType().Name; return null; }
        }

        /// <summary>the scene's loose items saved as SaveSceneState picks them, each compound once with its root, in world poses</summary>
        internal static SavedSceneState SceneByRoots()
        {
            var s = new SavedSceneState();
            if (Footlong.SceneSettings.Current != null && Footlong.SceneSettings.Current.SceneDef != null) s.SceneRef = Footlong.SceneSettings.Current.SceneDef.RefId;
            var done = new HashSet<GameObject>();
            foreach (var x in Saveable())
            {
                // one compound once: an item fixed onto another is saved with it
                var key = x.gameObject;
                if (x.TryGetComponent<Footlong.VirtualRigidbody>(out var vrb) && vrb.IsCompound && vrb.parent != null) key = vrb.parent.gameObject;
                if (!done.Add(key)) continue;
                var root = x.transform;
                foreach (var c in ObjectSerialization.SaveObjectStates(new List<GameObject> { x.gameObject }))
                {
                    if (c == null) continue;
                    foreach (var o in c.Objects)
                    {
                        var t = o.Transform;
                        t.Position = root.TransformPoint(t.Position);
                        t.Rotation = root.rotation * t.Rotation;
                        o.Transform = t;
                    }
                    s.ObjectsInScene.Add(c);
                }
            }
            return s;
        }

        /// <summary>
        /// the check every suite that saves a scene makes: with an object to save, the game's own scene save throws, as
        /// v200609's does, and with none it returns an empty save
        /// </summary>
        internal static void SceneSaveThrows(SelfTestRun run, string thrown, SavedSceneState state, int saveable)
        {
            if (saveable > 0)
                run.Check($"with {saveable} object(s) to save in the scene, the game's own scene save throws NullReferenceException, as game build v200609's does (when a game update fixes it, this check fails and says so)",
                          thrown == "NullReferenceException", thrown != null ? "threw " + thrown : state != null ? "it returned " + state.ObjectsInScene.Count + " group(s): the game fixed it" : "it returned nothing");
            else
                run.Check("with no object to save in the scene, the game's own scene save returns an empty save", thrown == null && state != null && state.ObjectsInScene.Count == 0,
                          thrown != null ? "threw " + thrown : state != null ? state.ObjectsInScene.Count + " group(s)" : "it returned nothing");
        }

        /// <summary>every object of the scene that is saved as, or made from, an item: by its save component's item</summary>
        internal static List<GameObject> OfItem(string contentId)
        {
            var list = new List<GameObject>();
            foreach (var s in UnityEngine.Object.FindObjectsByType<SerializableObjectRoot>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                try { if (s != null && s.ItemDef.RefId == contentId) list.Add(s.gameObject); }
                catch (Exception) { }
            }
            return list;
        }

        /// <summary>a spawn through the VendO's own item spawner, as the player's press does. done gets the new object or null</summary>
        internal static IEnumerator SpawnFromVendo(SelfTestRun run, string contentId, Action<GameObject> done, float seconds = 60f)
        {
            var spawner = UnityEngine.Object.FindObjectsByType<VendoSpawner>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .FirstOrDefault(s => s != null && s.VendOS != null && s.VendOS.Vendo != null);
            var def = Def(contentId);
            if (spawner == null || def == null)
            {
                run.Log($"VendO spawn of {contentId}: {(spawner == null ? "no VendO item spawner in this level" : "the item does not resolve")}");
                done(null);
                yield break;
            }
            var before = new HashSet<GameObject>(OfItem(contentId));
            try { _ = spawner.SpawnItem(def); }
            catch (Exception e) { run.Log("VendO spawn of " + contentId + ": " + e.GetType().Name + ": " + e.Message); }
            GameObject made = null;
            float t0 = Time.realtimeSinceStartup;
            while (made == null && Time.realtimeSinceStartup - t0 < seconds)
            {
                made = OfItem(contentId).FirstOrDefault(g => !before.Contains(g));
                if (made == null) yield return null;
            }
            done(made);
        }

        /// <summary>a game item or a package item spawned through the game's own spawning, put at a pose, and held still</summary>
        internal static IEnumerator Spawn(SelfTestRun run, string id, Vector3 pos, Quaternion rot, Action<GameObject> done, bool steady = true)
        {
            GameObject g = null;
            yield return run.Spawn(Id(id), pos, x => g = x, 60f);
            if (g != null)
            {
                Put(g, pos, rot);
                if (steady) run.Arms.Steady(g);
            }
            done(g);
        }

        internal static void Put(GameObject g, Vector3 pos, Quaternion rot)
        {
            var rb = g.GetComponent<Rigidbody>();
            if (rb != null) { rb.position = pos; rb.rotation = rot; }
            g.transform.SetPositionAndRotation(pos, rot);
            Physics.SyncTransforms();
        }

        internal static void Remove(params GameObject[] gos)
        {
            foreach (var g in gos) if (g != null) UnityEngine.Object.Destroy(g);
        }

        /// <summary>
        /// a gun made ready: a magazine filled and seated, a round chambered from it, the safety off. With topUp the
        /// magazine is then taken out, filled again, and seated again, so the gun holds a full magazine and one more
        /// </summary>
        internal static IEnumerator Ready(SelfTestRun run, string label, GameObject gun, GameObject mag, string roundId, int count, bool topUp, Action<bool> done)
        {
            var arms = run.Arms;
            bool seated = false, chambered = false, semi = false;
            int held = arms.Fill(mag, Id(roundId), count);
            yield return arms.Insert(gun, mag, ok => seated = ok);
            yield return arms.Chamber(gun, ok => chambered = ok);
            if (topUp && seated && chambered)
            {
                GameObject back = null;
                yield return arms.Release(gun, m => back = m);
                held = arms.Fill(mag, Id(roundId), count);
                seated = false;
                yield return arms.Insert(gun, mag, ok => seated = ok);
                seated = seated && back == mag;
            }
            yield return arms.Selector(gun, SelfTestFireMode.Semi, ok => semi = ok);
            bool ready = held == count && seated && chambered && semi;
            run.Check(label + ": ready to fire (" + count + (topUp ? " + 1" : " with one chambered") + ")", ready,
                      $"magazine holds {held}, seated {seated}, chambered {chambered}, semi {semi}");
            done(ready);
        }

        /// <summary>the gun's report with the shots fired and the drift checked</summary>
        internal static void Held(SelfTestRun run, string label, ShotReport r)
        {
            if (r == null) return;
            run.Check(label + ": the gun stayed still while firing (drift at most 5 mm)", r.MaxDriftMeters <= 0.005f,
                      $"drift at most {r.MaxDriftMeters * 1000f:F1} mm, moved {r.MovedMeters * 1000f:F1} mm");
        }

        /// <summary>a gun's numbers against the control's: the same shots and hold-open, the velocity by a factor, the bolt</summary>
        internal static void Compare(SelfTestRun run, string label, ShotReport control, ShotReport r, float velocityFactor = 1f, int expectShots = -1)
        {
            if (control == null || r == null) { run.Check(label + ": compared with the control", false, "a report is missing"); return; }
            int want = expectShots >= 0 ? expectShots : control.ShotsFired;
            run.Check(label + ": fires " + want + " shots, cases out, and holds open as the control", r.ShotsFired == want && r.CasesEjected == want && r.BoltHeldOpen == control.BoltHeldOpen,
                      $"{r} (control: {control})");
            float expect = control.MeanVelocity * velocityFactor;
            run.Check(label + ": the muzzle velocity is " + (velocityFactor == 1f ? "the control's" : velocityFactor + " times the control's") + " within 3 %",
                      expect > 0f && Mathf.Abs(r.MeanVelocity - expect) <= 0.03f * expect, $"{r.MeanVelocity:F1} m/s, expected {expect:F1}");
            run.Check(label + ": the bolt travels as the control's (peak within 0.05)", Mathf.Abs(r.BoltPeakTravel - control.BoltPeakTravel) <= 0.05f,
                      $"{r.BoltPeakTravel:F3}, control {control.BoltPeakTravel:F3}");
            Held(run, label, r);
        }

        internal static IEnumerator Picture(SelfTestRun run, string name, GameObject target)
        {
            if (target == null) yield break;
            var t = target.transform;
            var b = new Bounds(t.position, Vector3.zero);
            foreach (var r in target.GetComponentsInChildren<Renderer>(false)) if (r.enabled) b.Encapsulate(r.bounds);
            var head = Singleton<Player>.I != null ? Singleton<Player>.I.Head : null;
            var side = head != null ? Vector3.Cross(Vector3.up, (t.position - head.position).normalized).normalized : t.right;
            if (side.sqrMagnitude < 0.5f) side = t.right;
            float dist = Mathf.Clamp(b.extents.magnitude * 3.2f, 0.25f, 1.5f);
            yield return run.Picture(name, b.center - side * dist + Vector3.up * dist * 0.25f, b.center, 40f);
            run.Check("picture " + name + " is not black", run.LastPictureBrightness > 5f, "brightness " + run.LastPictureBrightness.ToString("F1"));
        }
    }
}
