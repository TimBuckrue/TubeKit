// The kinds made from a template: a round, a magazine, a gun, and a glove, each from its
// component on the item's root, with the parts (TubeKit Part) and points (TubeKit Point) of a gun. The other half of
// ItemPass: the same walk, the same messages' style, and every mistake the reader would refuse found here first, with
// the object to select.
//
// The kind: a TubeKit Round, TubeKit Magazine, TubeKit Firearm, or TubeKit Gloves on the root makes the item that kind,
// whatever TubeKit Item's Kind says. Two of them on one root are an error, and the first of round, magazine, gun, and
// glove is used for the rest of the checks. Without one, TubeKit Item's Kind decides (Prop or Attachment).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using TubeKit.Backend;
using UnityEditor;
using UnityEngine;

namespace TubeKit.Unity.Editor
{
    internal sealed partial class ItemPass
    {
        /// <summary>a round, a magazine, or a gun: the template supplies what the item does not set</summary>
        bool template;
        /// <summary>a gun on a template: its TubeKit Points are firearm.points</summary>
        bool firearm;
        TubeKitRound round;
        TubeKitMagazine magazine;
        TubeKitFirearm gun;
        /// <summary>format 7: a glove skin</summary>
        TubeKitGloves gloves;
        /// <summary>format 10: a melee weapon</summary>
        TubeKitMelee melee;
        /// <summary>format 10: the melee weapon's TubeKit Point with Grip, or null</summary>
        Node meleeGrip;
        /// <summary>format 10: a muzzle device</summary>
        TubeKitMuzzleDevice device;
        /// <summary>format 10: the muzzle device's points: muzzle or rail:&lt;name&gt; to its node and point</summary>
        readonly List<KeyValuePair<string, KeyValuePair<Node, TubeKitPoint>>> devicePoints = new List<KeyValuePair<string, KeyValuePair<Node, TubeKitPoint>>>();
        /// <summary>The kind's component on the root, or null for a prop or an attachment.</summary>
        internal MonoBehaviour KindComponent;
        readonly List<KeyValuePair<Node, TubeKitPoint>> gunPoints = new List<KeyValuePair<Node, TubeKitPoint>>();
        /// <summary>the parts written, in the order of Pkg.Firearm.Parts</summary>
        readonly List<TubeKitPart> writtenParts = new List<TubeKitPart>();
        readonly Dictionary<string, TubeKitPoint> writtenPoints = new Dictionary<string, TubeKitPoint>(StringComparer.Ordinal);
        /// <summary>format 4: the rails of the gun's own by name, for the sheet's checks</summary>
        readonly Dictionary<string, TubeKitPoint> writtenRails = new Dictionary<string, TubeKitPoint>(StringComparer.Ordinal);

        /// <summary>The kind for messages: prop, attachment, round, magazine, or gun.</summary>
        internal string KindLabel => round != null ? "round" : magazine != null ? "magazine" : gun != null ? "gun" : gloves != null ? "glove" : melee != null ? "melee weapon" : device != null ? "muzzle device" : attachment ? "attachment" : "prop";

        OptionalFloat TemplateMass => round != null ? round.mass : magazine != null ? magazine.mass : gun != null ? gun.mass : gloves != null ? gloves.mass : melee != null ? melee.mass : device != null ? device.mass : default;

        DefinitionSet Defs => shared.Definitions ?? new DefinitionSet(null, null);

        /// <summary>the package's role names, in the order of PartRole</summary>
        static string[] PartRoleNames => PackageReader.PartRoles;

        // ------------------------------------------------------------------------------------------ the kind
        /// <summary>The package's kind of the item, from the components on its root. Sets the fields above.</summary>
        string FindKind()
        {
            var r = Root.GetComponent<TubeKitRound>();
            var m = Root.GetComponent<TubeKitMagazine>();
            var g = Root.GetComponent<TubeKitFirearm>();
            var gl = Root.GetComponent<TubeKitGloves>();
            var me = Root.GetComponent<TubeKitMelee>();
            var dv = Root.GetComponent<TubeKitMuzzleDevice>();
            var present = new List<MonoBehaviour>();
            if (r != null) present.Add(r);
            if (m != null) present.Add(m);
            if (g != null) present.Add(g);
            if (gl != null) present.Add(gl);
            if (me != null) present.Add(me);
            if (dv != null) present.Add(dv);
            if (present.Count > 1)
            {
                var names = new List<string>();
                foreach (var c in present) names.Add("a " + ComponentTitle(c));
                Error("The root has " + ExportText.List(names) + ". An item is one kind. Remove all but one.", present[1]);
            }
            if (present.Count == 0) return Item.kind == ItemKind.Attachment ? "attachment" : "prop";

            template = true;
            KindComponent = present[0];
            if (r != null) round = r;
            else if (m != null) magazine = m;
            else if (g != null) { gun = g; firearm = true; }
            else if (gl != null) gloves = gl;
            else if (me != null) melee = me;
            else device = dv;
            if (Item.kind == ItemKind.Attachment)
                Warn("The item is a " + KindLabel + ", as it has a " + ComponentTitle(KindComponent) + ", so its Kind, Attachment, is not used. Set Kind to Prop.", Item);
            return round != null ? "round" : magazine != null ? "magazine" : gloves != null ? PackageReader.GlovesKind : melee != null ? PackageReader.MeleeKind : device != null ? PackageReader.MuzzleDeviceKind : TemplateModel.FirearmKind;
        }

