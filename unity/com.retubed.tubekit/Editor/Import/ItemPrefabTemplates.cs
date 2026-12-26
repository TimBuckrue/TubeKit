// A round, a magazine, a gun, or a glove of a package, read backwards into its components:
// TubeKit Round, TubeKit Magazine, TubeKit Firearm, or TubeKit Gloves on the root, and for a gun a TubeKit Part on each
// bound node and a TubeKit Point for each point. A value the package leaves out stays off, so an export writes the item
// again.
using System.Collections.Generic;
using TubeKit.Backend;
using UnityEngine;

namespace TubeKit.Unity.Editor
{
    internal static partial class ItemPrefab
    {
        /// <summary>The VendO type the reader gives an item of the kind when the package names none.</summary>
        internal static string AutoVendoType(string kind)
        {
            switch (kind)
            {
                case "attachment": return "attachment";
                case "round": return "round";
                case "magazine": return "magazine";
                case TemplateModel.FirearmKind: return "firearm";
                case PackageReader.MeleeKind: return "melee";
                case PackageReader.MuzzleDeviceKind: return "attachment";
                default: return "misc";
            }
        }

        static void TemplateKind(GameObject root, PkgItem it, Dictionary<string, GameObject> nodes)
        {
            GameObject Node(string name) => name != null && nodes.TryGetValue(name, out var go) ? go : null;
            var mass = it.HasMass ? new OptionalFloat(it.Mass) : default(OptionalFloat?);

            if (it.Round != null)
            {
                var r = it.Round;
                var c = root.AddComponent<TubeKitRound>();
                c.template = r.Template ?? "";
                c.caliber = r.Caliber == null || r.Caliber == "template" ? "" : r.Caliber;
                if (mass.HasValue) c.mass = mass.Value;
                c.liveNodes = NodeList(r.LiveNodes, Node);
                c.spentNodes = NodeList(r.SpentNodes, Node);
                if (r.Projectiles.HasValue) c.projectiles = new OptionalInt(r.Projectiles.Value);
                Set(ref c.velocity, r.Velocity);
                Set(ref c.velocityScale, r.VelocityScale);
                Set(ref c.pressureScale, r.PressureScale);
                Set(ref c.recoilScale, r.RecoilScale);
                Set(ref c.spread, r.Spread);
                Set(ref c.inaccuracy, r.Inaccuracy);
                c.ownProjectile = r.Projectile != null;
                c.projectile = new ProjectileSettings();
                if (r.Projectile != null)
                {
                    Set(ref c.projectile.mass, r.Projectile.Mass);
                    Set(ref c.projectile.diameter, r.Projectile.Diameter);
                    Set(ref c.projectile.length, r.Projectile.Length);
                    Set(ref c.projectile.damageScale, r.Projectile.DamageScale);
                    Set(ref c.projectile.dragScale, r.Projectile.DragScale);
                }
                c.inLoot = r.InLoot;
            }
            else if (it.Magazine != null)
            {
                var m = it.Magazine;
                var c = root.AddComponent<TubeKitMagazine>();
                c.template = m.Template ?? "";
                c.fit = m.Fit == null || m.Fit == "template" ? "" : m.Fit;
                if (mass.HasValue) c.mass = mass.Value;
                if (m.Capacity.HasValue) c.capacity = new OptionalInt(m.Capacity.Value);
                if (m.VisibleRounds.HasValue) c.visibleRounds = new OptionalInt(m.VisibleRounds.Value);
                switch (m.HideTemplate)
                {
                    case "body": c.hideTemplate = MagazineHide.Body; break;
                    case "all": c.hideTemplate = MagazineHide.All; break;
                    case "none": c.hideTemplate = MagazineHide.None; break;
                    case "list": c.hideTemplate = MagazineHide.Listed; break;
                    default: c.hideTemplate = MagazineHide.Auto; break;
                }
                c.hideTemplateNames = new List<string>(m.HideTemplateNames);
                c.follower = Node(m.Follower);
                if (m.Spring.HasValue) c.spring = new OptionalBool(m.Spring.Value);
                c.ownStack = m.Stack != null;
                c.stack = new StackSettings();
                if (m.Stack != null)
                {
                    var s = m.Stack;
                    Set(ref c.stack.spacing, s.Spacing);
                    Set(ref c.stack.straight, s.Straight);
                    if (s.Straighten) c.stack.curve = StackCurve.Straight;
                    else if (s.CurveRadius.HasValue)
                    {
                        c.stack.curve = StackCurve.Radius;
                        c.stack.curveRadius = s.CurveRadius.Value;
                    }
                    if (s.PerRoundPos != null) c.stack.perRoundPosition = new OptionalVector3(V3(s.PerRoundPos));
                    if (s.PerRoundRot != null) c.stack.perRoundRotation = new OptionalRotation(Q(s.PerRoundRot));
                    // a top round a package before format 9 set on the template's fit was ignored in the game: left out, so
                    // the magazine exported again looks as it did
                    bool topUsed = s.TopAnyFit || c.fit.Length > 0;
                    if (s.TopPos != null && topUsed) c.stack.topPosition = new OptionalVector3(V3(s.TopPos));
                    if (s.TopRot != null && topUsed) c.stack.topRotation = new OptionalRotation(Q(s.TopRot));
                    if (s.TopSteps != null) c.stack.topSteps = new List<float>(s.TopSteps);
                    if (s.Lean.HasValue) c.stack.lean = new OptionalFloat(s.Lean.Value);
                }
                c.colliders = Colliders(m.Colliders);
                c.calibers = m.Calibers != null ? new List<string>(m.Calibers) : new List<string>();
                c.inLoot = m.InLoot;
            }
            else if (it.Firearm != null)
            {
                var f = it.Firearm;
                var c = root.AddComponent<TubeKitFirearm>();
                c.template = f.Template ?? "";
                if (mass.HasValue) c.mass = mass.Value;
                switch (f.HideTemplate)
                {
                    case "bound": c.hideTemplate = FirearmHide.Bound; break;
                    case "list": c.hideTemplate = FirearmHide.Listed; break;
                    default: c.hideTemplate = FirearmHide.All; break;
                }
                c.hideTemplateNames = new List<string>(f.HideTemplateNames);
                c.colliders = Colliders(f.Colliders);
                Set(ref c.slideTravel, f.SlideTravel);
                Set(ref c.recoilFactor, f.RecoilFactor);
                Set(ref c.inaccuracyMOA, f.InaccuracyMOA);
                c.shotSoundFrom = f.ShotSoundFrom ?? "";
                c.keepTags = f.KeepTags;
                c.calibers = f.Calibers != null ? new List<string>(f.Calibers) : new List<string>();
                c.fits = f.Fits != null ? new List<string>(f.Fits) : new List<string>();
                // format 8: an empty list is no muzzle device
                c.noMuzzleDevice = f.MuzzleMounts != null && f.MuzzleMounts.Count == 0;
                c.muzzleMounts = f.MuzzleMounts != null ? new List<string>(f.MuzzleMounts) : new List<string>();
                Set(ref c.muzzleThreadLength, f.MuzzleThreadLength);
                // format 8: which hand works each control, As the template for one the package leaves out
                c.hands = new FirearmHands();
                if (f.Hands != null)
                    foreach (var kv in f.Hands) ControlHandsGui.Set(c.hands, kv.Key, ControlHandsGui.Of(kv.Value));

                // the reader allows one binding per node, and the component one per GameObject
                foreach (var p in f.Parts)
                {
                    var go = Node(p.Node);
                    if (go == null) continue;
                    var tp = go.AddComponent<TubeKitPart>();
                    if (p.Part != null)
                    {
                        tp.role = PartRole.ObjectName;
                        tp.objectName = p.Part;
                    }
                    else tp.role = PartRoleOf(p.Role);
                    tp.pivot = p.Pivot;
                    if (p.Motion != null && p.Part == null) SetMotion(tp, p.Motion);
                }
                foreach (var kv in f.Points)
                {
                    var go = Node(kv.Value);
                    if (go == null) continue;
                    var pt = go.AddComponent<TubeKitPoint>();
                    if (kv.Key.StartsWith(PackageReader.RailPoint, System.StringComparison.Ordinal))
                    {
                        pt.role = PointRole.Rail;
                        pt.railName = kv.Key.Substring(PackageReader.RailPoint.Length);
                    }
                    else if (PackageReader.ExtraForeGrip(kv.Key) > 0)
                    {
                        pt.role = PointRole.ForeGrip;
                        pt.hold = PackageReader.ExtraForeGrip(kv.Key);
                    }
                    else pt.role = PointRoleOf(kv.Key);
                }
                // format 4: each rail of the gun's own a Rail point with Own Rail on its node
                foreach (var r in f.Rails)
                {
                    var go = Node(r.Node);
                    if (go == null) continue;
                    var pt = go.AddComponent<TubeKitPoint>();
                    pt.role = PointRole.Rail;
                    pt.ownRail = true;
                    pt.railName = r.Name == r.Node ? "" : r.Name;
                    pt.railLength = r.Length;
                    pt.mountType = r.Type == PackageReader.Picatinny ? "" : r.Type;
                }
            }
        }

