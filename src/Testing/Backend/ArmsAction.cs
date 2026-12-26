// What SelfTestArms needs of the game to work a gun's action as a hand does, and to fire a gun that does not load
// itself: the kind of action (ActionTemplates.KindOf), the hooks that stand in for the hand, and one driver per kind
// that opens or closes the action a step a frame. Each step is in a method that is never inlined, called inside a
// guard. Nothing here runs unless a self-test run asked for it.
//
// The hooks, each a feature of its own (ArmsState), applied with the four of ArmsGame on the first call that needs them:
//   Testing.Arms.ManualTrigger  Trigger.Update(float triggerInput), prefix: the trigger's travel of a bolt action, a break
//                               action, or a rolling block under test. The game passes the main grip's hand's trigger,
//                               and 0 while no hand holds the gun. The gun's own sear, hammer, and locks still decide
//                               whether it fires.
//   Testing.Arms.RevolverTrigger Revolver.Update, prefix, finalizer, and a transpiler: the only place a revolver reads
//                               its trigger. For a revolver under test, the main grip counts as held, and the trigger
//                               axis and touch read the test's pull. A throw while it is under test is recorded and
//                               kept out of the game's loop.
//   Testing.Arms.Handle         CyclicBoltHandle.BoltTargetPos, prefix: a handle under test (a pump's fore-end, a
//                               charging handle, a slide) is pulled toward a place with its grab point's own force, as a
//                               hand holding it does. maxPos stays 0, as a hand on a handle that is not a charging handle
//                               gives it: the game pushes the bolt only while it is short of a maxPos above 0.
//   Testing.Arms.Latch          BreakActionHingePhysical.Update(bool releaseInput, ...), prefix: the top lever of a
//                               break action under test is pressed, as the main grip's thumb presses it. The game's own
//                               code then moves the lever, unlocks the hinge, kicks the barrels open, and keeps them
//                               from latching again at once. Unlock() alone is latched shut again on the next frame.
//
// The drivers:
//   boltAction    the bolt's private setters boltUnlockNrm and boltPullNrm, a step a frame, so the game's own
//                 BoltAction.Update sees every edge it acts on: the extraction as the bolt turns up, the ejection as it
//                 comes back, the feed as it goes forward, the chambering as it turns down. Up 0.1 a frame (the game
//                 snaps a free handle home below 0.1 and up above 0.95), back and forward 0.05 a frame
//   selfLoading,  the first handle that works the first bolt, pulled back and let forward through Testing.Arms.Handle
//   pump
//   breakAction   the top lever held pressed through Testing.Arms.Latch until the hinge unlocks, then the barrels held
//                 all the way down each physics step and frame (ArmsHingeHold), and an ejector throws the shells out past
//                 its place. A push that stops short is pressed and pushed again, twice at most. Closing: Lock (the
//                 barrels shut and latched, as BeforeStore does)
//   rollingBlock  the hammer cocked, then RollingBlock.Update(hammers, barrels, true), the button's toggle: it opens and
//                 throws the shell out, or closes. Pressed once more when the block has not moved at all
// Every wait is in game time, as the game moves the actions by it (the rolling block by its own time, at most 0.05 s a
// frame), so a busy PC's slow frames are not held against the gun
//   revolver      the crane held at a place each frame after the game's own crane physics (ArmsCraneHold): open, or
//                 shut. A cylinder without a crane is always open
//
// Game side (v200599): FirearmBase (IsActionOpen, IsCocked, SetHammerCocked, GetBarrels, GetInternalMagazines,
// GetMagazineWell, itemDef), ILoadable.TryLoad, Magazine (TryLoad, RoundInsertAnimatorPlaying, RoundCount, GetRound),
// InternalMagazine.Magazine, Chamber (Loaded, LoadedRound, Eject), RoundData (ItemDef constructor, fired),
// BoltAction (boltUnlockNrm, boltPullNrm, Locked, FullyOpen), BreakActionHingePhysical (Unlock, Lock, Locked,
// HingePosNrm), RollingBlock (Update, IsOpen, PositionNrm), Revolver (Cylinder), Revolver.RevolverCylinder (chambers,
// cranePosNrm, craneVelNrm, HasCrane, IsLocked, ResetZPosVel), CyclicBoltHandle (Bolt, BoltTargetPos), CyclicBolt.PosNrm,
// Trigger.Update, GrabPoint.IsBeingHeld, InteractionHand.xrHand, Input (GetAxis1D, GetTouch).
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using Footlong;
using Footlong.Content;
using Footlong.FirearmModules;
using HarmonyLib;
using UnityEngine;
using GameInput = Footlong.Input;

namespace TubeKit.Backend
{
    /// <summary>a handle's place for Testing.Arms.Handle, and the ejections a Cycle or Unload counts</summary>
    internal sealed class ArmsEjections
    {
        internal int Cases, Live;
    }

    internal static class ArmsAction
    {
        // ------------------------------------------------------------------------------------------------ the kind
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static string Kind(GameObject gun)
        {
            var fb = gun.GetComponent<FirearmBase>();
            if (fb == null) return null;
            ItemDef def = null;
            try { def = fb.itemDef; } catch (Exception) { }
            return ActionTemplates.KindOf(gun, def);
        }

        // ------------------------------------------------------------------------------------------------ the hooks
        static FieldInfo xrHandField;

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void PatchManualTrigger(Harmony h)
        {
            var m = AccessTools.Method(typeof(Trigger), "Update", new[] { typeof(float) });
            if (m == null) throw new MissingMethodException("Trigger", "Update(float)");
            if (m.GetParameters()[0].Name != "triggerInput") throw new MissingMethodException("Trigger", "Update(float triggerInput)");
            h.Patch(m, prefix: new HarmonyMethod(typeof(ArmsAction), nameof(BeforeTriggerUpdate)));
        }

        static void BeforeTriggerUpdate(Trigger __instance, ref float triggerInput)
        {
            try
            {
                if (__instance != null && ArmsState.Pull.Count > 0 && ArmsState.Pull.TryGetValue(__instance, out var v)) triggerInput = v;
            }
            catch (Exception) { }
        }