        static string ComponentTitle(Component c) =>
            c is TubeKitRound ? "TubeKit Round" : c is TubeKitMagazine ? "TubeKit Magazine" : c is TubeKitFirearm ? "TubeKit Firearm" : c is TubeKitGloves ? "TubeKit Gloves"
            : c is TubeKitMelee ? "TubeKit Melee" : c is TubeKitBlade ? "TubeKit Blade" : c is TubeKitMuzzleDevice ? "TubeKit Muzzle Device" : c is TubeKitPart ? "TubeKit Part" : c.GetType().Name;

        /// <summary>A kind's component below the root: an error, it works only on the root.</summary>
        void KindOnChild(GameObject go)
        {
            foreach (var c in new MonoBehaviour[] { go.GetComponent<TubeKitRound>(), go.GetComponent<TubeKitMagazine>(), go.GetComponent<TubeKitFirearm>(), go.GetComponent<TubeKitGloves>(), go.GetComponent<TubeKitMelee>(), go.GetComponent<TubeKitMuzzleDevice>() })
                if (c != null)
                    Error(Who(go) + " has a " + ComponentTitle(c) + ", which works only on the item's root. Move it to the root.", c);
            // format 8: a skin is a prefab of its own
            var skin = go.GetComponent<TubeKitSkin>();
            if (skin != null)
                Error(Who(go) + " has a TubeKit Skin, which goes on the root of a prefab of its own. Move it to a new prefab.", skin);
        }

        /// <summary>
        /// A TubeKit Point that is a gun's point: on a gun it is kept for firearm.points, on any other item a gun's own
        /// meaning is an error. True when the point is taken care of here, false when it is the node's role.
        /// </summary>
        bool TakeGunPoint(Node node, TubeKitPoint p)
        {
            // a muzzle device's muzzle and the template's mounts
            if (device != null && (p.role == PointRole.Muzzle || p.role == PointRole.Rail))
            {
                string key = p.role == PointRole.Muzzle ? "muzzle" : PackageReader.RailPoint + (p.railName ?? "").Trim();
                if (p.role == PointRole.Rail && (p.ownRail || (p.railName ?? "").Trim().Length == 0))
                {
                    Error(Who(node.Go) + " has a TubeKit Point with Rail" + (p.ownRail ? " and Own Rail" : " and no Rail Name") + ". On a muzzle device a Rail point moves one of the template's mounts by its name: set Rail Name, or put a TubeKit Mount on the node for a rail of its own.", p);
                    return true;
                }
                if (devicePoints.Exists(x => x.Key == key)) Error(Who(node.Go) + " is a second " + key + " point. Keep one.", p);
                else devicePoints.Add(new KeyValuePair<string, KeyValuePair<Node, TubeKitPoint>>(key, new KeyValuePair<Node, TubeKitPoint>(node, p)));
                return true;
            }
            // a melee weapon's grip
            if (melee != null && p.role == PointRole.MainGrip)
            {
                if (meleeGrip != null) Error(Who(node.Go) + " has a TubeKit Point with Grip, and " + Who(meleeGrip.Go) + " has one already. Keep one.", p);
                else meleeGrip = node;
                return true;
            }
            bool gunOnly = p.role == PointRole.Action || p.role == PointRole.MainGrip || p.role == PointRole.ForeGrip
                           || p.role == PointRole.Stock || p.role == PointRole.Rail || p.role == PointRole.Well || p.role == PointRole.WellEntry;
            if (firearm && (gunOnly || p.role == PointRole.Muzzle))
            {
                gunPoints.Add(new KeyValuePair<Node, TubeKitPoint>(node, p));
                return true;
            }
            if (gunOnly)
            {
                Error(Who(node.Go) + " has a TubeKit Point of role " + Nice(p.role.ToString()) + ", which is a gun's point. Add a TubeKit Firearm to the root, or change the role.", p);
                return true;
            }
            return false;
        }

        static string Nice(string enumName) => ObjectNames.NicifyVariableName(enumName);

