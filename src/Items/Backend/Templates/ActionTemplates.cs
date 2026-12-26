// Kind firearm_from_template on a gun that does not load itself: the game's
// BoltActionFirearm, BreachLoadingFirearm (break actions and rolling blocks), and Revolver. FirearmTemplates hands a
// template of these classes here; a SelfLoadingFirearm (pump guns included) never comes here and keeps its own code.
// One design for every kind: the same roles, points, bindings, hiding, rails, and values, each found in the kind's own
// data.
//
// The kinds, by class and, for a BreachLoadingFirearm, by its breachLoadingType:
//   boltAction    BoltActionFirearm                                   (M24A1, M24A2, Mosin9130)
//   breakAction   BreachLoadingFirearm, BreakAction or Derringer      (ThrowbackSingleShotgun_12Gauge, CoachGun12g, the derringers)
//   rollingBlock  BreachLoadingFirearm, RollingBlock                  (RollingBlockRifle8x50, RollingBlock1867Pistol)
//   revolver      Revolver                                            (PythonRevolver, Model442Revolver)
// Refused with a reason: a BreachLoadingFirearm of FallingBlock, TrapdoorRifle, Airgun, or DerringerLinearBarrel.
//
// Role table (the field the template's own data names the part with). Every moving part named here is drawn as an
// offset from the pose it has when it wakes, or by an angle about its own axis, so a node bound to it moves with it:
//   every kind     frame (the root), trigger (trigger._transforms[0]; a revolver's triggerAnimation[0]), hammer (the
//                  first hammer's _transforms[0]; a revolver's hammerAnimation[0]), safety (safety._safetyDisabledAnimation[0]),
//                  stock (the first FirearmStock)
//   boltAction     bolt (boltAction.boltTransform), boltHandle (boltAction.boltTransformRotating, when the bolt uses one),
//                  magazineCatch (the first well's _magCatch)
//   breakAction    barrel (the hinge's barrel body), latch (the hinge's _releaseLeverAnimationR[0], else L[0]),
//                  ejector (the hinge's _ejectorAnimation[0])
//   rollingBlock   breechBlock (rollingBlock.transform), ejector (rollingBlock.ejectorTransform)
//   revolver       cylinder (cylinder.transform), crane (cylinder.craneTransform), latch (cylinder.releaseLatchTransforms[0]),
//                  ejector (cylinder.ejectorTransforms[0])
//
// The action point is the chamber: barrel 0's chamber, and a revolver's first cylinder chamber (the one in line with the
// barrel at rest). What it moves by its offset keeps the action's parts where the game measures them against each other
// when the gun wakes:
//   boltAction     every chamber, the bolt and its handle, the bolt's own frame, the internal magazines, the stripper
//                  clip sockets with their triggers, the wells with their triggers and releases (without a well point)
//   breakAction    every chamber (they ride on the barrel body, whose hinge stays where the template has it)
//   rollingBlock   every chamber, the block, its ejector, and its handle
//   revolver       the crane (or the cylinder when there is no crane), the speedloader sockets, the ejector triggers
//   and for each   the round load triggers a loose round is put in through, and the muzzle without a muzzle point
//
// Game side (v200599): FirearmBase (mainGrip, audio_shot, GetBarrel, GetBarrels, GetInternalMagazines, GetMagazineWell,
// GetMagazineWells), BoltActionFirearm (boltAction, trigger, hammers, safety), BoltAction (boltTransform,
// boltTransformRotating, useRotatingTransform, BoltLocalTransform), BreachLoadingFirearm (breachLoadingType,
// breakActionHinge, rollingBlock, trigger, hammers, safety), BreakActionHingePhysical (BarrelGameObject,
// _releaseLeverAnimationR, _releaseLeverAnimationL, _ejectorAnimation), RollingBlock (transform, ejectorTransform,
// handleTransform), Revolver (Cylinder, triggerAnimation, hammerAnimation), Revolver.RevolverCylinder (transform,
// craneTransform, chambers, releaseLatchTransforms, ejectorTransforms, _compatibleTypes), HammerCollection
// (_hasMultipleHammers, _singleHammer, _multiHammers), Hammer._transforms, Trigger._transforms,
// Safety._safetyDisabledAnimation, InternalMagazine.Magazine, StripperClipSocket (_compatibleClipTypes),
// StripperClipSocketTrigger, RoundLoadTrigger, RevolverSpeedloaderSocket, RevolverEjectorTrigger, Barrel (muzzle,
// muzzleAttachmentMount, chamber, inaccuracyMOA), Chamber (transform, compatibleRoundTypes).
using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Footlong;
using Footlong.Content;
using Footlong.FirearmModules;
using UnityEngine;

