// What an author sees for rounds, magazines, and guns: the starters export with no
// errors and their package reads back, the checks that need a template sheet on the sample sheets
// (tests\sheets\vectors), the template's states drawn in the Scene view, the pick lists, and the optional values' drawer
// on and off.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TubeKit.Unity.Editor;
using UnityEditor;
using UnityEngine;

namespace TubeKit.Unity.DevTests
{
    internal static class TemplateUiTests
    {
        static string Repo(params string[] parts)
        {
            var all = new List<string> { Ctx.ProjectFolder, "..", ".." };
            all.AddRange(parts);
            return Path.GetFullPath(Path.Combine(all.ToArray()));
        }

        static string SampleSheets => Repo("tests", "sheets", "vectors");

        /// <summary>Runs body with the sheet folder pointed at folder, and puts it back.</summary>
        static void WithSheets(string folder, Action body)
        {
            string was = TemplateSheets.FolderOverride;
            TemplateSheets.FolderOverride = folder;
            try { body(); }
            finally { TemplateSheets.FolderOverride = was; }
        }

        static readonly StarterKind[] Kinds = { StarterKind.Pistol, StarterKind.Rifle, StarterKind.Magazine, StarterKind.Round };

        static GameObject MakeStarter(StarterKind kind)
        {
            string name = Starters.DefaultName(kind);
            var asset = Starters.Make(kind, Ctx.AssetDir + "/" + name + ".prefab", "Starter" + kind, name, null, false, out string why);
            T.Need(asset != null, name + ": the starter is made (" + why + ")");
            return asset;
        }

        static IEnumerable<Issue> SheetWarnings(IEnumerable<Issue> issues) =>
            issues.Where(i => i.Level == IssueLevel.Warning && (i.Message.Contains("does not have") || i.Message.Contains("does not sit in the well")
                                                                || i.Message.Contains("mm long") || i.Message.Contains("A gun's template must be")
                                                                || i.Message.Contains("to hide") || i.Message.Contains("has no follower")
                                                                || i.Message.Contains("off the live round of the template")));

        // ------------------------------------------------------------------------------------------ starters
        [TkTest]
        static void StartersExportAndReadBack()
        {
            WithSheets(Ctx.Disk("no_sheets"), () =>
            {
                var made = new List<GameObject>();
                foreach (var kind in Kinds)
                {
                    var asset = MakeStarter(kind);
                    made.Add(asset);
                    ExportCache.Bump();
                    Issues.NoErrors(ItemExporter.Validate(asset), Starters.DefaultName(kind) + ": the checks as made");
                    foreach (var r in asset.GetComponentsInChildren<Renderer>(true))
                        foreach (var m in r.sharedMaterials)
                            T.True(m != null && AssetDatabase.Contains(m), Starters.DefaultName(kind) + ": " + r.name + "'s material is saved as an asset");
                    var tpl = TemplateGhost.KindOf(asset.GetComponent<TubeKitItem>());
                    T.Need(tpl != null, Starters.DefaultName(kind) + " has its kind's component");
                    T.Equal(Starters.TemplateOf(kind), TemplateSheets.TemplateOf(tpl), Starters.DefaultName(kind) + ": template");
                }

                var pistol = made[0];
                var parts = pistol.GetComponentsInChildren<TubeKitPart>().Select(p => p.name + ":" + p.role).ToList();
                T.Equal("Frame:Frame,Slide:Slide", string.Join(",", parts), "the pistol binds a frame and a slide");
                var muzzle = pistol.GetComponentsInChildren<TubeKitPoint>().FirstOrDefault();
                T.True(muzzle != null && muzzle.role == PointRole.Muzzle, "the pistol has a muzzle point");

                string folder = Ctx.Disk("package");
                var res = ItemExporter.Export(made, folder, new ExportOptions { Source = "TubeKit tests" });
                Issues.NoErrors(res.Issues, "the four starters export");
                T.Need(res.Ok && res.Checked != null && res.Checked.Error == null, "the package was written and read: " + Issues.Text(res.Issues));
                T.Empty(res.Checked.Skipped.Select(s => s.Key + ": " + s.Value), "items the reader skipped");

                var back = Exp.ReadFolder(folder);
                T.Need(back.Error == null, "the written package reads back: " + back.Error);
                T.Empty(back.Skipped.Select(s => s.Key + ": " + s.Value), "items skipped on reading back");
                T.Equal("firearm_from_template,firearm_from_template,magazine,round", string.Join(",", back.Items.Select(i => i.Kind)), "the kinds read back");
                var gun = back.Items[0].Firearm;
                T.Equal("G17Gen3", gun.Template, "the pistol's template");
                T.Equal("frame>Frame,slide>Slide", string.Join(",", gun.Parts.Select(p => p.Role + ">" + p.Node)), "the pistol's parts");
                T.Equal("Muzzle", gun.Points.TryGetValue("muzzle", out var mz) ? mz : null, "the pistol's muzzle point");
                T.Equal("M4A1", back.Items[1].Firearm.Template, "the rifle's template");
                T.Equal("GPistol_9mm_17rd_Magazine", back.Items[2].Magazine.Template, "the magazine's template");
                T.Equal("Round_9x19mm_FMJ_115gr", back.Items[3].Round.Template, "the round's template");
                T.Equal(2, back.Version, "format 2");
            });
        }

        // ------------------------------------------------------------------------------------------ sheet checks
        static GameObject Pistol(string id, string template)
        {
            var root = Items.Root(id);
            root.AddComponent<TubeKitFirearm>().template = template;
            var frame = Items.Prim(root, PrimitiveType.Cube, "Frame", Mats.Plain("F_" + id, Color.gray), new Vector3(0f, -0.035f, 0.085f), null, new Vector3(0.028f, 0.03f, 0.19f));
            Items.Box(frame, Vector3.zero, Vector3.one);
            frame.AddComponent<TubeKitPart>().role = PartRole.Frame;
            var slide = Items.Prim(root, PrimitiveType.Cube, "Slide", Mats.Plain("S_" + id, Color.gray), new Vector3(0f, 0.0082f, 0.092f), null, new Vector3(0.0255f, 0.035f, 0.184f));
            slide.AddComponent<TubeKitPart>().role = PartRole.Slide;
            Items.Child(root, "Muzzle", new Vector3(0f, 0.028f, 0.096f)).AddComponent<TubeKitPoint>().role = PointRole.Muzzle;
            return root;
        }

