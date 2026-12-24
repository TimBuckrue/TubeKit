// A slide that cannot get behind its magazine's top round. The game picks a round up where the breech face, on its way
// back, passes the round's base: it turns the round's place in the gun into a point of the bolt's travel, and a round
// that lies outside the travel comes out as point 0. The closed slide is then already "behind" the round, so the game
// takes the round the moment the slide moves at all, chambers it without a rack, and draws no feed, since the round
// has nowhere to travel from. No game gun is built that way. A model made for another game can be: its slide's drawn
// travel and its magazine's rounds were never tied together there.
//
// The game has a setting for a pushing surface that is not the breech face (Breech.pushFeedZOffset, "offset between
// breech face and cartridge pushing surface"): the round is picked up where that surface passes its base, rides that
// far from the face, and comes onto the face as the extractor takes it. For a gun TubeKit made, this sets that offset
// when a magazine is connected, so the pick-up lands inside the travel and before the slide's hold-open: the slide's
// drawn travel and the magazine's drawn rounds both stay as the model has them. A gun whose pick-up is already inside
// its travel keeps the offset its template has.
//
// A game gun is touched only while it holds a magazine of a package that moved its top round on the template's fit
// (format 9): the same rule then keeps that round's pick-up inside the gun's travel, and the next magazine connected
// gets the gun's own offset back first. A game gun with any other magazine is never written to.
//
// Game side (v200599): CyclicBolt.Breech.ConnectMagazine(Magazine, RoundChamberingAnimation), its private
// pushFeedZOffset, breechPositions (PoseKeyframe: t, pos), breechForward, and connectedRoundHolder
// (thresholdPickUpRound, thresholdExtractRoundFromHolder), FirearmModule.firearm, Magazine.FirstRoundPose,
// CurrentRoundContainerIndex, and roundMagazineClearDistance, SelfLoadingFirearm.BoltCatches,
// BoltCatch.BoltHoldOpen, CyclicBoltHoldOpen._boltPositionNrm, SerializableObjectRoot._itemDef.
using System;
using System.Runtime.CompilerServices;
using Footlong;
using Footlong.Content;
using Footlong.FirearmModules;
using Footlong.Serialization;
using HarmonyLib;
using UnityEngine;

namespace TubeKit.Backend
{
    internal static class FeedReach
    {
        /// <summary>the latest point of the travel a round is picked up at, and how far before the hold-open it must be</summary>
        internal const float Latest = 0.9f, BeforeHoldOpen = 0.05f;
        /// <summary>a pick-up at or under this is the closed slide taking the round</summary>
        internal const float AtRest = 0.02f;
        /// <summary>where the pick-up goes when the round lies ahead of the closed breech</summary>
        internal const float Earliest = 0.3f;

        sealed class State
        {
            internal bool Known, Ours;
            internal bool Touched;              // a game gun whose offset was set for a magazine with a moved top round
            internal float Own;                 // the offset the template has
            internal float PickUp = float.NaN;  // the pick-up set for the magazine connected now
            internal float Clear;               // how far that pick-up is before the round is clear of the magazine, as a part of the travel
            internal string Logged;
        }

        static readonly ConditionalWeakTable<CyclicBolt.Breech, State> states = new ConditionalWeakTable<CyclicBolt.Breech, State>();
        static Harmony harmony;
        static bool tried;
        /// <summary>the content IDs of the magazines that moved their top round on the template's fit</summary>
        static readonly System.Collections.Generic.HashSet<string> movedTops = new System.Collections.Generic.HashSet<string>(StringComparer.Ordinal);

        /// <summary>a magazine of this content ID moved its top round on the template's fit: game guns check its feed too</summary>
        internal static void MovedTop(string contentId)
        {
            if (string.IsNullOrEmpty(contentId)) return;
            movedTops.Add(contentId);
            Ensure();
        }

        static bool HasMovedTop(Magazine magazine)
        {
            if (magazine == null || movedTops.Count == 0) return false;
            var sor = magazine.GetComponent<SerializableObjectRoot>();
            var def = sor != null ? TemplateFields.Get<object>(sor, "_itemDef", null) : null;
            string id = def is ExternalReference<ItemDef> r ? r.RefId : null;
            return id != null && movedTops.Contains(id);
        }

        /// <summary>
        /// The offset that puts the pick-up inside the travel. s: the top round's base along the breech's forward. lo and
        /// hi: the breech face fully back and closed, along the same. own: the template's offset. hold: the slide's
        /// hold-open as a part of the travel, 0 for none. False when the template's offset already does, and push is it.
        /// </summary>
        internal static bool Offset(float s, float lo, float hi, float own, float hold, out float push, out float pickUp)
        {
            push = own;
            pickUp = float.NaN;
            float travel = hi - lo;
            if (!(travel > 0.001f)) return false;
            float latest = hold > 0f ? Mathf.Min(Latest, hold - BeforeHoldOpen) : Latest;
            latest = Mathf.Max(Earliest, latest);
            float natural = (hi - (s - own)) / travel;
            pickUp = natural;
            if (natural > AtRest && natural <= latest) return false;
            pickUp = natural > latest ? latest : Earliest;
            push = s - (hi - pickUp * travel);
            return true;
        }