        /// <summary>The kind's own object of the package: after the nodes, before the sounds.</summary>
        void DoTemplateKind()
        {
            if (!firearm)
                foreach (var n in Nodes)
                {
                    if (n.IsRoot) continue;
                    var tp = n.Go.GetComponent<TubeKitPart>();
                    if (tp != null)
                        Error(Who(n.Go) + " has a TubeKit Part, which is only for a gun. Add a TubeKit Firearm to the root, or remove the part.", tp);
                }
            if (round != null) DoRound();
            else if (magazine != null) DoMagazine();
            else if (gun != null) DoFirearm();
            else if (gloves != null) DoGloves();
            else if (melee != null) DoMelee();
            else if (device != null) DoMuzzleDevice();
            if (melee == null)
                foreach (var n in Nodes)
                {
                    var tb = n.Go.GetComponent<TubeKitBlade>();
                    if (tb != null)
                        Error(Who(n.Go) + " has a TubeKit Blade, which is only for a melee weapon. Add a TubeKit Melee to the root, or remove the blade.", tb);
                }
        }

        // ------------------------------------------------------------------------------------------ shared
        string TemplateId(string value, string what, string example)
        {
            string t = (value ?? "").Trim();
            if (t.Length == 0)
                Error("The " + KindLabel + " has no template. Set Template to a game " + what + "'s ID, such as " + example + ".", KindComponent);
            return t;
        }

        /// <summary>A caliber or fit of the round or magazine: empty or template is the template's, own:&lt;id&gt; one of the mod's own.</summary>
        string OwnRef(string value, DefinitionKind kind, string field)
        {
            string word = DefinitionPass.KindWord(kind);
            string s = (value ?? "").Trim();
            if (s.Length == 0 || s == "template") return "template";
            if (s.StartsWith("own:", StringComparison.Ordinal))
            {
                string id = s.Substring(4);
                if (!TemplateModel.IsId(id))
                    Error("The " + field + " " + s + " must be own:<ID>, with an ID of letters, digits, and underscores.", KindComponent);
                else if (!Defs.Has(kind, id) && Defs.NoProfile)
                    Error("The " + field + " " + s + " names a " + word + " of the mod's own, but no profile lists the " + KindLabel + ", so it has none. Add the " + KindLabel + " to the Items of the profile with that " + word + ", or change the " + field + ".", KindComponent);
                else if (!Defs.Has(kind, id))
                    Error("The " + field + " " + s + " names no " + word + " of the profile's definitions. Add a " + word + " with the ID " + id + " to the profile, or change the " + field + ".", KindComponent);
                return s;
            }
            Error("The " + field + " " + s + " must be empty for the template's, or own:<ID> for a " + word + " of the mod's own.", KindComponent);
            return "template";
        }

        /// <summary>A list of calibers or fits: template, own:&lt;id&gt;, or a game ID. Null when it is empty: the template's.</summary>
        List<string> RefList(List<string> list, DefinitionKind kind, string field)
        {
            if (list == null || list.Count == 0) return null;
            string word = DefinitionPass.KindWord(kind);
            var result = new List<string>();
            for (int k = 0; k < list.Count; k++)
            {
                string s = (list[k] ?? "").Trim();
                if (s.Length == 0) { Error(field + " line " + (k + 1) + " is empty. Fill it in, or remove it.", KindComponent); continue; }
                var form = TemplateModel.Classify(s, out string id);
                if (form == RefForm.Bad)
                {
                    Error("The " + word + " " + s + " in " + field + " must be template, own:<ID>, or a game " + word + "'s ID.", KindComponent);
                    continue;
                }
                if (form == RefForm.Own && !Defs.Has(kind, id) && Defs.NoProfile)
                {
                    Error("The " + word + " " + s + " in " + field + " is one of the mod's own, but no profile lists the " + KindLabel + ", so it has none. Add the " + KindLabel + " to the Items of the profile with that " + word + ", or change the line.", KindComponent);
                    continue;
                }
                if (form == RefForm.Own && !Defs.Has(kind, id))
                {
                    Error("The " + word + " " + s + " in " + field + " names no " + word + " of the profile's definitions. Add a " + word + " with the ID " + id + " to the profile, or change the line.", KindComponent);
                    continue;
                }
                result.Add(s);
            }
            return result.Count > 0 ? result : null;
        }

        Node NodeOf(GameObject go)
        {
            if (go == null) return null;
            foreach (var n in Nodes) if (n.Go == go) return n;
            return null;
        }

        /// <summary>
        /// The node draws: an enabled Mesh Renderer with a mesh, or (format 8) a game part. Its own material problems are
        /// reported by DoMesh.
        /// </summary>
        static bool Draws(Node n)
        {
            if (n.Renderer != null) return true;
            var go = n.Go;
            if (go.GetComponent<TubeKitGamePart>() != null && go.GetComponent<MeshRenderer>() == null) return true;
            if (go.GetComponent<SkinnedMeshRenderer>() != null) return false;
            var mr = go.GetComponent<MeshRenderer>();
            var mf = go.GetComponent<MeshFilter>();
            return mr != null && mr.enabled && mf != null && mf.sharedMesh != null;
        }