        /// <summary>format 10: TubeKit Melee on the root of a melee weapon, a TubeKit Blade on each blade's node, and its grip a TubeKit Point</summary>
        static void Melee(GameObject root, PkgItem it, Dictionary<string, GameObject> nodes)
        {
            var pm = it.Melee;
            if (pm == null) return;
            GameObject Node(string name) => name != null && nodes.TryGetValue(name, out var go) ? go : null;
            var c = root.AddComponent<TubeKitMelee>();
            c.template = pm.Template ?? "";
            c.colliders = Colliders(pm.Colliders);
            Set(ref c.bluntDamage, pm.BluntDamage);
            if (it.HasMass) c.mass = new OptionalFloat(it.Mass);
            foreach (var b in pm.Blades)
            {
                // a blade the package left on the template's frame has no node: the import cannot put it anywhere
                var go = Node(b.Node);
                if (go == null || go.GetComponent<TubeKitBlade>() != null) continue;
                var tb = go.AddComponent<TubeKitBlade>();
                tb.blade = b.Index;
                Set(ref tb.length, b.Length);
                Set(ref tb.width, b.Width);
                Set(ref tb.sharpness, b.Sharpness);
                tb.collidersFromThisNode = b.Colliders != null && b.Colliders == b.Node;
            }
            var grip = Node(pm.Grip);
            if (grip != null) grip.AddComponent<TubeKitPoint>().role = PointRole.MainGrip;
        }

