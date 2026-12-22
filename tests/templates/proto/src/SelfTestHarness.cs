// The hands-free firing test (GUNS.md section 9): Harmony hooks that hold a gun's trigger and count what happens
// (Fire, projectiles and their speed, ejected rounds, recoil impulses), a bolt sampler, and the one firing sequence
// every stage runs. The hooks only read, except the trigger hook, which acts only on guns a test asked for.
// Developer build only.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Footlong;
using Footlong.Content;
using Footlong.FirearmModules;
using HarmonyLib;
using TubeKit;
using Unity.Entities;
using UnityEngine;

namespace TubeKitTemplateProto
{
    internal static class Probe
    {
        public sealed class FireEvent { public FirearmBase Gun; public float T; public int Frame; public string Round; public bool Done; public string Error; }
        public sealed class ShotEvent { public FirearmBase Gun; public float T; public float Speed; public float Dot; public string Entity; public Vector3 Velocity; }
        public sealed class EjectEvent { public float T; public string Def; public bool Fired; public Vector3 Pos; public Round Round; }
        public sealed class RecoilEvent { public GameObject Root; public float T; public float Impulse; }

        public static readonly List<FireEvent> Fires = new List<FireEvent>();
        public static readonly List<ShotEvent> Shots = new List<ShotEvent>();
        public static readonly List<EjectEvent> Ejects = new List<EjectEvent>();
        public static readonly List<RecoilEvent> Recoils = new List<RecoilEvent>();
        public static readonly Dictionary<FireControlGroup, float> Trigger = new Dictionary<FireControlGroup, float>(RefEq<FireControlGroup>.I);
        public static readonly List<string> PatchResults = new List<string>();
        public static FirearmBase Firing;
        static Harmony harmony;
        static System.Reflection.FieldInfo targetTriggerPos;
        public static bool TriggerHook;

        public static void Ensure()
        {
            if (harmony != null) return;
            harmony = new Harmony("tubekit.test.templateproto.probe");
            targetTriggerPos = R.Field(typeof(FireControlGroup), "targetTriggerPos");
            TriggerHook = Patch("FireControlGroup.UpdateInput (postfix: the test's trigger)", R.Method(typeof(FireControlGroup), "UpdateInput"), null, nameof(AfterUpdateInput)) && targetTriggerPos != null;
            Patch("FirearmBase.Fire (prefix, postfix, finalizer)", R.Method(typeof(FirearmBase), "Fire", new[] { typeof(Chamber), typeof(Barrel) }), nameof(BeforeFire), nameof(AfterFire), nameof(FireFinalizer));
            Patch("Ballistics.Spawn (postfix)", R.Method(typeof(Footlong.Ballistics.Ballistics), "Spawn"), null, nameof(AfterSpawn));
            Patch("RoundHolder.InstantiateRound (postfix)", R.Method(typeof(RoundHolder), "InstantiateRound"), null, nameof(AfterInstantiateRound));
            Patch("Recoil.AddRecoilImpulseAtPosition (prefix)", R.Method(typeof(Recoil), "AddRecoilImpulseAtPosition"), nameof(BeforeRecoil), null);
        }

        static bool Patch(string what, System.Reflection.MethodInfo m, string prefix, string postfix, string finalizer = null)
        {
            if (m == null) { PatchResults.Add(what + ": method not found"); return false; }
            try
            {
                harmony.Patch(m,
                    prefix: prefix == null ? null : new HarmonyMethod(typeof(Probe), prefix),
                    postfix: postfix == null ? null : new HarmonyMethod(typeof(Probe), postfix),
                    finalizer: finalizer == null ? null : new HarmonyMethod(typeof(Probe), finalizer));
                PatchResults.Add(what + ": ok");
                return true;
            }
            catch (Exception e)
            {
                PatchResults.Add(what + ": " + e.GetType().Name + ": " + e.Message);
                return false;
            }
        }

        static void AfterUpdateInput(FireControlGroup __instance)
        {
            if (__instance != null && Trigger.TryGetValue(__instance, out var v)) targetTriggerPos.SetValue(__instance, v);
        }

        static void BeforeFire(FirearmBase __instance, Chamber chamber)
        {
            Firing = __instance;
            string round = null;
            try { round = chamber?.LoadedRound()?.def?.RefId.RefId; } catch (Exception) { }
            Fires.Add(new FireEvent { Gun = __instance, T = Time.time, Frame = Time.frameCount, Round = round });
        }

        static void AfterFire(FirearmBase __instance)
        {
            for (int i = Fires.Count - 1; i >= 0; i--)
                if (Fires[i].Gun == __instance) { Fires[i].Done = true; break; }
            Firing = null;
        }

