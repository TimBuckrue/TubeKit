// What SelfTestHands needs of the game: a hand put on an item's grab point by the game's own HandAnimator, a blend held
// at a value against the item's own scripts, and the drawn hand read back (tests\hands\probe proved each). Each step on
// the game is in its own method that is never inlined, called inside a guard, so a game update that moved a member makes
// only that call fail, with the reason.
//
// On the desktop the game keeps the hands' controller objects switched off: Show switches on every switched-off object
// above the glove's root (and the animator) for as long as the hand is shown, and Clear switches them off again. A blend
// is held as the hand probe holds it: the game's own scripts set some blends every frame (the trigger's go back to 0
// while no hand holds the gun), so a held alternate gets another ID while held, which those scripts no longer find, and
// a type of Custom. Clear puts back the ID, the type, and the value. The suite's end runs Clear.
//
// Game side (v200596): Singleton<Player>.I.GetInteractionHand(XRHand), InteractionHand.animator, HandAnimator
// (WearingGloves, GrabbingPoint, MimicPlayer, SetGrab), Gloves (GetRoot, GetBones), GrabPoint (alternatePoses,
// ReadBlendedPose), GrabPoint.BlendBehaviour (id, type, value), HandPose.bonePositions, FirearmBase.mainGrip.
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Footlong;
using UnityEngine;
using XRHand = Footlong.Input.XRHand;

namespace TubeKit.Backend
{
    /// <summary>the hand shown now, and what to put back</summary>
    internal sealed class HandsSession
    {
        internal const string HeldMark = " (held by TubeKit's test)";

        internal HandAnimator Anim;
        internal XRHand Hand;
        internal GrabPoint Grip;
        internal GameObject Item;
        internal string GripPath;
        internal GrabPoint GrabBefore;
        internal readonly List<GameObject> SwitchedOn = new List<GameObject>();
        internal readonly List<(GrabPoint.BlendBehaviour bb, string id, GrabPoint.BlendBehaviour.BlendTypes type, float value)> Held =
            new List<(GrabPoint.BlendBehaviour, string, GrabPoint.BlendBehaviour.BlendTypes, float)>();
    }

    internal static class HandsState
    {
        internal static HandsSession Current;

        /// <summary>the suite's end: the hand let go and everything put back</summary>
        internal static void EndOfSuite()
        {
            if (Current == null) return;
            try { HandsGame.End(Current); } catch (Exception) { }
            Current = null;
        }
    }

    internal static class HandsGame
    {
        internal static XRHand Of(HandSide side) => side == HandSide.Left ? XRHand.Left : XRHand.Right;

        /// <summary>
        /// the item's grab point: by object name or path under the item, or with no name the gun's main grip, else the
        /// first grab point with a main shape. Null with the reason
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static GrabPoint Find(GameObject item, string name, out string why)
        {
            why = null;
            var all = item.GetComponentsInChildren<GrabPoint>(true);
            if (all.Length == 0) { why = item.name + " has no grab points."; return null; }
            if (string.IsNullOrEmpty(name))
            {
                var fb = item.GetComponentInChildren<FirearmBase>(true);
                if (fb != null && fb.mainGrip != null) return fb.mainGrip;
                foreach (var g in all) if (g != null && g.mainPose != null) return g;
                return all[0];
            }
            foreach (var g in all)
                if (g != null && (g.name == name || HandShapes.PathOf(g.transform, item.transform) == name)) return g;
            var names = new List<string>();
            foreach (var g in all) if (g != null) names.Add(HandShapes.PathOf(g.transform, item.transform));
            why = item.name + " has no grab point " + name + " (it has: " + string.Join(", ", names) + ").";
            return null;
        }

        /// <summary>the player's hand animator, or null with the reason</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static HandAnimator Animator(XRHand hand, out string why)
        {
            why = null;
            var p = Singleton<Player>.I;
            var ih = p != null ? p.GetInteractionHand(hand) : null;
            var anim = ih != null ? ih.animator : null;
            if (anim == null) why = "the player has no " + hand + " hand animator.";
            else if (anim.MimicPlayer) { why = "the " + hand + " hand animator follows the player's own hand, so it takes no grab point."; anim = null; }
            return anim;
        }