namespace TubeKit.Backend
{
    internal static class ActionTemplates
    {
        /// <summary>TubeKit's names of the kinds of action</summary>
        internal const string SelfLoading = "selfLoading", Pump = "pump", BoltAction = "boltAction", BreakAction = "breakAction",
                              RollingBlock = "rollingBlock", Revolver = "revolver";

        /// <summary>the roles each kind of this file has, the frame first</summary>
        internal static readonly Dictionary<string, string[]> KindRoles = new Dictionary<string, string[]>(StringComparer.Ordinal)
        {
            { BoltAction, new[] { "frame", "bolt", "boltHandle", "trigger", "hammer", "safety", "magazineCatch", "stock" } },
            { BreakAction, new[] { "frame", "barrel", "latch", "ejector", "trigger", "hammer", "safety", "stock" } },
            { RollingBlock, new[] { "frame", "breechBlock", "ejector", "trigger", "hammer", "safety", "stock" } },
            { Revolver, new[] { "frame", "cylinder", "crane", "latch", "ejector", "trigger", "hammer", "stock" } },
        };

        // ------------------------------------------------------------------------------------------------ the kind
        /// <summary>
        /// the kind of the gun's action: selfLoading (pump for a self-loading gun whose definition says PumpAction),
        /// boltAction, breakAction, rollingBlock, revolver, or for a kind TubeKit does not build on, the game's own word
        /// for it (fallingBlock, trapdoor, airgun, slidingBarrel). Null when the object is not a gun
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static string KindOf(GameObject root, ItemDef def = null)
        {
            var fb = root != null ? root.GetComponent<FirearmBase>() : null;
            if (fb == null) return null;
            if (fb is SelfLoadingFirearm)
            {
                string action = null;
                try { if (def != null && def.TryGetProperty<ItemFirearmDef>(out var fd)) action = fd.Action.ToString(); } catch (Exception) { }
                return action == "PumpAction" ? Pump : SelfLoading;
            }
            if (fb is BoltActionFirearm) return BoltAction;
            if (fb is Footlong.Revolver) return Revolver;
            if (fb is BreachLoadingFirearm b)
                switch (b.breachLoadingType)
                {
                    case BreachLoadingFirearm.BreachLoadingTypes.BreakAction:
                    case BreachLoadingFirearm.BreachLoadingTypes.Derringer: return BreakAction;
                    case BreachLoadingFirearm.BreachLoadingTypes.RollingBlock: return RollingBlock;
                    case BreachLoadingFirearm.BreachLoadingTypes.FallingBlock: return "fallingBlock";
                    case BreachLoadingFirearm.BreachLoadingTypes.TrapdoorRifle: return "trapdoor";
                    case BreachLoadingFirearm.BreachLoadingTypes.Airgun: return "airgun";
                    default: return "slidingBarrel";
                }
            return fb.GetType().Name;
        }

        /// <summary>whether TubeKit builds on the kind</summary>
        internal static bool Supported(string kind) => kind == SelfLoading || kind == Pump || KindRoles.ContainsKey(kind ?? "");

        /// <summary>the kind's words in a sentence, such as "a falling block"</summary>
        internal static string Words(string kind)
        {
            switch (kind)
            {
                case "fallingBlock": return "a falling block";
                case "trapdoor": return "a trapdoor rifle";
                case "airgun": return "an air gun";
                case "slidingBarrel": return "a derringer with a sliding barrel";
                default: return "a " + kind;
            }
        }

