using System;
using System.Collections;
using System.Collections.Generic;
using TubeKit.Backend;
using UnityEngine;

namespace TubeKit
{
    /// <summary>
    /// Puts the player's hand on an item's grab point, for a self-test: shows it as the game draws it, holds a blend at a
    /// value, and reads the drawn joints. Reach it as <c>run.Hands</c>. Every member is for the main thread.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The game's own hand code shapes the hand: <see cref="Show"/> gives the grab point to the hand's animator, which
    /// mixes the grab point's main shape and alternates every frame as in a hand that holds the item. On the desktop the
    /// game keeps the hands switched off. Show switches on what is off for as long as the hand is shown, and
    /// <see cref="Clear"/> switches it off again. The suite's end runs Clear.
    /// </para>
    /// <para>
    /// One hand is shown at a time: a second Show clears the first. A picture taken with <see cref="SelfTestRun.Picture"/>
    /// while a hand is shown draws it. Joints are named by TubeKit's names, as an item package's hand shapes name them
    /// (<c>palm</c>, <c>wrist</c>, <c>thumb1</c> to <c>thumb4</c>, <c>index1</c> to <c>index5</c>, and so on).
    /// </para>
    /// <para>
    /// Outside a self-test run every call does nothing: it logs one line and gives false or null.
    /// </para>
    /// </remarks>
    /// <example>
    /// <code>
    /// GameObject gun = null;
    /// yield return run.Spawn("G17Gen3", place, g =&gt; gun = g);
    /// run.Arms.Steady(gun);
    /// bool shown = false;
    /// yield return run.Hands.Show(gun, "_MainGrip", HandSide.Right, ok =&gt; shown = ok);
    /// HandReading grip = run.Hands.Read();
    /// yield return run.Hands.Blend("TRIGGER_PRESS", 1f);
    /// HandReading pressed = run.Hands.Read();
    /// run.Check("the trigger bends the index finger", Quaternion.Angle(grip.Joints["index2"], pressed.Joints["index2"]) &gt; 5f);
    /// run.Hands.Clear();
    /// </code>
    /// </example>
    public sealed class SelfTestHands
    {
        const float SettleMin = 0.5f;
        readonly SelfTestRun run;

        internal SelfTestHands(SelfTestRun run) { this.run = run; }

        string NotHere(string call)
        {
            if (run.Active) return null;
            string why = "Hands." + call + " works only in a self-test run.";
            run.Log(why);
            return why;
        }

        void Say(string call, string why) => run.Log("Hands." + call + ": " + why);

        static string Broken(Exception e)
        {
            var inner = e is System.Reflection.TargetInvocationException && e.InnerException != null ? e.InnerException : e;
            return "the game is not as TubeKit knows it (" + inner.GetType().Name + ": " + inner.Message + ")";
        }

        void Give(string call, Action<bool> done, bool value)
        {
            if (done != null) Safe.Run(run.Mod.Log, run.Suite + ": the " + call + " callback", () => done(value));
        }

