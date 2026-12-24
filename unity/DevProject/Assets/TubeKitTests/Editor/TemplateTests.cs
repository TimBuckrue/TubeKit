// Rounds, magazines, and guns made from a template: the components and
// their defaults, the kind, the export into format 2, the editor's checks, the profile's definitions, and the import
// with its round trip on the package vectors and TubeKit's own test mod.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TubeKit.Backend;
using TubeKit.Unity.Editor;
using UnityEditor;
using UnityEngine;

namespace TubeKit.Unity.DevTests
{
    internal static class TemplateTests
    {
        // ------------------------------------------------------------------------------------------ items
        static Material Mat(string name, Color c) => Mats.Plain(name, c);

        /// <summary>A round of one capsule, on the game's 9 mm round.</summary>
        static GameObject Round(string id)
        {
            var root = Items.Root(id);
            root.AddComponent<TubeKitRound>().template = "Round_9x19mm_FMJ_115gr";
            Items.Prim(root, PrimitiveType.Capsule, "Cartridge", Mat("Brass_" + id, new Color(0.78f, 0.6f, 0.3f)),
                       new Vector3(0f, 0f, 0.0145f), Quaternion.Euler(90f, 0f, 0f), new Vector3(0.0099f, 0.0145f, 0.0099f));
            return root;
        }

        /// <summary>A magazine of one box, on the game's 17-round pistol magazine.</summary>
        static GameObject Magazine(string id)
        {
            var root = Items.Root(id);
            root.AddComponent<TubeKitMagazine>().template = "GPistol_9mm_17rd_Magazine";
            Items.Prim(root, PrimitiveType.Cube, "Body", Mat("Polymer_" + id, new Color(0.1f, 0.1f, 0.1f)),
                       new Vector3(0f, -0.031f, 0.001f), null, new Vector3(0.024f, 0.124f, 0.034f));
            return root;
        }

        /// <summary>A pistol on G17Gen3: a frame and a slide bound by role, and a muzzle point.</summary>
        static GameObject Pistol(string id)
        {
            var root = Items.Root(id);
            root.AddComponent<TubeKitFirearm>().template = "G17Gen3";
            var frame = Items.Prim(root, PrimitiveType.Cube, "Frame", Mat("Slate_" + id, new Color(0.2f, 0.22f, 0.26f)),
                                   new Vector3(0f, -0.035f, 0.085f), null, new Vector3(0.028f, 0.03f, 0.19f));
            Items.Box(frame, Vector3.zero, Vector3.one);
            frame.AddComponent<TubeKitPart>().role = PartRole.Frame;
            var slide = Items.Prim(root, PrimitiveType.Cube, "Slide", Mat("Orange_" + id, new Color(0.95f, 0.45f, 0.1f)),
                                   new Vector3(0f, 0.0082f, 0.092f), null, new Vector3(0.0255f, 0.035f, 0.184f));
            slide.AddComponent<TubeKitPart>().role = PartRole.Slide;
            Items.Child(root, "Muzzle", new Vector3(0f, 0.0115f, 0.18f)).AddComponent<TubeKitPoint>().role = PointRole.Muzzle;
            return root;
        }

        static PkgItem Built(GameObject root, ExportOptions options, out ExportResult r)
        {
            r = Exp.Build(options, root);
            Issues.NoErrors(r.Issues, "export of " + root.name);
            T.Need(r.Checked != null && r.Checked.Error == null, "the reader read the package: " + r.Checked?.Error + " " + Issues.Text(r.Issues));
            T.Empty(r.Checked.Skipped.Select(s => s.Key + ": " + s.Value), "items the reader skipped");
            string id = root.GetComponent<TubeKitItem>().id;
            var it = r.Checked.Items.FirstOrDefault(i => i.Id == id);
            T.Need(it != null, "the package has the item " + id);
            return it;
        }

        static PkgItem Built(GameObject root, out ExportResult r) => Built(root, new ExportOptions { Source = "TubeKit tests" }, out r);

        /// <summary>Validate finds the error, and Build does not pass the item.</summary>
        static Issue ExpectError(GameObject root, string what, params string[] phrases)
        {
            ExportCache.Bump();          // the tests change fields directly: no change event drops Validate's cached result
            var v = ItemExporter.Validate(root);
            T.Need(v != null, "Validate returned a list");
            var i = Issues.Expect(v, IssueLevel.Error, what + " (Validate)", phrases);
            var r = Exp.Build(root);
            T.False(r.Ok, what + ": Build does not pass it");
            Issues.Expect(r.Issues, IssueLevel.Error, what + " (Build)", phrases);
            return i;
        }

        /// <summary>The item's object in the written text, for what is left out.</summary>
        static string ItemJson(ExportResult r) => r.Build.ToJson();

        // ------------------------------------------------------------------------------------------ components
        [TkTest]
        static void ComponentDefaultsWriteNothing()
        {
            var round = Round("PlainRound");
            var it = Built(round, out var r);
            T.Equal("round", it.Kind, "kind");
            T.Equal("Round_9x19mm_FMJ_115gr", it.Round.Template, "template");
            T.Equal("template", it.Round.Caliber, "caliber");
            T.False(it.HasMass, "no mass: the template's");
            T.True(it.Round.LiveNodes == null && it.Round.SpentNodes == null, "no live or spent nodes");
            T.True(!it.Round.Projectiles.HasValue && !it.Round.Velocity.HasValue && !it.Round.VelocityScale.HasValue && !it.Round.PressureScale.HasValue
                   && !it.Round.RecoilScale.HasValue && !it.Round.Spread.HasValue && !it.Round.Inaccuracy.HasValue, "no numbers");
            T.True(it.Round.Projectile == null && !it.Round.InLoot, "the template's projectile, not in loot");
            T.True(it.Grab == null && it.Toggles.Count == 0 && it.Attachment == null, "no grab, toggles, or attachment");
            string json = ItemJson(r);
            T.True(json.Contains("\"round\": {\n        \"template\": \"Round_9x19mm_FMJ_115gr\"\n      }"), "the round object holds only its template: " + json);
            foreach (var key in new[] { "\"mass\"", "\"drag\"", "\"grab\"", "\"gravity\"", "\"angularDrag\"" })
                T.False(json.Contains(key), "the text has no " + key);
            T.Equal(2, r.Checked.Version, "version");
            T.Equal(1, r.Checked.MinReader, "minReader");
            T.Empty(r.Issues.Where(i => i.Level == IssueLevel.Warning).Select(i => i.Message), "warnings");

            var mag = Magazine("PlainMag");
            var m = Built(mag, out var rm).Magazine;
            T.True(m.Fit == "template" && !m.Capacity.HasValue && !m.VisibleRounds.HasValue && m.HideTemplate == null && m.Follower == null
                   && !m.Spring.HasValue && m.Stack == null && m.Colliders == null && m.Calibers == null && !m.InLoot, "the magazine writes only its template");
            T.True(ItemJson(rm).Contains("\"magazine\": {\n        \"template\": \"GPistol_9mm_17rd_Magazine\"\n      }"), "the magazine object holds only its template");

            var gun = Items.Root("PlainGun");
            gun.AddComponent<TubeKitFirearm>().template = "M4A1";
            Items.Child(gun, "Marker");
            var g = Built(gun, out var rg).Firearm;
            T.True(g.Parts.Count == 0 && g.HideTemplate == "all" && g.Colliders == null && g.Points.Count == 0 && !g.SlideTravel.HasValue
                   && !g.RecoilFactor.HasValue && !g.InaccuracyMOA.HasValue && g.ShotSoundFrom == null && !g.KeepTags && g.Calibers == null && g.Fits == null,
                   "the gun writes only its template");
            T.True(ItemJson(rg).Contains("\"firearm\": {\n        \"template\": \"M4A1\"\n      }"), "the gun object holds only its template");
        }

        [TkTest]
        static void KindFollowsTheComponent()
        {
            T.Equal("magazine", Built(Magazine("KindMag"), out _).Kind, "a TubeKit Magazine makes a magazine");
            T.Equal(TemplateModel.FirearmKind, Built(Pistol("KindGun"), out _).Kind, "a TubeKit Firearm makes a firearm_from_template");

            var two = Round("TwoKinds");
            two.AddComponent<TubeKitMagazine>().template = "GPistol_9mm_17rd_Magazine";
            var i = ExpectError(two, "two kinds on one root", "one kind");
            Issues.ContextIs(i, two, "two kinds");

            // RequireComponent adds a TubeKit Item to a child with a kind's component: the item-in-an-item error says it
            var child = Round("KindBelow");
            var nested = Items.Child(child, "Nested");
            nested.AddComponent<TubeKitMagazine>();
            T.NotNull(nested.GetComponent<TubeKitItem>(), "a kind's component brings its TubeKit Item");
            ExpectError(child, "a kind's component below the root", "TubeKit Item of its own", "only on the item's root");

            var att = Round("RoundAttachment");
            att.GetComponent<TubeKitItem>().kind = ItemKind.Attachment;
            ExportCache.Bump();
            var v = ItemExporter.Validate(att);
            Issues.NoErrors(v, "a round with Kind Attachment");
            Issues.Expect(v, IssueLevel.Warning, "Kind Attachment is not used", "Kind");
        }