        // ------------------------------------------------------------------------------------------------ the check
        /// <summary>null when the gun of a class other than SelfLoadingFirearm can be a template, else why not</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static string Check(TemplateItem t, GameObject go, FirearmBase fb)
        {
            string kind = KindOf(go);
            if (!KindRoles.ContainsKey(kind ?? ""))
                return $"the template {t.Asked} is {Words(kind)}" + (kind == fb.GetType().Name ? "" : $" ({fb.GetType().Name})")
                       + ", and this TubeKit version builds guns on self-loading guns, pump guns, bolt actions, break actions, rolling blocks, and revolvers. Choose another template";
            var barrels = fb.GetBarrels();
            if (barrels == null || barrels.Length == 0 || barrels[0] == null) return "the template " + t.Asked + " has no barrel";
            if (Chamber0(go) == null) return "the template " + t.Asked + " has no chamber";
            if (kind == BoltAction && TransformOf(F(F(fb, "boltAction"), "boltTransform")) == null) return "the template " + t.Asked + " has no bolt";
            if (kind == BreakAction && (fb as BreachLoadingFirearm)?.breakActionHinge?.BarrelGameObject == null) return "the template " + t.Asked + " has no hinged barrel";
            if (kind == RollingBlock && TransformOf(F((fb as BreachLoadingFirearm)?.rollingBlock, "transform")) == null) return "the template " + t.Asked + " has no breech block";
            if (kind == Revolver && TransformOf(F(Cylinder(fb), "transform")) == null) return "the template " + t.Asked + " has no cylinder";
            if (go.GetComponent<VirtualRigidbody>() == null) return "the template " + t.Asked + " has no body";
            return null;
        }

        // ------------------------------------------------------------------------------------------------ reading
        static object F(object o, string name) => o == null ? null : TemplateFields.Get<object>(o, name, null);

        static Transform TransformOf(object x)
        {
            if (x is Transform t) return t;
            if (x is Component c) return c.transform;
            if (x is GameObject g) return g.transform;
            return F(x, "transform") as Transform;
        }

        static Transform First(object array)
        {
            if (array is IList list)
                foreach (var x in list) { var tr = TransformOf(x); if (tr != null) return tr; }
            return null;
        }

        static object Cylinder(FirearmBase fb) => fb is Footlong.Revolver r ? r.Cylinder : null;

        internal static object FirstHammer(object collection)
        {
            if (collection == null) return null;
            if (TemplateFields.Get(collection, "_hasMultipleHammers", false))
                return F(collection, "_multiHammers") is IList many && many.Count > 0 ? many[0] : null;
            return F(collection, "_singleHammer");
        }

        /// <summary>barrel 0's chamber, or a revolver's first cylinder chamber</summary>
        internal static Transform Chamber0(GameObject root)
        {
            var fb = root.GetComponent<FirearmBase>();
            if (fb is Footlong.Revolver)
                return F(Cylinder(fb), "chambers") is IList cs && cs.Count > 0 ? TransformOf(cs[0]) : null;
            var b = fb.GetBarrel(0);
            return b?.chamber?.transform;
        }

        /// <summary>every chamber: of every barrel, and a revolver's cylinder</summary>
        static List<Transform> Chambers(FirearmBase fb)
        {
            var list = new List<Transform>();
            foreach (var b in fb.GetBarrels() ?? new Barrel[0]) if (b?.chamber?.transform != null) list.Add(b.chamber.transform);
            if (F(Cylinder(fb), "chambers") is IList cs) foreach (var c in cs) { var tr = TransformOf(c); if (tr != null) list.Add(tr); }
            return list;
        }

        /// <summary>every chamber object of the gun, as the game holds them (each barrel's, and a revolver's cylinder)</summary>
        static List<Chamber> ChamberObjects(FirearmBase fb)
        {
            var list = new List<Chamber>();
            foreach (var b in fb.GetBarrels() ?? new Barrel[0]) if (b?.chamber != null && !list.Contains(b.chamber)) list.Add(b.chamber);
            if (F(Cylinder(fb), "chambers") is IList cs) foreach (var c in cs) if (c is Chamber ch && !list.Contains(ch)) list.Add(ch);
            return list;
        }

