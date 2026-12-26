using System;
using System.Collections;
using System.Collections.Generic;
using TubeKit.Backend;
using UnityEngine;

namespace TubeKit
{
    /// <summary>
    /// Fires a gun without hands, for a self-test: holds it still, fills and seats a magazine, chambers a round, sets the
    /// selector, pulls the trigger, and reports what the gun did. Reach it as <c>run.Arms</c>. Every member is for the
    /// main thread.
    /// </summary>
    /// <remarks>
    /// <para>
    /// It works on the game's own guns and on mods' guns alike: each call takes the item's <c>GameObject</c>, as
    /// <see cref="SelfTestRun.Spawn"/> gives it. Item IDs are content IDs (<c>extref://...</c>) or the game's item names
    /// (<c>Round_9x19mm_FMJ_115gr</c>), as <see cref="SelfTestRun.Spawn"/> takes them. It fires self-loading guns
    /// (handguns with a slide, closed-bolt rifles and submachine guns, blowback guns), pump guns, bolt actions, break
    /// actions, rolling blocks, and revolvers. <see cref="ActionKind"/> says which a gun is.
    /// </para>
    /// <para>
    /// A gun that does not load itself is worked as a hand works it: <see cref="LoadRounds"/> puts loose rounds in,
    /// <see cref="OpenAction"/>, <see cref="CloseAction"/>, and <see cref="Cycle"/> work the bolt, the pump, the
    /// barrels, the block, or the cylinder, <see cref="Cock"/> thumbs a hammer back, and <see cref="Unload"/> takes what
    /// is in the open chambers out. <see cref="Fire"/> pulls the trigger. <see cref="Chamber"/> and <see cref="Feed"/> are
    /// for self-loading guns only.
    /// </para>
    /// <para>
    /// The trigger is pulled through the gun's own fire control, so the sear, the hammer, the bolt, the feed, and the
    /// ejection all run as in a hand. TubeKit adds eight hooks to the game on the first call that needs them, each a
    /// feature of its own (<see cref="Hooks"/>): the trigger of a self-loading gun, of a bolt action, break action, or
    /// rolling block, and of a revolver, the hand on a bolt handle, the thumb on a break action's top lever, the shot
    /// counter, the muzzle velocity, and the case counter. They act only on a gun under test, and only in a self-test run. A hook this game build does not allow makes the report's
    /// <see cref="ShotReport.Problem"/> say so, and nothing throws.
    /// </para>
    /// <para>
    /// <see cref="MagazineFor"/>, <see cref="RoundFor"/>, and <see cref="GunFor"/> find what goes with what by the game's
    /// item definitions, read once per run: a package's own items first, then the game's. <see cref="HasMode"/>,
    /// <see cref="Capacity"/>, and <see cref="BaseVelocity"/> read a gun's firing modes, a magazine's capacity, and a
    /// round's base velocity from them. Each returns null, false, -1, or 0 with one log line when it has no answer.
    /// </para>
    /// <para>
    /// Outside a self-test run every call does nothing: it logs one line and returns false, 0, null, or a report whose
    /// problem says so. Nothing here changes the game for a player.
    /// </para>
    /// </remarks>
    /// <example>
    /// <code>
    /// GameObject gun = null, mag = null;
    /// yield return run.Spawn("G17Gen3", place, g =&gt; gun = g);
    /// yield return run.Spawn("GPistol_9mm_17rd_Magazine", place + Vector3.right * 0.2f, m =&gt; mag = m);
    /// run.Arms.Steady(gun);
    /// run.Arms.Fill(mag, "Round_9x19mm_FMJ_115gr", 17);
    /// yield return run.Arms.Insert(gun, mag);
    /// yield return run.Arms.Chamber(gun);
    /// ShotReport shots = null;
    /// yield return run.Arms.Fire(gun, 5, r =&gt; shots = r);
    /// run.Check("five shots", shots.ShotsFired == 5, shots.ToString());
    /// </code>
    /// </example>
    public sealed class SelfTestArms
    {
        const float FireWait = 0.8f, Hold = 0.06f, Rest = 0.35f, Settle = 0.5f;
        readonly SelfTestRun run;

        internal SelfTestArms(SelfTestRun run) { this.run = run; }

        /// <summary>
        /// The hooks' features, <c>Testing.Arms.Trigger</c>, <c>Testing.Arms.Shots</c>, <c>Testing.Arms.Velocity</c>,
        /// <c>Testing.Arms.Cases</c>, <c>Testing.Arms.ManualTrigger</c> (bolt actions, break actions, and rolling blocks),
        /// <c>Testing.Arms.RevolverTrigger</c>, <c>Testing.Arms.Handle</c> (a hand on a pump's fore-end or a bolt
        /// handle), and <c>Testing.Arms.Latch</c> (a thumb on a break action's top lever). Each waits until the first <see cref="Fire"/>, <see cref="FireAutomatic"/>, <see cref="OpenAction"/>,
        /// <see cref="CloseAction"/>, or <see cref="Cycle"/> of a self-test run, then is available or unavailable with the
        /// reason.
        /// </summary>
        public IReadOnlyList<Feature> Hooks => ArmsState.Features;

        string NotHere(string call)
        {
            if (run.Active) return null;
            string why = "Arms." + call + " works only in a self-test run.";
            run.Log(why);
            return why;
        }

        void Say(string call, string why) => run.Log("Arms." + call + ": " + why);

        static string Broken(Exception e)
        {
            var inner = e is System.Reflection.TargetInvocationException && e.InnerException != null ? e.InnerException : e;
            return inner is InvalidOperationException ? inner.Message
                : "the game is not as TubeKit knows it (" + inner.GetType().Name + ": " + inner.Message + ")";
        }

        void Give<T>(string call, Action<T> done, T value)
        {
            if (done != null) Safe.Run(run.Mod.Log, run.Suite + ": the " + call + " callback", () => done(value));
        }

        /// <summary>
        /// Holds an item still where it is, so the recoil of a magazine's worth of shots does not throw it. The gun still
        /// fires, cycles, and ejects as in a hand. Undone when the suite ends.
        /// </summary>
        /// <remarks>
        /// It sets the game's own kinematic switch on the item's body, so the recoil impulse moves nothing. A gun and its
        /// seated magazine move as one body, which stays held while any of its parts is held, so steady the gun before or
        /// after inserting. The bolt's own motion does not depend on the body's. A watch on the item puts it back when it
        /// is ever off by more than half a millimeter, and <see cref="ShotReport.MaxDriftMeters"/> says how far it went.
        /// </remarks>
        /// <param name="item">The gun, or any item with a body.</param>
        /// <returns>True when it is held. False when it has no body, or outside a self-test run (one log line says why).</returns>
        public bool Steady(GameObject item)
        {
            if (NotHere("Steady") != null) return false;
            if (item == null) { Say("Steady", "no item was given."); return false; }
            foreach (var s in ArmsState.Steadied)
                if (s.Item == item) return true;
            try
            {
                if (!ArmsGame.Hold(item, out bool isVirtual, out bool was))
                {
                    Say("Steady", item.name + " has no body to hold.");
                    return false;
                }
                ArmsState.Steadied.Add(new ArmsState.Held { Item = item, Virtual = isVirtual, Was = was, Watch = ArmsHold.On(item) });
                return true;
            }
            catch (Exception e)
            {
                Say("Steady", Broken(e));
                return false;
            }
        }