        [TkTest]
        static void ThingsATemplateKindDoesNotUseAreLeftOut()
        {
            var root = Round("Extras");
            var t = root.AddComponent<TubeKitToggle>();
            t.toggleName = "Light";
            var body = Items.Find(root, "Cartridge");
            body.AddComponent<TubeKitShowWhen>().toggleName = "Light";
            Items.Grab(body, "Grip", "Laser_Nstar");
            var item = root.GetComponent<TubeKitItem>();
            item.drag = 3f;
            item.gravity = false;
            item.mass = -1f;          // not read: the round's own Mass is off
            var it = Built(root, out var r);
            T.True(it.Toggles.Count == 0 && it.Grab == null, "no toggles and no grab");
            T.True(it.Nodes.All(n => n.ShowWhen == null), "no show when");
            T.True(it.Drag == 0f && it.Gravity, "TubeKit Item's physics values are not written");
            Issues.Expect(r.Issues, IssueLevel.Warning, "the toggle", "TubeKit Toggle");
            Issues.Expect(r.Issues, IssueLevel.Warning, "the show when", "Show When");
            Issues.Expect(r.Issues, IssueLevel.Warning, "the grab point", "grab point");
            T.False(r.Issues.Any(i => i.Message.StartsWith("The game's check:", StringComparison.Ordinal)), "the reader warns about nothing: " + Issues.Text(r.Issues));
        }

        // ------------------------------------------------------------------------------------------ export
        [TkTest]
        static void RoundEveryField()
        {
            var root = Round("FullRound");
            var c = root.GetComponent<TubeKitRound>();
            var spent = Items.Prim(root, PrimitiveType.Cylinder, "Spent", Mat("Brass2", new Color(0.7f, 0.55f, 0.3f)), new Vector3(0f, 0f, 0.01f), Quaternion.Euler(90f, 0f, 0f), new Vector3(0.0099f, 0.01f, 0.0099f));
            var bullet = Items.Prim(root, PrimitiveType.Sphere, "Bullet", Mat("Copper", new Color(0.8f, 0.4f, 0.25f)), new Vector3(0f, 0f, 0.03f), Quaternion.Euler(0f, 0f, 45f), new Vector3(0.009f, 0.009f, 0.012f));
            c.mass = new OptionalFloat(0.0124f);
            c.liveNodes = new List<GameObject> { Items.Find(root, "Cartridge"), bullet };
            c.spentNodes = new List<GameObject> { spent };
            c.projectiles = new OptionalInt(1);
            c.velocityScale = new OptionalFloat(1.1f);
            c.pressureScale = new OptionalFloat(1.15f);
            c.recoilScale = new OptionalFloat(1.2f);
            c.spread = new OptionalFloat(0.5f);
            c.inaccuracy = new OptionalFloat(-0.5f);
            c.ownProjectile = true;
            c.projectile.mass = new OptionalFloat(0.0081f);
            c.projectile.diameter = new OptionalFloat(0.009f);
            c.projectile.length = new OptionalFloat(0.0155f);
            c.projectile.damageScale = new OptionalFloat(1.1f);
            c.inLoot = true;
            var it = Built(root, out _);
            var pr = it.Round;
            T.True(it.HasMass, "the mass is written");
            T.Near(0.0124f, it.Mass, 1e-7f, "mass");
            T.Equal("Cartridge,Bullet", string.Join(",", pr.LiveNodes), "live nodes in the list's order");
            T.Equal("Spent", string.Join(",", pr.SpentNodes), "spent nodes");
            T.Equal(1, pr.Projectiles ?? -1, "projectiles");
            T.Near(1.1f, pr.VelocityScale ?? 0f, 1e-6f, "velocity scale");
            T.False(pr.Velocity.HasValue, "no velocity");
            T.Near(1.15f, pr.PressureScale ?? 0f, 1e-6f, "pressure scale");
            T.Near(1.2f, pr.RecoilScale ?? 0f, 1e-6f, "recoil scale");
            T.Near(0.5f, pr.Spread ?? 0f, 1e-6f, "spread");
            T.Near(-0.5f, pr.Inaccuracy ?? 0f, 1e-6f, "inaccuracy, below 0");
            T.Need(pr.Projectile != null, "a projectile of its own");
            T.Near(0.0081f, pr.Projectile.Mass ?? 0f, 1e-7f, "projectile mass");
            T.Near(0.009f, pr.Projectile.Diameter ?? 0f, 1e-7f, "projectile diameter");
            T.Near(0.0155f, pr.Projectile.Length ?? 0f, 1e-7f, "projectile length");
            T.Near(1.1f, pr.Projectile.DamageScale ?? 0f, 1e-6f, "damage scale");
            T.False(pr.Projectile.DragScale.HasValue, "drag scale left off");
            T.True(pr.InLoot, "in loot");
            // node transforms are written as they are: the game bakes them
            var b = Exp.Node(it, "Bullet");
            T.Near(Exp.V(new Vector3(0f, 0f, 0.03f)), b.Pos, 1e-6f, "the bullet's position");
            Exp.NearRot(Exp.Q(Quaternion.Euler(0f, 0f, 45f)), b.Rot, 1e-5f, "the bullet's rotation");
            T.Near(Exp.V(new Vector3(0.009f, 0.009f, 0.012f)), b.Scale, 1e-6f, "the bullet's scale");
            T.Equal("sphere", b.Primitive, "a primitive");

            var both = Round("BothVelocities");
            both.GetComponent<TubeKitRound>().velocity = new OptionalFloat(380f);
            both.GetComponent<TubeKitRound>().velocityScale = new OptionalFloat(1.1f);
            ExpectError(both, "velocity and velocity scale", "not both");
            var v = Round("Velocity").GetComponent<TubeKitRound>();
            v.velocity = new OptionalFloat(380.5f);
            T.Near(380.5f, Built(v.gameObject, out _).Round.Velocity ?? 0f, 1e-4f, "velocity alone");
        }

        [TkTest]
        static void MagazineEveryField()
        {
            var root = Magazine("FullMag");
            var c = root.GetComponent<TubeKitMagazine>();
            var follower = Items.Prim(Items.Find(root, "Body"), PrimitiveType.Cube, "Follower", Mat("Steel", Color.gray), new Vector3(0f, 0.4f, 0f), null, new Vector3(0.8f, 0.05f, 0.8f));
            Items.Box(Items.Find(root, "Body"), Vector3.zero, Vector3.one);
            c.mass = new OptionalFloat(0.09f);
            c.capacity = new OptionalInt(33);
            c.visibleRounds = new OptionalInt(3);
            c.hideTemplate = MagazineHide.Listed;
            c.hideTemplateNames = new List<string> { "Body_LOD0", "Body_LOD1" };
            c.follower = follower;
            c.spring = new OptionalBool(false);
            c.ownStack = true;
            c.stack.spacing = new OptionalFloat(0.0095f);
            c.stack.straight = new OptionalFloat(0.05f);
            c.stack.curve = StackCurve.Radius;
            c.stack.curveRadius = 0.4f;
            c.stack.perRoundPosition = new OptionalVector3(new Vector3(0f, 0f, 0.0005f));
            c.stack.perRoundRotation = new OptionalRotation(Quaternion.Euler(1f, 0f, 0f));
            c.colliders = ColliderSource.Nodes;
            c.calibers = new List<string> { "template", "RoundType_9x19mmParabellum" };
            c.inLoot = true;
            var it = Built(root, out _);
            var m = it.Magazine;
            T.Near(0.09f, it.Mass, 1e-7f, "mass");
            T.Equal(33, m.Capacity ?? 0, "capacity");
            T.Equal(3, m.VisibleRounds ?? 0, "visible rounds");
            T.Equal("list", m.HideTemplate, "hide a list");
            T.Equal("Body_LOD0,Body_LOD1", string.Join(",", m.HideTemplateNames), "hidden names");
            T.Equal("Follower", m.Follower, "follower");
            T.Equal(false, m.Spring ?? true, "spring");
            T.Need(m.Stack != null, "a stack");
            T.Near(0.0095f, m.Stack.Spacing ?? 0f, 1e-7f, "spacing");
            T.Near(0.05f, m.Stack.Straight ?? 0f, 1e-7f, "straight");
            T.Near(0.4f, m.Stack.CurveRadius ?? 0f, 1e-6f, "curve radius");
            T.Near(new[] { 0f, 0f, 0.0005f }, m.Stack.PerRoundPos, 1e-7f, "per round position");
            Exp.NearRot(Exp.Q(Quaternion.Euler(1f, 0f, 0f)), m.Stack.PerRoundRot, 1e-5f, "per round rotation");
            T.Equal("nodes", m.Colliders, "colliders");
            T.Equal("template,RoundType_9x19mmParabellum", string.Join(",", m.Calibers), "calibers");
            T.True(m.InLoot, "in loot");

            c.stack.curve = StackCurve.Straight;
            T.True(Built(root, out _).Magazine.Stack.Straighten, "a straight stack writes curveRadius null");

            c.capacity = new OptionalInt(2);
            ExpectError(root, "more visible rounds than the capacity", "Visible Rounds");
            c.capacity = new OptionalInt(0);
            ExpectError(root, "a capacity of 0", "Capacity");
            c.capacity = new OptionalInt(33);
            var stranger = new GameObject("Stranger");
            c.follower = stranger;
            var i = ExpectError(root, "a follower outside the item", "follower");
            Issues.ContextIs(i, root, "the follower's problem selects the magazine");
            c.follower = follower;
            c.calibers = new List<string> { "a caliber" };
            ExpectError(root, "a caliber that is no ID", "Calibers");
        }