        static void FireFinalizer(Exception __exception, FirearmBase __instance)
        {
            if (__exception != null)
                for (int i = Fires.Count - 1; i >= 0; i--)
                    if (Fires[i].Gun == __instance) { Fires[i].Error = __exception.GetType().Name + ": " + __exception.Message; break; }
            Firing = null;
        }

        static void AfterSpawn(Entity prefab, Vector3 velocity)
        {
            float dot = float.NaN;
            try
            {
                var b = Firing != null ? Firing.GetBarrel(0) : null;
                if (b != null && velocity.sqrMagnitude > 0f) dot = Vector3.Dot(b.MuzzleTransform.forward, velocity.normalized);
            }
            catch (Exception) { }
            Shots.Add(new ShotEvent { Gun = Firing, T = Time.time, Speed = velocity.magnitude, Dot = dot, Entity = prefab.Index + ":" + prefab.Version, Velocity = velocity });
        }

        static void AfterInstantiateRound(RoundData roundData, Vector3 position, Round __result)
        {
            Ejects.Add(new EjectEvent { T = Time.time, Def = roundData?.def != null ? roundData.def.RefId.RefId : null, Fired = roundData != null && roundData.fired, Pos = position, Round = __result });
        }

        static void BeforeRecoil(Recoil __instance, Vector3 worldRecoilImpulse)
        {
            Recoils.Add(new RecoilEvent { Root = __instance != null ? __instance.gameObject : null, T = Time.time, Impulse = worldRecoilImpulse.magnitude });
        }

        public static int FireCount(FirearmBase g) => Fires.Count(f => f.Gun == g);

        public static J Info() => new J { ["patches"] = PatchResults.ToList(), ["triggerHook"] = TriggerHook };
    }

    /// <summary>a bolt position probe registered as one of the bolt's cyclic events: called inside the bolt's own update</summary>
    internal sealed class BoltProbeEvent : CyclicBolt.CyclicEvent
    {
        public readonly List<Vector3> Samples = new List<Vector3>();   // (time, position, dt)
        public override float BoltPositionNrm() => 2f;
        public override PositionCheck PositionCheckType() => PositionCheck.Always;
        public override Directionality DirectionalityCheckType() => Directionality.Unidirectional;
        public override bool CanPlayBoltHitSound() => false;

        public override bool Check(FirearmBase firearm, CyclicBolt bolt, float boltPosNrmCur, float boltPosNrmPrev, ref float boltVelNrm, float deltaTime)
        {
            if (Samples.Count < 50000) Samples.Add(new Vector3(Time.time, boltPosNrmCur, deltaTime));
            return false;
        }
    }

    /// <summary>samples the bolt and the drawn slide every frame, after the gun's own update</summary>
    internal sealed class BoltSampler : MonoBehaviour
    {
        public struct Sample { public float T; public float Pos; public float Disp; public float Dt; }
        public CyclicBolt Bolt;
        public Transform Slide;
        public Vector3 SlideRest;
        public readonly List<Sample> Samples = new List<Sample>();

        void LateUpdate()
        {
            if (Bolt == null || Samples.Count > 60000) return;
            Samples.Add(new Sample { T = Time.time, Pos = Bolt.PosNrm, Disp = Slide != null ? (Slide.localPosition - SlideRest).magnitude : -1f, Dt = Time.deltaTime });
        }
    }

    internal sealed class FireOptions
    {
        public int SemiShots = 5;
        public bool SlowShot = true;
        public float AutoBurstSeconds;
        public bool FireToDry = true;
        public bool Release = true;
        public string MagazineId;             // spawned through the game when Magazine is null
        public GameObject Magazine;
        public ItemDef MagRound;
        public int MagCount = -1;
        public bool ChamberFirst = true;
        public FireControlGroup.SelectorPositionType Mode = FireControlGroup.SelectorPositionType.SemiAuto;
        public string Picture;                // name prefix for the two pictures, or null
        public bool Pin;                      // hold the gun still with a Pin (new suites; the first five suites ran without)
    }