        /// <summary>
        /// Puts one of the player's hands on a grab point of an item and waits until the drawn hand stops moving.
        /// </summary>
        /// <param name="item">The item, as <see cref="SelfTestRun.Spawn"/> gives it. Hold it still first with
        /// <see cref="SelfTestArms.Steady"/>, or it falls while the hand is drawn on it.</param>
        /// <param name="grabPoint">The grab point's object name, such as "_MainGrip", or its path under the item, as an item
        /// package's hand shape names it. Null: a gun's main grip, else the item's first grab point with a shape.</param>
        /// <param name="hand">Left or Right.</param>
        /// <param name="done">Gets true when the hand is on the grab point and drawn at the grab point's shape (else one
        /// log line says why). May be null.</param>
        /// <param name="seconds">The longest wait in real seconds.</param>
        public IEnumerator Show(GameObject item, string grabPoint, HandSide hand, Action<bool> done = null, float seconds = 5f)
        {
            string why = NotHere("Show") ?? (item == null ? "no item was given." : hand == HandSide.Both ? "give one hand, Left or Right." : ArmsMath.LimitArg(seconds));
            Clear();
            HandsSession s = null;
            if (why == null)
            {
                try
                {
                    var gp = HandsGame.Find(item, grabPoint, out why);
                    var anim = gp != null ? HandsGame.Animator(HandsGame.Of(hand), out why) : null;
                    if (gp != null && anim != null)
                    {
                        s = HandsGame.Begin(item, gp, anim, HandsGame.Of(hand));
                        HandsState.Current = s;
                        if (!HandsGame.AnimatorRuns(s)) why = "the " + hand + " hand animator is still off after switching on " + s.SwitchedOn.Count + " object(s).";
                    }
                }
                catch (Exception e) { why = Broken(e); }
            }
            if (why != null)
            {
                if (run.Active) Say("Show", why);
                Clear();
                Give("Show", done, false);
                yield break;
            }
            yield return null;   // the animator's Start runs before its first Update
            try { HandsGame.Grab(s); }
            catch (Exception e) { why = Broken(e); }
            bool ok = false;
            if (why == null)
            {
                yield return Settle(s, seconds);
                try
                {
                    float mm = HandsGame.WristToShapeMm(s);
                    ok = HandsGame.Grabbing(s) && mm < 5f;
                    if (!ok) why = HandsGame.Grabbing(s)
                        ? $"the drawn wrist is {mm:F1} mm from the grab point's shape, not within 5 mm."
                        : "the hand let go of the grab point.";
                }
                catch (Exception e) { why = Broken(e); }
            }
            if (!ok) Say("Show", why);
            Give("Show", done, ok);
        }

        /// <summary>waits until the drawn joints stop moving: at least half a second, at most the limit, taking the grab again when something cleared it</summary>
        IEnumerator Settle(HandsSession s, float seconds)
        {
            float r0 = Time.realtimeSinceStartup;
            Quaternion[] lastRot = null;
            Vector3[] lastPos = null;
            int still = 0;
            while (!run.Ended && Time.realtimeSinceStartup - r0 < seconds)
            {
                yield return null;
                if (HandsState.Current != s) yield break;
                bool again = false, broken = false;
                float deg = float.PositiveInfinity, mm = float.PositiveInfinity;
                try
                {
                    again = HandsGame.Grab(s);
                    HandsGame.Motion(s, ref lastRot, ref lastPos, out deg, out mm);
                }
                catch (Exception) { broken = true; }
                if (broken) yield break;
                if (again) { still = 0; continue; }
                if (Time.realtimeSinceStartup - r0 >= SettleMin && deg < 0.05f && mm < 0.02f) still++;
                else still = 0;
                if (still >= 10) yield break;
            }
        }

        /// <summary>
        /// Holds every alternate of a blend ID on the shown grab point at a value, against the item's own scripts, and
        /// waits until the drawn hand stops moving. Held until <see cref="Clear"/>. Another call for the same ID changes
        /// the value.
        /// </summary>
        /// <param name="id">The blend ID, such as "TRIGGER_PRESS".</param>
        /// <param name="value">From 0 to 1.</param>
        /// <param name="done">Gets true when the grab point has an alternate of that ID (else one log line names the IDs it
        /// has). May be null.</param>
        /// <param name="seconds">The longest wait in real seconds.</param>
        public IEnumerator Blend(string id, float value, Action<bool> done = null, float seconds = 5f)
        {
            var s = HandsState.Current;
            string why = NotHere("Blend") ?? (s == null ? "no hand is shown: call Show first." : string.IsNullOrEmpty(id) ? "no blend ID was given."
                : float.IsNaN(value) || value < 0f || value > 1f ? "the value must be from 0 to 1." : ArmsMath.LimitArg(seconds));
            int n = 0;
            if (why == null)
            {
                try
                {
                    n = HandsGame.Hold(s, id, value);
                    if (n == 0) why = "the grab point " + s.GripPath + " has no alternate " + id + " (it has: " + string.Join(", ", HandsGame.BlendIds(s)) + ").";
                }
                catch (Exception e) { why = Broken(e); }
            }
            if (why != null)
            {
                if (run.Active) Say("Blend", why);
                Give("Blend", done, false);
                yield break;
            }
            yield return Settle(s, seconds);
            Give("Blend", done, true);
        }