        [TkTest]
        static void FirearmEveryField()
        {
            var root = Pistol("FullGun");
            var c = root.GetComponent<TubeKitFirearm>();
            var barrel = Items.Prim(root, PrimitiveType.Cylinder, "Barrel", Mat("Steel2", Color.gray), new Vector3(0f, 0.03f, 0.01f), Quaternion.Euler(90f, 0f, 0f), new Vector3(0.01f, 0.05f, 0.01f));
            var bp = barrel.AddComponent<TubeKitPart>();
            bp.role = PartRole.ObjectName;
            bp.objectName = "G17Gen3_Barrel";
            Items.Child(root, "Chamber", new Vector3(0f, 0.03f, -0.03f)).AddComponent<TubeKitPoint>().role = PointRole.Action;
            var grip = Items.Child(root, "Grip", new Vector3(0f, -0.05f, -0.06f), Quaternion.Euler(20f, 0f, 0f));
            grip.AddComponent<TubeKitPoint>().role = PointRole.MainGrip;
            grip.AddComponent<TubeKitPoint>().role = PointRole.Stock;        // two points on one node
            var rail = Items.Child(root, "UnderRail", new Vector3(0f, -0.01f, 0.06f)).AddComponent<TubeKitPoint>();
            rail.role = PointRole.Rail;
            rail.railName = "Rail_Under";
            Items.Child(root, "Port").AddComponent<TubeKitPoint>().role = PointRole.Ejection;    // a node role, kept
            c.mass = new OptionalFloat(0.7f);
            c.hideTemplate = FirearmHide.Bound;
            c.colliders = ColliderSource.Nodes;
            c.slideTravel = new OptionalFloat(0.028f);
            c.recoilFactor = new OptionalFloat(1.1f);
            c.inaccuracyMOA = new OptionalFloat(2.5f);
            c.shotSoundFrom = "G17Gen3";
            c.keepTags = true;
            c.calibers = new List<string> { "template", "extref://footlong.base/RoundType/Test" };
            c.fits = new List<string> { "template", "RC_Magazine_GPistol_9mm_FullSize" };
            var it = Built(root, out _);
            var f = it.Firearm;
            T.Equal("frame>Frame,slide>Slide,G17Gen3_Barrel>Barrel", string.Join(",", f.Parts.Select(p => (p.Role ?? p.Part) + ">" + p.Node)), "the parts in the nodes' order");
            T.True(f.Parts[2].Role == null && f.Parts[0].Part == null, "a part has a role or an object name");
            T.Equal("bound", f.HideTemplate, "hide the bound parts");
            T.Equal("nodes", f.Colliders, "colliders");
            string points = string.Join(",", f.Points.OrderBy(kv => kv.Key, StringComparer.Ordinal).Select(kv => kv.Key + ">" + kv.Value));
            T.Equal("action>Chamber,mainGrip>Grip,muzzle>Muzzle,rail:Rail_Under>UnderRail,stock>Grip", points, "the points");
            T.Equal("ejection", Exp.Node(it, "Port").Role, "Ejection on a gun stays the node's role");
            T.Equal(null, Exp.Node(it, "Muzzle").Role, "Muzzle on a gun is a point, not a node role");
            T.Near(0.028f, f.SlideTravel ?? 0f, 1e-7f, "slide travel");
            T.Near(1.1f, f.RecoilFactor ?? 0f, 1e-6f, "recoil factor");
            T.Near(2.5f, f.InaccuracyMOA ?? 0f, 1e-6f, "inaccuracy");
            T.Equal("G17Gen3", f.ShotSoundFrom, "shot sound");
            T.True(f.KeepTags, "keep tags");
            T.Equal("template,extref://footlong.base/RoundType/Test", string.Join(",", f.Calibers), "calibers");
            T.Equal("template,RC_Magazine_GPistol_9mm_FullSize", string.Join(",", f.Fits), "fits");
            T.Near(0.7f, it.Mass, 1e-6f, "mass");
            // the gun's root is the template's root: the nodes are written in its frame, as they are
            T.Near(Exp.V(new Vector3(0f, 0.0082f, 0.092f)), Exp.Node(it, "Slide").Pos, 1e-6f, "the slide's place in the gun's frame");
        }

        /// <summary>Format 4: a magazine's Top Steps and a gun's rails of its own (Own Rail on a Rail point).</summary>
        [TkTest]
        static void TopStepsAndOwnRails()
        {
            var gun = Pistol("RailGun");
            var under = Items.Child(gun, "UnderRail", new Vector3(0f, -0.02f, 0.06f), Quaternion.Euler(0f, 0f, 180f)).AddComponent<TubeKitPoint>();
            under.role = PointRole.Rail;
            under.ownRail = true;
            under.railLength = 0.04f;
            var top = Items.Child(gun, "TopRail", new Vector3(0f, 0.05f, 0f)).AddComponent<TubeKitPoint>();
            top.role = PointRole.Rail;
            top.ownRail = true;
            top.railName = "Rail_Top";
            top.railLength = 0f;
            top.mountType = "extref://footlong.base/1913Rail";
            Items.Child(gun, "Well", new Vector3(0f, -0.03f, 0.04f), Quaternion.Euler(15f, 0f, 0f)).AddComponent<TubeKitPoint>().role = PointRole.Well;
            Items.Child(gun, "WellMouth", new Vector3(0f, -0.13f, 0.013f)).AddComponent<TubeKitPoint>().role = PointRole.WellEntry;
            var f = Built(gun, out var rg).Firearm;
            T.Equal("WellMouth", f.Points.TryGetValue(PackageReader.WellEntryPoint, out var we) ? we : null, "the well's entry point");
            T.Equal("UnderRail@UnderRail 0.04 extref://footlong.base/1913Rail;Rail_Top@TopRail 0 extref://footlong.base/1913Rail",
                    string.Join(";", f.Rails.Select(r => r.Name + "@" + r.Node + " " + r.Length.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) + " " + r.Type)),
                    "the rails of its own: name, node, length, type");
            T.False(f.Points.Keys.Any(k => k.StartsWith(PackageReader.RailPoint, StringComparison.Ordinal)), "a rail of its own is no rail point");
            T.Equal(4, rg.Checked.Version, "with rails of its own, version 4");
            T.Equal(1, rg.Checked.MinReader, "minReader stays 1");
            top.railName = "UnderRail";
            ExpectError(gun, "two rails of one name", "rail named UnderRail");
            top.railName = "Rail_Top";
            top.mountType = "1913Rail";
            ExpectError(gun, "a mount type that is no full content ID", "Mount Type");
            top.mountType = "";
            top.railLength = -0.01f;
            ExpectError(gun, "a negative length", "Rail Length");

            var mag = Magazine("SteppedMag");
            var c = mag.GetComponent<TubeKitMagazine>();
            c.ownStack = true;
            c.stack.curve = StackCurve.Straight;
            c.stack.topSteps = new List<float> { 0.002f, 0.002f, 0.0035f };
            var m = Built(mag, out var rm).Magazine;
            T.Near(new[] { 0.002f, 0.002f, 0.0035f }, m.Stack.TopSteps, 1e-7f, "the top steps");
            T.Equal(4, rm.Checked.Version, "with top steps, version 4");
            var stepsProfile = ScriptableObject.CreateInstance<TubeKitModProfile>();
            stepsProfile.tubeKitVersion = "0.9.0";
            var r4 = Exp.Build(new ExportOptions { Profile = stepsProfile }, mag);
            var old4 = Issues.Expect(r4.Issues, IssueLevel.Warning, "format 4 with TubeKit Version 0.9.0", "Top Steps, rails of a gun's own, or a well entry, which need TubeKit " + ItemExporter.FormatFourVersion);
            T.Equal("tubeKitVersion", old4?.Path, "it is about the profile's TubeKit Version");
            stepsProfile.tubeKitVersion = ItemExporter.FormatFourVersion;
            T.Equal(null, Issues.Find(Exp.Build(new ExportOptions { Profile = stepsProfile }, mag).Issues, IssueLevel.Warning, "TubeKit Version"), "no warning at " + ItemExporter.FormatFourVersion);
            UnityEngine.Object.DestroyImmediate(stepsProfile);
            c.stack.topSteps = new List<float> { 0.002f, 0f };
            ExpectError(mag, "a top step of 0", "Top Steps line 2");
            c.capacity = new OptionalInt(2);
            c.stack.topSteps = new List<float> { 0.002f, 0.002f };
            ExpectError(mag, "more top steps than rounds under the top one", "Top Steps", "rounds below the top one");