    internal static class Harness
    {
        /// <summary>
        /// the firing sequence, the same for every stage: safety off, mode, magazine loaded and inserted, a round
        /// chambered, N semi shots, one shot at timescale 0.1 with a dense bolt curve, an automatic burst when asked,
        /// fire until dry, the hold-open, the magazine released. Everything measured goes into res
        /// </summary>
        public static IEnumerator FireSequence(SelfTestRun run, Steps st, string label, GameObject gunGo, FireOptions o, J res)
        {
            Probe.Ensure();
            res["hooks"] = Probe.Info();
            var gun = gunGo != null ? gunGo.GetComponent<FirearmBase>() : null;
            var slf = gun as SelfLoadingFirearm;
            res["gunObject"] = gunGo != null ? gunGo.name : null;
            res["gunClass"] = gun != null ? gun.GetType().FullName : null;
            if (!run.Check(label + ": the object is a self-loading gun", slf != null, res["gunClass"] as string ?? "no FirearmBase")) yield break;
            st.Do(label + ": reading the gun's item", () => res["itemDef"] = gun.itemDef != null ? gun.itemDef.RefId.RefId : null);
            var rb = gunGo.GetComponent<Rigidbody>();
            if (rb != null) rb.isKinematic = true;
            var pin = o.Pin ? Pin.Hold(gunGo) : null;
            var fcg = slf.FireControlGroup;
            var bolt = st.Do(label + ": bolt 0", () => slf.GetCyclicBolt(0), null);
            var barrel = st.Do(label + ": barrel 0", () => slf.GetBarrel(0), null);
            var chamber = barrel != null ? barrel.chamber : null;
            var well = st.Do(label + ": magazine well 0", () => slf.GetMagazineWell(0), null);

            // ---- the gun as switched on
            var body = res.Obj("body");
            st.Do(label + ": body", () =>
            {
                var vrb = gunGo.GetComponent<VirtualRigidbody>();
                body["virtualMass"] = vrb != null ? vrb.Mass : -1f;
                body["baseItemMassGrams"] = vrb != null ? vrb.BaseItemMassGrams : -1f;
                body["rigidbodyMass"] = rb != null ? rb.mass : -1f;
                body["centerOfMass"] = rb != null ? Json.Mm(rb.centerOfMass) : null;
                body["recoilFactor"] = R.Get(gun.Recoil, "recoilFactor");
                body["cycleLength"] = bolt != null ? bolt.CycleLengthMeters : -1f;
                body["openThreshold"] = bolt != null ? bolt.OpenThreshold : -1f;
                body["boltType"] = bolt != null ? bolt.Type.ToString() : null;
                body["customAnimation"] = bolt != null && bolt.AnimTransform != null ? bolt.AnimTransform.UseCustomAnimation : (object)null;
                body["barrelLength"] = barrel != null ? barrel.Length() : -1f;
                body["muzzleInRoot"] = barrel != null ? Json.Mm(gunGo.transform.InverseTransformPoint(barrel.MuzzleTransform.position)) : null;
                body["chamberInRoot"] = chamber != null && chamber.transform != null ? Json.Mm(gunGo.transform.InverseTransformPoint(chamber.transform.position)) : null;
                body["wellInRoot"] = well != null ? Json.Mm(gunGo.transform.InverseTransformPoint(well.transform.position)) : null;
                body["colliders"] = gunGo.GetComponentsInChildren<Collider>(false).Count(c => c.enabled && !c.isTrigger);
            });

            // ---- set up
            var setup = res.Obj("setup");
            // as ItemConfigSpawner.Spawn: the safety, the hammer, and a firing mode only when the gun's definition lists two or more
            int modes = st.Do(label + ": the definition's firing modes", () => gun.itemDef.GetProperty<ItemFirearmDef>().FiringModes.Length, -1);
            setup["definitionFiringModes"] = modes;
            st.Do(label + ": SetSafetyEngaged(false)", () => gun.SetSafetyEngaged(false));
            st.Do(label + ": SetHammerCocked(true)", () => gun.SetHammerCocked(true));
            if (modes >= 2)
            {
                st.Do(label + ": SetFiringMode", () => gun.SetFiringMode(o.Mode));
                yield return Wait.Game(0.4f);
                if (st.Do(label + ": GetFiringMode", () => gun.GetFiringMode(), o.Mode) != o.Mode && o.Mode == FireControlGroup.SelectorPositionType.SemiAuto)
                {
                    setup["modeFallback"] = "SemiAuto not taken; trying Fire";
                    st.Do(label + ": SetFiringMode(Fire)", () => gun.SetFiringMode(FireControlGroup.SelectorPositionType.Fire));
                }
            }
            else setup["mode"] = "not set: fewer than two firing modes in the definition (ItemConfigSpawner does the same)";
            yield return Wait.Game(0.4f);
            setup["fcgType"] = fcg.type.ToString();
            setup["selectorCount"] = fcg.Selectors != null && fcg.Selectors.Selectors != null ? fcg.Selectors.Selectors.Length : 0;
            setup["modeRead"] = Try(() => gun.GetFiringMode().ToString());
            setup["safety"] = Try(() => gun.IsSafetyEngaged());
            setup["cocked"] = Try(() => gun.IsCocked());
            setup["actionOpen"] = Try(() => gun.IsActionOpen());

            // ---- probes on the bolt
            var sampler = gunGo.AddComponent<BoltSampler>();
            sampler.Bolt = bolt;
            sampler.Slide = bolt != null && bolt.AnimTransform != null ? bolt.AnimTransform.Transform : null;
            if (sampler.Slide != null) sampler.SlideRest = sampler.Slide.localPosition;
            var probe = new BoltProbeEvent();
            bool probeOn = bolt != null && st.Do(label + ": registering the bolt probe", () => bolt.RegisterCyclicEvent(probe));
            res["boltProbe"] = probeOn;
            res["slide"] = sampler.Slide != null ? Paths.Of(sampler.Slide, gunGo.transform) : null;

            // ---- the magazine
            var magj = res.Obj("magazine");
            GameObject magGo = o.Magazine;
            if (magGo == null && o.MagazineId != null)
                yield return run.Spawn(o.MagazineId, gunGo.transform.position - Vector3.up * 0.25f, g => magGo = g, 60f);
            var mag = magGo != null ? magGo.GetComponent<Magazine>() : null;
            magj["object"] = magGo != null ? magGo.name : null;
            if (mag != null && well != null)
            {
                var magRb = magGo.GetComponent<Rigidbody>();
                magj["magazineWasKinematic"] = magRb != null && magRb.isKinematic;
                if (magRb != null) magRb.isKinematic = false;   // as a dropped magazine; it is inserted in this frame
                st.Do(label + ": the magazine's facts", () =>
                {
                    magj["containerType"] = mag.ContainerType != null ? mag.ContainerType.RefId.RefId : null;
                    magj["capacity"] = mag.RoundContainers != null && mag.RoundContainers.Length > 0 ? mag.RoundContainers[0].Capacity : -1;
                    magj["activatesBoltHoldOpen"] = mag.ActivatesBoltHoldOpen;
                    magj["compatible"] = well.CompatibleType(mag.ContainerType);
                    var p = mag.FirstRoundPose(0, 1, false, true);
                    magj["firstRoundPose"] = new J { ["pos"] = Json.Mm(p.position), ["euler"] = Json.V(p.rotation.eulerAngles) };
                });
                // at the well's pose, as at full insertion (the well's rotation limits compare the axes)
                st.Do(label + ": the magazine at the well", () =>
                {
                    magGo.transform.SetPositionAndRotation(well.transform.position, well.transform.rotation);
                    if (magRb != null) { magRb.position = well.transform.position; magRb.rotation = well.transform.rotation; }
                    Physics.SyncTransforms();
                });
                magj["loaded"] = st.Do(label + ": LoadWithRound", () => mag.LoadWithRound(o.MagRound, o.MagCount), false);
                magj["roundCount"] = mag.RoundCount();
                magj["inserted"] = st.Do(label + ": TryInsertMagazine", () => well.TryInsertMagazine(mag, 1f, true), false);
                bool locked = false;
                yield return Wait.Until(() => well.HasLockedMagazine, 2f, ok => locked = ok);
                magj["locked"] = locked;
                magj["insertedAndLocked"] = mag.IsInsertedAndLocked;
                st.Do(label + ": breech connected", () =>
                {
                    var br = slf.GetBreechFromBarrelIndex(well.ConnectedChamberIndex);
                    magj["breechConnected"] = br != null && br.ConnectedMagazine == mag;
                    magj["pickUpThreshold"] = br != null ? br.ConnectedLoadThreshold : -1f;
                    magj["extractThreshold"] = br != null ? br.ConnectedExtractCartridgeThreshold : -1f;
                });
                run.Check(label + ": the magazine is loaded, seated, and locked", (bool)magj["loaded"] && locked, $"loaded {magj["loaded"]}, {mag.RoundCount()} rounds, inserted {magj["inserted"]}, locked {locked}");
            }
            else run.Check(label + ": a magazine and a well", false, $"magazine {(mag != null)}, well {(well != null)}");

            // ---- the chamber
            var chj = res.Obj("chamber");
            if (o.ChamberFirst && chamber != null)
            {
                var rd = o.MagRound;
                st.Do(label + ": LoadAllChambers", () => gun.LoadAllChambers(new RoundData(rd)));
                yield return Wait.Game(0.2f);
                chj["loaded"] = chamber.Loaded();
                chj["round"] = chamber.LoadedRound()?.def?.RefId.RefId;
            }
            yield return Wait.Game(0.3f);
            if (o.Picture != null) yield return st.Co(label + ": picture at rest", Picture(run, o.Picture + "_rest", gunGo));

            // ---- the shots
            var shots = res.Arr("shots");
            bool direct = false;
            for (int i = 0; i < o.SemiShots; i++)
            {
                var sj = new J { ["n"] = i + 1 };
                bool ok = false;
                yield return st.Co(label + ": shot " + (i + 1), Pull(slf, fcg, chamber, barrel, mag, sampler, probe, sj, 0.06f, 0.35f, 0.8f, direct, fired => ok = fired));
                shots.Add(sj);
                if (!ok && i == 0 && !direct)
                {
                    direct = true;
                    res["triggerPathFailed"] = "no Fire within 0.8 s of the first pull: the rest of the sequence calls FirearmBase.Fire directly";
                    run.Log(label + ": " + res["triggerPathFailed"]);
                }
            }
            res["directFire"] = direct;

            // ---- one shot in slow motion: the bolt curve
            if (o.SlowShot)
            {
                var sj = new J { ["n"] = "slow" };
                slf.timescale = 0.1f;
                bool ok = false;
                yield return st.Co(label + ": the slow shot", Pull(slf, fcg, chamber, barrel, mag, sampler, probe, sj, 0.5f, 4f, 8f, direct, fired => ok = fired, true));
                slf.timescale = 1f;
                res["slowShot"] = sj;
            }

            // ---- an automatic burst
            if (o.AutoBurstSeconds > 0f)
            {
                var aj = res.Obj("auto");
                st.Do(label + ": SetFiringMode(FullAuto)", () => gun.SetFiringMode(FireControlGroup.SelectorPositionType.FullAuto));
                yield return Wait.Game(0.6f);
                aj["mode"] = st.Do(label + ": mode", () => gun.GetFiringMode().ToString(), "?");
                aj["selectors"] = st.Do(label + ": selectors", () => fcg.Selectors.Selectors.Select(s => (object)string.Join(",", s.SelectorPositions.Select(p => p.Type.ToString()))).ToList(), null);
                int f0 = Probe.Fires.Count;
                float t0 = Time.time;
                int mag0 = mag != null ? mag.RoundCount() : -1;
                Probe.Trigger[fcg] = 1f;
                yield return Wait.Game(o.AutoBurstSeconds, 10f);
                Probe.Trigger[fcg] = 0f;
                float held = Time.time - t0;
                yield return Wait.Game(0.6f);
                var times = Probe.Fires.Skip(f0).Where(f => f.Gun == gun).Select(f => f.T).ToList();
                aj["heldSeconds"] = held;
                aj["shots"] = times.Count;
                aj["magBefore"] = mag0;
                aj["magAfter"] = mag != null ? mag.RoundCount() : -1;
                var gaps = times.Zip(times.Skip(1), (a, b) => b - a).ToList();
                aj["intervalsMs"] = gaps.Select(g => (object)(float)System.Math.Round(g * 1000f, 1)).ToList();
                aj["rpm"] = gaps.Count > 0 ? 60f / gaps.Average() : 0f;
                aj["projectiles"] = Probe.Shots.Count(s => s.Gun == gun && s.T >= t0);
                run.Check(label + ": an automatic pull of " + o.AutoBurstSeconds + " s fires more than once", times.Count > 1, $"{times.Count} shots, {aj["rpm"]} rpm, mode {aj["mode"]}");
                st.Do(label + ": back to semi", () => gun.SetFiringMode(FireControlGroup.SelectorPositionType.SemiAuto));
                yield return Wait.Game(0.6f);
            }

            // ---- until dry
            var dry = res.Obj("dry");
            if (o.FireToDry)
            {
                int pulls = 0, fires = 0, misses = 0, failedWithRounds = 0;
                var dryShots = dry.Arr("shots");
                while (pulls < 120)
                {
                    bool hadRound = (mag != null && mag.RoundCount() > 0) || (chamber != null && chamber.Loaded());
                    var sj = new J { ["n"] = "dry " + (pulls + 1), ["hadRound"] = hadRound };
                    bool ok = false;
                    yield return st.Co(label + ": dry pull", Pull(slf, fcg, chamber, barrel, mag, sampler, probe, sj, 0.06f, 0.35f, 0.8f, direct, f => ok = f));
                    pulls++;
                    dryShots.Add(sj);
                    if (ok) { fires++; misses = 0; }
                    else
                    {
                        misses++;
                        if (hadRound) failedWithRounds++;
                        if (misses >= 2) break;
                    }
                }
                dry["pulls"] = pulls;
                dry["fires"] = fires;
                dry["pullsWithoutFireWhileRoundsLeft"] = failedWithRounds;
                yield return Wait.Game(0.5f);
                st.Do(label + ": the hold-open", () =>
                {
                    dry["actionOpen"] = gun.IsActionOpen();
                    dry["boltPos"] = bolt != null ? bolt.PosNrm : -1f;
                    dry["catchesEngaged"] = slf.BoltCatches.Select(c => (object)(c.BoltHoldOpen != null && c.BoltHoldOpen.Engaged)).ToList();
                    dry["magazineActivatesHoldOpen"] = mag != null && mag.ActivatesBoltHoldOpen;
                    dry["magazineLeft"] = mag != null ? mag.RoundCount() : -1;
                    dry["chamberLoaded"] = chamber != null && chamber.Loaded();
                });
                if (o.Picture != null) yield return st.Co(label + ": picture locked back", Picture(run, o.Picture + "_locked", gunGo));
            }

            // ---- the release
            if (o.Release && mag != null && well != null)
            {
                var rel = res.Obj("release");
                var unlock = R.Method(typeof(MagazineWell), "UnlockMagazine");
                rel["unlockFound"] = unlock != null;
                if (unlock != null) st.Do(label + ": UnlockMagazine", () => unlock.Invoke(well, null));
                yield return null;
                yield return null;
                if (well.CurrentMagazine == mag) rel["removeMagazine"] = st.Do(label + ": RemoveMagazine", () => well.RemoveMagazine(false, false, false), false);
                yield return Wait.Game(0.2f);
                rel["magazineInserted"] = mag.IsInserted;
                rel["wellHasMagazine"] = well.CurrentMagazine != null;
                rel["wellLocked"] = well.HasLockedMagazine;
                st.Do(label + ": breech after the release", () =>
                {
                    var br = slf.GetBreechFromBarrelIndex(well.ConnectedChamberIndex);
                    rel["breechConnected"] = br != null && br.ConnectedMagazine != null;
                });
                run.Check(label + ": the magazine is released", !mag.IsInserted && well.CurrentMagazine == null, $"inserted {mag.IsInserted}, well holds {(well.CurrentMagazine != null ? well.CurrentMagazine.name : "nothing")}");
            }
            // ---- clean up the probes
            Probe.Trigger.Remove(fcg);
            if (probeOn) st.Do(label + ": removing the bolt probe", () => bolt.DeregisterCyclicEvent(probe));
            UnityEngine.Object.Destroy(sampler);
            if (pin != null) { res["pinMaxDriftMm"] = pin.MaxDrift * 1000f; res["pinMaxTurnDeg"] = pin.MaxTurn; UnityEngine.Object.Destroy(pin); }
            Summarize(res);
            LastMagazine = mag;
        }