        static bool Finite(float f) => !float.IsNaN(f) && !float.IsInfinity(f);

        internal const string LeanRange = "The stack's Lean must be from -45 to 45 degrees.";
        internal const string LeanAlong = "Lean is left out: the stack runs along the top round. Turn it off.";

        float? Above0(OptionalFloat o, string field, string unit)
        {
            if (!o.set) return null;
            if (!(o.value > 0f) || !Finite(o.value)) Error(field + " must be above 0" + unit + ". Turn it off for the template's.", KindComponent);
            return o.value;
        }

        float? AtLeast0(OptionalFloat o, string field, string unit)
        {
            if (!o.set) return null;
            if (!(o.value >= 0f) || !Finite(o.value)) Error(field + " must be 0" + unit + " or more. Turn it off for the template's.", KindComponent);
            return o.value;
        }

        // ------------------------------------------------------------------------------------------ a round
        void DoRound()
        {
            var r = round;
            var pr = new PkgRound { Template = TemplateId(r.template, "round", "Round_9x19mm_FMJ_115gr") };
            pr.Caliber = OwnRef(r.caliber, DefinitionKind.Caliber, "Caliber");
            var live = NodeList(r.liveNodes, "Live Nodes");
            var spent = NodeList(r.spentNodes, "Spent Nodes");
            if (live != null && spent != null)
                foreach (var n in spent)
                    if (live.Contains(n))
                        Error(Who(n.Go) + " is in both Live Nodes and Spent Nodes. A node is drawn on one of the two.", r);
            pr.LiveNodes = Names(live);
            pr.SpentNodes = Names(spent);

            if (r.projectiles.set)
            {
                if (r.projectiles.value < 0) Error("Projectiles must be 0 or more. 0 is a blank.", r);
                pr.Projectiles = r.projectiles.value;
            }
            pr.Velocity = Above0(r.velocity, "Velocity", " m/s");
            pr.VelocityScale = Above0(r.velocityScale, "Velocity Scale", "");
            if (r.velocity.set && r.velocityScale.set) Error("Set Velocity or Velocity Scale, not both.", r);
            pr.PressureScale = Above0(r.pressureScale, "Pressure Scale", "");
            pr.RecoilScale = Above0(r.recoilScale, "Recoil Scale", "");
            pr.Spread = AtLeast0(r.spread, "Spread", " MOA");
            if (r.inaccuracy.set)
            {
                if (!Finite(r.inaccuracy.value)) Error("Inaccuracy must be a number of MOA.", r);
                pr.Inaccuracy = r.inaccuracy.value;
            }
            if (r.ownProjectile)
            {
                var p = r.projectile ?? new ProjectileSettings();
                pr.Projectile = new PkgProjectile
                {
                    Mass = Above0(p.mass, "The projectile's Mass", " kilograms"),
                    Diameter = Above0(p.diameter, "The projectile's Diameter", " meters"),
                    Length = Above0(p.length, "The projectile's Length", " meters"),
                    DamageScale = Above0(p.damageScale, "The projectile's Damage Scale", ""),
                    DragScale = Above0(p.dragScale, "The projectile's Drag Scale", ""),
                };
            }
            pr.InLoot = r.inLoot;

            // what it draws: each drawn node is one mesh of one submesh, baked by the game into a copy of the mesh
            var drawn = new List<Node>();
            foreach (var n in Nodes) if (Draws(n)) drawn.Add(n);
            if (drawn.Count == 0)
                Error("The round draws nothing. Add a Mesh Filter and a Mesh Renderer to a node.", Root);
            else if (live == null)
            {
                bool any = false;
                foreach (var n in drawn) if (spent == null || !spent.Contains(n)) any = true;
                if (!any) Error("The live round draws nothing: every drawn node is in Spent Nodes. Add a node to draw, or take one out of Spent Nodes.", r);
            }
            foreach (var n in drawn)
            {
                var mf = n.Go.GetComponent<MeshFilter>();
                var mesh = mf != null ? mf.sharedMesh : null;
                if (mesh != null && PrimitiveOf(mesh) == null && mesh.subMeshCount != 1)
                    Error(Who(n.Go) + " draws the mesh " + mesh.name + " of " + mesh.subMeshCount + " submeshes. A round's node draws a mesh of one submesh, with one material.", mf);
            }
            Pkg.Round = pr;
        }