        static GameObject Magazine(string id, string template, Vector3 at)
        {
            var root = Items.Root(id);
            root.AddComponent<TubeKitMagazine>().template = template;
            Items.Prim(root, PrimitiveType.Cube, "Body", Mats.Plain("B_" + id, Color.gray), at, null, new Vector3(0.024f, 0.124f, 0.034f));
            return root;
        }

        static GameObject Round(string id, string template, float scale)
        {
            var root = Items.Root(id);
            root.AddComponent<TubeKitRound>().template = template;
            var along = Quaternion.Euler(90f, 0f, 0f);
            Items.Prim(root, PrimitiveType.Cylinder, "Case", Mats.Plain("C_" + id, Color.yellow), new Vector3(0f, 0f, 0.0095f) * scale, along, new Vector3(0.0099f, 0.0095f, 0.0099f) * scale);
            Items.Prim(root, PrimitiveType.Capsule, "Bullet", Mats.Plain("U_" + id, Color.red), new Vector3(0f, 0f, 0.0233f) * scale, along, new Vector3(0.009f, 0.0063f, 0.009f) * scale);
            return root;
        }

        static List<Issue> Warnings(GameObject root)
        {
            var r = Exp.Build(root);
            Issues.NoErrors(r.Issues, root.name);
            return SheetWarnings(r.Issues).ToList();
        }

        [TkTest]
        static void SheetChecksOnTheSamples()
        {
            T.Need(File.Exists(Path.Combine(SampleSheets, "SamplePistol.template.json")), "the sample sheets are at " + SampleSheets);
            WithSheets(SampleSheets, () =>
            {
                T.Empty(Warnings(Pistol("GoodPistol", "SamplePistol")).Select(i => i.Message), "a pistol that matches its sheet");

                var bad = Pistol("BadPistol", "SamplePistol");
                var bolt = Items.Prim(bad, PrimitiveType.Cube, "Bolt", Mats.Plain("Bolt", Color.gray), Vector3.zero, null, Vector3.one * 0.01f);
                bolt.AddComponent<TubeKitPart>().role = PartRole.Bolt;
                var named = Items.Prim(bad, PrimitiveType.Cube, "Named", Mats.Plain("Named", Color.gray), Vector3.zero, null, Vector3.one * 0.01f);
                var np = named.AddComponent<TubeKitPart>();
                np.role = PartRole.ObjectName;
                np.objectName = "NoSuchObject";
                var found = Items.Prim(bad, PrimitiveType.Cube, "Found", Mats.Plain("Found", Color.gray), Vector3.zero, null, Vector3.one * 0.01f);
                var fp = found.AddComponent<TubeKitPart>();
                fp.role = PartRole.ObjectName;
                fp.objectName = "Barrel";
                var goodRail = Items.Child(bad, "TopRail").AddComponent<TubeKitPoint>();
                goodRail.role = PointRole.Rail;
                goodRail.railName = "_TopRail";
                var badRail = Items.Child(bad, "SideRail").AddComponent<TubeKitPoint>();
                badRail.role = PointRole.Rail;
                badRail.railName = "_SideRail";
                Items.Child(bad, "StockPoint").AddComponent<TubeKitPoint>().role = PointRole.Stock;
                var gun = bad.GetComponent<TubeKitFirearm>();
                gun.hideTemplate = FirearmHide.Listed;
                gun.hideTemplateNames = new List<string> { "Slide", "Ghost" };
                var w = Warnings(bad);
                Issues.ContextIs(Issues.Expect(w, IssueLevel.Warning, "a role the template does not have", "bound to the bolt"), bolt, "the bolt's part");
                Issues.ContextIs(Issues.Expect(w, IssueLevel.Warning, "an object the template does not have", "object NoSuchObject"), named, "the named part");
                T.False(w.Any(i => i.Message.Contains("object Barrel")), "an object the template has: no warning");
                Issues.ContextIs(Issues.Expect(w, IssueLevel.Warning, "a rail the template does not have", "rail _SideRail"), badRail.gameObject, "the rail point");
                T.False(w.Any(i => i.Message.Contains("_TopRail")), "a rail the template has: no warning");
                Issues.Expect(w, IssueLevel.Warning, "a point the template does not have", "stock point");
                Issues.Expect(w, IssueLevel.Warning, "a hidden name the template does not have", "no object Ghost to hide");
                T.False(w.Any(i => i.Message.Contains("object Slide to hide")), "a hidden name the template has: no warning");
                T.Equal(5, w.Count, "five sheet warnings: " + Issues.Text(w));

                T.Empty(Warnings(Magazine("GoodMag", "SampleMagazine", new Vector3(0f, -0.031f, 0.001f))).Select(i => i.Message), "a magazine in the template's body");
                var away = Warnings(Magazine("FarMag", "SampleMagazine", new Vector3(0f, 0.3f, 0f)));
                Issues.Expect(away, IssueLevel.Warning, "a magazine model away from the template's body", "does not sit in the well");

                T.Empty(Warnings(Round("GoodRound", "SampleRound", 1f)).Select(i => i.Message), "a round of the template's size");
                Issues.Expect(Warnings(Round("BigRound", "SampleRound", 2f)), IssueLevel.Warning, "a round twice the template's size", "mm long");
                // a round built off the case head: a round's length forward, as a model whose origin is at its tip
                var ahead = Round("AheadRound", "SampleRound", 1f);
                foreach (Transform c in ahead.transform) c.localPosition += new Vector3(0f, 0f, 0.0296f);
                var off = Issues.Expect(Warnings(ahead), IssueLevel.Warning, "a round a round's length ahead of the template's", "off the live round of the template");
                T.Need(off != null, "the warning, to check its fix");
                T.True(off.Message.Contains("29.6 mm off") && off.FixLabel == "Move the model onto the template's round" && off.Fix != null, "it says how far, with its fix: " + off.Message);
                off.Fix();
                T.Empty(Warnings(ahead).Select(i => i.Message), "the fix puts the case head on the root");
                var side = Round("SideRound", "SampleRound", 1f);
                foreach (Transform c in side.transform) c.localPosition += new Vector3(0.003f, 0f, 0f);
                Issues.Expect(Warnings(side), IssueLevel.Warning, "a round 3 mm to the side", "off the live round of the template");
                var near = Round("NearRound", "SampleRound", 1f);
                foreach (Transform c in near.transform) c.localPosition += new Vector3(0.001f, 0f, 0.001f);
                T.Empty(Warnings(near).Select(i => i.Message), "1 mm off is within the tolerance");

                // the sheet says the template is of another class
                string other = Ctx.Disk("other_class");
                File.WriteAllText(Path.Combine(other, "SampleBolt.template.json"),
                                  File.ReadAllText(Path.Combine(SampleSheets, "SamplePistol.template.json")).Replace("\"SelfLoadingFirearm\"", "\"BoltActionRifle\""));
                File.WriteAllText(Path.Combine(other, "Broken.template.json"), "{ \"format\": \"tubekit.template\" ");
                WithSheets(other, () =>
                {
                    Issues.Expect(Warnings(Pistol("BoltPistol", "SampleBolt")), IssueLevel.Warning, "a template of another class", "A gun's template must be");
                    T.True(TemplatePicks.Refused("firearm", "SampleBolt", out _) != null, "the template picker refuses it too");
                    var broken = TemplateSheets.Read("Broken");
                    T.True(broken != null && broken.Sheet == null && !string.IsNullOrEmpty(broken.Error), "a sheet that does not read gives its mistake");
                    T.Empty(Warnings(Pistol("OnBroken", "Broken")).Select(i => i.Message), "a sheet that does not read: nothing is said");
                });
            });

            // no sheet: nothing is said
            WithSheets(Ctx.Disk("empty"), () =>
            {
                var none = Pistol("NoSheet", "SamplePistol");
                Items.Prim(none, PrimitiveType.Cube, "Bolt", Mats.Plain("Bolt2", Color.gray), Vector3.zero, null, Vector3.one * 0.01f).AddComponent<TubeKitPart>().role = PartRole.Bolt;
                T.Empty(Warnings(none).Select(i => i.Message), "no sheet, no sheet warnings");
                T.True(TemplateSheets.Read("SamplePistol") == null, "no sheet file");
            });
        }

