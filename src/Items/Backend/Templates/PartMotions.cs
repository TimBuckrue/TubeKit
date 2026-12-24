// How the game moves a gun's controls, and a bound node's own motion in place of the template part's (format 8,
// firearm.parts[].motion, docs\ITEM_PACKAGE.md "A part's own motion"). The template sheets read the same entries
// (TemplateSheetMotions.cs).
//
// The game draws each control by animation entries on the gun's modules. Each entry names one object, takes its pose when
// the gun wakes as its start, and from then on sets the object's local pose from that start by a value of the control:
//   travel    FireControlGroup.AnimationTransform: start, then a turn (Euler degrees in the object's own frame) or a move
//             (meters along its parent's axes) from 0 to motionEnd, through keys, over the control's travel from 0 to 1.
//             Used by the fire control group's trigger, hammer, and trigger safety, by the Trigger and Hammer modules
//             of the other kinds, by a revolver's trigger and hammer, and by the Safety module (0 safe, 1 fire)
//   catch     BoltCatch.AnimationTransform: start, then movement times the catch's travel (0 down, 1 up, holding the
//             slide)
//   magCatch  MagazineCatch.AnimationTransform: start, then vector times the catch's travel (0 at rest, 1 pressed), times
//             the value of the animation's key for the entry
//   selector  FireControlGroup.FCGSelector.SelectorTransform: start, then one turn or move for each selector position,
//             in the order of the selector's positions, each with its type (Safe, Fire, SemiAuto, FullAuto, Burst)
// So a node takes a motion of its own when its part's entries name the node in place of the part: the node's pose
// on the inactive copy becomes the start (the pose at the travel's 0, or at the selector's first position), and the
// entry's amounts become the package's. The game's own code then moves the node, and nothing runs each frame.
//
// Game side (v200599): FireControlGroup (trigger, hammer, selectors), FCGTrigger (transforms, triggerSafetyTransforms),
// FCGHammer (transforms), FCGSelectorSet (selectors), FCGSelector (selectorTransforms, selectorPositions),
// SelectorPosition (type), SelectorTransform (transform, motionType, selectorPositions), AnimationTransform (transform,
// motionType, isAdditive, motionEnd, intermediatePositions), BoltCatch (animationTransforms), BoltCatch.AnimationTransform
// (transform, movementType, movement), MagazineCatch (animationTransforms, mechanicalAnimation),
// MagazineCatch.AnimationTransform (transform, motion, vector), MagazineCatch.Animation (keys: transformIndex, value),
// Trigger._transforms, Hammer._transforms, Safety._safetyDisabledAnimation, Revolver (triggerAnimation,
// hammerAnimation).
using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Footlong;
using Footlong.FirearmModules;
using UnityEngine;

namespace TubeKit.Backend
{
    internal static class PartMotions
    {
        internal const string Travel = "travel", Catch = "catch", MagCatch = "magCatch", Selector = "selector";

        /// <summary>one animation entry of a control: the game's object, its kind, the object it moves, and the names of its positions</summary>
        internal sealed class Entry
        {
            internal object Raw;
            internal string Kind;
            internal Transform Transform;
            /// <summary>travel, catch, magCatch: the names at 0 and 1. selector: one name for each of the selector's positions</summary>
            internal string[] Positions;
            /// <summary>magCatch: the catch. selector: the selector</summary>
            internal object Owner;
            /// <summary>magCatch: the entry's index in the catch's list</summary>
            internal int Index;
        }

        static object F(object o, string name) => o == null ? null : TemplateFields.Get<object>(o, name, null);

        static Transform TransformOf(object x) => F(x, "transform") as Transform;

        static void Add(List<Entry> list, object array, string kind, string[] positions, object owner = null)
        {
            if (!(array is IList items)) return;
            for (int i = 0; i < items.Count; i++)
                if (items[i] != null)
                    list.Add(new Entry { Raw = items[i], Kind = kind, Transform = TransformOf(items[i]), Positions = positions, Owner = owner, Index = i });
        }

        /// <summary>a selector position's name for a role: safety names Safe safe and every other fire, selector names each</summary>
        static string PositionName(object position, string role)
        {
            string ty = F(position, "type")?.ToString();
            if (ty == "Safe") return "safe";
            if (role == "safety") return "fire";
            switch (ty)
            {
                case "FullAuto": return "auto";
                case "Burst": return "burst";
                default: return "semi";
            }
        }