        static MethodInfo heldGetter, axisMethod, touchMethod;
        static int replaced;
        [ThreadStatic] static Footlong.Revolver current;

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void PatchRevolverTrigger(Harmony h)
        {
            var m = AccessTools.Method(typeof(Footlong.Revolver), "Update");
            heldGetter = AccessTools.PropertyGetter(typeof(GrabPoint), "IsBeingHeld");
            xrHandField = AccessTools.Field(typeof(InteractionHand), "xrHand");
            axisMethod = AccessTools.Method(typeof(GameInput), "GetAxis1D", new[] { typeof(GameInput.XRKeyCode), typeof(GameInput.XRHand) });
            touchMethod = AccessTools.Method(typeof(GameInput), "GetTouch", new[] { typeof(GameInput.XRKeyCode), typeof(GameInput.XRHand) });
            if (m == null) throw new MissingMethodException("Revolver", "Update");
            if (heldGetter == null) throw new MissingMethodException("GrabPoint", "IsBeingHeld");
            if (xrHandField == null) throw new MissingFieldException("InteractionHand", "xrHand");
            if (axisMethod == null) throw new MissingMethodException("Input", "GetAxis1D");
            if (touchMethod == null) throw new MissingMethodException("Input", "GetTouch");
            replaced = 0;
            h.Patch(m, prefix: new HarmonyMethod(typeof(ArmsAction), nameof(BeforeRevolverUpdate)),
                    finalizer: new HarmonyMethod(typeof(ArmsAction), nameof(RevolverFinalizer)),
                    transpiler: new HarmonyMethod(typeof(ArmsAction), nameof(RevolverInput)));
            // the grip's hold, the hand's side, and the trigger's axis must each have been found
            if ((replaced & 7) != 7) throw new MissingMethodException("Revolver", "Update's trigger input (found " + replaced + ")");
        }

        static IEnumerable<CodeInstruction> RevolverInput(IEnumerable<CodeInstruction> code)
        {
            foreach (var ci in code)
            {
                if ((ci.opcode == OpCodes.Callvirt || ci.opcode == OpCodes.Call) && ci.operand is MethodInfo mi)
                {
                    if (Same(mi, heldGetter)) { ci.opcode = OpCodes.Call; ci.operand = AccessTools.Method(typeof(ArmsAction), nameof(RevolverHeld)); replaced |= 1; }
                    else if (Same(mi, axisMethod)) { ci.opcode = OpCodes.Call; ci.operand = AccessTools.Method(typeof(ArmsAction), nameof(RevolverAxis)); replaced |= 4; }
                    else if (Same(mi, touchMethod)) { ci.opcode = OpCodes.Call; ci.operand = AccessTools.Method(typeof(ArmsAction), nameof(RevolverTouch)); replaced |= 8; }
                }
                else if (ci.opcode == OpCodes.Ldfld && ci.operand is FieldInfo fi && fi.MetadataToken == xrHandField.MetadataToken && fi.Module == xrHandField.Module)
                {
                    ci.opcode = OpCodes.Call;
                    ci.operand = AccessTools.Method(typeof(ArmsAction), nameof(RevolverHand));
                    replaced |= 2;
                }
                yield return ci;
            }
        }

        /// <summary>the same method, however it was looked up</summary>
        static bool Same(MethodInfo a, MethodInfo b) => a != null && b != null && a.MetadataToken == b.MetadataToken && a.Module == b.Module;

        static bool UnderTest(out float pull)
        {
            pull = 0f;
            var r = current;
            return r != null && ArmsState.Pull.Count > 0 && ArmsState.Pull.TryGetValue(r, out pull);
        }

        static bool RevolverHeld(GrabPoint gp)
        {
            if (gp == null) return false;
            if (UnderTest(out _) && gp == current.mainGrip) return true;
            return gp.IsBeingHeld;
        }

        static GameInput.XRHand RevolverHand(InteractionHand hand) => hand != null ? hand.xrHand : default(GameInput.XRHand);

        static float RevolverAxis(GameInput input, GameInput.XRKeyCode key, GameInput.XRHand hand)
        {
            if (key == GameInput.XRKeyCode.Trigger && UnderTest(out float pull)) return pull;
            return input.GetAxis1D(key, hand);
        }

        static bool RevolverTouch(GameInput input, GameInput.XRKeyCode key, GameInput.XRHand hand)
        {
            if (key == GameInput.XRKeyCode.Trigger && UnderTest(out float pull)) return pull > 0f;
            return input.GetTouch(key, hand);
        }

        static void BeforeRevolverUpdate(Footlong.Revolver __instance) => current = __instance;