        /// <summary>the template's object for a role, from the template's own data, or null</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static Transform Role(GameObject root, string role)
        {
            var fb = root.GetComponent<FirearmBase>();
            string kind = KindOf(root);
            if (fb == null || !KindRoles.TryGetValue(kind ?? "", out var roles) || Array.IndexOf(roles, role) < 0) return null;
            var cyl = Cylinder(fb);
            var blf = fb as BreachLoadingFirearm;
            switch (role)
            {
                case "frame": return root.transform;
                case "trigger": return kind == Revolver ? First(F(fb, "triggerAnimation")) : First(F(F(fb, "trigger"), "_transforms"));
                case "hammer": return kind == Revolver ? First(F(fb, "hammerAnimation")) : First(F(FirstHammer(F(fb, "hammers")), "_transforms"));
                case "safety": return First(F(F(fb, "safety"), "_safetyDisabledAnimation"));
                case "stock":
                    foreach (var s in root.GetComponentsInChildren<FirearmStock>(true)) return s.transform;
                    return null;
                case "bolt": return TransformOf(F(F(fb, "boltAction"), "boltTransform"));
                case "boltHandle":
                {
                    var ba = F(fb, "boltAction");
                    if (!TemplateFields.Get(ba, "useRotatingTransform", false)) return null;
                    var tr = TransformOf(F(ba, "boltTransformRotating"));
                    return tr != TransformOf(F(ba, "boltTransform")) ? tr : null;
                }
                case "magazineCatch":
                    foreach (var w in fb.GetMagazineWells() ?? new MagazineWell[0]) { var tr = First(F(F(w, "_magCatch"), "animationTransforms")); if (tr != null) return tr; }
                    return null;
                case "barrel": return blf?.breakActionHinge?.BarrelGameObject != null ? blf.breakActionHinge.BarrelGameObject.transform : null;
                case "latch":
                    if (kind == Revolver) return First(F(cyl, "releaseLatchTransforms"));
                    return First(F(blf?.breakActionHinge, "_releaseLeverAnimationR")) ?? First(F(blf?.breakActionHinge, "_releaseLeverAnimationL"));
                case "ejector":
                    if (kind == Revolver) return First(F(cyl, "ejectorTransforms"));
                    if (kind == RollingBlock) return TransformOf(F(blf?.rollingBlock, "ejectorTransform"));
                    return First(F(blf?.breakActionHinge, "_ejectorAnimation"));
                case "breechBlock": return TransformOf(F(blf?.rollingBlock, "transform"));
                case "cylinder": return TransformOf(F(cyl, "transform"));
                case "crane": return TransformOf(F(cyl, "craneTransform"));
            }
            return null;
        }

        /// <summary>the template's object a point of firearm.points moves, or null. As FirearmTemplates.Point</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static Transform Point(GameObject root, string point)
        {
            var fb = root.GetComponent<FirearmBase>();
            if (fb == null || point == null) return null;
            if (point.StartsWith("rail:", StringComparison.Ordinal))
            {
                string name = point.Substring(5);
                foreach (var am in root.GetComponentsInChildren<AttachmentMount>(true)) if (am.name == name) return am.transform;
                return null;
            }
            var barrel = fb.GetBarrel(0);
            switch (point)
            {
                case "muzzle": return barrel != null ? barrel.muzzle : null;
                case "action": return Chamber0(root);
                case "well": { var w = fb.GetMagazineWell(0); return w != null ? w.transform : null; }
                case "mainGrip": return fb.mainGrip != null ? fb.mainGrip.transform : null;
                case "foreGrip":
                    foreach (var g in root.GetComponentsInChildren<Grip>(true))
                        if (g != null && !g.IsMainGrip && (fb.mainGrip == null || g.transform != fb.mainGrip.transform)) return g.grabPoint != null ? g.grabPoint.transform : g.transform;
                    return null;
                case "stock": return Role(root, "stock");
            }
            return null;
        }

        /// <summary>what the action point moves by its offset, topmost only and never the root (the file's head says what)</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static List<Transform> ActionMoves(GameObject root, bool withMuzzle, bool withWell = true)
        {
            var fb = root.GetComponent<FirearmBase>();
            if (fb == null) return new List<Transform>();
            var moved = ActionParts(root, false);
            foreach (var t in root.GetComponentsInChildren<RoundLoadTrigger>(true)) moved.Add(t.transform);
            if (withMuzzle) moved.AddRange(MuzzleMoves(root));
            if (withWell && KindOf(root) == BoltAction)
            {
                foreach (var w in fb.GetMagazineWells() ?? new MagazineWell[0]) if (w != null) moved.Add(w.transform);
                foreach (var trg in root.GetComponentsInChildren<MagazineWellTrigger>(true)) moved.Add(trg.transform);
                foreach (var rel in root.GetComponentsInChildren<MagazineRelease>(true)) moved.Add(rel.transform);
            }
            var top = TemplateFields.Topmost(moved);
            top.Remove(root.transform);
            return top;
        }