        /// <summary>The nodes a list of the kind's component names, each a drawn node of the item, none twice. Null when the list is empty.</summary>
        List<Node> NodeList(List<GameObject> list, string field)
        {
            if (list == null || list.Count == 0) return null;
            var nodes = new List<Node>();
            for (int k = 0; k < list.Count; k++)
            {
                var go = list[k];
                if (go == null) { Error(field + " line " + (k + 1) + " is empty. Choose a node, or remove the line.", KindComponent); continue; }
                var n = NodeOf(go);
                if (n == null)
                {
                    Error(go.name + " in " + field + " is not a node of this item. Choose an active child of the item's root that is not a grab point.", KindComponent);
                    continue;
                }
                if (nodes.Contains(n)) { Error(Who(go) + " is in " + field + " twice. Remove one line.", KindComponent); continue; }
                if (!Draws(n)) { Error(Who(go) + " in " + field + " draws nothing. Give it a Mesh Filter and a Mesh Renderer, or take it out of the list.", go); continue; }
                nodes.Add(n);
            }
            return nodes.Count > 0 ? nodes : null;
        }

        static List<string> Names(List<Node> nodes)
        {
            if (nodes == null) return null;
            var list = new List<string>();
            foreach (var n in nodes) list.Add(n.Name);
            return list;
        }

        // ------------------------------------------------------------------------------------------ a magazine
        void DoMagazine()
        {
            var m = magazine;
            var pm = new PkgMagazine { Template = TemplateId(m.template, "magazine", "GPistol_9mm_17rd_Magazine") };
            pm.Fit = OwnRef(m.fit, DefinitionKind.MagazineFit, "Fit");
            if (m.capacity.set)
            {
                if (m.capacity.value < 1) Error("Capacity must be 1 or more. Turn it off for the template's.", m);
                pm.Capacity = m.capacity.value;
            }
            if (m.visibleRounds.set)
            {
                int max = m.capacity.set ? Math.Max(m.capacity.value, 0) : int.MaxValue;
                if (m.visibleRounds.value < 0 || m.visibleRounds.value > max)
                    Error(m.capacity.set ? "Visible Rounds must be from 0 to the capacity, " + m.capacity.value + "." : "Visible Rounds must be 0 or more.", m);
                pm.VisibleRounds = m.visibleRounds.value;
            }
            switch (m.hideTemplate)
            {
                case MagazineHide.Body: pm.HideTemplate = "body"; break;
                case MagazineHide.All: pm.HideTemplate = "all"; break;
                case MagazineHide.None: pm.HideTemplate = "none"; break;
                case MagazineHide.Listed:
                    pm.HideTemplate = "list";
                    HideNames(m.hideTemplateNames, pm.HideTemplateNames);
                    break;
                default: pm.HideTemplate = null; break;
            }
            if (m.follower != null)
            {
                var n = NodeOf(m.follower);
                if (n == null)
                    Error(m.follower.name + " is the follower, and it is not a node of this item. Choose an active child of the item's root that is not a grab point.", m);
                else pm.Follower = n.Name;
            }
            if (m.spring.set) pm.Spring = m.spring.value;
            if (m.ownStack)
            {
                var s = m.stack ?? new StackSettings();
                var ps = new PkgStack
                {
                    Spacing = Above0(s.spacing, "The stack's Spacing", " meters"),
                    Straight = AtLeast0(s.straight, "The stack's Straight", " meters"),
                };
                if (s.curve == StackCurve.Straight) ps.Straighten = true;
                else if (s.curve == StackCurve.Radius)
                {
                    if (!(s.curveRadius > 0f) || !Finite(s.curveRadius)) Error("The stack's Curve Radius must be above 0 meters, or choose Straight.", m);
                    ps.CurveRadius = s.curveRadius;
                }
                if (s.perRoundPosition.set)
                {
                    var v = s.perRoundPosition.value;
                    if (!Finite(v.x) || !Finite(v.y) || !Finite(v.z)) Error("The stack's Per Round Position must be 3 numbers.", m);
                    ps.PerRoundPos = V3(v);
                }
                if (s.perRoundRotation.set)
                {
                    var q = s.perRoundRotation.value;
                    float len = Mathf.Sqrt(q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w);
                    if (!(len > 1e-6f) || !Finite(len)) Error("The stack's Per Round Rotation is not a rotation. Set it again.", m);
                    ps.PerRoundRot = Rot(q);
                }
                if (s.topPosition.set)
                {
                    var v = s.topPosition.value;
                    if (!Finite(v.x) || !Finite(v.y) || !Finite(v.z)) Error("The stack's Top Position must be 3 numbers.", m);
                    ps.TopPos = V3(v);
                }
                if (s.topRotation.set)
                {
                    var q = s.topRotation.value;
                    float len = Mathf.Sqrt(q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w);
                    if (!(len > 1e-6f) || !Finite(len)) Error("The stack's Top Rotation is not a rotation. Set it again.", m);
                    ps.TopRot = Rot(q);
                }
                // format 9: a top round on the template's fit is used, so the package is written as version 9 (TemplateModel)
                ps.TopAnyFit = true;
                // format 9: the lean of the stack's line, in degrees
                if (s.lean.set)
                {
                    if (!Finite(s.lean.value) || s.lean.value < -PackageReader.MaxLean || s.lean.value > PackageReader.MaxLean)
                        Error(LeanRange, m);
                    else if (s.lean.value != 0f) ps.Lean = s.lean.value;
                }
                // format 4: the top steps, each above 0, at most the rounds below the top one
                if (s.topSteps != null && s.topSteps.Count > 0)
                {
                    bool ok = true;
                    for (int k = 0; k < s.topSteps.Count; k++)
                        if (!(s.topSteps[k] > 0f) || !Finite(s.topSteps[k]))
                        {
                            Error("The stack's Top Steps line " + (k + 1) + " must be above 0 meters. Fix it, or remove the line.", m);
                            ok = false;
                        }
                    if (pm.Capacity.HasValue && s.topSteps.Count > pm.Capacity.Value - 1)
                    {
                        Error("The stack has " + s.topSteps.Count + " Top Steps, and a magazine of " + pm.Capacity.Value + " has "
                              + (pm.Capacity.Value - 1) + (pm.Capacity.Value == 2 ? " round" : " rounds") + " below the top one. Remove lines.", m);
                        ok = false;
                    }
                    if (s.curve == StackCurve.Radius || s.perRoundRotation.set)
                        Warn("Top Steps need a straight stack, so the game leaves them out on a curved one or one that turns per round. Set Curve to Straight, or remove them.", m);
                    if (ok) ps.TopSteps = s.topSteps.ToArray();
                }
                pm.Stack = ps;
            }
            pm.Colliders = Colliders(m.colliders);
            pm.Calibers = RefList(m.calibers, DefinitionKind.Caliber, "Calibers");
            pm.InLoot = m.inLoot;
            Pkg.Magazine = pm;
        }

