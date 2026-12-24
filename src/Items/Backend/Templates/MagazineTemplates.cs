// Kind magazine (the prototype's magazine and fit suites, MAGAZINES.md): the
// definition's container property (capacity, calibers, fit), and on the inactive copy the template's body hidden, the
// package's nodes drawn with the item's root on the template's root, the capacity and the stack, the follower and the
// spring, the fit set on the magazine itself, and the colliders.
//
// Game side (v200596): ItemRoundContainerDef (_type, _compatibleRoundTypes, _capacity, Type), Magazine (IsInternal,
// RoundContainers, FollowerTransform, FollowerSpringTransform, private followerSpringTransform, followerDummyRounds,
// _containerType, colliders), Magazine.MagazineRoundContainer (CompatibleRoundTypes, Capacity, MaxVisibleRounds,
// Arrangement, RoundDiameter, ColumnCurvature, ColumnStraightLength, PerRoundOffset), CompoundMagazine.
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Footlong;
using Footlong.Content;
using UnityEngine;

namespace TubeKit.Backend
{
    internal static class MagazineTemplates
    {
        /// <summary>the definition's changes: capacity, calibers, and fit</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Define(TemplateItem t, ItemDef def)
        {
            var m = t.Data.Magazine;
            var cd = def.GetProperty<ItemRoundContainerDef>();
            var tplCal = TemplateOwn.Ids((ExternalReference<RoundTypeDef>[])TemplateFields.Get(cd, "_compatibleRoundTypes"));
            string tplFit = TemplateFields.RefIdOf(TemplateFields.Get(cd, "_type"));
            if (string.IsNullOrEmpty(tplFit)) throw new TemplateDefs.TemplateException("the template " + t.Asked + " has no magazine fit");
            t.Calibers = TemplateOwn.Resolve(t, m.Calibers, tplCal, true);
            t.OwnCalibers = !TemplateOwn.Same(t.Calibers, tplCal);
            string fit = TemplateOwn.ResolveOne(t, m.Fit, tplFit, false);
            t.Fits = new[] { fit };
            t.OwnFits = fit != tplFit;
            if (t.OwnCalibers) ContentTables.SetField(cd, "_compatibleRoundTypes", TemplateOwn.Refs<RoundTypeDef>(t.Calibers));
            if (t.OwnFits) ContentTables.SetField(cd, "_type", ExternalReference<RoundContainerTypeDef>.Create(fit));
            if (m.Capacity.HasValue) ContentTables.SetField(cd, "_capacity", (float)m.Capacity.Value);
        }