        /// <summary>a value read for the report, or the exception's name</summary>
        static object Try<T>(Func<T> f)
        {
            try { return f(); }
            catch (Exception e) { return "(" + e.GetType().Name + ": " + e.Message + ")"; }
        }

        /// <summary>the magazine the last sequence used (the caller removes it)</summary>
        public static Magazine LastMagazine;

        /// <summary>one trigger pull (or one direct Fire), measured: fire, projectiles, ejections, the bolt, the magazine, the chamber</summary>
        static IEnumerator Pull(SelfLoadingFirearm gun, FireControlGroup fcg, Chamber chamber, Barrel barrel, Magazine mag, BoltSampler sampler, BoltProbeEvent probe,
                                J sj, float hold, float rest, float waitFire, bool direct, Action<bool> done, bool curve = false)
        {
            int fires0 = Probe.Fires.Count, shots0 = Probe.Shots.Count, ejects0 = Probe.Ejects.Count, recoil0 = Probe.Recoils.Count;
            int samp0 = sampler.Samples.Count, probe0 = probe.Samples.Count;
            float t0 = Time.time;
            sj["magBefore"] = mag != null ? mag.RoundCount() : -1;
            sj["chamberBefore"] = chamber != null && chamber.Loaded();
            if (direct)
            {
                try { gun.Fire(chamber, barrel); } catch (Exception e) { sj["directFireError"] = e.GetType().Name + ": " + e.Message; }
            }
            else
            {
                Probe.Trigger[fcg] = 1f;
                yield return Wait.Until(() => Probe.Fires.Skip(fires0).Any(f => f.Gun == gun), waitFire, null, waitFire + 5f);
                yield return Wait.Game(hold);
                Probe.Trigger[fcg] = 0f;
            }
            yield return Wait.Game(rest, rest * 3f + 5f);

            var fires = Probe.Fires.Skip(fires0).Where(f => f.Gun == gun).ToList();
            var shots = Probe.Shots.Skip(shots0).Where(s => s.Gun == gun).ToList();
            var ejects = Probe.Ejects.Skip(ejects0).ToList();
            var recoils = Probe.Recoils.Skip(recoil0).Where(r => r.Root == gun.gameObject).ToList();
            sj["fires"] = fires.Count;
            if (fires.Count > 0)
            {
                sj["fireAfterPullMs"] = (fires[0].T - t0) * 1000f;
                sj["round"] = fires[0].Round;
                if (fires.Any(f => f.Error != null)) sj["fireErrors"] = fires.Where(f => f.Error != null).Select(f => (object)f.Error).ToList();
                sj["fireCompleted"] = fires.All(f => f.Done);
            }
            sj["projectiles"] = shots.Count;
            sj["speeds"] = shots.Select(s => (object)s.Speed).ToList();
            sj["muzzleDot"] = shots.Select(s => (object)s.Dot).ToList();
            sj["projectileEntity"] = shots.Select(s => (object)s.Entity).Distinct().ToList();
            sj["ejectedFired"] = ejects.Count(e => e.Fired);
            sj["ejectedUnfired"] = ejects.Count(e => !e.Fired);
            sj["ejectedDefs"] = ejects.Select(e => (object)e.Def).Distinct().ToList();
            sj["recoilImpulses"] = recoils.Select(r => (object)r.Impulse).ToList();
            sj["magAfter"] = mag != null ? mag.RoundCount() : -1;
            sj["chamberAfterLoaded"] = chamber != null && chamber.Loaded();
            sj["chamberAfterRound"] = chamber?.LoadedRound()?.def?.RefId.RefId;
            sj["chamberAfterFired"] = chamber?.LoadedRound()?.fired;

            // the bolt, from the frame samples and the probe's
            float tf = fires.Count > 0 ? fires[0].T : t0;
            var s = sampler.Samples.Skip(samp0).Where(x => x.T >= tf).ToList();
            var p = probe.Samples.Skip(probe0).Where(x => x.x >= tf).ToList();
            if (s.Count > 0)
            {
                int pk = 0;
                for (int i = 1; i < s.Count; i++) if (s[i].Pos > s[pk].Pos) pk = i;
                sj["boltPeak"] = s[pk].Pos;
                sj["boltPeakMs"] = (s[pk].T - tf) * 1000f;
                int back = -1;
                for (int i = pk; i < s.Count; i++) if (s[i].Pos < 0.02f) { back = i; break; }
                sj["boltReturnMs"] = back >= 0 ? (s[back].T - tf) * 1000f : -1f;
                sj["slidePeakMm"] = s.Max(x => x.Disp) * 1000f;
                sj["frames"] = s.Count;
                sj["meanFrameMs"] = s.Average(x => x.Dt) * 1000f;
            }
            if (p.Count > 0)
            {
                sj["probeSamples"] = p.Count;
                sj["probePeak"] = p.Max(x => x.y);
            }
            if (curve)
            {
                sj["curveFrames"] = s.Take(3000).Select(x => (object)new object[] { (float)System.Math.Round((x.T - tf) * 1000f, 2), x.Pos, (float)System.Math.Round(x.Disp * 1000f, 3) }).ToList();
                sj["curveProbe"] = p.Take(3000).Select(x => (object)new object[] { (float)System.Math.Round((x.x - tf) * 1000f, 2), x.y }).ToList();
                sj["curveColumns"] = "frames: [ms after Fire, bolt position 0..1, drawn slide offset mm]; probe: [ms after Fire, bolt position]";
            }
            done?.Invoke(fires.Count > 0);
        }