        /// <summary>switches on what is off above the glove's root and the animator, and starts the session</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static HandsSession Begin(GameObject item, GrabPoint gp, HandAnimator anim, XRHand hand)
        {
            var s = new HandsSession { Anim = anim, Hand = hand, Grip = gp, Item = item, GripPath = HandShapes.PathOf(gp.transform, item.transform), GrabBefore = anim.GrabbingPoint };
            var gl = anim.WearingGloves;
            var from = new List<Transform>();
            if (gl != null && gl.GetRoot(hand) != null) from.Add(gl.GetRoot(hand).transform);
            from.Add(anim.transform);
            var off = new List<GameObject>();
            foreach (var start in from)
                for (var t = start; t != null; t = t.parent)
                    if (!t.gameObject.activeSelf && !off.Contains(t.gameObject)) off.Add(t.gameObject);
            off.Reverse();
            foreach (var g in off)
            {
                g.SetActive(true);
                s.SwitchedOn.Add(g);
            }
            return s;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static bool AnimatorRuns(HandsSession s) => s.Anim != null && s.Anim.isActiveAndEnabled;

        /// <summary>the hand takes the grab point (again, when something such as the pause cleared it): true when it did now</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static bool Grab(HandsSession s)
        {
            if (s.Anim == null || s.Grip == null || s.Anim.GrabbingPoint == s.Grip) return false;
            s.Anim.SetGrab(s.Grip);
            return true;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static bool Grabbing(HandsSession s) => s.Anim != null && s.Grip != null && s.Anim.GrabbingPoint == s.Grip;

        /// <summary>the drawn bones in the game's joint order, or null</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static Transform[] Bones(HandsSession s)
        {
            var gl = s.Anim != null ? s.Anim.WearingGloves : null;
            var b = gl != null ? gl.GetBones(s.Hand) : null;
            return b != null && b.Length == HandJoints.Count ? b : null;
        }

        /// <summary>how far the drawn wrist is from the wrist of the grab point's blended shape, in millimeters; NaN when unknown</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static float WristToShapeMm(HandsSession s)
        {
            var b = Bones(s);
            if (b == null || b[HandJoints.Wrist] == null || s.Grip == null) return float.NaN;
            var p = s.Grip.ReadBlendedPose(s.Hand);
            if (!HandPose.Valid(p)) return float.NaN;
            return Vector3.Distance(b[HandJoints.Wrist].position, s.Grip.transform.TransformPoint(p.bonePositions[HandJoints.Wrist])) * 1000f;
        }

        /// <summary>the drawn hand: each joint's rotation relative to its parent (the wrist's to the grab point), and the wrist's place</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static bool Read(HandsSession s, Quaternion[] rot, out Vector3 wristPos)
        {
            wristPos = Vector3.zero;
            var b = Bones(s);
            if (b == null || s.Grip == null) return false;
            var g = s.Grip.transform;
            for (int i = 0; i < HandJoints.Count; i++)
            {
                if (b[i] == null) return false;
                rot[i] = i == HandJoints.Wrist ? Quaternion.Inverse(g.rotation) * b[i].rotation : b[i].localRotation;
            }
            wristPos = g.InverseTransformPoint(b[HandJoints.Wrist].position);
            return true;
        }

        /// <summary>the largest change of a drawn joint's local rotation (degrees) and place (millimeters) since the last call</summary>
        internal static void Motion(HandsSession s, ref Quaternion[] lastRot, ref Vector3[] lastPos, out float deg, out float mm)
        {
            deg = float.PositiveInfinity;
            mm = float.PositiveInfinity;
            var b = Bones(s);
            if (b == null) return;
            var r = new Quaternion[b.Length];
            var p = new Vector3[b.Length];
            for (int i = 0; i < b.Length; i++)
            {
                r[i] = b[i] != null ? b[i].localRotation : Quaternion.identity;
                p[i] = b[i] != null ? b[i].localPosition : Vector3.zero;
            }
            if (lastRot != null && lastRot.Length == r.Length)
            {
                deg = 0f;
                mm = 0f;
                for (int i = 0; i < r.Length; i++)
                {
                    deg = Mathf.Max(deg, Quaternion.Angle(lastRot[i], r[i]));
                    mm = Mathf.Max(mm, (lastPos[i] - p[i]).magnitude * 1000f);
                }
            }
            lastRot = r;
            lastPos = p;
        }

        /// <summary>the drawn wrist and index fingertip in the world, and the bounds of the item's and the hand's renderers</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static bool Frame(HandsSession s, out Vector3 wrist, out Vector3 tip, out Bounds bounds)
        {
            wrist = tip = Vector3.zero;
            bounds = new Bounds();
            var b = Bones(s);
            if (b == null || b[HandJoints.Wrist] == null || b[IndexTip] == null || s.Item == null) return false;
            wrist = b[HandJoints.Wrist].position;
            tip = b[IndexTip].position;
            bounds = new Bounds(wrist, Vector3.zero);
            bounds.Encapsulate(tip);
            foreach (var r in s.Item.GetComponentsInChildren<Renderer>(false))
                if (r.enabled && r.gameObject.activeInHierarchy) bounds.Encapsulate(r.bounds);
            var gl = s.Anim != null ? s.Anim.WearingGloves : null;
            var root = gl != null ? gl.GetRoot(s.Hand) : null;
            if (root != null)
                foreach (var r in root.GetComponentsInChildren<Renderer>(false))
                    if (r.enabled && r.gameObject.activeInHierarchy && r.bounds.size.magnitude < 1f) bounds.Encapsulate(r.bounds);
            return true;
        }

        const int IndexTip = 10;

        /// <summary>the player's head, where the picture's sides are seen from, else the point one meter behind</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static Vector3 Head(Vector3 orElseBehind)
        {
            var p = Singleton<Player>.I;
            return p != null && p.Head != null ? p.Head.position : orElseBehind - Vector3.forward;
        }

        /// <summary>the first collider between two points that is not the item's or the player's, or null</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static Collider Blocker(HandsSession s, Vector3 from, Vector3 to)
        {
            var d = to - from;
            float len = d.magnitude;
            if (len < 1e-4f) return null;
            var player = Singleton<Player>.I != null ? Singleton<Player>.I.transform : null;
            Collider first = null;
            float best = float.MaxValue;
            foreach (var h in Physics.RaycastAll(from, d / len, len - 0.01f, ~0, QueryTriggerInteraction.Ignore))
            {
                var t = h.collider != null ? h.collider.transform : null;
                if (t == null || (s.Item != null && t.IsChildOf(s.Item.transform)) || (player != null && t.IsChildOf(player))) continue;
                if (s.Anim != null && t.IsChildOf(s.Anim.transform)) continue;
                if (h.distance < best) { best = h.distance; first = h.collider; }
            }
            return first;
        }

        /// <summary>holds every alternate of the ID at the value: how many there are on the grab point</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static int Hold(HandsSession s, string id, float value)
        {
            int n = 0;
            foreach (var h in s.Held)
                if (h.id == id) { h.bb.value = value; n++; }
            if (n > 0) return n;
            foreach (var a in s.Grip.alternatePoses ?? new GrabPoint.AlternatePose[0])
            {
                var bb = a.blendBehaviour;
                if (bb == null || bb.id != id) continue;
                s.Held.Add((bb, bb.id, bb.type, bb.value));
                bb.id = id + HandsSession.HeldMark;
                bb.type = GrabPoint.BlendBehaviour.BlendTypes.Custom;
                bb.value = value;
                n++;
            }
            return n;
        }

        /// <summary>the blend IDs of the grab point's alternates, for a log line</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static List<string> BlendIds(HandsSession s)
        {
            var ids = new List<string>();
            foreach (var a in s.Grip.alternatePoses ?? new GrabPoint.AlternatePose[0])
            {
                string id = a.blendBehaviour?.id;
                if (id != null && id.EndsWith(HandsSession.HeldMark, StringComparison.Ordinal)) id = id.Substring(0, id.Length - HandsSession.HeldMark.Length);
                if (id != null && !ids.Contains(id)) ids.Add(id);
            }
            return ids;
        }

        /// <summary>the blends let go, the grab as it was before, and the switched-on objects off again, last first</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void End(HandsSession s)
        {
            foreach (var h in s.Held)
            {
                if (h.bb == null) continue;
                h.bb.id = h.id;
                h.bb.type = h.type;
                h.bb.value = h.value;
            }
            s.Held.Clear();
            if (s.Anim != null && s.Anim.GrabbingPoint != s.GrabBefore) s.Anim.SetGrab(s.GrabBefore);
            for (int i = s.SwitchedOn.Count - 1; i >= 0; i--)
                if (s.SwitchedOn[i] != null) s.SwitchedOn[i].SetActive(false);
            s.SwitchedOn.Clear();
        }
    }
}