        /// <summary>null when the prefab can be a template of this kind, else why not</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static string Check(TemplateItem t, GameObject go)
        {
            var mag = go.GetComponent<Magazine>();
            if (mag == null) return "the template " + t.Asked + " has no magazine on its prefab";
            if (mag.IsInternal) return "the template " + t.Asked + " is a gun's internal magazine. Choose a box magazine";
            if (go.GetComponent<CompoundMagazine>() != null) return "the template " + t.Asked + " is a coupled magazine. Choose a single magazine";
            if (mag.RoundContainers == null || mag.RoundContainers.Length == 0) return "the template " + t.Asked + " holds no rounds";
            if (TemplateFields.Field(typeof(Magazine), "_containerType") == null) return "this game build's magazine has no _containerType";
            return null;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Edit(TemplateCopy.Copy c)
        {
            var t = c.Item;
            var m = t.Data.Magazine;
            var mag = c.Root.GetComponent<Magazine>();
            var root = c.Root.transform;

            // the fit on the magazine itself, so nothing depends on the switched-off save component for it
            var fit = SceneAssets.Lookup<RoundContainerTypeDef>(t.Fits[0]);
            if (fit != null) ContentTables.SetField(mag, "_containerType", fit);

            // capacity, calibers, and the stack, on every round container (the arrays are the copy's own), by MagazineStack's
            // rule, which TubeKit for Unity's round preview uses too
            foreach (var rc in mag.RoundContainers)
            {
                if (rc == null) continue;
                if (t.OwnCalibers) rc.CompatibleRoundTypes = TemplateOwn.Refs<RoundTypeDef>(t.Calibers);
                int old = rc.Capacity;
                int cap = m.Capacity ?? old;
                if (m.Stack == null)
                {
                    // the template's stack lengthened to the capacity: a curved stack bends after its straight part
                    rc.ColumnStraightLength = MagazineStack.Lengthened(rc.ColumnStraightLength, rc.ColumnCurvature, old, cap, (int)rc.Arrangement, rc.RoundDiameter);
                }
                else
                {
                    var s = m.Stack;
                    if (s.Spacing.HasValue) rc.RoundDiameter = s.Spacing.Value;
                    if (s.Straight.HasValue) rc.ColumnStraightLength = s.Straight.Value;
                    rc.ColumnCurvature = MagazineStack.Curvature(rc.ColumnCurvature, s);
                    if (s.PerRoundPos != null || s.PerRoundRot != null)
                    {
                        var p = rc.PerRoundOffset;
                        MagazineStack.PerRound(s, new[] { p.position.x, p.position.y, p.position.z }, new[] { p.rotation.x, p.rotation.y, p.rotation.z, p.rotation.w },
                                               out var pos, out var rot);
                        rc.PerRoundOffset = new Pose(new Vector3(pos[0], pos[1], pos[2]), new Quaternion(rot[0], rot[1], rot[2], rot[3]));
                    }
                }
                rc.Capacity = cap;
                // left out: a template that draws every round it holds draws every round of the new capacity
                rc.MaxVisibleRounds = MagazineStack.Visible(m.VisibleRounds, rc.MaxVisibleRounds, old, cap);
            }

            // the top round's place: for a fit of the package's own, and from format 9 for any fit. Every gun reads the top
            // round where it is when the magazine locks (Breech.ConnectMagazine), and the chambering starts from it
            if (m.Stack != null && (m.Stack.TopPos != null || m.Stack.TopRot != null))
            {
                if (!t.OwnFits && !m.Stack.TopAnyFit) c.Warn("top", "stack.top is ignored, because the magazine has the template's fit and the guns of that fit feed from the template's top round");
                else
                {
                    MoveTop(c, mag, m.Stack);
                    if (!t.OwnFits) FeedReach.MovedTop(t.ContentId);
                }
            }

            // format 9: the stack's line leaned toward the top round's forward. The rounds keep their turn
            if (m.Stack?.Lean != null && m.Stack.Lean.Value != 0f && !Lean(mag, m.Stack.Lean.Value))
                c.Warn("lean", "stack.lean is not used: the stack runs along the top round");

            // format 4: the top steps, drawn by MagazineSteps on every magazine of this item (the copy's stack is final here)
            if (m.Stack?.TopSteps != null && !c.Inert)
            {
                string no = null;
                foreach (var rc in mag.RoundContainers) no = no ?? MagazineSteps.Refusal(rc);
                if (no != null) c.Warn("steps", "stack.topSteps is not used: " + no);
                else if (!MagazineSteps.Use(t.ContentId, m.Stack.TopSteps)) c.Warn("steps", "stack.topSteps is not used: " + MagazineSteps.Steps.Name + " is off (" + MagazineSteps.Steps.Reason + ")");
            }

            // the follower and the spring
            var follower = mag.FollowerTransform;
            var spring = mag.FollowerSpringTransform;
            Transform modFollower = null;
            if (m.Follower != null && c.Nodes.TryGetValue(m.Follower, out modFollower))
            {
                if (follower != null)
                {
                    modFollower.SetParent(follower, true);
                    TemplateCopy.Hide(c, r => r.transform == follower || (r.transform.IsChildOf(follower) && !r.transform.IsChildOf(modFollower)));
                }
                else c.Warn("nofollower", "the template has no follower, so the follower node stays where it is");
            }
            bool keepSpring = m.Spring ?? (m.Follower == null);
            if (!keepSpring && spring != null)
            {
                TemplateCopy.Hide(c, r => r.transform == spring || r.transform.IsChildOf(spring));
                ContentTables.SetField(mag, "followerSpringTransform", null);
            }

            // the template's look
            bool drawn = System.Linq.Enumerable.Any(c.Spec.Nodes, n => n.Mesh != null || n.GamePart != null);
            string hide = m.HideTemplate ?? (drawn ? "body" : "none");
            var dummies = TemplateFields.Get<Transform[]>(mag, "followerDummyRounds", new Transform[0]);
            var keep = new List<Transform> { follower, spring };
            if (dummies != null) keep.AddRange(dummies);
            switch (hide)
            {
                case "all": TemplateCopy.Hide(c, r => true); break;
                case "body": TemplateCopy.Hide(c, r => !TemplateCopy.Under(r.transform, keep)); break;
                case "list":
                    var named = new List<Transform>();
                    foreach (var name in m.HideTemplateNames)
                    {
                        var x = TemplateFields.FindByName(root, name);
                        if (x == null) c.Warn("hide:" + name, "the template has no object " + name + " to hide");
                        else named.Add(x);
                    }
                    TemplateCopy.Hide(c, r => TemplateCopy.Under(r.transform, named));
                    break;
            }

            // the magazine's own collider list: the well ignores only the colliders listed here
            if (c.UseNodeColliders && c.NodeColliders.Count > 0) mag.colliders = c.NodeColliders.ToArray();
        }

        /// <summary>
        /// format 9: MagazineStack.Lean on every round list: ColumnAxis and ColumnCurvatureAxis (in the magazine's frame)
        /// turned toward the top round's forward. CalcRoundPoses carries the rounds, the dummy rounds, and the follower
        /// along ColumnAxis, so they lean together. False when a list's stack runs along its top round
        /// </summary>
        static bool Lean(Magazine mag, float degrees)
        {
            var turns = new List<Quaternion>();
            foreach (var rc in mag.RoundContainers)
            {
                if (rc?.FirstRoundPos == null) continue;
                var r = rc.FirstRoundPos.localRotation;
                var a = rc.ColumnAxis;
                var q = MagazineStack.LeanTurn(new[] { r.x, r.y, r.z, r.w }, new[] { a.x, a.y, a.z }, degrees);
                if (q == null) return false;
                turns.Add(new Quaternion(q[0], q[1], q[2], q[3]));
            }
            int k = 0;
            foreach (var rc in mag.RoundContainers)
            {
                if (rc?.FirstRoundPos == null) continue;
                rc.ColumnAxis = turns[k] * rc.ColumnAxis;
                rc.ColumnCurvatureAxis = turns[k] * rc.ColumnCurvatureAxis;
                k++;
            }
            return true;
        }

        /// <summary>
        /// the top round moved to stack.top, in the magazine's frame. CalcRoundPoses places every round from FirstRoundPos
        /// down the stack, and the follower from its rest pose (read when it wakes) plus the stack's travel measured from
        /// FirstRoundPos, so the follower, its spring, and its dummy rounds move with the top by the same move. So do the
        /// place a round lines up before it is pushed in by hand (insertAlignRoundPos), the grab points that strip the top
        /// round, and the triggers that take loose rounds in. The stack's direction (ColumnAxis, and ColumnCurvatureAxis,
        /// which also sets the side the two columns step to) is in the magazine's frame too, so it turns with the top:
        /// the stack keeps the template's shape under its top round, and the follower travels along it
        /// </summary>
        static void MoveTop(TemplateCopy.Copy c, Magazine mag, PkgStack s)
        {
            var first = mag.RoundContainers[0].FirstRoundPos;
            var oldPos = first.localPosition;
            var oldRot = first.localRotation;
            var newPos = s.TopPos != null ? new Vector3(s.TopPos[0], s.TopPos[1], s.TopPos[2]) : oldPos;
            var newRot = s.TopRot != null ? ItemBuilder.Norm(new Quaternion(s.TopRot[0], s.TopRot[1], s.TopRot[2], s.TopRot[3])) : oldRot;
            var turn = newRot * Quaternion.Inverse(oldRot);
            Vector3 P(Vector3 p) => newPos + turn * (p - oldPos);
            foreach (var rc in mag.RoundContainers)
            {
                if (rc?.FirstRoundPos == null) continue;
                rc.FirstRoundPos.localPosition = P(rc.FirstRoundPos.localPosition);
                rc.FirstRoundPos.localRotation = turn * rc.FirstRoundPos.localRotation;
                rc.ColumnAxis = turn * rc.ColumnAxis;
                rc.ColumnCurvatureAxis = turn * rc.ColumnCurvatureAxis;
            }
            var align = TemplateFields.Get<LocalPoint>(mag, "insertAlignRoundPos", null);
            if (align != null && align != mag.RoundContainers[0].FirstRoundPos)
            {
                align.localPosition = P(align.localPosition);
                align.localRotation = turn * align.localRotation;
            }
            // objects in the magazine's frame (their poses converted through the root)
            var root = c.Root.transform;
            var moved = new List<Transform> { mag.FollowerTransform, mag.FollowerSpringTransform };
            var dummies = TemplateFields.Get<Transform[]>(mag, "followerDummyRounds", null);
            if (dummies != null) moved.AddRange(dummies);
            foreach (var gp in new[] { "mainRoundExtractGrabPoint", "altRoundExtractGrabPoint" })
            {
                var g = TemplateFields.Get<Component>(mag, gp, null);
                if (g != null) moved.Add(g.transform);
            }
            foreach (var lt in c.Root.GetComponentsInChildren<RoundLoadTrigger>(true)) moved.Add(lt.transform);
            foreach (var tr in TemplateFields.Topmost(moved))
            {
                if (tr == null || tr == root || c.Nodes.ContainsValue(tr)) continue;
                var lp = root.InverseTransformPoint(tr.position);
                var lr = Quaternion.Inverse(root.rotation) * tr.rotation;
                tr.SetPositionAndRotation(root.TransformPoint(P(lp)), root.rotation * (turn * lr));
            }
        }
    }
}