        /// <summary>
        /// Holds an item still at a place, and moves an item that is already held there. Call it each physics frame with
        /// the next place to carry an item as a hand does, such as a magazine up to a gun's well.
        /// </summary>
        /// <remarks>
        /// Moving an item held by <see cref="Steady"/> by its transform does not work: the hold puts it back. This moves
        /// the hold.
        /// </remarks>
        /// <param name="item">The item.</param>
        /// <param name="position">Where its root goes, in the world.</param>
        /// <param name="rotation">How its root is turned, in the world.</param>
        /// <returns>True when it is held there. False when it has no body, or outside a self-test run (one log line says why).</returns>
        public bool Carry(GameObject item, Vector3 position, Quaternion rotation)
        {
            if (!Steady(item)) return false;
            try
            {
                foreach (var s in ArmsState.Steadied)
                    if (s.Item == item && s.Watch != null) { s.Watch.MoveTo(position, rotation); return true; }
                Say("Carry", item.name + " is not held.");
                return false;
            }
            catch (Exception e)
            {
                Say("Carry", Broken(e));
                return false;
            }
        }

        /// <summary>Fills a magazine with rounds of one item, in place of what it held.</summary>
        /// <param name="magazine">The magazine, loose or seated in a gun.</param>
        /// <param name="roundId">The round's content ID or the game's item name, such as "Round_9x19mm_FMJ_115gr".</param>
        /// <param name="count">How many. -1 fills it. More than it holds fills it. 0 empties it.</param>
        /// <returns>The rounds it holds now. 0 when it could not be filled (one log line says why).</returns>
        public int Fill(GameObject magazine, string roundId, int count = -1)
        {
            if (NotHere("Fill") != null) return 0;
            string why = magazine == null ? "no magazine was given." : ArmsMath.RoundIdArg(roundId) ?? ArmsMath.CountArg(count);
            if (why != null) { Say("Fill", why); return 0; }
            UnityEngine.Object def;
            try { def = SelfTestGame.FindItem(roundId); }
            catch (Exception e) { Say("Fill", Broken(e)); return 0; }
            if (def == null) { Say("Fill", "no item has the ID " + roundId + "."); return 0; }
            try { return ArmsGame.Fill(magazine, def, count); }
            catch (Exception e) { Say("Fill", Broken(e) + "."); return 0; }
        }

        /// <summary>
        /// Seats a magazine in the gun's well and waits until it is locked, as the game does for a gun it spawns loaded.
        /// </summary>
        /// <param name="gun">The gun.</param>
        /// <param name="magazine">A magazine of the gun's fit, not in another gun. One just taken out is seated once the
        /// game lets it back in, at most 1.5 real seconds later.</param>
        /// <param name="done">Gets true when the magazine is seated and locked (else one log line says why). May be null.</param>
        /// <param name="seconds">The longest wait in real seconds.</param>
        public IEnumerator Insert(GameObject gun, GameObject magazine, Action<bool> done = null, float seconds = 5f)
        {
            string why = NotHere("Insert") ?? (gun == null ? "no gun was given." : magazine == null ? "no magazine was given." : ArmsMath.LimitArg(seconds));
            // a magazine that just came out of a well is refused by every well for up to 0.75 s of real time (the game's
            // own guard against a magazine falling straight back in): wait it out, as a hand would
            float rr = Time.realtimeSinceStartup;
            while (why == null && !run.Ended && Time.realtimeSinceStartup - rr < 1.5f)
            {
                bool recent;
                try { recent = ArmsGame.RecentlyRemoved(magazine); } catch (Exception) { recent = false; }
                if (!recent) break;
                yield return null;
            }
            if (why == null)
            {
                try { why = ArmsGame.StartInsert(gun, magazine); }
                catch (Exception e) { why = Broken(e); }
            }
            if (why != null)
            {
                if (run.Active) Say("Insert", ArmsMath.Join(new[] { why }));
                Give("Insert", done, false);
                yield break;
            }
            bool locked = false;
            float r0 = Time.realtimeSinceStartup, g0 = Time.time;
            while (!run.Ended)
            {
                try { locked = ArmsGame.Locked(gun, magazine); } catch (Exception) { locked = false; }
                if (locked || Time.realtimeSinceStartup - r0 > seconds || Time.time - g0 > 2f) break;
                yield return null;
            }
            if (!locked) Say("Insert", $"the magazine was not locked in the well within {seconds:F0} s.");
            Give("Insert", done, locked);
        }

        /// <summary>Takes the magazine out of the gun, as its release does, and waits until it is out.</summary>
        /// <param name="gun">The gun.</param>
        /// <param name="done">Gets the magazine that came out, or null (one log line says why). May be null.</param>
        /// <param name="seconds">The longest wait in real seconds.</param>
        public IEnumerator Release(GameObject gun, Action<GameObject> done = null, float seconds = 5f)
        {
            string why = NotHere("Release") ?? (gun == null ? "no gun was given." : ArmsMath.LimitArg(seconds));
            GameObject mag = null;
            if (why == null)
            {
                try { mag = ArmsGame.StartRelease(gun, out why); }
                catch (Exception e) { why = Broken(e); }
            }
            if (why != null || mag == null)
            {
                if (run.Active) Say("Release", ArmsMath.Join(new[] { why ?? "nothing came out" }));
                Give<GameObject>("Release", done, null);
                yield break;
            }
            yield return null;
            yield return null;
            bool outNow = false;
            float r0 = Time.realtimeSinceStartup;
            try { ArmsGame.FinishRelease(gun, mag); } catch (Exception e) { Say("Release", Broken(e) + "."); }
            while (!run.Ended && mag != null)
            {
                try { outNow = ArmsGame.Released(gun, mag); } catch (Exception) { outNow = false; }
                if (outNow || Time.realtimeSinceStartup - r0 > seconds) break;
                yield return null;
            }
            if (!outNow) Say("Release", $"the magazine was still in the gun after {seconds:F0} s.");
            Give("Release", done, outNow ? mag : null);
        }

        /// <summary>
        /// Chambers the top round of the gun's magazine and cocks the hammer, as racking the slide does. A gun whose
        /// chamber is loaded already is left as it is.
        /// </summary>
        /// <param name="gun">The gun, with a magazine seated.</param>
        /// <param name="done">Gets true when a round is in the chamber (else one log line says why). May be null.</param>
        /// <param name="seconds">The longest wait in real seconds.</param>
        public IEnumerator Chamber(GameObject gun, Action<bool> done = null, float seconds = 5f)
        {
            string why = NotHere("Chamber") ?? (gun == null ? "no gun was given." : ArmsMath.LimitArg(seconds));
            if (why == null)
            {
                try { why = ArmsGame.SelfLoadingProblem(gun) ?? ArmsGame.ChamberFromMagazine(gun); }
                catch (Exception e) { why = Broken(e); }
            }
            if (why != null)
            {
                if (run.Active) Say("Chamber", ArmsMath.Join(new[] { why }));
                Give("Chamber", done, false);
                yield break;
            }
            bool loaded = false;
            float r0 = Time.realtimeSinceStartup;
            while (!run.Ended)
            {
                try { loaded = ArmsGame.ChamberLoaded(gun); } catch (Exception) { loaded = false; }
                if (loaded || Time.realtimeSinceStartup - r0 > seconds) break;
                yield return null;
            }
            if (!loaded) Say("Chamber", $"no round was in the chamber after {seconds:F0} s.");
            Give("Chamber", done, loaded);
        }