        static string Colliders(ColliderSource c) => c == ColliderSource.Nodes ? "nodes" : c == ColliderSource.Template ? "template" : null;

        void HideNames(List<string> names, List<string> into)
        {
            if (names == null) return;
            for (int k = 0; k < names.Count; k++)
            {
                string s = (names[k] ?? "").Trim();
                if (s.Length == 0) { Error("Hide Template Names line " + (k + 1) + " is empty. Fill in an object's name, or remove the line.", KindComponent); continue; }
                into.Add(s);
            }
        }

        /// <summary>
        /// A part's own motion (format 8): all of its role's positions, or null with a warning for Object Name or a role
        /// that takes none. A value out of the reader's range is an error.
        /// </summary>
        PkgMotion OwnMotion(Node n, TubeKitPart tp, string role)
        {
            var names = role != null ? PackageReader.PositionsOf(role) : null;
            if (names == null)
            {
                var wi = Warn(Who(n.Go) + ": " + (tp.role == PartRole.ObjectName ? "a part bound by object name" : "the " + Nice(tp.role.ToString()).ToLowerInvariant())
                              + " takes no own motion, so Own Motion is not written. Turn Own Motion off.", tp);
                var part = tp;
                wi.FixLabel = "Turn Own Motion off";
                wi.Fix = () => ExportFix.Change("Turn Own Motion off", part, () => part.ownMotion = false);
                return null;
            }
            bool linear = tp.motionType == PartMotionType.Linear;
            float max = linear ? PackageReader.MaxMotionMove : PackageReader.MaxMotionTurn;
            var m = new PkgMotion { Type = linear ? "linear" : "rotation", Axis = tp.motionAxis.ToString().ToLowerInvariant(), At = new float[names.Length] };
            for (int k = 0; k < names.Length; k++)
            {
                float v = tp.MotionAt(k);
                if (float.IsNaN(v) || float.IsInfinity(v) || Math.Abs(v) > max)
                {
                    Error(Who(n.Go) + ": Own Motion's " + Nice(names[k]) + " must be from -" + (linear ? "0.5 to 0.5 meters" : "360 to 360 degrees") + ".", tp);
                    return null;
                }
                m.At[k] = v;
            }
            return m;
        }