            // a well entry and nothing else of format 4: version 4, and the profile's TubeKit Version warned about
            var entryGun = Pistol("EntryOnlyGun");
            Items.Child(entryGun, "Well", new Vector3(0f, -0.03f, 0.04f), Quaternion.Euler(15f, 0f, 0f)).AddComponent<TubeKitPoint>().role = PointRole.Well;
            Items.Child(entryGun, "WellMouth", new Vector3(0f, -0.13f, 0.013f)).AddComponent<TubeKitPoint>().role = PointRole.WellEntry;
            var fe = Built(entryGun, out var re).Firearm;
            T.Equal(0, fe.Rails.Count, "no rail of its own");
            T.Equal(4, re.Checked.Version, "with a well entry alone, version 4");
            var entryProfile = ScriptableObject.CreateInstance<TubeKitModProfile>();
            entryProfile.tubeKitVersion = "0.9.0";
            Issues.Expect(Exp.Build(new ExportOptions { Profile = entryProfile }, entryGun).Issues, IssueLevel.Warning, "a well entry with TubeKit Version 0.9.0", "Top Steps, rails of a gun's own, or a well entry, which need TubeKit " + ItemExporter.FormatFourVersion);
            UnityEngine.Object.DestroyImmediate(entryProfile);
        }

        [TkTest]
        static void VersionOnlyWhenNeeded()
        {
            var prop = Items.SimpleProp("JustAProp");
            var rp = Exp.Build(prop);
            T.Need(rp.Ok && rp.Checked != null, "a prop builds");
            T.Equal(1, rp.Checked.Version, "a package of props is version 1");
            T.Equal(1, rp.Checked.MinReader, "and minReader 1");
            T.False(rp.Build.ToJson().Contains("definitions"), "no definitions in the text");

            var r = Exp.Build(Items.SimpleProp("WithRound"), Round("RoundBeside"));
            T.Need(r.Ok, "a prop and a round build: " + Issues.Text(r.Issues));
            T.Equal(2, r.Checked.Version, "with a round, version 2");
            T.Equal(1, r.Checked.MinReader, "minReader stays 1");

            var defs = new List<TubeKitDefinition> { new TubeKitDefinition { kind = DefinitionKind.Caliber, id = "Long9", displayName = "9x21 Test", template = "RoundType_9x19mmParabellum" } };
            var rd = Exp.Build(new ExportOptions { Definitions = defs }, Items.SimpleProp("WithDefs"));
            T.Need(rd.Ok, "a prop with definitions builds: " + Issues.Text(rd.Issues));
            T.Equal(2, rd.Checked.Version, "with definitions, version 2");
            T.Equal(2, rd.Checked.MinReader, "and minReader 2");
        }

        // ------------------------------------------------------------------------------------------ checks
        [TkTest]
        static void RoundChecks()
        {
            var empty = Items.Root("NothingDrawn");
            empty.AddComponent<TubeKitRound>().template = "Round_9x19mm_FMJ_115gr";
            Items.Child(empty, "Marker");
            ExpectError(empty, "a round with no drawn node", "draws nothing");

            var noTemplate = Round("NoRoundTemplate");
            noTemplate.GetComponent<TubeKitRound>().template = " ";
            var i = ExpectError(noTemplate, "a round with no template", "no template");
            Issues.ContextIs(i, noTemplate, "no template");

            var r = Round("ListedTwice");
            var c = r.GetComponent<TubeKitRound>();
            var cart = Items.Find(r, "Cartridge");
            c.liveNodes = new List<GameObject> { cart };
            c.spentNodes = new List<GameObject> { cart };
            ExpectError(r, "a node live and spent", "both Live Nodes and Spent Nodes");
            c.liveNodes.Clear();
            ExpectError(r, "the live round draws nothing", "live round draws nothing");
            c.spentNodes.Clear();
            var marker = Items.Child(r, "Marker");
            c.liveNodes = new List<GameObject> { marker };
            ExpectError(r, "a live node that draws nothing", "draws nothing");
            c.liveNodes = new List<GameObject> { cart, cart };
            ExpectError(r, "a live node twice", "twice");
            c.liveNodes = new List<GameObject> { null };
            ExpectError(r, "an empty line", "empty");
            c.liveNodes.Clear();

            c.velocityScale = new OptionalFloat(0f);
            ExpectError(r, "a velocity scale of 0", "Velocity Scale");
            c.velocityScale = default;
            c.projectiles = new OptionalInt(-1);
            ExpectError(r, "projectiles below 0", "Projectiles");
            c.projectiles = default;
            c.ownProjectile = true;
            c.projectile.mass = new OptionalFloat(0f);
            ExpectError(r, "a projectile mass of 0", "projectile's Mass");
            c.ownProjectile = false;
            c.mass = new OptionalFloat(0f);
            ExpectError(r, "a round mass of 0", "Mass");
            c.mass = default;

            // a mesh of two submeshes: a round's node draws one
            var two = new Mesh { name = "TwoParts" };
            two.vertices = new[] { Vector3.zero, Vector3.right, Vector3.up, Vector3.forward };
            two.subMeshCount = 2;
            two.SetTriangles(new[] { 0, 1, 2 }, 0);
            two.SetTriangles(new[] { 0, 2, 3 }, 1);
            var tp = Items.Child(r, "TwoPart");
            Items.Draw(tp, two, Mat("A", Color.white), Mat("B", Color.white));
            ExpectError(r, "a node of a mesh of two submeshes", "submeshes");
        }

        [TkTest]
        static void FirearmChecks()
        {
            var noTemplate = Pistol("NoGunTemplate");
            noTemplate.GetComponent<TubeKitFirearm>().template = "";
            ExpectError(noTemplate, "a gun with no template", "no template");

            var onRoot = Pistol("PartOnRoot");
            onRoot.AddComponent<TubeKitPart>();
            var i = ExpectError(onRoot, "a part on the root", "root has a TubeKit Part");
            Issues.ContextIs(i, onRoot, "the part on the root");

            var sameRole = Pistol("SameRole");
            Items.Find(sameRole, "Frame").GetComponent<TubeKitPart>().role = PartRole.Slide;
            i = ExpectError(sameRole, "two nodes bound to the slide", "both bound to the slide");
            Issues.ContextIs(i, Items.Find(sameRole, "Slide"), "the later binding");

            var nested = Pistol("Nested");
            var slide = Items.Find(nested, "Slide");
            var under = Items.Prim(slide, PrimitiveType.Cube, "Ejector", Mat("E", Color.white), Vector3.zero, null, Vector3.one * 0.2f);
            under.AddComponent<TubeKitPart>().role = PartRole.Extractor;
            i = ExpectError(nested, "a part under another part", "move it twice");
            Issues.ContextIs(i, under, "the inner part");

            var twice = Pistol("PointTwice");
            Items.Child(twice, "Muzzle2").AddComponent<TubeKitPoint>().role = PointRole.Muzzle;
            i = ExpectError(twice, "the muzzle point twice", "both the muzzle point");
            Issues.ContextIs(i, Items.Find(twice, "Muzzle2"), "the later point");

            var railless = Pistol("RailNoName");
            Items.Child(railless, "Rail").AddComponent<TubeKitPoint>().role = PointRole.Rail;
            ExpectError(railless, "a rail point with no name", "Rail Name");

            var byName = Pistol("EmptyObjectName");
            Items.Find(byName, "Frame").GetComponent<TubeKitPart>().role = PartRole.ObjectName;
            ExpectError(byName, "an empty object name", "Object Name");

            // not in a profile: Validate cannot know the definitions, and Build has none
            var fits = Pistol("BadFit");
            fits.GetComponent<TubeKitFirearm>().fits = new List<string> { "own:Nowhere" };
            ExportCache.Bump();
            Issues.NoErrors(ItemExporter.Validate(fits), "Validate of an item no profile lists does not check own:<ID>");
            var rf = Exp.Build(fits);
            T.False(rf.Ok, "Build does not pass a fit the definitions do not have");
            var nowhere = Issues.Expect(rf.Issues, IssueLevel.Error, "a fit of the mod's own that the definitions do not have", "own:Nowhere");
            // the item is in no profile: the line says so, not to add a fit to a profile it is not in
            T.True(nowhere.Message.Contains("no profile lists the gun"), "the line says no profile lists the gun: " + nowhere.Message);
            T.False(nowhere.Message.Contains("of the profile's definitions"), "and not that the profile lacks the fit");
            T.True(nowhere.Fix == null, "and offers no fix");
            var lone = Round("LoneRound");
            lone.GetComponent<TubeKitRound>().caliber = "own:Nowhere";
            var lr = Exp.Build(lone);
            var loneLine = Issues.Expect(lr.Issues, IssueLevel.Error, "a caliber of the mod's own on a round in no profile", "own:Nowhere");
            T.True(loneLine.Message.Contains("no profile lists the round") && !loneLine.Message.Contains("Add a caliber"), "a round's caliber in no profile says so: " + loneLine.Message);

            // a gun's points and parts on another kind
            var prop = Items.SimpleProp("PropWithGunBits");
            Items.Child(prop, "Grip").AddComponent<TubeKitPoint>().role = PointRole.MainGrip;
            ExpectError(prop, "a gun's point on a prop", "gun's point");
            var prop2 = Items.SimpleProp("PropWithPart");
            Items.Find(prop2, "Body").AddComponent<TubeKitPart>();
            ExpectError(prop2, "a part on a prop", "only for a gun");
            // a muzzle on a prop is still the node role of format 1
            var prop3 = Items.SimpleProp("PropWithMuzzle");
            Items.Child(prop3, "Front").AddComponent<TubeKitPoint>().role = PointRole.Muzzle;
            T.Equal("muzzle", Exp.Node(Built(prop3, out _), "Front").Role, "a prop's muzzle is a node role");
        }