        /// <summary>The checks on a gun of a kind that does not load itself, on the sample bolt rifle's sheet and copies of it.</summary>
        [TkTest]
        static void ManualKindsOnTheSamples()
        {
            T.Need(File.Exists(Path.Combine(SampleSheets, "SampleBoltRifle.template.json")), "the sample bolt rifle's sheet is at " + SampleSheets);
            GameObject Rifle(string id, string template)
            {
                var root = Items.Root(id);
                root.AddComponent<TubeKitFirearm>().template = template;
                var bolt = Items.Prim(root, PrimitiveType.Cube, "Bolt", Mats.Plain("Bo_" + id, Color.gray), new Vector3(0f, 0.03f, -0.02f), null, new Vector3(0.02f, 0.02f, 0.14f));
                bolt.AddComponent<TubeKitPart>().role = PartRole.Bolt;
                var handle = Items.Prim(root, PrimitiveType.Cube, "Handle", Mats.Plain("Ha_" + id, Color.gray), new Vector3(0.03f, 0.06f, -0.08f), null, new Vector3(0.04f, 0.012f, 0.012f));
                handle.AddComponent<TubeKitPart>().role = PartRole.BoltHandle;
                Items.Child(root, "Muzzle", new Vector3(0f, 0.03f, 0.62f)).AddComponent<TubeKitPoint>().role = PointRole.Muzzle;
                return root;
            }
            WithSheets(SampleSheets, () =>
            {
                T.Empty(Warnings(Rifle("GoodBolt", "SampleBoltRifle")).Select(i => i.Message), "a bolt rifle that matches its sheet");
                T.True(TemplatePicks.Refused("firearm", "SampleBoltRifle", out _) == null, "the template picker takes a bolt action");

                // a revolver's part on a bolt action: the sheet has no such role
                var wrong = Rifle("CylinderOnBolt", "SampleBoltRifle");
                var cyl = Items.Prim(wrong, PrimitiveType.Cylinder, "Cyl", Mats.Plain("Cy", Color.gray), Vector3.zero, null, Vector3.one * 0.02f);
                cyl.AddComponent<TubeKitPart>().role = PartRole.Cylinder;
                Issues.ContextIs(Issues.Expect(Warnings(wrong), IssueLevel.Warning, "a role of another kind of action", "bound to the cylinder"), cyl, "the cylinder's part");

                // a bolt action draws no slide travel: a warning with a button that turns it off
                var travel = Rifle("TravelBolt", "SampleBoltRifle");
                var g = travel.GetComponent<TubeKitFirearm>();
                g.slideTravel = new OptionalFloat(0.08f);
                var r = Exp.Build(travel);
                var i = Issues.Expect(r.Issues, IssueLevel.Warning, "slide travel on a bolt action", "no slide travel to draw");
                T.Equal("Turn Slide Travel off", i?.FixLabel, "the fix's button");
                i.Fix();
                T.False(g.slideTravel.set, "the fix turns Slide Travel off");
                ExportCache.Bump();
                T.False(Exp.Build(travel).Issues.Any(x => x.Message.Contains("slide travel to draw")), "no warning after the fix");
            });

            // the kinds by class and action, as a sheet or the content list says them
            string other = Ctx.Disk("manual_kinds");
            string text = File.ReadAllText(Path.Combine(SampleSheets, "SampleBoltRifle.template.json"));
            File.WriteAllText(Path.Combine(other, "SampleFallingBlock.template.json"),
                              text.Replace("\"SampleBoltRifle\"", "\"SampleFallingBlock\"").Replace("\"BoltActionFirearm\"", "\"BreachLoadingFirearm\"")
                                  .Replace("\"action\": \"BoltAction\"", "\"action\": \"FallingBlock\"").Replace("\"kind\": \"boltAction\"", "\"kind\": \"fallingBlock\""));
            File.WriteAllText(Path.Combine(other, "SampleShotgun.template.json"),
                              text.Replace("\"SampleBoltRifle\"", "\"SampleShotgun\"").Replace("\"BoltActionFirearm\"", "\"BreachLoadingFirearm\"")
                                  .Replace("\"action\": \"BoltAction\"", "\"action\": \"BreakAction\"").Replace("\"kind\": \"boltAction\"", "\"kind\": \"breakAction\""));
            WithSheets(other, () =>
            {
                var w = Warnings(Rifle("OnFallingBlock", "SampleFallingBlock"));
                Issues.Expect(w, IssueLevel.Warning, "a falling block", "is a falling block (BreachLoadingFirearm). A gun's template must be");
                T.True(TemplatePicks.Refused("firearm", "SampleFallingBlock", out _) != null, "the template picker refuses a falling block");
                T.False(Warnings(Rifle("OnShotgun", "SampleShotgun")).Any(x => x.Message.Contains("A gun's template must be")), "a break action is taken");
                T.True(TemplatePicks.Refused("firearm", "SampleShotgun", out _) == null, "the template picker takes a break action");
            });
            T.Equal("rollingBlock", TemplateSheets.GunKind("BreachLoadingFirearm", "RollingBlock", null), "a rolling block by its class and action");
            T.Equal("pump", TemplateSheets.GunKind("SelfLoadingFirearm", "PumpAction", null), "a pump gun by its class and action");
            T.Equal("trapdoor", TemplateSheets.GunKind("BreachLoadingFirearm", "Trapdoor", null), "a trapdoor rifle by its class and action");
            T.True(TemplateSheets.GunRefused("BreachLoadingFirearm", "Trapdoor", null) != null, "a trapdoor rifle is refused");
            T.True(TemplateSheets.GunRefused("BreachLoadingFirearm", null, null) == null, "a breach loader of an action not known: not refused");
            T.True(TemplateSheets.GunRefused("Revolver", "DoubleActionRevolver", null) == null, "a revolver is taken");
        }