        // ------------------------------------------------------------------------------------------ a gun
        void DoFirearm()
        {
            var g = gun;
            var pf = new PkgFirearm { Template = TemplateId(g.template, "gun", "G17Gen3") };

            // the parts: one binding per node, in the nodes' order
            var bound = new Dictionary<Node, TubeKitPart>();
            var byRole = new Dictionary<PartRole, Node>();
            foreach (var n in Nodes)
            {
                if (n.IsRoot) continue;
                var tp = n.Go.GetComponent<TubeKitPart>();
                if (tp == null) continue;
                var pp = new PkgPart { Node = n.Name };
                if (tp.role == PartRole.ObjectName)
                {
                    string name = (tp.objectName ?? "").Trim();
                    if (name.Length == 0)
                    {
                        Error(Who(n.Go) + " is bound by object name, and its Object Name is empty. Set the template's object, such as G17Gen3_Slide, or choose a role.", tp);
                        continue;
                    }
                    pp.Part = name;
                }
                else
                {
                    int k = (int)tp.role;
                    if (k < 0 || k >= PartRoleNames.Length)
                    {
                        Error(Who(n.Go) + " has a TubeKit Part of an unknown role. Choose a role from the list.", tp);
                        continue;
                    }
                    if (byRole.TryGetValue(tp.role, out var first))
                    {
                        Error(Who(first.Go) + " and " + Who(n.Go) + " are both bound to the " + Nice(tp.role.ToString()).ToLowerInvariant()
                              + ". Bind one node, and put the other under it.", tp);
                        continue;
                    }
                    byRole[tp.role] = n;
                    pp.Role = PartRoleNames[k];
                }
                // the reader's rule and words: the action point places the slide, the bolt, and the barrel
                if (tp.pivot && pp.Role != null && Array.IndexOf(PackageReader.ActionRoles, pp.Role) >= 0)
                {
                    var pi = Warn(Who(n.Go) + ": the Action point places the " + Nice(tp.role.ToString()).ToLowerInvariant()
                                  + ", so Pivot is ignored. Turn Pivot off.", tp);
                    var part = tp;
                    pi.FixLabel = "Turn Pivot off";
                    pi.Fix = () => ExportFix.Change("Turn Pivot off", part, () => part.pivot = false);
                }
                pp.Pivot = tp.pivot;
                if (tp.ownMotion) pp.Motion = OwnMotion(n, tp, pp.Role);
                bound[n] = tp;
                pf.Parts.Add(pp);
                writtenParts.Add(tp);
            }
            // a bound node under another bound node would be moved with its parent's part and then to its own
            foreach (var kv in bound)
                for (var up = kv.Key.Parent; up != null; up = up.Parent)
                    if (bound.ContainsKey(up))
                    {
                        Error(Who(kv.Key.Go) + " is bound to a part, and it is under " + Who(up.Go) + ", which is bound to a part too, so the binding would move it twice. Move "
                              + kv.Key.Name + " out from under " + up.Name + ".", kv.Value);
                        break;
                    }

            switch (g.hideTemplate)
            {
                case FirearmHide.Bound: pf.HideTemplate = "bound"; break;
                case FirearmHide.Listed:
                    pf.HideTemplate = "list";
                    HideNames(g.hideTemplateNames, pf.HideTemplateNames);
                    break;
                default: pf.HideTemplate = "all"; break;
            }
            pf.Colliders = Colliders(g.colliders);

            // the points: one node per point. A Rail point with Own Rail is a rail of the gun's own (format 4)
            var byName = new Dictionary<string, Node>(StringComparer.Ordinal);
            var rails = new Dictionary<string, Node>(StringComparer.Ordinal);
            foreach (var kv in gunPoints)
            {
                var n = kv.Key;
                var p = kv.Value;
                string name;
                if (p.role == PointRole.Rail && p.ownRail)
                {
                    OwnRail(pf, n, p, rails);
                    continue;
                }
                if (p.role == PointRole.Rail)
                {
                    string rail = (p.railName ?? "").Trim();
                    if (rail.Length == 0)
                    {
                        Error(Who(n.Go) + " is a Rail point with no Rail Name. Set the name of the template's attachment mount.", p);
                        continue;
                    }
                    name = PackageReader.RailPoint + rail;
                }
                else if (p.role == PointRole.ForeGrip && p.hold != 1)
                {
                    if (p.hold < 2 || p.hold > PackageReader.MostForeGrips)
                    {
                        Error(Who(n.Go) + "'s Fore Grip has Hold " + p.hold + ". Set it from 1 to " + PackageReader.MostForeGrips + ".", p);
                        continue;
                    }
                    name = PackageReader.ForeGripPoint + p.hold;
                }
                else name = PointName(p.role);
                if (byName.TryGetValue(name, out var first))
                {
                    Error(Who(first.Go) + " and " + Who(n.Go) + " are both the " + PointLabel(p) + " point. A gun has one of each. Remove one.", p);
                    continue;
                }
                byName[name] = n;
                pf.Points[name] = n.Name;
                writtenPoints[name] = p;
            }
            // an extra hold copies the template's fore grip, which the Hold 1 point names
            if (!byName.ContainsKey(PackageReader.ForeGripPoint))
                foreach (var kv in writtenPoints)
                    if (PackageReader.ExtraForeGrip(kv.Key) > 0)
                    {
                        Error(Who(kv.Value.gameObject) + " is Fore Grip Hold " + kv.Value.hold + ", and the gun has no Fore Grip Hold 1, the template's fore grip it copies. Add one, or set this one to Hold 1.", kv.Value);
                        break;
                    }

            pf.SlideTravel = AtLeast0(g.slideTravel, "Slide Travel", " meters");
            pf.RecoilFactor = Above0(g.recoilFactor, "Recoil Factor", "");
            pf.InaccuracyMOA = AtLeast0(g.inaccuracyMOA, "Inaccuracy MOA", "");
            string shot = (g.shotSoundFrom ?? "").Trim();
            pf.ShotSoundFrom = shot.Length > 0 ? shot : null;
            pf.KeepTags = g.keepTags;
            pf.Calibers = RefList(g.calibers, DefinitionKind.Caliber, "Calibers");
            pf.Fits = RefList(g.fits, DefinitionKind.MagazineFit, "Fits");
            DoMuzzle(pf, g);                        // format 8 (ItemPassMuzzle.cs)
            DoControlHands(pf, g);                  // format 8 (ItemPassControlHands.cs)
            Pkg.Firearm = pf;
        }