        /// <summary>
        /// Measures how the gun takes the top round of its seated magazine, before <see cref="Chamber"/>: where the slide or
        /// bolt picks the round up as it goes forward, and whether the closed slide takes a round by itself while a hand
        /// moves the gun. Call it with a magazine seated by <see cref="Insert"/>, the chamber empty, and the slide closed.
        /// </summary>
        /// <remarks>
        /// The slide is never racked. For a quarter of a game second the closed slide gets the small steps a hand's motion
        /// gives it every frame, which a gun held by <see cref="Steady"/> does not get. On the game's own guns nothing
        /// moves: <see cref="FeedReport.TakenAtRest"/> is false and <see cref="FeedReport.FeedsInView"/> is true. A gun that
        /// takes a round here chambers one as soon as a hand inserts a magazine, and a racked slide shows no round riding
        /// into the chamber. A round taken is left where the game put it, so use a fresh gun for the shots.
        /// </remarks>
        /// <param name="gun">The gun, with a magazine seated, its chamber empty, and its slide closed.</param>
        /// <param name="done">Gets the report, never null.</param>
        /// <param name="seconds">The longest wait in real seconds.</param>
        public IEnumerator Feed(GameObject gun, Action<FeedReport> done, float seconds = 5f)
        {
            var r = new FeedReport();
            string why = NotHere("Feed") ?? (gun == null ? "no gun was given." : ArmsMath.LimitArg(seconds));
            if (why == null)
            {
                try { why = ArmsGame.SelfLoadingProblem(gun); if (why == null) ArmsFeed.Before(gun, r); }
                catch (Exception e) { why = Broken(e); }
            }
            if (why != null || r.Problem != null)
            {
                r.Problem = ArmsMath.Join(new[] { why, r.Problem });
                if (r.Problem == null) r.Problem = "The gun could not be measured.";
                if (run.Active) Say("Feed", r.Problem);
                Give("Feed", done, r);
                yield break;
            }
            float r0 = Time.realtimeSinceStartup, g0 = Time.time;
            while (!run.Ended && gun != null && Time.time - g0 < 0.25f && Time.realtimeSinceStartup - r0 < seconds)
            {
                bool closed;
                try { closed = ArmsFeed.StepClosed(gun, Time.deltaTime); } catch (Exception e) { r.Problem = ArmsMath.Join(new[] { Broken(e) }); break; }
                if (!closed) break;
                yield return null;
            }
            if (gun == null) r.Problem = ArmsMath.Join(new[] { r.Problem, "The gun was destroyed during the call" });
            else
            {
                try { ArmsFeed.After(gun, r); } catch (Exception e) { r.Problem = ArmsMath.Join(new[] { r.Problem, Broken(e) }); }
            }
            if (r.Problem != null) Say("Feed", r.Problem);
            Give("Feed", done, r);
        }

        /// <summary>
        /// The muzzle devices, such as suppressors, that the VendO lists as related to a gun: the attachments of its muzzle
        /// thread or adapter that its bore passes. Each should go on the gun's muzzle (<see cref="AttachToMuzzle"/>).
        /// </summary>
        /// <param name="gunId">The gun's content ID or game item name.</param>
        /// <returns>Their content IDs, empty when the VendO lists none. Null when the gun is not known (one log line says why).</returns>
        public IList<string> MuzzleDevicesFor(string gunId)
        {
            if (NotHere("MuzzleDevicesFor") != null) return null;
            if (string.IsNullOrWhiteSpace(gunId)) { Say("MuzzleDevicesFor", "no gun ID was given."); return null; }
            try
            {
                var def = SelfTestGame.FindItem(gunId);
                if (def == null) { Say("MuzzleDevicesFor", "no item has the ID " + gunId + "."); return null; }
                return ArmsFeed.MuzzleDevices(def);
            }
            catch (Exception e)
            {
                Say("MuzzleDevicesFor", Broken(e) + ".");
                return null;
            }
        }

        /// <summary>
        /// Puts a muzzle device, such as a suppressor, on the gun's muzzle through the game's own attaching, and screws a
        /// threaded one all the way on, as a hand does. It first checks what a hand meets: that the gun's muzzle mount is
        /// on, that its triggers reach the muzzle, where a hand holds the device (the mount itself may sit behind the
        /// muzzle, as the M4A1's does), and that the mount takes the device.
        /// </summary>
        /// <param name="gun">The gun.</param>
        /// <param name="device">The muzzle device, spawned and not on another gun.</param>
        /// <param name="done">Gets true when the device is on the muzzle and still on a moment later (else one log line says why). May be null.</param>
        /// <param name="seconds">The longest wait in real seconds.</param>
        public IEnumerator AttachToMuzzle(GameObject gun, GameObject device, Action<bool> done = null, float seconds = 5f)
        {
            string why = NotHere("AttachToMuzzle") ?? (gun == null ? "no gun was given." : device == null ? "no device was given." : ArmsMath.LimitArg(seconds));
            if (why == null)
            {
                try { why = ArmsGame.GunProblem(gun) ?? ArmsFeed.Attach(gun, device); }
                catch (Exception e) { why = Broken(e); }
            }
            if (why != null)
            {
                if (run.Active) Say("AttachToMuzzle", ArmsMath.Join(new[] { why }));
                Give("AttachToMuzzle", done, false);
                yield break;
            }
            float r0 = Time.realtimeSinceStartup, g0 = Time.time;
            while (!run.Ended && gun != null && device != null && Time.time - g0 < 0.3f && Time.realtimeSinceStartup - r0 < seconds) yield return null;
            bool on;
            try { on = gun != null && device != null && ArmsFeed.OnMuzzle(gun, device); } catch (Exception) { on = false; }
            if (!on) Say("AttachToMuzzle", "the device did not stay on the muzzle.");
            Give("AttachToMuzzle", done, on);
        }

        /// <summary>
        /// Sets the safety and the fire selector, where the gun has them, and waits until the gun reads the mode back. A
        /// gun with no selector keeps its one firing mode, which counts as <see cref="SelfTestFireMode.Semi"/>, and so does
        /// the one firing place of a selector that has Safe and one other place (a thumb safety). A grip safety is pressed,
        /// as the hand holding the grip would, for the rest of the suite.
        /// </summary>
        /// <param name="gun">The gun.</param>
        /// <param name="mode">Safe, semi, burst, or auto.</param>
        /// <param name="done">Gets true when the gun reads the mode back (else one log line says what it reads). May be null.</param>
        /// <param name="seconds">The longest wait in real seconds.</param>
        public IEnumerator Selector(GameObject gun, SelfTestFireMode mode, Action<bool> done = null, float seconds = 5f)
        {
            string why = NotHere("Selector") ?? (gun == null ? "no gun was given." : ArmsMath.LimitArg(seconds));
            if (why == null)
            {
                try
                {
                    why = ArmsGame.GunProblem(gun);
                    if (why == null && mode != SelfTestFireMode.Safe) ArmsGame.PressGripSafeties(gun);
                    if (why == null) ArmsGame.SetMode(gun, mode);
                }
                catch (Exception e) { why = Broken(e); }
            }
            if (why != null)
            {
                if (run.Active) Say("Selector", ArmsMath.Join(new[] { why }));
                Give("Selector", done, false);
                yield break;
            }
            bool ok = false;
            string read = "?";
            float r0 = Time.realtimeSinceStartup, g0 = Time.time;
            while (!run.Ended)
            {
                try { ok = ArmsGame.ModeIs(gun, mode, out read); } catch (Exception) { ok = false; }
                // the selector moves over a few frames: a moment more, then read it again
                if (ok && Time.time - g0 >= 0.2f) break;
                if (Time.realtimeSinceStartup - r0 > seconds || Time.time - g0 > 1f) break;
                yield return null;
            }
            if (!ok)
            {
                string places;
                try { places = ArmsGame.SelectorText(gun); } catch (Exception e) { places = e.GetType().Name; }
                Say("Selector", $"the gun does not have the mode {mode}: it reads {read} ({places}).");
            }
            Give("Selector", done, ok);
        }