        /// <summary>the patch, once, when the first gun is made from a template or the first magazine moves its top round on the template's fit</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Ensure()
        {
            if (tried) return;
            tried = true;
            try
            {
                var m = AccessTools.Method(typeof(CyclicBolt.Breech), nameof(CyclicBolt.Breech.ConnectMagazine));
                if (m == null) { KitLog.Warning("items: the game's Breech.ConnectMagazine is missing, so a slide that cannot reach behind its magazine's top round takes it without a rack"); return; }
                harmony = new Harmony(TubeKitInfo.Guid + "/feed");
                harmony.Patch(m, prefix: new HarmonyMethod(typeof(FeedReach), nameof(Before)), postfix: new HarmonyMethod(typeof(FeedReach), nameof(After)));
            }
            catch (Exception e)
            {
                KitLog.Warning("items: a slide that cannot reach behind its magazine's top round takes it without a rack: " + e.GetType().Name + ": " + e.Message);
            }
        }

        static TemplateItem GunOf(FirearmBase firearm)
        {
            var sor = firearm != null ? firearm.GetComponent<SerializableObjectRoot>() : null;
            var def = sor != null ? TemplateFields.Get<object>(sor, "_itemDef", null) : null;
            string id = def is ExternalReference<ItemDef> r ? r.RefId : null;
            if (string.IsNullOrEmpty(id)) return null;
            foreach (var t in TemplateDefs.All())
                if (t.Kind == ItemKind.FirearmFromTemplate && t.ContentId == id) return t;
            return null;
        }

        static float HoldOpen(FirearmBase firearm)
        {
            var slf = firearm as SelfLoadingFirearm;
            if (slf == null) return 0f;
            float hold = 0f;
            foreach (var bc in slf.BoltCatches ?? new BoltCatch[0])
            {
                if (bc == null || bc.BoltHoldOpen == null) continue;
                float at = TemplateFields.Get<float>(bc.BoltHoldOpen, "_boltPositionNrm", 0f);
                if (at > 0f && (hold <= 0f || at < hold)) hold = at;
            }
            return hold;
        }

        // before the game works the pick-up out: the offset it works it out with
        static void Before(CyclicBolt.Breech __instance, Magazine magazine, ref float ___pushFeedZOffset, CyclicBolt.Breech.PoseKeyframe[] ___breechPositions, Vector3 ___breechForward)
        {
            try
            {
                if (__instance == null) return;
                var st = states.GetOrCreateValue(__instance);
                if (!st.Known)
                {
                    st.Known = true;
                    st.Own = ___pushFeedZOffset;
                    st.Ours = GunOf(__instance.firearm) != null;
                }
                st.PickUp = float.NaN;
                if (!st.Ours)
                {
                    // a game gun: its own offset back after a magazine with a moved top round, and nothing else for others
                    if (st.Touched) { ___pushFeedZOffset = st.Own; st.Touched = false; }
                    if (!HasMovedTop(magazine)) return;
                }
                ___pushFeedZOffset = st.Own;
                if (magazine == null || ___breechPositions == null || ___breechPositions.Length < 2 || __instance.firearm == null) return;
                var first = magazine.FirstRoundPose(magazine.CurrentRoundContainerIndex, 1, false, true);
                var inGun = __instance.firearm.transform.InverseTransformPoint(magazine.transform.TransformPoint(first.position));
                float s = Vector3.Dot(inGun, ___breechForward), lo = float.MaxValue, hi = float.MinValue;
                foreach (var k in ___breechPositions)
                {
                    float d = Vector3.Dot(k.pos, ___breechForward);
                    if (d < lo) lo = d;
                    if (d > hi) hi = d;
                }
                if (!Offset(s, lo, hi, st.Own, HoldOpen(__instance.firearm), out float push, out float pickUp)) return;
                ___pushFeedZOffset = push;
                st.Touched = !st.Ours;
                st.PickUp = pickUp;
                st.Clear = Mathf.Max(0f, magazine.roundMagazineClearDistance) / (hi - lo);
                string line = $"items: {__instance.firearm.name} with {magazine.name}: the top round's base is {(hi - s) * 1000f:F1} mm behind the chamber and the slide travels {(hi - lo) * 1000f:F1} mm, "
                              + $"so the slide pushes the round from {-push * 1000f:F1} mm behind its face and picks it up at {pickUp:F2} of its travel";
                if (st.Logged != line) { st.Logged = line; KitLog.Detail(line); }
            }
            catch (Exception e) { KitLog.Debug("items: the feed's reach was not checked: " + e.GetType().Name + ": " + e.Message); }
        }

        // after it: the round is clear of the magazine once the pushing surface has moved it out, not once the face has passed
        static void After(CyclicBolt.Breech __instance, bool __result, ref CyclicBolt.Breech.ConnectedRoundHolder ___connectedRoundHolder)
        {
            try
            {
                if (!__result || __instance == null || !states.TryGetValue(__instance, out var st) || float.IsNaN(st.PickUp)) return;
                ___connectedRoundHolder.thresholdPickUpRound = st.PickUp;
                ___connectedRoundHolder.thresholdExtractRoundFromHolder = Mathf.Max(AtRest, st.PickUp - st.Clear);
            }
            catch (Exception e) { KitLog.Debug("items: the feed's reach was not set: " + e.GetType().Name + ": " + e.Message); }
        }
    }
}