        static void AddSelector(List<Entry> list, object sel, string role)
        {
            var names = new List<string>();
            if (F(sel, "selectorPositions") is IList ps) foreach (var p in ps) names.Add(PositionName(p, role));
            if (names.Count == 0) return;
            Add(list, F(sel, "selectorTransforms"), Selector, names.ToArray(), sel);
        }

        /// <summary>
        /// the selector of a self-loading gun a role takes, as FirearmTemplates.Role finds it: selector, the one with two or
        /// more firing positions, else the first. safety, the one whose positions are Safe and one firing position
        /// </summary>
        static object SelectorFor(object fcg, string role)
        {
            object any = null, two = null, safety = null;
            if (F(F(fcg, "selectors"), "selectors") is IList sels)
                foreach (var s in sels)
                {
                    if (!(F(s, "selectorTransforms") is IList trs) || trs.Count == 0 || TransformOf(trs[0]) == null) continue;
                    if (any == null) any = s;
                    int fire = 0;
                    bool safe = false;
                    if (F(s, "selectorPositions") is IList ps)
                        foreach (var p in ps)
                        {
                            var ty = F(p, "type")?.ToString();
                            if (ty == "Safe") safe = true; else if (ty != null) fire++;
                        }
                    if (fire >= 2 && two == null) two = s;
                    if (safe && fire == 1 && safety == null) safety = s;
                }
            return role == "selector" ? two ?? any : safety;
        }

        static readonly string[] TriggerEnds = { "rest", "pulled" }, HammerEnds = { "down", "back" }, SafetyEnds = { "safe", "fire" },
                                 CatchEnds = { "down", "up" }, MagCatchEnds = { "rest", "pressed" };

        /// <summary>
        /// the animation entries that draw a role's control on a gun, in the game's order: trigger, hammer, safety,
        /// selector, slideStop, and magazineCatch. Empty for another role or a gun without the control
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static List<Entry> Entries(GameObject root, string role)
        {
            var list = new List<Entry>();
            var fb = root.GetComponent<FirearmBase>();
            if (fb == null) return list;
            if (fb is SelfLoadingFirearm slf)
            {
                var fcg = slf.FireControlGroup;
                switch (role)
                {
                    case "trigger": Add(list, F(F(fcg, "trigger"), "transforms"), Travel, TriggerEnds); break;
                    case "hammer": Add(list, F(F(fcg, "hammer"), "transforms"), Travel, HammerEnds); break;
                    case "selector": { var s = SelectorFor(fcg, role); if (s != null) AddSelector(list, s, role); break; }
                    case "safety":
                    {
                        var s = SelectorFor(fcg, role);
                        if (s != null) AddSelector(list, s, role);
                        else Add(list, F(F(fcg, "trigger"), "triggerSafetyTransforms"), Travel, SafetyEnds);
                        break;
                    }
                    case "slideStop":
                        foreach (var bc in slf.BoltCatches ?? new BoltCatch[0])
                        {
                            Add(list, F(bc, "animationTransforms"), Catch, CatchEnds);
                            if (list.Exists(e => e.Transform != null)) break;
                            list.Clear();
                        }
                        break;
                    case "magazineCatch": AddWellCatch(list, fb); break;
                }
                return list;
            }
            bool revolver = ActionTemplates.KindOf(root) == ActionTemplates.Revolver;
            switch (role)
            {
                case "trigger": Add(list, revolver ? F(fb, "triggerAnimation") : F(F(fb, "trigger"), "_transforms"), Travel, TriggerEnds); break;
                case "hammer": Add(list, revolver ? F(fb, "hammerAnimation") : F(ActionTemplates.FirstHammer(F(fb, "hammers")), "_transforms"), Travel, HammerEnds); break;
                case "safety": Add(list, F(F(fb, "safety"), "_safetyDisabledAnimation"), Travel, SafetyEnds); break;
                case "magazineCatch": AddWellCatch(list, fb); break;
            }
            return list;
        }

        static void AddWellCatch(List<Entry> list, FirearmBase fb)
        {
            foreach (var w in fb.GetMagazineWells() ?? new MagazineWell[0])
            {
                var mc = F(w, "_magCatch");
                Add(list, F(mc, "animationTransforms"), MagCatch, MagCatchEnds, mc);
                if (list.Exists(e => e.Transform != null)) return;
                list.Clear();
            }
        }

