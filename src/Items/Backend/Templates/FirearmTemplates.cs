// Kind firearm_from_template (the prototype's gun and rifle suites, copies B to
// E; GUNS.md): the definition's firearm property, and on the inactive copy the points moved, the package's nodes bound
// to the template's parts (found by name or by role, from the template's own data), the template's renderers hidden,
// the drawn slide travel, recoil, accuracy, the shot sound, and the calibers and fits of the package's own.
//
// A template of another class (a bolt action, a break action, a rolling block, a revolver) is handed to ActionTemplates
// at each entry point. Role table for SelfLoadingFirearm (the field the template's own data names the part with):
//   frame          the root
//   slide          GetCyclicBolt(0).animTransform.transform            (G17Gen3_Slide, M4A1Lower_BoltCarrier)
//   bolt           GetCyclicBolt(0).boltAnimTransform.transform        (M4A1Lower_BoltCarrier/M4A1Lower_Bolt)
//   barrel         GetCyclicBolt(0).barrelAnimTransforms[0].transform  (G17Gen3_Barrel)
//   trigger        FireControlGroup.trigger.transforms[0].transform     (G17Gen3_Trigger, M4A1Lower_Trigger)
//   hammer         FireControlGroup.hammer.transforms[0].transform      (G17Gen3_Slide/DemoStriker, _Hammer)
//   selector       FireControlGroup.selectors.selectors[i].selectorTransforms[0].transform, the selector with two or more
//                  firing positions, else the first                     (M4A1Lower_Selector)
//   safety         the selector whose positions are Safe and one firing position, else
//                  FireControlGroup.trigger.triggerSafetyTransforms[0].transform (G17Gen3_Trigger/G17Gen3_TriggerSafety)
//                  Neither takes a selector an action lock owns (SPASActionLock._selectorIndex): it locks the action,
//                  it is not the gun's safety or fire selector
//   actionLock     the action lock's selector's selectorTransforms[0].transform, else an ActionLock's first animation
//                  entry's transform (_animation on v200609, animTransform before it)
//   pump           SPASPumpHandle._pumpHandleTransform: a pump that slides apart from the bolt (the SPAS-12's). A pump
//                  gun's fore-end that carries the bolt is its slide
//   slideStop      BoltCatches[0].animationTransforms[0].transform     (G17Gen3_SlideCatch, M4A1Lower_BoltCatch)
//   magazineCatch  GetMagazineWell(0)._magCatch.animationTransforms[0].transform (G17Gen3_MagazineCatch, M4A1Lower_MagRelease)
//   chargingHandle a CyclicBoltHandle's boltHandleTransform.transform that is not the slide (_ChargingHandle)
//   dustCover      DustCover.transforms[0].transform                    (_DustCover/M4A1Upper_DustCover)
//   stock          the FirearmStock's own transform                    (_Stock), or FoldingStock._stockTransform when the
//                  stock's transform is not under it, so a model bound to the stock folds with it
//   recoilSpring   the SelfLoadingFirearmAnimatedSpring's transform    (G17Gen3_RecoilSpring)
//   extractor      GetCyclicBolt(0).breeches.singleBreech.extractorTransforms[0].transform
//                                                                       (G17Gen3_Slide/.../G17Gen3_Extractor)
//
// Game side (v200596): SelfLoadingFirearm (GetCyclicBolt, GetBarrel, GetBarrels, GetMagazineWells, BoltCatches,
// FireControlGroup), CyclicBolt (AnimTransform, BoltAnimTransform, BarrelAnimTransforms, CycleLengthMeters, breeches),
// CyclicBolt.AnimationTransform (transform, useCustomAnimation, middlePoses, finalPose), Barrel (muzzle,
// muzzleAttachmentMount, chamber, inaccuracyMOA), Chamber (transform, compatibleRoundTypes), MagazineWell
// (_magCatch, _compatibleContainerTypes), MagazineWellTrigger, MagazineRelease, CyclicBoltHandle, DustCover,
// FirearmStock, SelfLoadingFirearmAnimatedSpring, Grip (grabPoint, type), FirearmBase (mainGrip, audio_shot),
// AttachmentMount, Recoil.recoilFactor, ItemFirearmDef (_inaccuracyMOA, _roundTypes, _compatibleContainers).
using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Footlong;
using Footlong.Content;
using Footlong.FirearmModules;
using Footlong.Serialization;
using UnityEngine;