        static Exception RevolverFinalizer(Exception __exception, Footlong.Revolver __instance)
        {
            bool test = __exception != null && UnderTest(out _);
            current = null;
            if (!test) return __exception;
            var c = ArmsState.Capture;
            if (c != null && c.FireErrors.Count < 50) c.FireErrors.Add("Revolver.Update: " + __exception.GetType().Name + ": " + __exception.Message);
            return null;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void PatchHandle(Harmony h)
        {
            var m = AccessTools.Method(typeof(CyclicBoltHandle), "BoltTargetPos");
            if (m == null) throw new MissingMethodException("CyclicBoltHandle", "BoltTargetPos");
            var ps = m.GetParameters();
            if (ps.Length != 5 || ps[2].Name != "targetPos" || ps[3].Name != "forceScale" || ps[4].Name != "maxPos" || m.ReturnType != typeof(bool))
                throw new MissingMethodException("CyclicBoltHandle", "BoltTargetPos(dt, curBoltPosNrm, out targetPos, out forceScale, out maxPos)");
            h.Patch(m, prefix: new HarmonyMethod(typeof(ArmsAction), nameof(BeforeBoltTargetPos)));
        }

        static bool BeforeBoltTargetPos(CyclicBoltHandle __instance, ref float targetPos, ref float forceScale, ref float maxPos, ref bool __result)
        {
            try
            {
                if (__instance == null || ArmsState.Handles.Count == 0 || !ArmsState.Handles.TryGetValue(__instance, out var to)) return true;
                targetPos = to;
                forceScale = GrabForce(__instance);
                maxPos = 0f;
                __result = true;
                return false;
            }
            catch (Exception) { return true; }
        }

        /// <summary>the force scale of the handle's first grab point, as the game takes it for a hand on it, else 1</summary>
        static float GrabForce(CyclicBoltHandle h)
        {
            if (TemplateFields.Get<object>(h, "grabPoints", null) is System.Collections.IList gps && gps.Count > 0 && gps[0] != null)
            {
                var p = gps[0].GetType().GetProperty("GrabForceScale", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (p != null && p.GetValue(gps[0], null) is float f && f > 0f) return f;
            }
            return 1f;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void PatchLatch(Harmony h)
        {
            var m = AccessTools.Method(typeof(BreakActionHingePhysical), "Update");
            if (m == null) throw new MissingMethodException("BreakActionHingePhysical", "Update");
            var ps = m.GetParameters();
            if (ps.Length < 1 || ps[0].Name != "releaseInput" || ps[0].ParameterType != typeof(bool))
                throw new MissingMethodException("BreakActionHingePhysical", "Update(bool releaseInput, ...)");
            h.Patch(m, prefix: new HarmonyMethod(typeof(ArmsAction), nameof(BeforeHingeUpdate)));
        }

        static void BeforeHingeUpdate(BreakActionHingePhysical __instance, ref bool releaseInput)
        {
            try
            {
                if (__instance != null && ArmsState.Latches.Count > 0 && ArmsState.Latches.Contains(__instance)) releaseInput = true;
            }
            catch (Exception) { }
        }

        // ------------------------------------------------------------------------------------------------ the trigger
        /// <summary>what Fire pulls for a gun that is not self-loading: its Trigger module, or the revolver itself</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static object TriggerOf(GameObject gun)
        {
            var fb = gun.GetComponent<FirearmBase>();
            if (fb is Footlong.Revolver) return fb;
            return TemplateFields.Get<object>(fb, "trigger", null);
        }

        // ------------------------------------------------------------------------------------------------ rounds
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static bool IsGun(GameObject go) => go.GetComponent<FirearmBase>() != null;

        /// <summary>the live rounds in the gun: its chambers, its internal magazines, and its seated magazine</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static int LiveRounds(GameObject gun)
        {
            var fb = gun.GetComponent<FirearmBase>();
            int n = 0;
            foreach (var ch in ChamberList(fb)) if (ch.Loaded() && ch.LoadedRound() != null && !ch.LoadedRound().fired) n++;
            foreach (var mag in Magazines(fb)) n += Live(mag);
            foreach (var c in Carriers(gun))
            {
                var m = c.GetType().GetMethod("GetRound", BindingFlags.Instance | BindingFlags.Public, null, Type.EmptyTypes, null);
                if (Call(c, "HasRound") && m?.Invoke(c, null) is RoundData rd && !rd.fired) n++;
            }
            return n;
        }

        static int Live(Magazine mag)
        {
            int n = 0;
            for (int i = 0; i < mag.RoundCount(); i++)
            {
                var rd = mag.GetRound(i, out _);
                if (rd != null && !rd.fired) n++;
            }
            return n;
        }

        static List<Magazine> Magazines(FirearmBase fb)
        {
            var list = new List<Magazine>();
            foreach (var im in fb.GetInternalMagazines() ?? new InternalMagazine[0]) if (im?.Magazine != null && !list.Contains(im.Magazine)) list.Add(im.Magazine);
            var w = fb.GetMagazineWell(0);
            if (w != null && w.CurrentMagazine != null && !list.Contains(w.CurrentMagazine)) list.Add(w.CurrentMagazine);
            return list;
        }

        /// <summary>every chamber the gun fires from: each barrel's, and a revolver's cylinder</summary>
        static List<Chamber> ChamberList(FirearmBase fb)
        {
            var list = new List<Chamber>();
            if (fb is Footlong.Revolver r)
            {
                foreach (var c in r.Cylinder.chambers) if (c != null) list.Add(c);
                return list;
            }
            foreach (var b in fb.GetBarrels() ?? new Barrel[0]) if (b?.chamber != null && !list.Contains(b.chamber)) list.Add(b.chamber);
            return list;
        }

        /// <summary>whether the chamber the hammer strikes next holds a live round: barrel 0's, a revolver's in line</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static bool Chambered(GameObject gun)
        {
            var fb = gun.GetComponent<FirearmBase>();
            var b = fb.GetBarrel(0);
            var ch = b?.chamber;
            return ch != null && ch.Loaded() && ch.LoadedRound() != null && !ch.LoadedRound().fired;
        }

        /// <summary>
        /// one loose round put in as a hand does, through the game's own loading: into an internal magazine that takes it,
        /// else into the gun's chambers. Null when it went in, else why not (the action closed, full, another caliber).
        /// busy: the magazine's insert is still running, so try again in a moment
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static string LoadOne(GameObject gun, UnityEngine.Object item, out bool busy)
        {
            busy = false;
            var fb = gun.GetComponent<FirearmBase>();
            var round = item as ItemDef;
            if (round == null || !round.TryGetProperty<ItemRoundDef>(out _)) return (item != null ? item.name : "the item") + " is not a round";
            var rd = new RoundData(round);
            foreach (var mag in Magazines(fb))
            {
                if (!mag.IsInternal) continue;
                if (mag.RoundInsertAnimatorPlaying) { busy = true; return "the magazine is still taking the last round"; }
                if (mag.TryLoad(rd, null, null)) return null;
            }
            if (fb is ILoadable l && l.TryLoad(rd, null, null)) return null;
            return fb.IsActionOpen() ? "the gun did not take it (full, or another caliber)" : "the gun did not take it: its action is closed";
        }

        // ------------------------------------------------------------------------------------------------ out of the gun
        /// <summary>
        /// every round and case taken out of the open chambers, as a hand plucks them or pushes a revolver's ejector rod.
        /// Null when the action is open, else why not
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static string Unload(GameObject gun, ArmsEjections counted)
        {
            var fb = gun.GetComponent<FirearmBase>();
            if (!fb.IsActionOpen()) return "its action is closed";
            var list = ChamberList(fb);
            var rev = fb as Footlong.Revolver;
            for (int i = 0; i < list.Count; i++)
            {
                var ch = list[i];
                if (!ch.Loaded()) continue;
                var rd = ch.LoadedRound();
                bool fired = rd != null && rd.fired;
                var round = ch.Eject(true);
                if (rev != null) rev.Cylinder.ResetZPosVel(i);
                if (round == null) continue;
                if (fired) counted.Cases++; else counted.Live++;
            }
            return null;
        }

        // ------------------------------------------------------------------------------------------------ for the log
        /// <summary>the trigger's travel, 0 to 1: the Trigger module's, a revolver's own. -1 when not read</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static float TriggerPos(GameObject gun)
        {
            var fb = gun.GetComponent<FirearmBase>();
            if (fb is Footlong.Revolver) return TemplateFields.Get(fb, "triggerPosNrm", -1f);
            return TemplateFields.Get<Trigger>(fb, "trigger", null)?.PosNrm ?? -1f;
        }

        /// <summary>
        /// one frame of a pull on a bolt action, for a dry pull's log line: the bolt locked (L) or not (U), the striker's
        /// place, the bolt's cam on it, and the trigger's travel. Null for another kind
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static string BoltFrame(GameObject gun)
        {
            var fb = gun.GetComponent<FirearmBase>() as BoltActionFirearm;
            if (fb == null) return null;
            var ba = fb.boltAction;
            var hc = TemplateFields.Get<HammerCollection>(fb, "hammers", null);
            var h = hc != null && hc.Count > 0 ? hc[0] : null;
            return $"{(ba.Locked ? "L" : "U")} striker {(h != null ? h.PosNrm : -1f):F2} cam {ba.hammerPositionNrm:F2} trigger {TriggerPos(gun):F2} {TemplateFields.Get<object>(ba, "cockingType", null)}";
        }

        /// <summary>what a pull meets, in a few words for a log line</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static string State(GameObject gun)
        {
            var fb = gun.GetComponent<FirearmBase>();
            return $"cocked {fb.IsCocked()}, action {(fb.IsActionOpen() ? "open" : "closed")} at {ActionPosition(gun):F2}, a live round chambered {Chambered(gun)}, safety {(fb.IsSafetyEngaged() ? "on" : "off")}";
        }

        // ------------------------------------------------------------------------------------------------ how far open
        /// <summary>
        /// how far the action is open, 0 closed to 1 open: a bolt's pull (a bolt action's turned up is 0.1 of it), a
        /// self-loading gun's or pump's bolt, a break action's hinge, a rolling block's block, a revolver's crane (a
        /// cylinder with no crane is always 1). -1 when the gun has none of these
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static float ActionPosition(GameObject gun)
        {
            var fb = gun.GetComponent<FirearmBase>();
            switch (fb)
            {
                case SelfLoadingFirearm slf: { var b = slf.GetCyclicBolt(0); return b != null ? b.PosNrm : -1f; }
                case BoltActionFirearm _:
                {
                    var ba = TemplateFields.Get<BoltAction>(fb, "boltAction", null);
                    return ba == null ? -1f : Mathf.Clamp01(ba.boltPullNrm * 0.9f + ba.boltUnlockNrm * 0.1f);
                }
                case BreachLoadingFirearm blf:
                    if (blf.breachLoadingType == BreachLoadingFirearm.BreachLoadingTypes.RollingBlock) return blf.rollingBlock != null ? blf.rollingBlock.PositionNrm : -1f;
                    return blf.breakActionHinge != null ? (blf.breakActionHinge.Locked ? 0f : blf.breakActionHinge.HingePosNrm) : -1f;
                case Footlong.Revolver r: return r.Cylinder.HasCrane ? r.Cylinder.cranePosNrm : 1f;
            }
            return -1f;
        }

        // ------------------------------------------------------------------------------------------------ the hammer
        /// <summary>
        /// cocks the hammer. Null when it was, else why not: a revolver's hammer is held back only by a thumb on its
        /// hammer grab point, and its own update sets the hammer from the trigger and that thumb every frame, so a
        /// hammer set back from code falls at once. Fire a revolver double action
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static string Cock(GameObject gun)
        {
            var fb = gun.GetComponent<FirearmBase>();
            if (fb is Footlong.Revolver)
                return "a revolver's hammer stays back only under a thumb on it, which TubeKit cannot give from the desktop. Fire it double action";
            fb.SetHammerCocked(true);
            return null;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static bool Cocked(GameObject gun) => gun.GetComponent<FirearmBase>().IsCocked();

        // ------------------------------------------------------------------------------------------------ the drivers
        /// <summary>opens or closes a gun's action a step a frame. Step returns true when it is done or has failed (Problem)</summary>
        internal abstract class Driver
        {
            internal string Problem;
            /// <summary>what a driver that waits on the game's own state waited for, and where it ended, for one log line when it is done</summary>
            internal string Note;
            internal abstract bool Step();
            internal virtual void End() { }
        }

        /// <summary>the driver of the gun's kind, or null with why</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static Driver Start(GameObject gun, bool open, out string why)
        {
            why = null;
            string kind = Kind(gun);
            var fb = gun.GetComponent<FirearmBase>();
            switch (kind)
            {
                case ActionTemplates.BoltAction: return new BoltDriver(fb, open);
                case ActionTemplates.BreakAction: return new BreakDriver((BreachLoadingFirearm)fb, open);
                case ActionTemplates.RollingBlock: return new RollingDriver((BreachLoadingFirearm)fb, open);
                case ActionTemplates.Revolver: return new CraneDriver((Footlong.Revolver)fb, open);
                case ActionTemplates.SelfLoading:
                case ActionTemplates.Pump:
                {
                    var slf = (SelfLoadingFirearm)fb;
                    var bolt = slf.GetCyclicBolt(0);
                    CyclicBoltHandle handle = null;
                    foreach (var hd in gun.GetComponentsInChildren<CyclicBoltHandle>(true))
                        if (hd != null && hd.Bolt == bolt) { handle = hd; break; }
                    if (bolt == null || handle == null) { why = gun.name + " has no handle that works its bolt"; return null; }
                    // the SPAS-12 (v200609): in its semi-automatic mode its pump is locked forward and its bolt handle is
                    // off, so the bolt is worked in its pump mode, and the gun goes back to semi-automatic once it is closed.
                    // Its action lock (the Quick-Safety) holds a closed bolt at its fire position: a falling hammer puts it
                    // to safe, the rising carrier to fire
                    var pump = SpasPump.Of(gun);
                    if (pump != null)
                    {
                        // the hand draws the pump back, the bolt handle on the pump's own object
                        var ph = pump.Handle;
                        if (ph != null && ph.Bolt == bolt) handle = ph;
                        return new SpasDriver(pump, new HandleDriver(bolt, handle, open), bolt, open);
                    }
                    return new HandleDriver(bolt, handle, open);
                }
            }
            why = gun.name + " is " + ActionTemplates.Words(kind) + ", whose action TubeKit cannot work";
            return null;
        }

        static readonly PropertyInfo unlockProp = typeof(BoltAction).GetProperty("boltUnlockNrm", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        static readonly PropertyInfo pullProp = typeof(BoltAction).GetProperty("boltPullNrm", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

        sealed class BoltDriver : Driver
        {
            readonly BoltAction bolt;
            readonly FirearmBase fb;
            readonly bool open;
            float unlock, pull, t0 = -1f, settled = -1f;
            int phase;

            internal BoltDriver(FirearmBase fb, bool open)
            {
                this.fb = fb;
                bolt = TemplateFields.Get<BoltAction>(fb, "boltAction", null);
                this.open = open;
                if (bolt == null || unlockProp?.SetMethod == null || pullProp?.SetMethod == null) { Problem = "the bolt is not as TubeKit knows it"; return; }
                unlock = bolt.boltUnlockNrm;
                pull = bolt.boltPullNrm;
            }

            void Set(PropertyInfo p, float v) => p.SetValue(bolt, Mathf.Clamp01(v), null);

            internal override bool Step()
            {
                if (Problem != null) return true;
                // game time: a busy PC's slow frames step the bolt as often, and the game moves it by game time
                if (t0 < 0f) t0 = Time.time;
                if (Time.time - t0 > 8f)
                {
                    Problem = $"the bolt was still moving after 8 s of game time (turned up {bolt.boltUnlockNrm:F2}, back {bolt.boltPullNrm:F2})";
                    return true;
                }
                // one step a frame: the game's BoltAction.Update runs once a frame, before this, and acts on each edge
                if (open)
                {
                    if (phase == 0) { unlock = unlock < 0.1f ? 0.15f : unlock + 0.1f; Set(unlockProp, unlock); if (unlock >= 1f) phase = 1; return false; }
                    if (phase == 1) { pull += 0.05f; Set(pullProp, pull); if (pull >= 1f) phase = 2; return false; }
                    // open when the game reads it open, a moment after
                    if (!bolt.FullyOpen) return Wait($"the bolt did not stay open (turned up {bolt.boltUnlockNrm:F2}, back {bolt.boltPullNrm:F2})");
                    return Hold();
                }
                if (phase == 0) { pull -= 0.05f; Set(pullProp, pull); if (pull <= 0f) phase = 1; return false; }
                if (phase == 1) { unlock = unlock > 0.95f ? 0.9f : unlock - 0.1f; Set(unlockProp, unlock); if (unlock <= 0f) phase = 2; return false; }
                // closed when the game reads it locked and its striker cocked
                if (!bolt.Locked) return Wait($"the bolt did not close and lock (turned up {bolt.boltUnlockNrm:F2}, back {bolt.boltPullNrm:F2})");
                if (!fb.IsCocked()) return Wait($"the bolt closed and locked, and the gun reads its striker down (the bolt's striker at {bolt.hammerPositionNrm:F2})");
                return Hold();
            }

            /// <summary>the state is not there yet: wait for it up to 1 s of game time, then say why</summary>
            bool Wait(string why)
            {
                settled = -1f;
                if (waitFrom < 0f) waitFrom = Time.time;
                if (Time.time - waitFrom < 1f) return false;
                Problem = why;
                return true;
            }

            /// <summary>the state is there: done once it has held for 0.1 s of game time</summary>
            bool Hold()
            {
                waitFrom = -1f;
                if (settled < 0f) settled = Time.time;
                return Time.time - settled >= 0.1f;
            }

            float waitFrom = -1f;
        }

        /// <summary>the round carriers of a gun (a pump's lifter): each one's object, read once</summary>
        static List<object> Carriers(GameObject gun)
        {
            var list = new List<object>();
            foreach (var l in gun.GetComponentsInChildren<MagazineCarrierLifter>(true))
                if (TemplateFields.Get<object>(l, "roundCarriers", null) is System.Collections.IList cs)
                    foreach (var c in cs) if (c != null) list.Add(c);
            return list;
        }

        static bool Call(object o, string method)
        {
            var m = o.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.Public, null, Type.EmptyTypes, null);
            return m != null && m.Invoke(o, null) is bool b && b;
        }

        /// <summary>whether a carrier's motion of a round from the tube onto it is done (RoundCarrier.roundFeedState)</summary>
        static bool FeedDone(object carrier)
        {
            object st = TemplateFields.Get<object>(carrier, "roundFeedState", null);
            if (st == null) return true;
            return !TemplateFields.Get(st, "active", false) || TemplateFields.Get(st, "t", 1f) >= 1f;
        }

        /// <summary>what each carrier reports, for a problem's sentence</summary>
        static string CarrierText(List<object> carriers)
        {
            var parts = new List<string>();
            foreach (var c in carriers)
            {
                var mag = TemplateFields.Get<Magazine>(c, "connectedMagazine", null);
                parts.Add($"a round on it {Call(c, "HasRound")}, its feed done {FeedDone(c)}, {(mag != null ? mag.RoundCount().ToString() : "no")} round(s) in its tube");
            }
            return parts.Count == 0 ? "the gun has no carrier" : string.Join("; ", parts.ToArray());
        }

        /// <summary>whether a carrier has a magazine with a round in it to lift</summary>
        static bool HasRoundToLift(object carrier)
        {
            var mag = TemplateFields.Get<Magazine>(carrier, "connectedMagazine", null);
            return mag != null && mag.RoundCount() > 0;
        }

        sealed class HandleDriver : Driver
        {
            readonly CyclicBolt bolt;
            readonly CyclicBoltHandle handle;
            readonly bool open;
            readonly List<object> carriers;
            readonly bool lift;
            float target, t0 = -1f, there = -1f;
            int frames;

            const float Overshoot = 1.25f;

            internal HandleDriver(CyclicBolt bolt, CyclicBoltHandle handle, bool open)
            {
                this.bolt = bolt;
                this.handle = handle;
                this.open = open;
                target = bolt.PosNrm;
                carriers = Carriers(handle.gameObject.GetComponentInParent<FirearmBase>().gameObject);
                // a carrier lifts a round when it has one to lift as the stroke opens
                lift = open && carriers.Exists(HasRoundToLift);
            }

            internal override bool Step()
            {
                if (t0 < 0f) t0 = Time.time;
                frames++;
                // a hand pulls a little past the stop, so the bolt is pushed all the way there
                target = open ? Mathf.Min(Overshoot, target + 0.08f) : Mathf.Max(-Overshoot + 1f, target - 0.08f);
                ArmsState.Handles[handle] = target;
                bool atStop = open ? bolt.PosNrm >= 0.99f : bolt.PosNrm <= 0.01f;
                if (atStop && (open ? target >= 1f : target <= 0f))
                {
                    if (there < 0f) there = Time.time;
                    // open: the hand stays back until a carrier has taken a round from the tube and its feed motion is
                    // done, as a hand finishes its stroke before it pushes (the carrier lifts it as the bolt comes
                    // forward). Closed: until no carrier holds a round any more
                    bool ready = open ? !lift || carriers.Exists(c => Call(c, "HasRound") && FeedDone(c))
                                      : !carriers.Exists(c => Call(c, "HasRound"));
                    if (ready && Time.time - there >= 0.1f) return true;
                    if (Time.time - there > 1.5f)
                    {
                        Problem = open ? "the fore-end is back, and no carrier took a round from the tube (" + CarrierText(carriers) + ")"
                                       : "the fore-end is forward, and the round stayed on the carrier, short of the chamber";
                        return true;
                    }
                    return false;
                }
                there = -1f;
                // the hand moves a step a frame: on a busy PC's slow frames it gets its 40 steps before it is judged
                if (Time.time - t0 > 2f && frames > 40)
                {
                    Problem = open ? $"the bolt did not come back (at {bolt.PosNrm:F2}): its action lock may hold it while the hammer is cocked. Pull the trigger first, as the gun's release does"
                                   : $"the bolt did not go forward (at {bolt.PosNrm:F2})";
                    return true;
                }
                return false;
            }

            internal override void End()
            {
                // the hand lets go when the action is closed, and keeps the handle back when it is open
                if (!open) ArmsState.Handles.Remove(handle);
            }
        }

        /// <summary>
        /// the SPAS-12's pump (SPASPumpHandle, game build v200609 and newer, read by name): its position, 0 forward in the
        /// semi-automatic mode, 1 and more in the pump mode, where the pump moves with the bolt and the bolt handle is on.
        /// The mode is set through the pump's own saved state, as a save brings it back, since the button that unlocks it
        /// needs a hand holding the pump
        /// </summary>
        internal sealed class SpasPump
        {
            static readonly Type type = AccessTools.TypeByName("Footlong.SPASPumpHandle");
            static readonly Type saved = type != null ? type.GetNestedType("SavedState", BindingFlags.Public | BindingFlags.NonPublic) : null;
            readonly Component pump;

            SpasPump(Component pump) { this.pump = pump; }

            internal static SpasPump Of(GameObject gun)
            {
                if (type == null || saved == null) return null;
                var c = gun.GetComponentInChildren(type, true);
                return c != null ? new SpasPump(c) : null;
            }

            internal float Position => TemplateFields.Get(pump, "_posNrm", 0f);
            internal CyclicBoltHandle Handle => pump.GetComponent<CyclicBoltHandle>();
            internal bool PumpMode => Position >= 0.5f;

            internal void Set(float pos)
            {
                var s = (Footlong.Serialization.SavedStateBase)Activator.CreateInstance(saved, true);
                saved.GetField("PosNrm", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).SetValue(s, pos);
                ((Footlong.Serialization.ISavableState)pump).RestoreState(null, s);
            }
        }

        /// <summary>the guns the drivers put in the SPAS-12's pump mode, to put back in semi-automatic when closed</summary>
        static readonly HashSet<object> pumpModeByDriver = new HashSet<object>(RefComparer.Instance);

        /// <summary>
        /// the SPAS-12's action: the pump mode first, when the gun is in its semi-automatic mode, then the bolt handle as on
        /// any pump gun. Closing puts back the semi-automatic mode that opening left, once the bolt is home
        /// </summary>
        sealed class SpasDriver : Driver
        {
            readonly SpasPump pump;
            readonly HandleDriver inner;
            readonly CyclicBolt bolt;
            readonly bool open;
            float t0 = -1f;
            int phase;

            internal SpasDriver(SpasPump pump, HandleDriver inner, CyclicBolt bolt, bool open)
            {
                this.pump = pump;
                this.inner = inner;
                this.bolt = bolt;
                this.open = open;
            }

            internal override bool Step()
            {
                if (t0 < 0f) t0 = Time.time;
                if (phase == 0)
                {
                    if (open && !pump.PumpMode)
                    {
                        if (bolt.PosNrm > 0.01f) { Problem = $"the SPAS-12 is in its semi-automatic mode with its bolt open (at {bolt.PosNrm:F2}): its pump cannot unlock"; return true; }
                        pump.Set(1f);
                        pumpModeByDriver.Add(bolt);
                    }
                    phase = 1;
                    return false;
                }
                if (phase == 1)
                {
                    // the pump's own update turns the bolt handle on a frame later
                    if (open && !pump.PumpMode)
                    {
                        if (Time.time - t0 > 1f) { Problem = $"the SPAS-12's pump did not stay in its pump mode (at {pump.Position:F2})"; return true; }
                        return false;
                    }
                    phase = 2;
                }
                if (phase == 2)
                {
                    bool done = inner.Step();
                    if (!done) return false;
                    Problem = inner.Problem;
                    if (Problem != null) Problem += ". Take the SPAS-12's safety off with Selector before working its action. The SPAS-12 then: " + State();
                    if (Problem != null || open || !pumpModeByDriver.Remove(bolt)) return true;
                    pump.Set(0f);
                    phase = 3;
                    return false;
                }
                if (pump.PumpMode) { Problem = $"the SPAS-12's pump did not go back to its semi-automatic mode (at {pump.Position:F2})"; return true; }
                return true;
            }

            internal override void End() => inner.End();

            /// <summary>what holds a SPAS-12's bolt, for the problem's sentence: its pump, hammer, selectors, and carrier</summary>
            string State()
            {
                var parts = new List<string> { $"pump at {pump.Position:F2}" };
                try
                {
                    var slf = bolt.firearm as SelfLoadingFirearm;
                    var fcg = slf != null ? slf.FireControlGroup : null;
                    if (fcg != null)
                    {
                        parts.Add($"hammer at {fcg.Hammer.PosNrm:F2}");
                        var sels = fcg.Selectors;
                        for (int i = 0; sels != null && i < sels.Length; i++)
                            parts.Add($"selector {i} at {sels[i].PosNrm:F2} ({sels[i].CurPosition.Type})");
                    }
                    foreach (var l in bolt.firearm.GetComponentsInChildren<MagazineCarrierLifter>(true))
                        parts.Add($"carrier at {TemplateFields.Get(l, "animPosNrm", float.NaN):F2}, highest {TemplateFields.Get(l, "highestAnimPosNrm", float.NaN):F2}");
                    foreach (var h in bolt.firearm.GetComponentsInChildren<CyclicBoltHandle>(true))
                        parts.Add($"bolt handle {h.name} {(h.enabled ? "on" : "off")}");
                }
                catch (Exception e) { parts.Add(e.GetType().Name); }
                return string.Join(", ", parts.ToArray());
            }
        }

        static readonly FieldInfo recentlyBroken = typeof(BreakActionHingePhysical).GetField("_recentlyBroken", BindingFlags.Instance | BindingFlags.NonPublic);
        static readonly FieldInfo openThresholdField = typeof(BreakActionHingePhysical).GetField("_fullyOpenThresholdNrm", BindingFlags.Instance | BindingFlags.NonPublic);
        static readonly FieldInfo maxAngleField = typeof(BreakActionHingePhysical).GetField("_maxAngle", BindingFlags.Instance | BindingFlags.NonPublic);

        sealed class BreakDriver : Driver
        {
            readonly BreakActionHingePhysical hinge;
            readonly BreachLoadingFirearm gun;
            readonly bool open;
            float t0 = -1f, unlatched = -1f;

            internal BreakDriver(BreachLoadingFirearm gun, bool open)
            {
                this.gun = gun;
                hinge = gun.breakActionHinge;
                this.open = open;
                if (hinge == null) Problem = "the gun has no hinge";
            }

            internal override bool Step()
            {
                if (Problem != null) return true;
                if (t0 < 0f)
                {
                    t0 = Time.time;
                    if (open) ArmsState.Latches.Add(hinge);
                    else
                    {
                        // the hand lets go of the barrels, and shuts them
                        var hold = gun.GetComponent<ArmsHingeHold>();
                        if (hold != null) UnityEngine.Object.DestroyImmediate(hold);
                        if (!hinge.Locked) hinge.Lock();
                    }
                    return false;
                }
                if (!open)
                {
                    // closed once the game has read the hinge latched for 0.1 s of game time
                    if (!hinge.Locked) closedSince = -1f;
                    else if (closedSince < 0f) closedSince = Time.time;
                    if (closedSince >= 0f && Time.time - closedSince >= 0.1f) return true;
                    if (Time.time - t0 > 2f) { Problem = $"the barrels did not close and latch in 2 s of game time (at {hinge.HingePosNrm:F2} of the way)"; return true; }
                    return false;
                }
                // 1. the top lever pressed (Testing.Arms.Latch) until the game unlatches the hinge. A gun whose lever the
                // game will not move without a hand in it is unlatched by the game's own steps of a full press: Unlock,
                // and the short time it does not latch again
                if (hinge.Locked)
                {
                    if (Time.time - t0 < 0.6f) return false;
                    ArmsState.Latches.Remove(hinge);
                    try
                    {
                        hinge.Unlock();
                        object timer = recentlyBroken?.GetValue(hinge);
                        timer?.GetType().GetMethod("Set", new[] { typeof(float) })?.Invoke(timer, new object[] { 0.3f });
                        if (timer != null) recentlyBroken.SetValue(hinge, timer);
                    }
                    catch (Exception e) { Problem = "the barrels could not be unlatched: " + e.GetType().Name + ": " + e.Message; return true; }
                    if (hinge.Locked) { Problem = "the top lever was pressed for 0.6 s, and the barrels stayed latched"; return true; }
                    return false;
                }
                if (unlatched < 0f) { unlatched = Time.time; last = hinge.HingePosNrm; movedAt = Time.time; }
                if (firstUnlatched < 0f) firstUnlatched = Time.time;
                if (Time.time - unlatched > 0.2f) ArmsState.Latches.Remove(hinge);
                // 2. the barrels tipped down and held all the way down (ArmsHingeHold), as a hand tips them and holds them
                // while it loads, from the moment they are unlatched. The holder sets the angle after the game's physics
                // each physics step and each frame. The game's ejector throws the shells out as they pass its place (0.8).
                // The wait is on the hinge's own state, not on a time: done when the game has read the barrels unlatched,
                // past its open threshold, and past the ejector's place for 0.2 s of game time (dips shorter than 0.1 s
                // while they tremble at their stop do not count). While the barrels still
                // swing the wait goes on; barrels that stopped short (still for 0.5 s) or latched again are pushed again,
                // twice at most; the whole wait is capped at 6 s of game time from the first unlatching
                float now = hinge.HingePosNrm;
                if (now > peak) peak = now;
                if (Mathf.Abs(now - last) > 0.003f) movedAt = Time.time;
                last = now;
                Hold();
                // open for the hold time, read on the game's own reading. Barrels at their stop tremble, and the game's
                // reading of a frame may dip below its threshold as the hinge's spring bounces them off the stop: a dip
                // shorter than 0.1 s of game time does not restart the hold. Barrels that fall short for longer do
                bool isOpen = !hinge.Locked && hinge.IsFullyOpen && peak >= OpenAt;
                if (isOpen)
                {
                    if (openSince < 0f) openSince = Time.time;
                    openAt = Time.time;
                    longestOpen = Mathf.Max(longestOpen, Time.time - openSince);
                }
                else if (Time.time - openAt > 0.1f) openSince = -1f;
                if (isOpen && openSince >= 0f && Time.time - openSince >= 0.2f)
                {
                    ArmsState.Latches.Remove(hinge);
                    Note = $"the barrels are open: waited {Time.time - firstUnlatched:F1} s of game time for the hinge to pass the game's open threshold ({OpenThreshold():F2}) "
                           + $"and the ejector's place ({OpenAt:F2}); it ended at {now:F2} of the way, the hinge at {Angle():F1} of its {MaxAngle():F1} degrees"
                           + (pushes.Count > 0 ? ", " + string.Join(", ", pushes.ToArray()) : "");
                    return true;
                }
                bool swinging = Time.time - movedAt < 0.5f;
                bool stuck = hinge.Locked || (!hinge.IsFullyOpen && !swinging && Time.time - unlatched > 0.5f);
                if (stuck && retries < 2 && Time.time - firstUnlatched < Cap - 1f)
                {
                    retries++;
                    var hold = gun.GetComponent<ArmsHingeHold>();
                    if (hold != null) UnityEngine.Object.DestroyImmediate(hold);
                    ArmsState.Latches.Add(hinge);
                    t0 = Time.time;
                    unlatched = -1f;
                    pushes.Add($"pushed again at {now:F2} of the way ({(hinge.Locked ? "latched again" : "stopped short")})");
                    return false;
                }
                if (Time.time - firstUnlatched > Cap || (stuck && retries >= 2 && Time.time - unlatched > 1f))
                {
                    ArmsState.Latches.Remove(hinge);
                    var body = hinge.BarrelGameObject != null ? hinge.BarrelGameObject.GetComponent<Rigidbody>() : null;
                    Problem = $"the barrels did not come to rest open: waited {Time.time - firstUnlatched:F1} s of game time for the hinge to pass the game's open threshold "
                              + $"({OpenThreshold():F2}) and the ejector's place ({OpenAt:F2}), and it ended at {now:F2} of the way (the furthest {peak:F2}, "
                              + $"the hinge at {Angle():F1} of its {MaxAngle():F1} degrees), {(swinging ? "still swinging" : "still")}, read open for at most {longestOpen:F2} s at a time, {(hinge.Locked ? "latched" : "unlatched")}, the game reads them "
                              + $"{(hinge.IsFullyOpen ? "fully open" : "not fully open")}, the barrels' body {(body == null ? "none" : body.isKinematic ? "kinematic" : "moving")}"
                              + (pushes.Count > 0 ? ", " + string.Join(", ", pushes.ToArray()) : "");
                    return true;
                }
                return false;
            }

            /// <summary>the hand's hold of the barrels all the way down, added once a push starts</summary>
            void Hold()
            {
                var hold = gun.GetComponent<ArmsHingeHold>() ?? gun.gameObject.AddComponent<ArmsHingeHold>();
                hold.Hinge = hinge;
                hold.Angle = MaxAngle();
                if (!hinge.Locked && !hinge.IsFullyOpen) hinge.SetHingeAngle(MaxAngle());
            }

            float Angle()
            {
                try { return hinge.GetHingeAngle(); } catch (Exception) { return float.NaN; }
            }

            float last, movedAt = -1f, firstUnlatched = -1f, closedSince = -1f;
            int retries;
            const float Cap = 6f;

            /// <summary>the game's own open threshold of the hinge (BreakActionHingePhysical._fullyOpenThresholdNrm)</summary>
            float OpenThreshold() => openThresholdField != null ? (float)openThresholdField.GetValue(hinge) : float.NaN;
            readonly List<string> pushes = new List<string>();
            float peak, openSince = -1f, openAt = -1f, longestOpen;

            float MaxAngle() => maxAngleField != null ? (float)maxAngleField.GetValue(hinge) : 30f;

            internal override void End() => ArmsState.Latches.Remove(hinge);

            /// <summary>where the barrels count as open: they passed the place where the game's ejector throws the shells out (0.8)</summary>
            const float OpenAt = 0.8f;
        }

        sealed class RollingDriver : Driver
        {
            readonly BreachLoadingFirearm gun;
            readonly RollingBlock block;
            readonly bool open;
            float t0 = -1f;

            internal RollingDriver(BreachLoadingFirearm gun, bool open)
            {
                this.gun = gun;
                block = gun.rollingBlock;
                this.open = open;
                if (block == null) Problem = "the gun has no rolling block";
            }

            internal override bool Step()
            {
                if (Problem != null) return true;
                if (t0 < 0f)
                {
                    t0 = Time.time;
                    from = block.PositionNrm;
                    // the block moves only on a cocked hammer, as a thumb cocks it first
                    if (!gun.IsCocked()) gun.SetHammerCocked(true);
                    return false;
                }
                // the time the block itself sees: the game moves it by each frame's time, at most 0.05 s a frame, so a
                // busy PC's slow frames move it less per second
                seen += Mathf.Min(Time.deltaTime, 0.05f);
                bool isOpen = block.IsOpen();
                if (seen < 0.05f) return false;
                if (open ? isOpen && block.PositionNrm > 0.9f : !isOpen && block.PositionNrm < 0.05f)
                {
                    if (doneAt < 0f) doneAt = seen;
                    return seen - doneAt >= 0.1f;
                }
                doneAt = -1f;
                if (!toggled)
                {
                    toggled = true;
                    block.Update(TemplateFields.Get<HammerCollection>(gun, "hammers", null), gun.barrels, true);
                    return false;
                }
                // a press the block did not take (it has not moved at all): the thumb presses once more
                if (!again && seen > 0.75f && Mathf.Abs(block.PositionNrm - from) < 0.01f)
                {
                    again = true;
                    if (!gun.IsCocked()) gun.SetHammerCocked(true);
                    block.Update(TemplateFields.Get<HammerCollection>(gun, "hammers", null), gun.barrels, true);
                    return false;
                }
                if (seen > 2.5f)
                {
                    Problem = (open ? "the block did not open" : "the block did not close")
                              + $" (at {block.PositionNrm:F2} of the way after {seen:F1} s of the block's own time, from {from:F2}, the hammer {(gun.IsCocked() ? "cocked" : "down")}"
                              + (again ? ", pressed twice)" : ")");
                    return true;
                }
                return false;
            }

            float seen, from, doneAt = -1f;
            bool again;
            bool toggled;
        }

        sealed class CraneDriver : Driver
        {
            readonly Footlong.Revolver rev;
            readonly bool open;
            float t0 = -1f, thereSince = -1f;

            internal CraneDriver(Footlong.Revolver rev, bool open)
            {
                this.rev = rev;
                this.open = open;
            }

            internal override bool Step()
            {
                var cyl = rev.Cylinder;
                if (!cyl.HasCrane) return true;
                if (t0 < 0f)
                {
                    t0 = Time.time;
                    var hold = rev.GetComponent<ArmsCraneHold>() ?? rev.gameObject.AddComponent<ArmsCraneHold>();
                    hold.Revolver = rev;
                    hold.Target = open ? 1f : 0f;
                    return false;
                }
                // there once the game has read the crane open (or the cylinder locked) for 0.15 s of game time
                bool there = open ? rev.IsActionOpen() : cyl.IsLocked();
                if (!there) thereSince = -1f;
                else if (thereSince < 0f) thereSince = Time.time;
                if (thereSince >= 0f && Time.time - thereSince >= 0.15f)
                {
                    if (!open) { var hold = rev.GetComponent<ArmsCraneHold>(); if (hold != null) UnityEngine.Object.Destroy(hold); }
                    return true;
                }
                if (Time.time - t0 > 3f)
                {
                    Problem = open ? $"the cylinder did not swing out (crane at {cyl.cranePosNrm:F2})" : $"the cylinder did not close (crane at {cyl.cranePosNrm:F2}): a round may stick out of a chamber";
                    return true;
                }
                return false;
            }
        }
    }

    /// <summary>
    /// holds a break action's barrels all the way down, after the game's own physics each step and each frame, as a
    /// hand holds them open while it loads or takes the shells out. With the gun held still and level, some barrels
    /// (a single-barreled shotgun's) swing back to rest part of the way up, short of what the game reads as fully open,
    /// and on a busy PC several physics steps a frame swing them back before the game reads them. SelfTestArms.OpenAction
    /// adds it as soon as the barrels unlatch, and CloseAction or the suite's end removes it
    /// </summary>
    [DefaultExecutionOrder(32000)]
    internal sealed class ArmsHingeHold : MonoBehaviour
    {
        internal BreakActionHingePhysical Hinge;
        internal float Angle;

        void FixedUpdate() => Hold();

        void LateUpdate() => Hold();

        void Hold()
        {
            try
            {
                if (Hinge == null || Hinge.Locked) return;
                Hinge.SetHingeAngle(Angle);
                var body = Hinge.BarrelGameObject != null ? Hinge.BarrelGameObject.GetComponent<Rigidbody>() : null;
                if (body != null && !body.isKinematic) body.angularVelocity = Vector3.zero;
            }
            catch (Exception) { }
        }
    }

    /// <summary>
    /// holds a revolver's crane at a place, after the game's own crane physics each frame, as a hand holding the cylinder
    /// out or pressing it shut does. A self-test adds it, and SelfTestArms.CloseAction or the suite's end removes it
    /// </summary>
    [DefaultExecutionOrder(32000)]
    internal sealed class ArmsCraneHold : MonoBehaviour
    {
        internal Footlong.Revolver Revolver;
        internal float Target;

        void LateUpdate()
        {
            try
            {
                if (Revolver == null) return;
                var cyl = Revolver.Cylinder;
                cyl.cranePosNrm = Target;
                cyl.craneVelNrm = 0f;
            }
            catch (Exception) { }
        }
    }
}