        /// <summary>format 10: TubeKit Muzzle Device on the root, and its muzzle and the template's mounts TubeKit Points</summary>
        static void MuzzleDevice(GameObject root, PkgItem it, Dictionary<string, GameObject> nodes)
        {
            var pm = it.MuzzleDevice;
            if (pm == null) return;
            var c = root.AddComponent<TubeKitMuzzleDevice>();
            c.template = pm.Template ?? "";
            c.colliders = Colliders(pm.Colliders);
            if (it.HasMass) c.mass = new OptionalFloat(it.Mass);
            if (pm.Suppressed.HasValue) c.suppressed = new OptionalBool(pm.Suppressed.Value);
            Set(ref c.flashSuppression, pm.FlashSuppression);
            Set(ref c.smokeSuppression, pm.SmokeSuppression);
            Set(ref c.inaccuracy, pm.InaccuracyMOA);
            foreach (var kv in pm.Points)
            {
                if (kv.Value == null || !nodes.TryGetValue(kv.Value, out var go)) continue;
                var p = go.AddComponent<TubeKitPoint>();
                if (kv.Key == "muzzle") p.role = PointRole.Muzzle;
                else { p.role = PointRole.Rail; p.railName = kv.Key.Substring(PackageReader.RailPoint.Length); }
            }
        }

        /// <summary>format 7: TubeKit Gloves on the root of a glove, its maps the .f45t textures the import made</summary>
        static void Gloves(GameObject root, PkgItem it, ImportRun run)
        {
            var pg = it.Gloves;
            if (pg == null) return;
            var c = root.AddComponent<TubeKitGloves>();
            c.template = pg.Template ?? "";
            c.baseMap = run.TextureOf(pg.Base);
            c.normalMap = run.TextureOf(pg.Normal);
            c.packedMap = run.TextureOf(pg.Packed);
            if (pg.Color != null) c.tint = new OptionalColor(new Color(pg.Color[0], pg.Color[1], pg.Color[2], pg.Color[3]));
            if (pg.NormalScale.HasValue) c.normalStrength = new OptionalFloat(pg.NormalScale.Value);
            if (it.HasMass) c.mass = new OptionalFloat(it.Mass);
        }

        static List<GameObject> NodeList(List<string> names, System.Func<string, GameObject> node)
        {
            var list = new List<GameObject>();
            if (names == null) return list;
            foreach (var n in names)
            {
                var go = node(n);
                if (go != null) list.Add(go);
            }
            return list;
        }

        static void Set(ref OptionalFloat o, float? v)
        {
            if (v.HasValue) o = new OptionalFloat(v.Value);
        }

        static ColliderSource Colliders(string s) => s == "nodes" ? ColliderSource.Nodes : s == "template" ? ColliderSource.Template : ColliderSource.Auto;

        /// <summary>A part's own motion onto its TubeKit Part: each of the role's positions into its slot, in the package's order.</summary>
        static void SetMotion(TubeKitPart tp, PkgMotion m)
        {
            if (m.At == null) return;
            tp.ownMotion = true;
            tp.motionType = m.Type == "linear" ? PartMotionType.Linear : PartMotionType.Rotation;
            tp.motionAxis = m.Axis == "y" ? PartMotionAxis.Y : m.Axis == "z" ? PartMotionAxis.Z : PartMotionAxis.X;
            tp.motionAt = new float[TubeKitPart.MotionSlots];
            for (int k = 0; k < m.At.Length && k < TubeKitPart.MotionSlots; k++) tp.motionAt[k] = m.At[k];
        }

        static PartRole PartRoleOf(string role)
        {
            for (int k = 0; k < PackageReader.PartRoles.Length; k++)
                if (PackageReader.PartRoles[k] == role) return (PartRole)k;
            return PartRole.Frame;
        }

        static PointRole PointRoleOf(string name)
        {
            switch (name)
            {
                case "action": return PointRole.Action;
                case "mainGrip": return PointRole.MainGrip;
                case "foreGrip": return PointRole.ForeGrip;
                case "stock": return PointRole.Stock;
                case "well": return PointRole.Well;
                case PackageReader.WellEntryPoint: return PointRole.WellEntry;
                default: return PointRole.Muzzle;
            }
        }
    }
}