        /// <summary>
        /// Takes a picture of the shown hand on its item, as <see cref="SelfTestRun.Picture"/> does, from one side of the
        /// item as the player sees it, at a distance that shows the whole hand and item, and checks that the hand is in it.
        /// </summary>
        /// <remarks>
        /// The camera looks at the middle of the item and the hand from the side, a little above and behind, with a
        /// vertical field of view of 40 degrees. The hand is in the picture when the wrist and the index fingertip are
        /// inside the frame and no collider of the level is between the camera and either: the item's own and the
        /// player's do not count. When the level is between, the camera is lifted up to 1.5 m first, with one log line.
        /// Put the item where nothing stands beside it, such as 1.2 m above the floor in front of the player, held still
        /// with <see cref="SelfTestArms.Steady"/>. On the desktop no headset tracks, so the player's head is at floor height.
        /// </remarks>
        /// <param name="name">The picture's name: the file is <c>&lt;suite&gt;_&lt;name&gt;.png</c>.</param>
        /// <param name="side">Right or Left: the side of the item the camera is on.</param>
        /// <param name="done">Gets true when the picture was taken with the hand in it (else one log line says why). May be null.</param>
        public IEnumerator Picture(string name, HandSide side = HandSide.Right, Action<bool> done = null)
        {
            const float fov = 40f;
            var s = HandsState.Current;
            string why = NotHere("Picture") ?? (s == null ? "no hand is shown: call Show first." : null);
            Vector3 from = Vector3.zero, at = Vector3.zero, wrist = Vector3.zero, tip = Vector3.zero;
            if (why == null)
            {
                try
                {
                    if (!HandsGame.Frame(s, out wrist, out tip, out var b)) why = "the hand has no drawn joints.";
                    else
                    {
                        at = b.center;
                        var head = HandsGame.Head(at);
                        var fwd = Vector3.ProjectOnPlane(at - head, Vector3.up);
                        fwd = fwd.sqrMagnitude > 1e-6f ? fwd.normalized : Vector3.forward;
                        var right = Vector3.Cross(Vector3.up, fwd).normalized * (side == HandSide.Left ? -1f : 1f);
                        float dist = Mathf.Max(0.3f, b.extents.magnitude / Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad) * 1.15f);
                        from = at + (right + Vector3.up * 0.25f - fwd * 0.3f).normalized * dist;
                        // a floor or a wall between the camera and the hand: the camera goes up, 10 cm at a time, up to 1.5 m
                        float lift = 0f;
                        while (lift < 1.5f && (HandsGame.Blocker(s, from + Vector3.up * lift, wrist) != null || HandsGame.Blocker(s, from + Vector3.up * lift, tip) != null))
                            lift += 0.1f;
                        if (lift > 0f && lift < 1.5f)
                        {
                            from += Vector3.up * lift;
                            run.Log("Hands.Picture: " + name + ": the camera was lifted " + lift.ToString("F1") + " m, so the level is not between it and the hand.");
                        }
                    }
                }
                catch (Exception e) { why = Broken(e); }
            }
            if (why != null)
            {
                if (run.Active) Say("Picture", why);
                Give("Picture", done, false);
                yield break;
            }
            yield return run.Picture(name, from, at, fov);
            bool ok = run.LastPictureBrightness >= 0f;
            if (!ok) why = "the picture was not taken.";
            try
            {
                var look = Quaternion.LookRotation(at - from, Vector3.up);
                float halfV = fov * 0.5f, halfH = Mathf.Atan(Mathf.Tan(halfV * Mathf.Deg2Rad) * 16f / 9f) * Mathf.Rad2Deg;
                foreach (var (what, p) in new[] { ("the wrist", wrist), ("the index fingertip", tip) })
                {
                    var local = Quaternion.Inverse(look) * (p - from);
                    float h = Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg, v = Mathf.Atan2(local.y, local.z) * Mathf.Rad2Deg;
                    if (local.z <= 0f || Mathf.Abs(h) > halfH || Mathf.Abs(v) > halfV) { ok = false; why = what + " is outside the picture."; break; }
                    var blocker = HandsGame.Blocker(s, from, p);
                    if (blocker != null) { ok = false; why = what + " is hidden behind " + blocker.name + "."; break; }
                }
            }
            catch (Exception e) { ok = false; why = Broken(e); }
            if (!ok) Say("Picture", name + ": " + why);
            Give("Picture", done, ok);
        }

