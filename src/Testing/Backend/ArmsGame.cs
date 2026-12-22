// What SelfTestArms needs of the game: the hooks that pull a trigger and count what a gun does, and each step on a gun,
// a magazine, and a round, each in its own method that is never inlined, called inside a guard. Nothing here runs
// unless a self-test run asked for it: the hooks go in on the first Fire, and only in a self-test run.
//
// The hooks, each a feature of its own, applied through a Harmony instance of its own (and the three of ArmsAction.cs
// for guns that do not load themselves and for a hand on a bolt handle):
//   Testing.Arms.Trigger   FireControlGroup.UpdateInput, postfix: sets the private targetTriggerPos of a gun under test
//                          (the only place the game reads a hand's trigger). It acts on no other gun.
//   Testing.Arms.Shots     FirearmBase.Fire(Chamber, Barrel), prefix, postfix, and finalizer: each firing of the gun,
//                          a shot when a projectile left during it (Testing.Arms.Velocity), else a dry firing.
//   Testing.Arms.Velocity  Ballistics.Spawn(Entity, Vector3), postfix: the speed of each projectile while a gun fires.
//   Testing.Arms.Cases     RoundHolder.InstantiateRound, postfix: each spent case let out while a gun is under test.
// The three counting hooks only read.
//
// Steady holds a gun with the game's own switch, VirtualRigidbody.IsKinematic, and ArmsHold watches it. A compound body (a gun with its
// magazine in) is kinematic while any of its parts is, so the hold survives inserting a magazine, where setting the
// Unity body alone does not (the compound's body takes the parts' switches when it is rebuilt). The bolt's simulation
// pushes recoil into the body and never reads the body's motion back (only an ejected case takes the body's speed,
// which is then 0), so the action cycles as in a hand.
//
// A grip safety (FCGGripSafety, on the M1911A1 and other 1911s) is a selector of its own that the game moves to Safe
// every frame no hand holds the main grip. Selector and Fire press it as that hand would, for the rest of the suite.
//
// Game side (v200596): FCGGripSafety (selectorIndex), FCGSelector.SetPositionDirect, SelfLoadingFirearm (FireControlGroup, GetBarrel, GetMagazineWell, GetCyclicBolt, IsActionOpen,
// IsSafetyEngaged, SetSafetyEngaged, SetFiringMode, GetFiringMode, SetHammerCocked), FireControlGroup.targetTriggerPos,
// CyclicBolt.PosNrm, Barrel.chamber, Chamber (Loaded, LoadedRound, CanLoadRound, LoadRound), MagazineWell
// (CurrentMagazine, HasLockedMagazine, CompatibleType, TryInsertMagazine, UnlockMagazine, RemoveMagazine), Magazine
// (ContainerType, IsInserted, LoadWithRound, RoundCount, GetRound, RemoveRound), RoundData, VirtualRigidbody.IsKinematic.
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using Footlong;
using Footlong.Content;
using Footlong.FirearmModules;
using HarmonyLib;
using UnityEngine;

namespace TubeKit.Backend
{
    /// <summary>the state the hooks read and write, and what Steady holds</summary>
    internal static class ArmsState
    {
        internal const string Trigger = "Testing.Arms.Trigger", Shots = "Testing.Arms.Shots",
                              Velocity = "Testing.Arms.Velocity", Cases = "Testing.Arms.Cases",
                              ManualTrigger = "Testing.Arms.ManualTrigger", RevolverTrigger = "Testing.Arms.RevolverTrigger",
                              Handle = "Testing.Arms.Handle", Latch = "Testing.Arms.Latch";
        internal static readonly string[] Names = { Trigger, Shots, Velocity, Cases, ManualTrigger, RevolverTrigger, Handle, Latch };

        internal static readonly ArmsHookTable Table = new ArmsHookTable();
        internal static readonly Feature[] Features =
        {
            new Feature(Trigger, FeatureState.Waiting, "applied on the first Fire of a self-test run"),
            new Feature(Shots, FeatureState.Waiting, "applied on the first Fire of a self-test run"),
            new Feature(Velocity, FeatureState.Waiting, "applied on the first Fire of a self-test run"),
            new Feature(Cases, FeatureState.Waiting, "applied on the first Fire of a self-test run"),
            new Feature(ManualTrigger, FeatureState.Waiting, "applied on the first Fire of a self-test run"),
            new Feature(RevolverTrigger, FeatureState.Waiting, "applied on the first Fire of a self-test run"),
            new Feature(Handle, FeatureState.Waiting, "applied on the first Fire of a self-test run"),
            new Feature(Latch, FeatureState.Waiting, "applied on the first Fire of a self-test run"),
        };