        // ------------------------------------------------------------------------------------------ the Scene view's states
        [TkTest]
        static void GhostStatesFollowTheRunTime()
        {
            WithSheets(SampleSheets, () =>
            {
                var pistol = Pistol("GhostPistol", "SamplePistol");
                var gun = pistol.GetComponent<TubeKitFirearm>();
                var sheet = T.Need(TemplateSheets.Get("SamplePistol", "firearm"), "the sample pistol's sheet");
                var s = TemplateGhost.States(gun, sheet);
                T.Equal(GhostState.Replaced, s["Frame"], "hide all: the frame's object, under the bound root");
                T.Equal(GhostState.Replaced, s["Slide"], "hide all: the bound slide");
                T.Equal(GhostState.Hidden, s["Slide/Extractor"], "hide all: the extractor, a part of its own, not bound");
                T.Equal(GhostState.Hidden, s["Barrel"], "hide all: the barrel");
                gun.hideTemplate = FirearmHide.Bound;
                s = TemplateGhost.States(gun, sheet);
                T.Equal(GhostState.Replaced, s["Slide"], "hide bound: the slide");
                T.Equal(GhostState.Replaced, s["Frame"], "hide bound: the frame's object");
                T.Equal(GhostState.Drawn, s["Barrel"], "hide bound: the barrel stays");
                T.Equal(GhostState.Drawn, s["Slide/Extractor"], "hide bound: the extractor stays");
                T.False(s.ContainsKey("_Muzzle"), "an object that draws nothing has no box");

                var magGo = Magazine("GhostMag", "SampleMagazine", new Vector3(0f, -0.031f, 0.001f));
                var mag = magGo.GetComponent<TubeKitMagazine>();
                var ms = TemplateGhost.States(mag, TemplateSheets.Get("SampleMagazine", "magazine"));
                T.Equal(GhostState.Replaced, ms["Body"], "auto with a drawn node: the body is replaced");
                T.Equal(GhostState.Drawn, ms["Follower"], "the follower stays");
                T.Equal(GhostState.Drawn, ms["Spring"], "the spring stays");
                mag.follower = Items.Find(magGo, "Body");
                ms = TemplateGhost.States(mag, TemplateSheets.Get("SampleMagazine", "magazine"));
                T.Equal(GhostState.Replaced, ms["Follower"], "a follower node replaces the template's");
                T.Equal(GhostState.Hidden, ms["Spring"], "with a follower node, the spring goes");

                var round = Round("GhostRound", "SampleRound", 1f).GetComponent<TubeKitRound>();
                var rs = TemplateGhost.States(round, TemplateSheets.Get("SampleRound", "round"));
                T.Equal(GhostState.Replaced, rs["Bullet_Live"], "the live bullet is replaced");
                T.Equal(GhostState.Replaced, rs["Case_Live"], "the live case is replaced");
            });
        }

        // ------------------------------------------------------------------------------------------ the template moved by the points
        static void At(MovedTemplate m, string path, Vector3 want, string what) =>
            T.Near(Exp.V(want), Exp.V(m.Objects[path].Pos), 1e-5f, what);

        static void PointAt(MovedTemplate m, string name, Vector3 want, string what) =>
            T.Near(Exp.V(want), Exp.V(m.Points[name].Pos), 1e-5f, what);