        /// <summary>
        /// A rail of the gun's own: its name (Rail Name, else the node's), its length, and its mount type, on the point's
        /// node. One rail per node and per name, as the reader has it.
        /// </summary>
        void OwnRail(PkgFirearm pf, Node n, TubeKitPoint p, Dictionary<string, Node> rails)
        {
            string name = (p.railName ?? "").Trim();
            if (name.Length == 0) name = n.Name;
            if (pf.Rails.Exists(r => r.Node == n.Name))
            {
                Error(Who(n.Go) + " has two rails of its own. A node holds one: put the other on a child.", p);
                return;
            }
            if (rails.TryGetValue(name, out var first))
            {
                Error(Who(first.Go) + " and " + Who(n.Go) + " both have a rail named " + name + ". Give one another Rail Name.", p);
                return;
            }
            if (!(p.railLength >= 0f) || !Finite(p.railLength))
            {
                Error(Who(n.Go) + ": its Rail Length must be 0 meters or more.", p);
                return;
            }
            string type = (p.mountType ?? "").Trim();
            if (type.Length == 0) type = PackageReader.Picatinny;
            else if (!MountTypeRefs.IsRef(type, out string ownType))
            {
                Error(Who(n.Go) + ": its Mount Type must be a full content ID (extref://...), own:<ID> for one of the profile's Mount Types, or empty for the Picatinny rail.", p);
                return;
            }
            else if (ownType != null && MountTypeRefs.Check(this, Defs, ownType, "The own rail " + name + " on " + Who(n.Go), p) != null) return;   // format 6 (MountTypes.cs)
            rails[name] = n;
            pf.Rails.Add(new PkgRail { Name = name, Node = n.Name, Length = p.railLength, Type = type });
            writtenRails[name] = p;
        }

        /// <summary>The package's name of a gun's point other than a rail.</summary>
        internal static string PointName(PointRole role)
        {
            switch (role)
            {
                case PointRole.Action: return "action";
                case PointRole.MainGrip: return "mainGrip";
                case PointRole.ForeGrip: return "foreGrip";
                case PointRole.Stock: return "stock";
                case PointRole.Well: return "well";
                case PointRole.WellEntry: return PackageReader.WellEntryPoint;
                default: return "muzzle";
            }
        }

        static string PointLabel(TubeKitPoint p) =>
            p.role == PointRole.Rail ? "rail " + (p.railName ?? "").Trim()
            : p.role == PointRole.ForeGrip && p.hold != 1 ? "fore grip hold " + p.hold : Nice(p.role.ToString()).ToLowerInvariant();

        // ------------------------------------------------------------------------------------------ package paths
        static readonly Regex PartPath = new Regex(@"^firearm\.parts\[(\d+)\]");
        static readonly Regex RailPath = new Regex(@"^firearm\.rails\[(\d+)\]");

        /// <summary>The object behind a path of the kind's own object, or null when the path is not one of them.</summary>
        UnityEngine.Object ResolveKind(string path)
        {
            if (KindComponent == null) return null;
            if (!(path.StartsWith("round", StringComparison.Ordinal) || path.StartsWith("magazine", StringComparison.Ordinal)
                  || path.StartsWith("firearm", StringComparison.Ordinal))) return null;
            var m = PartPath.Match(path);
            if (m.Success)
            {
                int k = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
                if (k < writtenParts.Count && writtenParts[k] != null) return writtenParts[k];
            }
            var rm = RailPath.Match(path);
            if (rm.Success && Pkg.Firearm != null)
            {
                int k = int.Parse(rm.Groups[1].Value, CultureInfo.InvariantCulture);
                if (k < Pkg.Firearm.Rails.Count && writtenRails.TryGetValue(Pkg.Firearm.Rails[k].Name, out var rp) && rp != null) return rp;
            }
            const string points = "firearm.points.";
            if (path.StartsWith(points, StringComparison.Ordinal) && writtenPoints.TryGetValue(path.Substring(points.Length), out var p) && p != null) return p;
            if (path.StartsWith("magazine.follower", StringComparison.Ordinal) && magazine != null && magazine.follower != null) return magazine.follower;
            return KindComponent;
        }
    }
}