        /// <summary>the trigger of each fire control group under test, 0 to 1</summary>
        internal static readonly Dictionary<object, float> Pull = new Dictionary<object, float>(RefComparer.Instance);
        /// <summary>what the counting hooks record, for the gun of the call that runs (one at a time)</summary>
        internal static ArmsCapture Capture;
        /// <summary>the gun inside FirearmBase.Fire now, or null</summary>
        internal static object Firing;
        /// <summary>each bolt handle a hand holds under test (ArmsAction's Testing.Arms.Handle), and the place it pulls it to, 0 to 1</summary>
        internal static readonly Dictionary<object, float> Handles = new Dictionary<object, float>(RefComparer.Instance);
        /// <summary>each break action's hinge whose top lever is held pressed under test (ArmsAction's Testing.Arms.Latch)</summary>
        internal static readonly HashSet<object> Latches = new HashSet<object>(RefComparer.Instance);
        /// <summary>what comes out of the gun during SelfTestArms.Cycle and Unload, or null</summary>
        internal static ArmsEjections Ejections;

        internal sealed class Held
        {
            internal GameObject Item;
            internal bool Virtual;
            internal bool Was;
            internal ArmsHold Watch;
        }

        internal static readonly List<Held> Steadied = new List<Held>();
        /// <summary>grip safeties held pressed for the rest of the suite (ArmsGame.PressGripSafeties)</summary>
        internal static readonly List<Behaviour> Pressed = new List<Behaviour>();
        static bool applied;

        /// <summary>applies the hooks once. Only in a self-test run</summary>
        internal static void Ensure()
        {
            if (applied || SelfTestRunner.Session == null) return;
            applied = true;
            Apply(0, h => ArmsGame.PatchTrigger(h));
            Apply(1, h => ArmsGame.PatchShots(h));
            Apply(2, h => ArmsGame.PatchVelocity(h));
            Apply(3, h => ArmsGame.PatchCases(h));
            Apply(4, h => ArmsAction.PatchManualTrigger(h));
            Apply(5, h => ArmsAction.PatchRevolverTrigger(h));
            Apply(6, h => ArmsAction.PatchHandle(h));
            Apply(7, h => ArmsAction.PatchLatch(h));
        }

        static void Apply(int i, Action<Harmony> patch)
        {
            string name = Names[i];
            var h = new Harmony(TubeKitInfo.Guid + "/" + name);
            try
            {
                patch(h);
                Table.Set(name, null);
                Features[i].SetAvailable();
            }
            catch (Exception e)
            {
                try { h.UnpatchSelf(); } catch (Exception) { }
                var inner = e is TargetInvocationException && e.InnerException != null ? e.InnerException : e;
                string why = inner.GetType().Name + ": " + inner.Message;
                Table.Set(name, why);
                Features[i].SetUnavailable("this game build is not as TubeKit knows it (" + why + ")");
                KitLog.Warning($"self-test: {name} is off: {Features[i].Reason}");
            }
        }

        /// <summary>at the suite's end: every trigger let go, every steadied item let go as it was</summary>
        internal static void EndOfSuite()
        {
            Pull.Clear();
            Handles.Clear();
            Latches.Clear();
            Capture = null;
            Ejections = null;
            Firing = null;
            try { ArmsGame.LetGoOfCranes(); } catch (Exception e) { KitLog.Debug("self-test: letting go of a revolver's crane failed: " + e.Message); }
            foreach (var s in Steadied)
            {
                try
                {
                    if (s.Watch != null) UnityEngine.Object.Destroy(s.Watch);
                    if (s.Item != null) ArmsGame.Unhold(s.Item, s.Virtual, s.Was);
                }
                catch (Exception e) { KitLog.Debug("self-test: letting go of a steadied item failed: " + e.Message); }
            }
            Steadied.Clear();
            foreach (var g in Pressed)
            {
                try { ArmsGame.ReleaseGripSafety(g); } catch (Exception) { }
            }
            Pressed.Clear();
        }
    }