        // ------------------------------------------------------------------------------------------------ reading
        /// <summary>an entry's type as the sheets name it: rotation, linear, or scale</summary>
        internal static string TypeOf(Entry e)
        {
            string name = e.Kind == Catch ? "movementType" : e.Kind == MagCatch ? "motion" : "motionType";
            string t = F(e.Raw, name)?.ToString();
            return t == "Rotation" ? "rotation" : t == "Scale" ? "scale" : "linear";
        }

        /// <summary>a magazine catch entry's largest key value in the catch's own animation: its travel's scale, 1 when it has none</summary>
        static float KeyScale(Entry e)
        {
            float k = 0f;
            if (F(F(e.Owner, "mechanicalAnimation"), "keys") is IList keys)
                foreach (var x in keys)
                    if (TemplateFields.Get(x, "transformIndex", -1) == e.Index) k = Mathf.Max(k, TemplateFields.Get(x, "value", 0f));
            return k > 0f ? k : 1f;
        }

        /// <summary>
        /// an entry's motion as points over 0 to 1: (at, move) pairs, the last at 1. travel: its keys and motionEnd. catch:
        /// movement at 1. magCatch: vector times its key scale at 1. selector: each position's move, evenly spaced
        /// </summary>
        internal static List<KeyValuePair<float, Vector3>> Points(Entry e)
        {
            var pts = new List<KeyValuePair<float, Vector3>>();
            switch (e.Kind)
            {
                case Travel:
                    if (F(e.Raw, "intermediatePositions") is IList keys)
                        foreach (var k in keys)
                            pts.Add(new KeyValuePair<float, Vector3>(TemplateFields.Get(k, "normalizedPosition", 0f), TemplateFields.Get(k, "motion", Vector3.zero)));
                    pts.Add(new KeyValuePair<float, Vector3>(1f, TemplateFields.Get(e.Raw, "motionEnd", Vector3.zero)));
                    break;
                case Catch: pts.Add(new KeyValuePair<float, Vector3>(1f, TemplateFields.Get(e.Raw, "movement", Vector3.zero))); break;
                case MagCatch: pts.Add(new KeyValuePair<float, Vector3>(1f, TemplateFields.Get(e.Raw, "vector", Vector3.zero) * KeyScale(e))); break;
                case Selector:
                {
                    var v = F(e.Raw, "selectorPositions") as Vector3[] ?? new Vector3[0];
                    int n = e.Positions.Length;
                    for (int i = 0; i < n; i++)
                        pts.Add(new KeyValuePair<float, Vector3>(n > 1 ? (float)i / (n - 1) : 1f, i < v.Length ? v[i] : (v.Length > 0 ? v[v.Length - 1] : Vector3.zero)));
                    break;
                }
            }
            return pts;
        }

        internal static bool Additive(Entry e) => e.Kind == Travel && TemplateFields.Get(e.Raw, "isAdditive", false);

        // ------------------------------------------------------------------------------------------------ the copy
        static Vector3 AxisOf(string axis) => axis == "y" ? Vector3.up : axis == "z" ? Vector3.forward : Vector3.right;

        static void SetMotion(object raw, string field, bool rotation)
        {
            var fi = TemplateFields.Field(raw.GetType(), field);
            if (fi == null) throw new MissingFieldException(raw.GetType().Name, field);
            fi.SetValue(raw, Enum.Parse(fi.FieldType, rotation ? "Rotation" : "Linear"));
        }

        /// <summary>
        /// on the inactive copy, after the nodes are bound: each node with a motion of its own takes its part's place in the
        /// part's animation entries, its pose set to the start, the entries' amounts the package's. A part the game does
        /// not move keeps the node still, with a warning
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Edit(TemplateCopy.Copy c, List<(PkgPart b, Transform node, Transform part)> pairs)
        {
            foreach (var (b, node, part) in pairs)
            {
                if (b.Motion == null || b.Role == null) continue;
                var names = PackageReader.PositionsOf(b.Role);
                if (names == null) continue;
                var entries = Entries(c.Root, b.Role).FindAll(e => e.Transform == part);
                if (entries.Count == 0)
                {
                    c.Warn("motion:" + b.Node, "the template does not move its " + b.Role + ", so the node " + b.Node + " keeps still and its own motion is not used");
                    continue;
                }
                try { Apply(c, b, node, names, entries); }
                catch (Exception e)
                {
                    c.Warn("motion:" + b.Node, "the node " + b.Node + " moves as the template's " + b.Role + ", since its own motion could not be set: " + e.GetType().Name);
                    KitLog.Debug($"items: {c.Item.What}: the motion of {b.Node}: {e}");
                }
            }
        }

