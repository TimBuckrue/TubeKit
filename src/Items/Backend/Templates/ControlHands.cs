// Format 8's firearm.hands on a gun's inactive copy (FirearmTemplates.Edit and ActionTemplates.Edit call Edit), and the
// template's own hands for its sheet (Read).
//
// The game keeps, on each control a hand works by a button, which hand may work it: a Player.Handedness of Left (1),
// Right (2), Both (3), or None (0). The hand meant is the player's left or right hand holding the grab point the control
// is worked from, which is the gun's main grip for a control of grab type Firearm and the control's own grab point
// otherwise. Each frame the control looks at that grab point's main holding hand and lets its button work the control
// only when the setting includes that hand. A hand that may not work it never starts the control's reach or press, so
// its hand pose states stay at rest on that hand too. The controls and where each keeps its setting:
//   magazineRelease   every MagazineRelease, private handedness
//   slideRelease      every BoltCatchInteraction of type BoltCatch, private disengageHandedness (dropping the slide or
//                     bolt)
//   slideLock         every BoltCatchInteraction of type BoltCatch, private engageHandedness (holding it open)
//   carrierRelease    every BoltCatchInteraction of type RoundCarrierHoldOpen (v200609, the SPAS-12's), private
//                     disengageHandedness: letting the round carrier down. Its engageHandedness stays the template's
//   safety, selector  every FCGSelectorInteraction, private _handedness: safety for one whose selector (its
//                     _selectorIndex into FireControlGroup.selectors.selectors) has Safe and one firing position, as
//                     FirearmTemplates.Role picks the safety part, selector for the others
//   actionLock        every ActionLockInteraction, private handedness, and every FCGSelectorInteraction of a selector an
//                     action lock owns (FirearmTemplates.LockSelectors, the SPAS-12's), private _handedness
// The AK's selector lever (FCGLeverSelectorInteraction) is worked by grabbing it, by any hand, so it has no setting.
//   cylinderRelease   a revolver's cylinder: each of releaseLatchGrabPoints, private handedness
//   ejector           a revolver's cylinder: each of ejectorGrabPoints, private handedness
//   hammer            a revolver: each of singleActionHammerGrabPoints, private handedness
// The game reads them live, except BoltCatchInteraction's Awake, which picks its first direction from them. All of it
// is set here before the copy wakes, so the game's own code sees the package's values from the start.
//
// A gun with more than one of a control (one for each hand, say) keeps the ones that already allow the asked hand: when
// the asked hands are among those the control's parts allow together, each part keeps only the asked hands of its own.
// Otherwise every part gets the asked hands. None takes every part's hands away.
//
// Game side (v200609): MagazineRelease, BoltCatchInteraction (_type), FCGSelectorInteraction (_selectorIndex),
// SPASActionLock (_selectorIndex), ActionLockInteraction, Revolver (Cylinder, singleActionHammerGrabPoints), Revolver.RevolverCylinder
// (releaseLatchGrabPoints, ejectorGrabPoints), their grab point entries' handedness, Player.Handedness,
// SelfLoadingFirearm.FireControlGroup.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Footlong;
using Footlong.FirearmModules;
using UnityEngine;

namespace TubeKit.Backend
{
    internal static class ControlHands
    {
        /// <summary>one place the game keeps a control's hands: the object and its field's name</summary>
        internal struct Slot
        {
            internal object Owner;
            internal string Field;
        }

        /// <summary>a control's words in a sentence, such as "magazine release"</summary>
        internal static string Words(string control)
        {
            switch (control)
            {
                case "magazineRelease": return "magazine release";
                case "slideRelease": return "slide release";
                case "slideLock": return "slide lock";
                case "carrierRelease": return "carrier release";
                case "safety": return "safety";
                case "selector": return "fire selector";
                case "actionLock": return "action lock";
                case "cylinderRelease": return "cylinder release";
                case "ejector": return "ejector";
                case "hammer": return "hammer";
            }
            return control;
        }

        /// <summary>the package's word for a Player.Handedness</summary>
        internal static string Word(Player.Handedness h)
        {
            switch (h)
            {
                case Player.Handedness.Both: return "both";
                case Player.Handedness.Left: return "left";
                case Player.Handedness.Right: return "right";
                default: return "none";
            }
        }

        /// <summary>the Player.Handedness of the package's word</summary>
        internal static Player.Handedness Of(string word)
        {
            switch (word)
            {
                case "both": return Player.Handedness.Both;
                case "left": return Player.Handedness.Left;
                case "right": return Player.Handedness.Right;
                default: return Player.Handedness.None;
            }
        }