    internal static class ArmsGame
    {
        static FieldInfo targetTriggerPos;
        static MethodInfo unlockMagazine;

        // ------------------------------------------------------------------------------------------------ the hooks
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void PatchTrigger(Harmony h)
        {
            targetTriggerPos = AccessTools.Field(typeof(FireControlGroup), "targetTriggerPos");
            if (targetTriggerPos == null || targetTriggerPos.FieldType != typeof(float))
                throw new MissingFieldException("FireControlGroup", "targetTriggerPos");
            var m = AccessTools.Method(typeof(FireControlGroup), "UpdateInput");
            if (m == null) throw new MissingMethodException("FireControlGroup", "UpdateInput");
            h.Patch(m, postfix: new HarmonyMethod(typeof(ArmsGame), nameof(AfterUpdateInput)));
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void PatchShots(Harmony h)
        {
            var m = AccessTools.Method(typeof(FirearmBase), "Fire", new[] { typeof(Chamber), typeof(Barrel) });
            if (m == null) throw new MissingMethodException("FirearmBase", "Fire(Chamber, Barrel)");
            h.Patch(m, prefix: new HarmonyMethod(typeof(ArmsGame), nameof(BeforeFire)), postfix: new HarmonyMethod(typeof(ArmsGame), nameof(AfterFire)),
                    finalizer: new HarmonyMethod(typeof(ArmsGame), nameof(FireFinalizer)));
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void PatchVelocity(Harmony h)
        {
            var m = AccessTools.Method(typeof(Footlong.Ballistics.Ballistics), "Spawn");
            if (m == null) throw new MissingMethodException("Ballistics", "Spawn");
            bool hasVelocity = false;
            foreach (var p in m.GetParameters()) if (p.Name == "velocity" && p.ParameterType == typeof(Vector3)) hasVelocity = true;
            if (!hasVelocity) throw new MissingMethodException("Ballistics", "Spawn(..., Vector3 velocity)");
            h.Patch(m, postfix: new HarmonyMethod(typeof(ArmsGame), nameof(AfterSpawn)));
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void PatchCases(Harmony h)
        {
            var m = AccessTools.Method(typeof(RoundHolder), "InstantiateRound");
            if (m == null) throw new MissingMethodException("RoundHolder", "InstantiateRound");
            h.Patch(m, postfix: new HarmonyMethod(typeof(ArmsGame), nameof(AfterInstantiateRound)));
        }

        static void AfterUpdateInput(FireControlGroup __instance)
        {
            try
            {
                if (__instance != null && ArmsState.Pull.Count > 0 && ArmsState.Pull.TryGetValue(__instance, out var v))
                    targetTriggerPos.SetValue(__instance, v);
            }
            catch (Exception) { }
        }

        static void BeforeFire(FirearmBase __instance)
        {
            try
            {
                var c = ArmsState.Capture;
                if (c == null || !ReferenceEquals(c.Gun, __instance)) return;
                ArmsState.Firing = __instance;
                c.BeginFire(Time.time);
            }
            catch (Exception) { }
        }

        static void AfterFire()
        {
            ArmsState.Firing = null;
        }

        static void FireFinalizer(Exception __exception, FirearmBase __instance)
        {
            try
            {
                var c = ArmsState.Capture;
                if (c != null && ReferenceEquals(c.Gun, __instance))
                {
                    if (__exception != null && c.FireErrors.Count < 50) c.FireErrors.Add(__exception.GetType().Name + ": " + __exception.Message);
                    // a shot when a projectile left during the firing. Without the velocity hook every firing counts
                    c.EndFire(!ArmsState.Table.Ok(ArmsState.Velocity));
                }
            }
            catch (Exception) { }
            ArmsState.Firing = null;
        }

        static void AfterSpawn(Vector3 velocity)
        {
            try
            {
                var c = ArmsState.Capture;
                if (c != null && ArmsState.Firing != null && ReferenceEquals(c.Gun, ArmsState.Firing) && c.Speeds.Count < 100000)
                    c.Speeds.Add(velocity.magnitude);
            }
            catch (Exception) { }
        }

        static void AfterInstantiateRound(RoundData roundData)
        {
            try
            {
                var c = ArmsState.Capture;
                if (c != null && roundData != null && roundData.fired) c.Cases++;
                var e = ArmsState.Ejections;
                if (e != null && roundData != null) { if (roundData.fired) e.Cases++; else e.Live++; }
            }
            catch (Exception) { }
        }

        // ------------------------------------------------------------------------------------------------ the gun
        /// <summary>
        /// null when the object is a gun TubeKit can fire: a self-loading gun with a fire control group (pump guns
        /// included), a bolt action, a break action, a rolling block, or a revolver. Else why not
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static string GunProblem(GameObject go)
        {
            var fb = go.GetComponent<FirearmBase>();
            if (fb == null) return $"{go.name} is not a gun";
            if (!(fb is SelfLoadingFirearm slf))
            {
                string kind = ArmsAction.Kind(go);
                if (!ActionTemplates.Supported(kind)) return $"{go.name} is {ActionTemplates.Words(kind)}, which TubeKit cannot fire";
                if (ArmsAction.TriggerOf(go) == null) return $"{go.name} has no trigger";
                return null;
            }
            if (slf.FireControlGroup == null) return $"{go.name} has no fire control group";
            return null;
        }

        /// <summary>null when the object is a self-loading gun with a fire control group, else why not (Chamber and Feed)</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static string SelfLoadingProblem(GameObject go)
        {
            var why = GunProblem(go);
            if (why != null) return why;
            if (!(go.GetComponent<FirearmBase>() is SelfLoadingFirearm))
                return $"{go.name} does not load itself: work its action with Cycle, or load it with LoadRounds";
            return null;
        }

        /// <summary>the hook that pulls the gun's trigger</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static string TriggerHook(GameObject go)
        {
            var fb = go.GetComponent<FirearmBase>();
            return fb is SelfLoadingFirearm ? ArmsState.Trigger : fb is Footlong.Revolver ? ArmsState.RevolverTrigger : ArmsState.ManualTrigger;
        }

        /// <summary>every crane a self-test held, let go</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void LetGoOfCranes()
        {
            foreach (var h in UnityEngine.Object.FindObjectsByType<ArmsCraneHold>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (h != null) UnityEngine.Object.Destroy(h);
            foreach (var h in UnityEngine.Object.FindObjectsByType<ArmsHingeHold>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (h != null) UnityEngine.Object.Destroy(h);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static object Firearm(GameObject go) => go.GetComponent<FirearmBase>();

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static object FireControl(GameObject go)
        {
            var slf = go.GetComponent<SelfLoadingFirearm>();
            return slf != null ? slf.FireControlGroup : ArmsAction.TriggerOf(go);
        }

        /// <summary>the first bolt's position, 0 closed to 1 back, or -1 when the gun has none</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static float BoltPos(GameObject go)
        {
            var slf = go != null ? go.GetComponent<SelfLoadingFirearm>() : null;
            var bolt = slf != null ? slf.GetCyclicBolt(0) : null;
            return bolt != null ? bolt.PosNrm : -1f;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static bool ActionOpen(GameObject go) => go.GetComponent<FirearmBase>().IsActionOpen();

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static bool SafetyOn(GameObject go) => go.GetComponent<FirearmBase>().IsSafetyEngaged();

        static MagazineWell Well(GameObject gun)
        {
            var fb = gun.GetComponent<FirearmBase>();
            return fb != null ? fb.GetMagazineWell(0) : null;
        }

        /// <summary>
        /// the rounds in the gun's magazine, -1 when it holds none. A gun that is not self-loading: its seated magazine,
        /// else its internal magazines together, else -1
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static int MagazineRounds(GameObject gun)
        {
            if (gun.GetComponent<SelfLoadingFirearm>() == null)
            {
                var fb = gun.GetComponent<FirearmBase>();
                var mw = fb.GetMagazineWell(0);
                if (mw != null && mw.CurrentMagazine != null) return mw.CurrentMagazine.RoundCount();
                int n = -1;
                foreach (var im in fb.GetInternalMagazines() ?? new InternalMagazine[0])
                    if (im?.Magazine != null) n = (n < 0 ? 0 : n) + im.Magazine.RoundCount();
                return n;
            }
            var w = Well(gun);
            var m = w != null ? w.CurrentMagazine : null;
            return m != null ? m.RoundCount() : -1;
        }

        // ------------------------------------------------------------------------------------------------ Steady
        /// <summary>holds an item still. False when it has no body</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static bool Hold(GameObject go, out bool isVirtual, out bool was)
        {
            var vrb = go.GetComponent<VirtualRigidbody>();
            var rb = vrb != null ? vrb.Rigidbody : go.GetComponent<Rigidbody>();
            if (rb != null && !rb.isKinematic)
            {
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }
            if (vrb != null)
            {
                isVirtual = true;
                was = vrb.IsKinematic;
                vrb.IsKinematic = true;
                return true;
            }
            isVirtual = false;
            was = false;
            if (rb == null) return false;
            was = rb.isKinematic;
            rb.isKinematic = true;
            return true;
        }

        /// <summary>
        /// puts a held item back where it was held: its body kinematic again and still, and the body moved as one so the
        /// item is at the pose. The body is the compound's when the item is part of one (a gun with its magazine in)
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Restore(GameObject go, Vector3 pos, Quaternion rot)
        {
            var vrb = go.GetComponent<VirtualRigidbody>();
            if (vrb != null && !vrb.IsKinematic) vrb.IsKinematic = true;
            var rb = vrb != null ? vrb.Rigidbody : go.GetComponent<Rigidbody>();
            var t = go.transform;
            if (rb == null)
            {
                t.SetPositionAndRotation(pos, rot);
                return;
            }
            if (!rb.isKinematic)
            {
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }
            var bt = rb.transform;
            var turn = rot * Quaternion.Inverse(t.rotation);
            var bodyRot = turn * bt.rotation;
            var bodyPos = pos + turn * (bt.position - t.position);
            bt.SetPositionAndRotation(bodyPos, bodyRot);
            rb.position = bodyPos;
            rb.rotation = bodyRot;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Unhold(GameObject go, bool isVirtual, bool was)
        {
            if (isVirtual)
            {
                var vrb = go.GetComponent<VirtualRigidbody>();
                if (vrb != null) vrb.IsKinematic = was;
                return;
            }
            var rb = go.GetComponent<Rigidbody>();
            if (rb != null) rb.isKinematic = was;
        }

        // ------------------------------------------------------------------------------------------------ magazines
        /// <summary>fills a magazine with a round item, as many as count (-1: full). Throws a sentence when it cannot</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static int Fill(GameObject go, UnityEngine.Object round, int count)
        {
            var mag = go.GetComponent<Magazine>();
            if (mag == null) throw new InvalidOperationException($"{go.name} is not a magazine");
            var def = round as ItemDef;
            if (def == null || !def.TryGetProperty<ItemRoundDef>(out _)) throw new InvalidOperationException($"{(round != null ? round.name : "the item")} is not a round");
            if (count == 0)
            {
                while (mag.RoundCount() > 0) mag.RemoveRound(0);
                return 0;
            }
            if (!mag.LoadWithRound(def, count)) throw new InvalidOperationException($"{go.name} does not take {def.name} (another caliber)");
            return mag.RoundCount();
        }

        /// <summary>seats a magazine in the gun's first well, as the game's own preloaded guns do. Null when the well took it</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static string StartInsert(GameObject gun, GameObject magGo)
        {
            var well = Well(gun);
            var mag = magGo.GetComponent<Magazine>();
            if (well == null) return $"{gun.name} has no magazine well";
            if (mag == null) return $"{magGo.name} is not a magazine";
            if (well.CurrentMagazine == mag) return null;
            if (well.CurrentMagazine != null) return $"{gun.name} already holds a magazine";
            if (mag.IsInserted) return $"{magGo.name} is in another gun";
            if (!well.CompatibleType(mag.ContainerType)) return $"{magGo.name} does not fit the well of {gun.name}";
            // as a dropped magazine, at the well's pose, as at full insertion (the well compares the axes)
            var rb = magGo.GetComponent<Rigidbody>();
            if (rb != null) rb.isKinematic = false;
            magGo.transform.SetPositionAndRotation(well.transform.position, well.transform.rotation);
            if (rb != null) { rb.position = well.transform.position; rb.rotation = well.transform.rotation; }
            Physics.SyncTransforms();
            if (well.TryInsertMagazine(mag, 1f, true)) return null;
            // refused: the magazine is not left at the well, where the well could take it in later by itself, unlocked
            magGo.transform.position = well.transform.position - well.transform.up * 0.3f;
            if (rb != null) rb.position = magGo.transform.position;
            Physics.SyncTransforms();
            return $"the well of {gun.name} refused {magGo.name}" + (mag.RecentlyRemoved ? " (it came out of a well a moment ago)" : mag.Insertable ? "" : " (the game says it cannot be inserted now)");
        }

        /// <summary>whether every well refuses the magazine for now: it came out of a well a moment ago</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static bool RecentlyRemoved(GameObject magGo)
        {
            var mag = magGo.GetComponent<Magazine>();
            return mag != null && mag.RecentlyRemoved;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static bool Locked(GameObject gun, GameObject magGo)
        {
            var well = Well(gun);
            var mag = magGo.GetComponent<Magazine>();
            return well != null && mag != null && well.CurrentMagazine == mag && well.HasLockedMagazine;
        }

        /// <summary>the magazine in the gun's first well, unlocked as its release does. Null with a reason when there is none</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static GameObject StartRelease(GameObject gun, out string why)
        {
            why = null;
            var well = Well(gun);
            if (well == null) { why = $"{gun.name} has no magazine well"; return null; }
            var mag = well.CurrentMagazine;
            if (mag == null) { why = $"{gun.name} holds no magazine"; return null; }
            unlockMagazine = unlockMagazine ?? AccessTools.Method(typeof(MagazineWell), "UnlockMagazine");
            if (unlockMagazine != null) unlockMagazine.Invoke(well, null);
            return mag.gameObject;
        }

        /// <summary>takes the magazine out when unlocking alone did not</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void FinishRelease(GameObject gun, GameObject magGo)
        {
            var well = Well(gun);
            var mag = magGo.GetComponent<Magazine>();
            if (well != null && mag != null && well.CurrentMagazine == mag) well.RemoveMagazine(false, false, false);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static bool Released(GameObject gun, GameObject magGo)
        {
            var well = Well(gun);
            var mag = magGo.GetComponent<Magazine>();
            return mag != null && !mag.IsInserted && (well == null || well.CurrentMagazine != mag);
        }

        // ------------------------------------------------------------------------------------------------ the chamber
        /// <summary>
        /// moves the magazine's top round into the empty chamber and cocks the hammer, as racking the slide does. Null when
        /// the chamber is loaded (or already was), else why not
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static string ChamberFromMagazine(GameObject gun)
        {
            var slf = gun.GetComponent<SelfLoadingFirearm>();
            var barrel = slf.GetBarrel(0);
            var chamber = barrel != null ? barrel.chamber : null;
            if (chamber == null) return $"{gun.name} has no chamber";
            if (chamber.Loaded()) return null;
            var well = slf.GetMagazineWell(0);
            var mag = well != null ? well.CurrentMagazine : null;
            if (mag == null) return $"{gun.name} holds no magazine";
            if (mag.RoundCount() == 0) return "the magazine is empty";
            var rd = mag.GetRound(0, out _);
            if (rd == null || !chamber.CanLoadRound(rd)) return "the chamber does not take the magazine's round";
            mag.RemoveRound(0);
            chamber.LoadRound(rd, true);
            slf.SetHammerCocked(true);
            return null;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static bool ChamberLoaded(GameObject gun)
        {
            var b = gun.GetComponent<SelfLoadingFirearm>().GetBarrel(0);
            return b != null && b.chamber != null && b.chamber.Loaded();
        }

        // ------------------------------------------------------------------------------------------------ the selector
        static FireControlGroup.SelectorPositionType GameMode(SelfTestFireMode mode)
        {
            switch (mode)
            {
                case SelfTestFireMode.Safe: return FireControlGroup.SelectorPositionType.Safe;
                case SelfTestFireMode.Burst: return FireControlGroup.SelectorPositionType.Burst;
                case SelfTestFireMode.Auto: return FireControlGroup.SelectorPositionType.FullAuto;
                default: return FireControlGroup.SelectorPositionType.SemiAuto;
            }
        }

        static FieldInfo gripSelectorIndex;

        /// <summary>
        /// presses the gun's grip safeties, as the hand that holds the main grip does: each FCGGripSafety (the M1911A1's,
        /// for one) moves a selector of its own to 1 every frame while the main grip is held and to 0 (Safe) otherwise,
        /// so a gun no hand holds reads Safe whatever its thumb safety says. Each is switched off for the rest of the suite
        /// and its selector put at 1, as a held grip does. Returns how many were pressed now
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static int PressGripSafeties(GameObject gun)
        {
            var slf = gun.GetComponent<SelfLoadingFirearm>();
            if (slf == null) return 0;
            int n = 0;
            foreach (var g in gun.GetComponentsInChildren<FCGGripSafety>(true))
            {
                if (g == null || !g.enabled) continue;
                gripSelectorIndex = gripSelectorIndex ?? AccessTools.Field(typeof(FCGGripSafety), "selectorIndex");
                int idx = gripSelectorIndex != null ? (int)gripSelectorIndex.GetValue(g) : -1;
                var sels = slf.FireControlGroup.Selectors;
                if (idx < 0 || sels == null || idx >= sels.Length) continue;
                g.enabled = false;
                ArmsState.Pressed.Add(g);
                sels[idx].SetPositionDirect(1f);
                n++;
            }
            return n;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void ReleaseGripSafety(Behaviour g)
        {
            if (g != null) g.enabled = true;
        }

        /// <summary>each selector's places with the one it is at starred, for a log line</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static string SelectorText(GameObject gun)
        {
            var slf = gun.GetComponent<SelfLoadingFirearm>();
            var sels = slf != null ? slf.FireControlGroup.Selectors : null;
            if (sels == null || sels.Length == 0) return "no selector";
            var grips = new List<int>();
            foreach (var g in gun.GetComponentsInChildren<FCGGripSafety>(true))
            {
                gripSelectorIndex = gripSelectorIndex ?? AccessTools.Field(typeof(FCGGripSafety), "selectorIndex");
                if (g != null && gripSelectorIndex != null) grips.Add((int)gripSelectorIndex.GetValue(g));
            }
            var parts = new List<string>();
            for (int i = 0; i < sels.Length; i++)
            {
                var ps = sels[i].SelectorPositions;
                var names = new List<string>();
                for (int k = 0; k < ps.Length; k++) names.Add(ps[k].Type + (k == sels[i].CurIndex ? "*" : ""));
                parts.Add($"selector {i}{(grips.Contains(i) ? " (grip safety)" : "")}: {string.Join(" ", names)}");
            }
            return string.Join(", ", parts);
        }

        /// <summary>whether every selector that is not on Safe has exactly one place that is not Safe</summary>
        static bool OneFiringPlace(SelfLoadingFirearm slf)
        {
            var sels = slf.FireControlGroup.Selectors;
            if (sels == null) return true;
            for (int i = 0; i < sels.Length; i++)
            {
                int firing = 0;
                foreach (var p in sels[i].SelectorPositions) if (p.Type != FireControlGroup.SelectorPositionType.Safe) firing++;
                if (firing != 1) return false;
            }
            return true;
        }

        /// <summary>
        /// sets the safety and the selector. Semi takes a SemiAuto place, else a Fire place, else the one place that is
        /// not Safe. A gun with no selector keeps its one firing mode
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void SetMode(GameObject gun, SelfTestFireMode mode)
        {
            var fb = gun.GetComponent<FirearmBase>();
            if (mode == SelfTestFireMode.Safe)
            {
                fb.SetSafetyEngaged(true);
                return;
            }
            fb.SetSafetyEngaged(false);
            // a gun that does not load itself has one way to fire: the safety off is all a hand sets
            if (!(fb is SelfLoadingFirearm)) return;
            fb.SetFiringMode(GameMode(mode));
            if (mode == SelfTestFireMode.Semi && fb.GetFiringMode() != FireControlGroup.SelectorPositionType.SemiAuto)
                fb.SetFiringMode(FireControlGroup.SelectorPositionType.Fire);
        }

        /// <summary>whether the gun reads the mode back. Semi also takes a gun whose only mode is Fire</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static bool ModeIs(GameObject gun, SelfTestFireMode mode, out string read)
        {
            var fb = gun.GetComponent<FirearmBase>();
            var now = fb.GetFiringMode();
            bool safe = fb.IsSafetyEngaged();
            read = safe ? "Safe" : now.ToString();
            switch (mode)
            {
                case SelfTestFireMode.Safe: return safe;
                case SelfTestFireMode.Semi:
                    var slf = fb as SelfLoadingFirearm;
                    if (slf == null) return !safe;
                    return !safe && (now == FireControlGroup.SelectorPositionType.SemiAuto || now == FireControlGroup.SelectorPositionType.Fire ||
                                     OneFiringPlace(slf));
                default: return !safe && now == GameMode(mode);
            }
        }
    }
}