        static void Apply(TemplateCopy.Copy c, PkgPart b, Transform node, string[] names, List<Entry> entries)
        {
            var m = b.Motion;
            bool rotation = m.Type == "rotation";
            var axis = AxisOf(m.Axis);
            var q0 = node.localRotation;
            var p0 = node.localPosition;
            var dir = q0 * axis;  // the node's own axis in its parent's frame, for a move
            float Val(string name) { int i = Array.IndexOf(names, name); return i >= 0 && i < m.At.Length ? m.At[i] : 0f; }
            // the amount from the start to a value, as the entry draws it: a turn about the node's own axis is the Euler
            // turn of that axis alone, a move is along the node's own axis in its parent's frame
            Vector3 Amount(float delta) => rotation ? axis * delta : dir * delta;
            void Start(float v)
            {
                if (rotation) node.localRotation = q0 * Quaternion.AngleAxis(v, axis);
                else node.localPosition = p0 + dir * v;
            }

            var e = entries[0];
            switch (e.Kind)
            {
                case Travel:
                {
                    float v0 = Val(e.Positions[0]), v1 = Val(e.Positions[1]);
                    Start(v0);
                    TemplateFields.Set(e.Raw, "transform", node);
                    SetMotion(e.Raw, "motionType", rotation);
                    TemplateFields.Set(e.Raw, "isAdditive", false);
                    TemplateFields.Set(e.Raw, "motionEnd", Amount(v1 - v0));
                    var keys = TemplateFields.Field(e.Raw.GetType(), "intermediatePositions");
                    keys.SetValue(e.Raw, Array.CreateInstance(keys.FieldType.GetElementType(), 0));
                    break;
                }
                case Catch:
                {
                    float v0 = Val(e.Positions[0]), v1 = Val(e.Positions[1]);
                    Start(v0);
                    TemplateFields.Set(e.Raw, "transform", node);
                    SetMotion(e.Raw, "movementType", rotation);
                    TemplateFields.Set(e.Raw, "movement", Amount(v1 - v0));
                    break;
                }
                case MagCatch:
                {
                    float v0 = Val(e.Positions[0]), v1 = Val(e.Positions[1]);
                    Start(v0);
                    TemplateFields.Set(e.Raw, "transform", node);
                    SetMotion(e.Raw, "motion", rotation);
                    TemplateFields.Set(e.Raw, "vector", Amount(v1 - v0) / KeyScale(e));
                    break;
                }
                case Selector:
                {
                    float v0 = Val(e.Positions[0]);
                    Start(v0);
                    var moves = new Vector3[e.Positions.Length];
                    for (int i = 0; i < moves.Length; i++) moves[i] = Amount(Val(e.Positions[i]) - v0);
                    TemplateFields.Set(e.Raw, "transform", node);
                    SetMotion(e.Raw, "motionType", rotation);
                    TemplateFields.Set(e.Raw, "selectorPositions", moves);
                    break;
                }
            }
            // another entry that moves the same part would carry the node with it: it moves nothing now
            for (int i = 1; i < entries.Count; i++) Still(entries[i]);
            var parts = new List<string>();
            for (int i = 0; i < names.Length; i++) parts.Add(names[i] + " " + (m.At.Length > i ? m.At[i] : 0f).ToString("0.####", System.Globalization.CultureInfo.InvariantCulture));
            KitLog.Detail($"items: {c.Item.What}: the node {b.Node} moves as the {b.Role} by its own motion, {(rotation ? "turning about" : "moving along")} its {m.Axis.ToUpperInvariant()} ({string.Join(", ", parts.ToArray())})");
        }

        static void Still(Entry e)
        {
            switch (e.Kind)
            {
                case Travel:
                    TemplateFields.Set(e.Raw, "motionEnd", Vector3.zero);
                    var keys = TemplateFields.Field(e.Raw.GetType(), "intermediatePositions");
                    keys.SetValue(e.Raw, Array.CreateInstance(keys.FieldType.GetElementType(), 0));
                    break;
                case Catch: TemplateFields.Set(e.Raw, "movement", Vector3.zero); break;
                case MagCatch: TemplateFields.Set(e.Raw, "vector", Vector3.zero); break;
                case Selector:
                    var v = F(e.Raw, "selectorPositions") as Vector3[];
                    TemplateFields.Set(e.Raw, "selectorPositions", new Vector3[v != null ? v.Length : 0]);
                    break;
            }
        }
    }
}