namespace TubeKit.Backend
{
    internal static class FirearmTemplates
    {
        // ------------------------------------------------------------------------------------------------ the definition
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Define(TemplateItem t, ItemDef def)
        {
            var f = t.Data.Firearm;
            var fd = def.GetProperty<ItemFirearmDef>();
            if (f.InaccuracyMOA.HasValue) ContentTables.SetField(fd, "_inaccuracyMOA", f.InaccuracyMOA.Value);
            var tplCal = TemplateOwn.Ids((ExternalReference<RoundTypeDef>[])TemplateFields.Get(fd, "_roundTypes"));
            var tplFit = TemplateOwn.Ids((ExternalReference<RoundContainerTypeDef>[])TemplateFields.Get(fd, "_compatibleContainers"));
            t.Calibers = TemplateOwn.Resolve(t, f.Calibers, tplCal, true);
            t.Fits = TemplateOwn.Resolve(t, f.Fits, tplFit, false);
            t.OwnCalibers = !TemplateOwn.Same(t.Calibers, tplCal);
            t.OwnFits = !TemplateOwn.Same(t.Fits, tplFit);
            if (t.OwnCalibers) ContentTables.SetField(fd, "_roundTypes", TemplateOwn.Refs<RoundTypeDef>(t.Calibers));
            if (t.OwnFits) ContentTables.SetField(fd, "_compatibleContainers", TemplateOwn.Refs<RoundContainerTypeDef>(t.Fits));
            try { MuzzleMounts.Define(t, def); }
            catch (Exception e) { KitLog.Debug($"items: {t.What}: its definition's mount types were not changed: {e.GetType().Name}: {e.Message}"); }
        }

        // ------------------------------------------------------------------------------------------------ the check
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static string Check(TemplateItem t, GameObject go)
        {
            var fb = go.GetComponent<FirearmBase>();
            if (fb == null) return "the template " + t.Asked + " has no gun on its prefab";
            if (!(fb is SelfLoadingFirearm slf)) return ActionTemplates.Check(t, go, fb);
            if (slf.GetCyclicBolt(0) == null) return "the template " + t.Asked + " has no bolt or slide";
            if (slf.GetBarrel(0) == null) return "the template " + t.Asked + " has no barrel";
            if (go.GetComponent<VirtualRigidbody>() == null) return "the template " + t.Asked + " has no body";
            return null;
        }

        // ------------------------------------------------------------------------------------------------ roles
        static object F(object o, string name) => o == null ? null : TemplateFields.Get<object>(o, name, null);

        static Transform TransformOf(object animationTransform) => F(animationTransform, "transform") as Transform;

        static Transform First(object array)
        {
            if (array is IList list)
                foreach (var x in list) { var tr = TransformOf(x); if (tr != null) return tr; }
            return null;
        }

        /// <summary>a game type of a newer build by its name, or null on a build without it</summary>
        static Type GameType(string name)
        {
            try { return typeof(FirearmBase).Assembly.GetType("Footlong." + name, false); }
            catch (Exception) { return null; }
        }

        static readonly Type ActionLockType = GameType("SPASActionLock"), PumpHandleType = GameType("SPASPumpHandle");

        /// <summary>the components of a type under root, none when the build has no such type</summary>
        internal static Component[] Components(GameObject root, Type type) =>
            type == null || root == null ? new Component[0] : root.GetComponentsInChildren(type, true);

        /// <summary>
        /// the selectors an action lock owns (a SPASActionLock's _selectorIndex, into FireControlGroup.selectors.selectors):
        /// the lock's own Safe and Fire, never the gun's safety or fire selector
        /// </summary>
        internal static HashSet<int> LockSelectors(GameObject root)
        {
            var set = new HashSet<int>();
            foreach (var c in Components(root, ActionLockType))
            {
                int i = TemplateFields.Get(c, "_selectorIndex", -1);
                if (i >= 0) set.Add(i);
            }
            return set;
        }