        // ------------------------------------------------------------------------------------------ guns of every action
        /// <summary>A gun on a template of another kind of action, its parts bound by the roles named, one box each.</summary>
        static GameObject ManualGun(string id, string template, params PartRole[] roles)
        {
            var root = Items.Root(id);
            root.AddComponent<TubeKitFirearm>().template = template;
            float z = 0f;
            foreach (var role in roles)
            {
                var part = Items.Prim(root, PrimitiveType.Cube, role.ToString(), Mat(role + "_" + id, Color.gray), new Vector3(0f, 0.02f, z), null, Vector3.one * 0.02f);
                part.AddComponent<TubeKitPart>().role = role;
                z += 0.05f;
            }
            Items.Child(root, "Muzzle", new Vector3(0f, 0.03f, 0.6f)).AddComponent<TubeKitPoint>().role = PointRole.Muzzle;
            return root;
        }

        [TkTest]
        static void GunsOfEveryActionExport()
        {
            var cases = new[]
            {
                (ManualGun("BoltGun", "M24A1", PartRole.Bolt, PartRole.BoltHandle, PartRole.Trigger, PartRole.Safety), "bolt,boltHandle,trigger,safety"),
                (ManualGun("BreakGun", "ThrowbackSingleShotgun_12Gauge", PartRole.Barrel, PartRole.Latch, PartRole.Ejector, PartRole.Hammer), "barrel,latch,ejector,hammer"),
                (ManualGun("BlockGun", "RollingBlockRifle8x50", PartRole.BreechBlock, PartRole.Ejector, PartRole.Hammer), "breechBlock,ejector,hammer"),
                (ManualGun("WheelGun", "PythonRevolver", PartRole.Cylinder, PartRole.Crane, PartRole.Latch, PartRole.Ejector, PartRole.Trigger), "cylinder,crane,latch,ejector,trigger"),
                (ManualGun("PumpGun", "Model37", PartRole.Slide, PartRole.Bolt), "slide,bolt"),
            };
            foreach (var (root, roles) in cases)
            {
                var it = Built(root, out var r);
                T.Equal(roles, string.Join(",", it.Firearm.Parts.Select(p => p.Role)), root.name + ": every role is written by its package name");
                T.Empty(r.Checked.Warnings.Where(w => w.Contains("unknown")), root.name + ": the reader knows every role");
                T.Equal(2, r.Checked.Version, root.name + ": format 2, as any gun");
            }

            // the parts the action places take no pivot, with a button that turns it off
            var pivot = ManualGun("PivotCylinder", "PythonRevolver", PartRole.Cylinder);
            var cp = Items.Find(pivot, "Cylinder").GetComponent<TubeKitPart>();
            cp.pivot = true;
            var pr = Exp.Build(pivot);
            Issues.NoErrors(pr.Issues, "a cylinder with Pivot on");
            var pi = Issues.Expect(pr.Issues, IssueLevel.Warning, "Pivot on the cylinder", "the Action point places the cylinder");
            T.Equal("Turn Pivot off", pi?.FixLabel, "the fix's button");
            pi.Fix();
            T.False(cp.pivot, "the fix turns Pivot off");
            ExportCache.Bump();
            T.False(Exp.Build(pivot).Issues.Any(i => i.Message.Contains("places the cylinder")), "no warning after the fix");
            T.True(TemplatePlaces.PlacedByAction(PartRole.BreechBlock) && TemplatePlaces.PlacedByAction(PartRole.Crane) && !TemplatePlaces.PlacedByAction(PartRole.Latch),
                   "the inspector hides Pivot for the block, the cylinder, and the crane, not for a latch");

            // the enum's order is the package's: each role's number is its index in the reader's list
            foreach (PartRole role in Enum.GetValues(typeof(PartRole)))
                if (role != PartRole.ObjectName)
                {
                    string n = role.ToString();
                    T.Equal(char.ToLowerInvariant(n[0]) + n.Substring(1), PackageReader.PartRoles[(int)role], "the role " + role + " is the reader's");
                }
        }

        /// <summary>A gun on a manual action in a profile that names an older TubeKit: a warning with a button that sets the version.</summary>
        [TkTest]
        static void GunsOfEveryActionNeedTheirTubeKit()
        {
            string folder = Ctx.Assets("ManualMod");
            var gun = Items.SavePrefab(ManualGun("OldTkRevolver", "PythonRevolver", PartRole.Cylinder), folder);
            var profile = ScriptableObject.CreateInstance<TubeKitModProfile>();
            profile.tubeKitVersion = "0.9.0";
            profile.items.Add(gun);
            AssetDatabase.CreateAsset(profile, folder + "/Profile.asset");
            AssetDatabase.SaveAssets();
            var r = Exp.Build(new ExportOptions { Profile = profile }, gun);
            Issues.NoErrors(r.Issues, "the mod builds");
            var w = Issues.Expect(r.Issues, IssueLevel.Warning, "an older TubeKit than a manual action needs", "does not load itself");
            T.Equal("tubeKitVersion", w?.Path, "it is about the profile's TubeKit Version");
            T.Equal("Set TubeKit Version to " + ItemExporter.ActionsVersion, w?.FixLabel, "the fix's button");
            w.Fix();
            T.Equal(ItemExporter.ActionsVersion, profile.tubeKitVersion, "the fix sets the version");
            var again = Exp.Build(new ExportOptions { Profile = profile }, gun);
            T.False(again.Issues.Any(i => i.Message.Contains("does not load itself")), "no warning at the version");

            // a self-loading gun with the roles it always had: no warning
            var pistol = Items.SavePrefab(Pistol("NewTkPistol"), folder);
            profile.tubeKitVersion = "0.9.0";
            profile.items.Clear();
            profile.items.Add(pistol);
            var p = Exp.Build(new ExportOptions { Profile = profile }, pistol);
            T.False(p.Issues.Any(i => i.Message.Contains("does not load itself")), "a pistol needs no newer TubeKit");
        }

        // ------------------------------------------------------------------------------------------ definitions
        static TubeKitModProfile SavedProfile(out GameObject round, out GameObject mag, out GameObject gun)
        {
            string folder = Ctx.Assets("Mod");
            round = Round("OwnRound");
            round.GetComponent<TubeKitRound>().caliber = "own:Long9";
            mag = Magazine("OwnMag");
            mag.GetComponent<TubeKitMagazine>().fit = "own:Long9Fit";
            mag.GetComponent<TubeKitMagazine>().calibers = new List<string> { "own:Long9" };
            gun = Pistol("OwnPistol");
            gun.GetComponent<TubeKitFirearm>().calibers = new List<string> { "own:Long9" };
            gun.GetComponent<TubeKitFirearm>().fits = new List<string> { "own:Long9Fit" };
            var profile = ScriptableObject.CreateInstance<TubeKitModProfile>();
            profile.tubeKitVersion = "1.0.0";
            profile.definitions.Add(new TubeKitDefinition { kind = DefinitionKind.Caliber, id = "Long9", displayName = "9x21 Test", template = "RoundType_9x19mmParabellum" });
            profile.definitions.Add(new TubeKitDefinition { kind = DefinitionKind.MagazineFit, id = "Long9Fit", displayName = "9x21 Test Magazine", template = "RC_Magazine_GPistol_9mm_FullSize", contentId = "extref://tubekit.tests/Fit/Long9Fit" });
            round = Items.SavePrefab(round, folder);
            mag = Items.SavePrefab(mag, folder);
            gun = Items.SavePrefab(gun, folder);
            profile.items.AddRange(new[] { round, mag, gun });
            AssetDatabase.CreateAsset(profile, folder + "/Profile.asset");
            AssetDatabase.SaveAssets();
            return profile;
        }