        /// <summary>
        /// Pulls the trigger a number of times through the gun's own fire control, waiting for the action between pulls,
        /// and reports what the gun did. Each pull holds the trigger until the gun fires (at most 0.8 game seconds), then
        /// lets go for the reset.
        /// </summary>
        /// <param name="gun">A gun with its safety off. See <see cref="Selector"/>. A gun that does not load itself fires
        /// once a pull on a closed action (a double-barreled gun once a barrel), and then dry until its action is worked.</param>
        /// <param name="shots">The pulls, from 1 to 1000. Ask for more than the gun holds to fire it empty.</param>
        /// <param name="done">Gets the report, never null.</param>
        /// <param name="seconds">The longest the whole call may take, in real seconds. Past it, the report says so.</param>
        public IEnumerator Fire(GameObject gun, int shots, Action<ShotReport> done, float seconds = 120f) =>
            Shoot("Fire", gun, false, shots, 0f, done, seconds);

        /// <summary>
        /// Holds the trigger down for a time and reports what the gun did, with its rate of fire. Set the selector to
        /// automatic first with <see cref="Selector"/>.
        /// </summary>
        /// <param name="gun">A self-loading gun with its safety off.</param>
        /// <param name="holdSeconds">How long the trigger is held, in game seconds, more than 0 and at most 60.</param>
        /// <param name="done">Gets the report, never null. <see cref="ShotReport.RoundsPerMinute"/> is set from two shots on.</param>
        /// <param name="seconds">The longest the whole call may take, in real seconds. Past it, the report says so.</param>
        public IEnumerator FireAutomatic(GameObject gun, float holdSeconds, Action<ShotReport> done, float seconds = 60f) =>
            Shoot("FireAutomatic", gun, true, 0, holdSeconds, done, seconds);

        IEnumerator Shoot(string call, GameObject gun, bool automatic, int shots, float hold, Action<ShotReport> done, float seconds)
        {
            string why = NotHere(call) ?? (gun == null ? "no gun was given." : null)
                         ?? (automatic ? ArmsMath.HoldArg(hold) : ArmsMath.ShotsArg(shots)) ?? ArmsMath.LimitArg(seconds);
            object fcg = null, firearm = null;
            if (why == null)
            {
                try { why = ArmsGame.GunProblem(gun); }
                catch (Exception e) { why = Broken(e); }
            }
            if (why == null)
            {
                ArmsState.Ensure();
                string hook;
                try { hook = ArmsGame.TriggerHook(gun); } catch (Exception e) { hook = ArmsState.Trigger; why = Broken(e); }
                why = why ?? ArmsState.Table.Problem(hook, ArmsState.Shots);
            }
            if (why == null)
            {
                try { fcg = ArmsGame.FireControl(gun); firearm = ArmsGame.Firearm(gun); }
                catch (Exception e) { why = Broken(e); }
            }
            if (why != null)
            {
                var bad = ArmsMath.Report(shots, null, -1, false, 0f, automatic, new[] { why });
                if (run.Active) Say(call, bad.Problem);
                Give(call, done, bad);
                yield break;
            }

            var problems = new List<string>();
            // a grip safety is pressed by the hand that would hold the gun
            try { ArmsGame.PressGripSafeties(gun); } catch (Exception e) { problems.Add("The grip safety cannot be pressed: " + Broken(e)); }
            try { if (ArmsGame.SafetyOn(gun)) problems.Add("The safety was on, so the trigger could not fire: call Selector first"); }
            catch (Exception) { }
            var cap = new ArmsCapture { Gun = firearm };
            ArmsState.Capture = cap;
            Vector3 start = gun.transform.position;
            callStart = start;
            var watch = gun.GetComponent<ArmsHold>();
            if (watch != null) watch.Reset();
            float r0 = Time.realtimeSinceStartup;
            bool late = false;
            int pulls = 0;

            if (automatic)
            {
                ArmsState.Pull[fcg] = 1f;
                float g0 = Time.time;
                while (!run.Ended && gun != null && Time.time - g0 < hold)
                {
                    if (Time.realtimeSinceStartup - r0 > seconds) { late = true; break; }
                    Sample(cap, gun);
                    yield return null;
                }
                ArmsState.Pull[fcg] = 0f;
                pulls = 1;
                yield return Wait(cap, gun, Settle);
                cap.EndFire(!ArmsState.Table.Ok(ArmsState.Velocity));
                cap.DryPulls = cap.ShotTimes.Count == 0 ? 1 : 0;
            }
            else
            {
                bool manual = !(firearm is Footlong.SelfLoadingFirearm);
                for (int i = 0; i < shots && !run.Ended && gun != null; i++)
                {
                    if (Time.realtimeSinceStartup - r0 > seconds) { late = true; break; }
                    int before = cap.FireTimes.Count, shotsBefore = cap.ShotTimes.Count;
                    string stateBefore = manual ? StateOf(gun) : null;
                    float triggerPeak = -1f;
                    var trace = manual ? new List<string>() : null;
                    ArmsState.Pull[fcg] = 1f;
                    float g0 = Time.time, w0 = Time.realtimeSinceStartup;
                    while (!run.Ended && gun != null && cap.FireTimes.Count == before && Time.time - g0 < FireWait && Time.realtimeSinceStartup - w0 < FireWait + 5f)
                    {
                        Sample(cap, gun);
                        if (manual)
                        {
                            triggerPeak = Mathf.Max(triggerPeak, TriggerOf(gun));
                            Trace(trace, gun);
                        }
                        yield return null;
                    }
                    yield return Wait(cap, gun, Hold);
                    ArmsState.Pull[fcg] = 0f;
                    yield return Wait(cap, gun, Rest);
                    pulls++;
                    // a pull is a shot when a projectile left after it, else a dry pull
                    if (cap.ShotTimes.Count == shotsBefore)
                    {
                        cap.DryPulls++;
                        // what the pull met, for a gun worked by hand: a dry pull on a loaded gun is a question for its log
                        if (manual && gun != null)
                            run.Log($"Arms.{call}: pull {i + 1} fired nothing. Before it: {stateBefore}. The trigger reached {triggerPeak:F2}, and the game fired a chamber {cap.FireTimes.Count - before} time(s). After it: {StateOf(gun)}. Frames of {Time.unscaledDeltaTime * 1000f:F1} ms at its end."
                                    + (trace.Count > 0 ? " Each frame of the pull: " + string.Join(" | ", trace.ToArray()) + "." : ""));
                    }
                }
            }
            ArmsState.Pull[fcg] = 0f;
            if (!automatic) yield return Wait(cap, gun, Settle);
            ArmsState.Pull.Remove(fcg);
            if (ReferenceEquals(ArmsState.Capture, cap)) ArmsState.Capture = null;

            int left = -1;
            bool open = false;
            float moved = 0f;
            if (gun != null)
            {
                try { left = ArmsGame.MagazineRounds(gun); open = ArmsGame.ActionOpen(gun); moved = Vector3.Distance(start, gun.transform.position); }
                catch (Exception e) { problems.Add(Broken(e)); }
            }
            else problems.Add("The gun was destroyed during the call");
            if (late) problems.Add(automatic ? $"The time limit of {seconds:F0} s passed before the hold ended"
                                             : $"The time limit of {seconds:F0} s passed after {pulls} of {shots} pulls");
            if (run.Ended) problems.Add("The run ended during the call");
            if (!ArmsState.Table.Ok(ArmsState.Velocity))
                problems.Add("Muzzle velocities are not measured. " + ArmsState.Table.Problem(ArmsState.Velocity));
            if (!ArmsState.Table.Ok(ArmsState.Cases))
                problems.Add("Cases are not counted. " + ArmsState.Table.Problem(ArmsState.Cases));
            if (cap.ShotTimes.Count > 0) problems.RemoveAll(p => p.StartsWith("The safety was on", StringComparison.Ordinal));
            float drift = cap.MaxDrift;
            if (watch != null && watch.MaxDrift > drift) drift = watch.MaxDrift;
            var report = ArmsMath.Report(automatic ? 0 : shots, cap, left, open, moved, automatic, problems);
            report.MaxDriftMeters = drift;
            if (report.Problem != null) Say(call, report.Problem);
            Give(call, done, report);
        }