        static void Summarize(J res)
        {
            var all = new List<J>();
            if (res["shots"] is List<object> a) all.AddRange(a.OfType<J>());
            if (res["dry"] is J d && d["shots"] is List<object> ds) all.AddRange(ds.OfType<J>());
            var fired = all.Where(s => s["fires"] is int n && n > 0).ToList();
            var speeds = all.SelectMany(s => (s["speeds"] as List<object> ?? new List<object>()).OfType<float>()).ToList();
            var sum = res.Obj("summary");
            sum["pulls"] = all.Count;
            sum["fires"] = all.Sum(s => s["fires"] is int n ? n : 0);
            sum["projectiles"] = all.Sum(s => s["projectiles"] is int n ? n : 0);
            sum["speedMean"] = speeds.Count > 0 ? speeds.Average() : 0f;
            sum["speedMin"] = speeds.Count > 0 ? speeds.Min() : 0f;
            sum["speedMax"] = speeds.Count > 0 ? speeds.Max() : 0f;
            sum["casesEjected"] = all.Sum(s => s["ejectedFired"] is int n ? n : 0);
            sum["unfiredEjected"] = all.Sum(s => s["ejectedUnfired"] is int n ? n : 0);
            var peaks = fired.Select(s => s["boltPeak"]).OfType<float>().ToList();
            sum["boltPeakMean"] = peaks.Count > 0 ? peaks.Average() : 0f;
            var rets = fired.Select(s => s["boltReturnMs"]).OfType<float>().Where(x => x >= 0f).ToList();
            sum["boltReturnMsMean"] = rets.Count > 0 ? rets.Average() : 0f;
            var slides = fired.Select(s => s["slidePeakMm"]).OfType<float>().ToList();
            sum["slidePeakMmMean"] = slides.Count > 0 ? slides.Average() : 0f;
            var rec = all.SelectMany(s => (s["recoilImpulses"] as List<object> ?? new List<object>()).OfType<float>()).ToList();
            sum["recoilImpulseMean"] = rec.Count > 0 ? rec.Average() : 0f;
            sum["recoilImpulseCount"] = rec.Count;
            if (res["dry"] is J dd)
            {
                sum["holdOpen"] = dd["actionOpen"];
                sum["pullsWithoutFireWhileRoundsLeft"] = dd["pullsWithoutFireWhileRoundsLeft"];
            }
            if (res["auto"] is J au) { sum["autoShots"] = au["shots"]; sum["autoRpm"] = au["rpm"]; }
        }