        [TkTest]
        static void DefinitionsFromTheProfile()
        {
            var profile = SavedProfile(out var round, out var mag, out var gun);
            ExportCache.Bump();
            Issues.NoErrors(ItemExporter.Validate(round), "the round sees the profile's caliber");
            Issues.NoErrors(ItemExporter.Validate(mag), "the magazine sees the profile's fit");
            var r = Exp.Build(new ExportOptions { Profile = profile }, round, mag, gun);
            Issues.NoErrors(r.Issues, "the mod builds");
            T.Need(r.Checked != null && r.Checked.Error == null, "the reader reads it: " + r.Checked?.Error);
            T.Equal(2, r.Checked.MinReader, "minReader 2 with definitions");
            T.Equal("caliber:Long9,magazineFit:Long9Fit", string.Join(",", r.Checked.Definitions.Select(d => d.Kind + ":" + d.Id)), "the definitions in the profile's order");
            T.Equal("extref://tubekit.tests/Fit/Long9Fit", r.Checked.Definitions[1].ContentId, "a kept content ID");
            T.Equal("own:Long9", r.Checked.Items.First(i => i.Id == "OwnRound").Round.Caliber, "the round's caliber");
            T.Empty(r.Issues.Where(i => i.Level == IssueLevel.Warning).Select(i => i.Message), "no warnings");

            // without the option, the profile that lists the items is found
            var found = Exp.Build(new ExportOptions(), round, mag, gun);
            Issues.NoErrors(found.Issues, "the profile is found by its items");
            T.Equal(2, found.Checked?.Definitions.Count ?? 0, "its definitions are used");

            // a caliber the profile does not have
            var c = round.GetComponent<TubeKitRound>();
            c.caliber = "own:Long10";
            ExportCache.Bump();
            var v = ItemExporter.Validate(round);
            var i = Issues.Expect(v, IssueLevel.Error, "a caliber the profile does not have", "own:Long10");
            Issues.ContextIs(i, round, "the round");
            T.True(i.Message.Contains("of the profile's definitions"), "a round in a profile: the profile has no such caliber");
            c.caliber = "own:Long9";

            // an unused definition: the reader's sentence, once, on the profile
            profile.definitions.Add(new TubeKitDefinition { kind = DefinitionKind.Caliber, id = "Spare", displayName = "Spare", template = "RoundType_9x19mmParabellum" });
            var ru = Exp.Build(new ExportOptions { Profile = profile }, round, mag, gun);
            var unused = ru.Issues.Where(x => x.Level == IssueLevel.Warning && x.Message.Contains("Spare")).ToList();
            T.Equal(2, unused.Count, "two warnings for an unused caliber: no round and no gun (" + Issues.Text(unused) + ")");
            T.True(unused.All(x => x.Context == profile && x.Path == "definitions"), "they select the profile's definitions");
            T.True(unused.Any(x => x.Message == "No round of the package has the caliber Spare, so nothing in the game could use it."), "the reader's sentence");
            T.False(ru.Issues.Any(x => x.Message.StartsWith("The game's check: definitions", StringComparison.Ordinal)), "not said twice");

            // a definition the reader would refuse
            profile.definitions.Add(new TubeKitDefinition { kind = DefinitionKind.Caliber, id = "Long9", displayName = "Again", template = "RoundType_9x19mmParabellum" });
            profile.definitions.Add(new TubeKitDefinition { kind = DefinitionKind.MagazineFit, id = "No Spaces", displayName = "", template = "" });
            var rb = Exp.Build(new ExportOptions { Profile = profile }, round, mag, gun);
            T.False(rb.Ok, "bad definitions stop the build");
            Issues.Expect(rb.Issues, IssueLevel.Error, "the same ID twice", "More than one definition has the ID Long9");
            Issues.Expect(rb.Issues, IssueLevel.Error, "an ID with a space", "letters, digits, and underscores");
            Issues.Expect(rb.Issues, IssueLevel.Error, "no display name", "no display name");
            Issues.Expect(rb.Issues, IssueLevel.Error, "no template", "no template");
            T.True(rb.Issues.Where(x => x.Path == "definitions").All(x => x.Context == profile), "each selects the profile");

            // an older TubeKit than the kinds need
            profile.definitions.RemoveRange(2, profile.definitions.Count - 2);
            profile.tubeKitVersion = "0.9.0";
            var ro = Exp.Build(new ExportOptions { Profile = profile }, round);
            var old = Issues.Expect(ro.Issues, IssueLevel.Warning, "TubeKit Version below " + ItemExporter.TemplateKindsVersion, "TubeKit Version");
            T.Equal("tubeKitVersion", old?.Path, "it is about the profile's TubeKit Version");
        }

        // ------------------------------------------------------------------------------------------ import
        static string Repo(params string[] parts)
        {
            var all = new List<string> { Ctx.ProjectFolder, "..", ".." };
            all.AddRange(parts);
            return Path.GetFullPath(Path.Combine(all.ToArray()));
        }

        static readonly string[] Vectors = { "ok_round_full", "ok_magazine_full", "ok_firearm_full", "ok_all_kinds", "ok_hub", "ok_hub_fields_alone" };

        static IEnumerable<KeyValuePair<string, string>> Packages()
        {
            foreach (var v in Vectors) yield return new KeyValuePair<string, string>(v, Repo("tests", "items", "vectors", v));
            yield return new KeyValuePair<string, string>("test_mod", Repo("tests", "templates", "mod", "items"));
            yield return new KeyValuePair<string, string>("test_mod_own", Repo("tests", "templates", "mod", "items", "own"));
            yield return new KeyValuePair<string, string>("test_mod_actions", Repo("tests", "templates", "mod", "items", "actions"));
            yield return new KeyValuePair<string, string>("test_mod_hub", Repo("tests", "hub", "mod", "items"));
        }

        [TkTest]
        static void RoundTripOfVectorsAndTestMod()
        {
            var report = new List<string>();
            foreach (var kv in Packages())
            {
                if (!T.True(File.Exists(Path.Combine(kv.Value, "items.json")), kv.Key + ": the package is at " + kv.Value)) continue;
                var doc = Exp.ReadFolder(kv.Value);
                var diffs = PackageImporter.RoundTripDiff(kv.Value, Ctx.AssetDir + "/" + kv.Key);
                T.Need(diffs != null, kv.Key + ": RoundTripDiff returned a list");
                report.Add(kv.Key + ": " + doc.Items.Count + " items, " + (diffs.Count == 0 ? "the same" : diffs.Count + " differences"));
                report.AddRange(diffs.Select(d => "  " + d));
                T.Empty(diffs, kv.Key + ": differences between the package and the export of its import");
            }
            File.WriteAllLines(Path.Combine(Ctx.OutDir, "roundtrip_templates.txt"), report.ToArray());
        }