        [TkTest]
        static void TemplateMovesWithThePoints()
        {
            WithSheets(SampleSheets, () =>
            {
                var sheet = T.Need(TemplateSheets.Get("SamplePistol", "firearm"), "the sample pistol's sheet");
                var up = new Vector3(0f, 0.01f, 0f);

                // no points: everything where the sheet has it
                var still = TemplatePlaces.Move(sheet, null);
                At(still, "Slide", new Vector3(0f, 0.03f, 0.02f), "no points: the slide stays");
                PointAt(still, "muzzle", new Vector3(0f, 0.028f, 0.096f), "no points: the muzzle stays");

                // the action alone: the chamber, the slide with what is under it, the barrel, the well, and the muzzle move by its offset
                var item = new Dictionary<string, SheetPlace> { { "action", new SheetPlace(new Vector3(0f, 0.038f, -0.025f), Quaternion.identity) } };
                var m = TemplatePlaces.Move(sheet, item);
                At(m, "_Chamber", new Vector3(0f, 0.038f, -0.025f), "the chamber on the action point");
                At(m, "Slide", new Vector3(0f, 0.03f, 0.02f) + up, "the slide moves with the action");
                At(m, "Slide/Extractor", new Vector3(0.012f, 0.035f, -0.04f) + up, "what is under the slide goes with it");
                At(m, "Barrel", new Vector3(0f, 0.028f, 0.03f) + up, "the barrel moves with the action");
                At(m, "_Magwell", new Vector3(0f, -0.03f, -0.035f) + up, "the well moves with the action");
                At(m, "_Muzzle", new Vector3(0f, 0.028f, 0.096f) + up, "without a muzzle point, the muzzle moves with the action");
                At(m, "Frame", new Vector3(0f, -0.02f, 0.01f), "the frame stays");
                At(m, "Trigger", new Vector3(0f, -0.01f, -0.005f), "the trigger stays");
                PointAt(m, "well", new Vector3(0f, -0.03f, -0.035f) + up, "the well point goes with its object");
                PointAt(m, "muzzle", new Vector3(0f, 0.028f, 0.096f) + up, "the muzzle point goes with its object");
                PointAt(m, "mainGrip", new Vector3(0f, -0.04f, -0.05f), "the grip point stays");
                Exp.NearRot(Exp.Q(SheetMath.Q(new[] { 0f, 0f, 0f, 1f })), Exp.Q(m.Objects["_Chamber"].Rot), 1e-5f, "the action moves no rotation");

                // a muzzle point: the muzzle goes there and not with the action
                var muzzleRot = Quaternion.Euler(0f, 10f, 0f);
                item["muzzle"] = new SheetPlace(new Vector3(0f, 0.05f, 0.2f), muzzleRot);
                m = TemplatePlaces.Move(sheet, item);
                At(m, "_Muzzle", new Vector3(0f, 0.05f, 0.2f), "the muzzle on its point");
                Exp.NearRot(Exp.Q(muzzleRot), Exp.Q(m.Points["muzzle"].Rot), 1e-5f, "turned as the point");
                At(m, "Slide", new Vector3(0f, 0.03f, 0.02f) + up, "the slide still moves with the action");

                // the grip and a rail: each object set to its point
                item["mainGrip"] = new SheetPlace(new Vector3(0f, -0.05f, -0.07f), Quaternion.identity);
                item["rail:_TopRail"] = new SheetPlace(new Vector3(0f, 0f, 0.07f), Quaternion.identity);
                m = TemplatePlaces.Move(sheet, item);
                At(m, "_MainGrip", new Vector3(0f, -0.05f, -0.07f), "the grip on its point");
                Exp.NearRot(Exp.Q(Quaternion.identity), Exp.Q(m.Points["mainGrip"].Rot), 1e-5f, "the grip turned as its point");
                PointAt(m, "rail:_TopRail", new Vector3(0f, 0f, 0.07f), "the rail on its point");
                T.Near(Exp.V(new Vector3(0f, 0.028f, 0.096f)), Exp.V(m.Original["muzzle"].Pos), 1e-6f, "the sheet's place is kept");

                // from a gun's own points
                var gun = Pistol("MovingPistol", "SamplePistol");
                Items.Child(gun, "Chamber", new Vector3(0f, 0.038f, -0.025f)).AddComponent<TubeKitPoint>().role = PointRole.Action;
                var own = TemplatePlaces.ItemPoints(gun.GetComponent<TubeKitFirearm>());
                T.Equal("action,muzzle", string.Join(",", own.Keys.OrderBy(k => k, StringComparer.Ordinal)), "the gun's points by the sheet's names");
                m = TemplatePlaces.Move(sheet, own);
                At(m, "Slide", new Vector3(0f, 0.03f, 0.02f) + up, "the gun's action point moves the slide");
                At(m, "_Muzzle", new Vector3(0f, 0.028f, 0.096f), "the gun's muzzle point holds the muzzle");
            });
        }

        /// <summary>The sample pistol's sheet with the run time's move lists, as a newer sheet has them.</summary>
        static string SheetWithMoveLists()
        {
            string dir = Ctx.Disk("move_lists");
            string text = File.ReadAllText(Path.Combine(SampleSheets, "SamplePistol.template.json"));
            // the lists of this test in place of the sample's: _TopRail as a muzzle mount that is not under the muzzle
            var action = new System.Text.RegularExpressions.Regex("\"actionMoves\"\\s*:\\s*\\[[^\\]]*\\]");
            var muzzle = new System.Text.RegularExpressions.Regex("\"muzzleMoves\"\\s*:\\s*\\[[^\\]]*\\]");
            T.Need(action.IsMatch(text) && muzzle.IsMatch(text), "the sample sheet has both lists");
            text = action.Replace(text, "\"actionMoves\": [\"_Chamber\", \"Slide\", \"_Magwell\", \"_Muzzle\", \"_TopRail\"]");
            text = muzzle.Replace(text, "\"muzzleMoves\": [\"_Muzzle\", \"_TopRail\"]");
            File.WriteAllText(Path.Combine(dir, "SamplePistol.template.json"), text);
            return dir;
        }

        [TkTest]
        static void TemplateMovesByTheSheetsListsAndPivots()
        {
            WithSheets(SheetWithMoveLists(), () =>
            {
                var sheet = T.Need(TemplateSheets.Get("SamplePistol", "firearm"), "the sheet with move lists reads");
                T.Equal("_Chamber,Slide,_Magwell,_Muzzle,_TopRail", string.Join(",", sheet.Firearm.ActionMoves), "the action's list");
                var up = new Vector3(0f, 0.01f, 0f);
                var item = new Dictionary<string, SheetPlace> { { "action", new SheetPlace(new Vector3(0f, 0.038f, -0.025f), Quaternion.identity) } };
                var m = TemplatePlaces.Move(sheet, item);
                At(m, "Slide", new Vector3(0f, 0.03f, 0.02f) + up, "the slide is in the list");
                At(m, "Barrel", new Vector3(0f, 0.028f, 0.03f), "the barrel is not in this sheet's list: it stays");
                At(m, "_TopRail", new Vector3(0f, -0.008f, 0.06f) + up, "the muzzle's mount moves with the action");
                T.True(m.Moved.Contains("Slide") && !m.Moved.Contains("Frame"), "what moved is known");

                // a muzzle point: the muzzle and its mount go there, the mount keeping its place against the muzzle
                item["muzzle"] = new SheetPlace(new Vector3(0f, 0.05f, 0.2f), Quaternion.identity);
                m = TemplatePlaces.Move(sheet, item);
                At(m, "_Muzzle", new Vector3(0f, 0.05f, 0.2f), "the muzzle on its point");
                At(m, "_TopRail", new Vector3(0f, 0.014f, 0.164f), "the mount goes with the muzzle, not with the action");

                // pivots: a part moved to its node's origin, keeping its direction, and none for the slide
                var gun = Pistol("PivotPistol", "SamplePistol");
                var trigger = Items.Child(gun, "MyTrigger", new Vector3(0f, -0.02f, 0f));
                var tp = trigger.AddComponent<TubeKitPart>();
                tp.role = PartRole.Trigger;
                tp.pivot = true;
                Items.Find(gun, "Slide").GetComponent<TubeKitPart>().pivot = true;
                var pivots = TemplatePlaces.Pivots(gun.GetComponent<TubeKitFirearm>(), sheet);
                T.Equal("Trigger", string.Join(",", pivots.Select(kv => kv.Key)), "only the trigger: the slide takes no pivot");
                m = TemplatePlaces.Move(sheet, TemplatePlaces.ItemPoints(gun.GetComponent<TubeKitFirearm>()), pivots);
                At(m, "Trigger", new Vector3(0f, -0.02f, 0f), "the trigger at its node's origin");
                Exp.NearRot(Exp.Q(sheet.ObjectAt("Trigger") != null ? SheetMath.Q(sheet.ObjectAt("Trigger").Rot) : Quaternion.identity), Exp.Q(m.Objects["Trigger"].Rot), 1e-5f, "keeping its direction");
                At(m, "Trigger/Safety", new Vector3(0f, -0.022f, 0.001f), "what is under it goes with it");
                T.True(m.Moved.Contains("Trigger") && m.Moved.Contains("Trigger/Safety"), "the pivot's move is known");
            });
        }