        /// <summary>every place the gun keeps a control's hands, by control, in PackageReader.HandControls order. A control the gun lacks is not in it</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static Dictionary<string, List<Slot>> Slots(GameObject root)
        {
            var d = new Dictionary<string, List<Slot>>(StringComparer.Ordinal);
            void Add(string control, object owner, string field)
            {
                if (owner == null || TemplateFields.Field(owner.GetType(), field) == null) return;
                if (!d.TryGetValue(control, out var list)) d[control] = list = new List<Slot>();
                list.Add(new Slot { Owner = owner, Field = field });
            }
            foreach (var r in root.GetComponentsInChildren<MagazineRelease>(true)) Add("magazineRelease", r, "handedness");
            foreach (var b in root.GetComponentsInChildren<BoltCatchInteraction>(true))
            {
                if (TemplateFields.Get<object>(b, "_type", null)?.ToString() == "RoundCarrierHoldOpen")
                {
                    Add("carrierRelease", b, "disengageHandedness");
                    continue;
                }
                Add("slideRelease", b, "disengageHandedness");
                Add("slideLock", b, "engageHandedness");
            }
            var slf = root.GetComponent<SelfLoadingFirearm>();
            var sels = slf != null ? TemplateFields.Get<IList>(TemplateFields.Get<object>(slf.FireControlGroup, "selectors", null), "selectors", null) : null;
            var locks = FirearmTemplates.LockSelectors(root);
            foreach (var s in root.GetComponentsInChildren<FCGSelectorInteraction>(true))
            {
                int i = TemplateFields.Get(s, "_selectorIndex", -1);
                if (locks.Contains(i)) { Add("actionLock", s, "_handedness"); continue; }
                Add(sels != null && i >= 0 && i < sels.Count && IsSafety(sels[i]) ? "safety" : "selector", s, "_handedness");
            }
            foreach (var a in root.GetComponentsInChildren<ActionLockInteraction>(true)) Add("actionLock", a, "handedness");
            if (root.GetComponent<FirearmBase>() is Footlong.Revolver rev)
            {
                var cyl = rev.Cylinder;
                foreach (var g in Entries(cyl, "releaseLatchGrabPoints")) Add("cylinderRelease", g, "handedness");
                foreach (var g in Entries(cyl, "ejectorGrabPoints")) Add("ejector", g, "handedness");
                foreach (var g in Entries(rev, "singleActionHammerGrabPoints")) Add("hammer", g, "handedness");
            }
            var ordered = new Dictionary<string, List<Slot>>(StringComparer.Ordinal);
            foreach (var c in PackageReader.HandControls) if (d.TryGetValue(c, out var l)) ordered[c] = l;
            return ordered;
        }

        /// <summary>the entries of an array field, each with a grab point, or none</summary>
        static IEnumerable<object> Entries(object o, string field)
        {
            if (o == null || TemplateFields.Field(o.GetType(), field) == null) yield break;
            if (!(TemplateFields.Get<object>(o, field, null) is IList list)) yield break;
            foreach (var e in list)
                if (e != null && TemplateFields.Get<GrabPoint>(e, "grabPoint", null) != null) yield return e;
        }

        /// <summary>a selector with Safe and one firing position, the safety by FirearmTemplates.Role's rule</summary>
        static bool IsSafety(object selector)
        {
            int fire = 0;
            bool safe = false;
            if (TemplateFields.Get<object>(selector, "selectorPositions", null) is IList ps)
                foreach (var p in ps)
                {
                    var ty = TemplateFields.Get<object>(p, "type", null)?.ToString();
                    if (ty == "Safe") safe = true; else if (ty != null) fire++;
                }
            return safe && fire == 1;
        }

        static Player.Handedness Get(Slot s) => TemplateFields.Get(s.Owner, s.Field) is Player.Handedness h ? h : Player.Handedness.None;

        /// <summary>the hands a control's parts allow together</summary>
        static Player.Handedness Together(List<Slot> slots)
        {
            var h = Player.Handedness.None;
            foreach (var s in slots) h |= Get(s);
            return h;
        }

        /// <summary>the template's hands of each control it has, as the package's words, for its sheet</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static Dictionary<string, string> Read(GameObject root)
        {
            var d = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var kv in Slots(root)) d[kv.Key] = Word(Together(kv.Value));
            return d;
        }

        /// <summary>firearm.hands on the inactive copy. A control the template does not have is a warning</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Edit(TemplateCopy.Copy c)
        {
            var hands = c.Item.Data.Firearm.Hands;
            if (hands == null || hands.Count == 0) return;
            var slots = Slots(c.Root);
            foreach (var control in PackageReader.HandControls)
            {
                if (!hands.TryGetValue(control, out var word)) continue;
                if (!slots.TryGetValue(control, out var list))
                {
                    c.Warn("hands:" + control, "the template has no " + Words(control) + ", so firearm.hands." + control + " is not used");
                    continue;
                }
                var want = Of(word);
                var was = Together(list);
                bool keepOwn = (want & ~was) == 0;
                foreach (var s in list)
                    TemplateFields.Set(s.Owner, s.Field, keepOwn ? Get(s) & want : want);
                KitLog.Detail($"items: {c.Item.What}: the {Words(control)} ({list.Count} part{(list.Count == 1 ? "" : "s")}) works with {word}, the template's {Word(was)}");
            }
        }
    }
}