        [TkTest]
        static void ImportMakesTheComponents()
        {
            string pkg = Repo("tests", "items", "vectors", "ok_all_kinds");
            var profile = ScriptableObject.CreateInstance<TubeKitModProfile>();
            AssetDatabase.CreateAsset(profile, Ctx.AssetDir + "/Profile.asset");
            var r = PackageImporter.Import(pkg, Ctx.AssetDir + "/Imported", new ImportOptions { AddTo = profile });
            T.Need(r != null && r.Ok, "the import: " + Issues.Text(r?.Issues));
            GameObject P(string id) => r.Prefabs.FirstOrDefault(p => p != null && p.GetComponent<TubeKitItem>().id == id);

            T.Equal("caliber:Test9,magazineFit:TestFit", string.Join(",", r.Definitions.Select(d => (d.kind == DefinitionKind.Caliber ? "caliber" : "magazineFit") + ":" + d.id)), "the result's definitions");
            T.Equal(2, profile.definitions.Count, "the profile gets the definitions");
            T.Equal("extref://tubekit.tests/Caliber/Test9", profile.definitions[0].contentId, "with the content ID");

            var round = T.Need(P("OwnHot9"), "the round's prefab").GetComponent<TubeKitRound>();
            T.Need(round, "the round has a TubeKit Round");
            T.Equal(ItemKind.Prop, round.GetComponent<TubeKitItem>().kind, "TubeKit Item's Kind stays Prop");
            T.Equal("own:Test9", round.caliber, "caliber");
            T.Equal("Case,Bullet", string.Join(",", round.liveNodes.Select(g => g.name)), "live nodes by reference");
            T.True(round.liveNodes.All(g => g.transform.IsChildOf(round.transform)), "they are the prefab's own children");
            T.True(round.velocity.set && Mathf.Abs(round.velocity.value - 380.5f) < 1e-3f, "velocity");
            T.False(round.velocityScale.set, "velocity scale off");
            T.False(round.ownProjectile, "projectile null: the template's");
            T.True(round.mass.set, "the mass the package gives");

            var mag = T.Need(P("OwnMag"), "the magazine's prefab").GetComponent<TubeKitMagazine>();
            T.Need(mag, "the magazine has a TubeKit Magazine");
            T.Equal(MagazineHide.Listed, mag.hideTemplate, "hide a list");
            T.True(mag.follower == null, "follower null: the template's");
            T.True(mag.spring.set && mag.spring.value, "spring true");
            T.True(mag.ownStack && mag.stack.curve == StackCurve.Straight, "a straight stack");
            T.Equal(ColliderSource.Template, mag.colliders, "the template's colliders");

            var gunGo = T.Need(P("OwnPistol"), "the gun's prefab");
            var gun = gunGo.GetComponent<TubeKitFirearm>();
            T.Need(gun, "the gun has a TubeKit Firearm");
            T.Equal(FirearmHide.Bound, gun.hideTemplate, "hide the bound parts");
            var parts = Items.Below(gunGo).Where(g => g.GetComponent<TubeKitPart>() != null)
                             .Select(g => g.name + ":" + g.GetComponent<TubeKitPart>().role + (g.GetComponent<TubeKitPart>().role == PartRole.ObjectName ? "=" + g.GetComponent<TubeKitPart>().objectName : ""));
            T.Equal("Frame:Frame,Slide:Slide,Barrel:ObjectName=G17Gen3_Barrel,Muzzle:Trigger", string.Join(",", parts), "the parts on their nodes");
            var points = Items.Below(gunGo).SelectMany(g => g.GetComponents<TubeKitPoint>().Select(p => g.name + ":" + p.role + (p.role == PointRole.Rail ? "=" + p.railName : "")));
            T.Equal("Grip:ForeGrip,UnderRail:Rail=Rail_Top", string.Join(",", points), "the points on their nodes");
            T.Equal("own:Test9,template", string.Join(",", gun.calibers), "calibers");
            T.Equal("own:TestFit", string.Join(",", gun.fits), "fits");

            // and the profile builds the same items with its own definitions
            var b = Exp.Build(new ExportOptions { Profile = profile }, P("OwnHot9"), P("OwnMag"), P("OwnPistol"));
            Issues.NoErrors(b.Issues, "the imported items build from the profile");
        }

        [TkTest]
        static void GunNodeRoleMuzzleIsLeftOut()
        {
            string pkg = Ctx.Disk("pkg");
            File.WriteAllText(Path.Combine(pkg, "items.json"),
                "{\"format\":\"tubekit.items\",\"version\":2,\"items\":[{\"id\":\"G\",\"kind\":\"firearm_from_template\",\"name\":\"G\"," +
                "\"nodes\":[{\"name\":\"Front\",\"role\":\"muzzle\"},{\"name\":\"Tip\"}],\"firearm\":{\"template\":\"G17Gen3\",\"points\":{\"muzzle\":\"Tip\"}}}]}");
            var r = PackageImporter.Import(pkg, Ctx.AssetDir + "/Imported", new ImportOptions());
            T.Need(r != null && r.Ok && r.Prefabs.Count == 1, "the import: " + Issues.Text(r?.Issues));
            Issues.Expect(r.Issues, IssueLevel.Warning, "the node role muzzle on a gun", "role muzzle");
            var front = Items.Find(r.Prefabs[0], "Front");
            T.True(front != null && front.GetComponent<TubeKitPoint>() == null, "Front gets no point");
            var tip = Items.Find(r.Prefabs[0], "Tip");
            T.True(tip != null && tip.GetComponent<TubeKitPoint>() != null && tip.GetComponent<TubeKitPoint>().role == PointRole.Muzzle, "Tip is the muzzle point");
            var it = Built(r.Prefabs[0], out _);
            T.Equal("Tip", it.Firearm.Points.TryGetValue("muzzle", out var n) ? n : null, "the export's muzzle");
        }

        [TkTest]
        static void WellPoint()
        {
            var gun = Pistol("WellGun");
            var well = Items.Child(gun, "Well", new Vector3(0f, -0.04f, -0.02f), Quaternion.Euler(-80f, 0f, 0f));
            well.AddComponent<TubeKitPoint>().role = PointRole.Well;
            var it = Built(gun, out var r);
            T.Equal("Well", it.Firearm.Points.TryGetValue("well", out var n) ? n : null, "the well point");
            T.False(r.Issues.Any(i => i.Message.Contains("unknown")), "the reader knows the point: " + Issues.Text(r.Issues));

            var twice = Pistol("WellTwice");
            Items.Child(twice, "WellA").AddComponent<TubeKitPoint>().role = PointRole.Well;
            Items.Child(twice, "WellB").AddComponent<TubeKitPoint>().role = PointRole.Well;
            var i2 = ExpectError(twice, "the well point twice", "both the well point");
            Issues.ContextIs(i2, Items.Find(twice, "WellB"), "the later point");

            var prop = Items.SimpleProp("PropWithWell");
            Items.Child(prop, "Well").AddComponent<TubeKitPoint>().role = PointRole.Well;
            ExpectError(prop, "a well point on a prop", "gun's point");

            // import and the round trip
            string pkg = Ctx.Disk("pkg");
            var e = ItemExporter.Export(new[] { gun }, pkg, new ExportOptions { Source = "TubeKit tests" });
            T.Need(e != null && e.Ok, "export: " + Issues.Text(e?.Issues));
            var imp = PackageImporter.Import(pkg, Ctx.AssetDir + "/Imported", new ImportOptions());
            T.Need(imp != null && imp.Ok && imp.Prefabs.Count == 1, "import: " + Issues.Text(imp?.Issues));
            var w = Items.Find(imp.Prefabs[0], "Well");
            T.True(w != null && w.GetComponents<TubeKitPoint>().Any(p => p.role == PointRole.Well), "the imported node has the Well point");
            T.Empty(PackageImporter.RoundTripDiff(pkg, Ctx.AssetDir + "/Again"), "round trip with the well point");
        }

        [TkTest]
        static void LeanPastTwentyNeedsTheNewerTubeKit()
        {
            var mag = Magazine("WideLeanMag");
            var c = mag.GetComponent<TubeKitMagazine>();
            c.ownStack = true;
            c.stack.lean = new OptionalFloat(30f);
            var it = Built(mag, out var r);
            T.True(it.Magazine.Stack.Lean.HasValue && Mathf.Abs(it.Magazine.Stack.Lean.Value - 30f) < 1e-6f, "a lean of 30 is written and read back");
            T.Equal(9, r.Checked.Version, "format 9 still");
            var profile = ScriptableObject.CreateInstance<TubeKitModProfile>();
            try
            {
                profile.tubeKitVersion = ItemExporter.MaterialsVersion;
                var w = Issues.Expect(Exp.Build(new ExportOptions { Profile = profile }, mag).Issues, IssueLevel.Warning, "a lean past 20 on TubeKit " + ItemExporter.MaterialsVersion,
                                      "The magazine WideLeanMag leans its stack more than 20 degrees, which needs TubeKit " + ItemExporter.WideLeanVersion + " or newer.");
                T.Equal("Set TubeKit Version to " + ItemExporter.WideLeanVersion, w?.FixLabel, "the fix's button");
                T.Equal(ItemExporter.WideLeanVersionText("WideLeanMag"), w?.Message, "word for word");
                w?.Fix();
                T.Equal(ItemExporter.WideLeanVersion, profile.tubeKitVersion, "the fix sets the version");
                T.Equal(null, Issues.Find(Exp.Build(new ExportOptions { Profile = profile }, mag).Issues, IssueLevel.Warning, "TubeKit Version"), "no warning at " + ItemExporter.WideLeanVersion);

                // a lean within 20 asks for 1.2.0 only
                c.stack.lean = new OptionalFloat(20f);
                profile.tubeKitVersion = ItemExporter.MaterialsVersion;
                ExportCache.Bump();
                T.Equal(null, Issues.Find(Exp.Build(new ExportOptions { Profile = profile }, mag).Issues, IssueLevel.Warning, "TubeKit Version"), "a lean of 20 needs " + ItemExporter.MaterialsVersion + " only");
                profile.tubeKitVersion = "1.1.0";
                Issues.Expect(Exp.Build(new ExportOptions { Profile = profile }, mag).Issues, IssueLevel.Warning, "a lean of 20 on TubeKit 1.1.0", "leans its stack, which needs TubeKit " + ItemExporter.MaterialsVersion);

                // past 45: an error
                c.stack.lean = new OptionalFloat(46f);
                ExportCache.Bump();
                Issues.Expect(ItemExporter.Validate(mag), IssueLevel.Error, "a lean past 45", ItemPass.LeanRange);
            }
            finally { UnityEngine.Object.DestroyImmediate(profile); }
        }