        // ------------------------------------------------------------------------------------------ an import's definitions
        [TkTest]
        static void ImportDefinitionsWithoutAProfile()
        {
            string pkg = Repo("tests", "items", "vectors", "ok_all_kinds");
            var r = PackageImporter.Import(pkg, Ctx.AssetDir + "/Made Up Mod", new ImportOptions());
            T.Need(r != null && r.Ok, "the import: " + Issues.Text(r?.Issues));
            T.Need(r.Definitions.Count > 0, "the package has definitions of its own");
            var p = T.Need(Imports.ProfileForImport(r, "Made Up Mod"), "a profile is made for the import");
            T.Equal(Ctx.AssetDir + "/Made Up Mod/Made Up Mod Profile.asset", AssetDatabase.GetAssetPath(p), "beside its items, named after the mod");
            T.Equal("Made Up Mod", p.modName, "its name");
            T.Equal(string.Join(",", r.Definitions.Select(d => d.id)), string.Join(",", p.definitions.Select(d => d.id)), "the definitions are in it");
            T.True(r.Prefabs.Count > 0 && r.Prefabs.All(go => p.items.Contains(go)), "the items are in it");
            T.Equal(ItemExporter.TemplateKindsVersion, p.tubeKitVersion, "the TubeKit Version the items need");
            // the items that name the definitions, as the import test builds them
            var own = r.Prefabs.Where(go => go != null && new[] { "OwnHot9", "OwnMag", "OwnPistol" }.Contains(go.GetComponent<TubeKitItem>().id)).ToArray();
            T.Need(own.Length == 3, "the package's round, magazine, and gun of its own definitions");
            var b = Exp.Build(new ExportOptions { Profile = p }, own);
            Issues.NoErrors(b.Issues, "they build with the new profile's definitions");

            // the same import again fills the same profile, each definition once
            var again = Imports.ProfileForImport(r, "Made Up Mod");
            T.True(again == p && p.definitions.Count == r.Definitions.Count, "one profile, each definition once");
        }