        /// <summary>
        /// the action's own parts, which keep their places against each other: the chambers and the kind's parts (the head
        /// of the file). withBody: a break action's barrel body too, which the action point does not move but nothing may
        /// move to a node's origin either
        /// </summary>
        static List<Transform> ActionParts(GameObject root, bool withBody)
        {
            var fb = root.GetComponent<FirearmBase>();
            var list = new List<Transform>();
            list.AddRange(Chambers(fb));
            switch (KindOf(root))
            {
                case BoltAction:
                {
                    var ba = F(fb, "boltAction");
                    list.Add(TransformOf(F(ba, "boltTransform")));
                    list.Add(TransformOf(F(ba, "boltTransformRotating")));
                    if (ba is Footlong.FirearmModules.BoltAction b && b.BoltLocalTransform != null && b.BoltLocalTransform != root.transform) list.Add(b.BoltLocalTransform);
                    foreach (var im in fb.GetInternalMagazines() ?? new InternalMagazine[0]) if (im?.Magazine != null) list.Add(im.Magazine.transform);
                    foreach (var s in root.GetComponentsInChildren<StripperClipSocket>(true)) list.Add(s.transform);
                    foreach (var s in root.GetComponentsInChildren<StripperClipSocketTrigger>(true)) list.Add(s.transform);
                    break;
                }
                case BreakAction:
                    if (withBody) list.Add(Role(root, "barrel"));
                    break;
                case RollingBlock:
                {
                    var rb = F(fb, "rollingBlock");
                    list.Add(TransformOf(F(rb, "transform")));
                    list.Add(TransformOf(F(rb, "ejectorTransform")));
                    list.Add(TransformOf(F(rb, "handleTransform")));
                    break;
                }
                case Revolver:
                {
                    var cyl = Cylinder(fb);
                    list.Add(TransformOf(F(cyl, "craneTransform")) ?? TransformOf(F(cyl, "transform")));
                    if (withBody) list.Add(TransformOf(F(cyl, "transform")));
                    foreach (var s in root.GetComponentsInChildren<RevolverSpeedloaderSocket>(true)) list.Add(s.transform);
                    foreach (var s in root.GetComponentsInChildren<RevolverEjectorTrigger>(true)) list.Add(s.transform);
                    break;
                }
            }
            list.RemoveAll(x => x == null || x == root.transform);
            return list;
        }

        /// <summary>what the well point carries with the well: as FirearmTemplates.WellMoves, on any gun's first well</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static List<Transform> WellMoves(GameObject root)
        {
            var fb = root.GetComponent<FirearmBase>();
            var list = new List<Transform>();
            var well = fb?.GetMagazineWell(0);
            if (well == null) return list;
            list.Add(well.transform);
            foreach (var trg in root.GetComponentsInChildren<MagazineWellTrigger>(true)) list.Add(trg.transform);
            var vol = TemplateFields.Get<Component>(well, "_magazineGrabVolume", null);
            if (vol != null) list.Add(vol.transform);
            foreach (var rel in root.GetComponentsInChildren<MagazineRelease>(true))
                if (rel.GetComponent<Grip>() == null && rel.GetComponent<GrabPoint>() == null) list.Add(rel.transform);
            var top = TemplateFields.Topmost(list);
            top.Remove(root.transform);
            return top;
        }

        /// <summary>what the muzzle point moves: barrel 0's muzzle, then its muzzle mount when it has one</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static List<Transform> MuzzleMoves(GameObject root)
        {
            var list = new List<Transform>();
            var barrel = root.GetComponent<FirearmBase>()?.GetBarrel(0);
            if (barrel == null) return list;
            if (barrel.muzzle != null) list.Add(barrel.muzzle);
            if (barrel.muzzleAttachmentMount != null) list.Add(barrel.muzzleAttachmentMount.transform);
            return list;
        }