        /// <summary>the numbers of a copy against the control's</summary>
        public static J Compare(SelfTestRun run, string label, J control, J copy, float speedTolerance = 0.03f, bool expectSameSpeed = true)
        {
            var c = control?["summary"] as J;
            var m = copy?["summary"] as J;
            var j = new J();
            if (c == null || m == null) { run.Check(label + ": compared with the control", false, "a summary is missing"); return j; }
            foreach (var kv in c)
            {
                var mv = m[kv.Key];
                var row = new J { ["control"] = kv.Value, ["copy"] = mv };
                if (kv.Value is float cf && mv is float mf) row["diff"] = mf - cf;
                if (kv.Value is int ci && mv is int mi) row["diff"] = mi - ci;
                j[kv.Key] = row;
            }
            float cs = c["speedMean"] is float a ? a : 0f, ms = m["speedMean"] is float b ? b : 0f;
            bool sameCounts = Equals(c["fires"], m["fires"]) && Equals(c["casesEjected"], m["casesEjected"]) && Equals(c["holdOpen"], m["holdOpen"]);
            run.Check(label + ": the same shots, cases, and hold-open as the control", sameCounts,
                      $"fires {c["fires"]}/{m["fires"]}, cases {c["casesEjected"]}/{m["casesEjected"]}, hold-open {c["holdOpen"]}/{m["holdOpen"]} (control/copy)");
            if (expectSameSpeed)
                run.Check(label + ": the muzzle velocity matches the control within " + (speedTolerance * 100f) + " %", cs > 0f && Mathf.Abs(ms - cs) / cs <= speedTolerance,
                          $"{cs:F1} / {ms:F1} m/s");
            float cp = c["boltPeakMean"] is float x ? x : 0f, mp = m["boltPeakMean"] is float y ? y : 0f;
            run.Check(label + ": the bolt travels like the control's (peak within 0.05)", Mathf.Abs(cp - mp) <= 0.05f, $"{cp:F3} / {mp:F3}");
            return j;
        }