        static Vector3 callStart;

        static string StateOf(GameObject gun)
        {
            try { return ArmsAction.State(gun); } catch (Exception e) { return e.GetType().Name; }
        }

        /// <summary>one frame of a pull on a bolt action, at most 40 frames</summary>
        static void Trace(List<string> trace, GameObject gun)
        {
            if (trace == null || trace.Count >= 40 || gun == null) return;
            try { var f = ArmsAction.BoltFrame(gun); if (f != null) trace.Add(f); } catch (Exception) { }
        }

        static float TriggerOf(GameObject gun)
        {
            try { return ArmsAction.TriggerPos(gun); } catch (Exception) { return -1f; }
        }

        // ------------------------------------------------------------------------------------------------ hands on the action
        /// <summary>
        /// The kind of the gun's action: <c>selfLoading</c>, <c>pump</c>, <c>boltAction</c>, <c>breakAction</c>,
        /// <c>rollingBlock</c>, or <c>revolver</c>. A gun of a kind TubeKit cannot fire gets the game's own word for it,
        /// such as <c>fallingBlock</c>.
        /// </summary>
        /// <param name="gun">The gun.</param>
        /// <returns>The kind, or null when the object is not a gun or outside a self-test run (one log line says why).</returns>
        public string ActionKind(GameObject gun)
        {
            if (NotHere("ActionKind") != null) return null;
            if (gun == null) { Say("ActionKind", "no gun was given."); return null; }
            try
            {
                string kind = ArmsAction.Kind(gun);
                if (kind == null) Say("ActionKind", gun.name + " is not a gun.");
                return kind;
            }
            catch (Exception e) { Say("ActionKind", Broken(e) + "."); return null; }
        }

        /// <summary>
        /// The rounds the game draws in a magazine or a gun now (a magazine's stack, a chambered round, a round on a pump's
        /// carrier), each as the box around what is drawn of it in the round's own frame: the origin at its case head and
        /// +z toward the bullet, as a round's model is built. A round drawn as its template's round is drawn has the
        /// template's box. Compare a mod round's with its template round's, loaded the same way, to see that it sits
        /// where the game puts a round of its caliber.
        /// </summary>
        /// <param name="holder">The magazine or the gun.</param>
        /// <returns>One box a round, in the holder's order. Empty when it draws none, or outside a self-test run.</returns>
        public IList<Bounds> DrawnRounds(GameObject holder)
        {
            if (NotHere("DrawnRounds") != null) return new Bounds[0];
            if (holder == null) { Say("DrawnRounds", "no magazine or gun was given."); return new Bounds[0]; }
            try { return ArmsFeed.DrawnRounds(holder); }
            catch (Exception e) { Say("DrawnRounds", Broken(e) + "."); return new Bounds[0]; }
        }

        /// <summary>
        /// A melee weapon's blades: each one's frame in the item's own frame (the cut runs from its origin along its +z), in
        /// the order of its template sheet's blades and of an item package's <c>melee.blades[].index</c>.
        /// </summary>
        /// <param name="item">The melee weapon.</param>
        /// <returns>One pose a blade, empty for brass knuckles. Null when the object is not a melee weapon or outside a self-test run (one log line says why).</returns>
        public IList<Pose> Blades(GameObject item)
        {
            if (NotHere("Blades") != null) return null;
            if (item == null) { Say("Blades", "no item was given."); return null; }
            try
            {
                var list = MeleeTemplates.BladePoses(item);
                if (list == null) Say("Blades", item.name + " is not a melee weapon.");
                return list;
            }
            catch (Exception e) { Say("Blades", Broken(e) + "."); return null; }
        }

        /// <summary>
        /// The live rounds in the gun: in its chambers (a revolver's cylinder), its internal magazine, and its seated
        /// magazine. Spent cases do not count.
        /// </summary>
        /// <param name="gun">The gun.</param>
        /// <returns>The count. -1 when the object is not a gun or outside a self-test run (one log line says why).</returns>
        public int LiveRounds(GameObject gun)
        {
            if (NotHere("LiveRounds") != null) return -1;
            if (gun == null) { Say("LiveRounds", "no gun was given."); return -1; }
            try { return !ArmsAction.IsGun(gun) ? Fail("LiveRounds", gun.name + " is not a gun.") : ArmsAction.LiveRounds(gun); }
            catch (Exception e) { Say("LiveRounds", Broken(e) + "."); return -1; }
        }

        int Fail(string call, string why) { Say(call, why); return -1; }