        [TkTest]
        static void StackTop()
        {
            var defs = new List<TubeKitDefinition> { new TubeKitDefinition { kind = DefinitionKind.MagazineFit, id = "TopFit", displayName = "Top Fit", template = "RC_Magazine_GPistol_9mm_FullSize" } };
            var options = new ExportOptions { Source = "TubeKit tests", Definitions = defs };
            var mag = Magazine("TopMag");
            var c = mag.GetComponent<TubeKitMagazine>();
            c.fit = "own:TopFit";
            c.ownStack = true;
            var it0 = Built(mag, options, out var r0);
            T.True(it0.Magazine.Stack.TopPos == null && it0.Magazine.Stack.TopRot == null, "off: no top");
            T.False(r0.Build.ToJson().Contains("\"top\""), "off: top is not written");

            c.stack.topPosition = new OptionalVector3(new Vector3(0f, -0.005f, 0.012f));
            c.stack.topRotation = new OptionalRotation(Quaternion.Euler(-8f, 0f, 0f));
            var it = Built(mag, options, out var r);
            T.Near(new[] { 0f, -0.005f, 0.012f }, it.Magazine.Stack.TopPos, 1e-7f, "top position");
            Exp.NearRot(Exp.Q(Quaternion.Euler(-8f, 0f, 0f)), it.Magazine.Stack.TopRot, 1e-5f, "top rotation");
            T.False(r.Issues.Any(i => i.Level == IssueLevel.Warning && i.Message.Contains("top round")), "no warning on a fit of its own");

            T.False(ItemJson(r).Contains("\"version\": 9,"), "a top round on a fit of its own needs no format 9");

            // the template's fit: used from format 9, so no warning, and the package is version 9
            c.fit = "";
            ExportCache.Bump();
            var v = ItemExporter.Validate(mag);
            Issues.NoErrors(v, "top on the template's fit is no error");
            T.False(v.Any(i => i.Level == IssueLevel.Warning && i.Message.Contains("keeps the template's top round")), "no warning: " + Issues.Text(v));
            var itTpl = Built(mag, options, out var rb);
            T.False(rb.Issues.Any(i => i.Level == IssueLevel.Warning && i.Message.Contains("keeps the template's top round")), "no warning on the build: " + Issues.Text(rb.Issues));
            T.True(ItemJson(rb).Contains("\"version\": 9,"), "a top round on the template's fit writes version 9");
            T.Near(new[] { 0f, -0.005f, 0.012f }, itTpl.Magazine.Stack.TopPos, 1e-7f, "top position on the template's fit");
            T.True(itTpl.Magazine.Stack.TopAnyFit, "the reader uses it on the template's fit");

            // the lean: written from -20 to 20 degrees, an error past them, version 9 on a fit of its own too
            c.fit = "own:TopFit";
            c.stack.lean = new OptionalFloat(6f);
            var itLean = Built(mag, options, out var rl);
            T.True(itLean.Magazine.Stack.Lean.HasValue && Mathf.Abs(itLean.Magazine.Stack.Lean.Value - 6f) < 1e-6f, "lean written and read back");
            T.True(ItemJson(rl).Contains("\"lean\": 6"), "the text has the lean");
            T.True(ItemJson(rl).Contains("\"version\": 9,"), "a lean writes version 9");
            c.stack.lean = new OptionalFloat(46f);
            ExportCache.Bump();
            var vl = ItemExporter.Validate(mag);
            Issues.Expect(vl, IssueLevel.Error, "a lean past 45 degrees", ItemPass.LeanRange);
            c.stack.lean = new OptionalFloat(0f);
            var itZero = Built(mag, options, out _);
            T.False(itZero.Magazine.Stack.Lean.HasValue, "a lean of 0 is not written");
            c.stack.lean = new OptionalFloat(-4f);
            ExportCache.Bump();

            // import and the round trip, with the fit of its own
            c.fit = "own:TopFit";
            string pkg = Ctx.Disk("pkg");
            var e = ItemExporter.Export(new[] { mag }, pkg, options);
            T.Need(e != null && e.Ok, "export: " + Issues.Text(e?.Issues));
            var imp = PackageImporter.Import(pkg, Ctx.AssetDir + "/Imported", new ImportOptions());
            T.Need(imp != null && imp.Ok && imp.Prefabs.Count == 1, "import: " + Issues.Text(imp?.Issues));
            var ic = imp.Prefabs[0].GetComponent<TubeKitMagazine>();
            T.True(ic.ownStack && ic.stack.topPosition.set && ic.stack.topRotation.set, "the imported stack has its top");
            T.True(Vector3.Distance(ic.stack.topPosition.value, new Vector3(0f, -0.005f, 0.012f)) < 1e-6f, "top position imported");
            T.True(ic.stack.lean.set && Mathf.Abs(ic.stack.lean.value + 4f) < 1e-6f, "lean imported");
            T.Empty(PackageImporter.RoundTripDiff(pkg, Ctx.AssetDir + "/Again"), "round trip with the top round and the lean");
        }

        [TkTest]
        static void PartPivot()
        {
            // off by default: nothing written
            var plain = Pistol("PivotOff");
            var f0 = Built(plain, out var r0).Firearm;
            T.True(f0.Parts.All(p => !p.Pivot), "no part has pivot by default");
            T.False(ItemJson(r0).Contains("\"pivot\""), "pivot is not written when off");

            // on: written, read back, no warning on a part the Action point does not place
            var gun = Pistol("PivotOn");
            var trigger = Items.Prim(gun, PrimitiveType.Cube, "Trigger", Mat("T", Color.gray), new Vector3(0f, -0.02f, 0.04f), null, Vector3.one * 0.01f);
            var tp = trigger.AddComponent<TubeKitPart>();
            tp.role = PartRole.Trigger;
            tp.pivot = true;
            var f = Built(gun, out var r).Firearm;
            var part = f.Parts.FirstOrDefault(p => p.Node == "Trigger");
            T.Need(part != null, "the trigger is bound");
            T.True(part.Pivot, "pivot is written and read back");
            T.True(f.Parts.Where(p => p.Node != "Trigger").All(p => !p.Pivot), "only the trigger has it");
            T.True(ItemJson(r).Contains("\"pivot\": true"), "the text has pivot true");
            T.False(r.Issues.Any(i => i.Level == IssueLevel.Warning && i.Message.Contains("Pivot")), "no warning for a trigger: " + Issues.Text(r.Issues));

            // on the slide: a warning, and the item still builds
            var slide = Pistol("PivotSlide");
            var sp = Items.Find(slide, "Slide").GetComponent<TubeKitPart>();
            sp.pivot = true;
            ExportCache.Bump();
            var v = ItemExporter.Validate(slide);
            Issues.NoErrors(v, "pivot on the slide is no error");
            var w = Issues.Expect(v, IssueLevel.Warning, "pivot on the slide", "Action point places the slide");
            Issues.ContextIs(w, Items.Find(slide, "Slide"), "the slide's part");
            var rb = Exp.Build(slide);
            T.True(rb.Ok, "it builds");
            T.True(rb.Checked.Items[0].Firearm.Parts.First(p => p.Node == "Slide").Pivot, "pivot is still written, as the author set it");
            T.Equal(1, rb.Issues.Count(i => i.Level == IssueLevel.Warning && (i.Message.Contains("Pivot") || i.Message.Contains(".pivot"))), "the warning is said once: " + Issues.Text(rb.Issues));

            // import keeps it, and the round trip holds
            string pkg = Ctx.Disk("pkg");
            var e = ItemExporter.Export(new[] { gun }, pkg, new ExportOptions { Source = "TubeKit tests" });
            T.Need(e != null && e.Ok, "export: " + Issues.Text(e?.Issues));
            var imp = PackageImporter.Import(pkg, Ctx.AssetDir + "/Imported", new ImportOptions());
            T.Need(imp != null && imp.Ok && imp.Prefabs.Count == 1, "import: " + Issues.Text(imp?.Issues));
            var it = Items.Find(imp.Prefabs[0], "Trigger");
            T.True(it != null && it.GetComponent<TubeKitPart>() != null && it.GetComponent<TubeKitPart>().pivot, "the imported trigger has Pivot on");
            T.True(Items.Below(imp.Prefabs[0]).Where(g => g.name != "Trigger" && g.GetComponent<TubeKitPart>() != null).All(g => !g.GetComponent<TubeKitPart>().pivot), "the other parts have it off");
            var diffs = PackageImporter.RoundTripDiff(pkg, Ctx.AssetDir + "/Again");
            T.Empty(diffs, "round trip with pivot");
        }
    }
}