        public static IEnumerator Picture(SelfTestRun run, string name, GameObject target)
        {
            if (target == null) yield break;
            var head = Singleton<Player>.I != null ? Singleton<Player>.I.Head : null;
            var t = target.transform;
            var b = new Bounds(t.position, Vector3.zero);
            foreach (var r in target.GetComponentsInChildren<Renderer>(false)) if (r.enabled) b.Encapsulate(r.bounds);
            var side = head != null ? Vector3.Cross(Vector3.up, (t.position - head.position).normalized).normalized : t.right;
            if (side.sqrMagnitude < 0.5f) side = t.right;
            float dist = Mathf.Clamp(b.extents.magnitude * 3.2f, 0.25f, 1.5f);
            yield return run.Picture(name, b.center - side * dist + Vector3.up * dist * 0.25f, b.center, 40f);
        }
    }

    /// <summary>where a suite works: in front of the player in the Indoor Range</summary>
    internal sealed class Place
    {
        public Vector3 Head, Fwd, Right;
        public Vector3 Front(float along, float side = 0f, float up = -0.25f) => Head + Fwd * along + Right * side + Vector3.up * up;
        public Quaternion Facing => Quaternion.LookRotation(Fwd, Vector3.up);

        public static Place Now()
        {
            var head = Singleton<Player>.I != null ? Singleton<Player>.I.Head : null;
            var p = new Place();
            p.Head = head != null ? head.position : Vector3.up * 1.6f;
            p.Fwd = head != null ? Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized : Vector3.forward;
            if (p.Fwd.sqrMagnitude < 0.5f) p.Fwd = Vector3.forward;
            p.Right = Vector3.Cross(Vector3.up, p.Fwd).normalized;
            return p;
        }
    }
}