        /// <summary>
        /// Puts loose rounds into the gun one at a time, as a hand does, through the game's own loading: into its internal
        /// magazine (a pump gun's tube, a bolt action's magazine) when it has one, else straight into its chambers (a
        /// break action, a rolling block, a revolver's cylinder). Each round waits for the last one's insert, so the
        /// game draws each going in.
        /// </summary>
        /// <remarks>
        /// The action must be open where a hand needs it open: a bolt back, the barrels or the block open, the cylinder out
        /// (<see cref="OpenAction"/>). A pump gun's tube and a magazine of a closed bolt action take rounds as the game
        /// lets them. For a detachable magazine use <see cref="Fill"/> and <see cref="Insert"/>.
        /// </remarks>
        /// <param name="gun">The gun.</param>
        /// <param name="roundId">The round's content ID or the game's item name.</param>
        /// <param name="count">How many, 1 or more. More than the gun takes stops when it is full.</param>
        /// <param name="done">Gets the rounds that went in (else one log line says why fewer did). May be null.</param>
        /// <param name="seconds">The longest wait in real seconds.</param>
        public IEnumerator LoadRounds(GameObject gun, string roundId, int count, Action<int> done = null, float seconds = 30f)
        {
            string why = NotHere("LoadRounds") ?? (gun == null ? "no gun was given." : ArmsMath.RoundIdArg(roundId) ?? (count < 1 ? "count must be 1 or more." : ArmsMath.LimitArg(seconds)));
            UnityEngine.Object def = null;
            if (why == null)
            {
                try
                {
                    why = ArmsGame.GunProblem(gun);
                    if (why == null) def = SelfTestGame.FindItem(roundId);
                    if (why == null && def == null) why = "no round has the ID " + roundId + ".";
                }
                catch (Exception e) { why = Broken(e); }
            }
            if (why != null)
            {
                if (run.Active) Say("LoadRounds", ArmsMath.Join(new[] { why }));
                Give("LoadRounds", done, 0);
                yield break;
            }
            int loaded = 0;
            string last = null;
            float r0 = Time.realtimeSinceStartup, refused = -1f;
            while (loaded < count && !run.Ended && gun != null && Time.realtimeSinceStartup - r0 < seconds)
            {
                bool busy = false;
                try { last = ArmsAction.LoadOne(gun, def, out busy); }
                catch (Exception e) { last = Broken(e); break; }
                if (last == null) { loaded++; refused = -1f; }
                else if (!busy)
                {
                    // a revolver takes a round every 0.2 s: a refusal counts only once it lasts
                    if (refused < 0f) refused = Time.time;
                    else if (Time.time - refused > 1f) break;
                }
                yield return null;
            }
            // the last insert finishes
            float g0 = Time.time;
            while (!run.Ended && gun != null && Time.time - g0 < 0.5f) yield return null;
            if (loaded < count) Say("LoadRounds", $"{loaded} of {count} went in" + (last != null ? ": " + last : "") + ".");
            Give("LoadRounds", done, loaded);
        }

        /// <summary>
        /// Opens the gun's action as a hand does and waits until it is open: a bolt turned up and drawn back, a pump's
        /// fore-end or a charging handle pulled back and held, the barrels broken open, the block rolled back (the hammer
        /// cocked first), or the cylinder swung out and held. Opening extracts and throws out what the action throws out
        /// in the game.
        /// </summary>
        /// <param name="gun">The gun.</param>
        /// <param name="done">Gets true when the action is open (else one log line says why). May be null.</param>
        /// <param name="seconds">The longest wait in seconds of game time, as the game moves the action by it: a busy
        /// PC's slow frames are not held against the gun. A game that stops altogether ends the wait after four times as
        /// long in real time.</param>
        public IEnumerator OpenAction(GameObject gun, Action<bool> done = null, float seconds = 10f) => Work("OpenAction", gun, true, done, seconds);

        /// <summary>
        /// Closes the gun's action as a hand does and waits until it is closed and locked: a bolt pushed forward (it feeds
        /// the next round) and turned down, a pump's fore-end or a charging handle let forward, the barrels shut and
        /// latched, the block rolled forward, or the cylinder pushed in. A hand on a handle lets go.
        /// </summary>
        /// <param name="gun">The gun.</param>
        /// <param name="done">Gets true when the action is closed (else one log line says why). May be null.</param>
        /// <param name="seconds">The longest wait in seconds of game time, as the game moves the action by it: a busy
        /// PC's slow frames are not held against the gun. A game that stops altogether ends the wait after four times as
        /// long in real time.</param>
        public IEnumerator CloseAction(GameObject gun, Action<bool> done = null, float seconds = 10f) => Work("CloseAction", gun, false, done, seconds);

        IEnumerator Work(string call, GameObject gun, bool open, Action<bool> done, float seconds)
        {
            string why = NotHere(call) ?? (gun == null ? "no gun was given." : ArmsMath.LimitArg(seconds));
            ArmsAction.Driver d = null;
            if (why == null)
            {
                ArmsState.Ensure();
                try { why = ArmsGame.GunProblem(gun); if (why == null) d = ArmsAction.Start(gun, open, out why); }
                catch (Exception e) { why = Broken(e); }
            }
            if (why == null && !ArmsState.Table.Ok(ArmsState.Handle) && Kind(gun, "selfLoading", "pump"))
                why = ArmsState.Table.Problem(ArmsState.Handle);
            if (why == null && open && !ArmsState.Table.Ok(ArmsState.Latch) && Kind(gun, "breakAction"))
                why = ArmsState.Table.Problem(ArmsState.Latch);
            if (why != null)
            {
                if (run.Active) Say(call, ArmsMath.Join(new[] { why }));
                Give(call, done, false);
                yield break;
            }
            // game time: the drivers wait on the game's own motion, which moves by game time. Real time only as a backstop
            float r0 = Time.realtimeSinceStartup, g0 = Time.time;
            bool finished = false;
            while (!run.Ended && gun != null && Time.time - g0 < seconds && Time.realtimeSinceStartup - r0 < 4f * seconds)
            {
                try { finished = d.Step(); }
                catch (Exception e) { d.Problem = Broken(e); finished = true; }
                if (finished) break;
                yield return null;
            }
            try { d.End(); } catch (Exception) { }
            if (!finished && d.Problem == null)
                d.Problem = Time.time - g0 >= seconds ? $"the action was still moving after {seconds:F0} s of game time"
                                                       : $"the game ran only {Time.time - g0:F1} s of game time in {Time.realtimeSinceStartup - r0:F0} s, and the action was still moving";
            if (gun == null) d.Problem = "the gun was destroyed during the call";
            if (d.Problem != null) Say(call, d.Problem + ".");
            else if (d.Note != null) Say(call, d.Note + ".");
            Give(call, done, d.Problem == null);
        }

        static bool Kind(GameObject gun, params string[] kinds)
        {
            try { return Array.IndexOf(kinds, ArmsAction.Kind(gun)) >= 0; }
            catch (Exception) { return false; }
        }

        /// <summary>
        /// How far the gun's action is open, from 0 (closed) to 1 (all the way open): a bolt action's bolt (turned up is the
        /// first tenth), a self-loading or pump gun's bolt, a break action's barrels, a rolling block's block, or a
        /// revolver's crane. For a check's detail, as a measure of what <see cref="OpenAction"/> and
        /// <see cref="CloseAction"/> did.
        /// </summary>
        /// <param name="gun">The gun.</param>
        /// <returns>The position. -1 when the gun has no action TubeKit reads, or outside a self-test run (one log line says why).</returns>
        public float ActionPosition(GameObject gun)
        {
            if (NotHere("ActionPosition") != null) return -1f;
            if (gun == null) { Say("ActionPosition", "no gun was given."); return -1f; }
            try { return ArmsAction.IsGun(gun) ? ArmsAction.ActionPosition(gun) : Fail("ActionPosition", gun.name + " is not a gun."); }
            catch (Exception e) { Say("ActionPosition", Broken(e) + "."); return -1f; }
        }