        /// <summary>
        /// the selector a role takes, leaving out an action lock's: selector, the one with two or more firing positions,
        /// else the first. safety, the one whose positions are Safe and one firing position. Only selectors that draw a
        /// part count. Null when there is none
        /// </summary>
        internal static object SelectorFor(GameObject root, object fcg, string role)
        {
            object any = null, two = null, safety = null;
            var locks = LockSelectors(root);
            if (F(F(fcg, "selectors"), "selectors") is IList sels)
                for (int i = 0; i < sels.Count; i++)
                {
                    var s = sels[i];
                    if (s == null || locks.Contains(i) || First(F(s, "selectorTransforms")) == null) continue;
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

        /// <summary>
        /// the stock's object, or the part a FoldingStock folds when the stock's object is not under it, so a model bound
        /// to the stock folds with it
        /// </summary>
        static Transform FoldingPart(GameObject root, Transform stock)
        {
            foreach (var fs in root.GetComponentsInChildren<FoldingStock>(true))
            {
                var moving = F(fs, "_stockTransform") as Transform;
                if (moving != null && !stock.IsChildOf(moving)) return moving;
            }
            return stock;
        }

        /// <summary>the template's object for a role, from the template's own data, or null</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static Transform Role(GameObject root, string role)
        {
            var slf = root.GetComponent<SelfLoadingFirearm>();
            if (slf == null) return ActionTemplates.Role(root, role);
            var bolt = slf.GetCyclicBolt(0);
            var fcg = slf.FireControlGroup;
            switch (role)
            {
                case "frame": return root.transform;
                case "slide": return bolt?.AnimTransform?.Transform;
                case "bolt": return bolt?.BoltAnimTransform?.Transform;
                case "barrel": return First(bolt?.BarrelAnimTransforms);
                case "trigger": return First(F(F(fcg, "trigger"), "transforms"));
                case "hammer": return First(F(F(fcg, "hammer"), "transforms"));
                case "selector":
                case "safety":
                {
                    var s = SelectorFor(root, fcg, role);
                    if (s != null) return First(F(s, "selectorTransforms"));
                    return role == "safety" ? First(F(F(fcg, "trigger"), "triggerSafetyTransforms")) : null;
                }
                case "actionLock":
                {
                    // the selector an action lock owns (the SPAS-12's), else the lever of an ActionLock
                    var sels = F(F(fcg, "selectors"), "selectors") as IList;
                    foreach (int i in LockSelectors(root))
                        if (sels != null && i < sels.Count) { var tr = First(F(sels[i], "selectorTransforms")); if (tr != null) return tr; }
                    foreach (var a in root.GetComponentsInChildren<ActionLock>(true))
                    {
                        // v200609 keeps a list of entries, older builds one
                        var tr = First(F(a, "_animation")) ?? TransformOf(F(a, "animTransform"));
                        if (tr != null) return tr;
                    }
                    return null;
                }
                case "pump":
                    foreach (var p in Components(root, PumpHandleType)) { var tr = F(p, "_pumpHandleTransform") as Transform; if (tr != null) return tr; }
                    return null;
                case "slideStop":
                    foreach (var bc in slf.BoltCatches ?? new BoltCatch[0]) { var tr = First(F(bc, "animationTransforms")); if (tr != null) return tr; }
                    return null;
                case "magazineCatch":
                    foreach (var w in slf.GetMagazineWells() ?? new MagazineWell[0]) { var tr = First(F(F(w, "_magCatch"), "animationTransforms")); if (tr != null) return tr; }
                    return null;
                case "chargingHandle":
                {
                    var slide = bolt?.AnimTransform?.Transform;
                    foreach (var h in root.GetComponentsInChildren<CyclicBoltHandle>(true))
                    {
                        var tr = TransformOf(F(h, "boltHandleTransform"));
                        if (tr != null && tr != slide) return tr;
                        if (tr == null && h.transform != slide) return h.transform;
                    }
                    return null;
                }
                case "dustCover":
                    foreach (var d in root.GetComponentsInChildren<DustCover>(true)) { var tr = First(F(d, "transforms")); if (tr != null) return tr; }
                    return null;
                case "stock":
                    foreach (var s in root.GetComponentsInChildren<FirearmStock>(true)) return FoldingPart(root, s.transform);
                    return null;
                case "recoilSpring":
                    foreach (var s in root.GetComponentsInChildren<SelfLoadingFirearmAnimatedSpring>(true)) return s.transform;
                    return null;
                case "extractor":
                {
                    var breeches = F(bolt, "breeches");
                    var single = F(breeches, "singleBreech");
                    var tr = First(F(single, "extractorTransforms"));
                    if (tr == null && F(breeches, "multiBreeches") is IList many)
                        foreach (var b in many) { tr = First(F(b, "extractorTransforms")); if (tr != null) break; }
                    return tr;
                }
            }
            return null;
        }

        // ------------------------------------------------------------------------------------------------ points
        /// <summary>
        /// the template's object a point of firearm.points moves, or null: muzzle (barrel 0's muzzle), action (its
        /// chamber), mainGrip, foreGrip (the first grip that is not the main one, at its grab point), stock (the stock
        /// role), rail:&lt;name&gt; (the first mount of that object name). Edit and the template sheets use it
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static Transform Point(GameObject root, string point)
        {
            var slf = root.GetComponent<SelfLoadingFirearm>();
            if (slf == null) return ActionTemplates.Point(root, point);
            if (point == null) return null;
            if (point.StartsWith("rail:", StringComparison.Ordinal))
            {
                string name = point.Substring(5);
                foreach (var am in root.GetComponentsInChildren<AttachmentMount>(true)) if (am.name == name) return am.transform;
                return null;
            }
            var barrel = slf.GetBarrel(0);
            switch (point)
            {
                case "muzzle": return barrel != null ? barrel.muzzle : null;
                case "action": return barrel != null && barrel.chamber != null ? barrel.chamber.transform : null;
                case "well": { var w = slf.GetMagazineWell(0); return w != null ? w.transform : null; }
                case "mainGrip": return slf.mainGrip != null ? slf.mainGrip.transform : null;
                case "foreGrip":
                    foreach (var g in root.GetComponentsInChildren<Grip>(true))
                        if (g != null && !g.IsMainGrip && (slf.mainGrip == null || g.transform != slf.mainGrip.transform)) return g.grabPoint != null ? g.grabPoint.transform : g.transform;
                    return null;
                case "stock": return Role(root, "stock");
            }
            return null;
        }

        /// <summary>
        /// what the action point moves by its offset, topmost only and never the root: the chamber, the slide or bolt, the
        /// moving barrels, (withWell: the item has no well point) every magazine well with what WellMoves names, and
        /// (withMuzzle: the item has no muzzle point) what MuzzleMoves names. Edit and the template sheets use it
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static List<Transform> ActionMoves(GameObject root, bool withMuzzle, bool withWell = true)
        {
            var slf = root.GetComponent<SelfLoadingFirearm>();
            if (slf == null) return ActionTemplates.ActionMoves(root, withMuzzle, withWell);
            var bolt = slf.GetCyclicBolt(0);
            var barrel = slf.GetBarrel(0);
            var moved = new List<Transform> { barrel != null && barrel.chamber != null ? barrel.chamber.transform : null,
                                              bolt?.AnimTransform?.Transform, bolt?.BoltAnimTransform?.Transform };
            if (withMuzzle) moved.AddRange(MuzzleMoves(root));
            foreach (var at in bolt?.BarrelAnimTransforms ?? new CyclicBolt.AnimationTransform[0]) moved.Add(at?.Transform);
            if (withWell)
            {
                foreach (var w in slf.GetMagazineWells() ?? new MagazineWell[0]) if (w != null) moved.Add(w.transform);
                foreach (var trg in root.GetComponentsInChildren<MagazineWellTrigger>(true)) moved.Add(trg.transform);
                foreach (var rel in root.GetComponentsInChildren<MagazineRelease>(true)) moved.Add(rel.transform);
            }
            var top = TemplateFields.Topmost(moved);
            top.Remove(root.transform);
            return top;
        }

        /// <summary>
        /// what the well point carries with the well, by the same move (place and turn), topmost only and never the root:
        /// the first well (its insertion path, hinge, rotation limits, and catch values are in its own frame, and a seated
        /// magazine's root sits on it), every magazine well trigger, the well's grab volume, and the magazine releases
        /// that are not also a hand's grip. Edit and the template sheets use it
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static List<Transform> WellMoves(GameObject root)
        {
            var slf = root.GetComponent<SelfLoadingFirearm>();
            if (slf == null) return ActionTemplates.WellMoves(root);
            var list = new List<Transform>();
            var well = slf.GetMagazineWell(0);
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
            var slf = root.GetComponent<SelfLoadingFirearm>();
            if (slf == null) return ActionTemplates.MuzzleMoves(root);
            var barrel = slf.GetBarrel(0);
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
            var slf = c.Root.GetComponent<SelfLoadingFirearm>();
            if (slf == null) { ActionTemplates.Edit(c); return; }
            FeedReach.Ensure();
            var bolt = slf.GetCyclicBolt(0);
            var barrels = slf.GetBarrels();
            var barrel = slf.GetBarrel(0);

            // 1. the points: the template's objects moved to the package's nodes, before the nodes are bound to the parts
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
            // where the muzzle mount sits against the muzzle, as the template has them: taken before the action point
            // moves a mount that is on a moving barrel
            var muzzleMount = barrel.muzzle != null && barrel.muzzleAttachmentMount != null ? barrel.muzzleAttachmentMount.transform : null;
            Vector3 mountPos = muzzleMount != null ? barrel.muzzle.InverseTransformPoint(muzzleMount.position) : Vector3.zero;
            Quaternion mountRot = muzzleMount != null ? Quaternion.Inverse(barrel.muzzle.rotation) * muzzleMount.rotation : Quaternion.identity;
            if (action != null)
            {
                var chamber = barrel.chamber != null ? barrel.chamber.transform : null;
                if (chamber == null) c.Warn("nochamber", "the template has no chamber, so the action point is not used");
                else
                {
                    var offset = action.position - chamber.position;
                    if (Quaternion.Angle(action.rotation, chamber.rotation) > 1f)
                        c.Warn("actionrot", "the action point is turned against the template's chamber. Only its position is used, so the template's magazines still feed");
                    foreach (var tr in ActionMoves(c.Root, muzzleNode == null, wellNode == null)) tr.position += offset;
                }
            }
            if (wellNode != null)
            {
                var well = Point(c.Root, "well");
                if (well == null) c.Warn("nowell", "the template has no magazine well, so the well point is not used");
                else
                {
                    if ((slf.GetMagazineWells() ?? new MagazineWell[0]).Length > 1) c.Warn("wells", "the template has more than one magazine well. The well point moves the first");
                    // one rigid move: the well onto the node, and what belongs to it with the same turn and shift
                    var turn = wellNode.rotation * Quaternion.Inverse(well.rotation);
                    var from = well.position;
                    foreach (var tr in WellMoves(c.Root))
                        tr.SetPositionAndRotation(wellNode.position + turn * (tr.position - from), turn * tr.rotation);
                }
            }
            var entryNode = Node(PackageReader.WellEntryPoint);
            if (entryNode != null) WellPath(c, slf.GetMagazineWell(0), entryNode);
            if (muzzleNode != null)
            {
                var m = barrel.muzzle;
                if (m == null) c.Warn("nomuzzle", "the template has no muzzle, so the muzzle point is not used");
                else
                {
                    m.SetPositionAndRotation(muzzleNode.position, muzzleNode.rotation);
                    if (muzzleMount != null && !muzzleMount.IsChildOf(m))
                    {
                        // a template whose mount is ahead of its muzzle draws a piece of threaded barrel up to it when
                        // a device goes on (the M1911A1 4 mm, the G17Gen3 6 mm). With the template's model hidden that
                        // piece is not drawn, and a device would hang that far off the model's muzzle. The mount then
                        // sits at the muzzle point, so a device ends at the point
                        var at = mountPos;
                        if (HidesAll(f) && at.z > 0f)
                        {
                            KitLog.Detail($"items: {c.Item.What}: the muzzle mount sits at the muzzle point, not {at.z * 1000f:F1} mm ahead of it as on the template, whose model is hidden");
                            at.z = 0f;
                        }
                        muzzleMount.SetPositionAndRotation(m.TransformPoint(at), m.rotation * mountRot);
                    }
                }
            }
            var grip = Node("mainGrip");
            if (grip != null)
            {
                if (slf.mainGrip == null) c.Warn("nomaingrip", "the template has no main grip, so the mainGrip point is not used");
                else slf.mainGrip.transform.SetPositionAndRotation(grip.position, grip.rotation);
            }
            var fore = Node("foreGrip");
            if (fore != null)
            {
                var target = Point(c.Root, "foreGrip");
                if (target == null) c.Warn("noforegrip", "the template has no fore grip, so the foreGrip point is not used");
                else target.SetPositionAndRotation(fore.position, fore.rotation);
            }
            // foreGrip2 to foreGrip9: extra holds of the template's fore grip (ExtraForeGrips.cs)
            ExtraForeGrips.Add(c, Node, slf.mainGrip != null ? slf.mainGrip.transform : null);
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

            // a mount on the template's moving barrel moves back with the slide's first travel. With the template's model
            // hidden and no part of the gun's own bound as the barrel, the drawn barrel stands still, so a device on
            // the mount would slide into it. The mount then stands still with the gun
            if (muzzleMount != null && HidesAll(f) && !f.Parts.Exists(p => p != null && p.Role == "barrel"))
            {
                var mt = muzzleMount.GetComponent<AttachmentMount>();
                bool rides = false;
                foreach (var tr in bolt?.BarrelAnimTransforms ?? new CyclicBolt.AnimationTransform[0])
                    if (tr?.Transform != null && muzzleMount.IsChildOf(tr.Transform)) rides = true;
                if (rides && mt != null)
                {
                    muzzleMount.SetParent(root, true);
                    mt.dynamic = false;
                    KitLog.Detail($"items: {c.Item.What}: the muzzle mount stands still with the gun, since no part of its own moves as the barrel");
                }
            }

            // 2. the bindings. First the parts bound with pivot are moved to their node's origin (position only, parents
            // first, so a part below another lands where its own node says), then each node goes under its part, keeping
            // where it was put in the gun's frame
            var bound = new List<Transform>();
            var pairs = new List<(PkgPart b, Transform node, Transform part)>();
            foreach (var b in f.Parts)
            {
                if (!c.Nodes.TryGetValue(b.Node, out var node)) continue;
                var part = b.Part != null ? TemplateFields.FindByName(root, b.Part) : Role(c.Root, b.Role);
                if (part == null)
                {
                    c.Warn("part:" + (b.Part ?? b.Role), b.Part != null ? "the template has no object " + b.Part + ", so the node " + b.Node + " is drawn on the frame"
                                                                       : "the template has no " + b.Role + ", so the node " + b.Node + " is drawn on the frame");
                    continue;
                }
                pairs.Add((b, node, part));
            }
            var fixedParts = ActionParts(slf, bolt);
            var pivots = pairs.FindAll(x => x.b.Pivot);
            pivots.Sort((x, y) => Depth(x.part, root).CompareTo(Depth(y.part, root)));
            foreach (var (b, node, part) in pivots)
            {
                string no = PivotRefusal(c.Root, part, fixedParts);
                if (no != null) { c.Warn("pivot:" + b.Node, "pivot is not used for the node " + b.Node + ": " + no + ", so its part turns about the template's pivot"); continue; }
                part.position = node.position;
            }
            foreach (var (b, node, part) in pairs)
            {
                if (part != root) node.SetParent(part, true);
                if (!bound.Contains(part)) bound.Add(part);
            }

            // 2b. format 4: rails of the gun's own, on their nodes, where the nodes now are, then format 8's muzzle mounts
            // and mount covers (MuzzleMounts.cs)
            AddRails(c, bound);
            MuzzleMounts.Edit(c);
            // format 8: which hand may work each control (ControlHands.cs)
            ControlHands.Edit(c);

            // 3. the template's look
            HideTemplate(c, f, bound);
            // format 8: a bound node's own motion in place of its part's (PartMotions.cs), once the parts are found and hidden
            PartMotions.Edit(c, pairs);

            // 4. values: the drawn slide travel (never the simulated travel), recoil, accuracy, the shot sound
            if (f.SlideTravel.HasValue && bolt?.AnimTransform != null) DrawnTravel(bolt, f.SlideTravel.Value, c);
            if (f.RecoilFactor.HasValue)
            {
                var recoil = c.Root.GetComponent<Recoil>();
                if (recoil != null) ContentTables.SetField(recoil, "recoilFactor", f.RecoilFactor.Value);
            }
            if (f.InaccuracyMOA.HasValue) foreach (var b in barrels) if (b != null) b.inaccuracyMOA = f.InaccuracyMOA.Value;
            if (f.ShotSoundFrom != null)
            {
                var shot = ShotSound(c, f.ShotSoundFrom);
                if (shot != null) ContentTables.SetField(slf, "audio_shot", shot);
            }

            // 5. calibers and fits of the package's own, on every chamber and well before they wake
            if (t.OwnCalibers)
                foreach (var b in barrels) if (b?.chamber != null) b.chamber.compatibleRoundTypes = TemplateOwn.Refs<RoundTypeDef>(t.Calibers);
            if (t.OwnFits)
                foreach (var w in slf.GetMagazineWells() ?? new MagazineWell[0])
                    if (w != null) ContentTables.SetField(w, "_compatibleContainerTypes", TemplateOwn.Refs<RoundContainerTypeDef>(t.Fits));
        }

        /// <summary>whether the gun hides all of the template's model</summary>
        internal static bool HidesAll(PkgFirearm f) => (f.HideTemplate ?? "all") == "all";

        /// <summary>the template's renderers hidden as firearm.hideTemplate says: all, the bound parts' (bound), or a list</summary>
        internal static void HideTemplate(TemplateCopy.Copy c, PkgFirearm f, List<Transform> bound)
        {
            var root = c.Root.transform;
            switch (f.HideTemplate ?? "all")
            {
                case "all": TemplateCopy.Hide(c, r => true); break;
                case "bound":
                {
                    var parts = TemplateFields.Referenced(c.Root);
                    foreach (var p in bound) if (p != root) parts.Add(p);
                    bool frame = bound.Contains(root);
                    TemplateCopy.Hide(c, r =>
                    {
                        var owner = TemplateFields.Owner(r.transform, root, parts);
                        return owner == null ? frame : bound.Contains(owner);
                    });
                    break;
                }
                case "list":
                    var named = new List<Transform>();
                    foreach (var name in f.HideTemplateNames)
                    {
                        var x = TemplateFields.FindByName(root, name);
                        if (x == null) c.Warn("hide:" + name, "the template has no object " + name + " to hide");
                        else named.Add(x);
                    }
                    TemplateCopy.Hide(c, r => TemplateCopy.Under(r.transform, named));
                    break;
            }
        }

        // ------------------------------------------------------------------------------------------------ the well's path
        /// <summary>
        /// format 4's wellEntry point: the first well's linear insertion runs from the entry node to the well, so a
        /// magazine slides in along the model's own well. The game places an inserting magazine at the seated pose less
        /// the insertion direction times the distance still to go, in the well's frame (MagazineWell._linearInsertionDirection
        /// and _linearInsertionDistance), with the seated rotation all the way. The game starts an insertion when the
        /// trigger at a magazine's top is inside the well's trigger, which on a game gun happens with the magazine at the
        /// path's start. So the well's triggers keep their place against a magazine at the path's start: they move by
        /// the change of that pose, the old direction times the old length less the new, and are not turned, since the
        /// magazine is not. A well that snaps or hinges a magazine in keeps its own way, with a warning
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void WellPath(TemplateCopy.Copy c, MagazineWell well, Transform entry)
        {
            if (well == null) { c.Warn("noentrywell", "the template has no magazine well, so the wellEntry point is not used"); return; }
            if (well.MagazineInsertionType != MagazineWell.InsertionType.Linear)
            {
                c.Warn("entrytype", "the template's well puts a magazine in by " + well.MagazineInsertionType + ", not along a path, so the wellEntry point is not used");
                return;
            }
            var wt = well.transform;
            var run = wt.position - entry.position;
            float length = run.magnitude;
            if (length < 0.005f) { c.Warn("entryshort", "the wellEntry point is " + (length * 1000f).ToString("F1") + " mm from the well, less than 5 mm, so it is not used"); return; }
            var oldDir = wt.rotation * well.LinearInsertionDirection.normalized;
            float oldLength = well.LinearInsertionDistance;
            var newDir = run / length;
            ContentTables.SetField(well, "_linearInsertionDirection", wt.InverseTransformDirection(newDir).normalized);
            ContentTables.SetField(well, "_linearInsertionDistance", length);
            // the triggers: where a magazine at the old path's start met them, a magazine at the new path's start does
            var shift = oldDir * oldLength - newDir * length;
            foreach (var trg in c.Root.GetComponentsInChildren<MagazineWellTrigger>(true))
            {
                if (trg == null || trg.magazineWell != well) continue;
                trg.transform.position += shift;
            }
            KitLog.Detail($"items: {c.Item.What}: the well's path {length * 1000f:F0} mm, {Vector3.Angle(oldDir, newDir):F1} degrees from the template's, {oldLength * 1000f:F0} mm");
        }

        // ------------------------------------------------------------------------------------------------ rails of its own
        /// <summary>
        /// format 4's firearm.rails: each rail an AttachmentMount of one rail-shaped mount, built on the inactive copy as a
        /// game gun's rail is: a child object of its node, so it sits at the node's origin with +z along the rail and +y
        /// out of it, the mount's point at that origin, the rail's length centered on it and stepped every 10 mm (the
        /// game's default), the gun's body as its body, and a box trigger over the rail on the layer of the template's
        /// own mount triggers, which an attachment's trigger finds. A node that rides on a moving part makes the mount
        /// dynamic. A rail whose name is a mount the template has, or whose mount type the game does not have, is left out
        /// with a warning. The mount wakes with the copy (Awake adds it to the body's mounts), so attachments go on, come
        /// off, and count toward the gun's mass as on a game rail
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void AddRails(TemplateCopy.Copy c, List<Transform> bound)
        {
            var f = c.Item.Data.Firearm;
            if (f.Rails.Count == 0) return;
            var root = c.Root.transform;
            var body = c.Root.GetComponent<VirtualRigidbody>();
            var have = new HashSet<string>(StringComparer.Ordinal);
            int layer = -1;
            foreach (var am in c.Root.GetComponentsInChildren<AttachmentMount>(true))
            {
                have.Add(am.name);
                if (layer < 0)
                    foreach (var col in am.triggerColliders ?? new Collider[0])
                        if (col != null && col.isTrigger) { layer = col.gameObject.layer; break; }
            }
            if (layer < 0) layer = ItemsGame.MountTriggerLayer;
            foreach (var r in f.Rails)
            {
                if (!c.Nodes.TryGetValue(r.Node, out var node)) continue;
                if (have.Contains(r.Name))
                {
                    c.Warn("rail:" + r.Name, "the template has a mount " + r.Name + ", so the rail of that name is left out. Move the template's with the point rail:" + r.Name);
                    continue;
                }
                string type = ItemMounts.Resolve(c.Item.Mod, r.Type, out var ownWhy);
                if (type == null)
                {
                    c.Warn("railtype:" + r.Name, "the rail " + r.Name + " is left out: " + ownWhy);
                    continue;
                }
                if (SceneAssets.Lookup<MountTypeDef>(type) == null)
                {
                    c.Warn("railtype:" + r.Name, "the game has no mount type " + type + ", so the rail " + r.Name + " is left out");
                    continue;
                }
                var go = new GameObject(r.Name) { layer = layer };
                go.transform.SetParent(node, false);
                var mount = new AttachmentMount.Mount { Point = new LocalPoint(Vector3.zero, Quaternion.identity) };
                ContentTables.SetField(mount, "_mountType", ExternalReference<MountTypeDef>.Create(type));
                ContentTables.SetField(mount, "_shape", AttachmentShape.Rail);
                ContentTables.SetField(mount, "_railLength", r.Length);
                var box = go.AddComponent<BoxCollider>();
                box.isTrigger = true;
                box.center = new Vector3(0f, RailTriggerUp, 0f);
                box.size = new Vector3(RailTriggerWidth, RailTriggerHeight, r.Length + RailTriggerWidth);
                var mt = go.AddComponent<AttachmentMount>();
                mt.virtualRigidbody = body;
                ContentTables.SetField(mt, "mounts", new[] { mount });
                mt.triggerColliders = new Collider[] { box };
                mt.dynamic = bound.Exists(p => p != null && p != root && node.IsChildOf(p));
                // the mount among the save component's components, as a game gun lists its mounts, so a save of the gun
                // writes what is on the rail and a restore puts it back. Unused while the copy's save component is off
                var sor = c.Root.GetComponent<SerializableObjectRoot>();
                if (sor != null)
                {
                    var list = new List<SerializableObjectRoot.ObjectEntry>(sor.Components ?? new SerializableObjectRoot.ObjectEntry[0]);
                    list.Add(new SerializableObjectRoot.ObjectEntry { Id = RailSaveId + r.Name, Target = mt });
                    sor.Components = list.ToArray();
                }
                have.Add(r.Name);
                KitLog.Detail($"items: {c.Item.What}: rail {r.Name} of {r.Length * 1000f:F0} mm on {r.Node}{(mt.dynamic ? ", moving with its part" : "")}");
            }
        }

        /// <summary>a rail's trigger: 30 mm across, 20 mm high from 5 mm under the rail's line, and 30 mm longer than the rail</summary>
        internal const float RailTriggerWidth = 0.03f, RailTriggerHeight = 0.02f, RailTriggerUp = 0.005f;

        /// <summary>the save component's ID of a rail of the gun's own, before the rail's name</summary>
        internal const string RailSaveId = "TubeKit.Rail.";

        /// <summary>the parts the action point places: the slide or carrier, the bolt head, the moving barrels, the chamber, and the wells</summary>
        static List<Transform> ActionParts(SelfLoadingFirearm slf, CyclicBolt bolt)
        {
            var list = new List<Transform> { bolt?.AnimTransform?.Transform, bolt?.BoltAnimTransform?.Transform };
            foreach (var at in bolt?.BarrelAnimTransforms ?? new CyclicBolt.AnimationTransform[0]) list.Add(at?.Transform);
            foreach (var b in slf.GetBarrels()) if (b?.chamber?.transform != null) list.Add(b.chamber.transform);
            foreach (var w in slf.GetMagazineWells() ?? new MagazineWell[0]) if (w != null) list.Add(w.transform);
            list.RemoveAll(x => x == null);
            return list;
        }

        static int Depth(Transform t, Transform root)
        {
            int d = 0;
            for (var x = t; x != null && x != root; x = x.parent) d++;
            return d;
        }

        /// <summary>
        /// null when the part can be moved to its node's origin, else why not. Every animation of a self-loading gun's
        /// parts (fire control, selectors, bolt catches, magazine catches, dust covers, the charging handle, custom bolt
        /// poses, the recoil spring's scale) is kept as an offset from the rest pose the part has when it wakes, so moving
        /// the part before it wakes moves its whole motion. What is refused: the frame, the parts the action point places
        /// and anything that holds them (the feed is measured between them), and a stock that folds or slides, whose data
        /// names places in another object's space
        /// </summary>
        internal static string PivotRefusal(GameObject root, Transform part, List<Transform> fixedParts)
        {
            if (part == root.transform) return "the frame is the gun's root";
            foreach (var x in fixedParts)
                if (part == x || x.IsChildOf(part)) return part == x ? "the action point places " + part.name : part.name + " holds " + x.name + ", which the action point places";
            foreach (var s in root.GetComponentsInChildren<AdjustableStock>(true))
                if (s.transform == part || s.transform.IsChildOf(part) || part.IsChildOf(s.transform)) return part.name + " is part of a stock that slides";
            foreach (var s in root.GetComponentsInChildren<FoldingStock>(true))
                if (s.transform == part || s.transform.IsChildOf(part) || part.IsChildOf(s.transform)) return part.name + " is part of a stock that folds";
            return null;
        }

        /// <summary>
        /// the slide drawn over another length (the prototype's copy D): a custom animation's poses scaled, or a custom
        /// animation switched on straight back along the parent's minus z. cycleLength, which the physics use, stays
        /// </summary>
        static void DrawnTravel(CyclicBolt bolt, float meters, TemplateCopy.Copy c)
        {
            var at = bolt.AnimTransform;
            float cl = bolt.CycleLengthMeters;
            if (at.UseCustomAnimation)
            {
                var fp = at.FinalPose;
                float now = fp.position.magnitude;
                if (now < 1e-5f) { c.Warn("travel", "the template's slide has no drawn travel to scale, so slideTravel is not used"); return; }
                float k = meters / now;
                ContentTables.SetField(at, "finalPose", new Pose(fp.position * k, fp.rotation));
                var mids = (at.MiddlePoses ?? new CyclicBolt.AnimationTransform.TransformPose[0]).Clone() as CyclicBolt.AnimationTransform.TransformPose[];
                for (int i = 0; i < mids.Length; i++) mids[i].position *= k;
                ContentTables.SetField(at, "middlePoses", mids);
            }
            else
            {
                if (cl <= 0f) { c.Warn("travel", "the template's slide has no travel, so slideTravel is not used"); return; }
                ContentTables.SetField(at, "useCustomAnimation", true);
                ContentTables.SetField(at, "middlePoses", new CyclicBolt.AnimationTransform.TransformPose[0]);
                ContentTables.SetField(at, "finalPose", new Pose(new Vector3(0f, 0f, -meters), Quaternion.identity));
            }
        }

        static readonly Dictionary<string, object> shots = new Dictionary<string, object>(StringComparer.Ordinal);

        /// <summary>another game gun's shot sound reference, read once from its prefab</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static object ShotSound(TemplateCopy.Copy c, string gunId)
        {
            if (shots.TryGetValue(gunId, out var have)) return have;
            object value = null;
            var def = VendoBackend.FindGameItem(gunId);
            if (def == null || !def.HasProperty<ItemFirearmDef>()) c.Warn("shot:" + gunId, "the game has no gun " + gunId + ", so the template's shot sound is kept");
            else
            {
                var h = Safe.Run(c.Item.Mod.Log, "loading " + gunId + " for its shot sound", () => TemplateCopy.LoadNow(def), null);
                var fb = h?.Object != null ? h.Object.GetComponent<FirearmBase>() : null;
                if (fb != null) value = TemplateFields.Get(fb, "audio_shot");
                else c.Warn("shot:" + gunId, "the prefab of " + gunId + " did not load, so the template's shot sound is kept");
                TemplateCopy.Release(h);
            }
            if (value != null) shots[gunId] = value;
            return value;
        }
    }
}