        /// <summary>Reads the shown hand as it is drawn now.</summary>
        /// <returns>The drawn joints and the wrist's place. Null when no hand is shown (one log line says why).</returns>
        public HandReading Read()
        {
            var s = HandsState.Current;
            string why = NotHere("Read") ?? (s == null ? "no hand is shown: call Show first." : null);
            if (why != null)
            {
                if (run.Active) Say("Read", why);
                return null;
            }
            try
            {
                var rot = new Quaternion[HandJoints.Count];
                if (!HandsGame.Read(s, rot, out var pos)) { Say("Read", "the hand has no drawn joints."); return null; }
                var joints = new Dictionary<string, Quaternion>(StringComparer.Ordinal);
                for (int i = 0; i < HandJoints.Count; i++) joints[HandJoints.Names[i]] = rot[i];
                return new HandReading(s.Hand == Footlong.Input.XRHand.Left ? HandSide.Left : HandSide.Right, s.GripPath, joints, pos, HandsGame.WristToShapeMm(s));
            }
            catch (Exception e)
            {
                Say("Read", Broken(e));
                return null;
            }
        }

        /// <summary>
        /// Takes the hand away: the blends held let go, the hand's grab as before <see cref="Show"/>, and what Show switched
        /// on switched off again. Nothing when no hand is shown.
        /// </summary>
        public void Clear()
        {
            var s = HandsState.Current;
            if (s == null) return;
            HandsState.Current = null;
            try { HandsGame.End(s); }
            catch (Exception e) { Say("Clear", Broken(e)); }
        }
    }

    /// <summary>A hand as it was drawn on a grab point, from <see cref="SelfTestHands.Read"/>.</summary>
    public sealed class HandReading
    {
        internal HandReading(HandSide hand, string grabPoint, IReadOnlyDictionary<string, Quaternion> joints, Vector3 wrist, float toShape)
        {
            Hand = hand;
            GrabPoint = grabPoint;
            Joints = joints;
            WristPosition = wrist;
            WristToShapeMillimeters = toShape;
        }

        /// <summary>Left or Right.</summary>
        public HandSide Hand { get; }

        /// <summary>The grab point's path under the item.</summary>
        public string GrabPoint { get; }

        /// <summary>
        /// Each joint's drawn rotation by TubeKit's joint name, relative to its parent joint. The wrist's is relative to the
        /// grab point, as in an item package's hand shape.
        /// </summary>
        public IReadOnlyDictionary<string, Quaternion> Joints { get; }

        /// <summary>The wrist's drawn place in the grab point's frame, in meters.</summary>
        public Vector3 WristPosition { get; }

        /// <summary>How far the drawn wrist is from the wrist of the grab point's shape as the game mixes it now, in millimeters.</summary>
        public float WristToShapeMillimeters { get; }
    }
}