        /// <summary>
        /// Whether the chamber the hammer strikes next holds a live round: barrel 0's chamber, or a revolver's chamber in
        /// line with its barrel. A round on a pump's carrier or in a bolt's breech is not chambered yet.
        /// </summary>
        /// <param name="gun">The gun.</param>
        /// <returns>True when a live round is chambered. False when not, or outside a self-test run (one log line says why).</returns>
        public bool IsChambered(GameObject gun)
        {
            if (NotHere("IsChambered") != null) return false;
            if (gun == null) { Say("IsChambered", "no gun was given."); return false; }
            try
            {
                if (!ArmsAction.IsGun(gun)) { Say("IsChambered", gun.name + " is not a gun."); return false; }
                return ArmsAction.Chambered(gun);
            }
            catch (Exception e) { Say("IsChambered", Broken(e) + "."); return false; }
        }

        /// <summary>Whether the gun reads its hammer or striker cocked, ready to fall when the trigger is pulled.</summary>
        /// <param name="gun">The gun.</param>
        /// <returns>True when it is cocked. False when it is not, or the object is not a gun, or outside a self-test run (one log line says why).</returns>
        public bool IsCocked(GameObject gun)
        {
            if (NotHere("IsCocked") != null) return false;
            if (gun == null) { Say("IsCocked", "no gun was given."); return false; }
            try
            {
                if (!ArmsAction.IsGun(gun)) { Say("IsCocked", gun.name + " is not a gun."); return false; }
                return ArmsAction.Cocked(gun);
            }
            catch (Exception e) { Say("IsCocked", Broken(e) + "."); return false; }
        }

        /// <summary>
        /// Works the action once, as a hand does between shots: <see cref="OpenAction"/>, then <see cref="CloseAction"/>.
        /// A bolt action and a pump gun throw the case out and feed the next round. A break action, a rolling block, and a
        /// revolver open and close again: what their opening throws out is counted, and a round goes in only with
        /// <see cref="LoadRounds"/> between the two. The SPAS-12, whose pump is locked in its semi-automatic mode, is worked
        /// in its pump mode and put back in semi-automatic. Take its safety off with <see cref="Selector"/> before the call,
        /// as a hand does: with the safety on, its bolt stays a tenth of the way back. Its action lock keeps the safety on
        /// until the hammer is cocked, so read the safety after the call.
        /// </summary>
        /// <param name="gun">The gun.</param>
        /// <param name="done">Gets the report, never null.</param>
        /// <param name="seconds">The longest each half of the stroke may take, in seconds of game time, as for
        /// <see cref="OpenAction"/>.</param>
        public IEnumerator Cycle(GameObject gun, Action<ActionReport> done, float seconds = 10f)
        {
            var r = new ActionReport();
            string why = NotHere("Cycle") ?? (gun == null ? "no gun was given." : ArmsMath.LimitArg(seconds));
            if (why == null)
            {
                ArmsState.Ensure();
                why = ArmsState.Table.Problem(ArmsState.Cases);
            }
            if (why != null)
            {
                r.Problem = why;
                if (run.Active) Say("Cycle", why);
                Give("Cycle", done, r);
                yield break;
            }
            var count = new ArmsEjections();
            ArmsState.Ejections = count;
            bool opened = false, closed = false;
            yield return Work("Cycle", gun, true, ok => opened = ok, seconds);
            if (opened) yield return Work("Cycle", gun, false, ok => closed = ok, seconds);
            // a case thrown out at the end of the stroke is let out a moment later
            float g0 = Time.time;
            while (!run.Ended && gun != null && Time.time - g0 < 0.2f) yield return null;
            if (ReferenceEquals(ArmsState.Ejections, count)) ArmsState.Ejections = null;
            r.CasesOut = count.Cases;
            r.LiveRoundsOut = count.Live;
            if (gun != null)
            {
                try { r.Chambered = ArmsAction.Chambered(gun); r.Open = ArmsGame.ActionOpen(gun); r.LiveRoundsLeft = ArmsAction.LiveRounds(gun); }
                catch (Exception e) { r.Problem = Broken(e); }
            }
            if (!opened) r.Problem = ArmsMath.Join(new[] { r.Problem, "The action did not open" });
            else if (!closed) r.Problem = ArmsMath.Join(new[] { r.Problem, "The action did not close" });
            Give("Cycle", done, r);
        }

        /// <summary>
        /// Takes every round and case out of the gun's chambers, as a hand plucks them out of open barrels or pushes a
        /// revolver's ejector rod. The action must be open (<see cref="OpenAction"/>).
        /// </summary>
        /// <param name="gun">The gun, its action open.</param>
        /// <param name="done">Gets the report, never null: what came out, and what is left.</param>
        public IEnumerator Unload(GameObject gun, Action<ActionReport> done)
        {
            var r = new ActionReport();
            string why = NotHere("Unload") ?? (gun == null ? "no gun was given." : null);
            var count = new ArmsEjections();
            if (why == null)
            {
                try { why = ArmsGame.GunProblem(gun) ?? ArmsAction.Unload(gun, count); }
                catch (Exception e) { why = Broken(e); }
            }
            if (why != null)
            {
                r.Problem = why;
                if (run.Active) Say("Unload", why);
                Give("Unload", done, r);
                yield break;
            }
            yield return null;
            r.CasesOut = count.Cases;
            r.LiveRoundsOut = count.Live;
            if (gun != null)
            {
                try { r.Chambered = ArmsAction.Chambered(gun); r.Open = ArmsGame.ActionOpen(gun); r.LiveRoundsLeft = ArmsAction.LiveRounds(gun); }
                catch (Exception e) { r.Problem = Broken(e); }
            }
            Give("Unload", done, r);
        }

        /// <summary>
        /// Cocks the gun's hammer, as a thumb draws it back: a rolling block's or a break action's. A gun whose hammer is
        /// cocked already is left as it is. A revolver's hammer stays back only under a thumb on it, which a test on the
        /// desktop does not have: for a revolver the call says so and gives false. Fire a revolver double action.
        /// </summary>
        /// <param name="gun">The gun.</param>
        /// <param name="done">Gets true when the gun reads its hammer cocked (else one log line says why). May be null.</param>
        /// <param name="seconds">The longest wait in real seconds.</param>
        public IEnumerator Cock(GameObject gun, Action<bool> done = null, float seconds = 5f)
        {
            string why = NotHere("Cock") ?? (gun == null ? "no gun was given." : ArmsMath.LimitArg(seconds));
            if (why == null)
            {
                try { why = ArmsGame.GunProblem(gun); if (why == null && !ArmsAction.Cocked(gun)) why = ArmsAction.Cock(gun); }
                catch (Exception e) { why = Broken(e); }
            }
            if (why != null)
            {
                if (run.Active) Say("Cock", ArmsMath.Join(new[] { why }));
                Give("Cock", done, false);
                yield break;
            }
            bool cocked = false;
            float r0 = Time.realtimeSinceStartup, g0 = Time.time;
            while (!run.Ended && gun != null)
            {
                try { cocked = ArmsAction.Cocked(gun); } catch (Exception) { cocked = false; }
                if (cocked && Time.time - g0 >= 0.1f) break;
                if (Time.realtimeSinceStartup - r0 > seconds || Time.time - g0 > 1f) break;
                yield return null;
            }
            if (!cocked) Say("Cock", "the hammer did not stay back.");
            Give("Cock", done, cocked);
        }

        // ------------------------------------------------------------------------------------------------ what goes with what
        ArmsCatalog catalog;
        string catalogWhy;