        // ------------------------------------------------------------------------------------------ a first-game conversion
        const string MadeUpReport = @"{
  ""recipe"": ""Made-up conversion"",
  ""items"": [
    { ""id"": ""TestGun"", ""kind"": ""firearm_from_template"", ""name"": ""Test gun"", ""source"": ""mod"", ""nodes"": 4, ""template"": ""G17Gen3"" },
    { ""id"": ""Test_Mag"", ""kind"": ""magazine"", ""name"": ""Test magazine"", ""source"": ""mod"", ""nodes"": 2, ""template"": ""GPistol_9mm_17rd_Magazine"" },
    { ""id"": ""TestProp"", ""kind"": ""prop"", ""name"": ""Test prop"", ""source"": ""mod"", ""nodes"": 1 }
  ],
  ""skipped"": { ""OldRevolver"": ""It is a revolver, and this TubeKit version builds guns only on self-loading templates"" },
  ""arms"": {
    ""calibers"": {},
    ""fits"": {},
    ""items"": {
      ""mod:TestGun"": { ""kind"": ""gun"", ""template"": ""G17Gen3"", ""why"": ""chosen by its caliber and size"",
        ""bound"": [ ""slide: Slide (its own field)"", ""trigger: Trigger (its own field)"", ""action: lined up by its points"", ""rail:_RailMount: Mount (a mount underneath)"" ],
        ""unbound"": [ ""Hammer: the template has no hammer there"" ], ""dropped"": [ ""its sounds: the template's sounds play"" ],
        ""check"": [ ""it fires, feeds, ejects, and holds open"" ], ""placed"": ""made up"" },
      ""mod:Test.Mag"": { ""kind"": ""magazine"", ""template"": ""GPistol_9mm_17rd_Magazine"", ""why"": ""the nearest capacity"",
        ""bound"": [], ""unbound"": [], ""dropped"": [], ""check"": [] },
      ""mod:OldRevolver"": { ""kind"": ""gun"", ""template"": null, ""why"": """", ""bound"": [], ""unbound"": [], ""dropped"": [], ""check"": [] }
    },
    ""sheetsWanted"": [ ""G17Gen3"", ""GPistol_9mm_17rd_Magazine"" ]
  }
}";

        const string MadeUpChoices = @"{
  ""format"": ""tubekit.choices"",
  ""version"": 1,
  ""calibers"": { ""18"": { ""game"": ""RoundType_9x19mmParabellum"", ""own"": null } },
  ""fits"": {},
  ""items"": {
    ""mod:TestGun"": { ""template"": ""G17Gen3"", ""mainGrip"": ""converted"", ""parts"": [ { ""role"": ""slide"", ""node"": ""Slide"" } ], ""points"": { ""muzzle"": ""Muzzle"" } }
  }
}";

        [TkTest]
        static void ConversionReportAndChoices()
        {
            string dir = Ctx.Disk("conversion");
            string report = Path.Combine(dir, "report.json"), choices = Path.Combine(dir, "choices.json");
            File.WriteAllText(report, MadeUpReport);
            File.WriteAllText(choices, MadeUpChoices);

            var r = ConversionReport.Read(report);
            T.Need(r.Error == null, "the report reads: " + r.Error);
            T.Equal("TestGun,Test_Mag", string.Join(",", r.Items.Select(i => i.Id)), "the converted rounds, magazines, and guns, by their package IDs");
            var gun = r.Items[0];
            T.Equal("mod:TestGun", gun.Key, "the converter's key");
            T.Equal("firearm", gun.Kind, "a gun is a firearm template");
            T.Equal("G17Gen3", gun.Template, "its template");
            T.Equal(2, gun.PartsBound, "the parts bound: slide and trigger");
            T.Equal(2, gun.PointsBound, "the points: action and a rail");
            T.Equal(1, gun.NotBound, "the first-game parts with no part of the template");
            T.True(gun.Lines.Any(l => l.StartsWith("check in the game:", StringComparison.Ordinal)), "what to check in the game");
            T.Equal("magazine", r.Items[1].Kind, "the magazine");
            T.Equal("OldRevolver", string.Join(",", r.NotConverted.Select(kv => kv.Key)), "the item not converted");
            T.True(r.NotConverted[0].Value.Contains("revolver"), "with its reason");
            T.Equal("G17Gen3,GPistol_9mm_17rd_Magazine", string.Join(",", r.SheetsWanted), "the sheets the converter wanted");
            T.True(ConversionReport.Read(Path.Combine(dir, "none.json")).Error != null, "no report: a reason");

            // a template changed in the window: the choices file keeps every other entry
            T.Need(ConversionReport.SetTemplate(choices, "mod:TestGun", "M4A1", out string why), "the template is written: " + why);
            T.Need(ConversionReport.SetTemplate(choices, "mod:Test.Mag", "GPistol_9mm_33rd_Magazine", out why), "a new entry is written: " + why);
            var map = ConversionReport.Choices(choices);
            T.Equal("M4A1", map.TryGetValue("mod:TestGun", out var t1) ? t1 : null, "the changed template");
            T.Equal("GPistol_9mm_33rd_Magazine", map.TryGetValue("mod:Test.Mag", out var t2) ? t2 : null, "the new entry");
            var doc = TubeKit.Backend.PackageJson.Parse(File.ReadAllText(choices));
            T.Equal("tubekit.choices", doc.Get("format")?.String, "still a choices file");
            var entry = doc.Get("items").Get("mod:TestGun");
            T.Equal("slide", entry.Get("parts").Items[0].Get("role").String, "the parts are kept");
            T.Equal("Muzzle", entry.Get("points").Get("muzzle").String, "the points are kept");
            T.Equal("converted", entry.Get("mainGrip").String, "the main grip is kept");
            T.True(doc.Get("calibers").Get("18").Get("own").IsNull, "a null is kept");
            string fresh = Path.Combine(dir, "fresh", "choices.json");
            T.Need(ConversionReport.SetTemplate(fresh, "mod:X", "G17Gen3", out why), "a choices file is made when there is none: " + why);
            T.Equal("tubekit.choices", TubeKit.Backend.PackageJson.Parse(File.ReadAllText(fresh)).Get("format")?.String, "the new file is a choices file");

            // what a Convert Again needs
            var settings = new ConversionSettings { Name = "Made Up", ModPath = Path.Combine(dir, "mod.zip"), AssetFolder = "Assets/Made Up", Mine = true, GrabCopyFrom = "Laser_Nstar" };
            string file = Path.Combine(dir, "settings.json");
            settings.Save(file);
            var back = ConversionSettings.Load(file);
            T.Need(back != null, "the settings read back");
            T.True(back.Name == "Made Up" && back.ModPath == settings.ModPath && back.AssetFolder == "Assets/Made Up" && back.Mine && back.GrabCopyFrom == "Laser_Nstar" && back.RailSoundsFrom == "",
                   "the settings are the same");
            T.True(back.ChoicesFile.Replace('\\', '/').EndsWith("Assets/Made Up/Conversion/choices.json", StringComparison.Ordinal), "the choices are kept with the import: " + back.ChoicesFile);

            // the recipe names the choices file, and the project's sheets are passed when there are some
            string recipe = H3vrConvert.Recipe(Path.Combine(dir, "mod.zip"), false, false);
            var rd = TubeKit.Backend.PackageJson.Parse(recipe);
            T.Equal("choices.json", rd.Get("choices")?.String, "the recipe names the choices file beside it");
            T.True(H3vrConvert.HasSheets(SampleSheets), "a folder of sheets");
            T.False(H3vrConvert.HasSheets(Ctx.Disk("no_sheets_here")), "a folder without sheets");
        }

        // ------------------------------------------------------------------------------------------ asset folders
        [TkTest]
        static void AssetFoldersAtAnyDepth()
        {
            string three = Ctx.AssetDir + "/One/Two/Three";
            T.True(H3vrConvert.EnsureAssetFolder(three), "three new folders at once");
            T.True(AssetDatabase.IsValidFolder(three), "the project knows " + three);

            // a folder made on disk before the project knew it, as the kept conversion files once made one
            Directory.CreateDirectory(Files.Full(Ctx.AssetDir + "/OnDisk/First"));
            string below = Ctx.AssetDir + "/OnDisk/First/Second/Third";
            T.True(H3vrConvert.EnsureAssetFolder(below), "folders under one made on disk");
            T.True(AssetDatabase.IsValidFolder(below), "the project knows " + below);
            T.False(AssetDatabase.IsValidFolder(Ctx.AssetDir + "/OnDisk 1"), "no second folder of another name");

            string keep = Files.Full(Ctx.AssetDir + "/Imported/Deep/Conversion");
            T.True(H3vrConvert.EnsureDiskFolder(keep), "a disk folder inside Assets is made through the project");
            T.True(AssetDatabase.IsValidFolder(Ctx.AssetDir + "/Imported/Deep/Conversion"), "the project knows the kept files' folder");
            T.False(H3vrConvert.EnsureAssetFolder("Packages/Nowhere"), "only inside Assets");
        }

        // ------------------------------------------------------------------------------------------ pick lists
        [TkTest]
        static void PickLists()
        {
            var profile = ScriptableObject.CreateInstance<TubeKitModProfile>();
            profile.definitions.Add(new TubeKitDefinition { kind = DefinitionKind.Caliber, id = "Long9", displayName = "9x21", template = "RoundType_9x19mmParabellum" });
            profile.definitions.Add(new TubeKitDefinition { kind = DefinitionKind.MagazineFit, id = "Long9Fit", displayName = "9x21 Magazine", template = "RC_Magazine_GPistol_9mm_FullSize" });
            var list = TemplatePicks.Refs(DefinitionKind.Caliber, profile, false).Select(r => r.Value).ToList();
            T.True(list.Count >= 2 && list[0] == "template" && list[1] == "own:Long9", "a list entry: template, then the mod's own: " + string.Join(",", list));
            T.False(list.Contains("own:Long9Fit"), "a fit is not offered as a caliber");
            var single = TemplatePicks.Refs(DefinitionKind.MagazineFit, profile, true).Select(r => r.Value).ToList();
            T.Equal(",own:Long9Fit", string.Join(",", single), "a single fit: empty for the template's, or the mod's own");
            UnityEngine.Object.DestroyImmediate(profile);
            T.Equal("RoundType_9x19mmParabellum", TemplatePicks.Short("extref://footlong.base/RoundType_9x19mmParabellum"), "a game ID in its short form");

            WithSheets(SampleSheets, () =>
            {
                var sheet = TemplateSheets.Get("SamplePistol", "firearm");
                var objects = TemplatePicks.Objects(sheet);
                T.True(objects.Count > 0 && objects[0].Label.StartsWith("drawn", StringComparison.Ordinal), "drawn objects first");
                T.Equal(1, objects.Count(r => r.Value == "Slide"), "a name repeated in the template is offered once");
                T.False(objects.Any(r => r.Value == "SamplePistol"), "the root is not offered");
                T.Equal("_TopRail", string.Join(",", TemplatePicks.Rails(sheet).Select(r => r.Value)), "the rails");
                // a mount the muzzle point moves is the muzzle mount: named so in the rail list (as on a template whose
                // thread mount is a mount object beside the muzzle, which the sheet's muzzleMoves lists)
                T.False(TemplatePicks.IsMuzzleMount(sheet, "_TopRail"), "a top rail is no muzzle mount");
                sheet.Firearm.MuzzleMoves.Add("_TopRail");
                try
                {
                    T.True(TemplatePicks.IsMuzzleMount(sheet, " _TopRail "), "a mount in muzzleMoves is the muzzle mount");
                    T.True(TemplatePicks.Rails(sheet)[0].Label.StartsWith(TemplatePicks.MuzzleMountWords, StringComparison.Ordinal), "the rail list says so");
                }
                finally { sheet.Firearm.MuzzleMoves.Remove("_TopRail"); }
                T.True(TemplatePicks.Refused("firearm", "SamplePistol", out string note) == null && note == null, "a SelfLoadingFirearm by its sheet");
                T.Equal("templates,--ids,G17Gen3,M4A1,--out," + SampleSheets,
                        string.Join(",", SheetRun.Arguments(new[] { "G17Gen3", "M4A1" }).Take(5)), "Make Sheets' command into the sheet folder");
            });
        }

        // ------------------------------------------------------------------------------------------ the drawer
        [TkTest]
        static void OptionalDrawerOnAndOff()
        {
            var go = Items.Root("DrawerRound");
            var round = go.AddComponent<TubeKitRound>();
            var mag = go.AddComponent<TubeKitMagazine>();
            var so = new SerializedObject(round);
            var v = so.FindProperty("velocity");
            T.True(OptionalDrawer.IsOptional(v), "OptionalFloat is drawn by the drawer");
            T.Equal(OptionalDrawer.TemplateWord, OptionalDrawer.Shown(v), "off: template's");
            T.Equal("template's: 350.5 m/s", OptionalDrawer.Shown(v, "350.5 m/s"), "off, with the sheet's value");
            v.FindPropertyRelative("set").boolValue = true;
            v.FindPropertyRelative("value").floatValue = 380.5f;
            so.ApplyModifiedPropertiesWithoutUndo();
            T.Equal("380.5", OptionalDrawer.Shown(v, "350.5 m/s"), "on: the value");
            T.True(round.velocity.set && Mathf.Abs(round.velocity.value - 380.5f) < 1e-4f, "the component got it");
            T.Equal(EditorGUIUtility.singleLineHeight, new OptionalDrawer().GetPropertyHeight(v, GUIContent.none), "one line");

            var ms = new SerializedObject(mag);
            var cap = ms.FindProperty("capacity");
            T.True(OptionalDrawer.IsOptional(cap), "OptionalInt");
            cap.FindPropertyRelative("set").boolValue = true;
            cap.FindPropertyRelative("value").intValue = 33;
            ms.ApplyModifiedPropertiesWithoutUndo();
            T.Equal("33", OptionalDrawer.Shown(cap), "an int on");
            var spring = ms.FindProperty("spring");
            T.True(OptionalDrawer.IsOptional(spring), "OptionalBool");
            T.Equal(OptionalDrawer.DefaultWord, OptionalDrawer.Shown(spring), "a switch off: default");
            var rot = ms.FindProperty("stack").FindPropertyRelative("perRoundRotation");
            T.True(OptionalDrawer.IsOptional(rot), "OptionalRotation");
            T.Equal(OptionalDrawer.TemplateWord, OptionalDrawer.Shown(rot), "a rotation off");
            rot.FindPropertyRelative("set").boolValue = true;
            rot.FindPropertyRelative("value").quaternionValue = Quaternion.Euler(10f, 0f, 0f);
            ms.ApplyModifiedPropertiesWithoutUndo();
            T.True((OptionalDrawer.Shown(rot) ?? "").StartsWith("10", StringComparison.Ordinal), "a rotation on, as Euler angles: " + OptionalDrawer.Shown(rot));
            var pos = ms.FindProperty("stack").FindPropertyRelative("perRoundPosition");
            T.True(OptionalDrawer.IsOptional(pos), "OptionalVector3");
            UnityEngine.Object.DestroyImmediate(go);
        }
    }
}