        // ------------------------------------------------------------------------------------------------ the copy
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Edit(TemplateCopy.Copy c)
        {
            var t = c.Item;
            var f = t.Data.Firearm;
            var root = c.Root.transform;
            var fb = c.Root.GetComponent<FirearmBase>();
            string kind = KindOf(c.Root);
            var barrels = fb.GetBarrels() ?? new Barrel[0];
            var barrel = fb.GetBarrel(0);

            // 1. the points, before the nodes are bound to the parts
            Transform Node(string point)
            {
                if (!f.Points.TryGetValue(point, out var name)) return null;
                if (c.Nodes.TryGetValue(name, out var n)) return n;
                c.Warn("point:" + point, "the point " + point + " names the node " + name + ", which the item does not have");
                return null;
            }
            var action = Node("action");
            var muzzleNode = Node("muzzle");
            var wellNode = Node("well");
            if (wellNode != null && fb.GetMagazineWell(0) == null)
            {
                c.Warn("nowell", "the template has no magazine well, so the well point is not used");
                wellNode = null;
            }
            var muzzleMount = barrel?.muzzle != null && barrel.muzzleAttachmentMount != null ? barrel.muzzleAttachmentMount.transform : null;
            Vector3 mountPos = muzzleMount != null ? barrel.muzzle.InverseTransformPoint(muzzleMount.position) : Vector3.zero;
            Quaternion mountRot = muzzleMount != null ? Quaternion.Inverse(barrel.muzzle.rotation) * muzzleMount.rotation : Quaternion.identity;
            if (action != null)
            {
                var chamber = Chamber0(c.Root);
                if (chamber == null) c.Warn("nochamber", "the template has no chamber, so the action point is not used");
                else
                {
                    var offset = action.position - chamber.position;
                    if (Quaternion.Angle(action.rotation, chamber.rotation) > 1f)
                        c.Warn("actionrot", "the action point is turned against the template's chamber. Only its position is used, so the template's action still lines up");
                    foreach (var tr in ActionMoves(c.Root, muzzleNode == null, wellNode == null)) tr.position += offset;
                }
            }
            if (wellNode != null)
            {
                var well = fb.GetMagazineWell(0).transform;
                if ((fb.GetMagazineWells() ?? new MagazineWell[0]).Length > 1) c.Warn("wells", "the template has more than one magazine well. The well point moves the first");
                var turn = wellNode.rotation * Quaternion.Inverse(well.rotation);
                var from = well.position;
                foreach (var tr in WellMoves(c.Root))
                    tr.SetPositionAndRotation(wellNode.position + turn * (tr.position - from), turn * tr.rotation);
            }
            var entryNode = Node(PackageReader.WellEntryPoint);
            if (entryNode != null) FirearmTemplates.WellPath(c, fb.GetMagazineWell(0), entryNode);
            if (muzzleNode != null)
            {
                var m = barrel?.muzzle;
                if (m == null) c.Warn("nomuzzle", "the template has no muzzle, so the muzzle point is not used");
                else
                {
                    if (barrels.Length > 1) c.Warn("muzzles", "the template has " + barrels.Length + " barrels. The muzzle point moves the first barrel's muzzle");
                    m.SetPositionAndRotation(muzzleNode.position, muzzleNode.rotation);
                    if (muzzleMount != null && !muzzleMount.IsChildOf(m))
                        muzzleMount.SetPositionAndRotation(m.TransformPoint(mountPos), m.rotation * mountRot);
                }
            }
            var grip = Node("mainGrip");
            if (grip != null)
            {
                if (fb.mainGrip == null) c.Warn("nomaingrip", "the template has no main grip, so the mainGrip point is not used");
                else fb.mainGrip.transform.SetPositionAndRotation(grip.position, grip.rotation);
            }
            var fore = Node("foreGrip");
            if (fore != null)
            {
                var target = Point(c.Root, "foreGrip");
                if (target == null) c.Warn("noforegrip", "the template has no fore grip, so the foreGrip point is not used");
                else target.SetPositionAndRotation(fore.position, fore.rotation);
            }
            // foreGrip2 to foreGrip9: extra holds of the template's fore grip (ExtraForeGrips.cs)
            ExtraForeGrips.Add(c, Node, fb.mainGrip != null ? fb.mainGrip.transform : null);
            var stockNode = Node("stock");
            if (stockNode != null)
            {
                var stock = Role(c.Root, "stock");
                if (stock == null) c.Warn("nostock", "the template has no stock, so the stock point is not used");
                else stock.SetPositionAndRotation(stockNode.position, stockNode.rotation);
            }
            foreach (var kv in f.Points)
            {
                if (!kv.Key.StartsWith("rail:", StringComparison.Ordinal)) continue;
                var n = Node(kv.Key);
                if (n == null) continue;
                string name = kv.Key.Substring(5);
                var mount = Point(c.Root, kv.Key);
                if (mount == null) c.Warn("rail:" + name, "the template has no mount " + name + ", so the point " + kv.Key + " is not used");
                else mount.SetPositionAndRotation(n.position, n.rotation);
            }

            // 2. the bindings: pivots first (parents first), then each node under its part
            var bound = new List<Transform>();
            var pairs = new List<(PkgPart b, Transform node, Transform part)>();
            var roles = KindRoles[kind];
            foreach (var b in f.Parts)
            {
                if (!c.Nodes.TryGetValue(b.Node, out var node)) continue;
                var part = b.Part != null ? TemplateFields.FindByName(root, b.Part) : Role(c.Root, b.Role);
                if (part == null)
                {
                    string why = b.Part != null ? "the template has no object " + b.Part
                               : Array.IndexOf(roles, b.Role) < 0 ? "the role " + b.Role + " is not a part of " + Words(kind)
                               : "the template has no " + b.Role;
                    c.Warn("part:" + (b.Part ?? b.Role), why + ", so the node " + b.Node + " is drawn on the frame");
                    continue;
                }
                pairs.Add((b, node, part));
            }
            var fixedParts = ActionParts(c.Root, true);
            var pivots = pairs.FindAll(x => x.b.Pivot);
            pivots.Sort((x, y) => Depth(x.part, root).CompareTo(Depth(y.part, root)));
            foreach (var (b, node, part) in pivots)
            {
                string no = FirearmTemplates.PivotRefusal(c.Root, part, fixedParts);
                if (no != null) { c.Warn("pivot:" + b.Node, "pivot is not used for the node " + b.Node + ": " + no + ", so its part turns about the template's pivot"); continue; }
                part.position = node.position;
            }
            foreach (var (b, node, part) in pairs)
            {
                if (part != root) node.SetParent(part, true);
                if (!bound.Contains(part)) bound.Add(part);
            }

            // 2b. rails of the gun's own, then format 8's muzzle mounts and mount covers
            FirearmTemplates.AddRails(c, bound);
            MuzzleMounts.Edit(c);
            // format 8: which hand may work each control (ControlHands.cs)
            ControlHands.Edit(c);

            // 3. the template's look
            FirearmTemplates.HideTemplate(c, f, bound);
            // format 8: a bound node's own motion in place of its part's (PartMotions.cs), once the parts are found and hidden
            PartMotions.Edit(c, pairs);

            // 4. values: recoil, accuracy, the shot sound. A manual action draws no slide travel
            if (f.SlideTravel.HasValue) c.Warn("travel", "the template is " + Words(kind) + ", which has no slide travel to draw, so slideTravel is not used");
            if (f.RecoilFactor.HasValue)
            {
                var recoil = c.Root.GetComponent<Recoil>();
                if (recoil != null) ContentTables.SetField(recoil, "recoilFactor", f.RecoilFactor.Value);
            }
            if (f.InaccuracyMOA.HasValue) foreach (var b in barrels) if (b != null) b.inaccuracyMOA = f.InaccuracyMOA.Value;
            if (f.ShotSoundFrom != null)
            {
                var shot = FirearmTemplates.ShotSound(c, f.ShotSoundFrom);
                if (shot != null) ContentTables.SetField(fb, "audio_shot", shot);
            }

            // 5. calibers and fits of the package's own: every chamber, and every part that takes a container (the
            // wells, the stripper clip sockets, a revolver's speedloaders)
            if (t.OwnCalibers)
                foreach (var ch in ChamberObjects(fb)) ch.compatibleRoundTypes = TemplateOwn.Refs<RoundTypeDef>(t.Calibers);
            if (t.OwnFits)
            {
                var fits = TemplateOwn.Refs<RoundContainerTypeDef>(t.Fits);
                foreach (var w in fb.GetMagazineWells() ?? new MagazineWell[0])
                    if (w != null) ContentTables.SetField(w, "_compatibleContainerTypes", fits);
                foreach (var s in c.Root.GetComponentsInChildren<StripperClipSocket>(true)) ContentTables.SetField(s, "_compatibleClipTypes", fits);
                var cyl = Cylinder(fb);
                if (cyl != null) ContentTables.SetField(cyl, "_compatibleTypes", fits);
            }
        }

        static int Depth(Transform t, Transform root)
        {
            int d = 0;
            for (var x = t; x != null && x != root; x = x.parent) d++;
            return d;
        }
    }
}