        /// <summary>the game's rounds, magazines, and guns, read once per run. Null when they cannot be read (catalogWhy says why)</summary>
        ArmsCatalog Catalog()
        {
            if (catalog == null && catalogWhy == null)
            {
                catalog = ArmsCatalogGame.Build(out catalogWhy);
                if (catalog == null && catalogWhy == null) catalogWhy = "the game's items could not be read";
            }
            return catalog;
        }

        /// <summary>the item's entry of the catalog, or null with one log line that says why</summary>
        ArmsCatalog.Entry Entry(string call, string itemId)
        {
            if (NotHere(call) != null) return null;
            var c = Catalog();
            if (c == null) { Say(call, catalogWhy + "."); return null; }
            var e = c.Find(itemId, out string why);
            if (e == null) Say(call, why + ".");
            return e;
        }

        /// <summary>
        /// the package's items, by content ID. Each made from a template that left its caliber or fit as the template's
        /// gets the template's when the listing could not read its own
        /// </summary>
        List<string> Own(ItemPackage package)
        {
            var ids = new List<string>();
            if (package == null || catalog == null) return ids;
            foreach (var i in package.Items)
            {
                if (i == null || i.ContentId == null) continue;
                ids.Add(i.ContentId);
                if (i.TemplateId == null) continue;
                var e = catalog.Find(i.ContentId, out _);
                if (e != null && e.Id == i.ContentId) catalog.FromTemplate(e, catalog.Find(i.TemplateId, out _));
            }
            return ids;
        }

        string Picked(string call, ArmsCatalog.Entry e, string why)
        {
            if (e == null && why != null) Say(call, why + ".");
            return e?.Id;
        }

        /// <summary>
        /// A magazine the gun takes, as the game's item definitions say: a magazine of a fit its well takes that holds a
        /// round it chambers. The package's own magazines come first, in its order. Then the game's: the capacity the gun
        /// is listed with first, then the plainest (the shortest ID).
        /// </summary>
        /// <param name="gunId">The gun's content ID or the game's item name, such as "G17Gen3" or a <see cref="PackageItem.ContentId"/>.</param>
        /// <param name="preferred">A package whose own items are tried first, or null.</param>
        /// <param name="roundId">A round the magazine must hold, or null for any round the gun chambers.</param>
        /// <returns>The magazine's content ID, or null when there is none (one log line says why).</returns>
        public string MagazineFor(string gunId, ItemPackage preferred = null, string roundId = null)
        {
            var gun = Entry("MagazineFor", gunId);
            if (gun == null) return null;
            ArmsCatalog.Entry round = null;
            if (roundId != null && (round = Entry("MagazineFor", roundId)) == null) return null;
            return Picked("MagazineFor", catalog.MagazineFor(gun, Own(preferred), round, out string why), why);
        }

        /// <summary>
        /// A round for a gun, held by the magazine <see cref="MagazineFor"/> gives it, or a round a magazine holds. The
        /// package's own rounds come first, then the gun's own default rounds, the magazine's default round, and the
        /// plainest of the calibers they share. A gun that takes no box magazine (a pump gun's tube, a break action, a
        /// revolver fed by speedloaders, a bolt action fed by stripper clips) gets a round it chambers, by the same
        /// order. A blank is never picked.
        /// </summary>
        /// <param name="itemId">A gun's or a magazine's content ID or game item name.</param>
        /// <param name="preferred">A package whose own items are tried first, or null.</param>
        /// <returns>The round's content ID, or null when there is none (one log line says why).</returns>
        public string RoundFor(string itemId, ItemPackage preferred = null)
        {
            var item = Entry("RoundFor", itemId);
            if (item == null) return null;
            return Picked("RoundFor", catalog.RoundFor(item, Own(preferred), out string why), why);
        }

        /// <summary>
        /// A self-loading gun for a magazine (it takes the magazine's fit and chambers a round the magazine holds) or for
        /// a round (it chambers the round and takes a magazine that holds it). The package's own guns come first, then
        /// the game's: for a round, those whose default rounds hold it, then the plainest.
        /// </summary>
        /// <param name="itemId">A magazine's or a round's content ID or game item name.</param>
        /// <param name="preferred">A package whose own items are tried first, or null.</param>
        /// <returns>The gun's content ID, or null when there is none (one log line says why).</returns>
        public string GunFor(string itemId, ItemPackage preferred = null)
        {
            var item = Entry("GunFor", itemId);
            if (item == null) return null;
            return Picked("GunFor", catalog.GunFor(item, Own(preferred), out string why), why);
        }

        /// <summary>
        /// Whether the gun's item definition lists the firing mode: Semi, Burst, or Auto. The definitions do not say
        /// whether a gun has a safety, so Safe is always false. To set a mode on a spawned gun, call <see cref="Selector"/>.
        /// </summary>
        /// <param name="gunId">The gun's content ID or game item name.</param>
        /// <param name="mode">The mode.</param>
        /// <returns>True when the gun has the mode. False when it has not, or it is not known (one log line says why).</returns>
        public bool HasMode(string gunId, SelfTestFireMode mode)
        {
            var gun = Entry("HasMode", gunId);
            if (gun == null) return false;
            string name = mode == SelfTestFireMode.Semi ? "semi" : mode == SelfTestFireMode.Burst ? "burst" : mode == SelfTestFireMode.Auto ? "auto" : "safe";
            bool has = catalog.HasMode(gun, name, out string why);
            if (why != null) Say("HasMode", why + ".");
            return has;
        }

        /// <summary>The rounds a magazine holds, as its item definition says. A mod's magazine says its package's capacity.</summary>
        /// <param name="magazineId">The magazine's content ID or game item name.</param>
        /// <returns>The capacity, or -1 when it is not known, such as a tube measured by length (one log line says why).</returns>
        public int Capacity(string magazineId)
        {
            var mag = Entry("Capacity", magazineId);
            if (mag == null) return -1;
            int n = catalog.Capacity(mag, out string why);
            if (why != null) Say("Capacity", why + ".");
            return n;
        }

        /// <summary>
        /// A round's base muzzle velocity in meters a second, as its item definition says, before a gun's barrel changes
        /// it. A mod's round says its own: the package's velocity, or the template's times its velocity scale.
        /// </summary>
        /// <param name="roundId">The round's content ID or game item name.</param>
        /// <returns>The velocity, or 0 when it is not known (one log line says why).</returns>
        public float BaseVelocity(string roundId)
        {
            var round = Entry("BaseVelocity", roundId);
            if (round == null) return 0f;
            float v = catalog.BaseVelocity(round, out string why);
            if (why != null) Say("BaseVelocity", why + ".");
            return v;
        }

        static void Sample(ArmsCapture cap, GameObject gun)
        {
            float pos;
            try { pos = ArmsGame.BoltPos(gun); } catch (Exception) { pos = -1f; }
            cap.Sample(Time.time, pos);
            cap.Drift((gun.transform.position - callStart).magnitude);
        }

        /// <summary>game seconds, sampling the bolt every frame, at most 5 real seconds more than asked</summary>
        IEnumerator Wait(ArmsCapture cap, GameObject gun, float game)
        {
            float g0 = Time.time, r0 = Time.realtimeSinceStartup;
            while (!run.Ended && gun != null && Time.time - g0 < game && Time.realtimeSinceStartup - r0 < game + 5f)
            {
                Sample(cap, gun);
                yield return null;
            }
        }
    }
}
