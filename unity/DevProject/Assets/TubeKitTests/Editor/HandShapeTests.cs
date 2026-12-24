// Hand shapes on a prefab (docs\ITEM_PACKAGE.md, "Hand shapes"): TubeKit Hand
// Shapes and its helpers, the export into format 3, the checks with the object they select, the checks a hand sheet
// adds, and the import with its round trip on the package vector and TubeKit's own hands test mod.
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
    internal static class HandShapeTests
    {
        static Quaternion Bend(float degrees) => Quaternion.AngleAxis(degrees, Vector3.forward);

        /// <summary>A cube with a grab point named Grip that copies the juice glass's hold.</summary>
        static GameObject Prop(string id, out TubeKitGrabPoint grip)
        {
            var root = Items.SimpleProp(id);
            grip = Items.Grab(Items.Find(root, "Body"), "Grip", "LootItem_JuiceGlass");
            return root;
        }

        /// <summary>A pistol on G17Gen3: a frame and a slide bound by role.</summary>
        static GameObject Pistol(string id)
        {
            var root = Items.Root(id);
            root.AddComponent<TubeKitFirearm>().template = "G17Gen3";
            var frame = Items.Prim(root, PrimitiveType.Cube, "Frame", Mats.Plain("Slate_" + id, new Color(0.2f, 0.22f, 0.26f)),
                                   new Vector3(0f, -0.035f, 0.085f), null, new Vector3(0.028f, 0.03f, 0.19f));
            Items.Box(frame, Vector3.zero, Vector3.one);
            frame.AddComponent<TubeKitPart>().role = PartRole.Frame;
            var slide = Items.Prim(root, PrimitiveType.Cube, "Slide", Mats.Plain("Orange_" + id, new Color(0.95f, 0.45f, 0.1f)),
                                   new Vector3(0f, 0.0082f, 0.092f), null, new Vector3(0.0255f, 0.035f, 0.184f));
            slide.AddComponent<TubeKitPart>().role = PartRole.Slide;
            return root;
        }

        /// <summary>A child of the root that holds the hand shapes of one of the template's grab points.</summary>
        static TubeKitHandShapes Holder(GameObject root, string grabPoint)
        {
            var c = Items.Child(root, "Hands " + grabPoint.Replace('/', ' ')).AddComponent<TubeKitHandShapes>();
            c.grabPoint = grabPoint;
            return c;
        }

        static Issue ExpectError(GameObject root, string what, params string[] phrases)
        {
            ExportCache.Bump();          // the tests change fields directly: no change event drops Validate's cached result
            var v = ItemExporter.Validate(root);
            T.Need(v != null, "Validate returned a list");
            var i = Issues.Expect(v, IssueLevel.Error, what + " (Validate)", phrases);
            var r = Exp.Build(root);
            T.False(r.Ok, what + ": Build does not pass it");
            return i;
        }

        static List<Issue> HandWarnings(IEnumerable<Issue> list) =>
            list.Where(i => i.Level == IssueLevel.Warning && (i.Message.Contains("has no grab point") || i.Message.Contains("has no state"))).ToList();

        static string Repo(params string[] parts)
        {
            var all = new List<string> { Ctx.ProjectFolder, "..", ".." };
            all.AddRange(parts);
            return Path.GetFullPath(Path.Combine(all.ToArray()));
        }

        // ------------------------------------------------------------------------------------------ the component
        [TkTest]
        static void ComponentHelpers()
        {
            var go = new GameObject("Holder");
            var c = go.AddComponent<TubeKitHandShapes>();
            T.Equal("", c.grabPoint, "Grip starts empty");
            T.False(c.NamesTemplatePoint, "empty names no template point");
            T.Equal(0, c.shapes.Count, "no shapes");

            var trigger = c.FindOrAdd("TRIGGER_PRESS");
            var main = c.FindOrAdd(HandShape.Main);
            T.True(c.shapes[0] == main && c.shapes[1] == trigger, "the main shape is kept first");
            T.True(c.FindOrAdd("TRIGGER_PRESS") == trigger, "FindOrAdd finds the shape it has");
            T.True(c.Find("SAFETY") == null, "Find gives null for a shape it has not");
            T.False(main.left.given || main.right.given, "a new shape gives neither hand");
            T.Equal(HandBase.Game, main.right.baseShape, "base Game");
            T.True(main.right.wristTurn == Quaternion.identity && main.right.wristMove == Vector3.zero, "the wrist where the base has it");

            c.SetJoint(HandShape.Main, false, "index2", Bend(10f));
            T.True(main.right.given, "setting a joint gives the hand");
            T.True(Quaternion.Angle(c.GetJoint(HandShape.Main, false, "index2"), Bend(10f)) < 1e-3f, "GetJoint reads it back");
            T.True(c.GetJoint(HandShape.Main, false, "index3") == Quaternion.identity, "a joint not changed is identity");
            T.True(c.GetJoint("NOPE", true, "index2") == Quaternion.identity, "a shape it has not is identity");
            c.SetJoint(HandShape.Main, false, "index2", Bend(20f));
            T.Equal(1, main.right.joints.Count, "setting a joint again changes it");
            T.True(main.right.TryGetJoint("index2", out var q) && Quaternion.Angle(q, Bend(20f)) < 1e-3f, "TryGetJoint");
            T.True(main.right.RemoveJoint("index2") && !main.right.RemoveJoint("index2"), "RemoveJoint once");

            main.right.SetWrist(new Vector3(0f, 0.004f, 0f), Bend(5f));
            main.right.baseShape = HandBase.Rest;
            main.left.CopyFrom(main.right);
            main.right.joints.Add(new HandJointChange("thumb2", Bend(3f)));
            T.True(main.left.given && main.left.baseShape == HandBase.Rest && main.left.joints.Count == 0, "CopyFrom copies the values, not the list");
            c.ClearHand(HandShape.Main, false);
            T.True(!main.right.given && main.right.baseShape == HandBase.Game && main.right.joints.Count == 0
                   && main.right.wristMove == Vector3.zero && main.right.wristTurn == Quaternion.identity, "ClearHand clears it");
            T.True(c.shapes.Contains(main), "ClearHand keeps the shape");
            T.True(c.Remove("TRIGGER_PRESS") && c.Find("TRIGGER_PRESS") == null, "Remove");
            T.True(c.Hand("SAFETY", true) == c.Find("SAFETY").left, "Hand adds the shape and gives its hand");
            UnityEngine.Object.DestroyImmediate(go);
        }

        // ------------------------------------------------------------------------------------------ the export
        [TkTest]
        static void PropExport()
        {
            var root = Prop("ShapedProp", out var grip);
            var c = grip.gameObject.AddComponent<TubeKitHandShapes>();
            var main = c.FindOrAdd(HandShape.Main);
            main.right.SetJoint("middle2", Bend(-8f));
            main.right.SetJoint("index2", Bend(12f));
            main.right.SetJoint("ring2", Quaternion.identity);                   // no change: left out
            main.right.SetWrist(new Vector3(0f, 0.004f, -0.002f), Quaternion.AngleAxis(5f, Vector3.right));
            main.left.given = true;
            main.left.baseShape = HandBase.Rest;
            main.left.SetJoint("thumb2", Quaternion.AngleAxis(15f, Vector3.up));
            c.FindOrAdd("TRIGGER_PRESS").right.SetJoint("index3", Bend(20f));
            c.FindOrAdd("SAFETY").left.given = true;                             // keeps the game's state: written
            var empty = c.FindOrAdd("EMPTY");                                     // no hand given: not written
            empty.right.given = false;

            var it = Exp.One(root, out var r);
            T.Equal(3, r.Checked.Version, "a package with hand shapes is version 3");
            T.Equal("Grip:main,Grip:TRIGGER_PRESS,Grip:SAFETY", string.Join(",", it.HandShapes.Select(s => s.GrabPoint + ":" + s.Shape)), "the shapes, in the component's order");
            var right = it.HandShapes[0].Right;
            T.Equal("index2,middle2", string.Join(",", right.Joints.Select(j => j.Key)), "the joints in the game's order, no change left out");
            T.True(Exp.NearRot(Exp.Q(Bend(12f)), right.Joints[0].Value, 1e-5f, "index2"), "index2's change");
            T.Near(new[] { 0f, 0.004f, -0.002f }, right.WristMove, 1e-6f, "the wrist's move");
            T.True(Exp.NearRot(Exp.Q(Quaternion.AngleAxis(5f, Vector3.right)), right.WristTurn, 1e-5f, "turn"), "the wrist's turn");
            var left = it.HandShapes[0].Left;
            T.True(left != null && left.Base == "rest" && left.Joints.Count == 1 && !left.HasWrist, "the left hand: rest, thumb2, no wrist");
            T.True(it.HandShapes[1].Left == null && it.HandShapes[1].Right.Joints.Count == 1, "the trigger state: the right hand only");
            var safety = it.HandShapes[2].Left;
            T.True(safety != null && safety.Base == "game" && safety.Joints.Count == 0 && !safety.HasWrist, "a state's hand that keeps the game's is written");
            string json = r.Build.ToJson();
            T.False(json.Contains("ring2") || json.Contains("EMPTY"), "nothing of no change is written");
            T.Empty(HandWarnings(r.Issues).Select(i => i.Message), "no hand warnings without a hand sheet");
        }

        [TkTest]
        static void OlderTubeKitVersionWarned()
        {
            // a prop with hand shapes is format 3: a TubeKit Version older than hand shapes need is warned about,
            // and named for the hand shapes, not for rounds, magazines, or guns the mod does not have
            var root = Prop("ShapedOldProp", out var grip);
            grip.gameObject.AddComponent<TubeKitHandShapes>().FindOrAdd(HandShape.Main).right.SetJoint("index2", Bend(12f));
            var profile = ScriptableObject.CreateInstance<TubeKitModProfile>();
            try
            {
                profile.tubeKitVersion = "0.9.0";
                var r = Exp.Build(new ExportOptions { Profile = profile }, root);
                T.Equal(3, r.Checked.Version, "version 3");
                var w = Issues.Expect(r.Issues, IssueLevel.Warning, "hand shapes with TubeKit Version 0.9.0",
                                      "The mod has hand shapes, which need TubeKit " + ItemExporter.HandShapesVersion + " or newer.");
                T.Equal("tubeKitVersion", w?.Path, "it is about the profile's TubeKit Version");
                T.True(w != null && w.Message.Contains("Set TubeKit Version to " + ItemExporter.HandShapesVersion)
                       && w.Message.Contains("leaves the game's hands") && !w.Message.Contains("rounds"), "it names only what the mod has, and the fix");
                profile.tubeKitVersion = ItemExporter.HandShapesVersion;
                T.Equal(null, Issues.Find(Exp.Build(new ExportOptions { Profile = profile }, root).Issues, IssueLevel.Warning, "TubeKit Version"),
                        "no warning at " + ItemExporter.HandShapesVersion);

                // a gun with hand shapes at 0.9.0: one warning that names both
                var gun = Pistol("ShapedOldGun");
                Holder(gun, "_MainGrip").SetJoint(HandShape.Main, false, "ring2", Bend(10f));
                profile.tubeKitVersion = "0.9.0";
                Issues.Expect(Exp.Build(new ExportOptions { Profile = profile }, gun).Issues, IssueLevel.Warning, "a gun with hand shapes at 0.9.0",
                              "rounds, magazines, guns, or definitions, and hand shapes, which need TubeKit " + ItemExporter.TemplateKindsVersion);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(profile);
            }
        }

        [TkTest]
        static void NothingShapedIsByteEqual()
        {
            var plain = Prop("SameProp", out _);
            string before = Exp.Build(plain).Build.ToJson();
            var withComponent = Prop("SameProp", out var grip);
            var c = grip.gameObject.AddComponent<TubeKitHandShapes>();
            var main = c.FindOrAdd(HandShape.Main);
            main.right.given = true;                                              // given, base game, nothing changed
            main.right.SetJoint("index2", Quaternion.identity);
            var r = Exp.Build(withComponent);
            Issues.NoErrors(r.Issues, "an empty component");
            T.Equal(before, r.Build.ToJson(), "a package with no hand change is the same text as without the component");
            T.Equal(1, r.Checked.Version, "and keeps version 1");
        }

        [TkTest]
        static void TemplateExport()
        {
            var gun = Pistol("ShapedGun");
            var h = Holder(gun, "_MainGrip");
            h.SetJoint(HandShape.Main, false, "ring2", Bend(10f));
            h.SetJoint("TRIGGER_PRESS", false, "index2", Bend(18f));
            // the fore grip point's node may hold the shapes of the grab point it moves
            var fore = Items.Child(gun, "Fore", new Vector3(0f, -0.03f, 0.15f));
            fore.AddComponent<TubeKitPoint>().role = PointRole.ForeGrip;
            var fc = fore.AddComponent<TubeKitHandShapes>();
            fc.grabPoint = "G17Gen3_Slide/_SlideGrab_RearPalm";
            fc.SetJoint(HandShape.Main, true, "thumb2", Bend(5f));

            var it = Exp.One(gun, out var r);
            T.False(Exp.HasNode(it, h.gameObject.name), "a GameObject that only holds hand shapes is not a node");
            T.True(Exp.HasNode(it, "Fore"), "the point's node stays a node");
            T.Equal("_MainGrip:main,_MainGrip:TRIGGER_PRESS,G17Gen3_Slide/_SlideGrab_RearPalm:main",
                    string.Join(",", it.HandShapes.Select(s => s.GrabPoint + ":" + s.Shape)), "the template's grab points by name and by path");
            T.Equal(3, r.Checked.Version, "version 3");

            var round = Items.Root("ShapedRound9");
            round.AddComponent<TubeKitRound>().template = "Round_9x19mm_FMJ_115gr";
            Items.Prim(round, PrimitiveType.Capsule, "Cartridge", Mats.Plain("Brass_ShapedRound9", new Color(0.78f, 0.6f, 0.3f)),
                       new Vector3(0f, 0f, 0.0145f), Quaternion.Euler(90f, 0f, 0f), new Vector3(0.0099f, 0.0145f, 0.0099f));
            var rc = round.AddComponent<TubeKitHandShapes>();                    // on the root: the root's grab point
            rc.grabPoint = TubeKitHandShapes.RootPoint;
            var rest = rc.Hand(HandShape.Main, false);
            rest.given = true;
            rest.baseShape = HandBase.Rest;
            var ri = Exp.One(round, out _);
            T.True(ri.HandShapes.Count == 1 && ri.HandShapes[0].GrabPoint == "(root)" && ri.HandShapes[0].Right.Base == "rest", "a round's (root) with the rest shape");
        }

        // ------------------------------------------------------------------------------------------ the checks
        [TkTest]
        static void Checks()
        {
            // two components for one grab point
            var gun = Pistol("TwoForOne");
            Holder(gun, "_MainGrip").SetJoint(HandShape.Main, false, "ring2", Bend(10f));
            var second = Holder(gun, "_MainGrip");
            second.gameObject.name = "Second";
            second.SetJoint(HandShape.Main, false, "ring2", Bend(10f));
            Issues.ContextIs(ExpectError(gun, "two for one grab point", "are both for the grab point _MainGrip"), second.gameObject, "the second");

            // a template kind's component that names no grab point
            var unnamed = Pistol("Unnamed");
            var u = Holder(unnamed, "x");
            u.grabPoint = "";
            u.SetJoint(HandShape.Main, false, "ring2", Bend(10f));
            Issues.ContextIs(ExpectError(unnamed, "no grab point named", "name no grab point"), u.gameObject, "the holder");

            // a prop's component on a node with no grab point
            var prop = Prop("NoGrip", out _);
            var body = Items.Find(prop, "Body");
            body.AddComponent<TubeKitHandShapes>().SetJoint(HandShape.Main, false, "index2", Bend(10f));
            Issues.ContextIs(ExpectError(prop, "a prop's node without a grab point", "have no grab point"), body, "the node");
            var loose = Prop("LooseHolder", out _);
            var lh = Items.Child(loose, "Loose").AddComponent<TubeKitHandShapes>();
            lh.SetJoint(HandShape.Main, false, "index2", Bend(10f));
            Issues.ContextIs(ExpectError(loose, "a prop's holder", "have no grab point"), lh.gameObject, "the holder");

            // a prop's component that names a grab point, with its fix
            var named = Prop("Named", out var grip);
            var nc = grip.gameObject.AddComponent<TubeKitHandShapes>();
            nc.grabPoint = "Grip";
            nc.SetJoint(HandShape.Main, false, "index2", Bend(10f));
            var fixable = ExpectError(named, "a prop names a grab point", "Clear Grip");
            T.True(fixable != null && fixable.Fix != null, "it has a fix");
            fixable?.Fix?.Invoke();
            T.Equal("", nc.grabPoint, "the fix clears it");
            ExportCache.Bump();
            Issues.NoErrors(ItemExporter.Validate(named), "after the fix");

            // the joints and rotations
            void One(string what, Action<TubeKitHandShapes> spoil, params string[] phrases)
            {
                var p = Prop("Bad" + what.Replace(" ", ""), out var g);
                var c = g.gameObject.AddComponent<TubeKitHandShapes>();
                c.SetJoint(HandShape.Main, false, "index2", Bend(10f));
                spoil(c);
                Issues.ContextIs(ExpectError(p, what, phrases), g.gameObject, what);
            }
            One("game joint name", c => c.SetJoint(HandShape.Main, false, "IndexProximal", Bend(5f)), "TubeKit's name for it is index2");
            One("unknown joint", c => c.SetJoint(HandShape.Main, false, "pinky2", Bend(5f)), "pinky2 is not a joint's name");
            One("empty joint", c => c.SetJoint(HandShape.Main, false, "", Bend(5f)), "a joint has no name");
            One("wrist as a joint", c => c.SetJoint(HandShape.Main, false, "wrist", Bend(5f)), "names the wrist as a joint");
            One("joint twice", c => c.Find(HandShape.Main).right.joints.Add(new HandJointChange("index2", Bend(5f))), "the joint index2 twice");
            One("zero rotation", c => c.SetJoint(HandShape.Main, false, "index3", new Quaternion(0f, 0f, 0f, 0f)), "not a rotation");
            One("long rotation", c => c.SetJoint(HandShape.Main, false, "index3", new Quaternion(0f, 0f, 0f, 1.05f)), "not a rotation");
            One("NaN rotation", c => c.SetJoint(HandShape.Main, false, "index3", new Quaternion(float.NaN, 0f, 0f, 1f)), "not a rotation");
            One("zero wrist turn", c => c.Find(HandShape.Main).right.wristTurn = new Quaternion(0f, 0f, 0f, 0f), "Wrist Turn is not a rotation");
            One("infinite wrist move", c => c.Find(HandShape.Main).right.wristMove = new Vector3(float.PositiveInfinity, 0f, 0f), "Wrist Move is not 3 numbers");
            One("shape ID", c => c.FindOrAdd("TRIGGER PRESS").right.SetJoint("index2", Bend(5f)), "neither main nor a blend ID");
            One("empty shape ID", c => c.shapes.Add(new HandShape("")), "has no ID");
            One("shape twice", c => c.shapes.Add(new HandShape(HandShape.Main)), "the shape main twice");

            // a rotation just off length 1 is taken, and written at length 1
            var near = Prop("NearUnit", out var ng);
            ng.gameObject.AddComponent<TubeKitHandShapes>().SetJoint(HandShape.Main, false, "index2", new Quaternion(0f, 0f, 0.1305262f * 1.005f, 0.9914449f * 1.005f));
            var ni = Exp.One(near);
            var nq = ni.HandShapes[0].Right.Joints[0].Value;
            T.Near(1f, Mathf.Sqrt(nq[0] * nq[0] + nq[1] * nq[1] + nq[2] * nq[2] + nq[3] * nq[3]), 1e-5f, "written at length 1");
        }

        // ------------------------------------------------------------------------------------------ the hand sheet
        [TkTest]
        static void SheetChecks()
        {
            string sample = Repo("tests", "hands", "vectors", "SamplePistol.handitem.json");
            T.Need(File.Exists(sample), "the sample hand sheet is at " + sample);
            string folder = Ctx.Disk("hands");
            File.Copy(sample, Path.Combine(folder, "G17Gen3" + HandItemSheet.Suffix));
            File.Copy(sample, Path.Combine(folder, "SamplePistol" + HandItemSheet.Suffix));
            try
            {
                HandItemSheets.FolderOverride = folder;

                var gun = Pistol("SheetGun");
                var good = Holder(gun, "_MainGrip");
                good.SetJoint(HandShape.Main, false, "ring2", Bend(10f));
                good.SetJoint("TRIGGER_PRESS", false, "index2", Bend(10f));
                good.SetJoint("SAFETY_X", false, "index2", Bend(10f));
                var path = Holder(gun, "Slide/_SlideGrip");
                path.SetJoint(HandShape.Main, true, "thumb2", Bend(10f));
                var nope = Holder(gun, "_Nope");
                nope.SetJoint(HandShape.Main, true, "thumb2", Bend(10f));
                ExportCache.Bump();
                var v = ItemExporter.Validate(gun);
                Issues.NoErrors(v, "sheet checks are warnings");
                var gp = Issues.Expect(v, IssueLevel.Warning, "a grab point the template does not have", "has no grab point _Nope");
                Issues.ContextIs(gp, nope.gameObject, "the component that names it");
                T.True(gp != null && gp.Message.Contains("_MainGrip and Slide/_SlideGrip"), "it lists the grab points: " + gp?.Message);
                var st = Issues.Expect(v, IssueLevel.Warning, "a blend ID the grab point does not have", "has no state SAFETY_X");
                Issues.ContextIs(st, good.gameObject, "the component");
                T.True(st != null && st.Message.Contains("TRIGGER_TOUCH, TRIGGER_PRESS, and MAGRELEASE_TOUCH"), "it lists the states: " + st?.Message);
                T.Equal(2, HandWarnings(v).Count, "nothing about the path or TRIGGER_PRESS: " + Issues.Text(v));

                // hand shapes pointed at another grab point with their poses still on them: one line, with the way back
                var moved = Pistol("MovedGun");
                var hm = Holder(moved, "Slide/_SlideGrip");
                hm.SetJoint(HandShape.Main, false, "ring2", Bend(10f));
                hm.SetJoint("TRIGGER_PRESS", false, "index2", Bend(10f));
                hm.SetJoint("TRIGGER_TOUCH", false, "index2", Bend(5f));
                ExportCache.Bump();
                var mv = ItemExporter.Validate(moved);
                var back = Issues.Expect(mv, IssueLevel.Warning, "poses of another grab point", "hold poses of _MainGrip");
                T.True(back != null && back.Message.Contains("Set Grip back to _MainGrip") && back.Message.Contains(HandMenus.AnotherLabel),
                       "it says the way back and how to add the other grip: " + back?.Message);
                T.Equal(0, HandWarnings(mv).Count, "one line, not one for each pose: " + Issues.Text(mv));
                T.Need(back != null && back.Fix != null, "it has the fix");
                T.Equal("Set Grip to _MainGrip", back.FixLabel, "the fix's name");
                back.Fix();
                T.Equal("_MainGrip", hm.grabPoint, "the fix sets the grab point back");
                ExportCache.Bump();
                T.Equal(0, ItemExporter.Validate(moved).Count(i => i.Level == IssueLevel.Warning && i.Message.Contains("hold poses of")), "and the warning is gone");
                // with hand shapes of its own on that grab point already, there is no way back to offer
                var both = Pistol("BothGun");
                Holder(both, "_MainGrip").SetJoint(HandShape.Main, false, "ring2", Bend(10f));
                Holder(both, "Slide/_SlideGrip").SetJoint("TRIGGER_PRESS", false, "index2", Bend(10f));
                ExportCache.Bump();
                var bw = Issues.Expect(ItemExporter.Validate(both), IssueLevel.Warning, "the other grab point is taken", "hold poses of _MainGrip");
                T.True(bw != null && bw.Fix == null, "no fix when _MainGrip has its own hand shapes");
                T.Equal("TRIGGER_PRESS, TRIGGER_TOUCH, MAGRELEASE_TOUCH, and 2 more", HandMenus.Few(new[] { "TRIGGER_PRESS", "TRIGGER_TOUCH", "MAGRELEASE_TOUCH", "A", "B" }), "a long list is cut");

                // a prop's grab point: the states of the game item's grab point it copies
                var prop = Prop("SheetProp", out var grip);
                grip.copyFrom = "SamplePistol";
                var pc = grip.gameObject.AddComponent<TubeKitHandShapes>();
                pc.SetJoint("TRIGGER_TOUCH", false, "index2", Bend(5f));
                pc.SetJoint("NOT_THERE", false, "index2", Bend(5f));
                ExportCache.Bump();
                var pv = ItemExporter.Validate(prop);
                Issues.Expect(pv, IssueLevel.Warning, "a prop's state the copied grab point does not have", "has no state NOT_THERE");
                T.Equal(1, HandWarnings(pv).Count, "one warning: " + Issues.Text(pv));

                // without a sheet, nothing is said
                HandItemSheets.FolderOverride = Ctx.Disk("no_hands");
                ExportCache.Bump();
                T.Empty(HandWarnings(ItemExporter.Validate(gun)).Select(i => i.Message), "no sheet: no hand warnings");
                T.Empty(HandWarnings(ItemExporter.Validate(prop)).Select(i => i.Message), "no sheet: no hand warnings on the prop");
            }
            finally
            {
                HandItemSheets.FolderOverride = "";
            }
        }

        // ------------------------------------------------------------------------------------------ the import
        [TkTest]
        static void ImportMakesTheComponents()
        {
            string pkg = Repo("tests", "items", "vectors", "ok_hand_shapes");
            var r = PackageImporter.Import(pkg, Ctx.AssetDir + "/Imported", new ImportOptions());
            T.Need(r != null && r.Ok, "the import: " + Issues.Text(r?.Issues));
            GameObject P(string id) => r.Prefabs.FirstOrDefault(p => p != null && p.GetComponent<TubeKitItem>().id == id);

            var cube = T.Need(P("ShapedCube"), "the cube's prefab");
            var grip = Items.Find(cube, "Grip");
            var cc = grip != null ? grip.GetComponent<TubeKitHandShapes>() : null;
            T.Need(cc, "the prop's shapes sit on its grab point");
            T.Equal("", cc.grabPoint, "with Grip empty");
            T.Equal("main,TRIGGER_PRESS", string.Join(",", cc.shapes.Select(s => s.shape)), "its shapes");
            var right = cc.shapes[0].right;
            T.True(right.given && right.baseShape == HandBase.Game && right.joints.Count == 2, "the right hand");
            T.Near(0.004f, right.wristMove.y, 1e-6f, "the wrist's move");
            T.True(cc.shapes[0].left.baseShape == HandBase.Rest, "the left hand's base");
            T.False(cc.shapes[1].left.given, "the trigger state gives no left hand");
            T.True(P("OddCube").GetComponentsInChildren<TubeKitHandShapes>(true).Length == 0, "a shape the reader skipped makes nothing");

            var pistol = T.Need(P("ShapedPistol"), "the pistol's prefab");
            var holders = pistol.GetComponentsInChildren<TubeKitHandShapes>(true);
            T.Equal("_MainGrip,G17Gen3_Slide/_SlideGrab_RearPalm", string.Join(",", holders.Select(h => h.grabPoint)), "one per template grab point, named");
            T.True(holders.All(h => h.transform.parent == pistol.transform && ItemPass.IsHandHolder(h.gameObject)), "each on a child of the root of its own");
            var round = T.Need(P("ShapedRound"), "the round's prefab");
            T.Equal("(root)", round.GetComponentsInChildren<TubeKitHandShapes>(true).Select(h => h.grabPoint).FirstOrDefault(), "the round's (root)");
        }

        [TkTest]
        static void RoundTrip()
        {
            var report = new List<string>();
            var packages = new[]
            {
                new KeyValuePair<string, string>("ok_hand_shapes", Repo("tests", "items", "vectors", "ok_hand_shapes")),
                new KeyValuePair<string, string>("hands_test_mod", Repo("tests", "hands", "mod", "items")),
            };
            foreach (var kv in packages)
            {
                if (!T.True(File.Exists(Path.Combine(kv.Value, "items.json")), kv.Key + ": the package is at " + kv.Value)) continue;
                var doc = Exp.ReadFolder(kv.Value);
                var diffs = PackageImporter.RoundTripDiff(kv.Value, Ctx.AssetDir + "/" + kv.Key);
                T.Need(diffs != null, kv.Key + ": RoundTripDiff returned a list");
                report.Add(kv.Key + ": " + doc.Items.Count + " items, " + doc.Items.Sum(i => i.HandShapes.Count) + " hand shapes, "
                           + (diffs.Count == 0 ? "the same" : diffs.Count + " differences"));
                report.AddRange(diffs.Select(d => "  " + d));
                T.Empty(diffs, kv.Key + ": differences between the package and the export of its import");
            }
            File.WriteAllLines(Path.Combine(Ctx.OutDir, "roundtrip_hands.txt"), report.ToArray());
        }
    }
}
