// Format 6: lasers, reflex sights, scopes, mounts, and the profile's mount types (FORMAT6). Each part exports to the
// fields the reader reads and imports back to a prefab that exports the same package; each check fires on a bad prefab
// and its fix makes it pass; the three starters build with no error or warning; and a package without the new parts
// keeps the version it had.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TubeKit.Backend;
using TubeKit.Unity.Editor;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace TubeKit.Unity.DevTests
{
    internal static class AttachPartsTests
    {
        // ------------------------------------------------------------------------------------------ helpers
        /// <summary>A reticle picture: a white dot on a clear background.</summary>
        static Texture2D Dot(string name, int w, int h, bool readable)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = name };
            var px = new Color32[w * h];
            float r = Math.Min(w, h) * 0.3f;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float dx = x + 0.5f - w * 0.5f, dy = y + 0.5f - h * 0.5f;
                    px[y * w + x] = dx * dx + dy * dy <= r * r ? new Color32(255, 255, 255, 255) : new Color32(0, 0, 0, 0);
                }
            t.SetPixels32(px);
            t.Apply(false, !readable);
            return t;
        }

        /// <summary>A profile saved as an asset, so a fix can change and save it, with a TubeKit that reads format 6.</summary>
        static TubeKitModProfile Profile(params string[] mountTypes)
        {
            var p = ScriptableObject.CreateInstance<TubeKitModProfile>();
            p.tubeKitVersion = ItemExporter.FormatSixVersion;
            foreach (var id in mountTypes) p.mountTypes.Add(new TubeKitMountType { id = id, displayName = id, template = "1913Rail" });
            AssetDatabase.CreateAsset(p, Ctx.AssetDir + "/Profile.asset");
            return p;
        }

        static ExportResult Build(TubeKitModProfile profile, params GameObject[] roots) =>
            Exp.Build(new ExportOptions { Source = "TubeKit tests", Profile = profile }, roots);

        static Issue ExpectBuild(ExportResult r, IssueLevel level, string what, params string[] phrases) => Issues.Expect(r.Issues, level, what, phrases);

        static void NoneOf(ExportResult r, IssueLevel level, string what, params string[] phrases) =>
            T.True(Issues.Find(r.Issues, level, phrases) == null, what + ": expected no " + level + " that mentions " + string.Join(" or ", phrases) + ", got: " + Issues.Text(r.Issues));

        /// <summary>Exports the roots to a folder, imports it, exports the prefabs again, and expects the same package.</summary>
        static void RoundTrip(string name, TubeKitModProfile profile, params GameObject[] roots)
        {
            string folder = Ctx.Disk(name);
            var e = ItemExporter.Export(roots, folder, new ExportOptions { Source = "TubeKit tests: parts", Profile = profile });
            T.Need(e != null && e.Ok && e.Folder != null, name + ": the items export: " + Issues.Text(e?.Issues));
            var diffs = PackageImporter.RoundTripDiff(folder, Ctx.AssetDir + "/" + name);
            T.Need(diffs != null, name + ": RoundTripDiff returned a list");
            File.WriteAllLines(Path.Combine(Ctx.OutDir, "roundtrip_parts_" + name + ".txt"), diffs.Count == 0 ? new[] { "no differences" } : diffs.ToArray());
            T.Empty(diffs.Where(d => !d.StartsWith("producer", StringComparison.Ordinal)), name + ": differences between the package and the export of its import");
        }

        /// <summary>A rail attachment with a laser at its front, along the attach point.</summary>
        static GameObject LaserAttachment(string id)
        {
            var root = Items.SimpleAttachment(id);
            var go = Items.Child(root, "Laser", new Vector3(0f, 0.012f, 0.031f));
            go.AddComponent<TubeKitLaser>();
            return root;
        }

        /// <summary>A rail attachment with a scope: a Quad eyepiece, a Quad objective, and a ring node.</summary>
        static GameObject ScopeAttachment(string id, out TubeKitScope scope)
        {
            var root = Items.SimpleAttachment(id);
            var glass = Mats.Plain("Glass_" + id, new Color(0.4f, 0.5f, 0.6f));
            var eye = Items.Prim(root, PrimitiveType.Quad, "Eyepiece", glass, new Vector3(0f, 0.035f, -0.07f), null, new Vector3(0.025f, 0.025f, 1f));
            var obj = Items.Prim(root, PrimitiveType.Quad, "Objective", glass, new Vector3(0f, 0.035f, 0.07f), null, new Vector3(0.025f, 0.025f, 1f));
            var ring = Items.Child(root, "Ring", new Vector3(0f, 0.035f, -0.05f));
            scope = eye.AddComponent<TubeKitScope>();
            scope.objective = obj;
            scope.ring = ring;
            return root;
        }

        // ------------------------------------------------------------------------------------------ export and import
        [TkTest]
        static void LaserExportsAndImports()
        {
            var root = LaserAttachment("PartLaser");
            var l = Items.Find(root, "Laser").GetComponent<TubeKitLaser>();
            l.copyFrom = "Laser_Nstar";
            l.color = new OptionalColor(new Color(0f, 2f, 0.5f, 1f));
            l.range = new OptionalFloat(80f);
            l.startsOn = true;
            var it = Exp.One(root, out var r);
            var n = Exp.Node(it, "Laser");
            T.Need(n.Laser != null, "the node has a laser");
            T.Equal("Laser_Nstar", n.Laser.CopyFrom, "copyFrom");
            T.Near(new[] { 0f, 2f, 0.5f, 1f }, n.Laser.Color, 1e-6f, "color");
            T.Equal((float?)80f, n.Laser.Range, "range");
            T.True(n.Laser.On, "on");
            T.Equal(PackageReader.PartsVersion, r.Checked.Version, "version");
            T.Equal(1, r.Checked.MinReader, "minReader without a mount type");
            string json = r.Build.ToJson();
            // the laser's own block: the item's grab point copies Laser_Nstar too, so the whole file has that copyFrom
            string laserJson = Block(json, "laser");
            T.True(laserJson != null && laserJson.Contains("\"color\": [0, 2, 0.5]") && laserJson.Contains("\"range\": 80") && laserJson.Contains("\"on\": true")
                   && !laserJson.Contains("\"copyFrom\""), "the laser's block has its values and its default copyFrom left out: " + (laserJson ?? json));
            RoundTrip("laser", null, LaserAttachment("PartLaserRt"));
            RoundTrip("laserSet", null, root);
        }

        [TkTest]
        static void ReflexExportsAndImports()
        {
            var root = Items.SimpleAttachment("PartReflex");
            var lens = Items.Prim(root, PrimitiveType.Quad, "Lens", Mats.Plain("Lens", Color.cyan), new Vector3(0f, 0.03f, 0f), null, new Vector3(0.02f, 0.02f, 1f));
            var rs = lens.AddComponent<TubeKitReflexSight>();
            rs.holographic = HolographicMode.On;
            rs.distance = new OptionalFloat(50f);
            rs.reticle = Dot("Dot", 64, 64, true);
            rs.reticleSize = 2.5f;
            rs.colors = new List<Color> { Color.red, new Color(0f, 1f, 0f, 0.5f) };
            rs.brightness = new List<float> { 0.5f, 1f, 2f };
            var it = Exp.One(root, out var r);
            var n = Exp.Node(it, "Lens");
            T.Need(n.Reflex != null, "the node has a reflex sight");
            T.Equal("Reflex_MicroT2", n.Reflex.CopyFrom, "copyFrom");
            T.Equal((bool?)true, n.Reflex.Holographic, "holographic");
            T.Equal((float?)50f, n.Reflex.Distance, "distance");
            T.Equal("tex/Dot.f45t", n.Reflex.Reticle, "the reticle's file");
            T.Near(2.5f, n.Reflex.ReticleSize, 1e-6f, "reticleSize");
            T.Equal(2, n.Reflex.Colors?.Count ?? 0, "colors");
            if (n.Reflex.Colors != null && n.Reflex.Colors.Count == 2) T.Near(new[] { 0f, 1f, 0f, 0.5f }, n.Reflex.Colors[1], 1e-6f, "the second color");
            T.Equal(3, n.Reflex.Brightness?.Count ?? 0, "brightness steps");
            // the mask: linear DXT5, white in the dot's middle in both RGB and alpha
            T.Need(r.Build.Files.TryGetValue("tex/Dot.f45t", out var file), "the package holds tex/Dot.f45t");
            T.True(ImportFiles.ReadTexture(file, out var h, out string why), "the reticle file reads: " + why);
            T.True(h.Linear, "the reticle file is linear");
            T.Equal((int)TextureFormat.DXT5, h.Format, "the reticle file is DXT5");
            var tex = F45T.ToTexture(file, "Dot", out why);
            if (tex != null)
            {
                var mid = tex.GetPixel(32, 32);
                var corner = tex.GetPixel(1, 1);
                T.True(mid.r > 0.9f && mid.a > 0.9f, "the dot is white and opaque in the mask: " + mid);
                T.True(corner.r < 0.1f && corner.a < 0.1f, "the clear corner is black and clear in the mask: " + corner);
                Object.DestroyImmediate(tex);
            }
            else T.Note("the reticle file could not be loaded on this graphics device: " + why);
            RoundTrip("reflex", null, root);
        }

        [TkTest]
        static void ScopeExportsAndImports()
        {
            var root = ScopeAttachment("PartScope", out var s);
            s.zoom = new OptionalRange(1.5f, 4f);
            s.fieldOfView = new OptionalFloat(12f);
            s.ringTurn = new OptionalFloat(-120f);
            s.reticle = Dot("Cross", 32, 32, true);
            var it = Exp.One(root, out var r);
            var n = Exp.Node(it, "Eyepiece");
            T.Need(n.Scope != null, "the node has a scope");
            T.Equal("Scope_VRZ_1_6x24mm", n.Scope.CopyFrom, "copyFrom");
            T.Equal("Objective", n.Scope.Objective, "objective");
            T.Equal("Ring", n.Scope.Ring, "ring");
            T.Near(new[] { 1.5f, 4f }, n.Scope.Zoom, 1e-6f, "zoom");
            T.Equal((float?)12f, n.Scope.FieldOfView, "fieldOfView");
            T.Equal((float?)-120f, n.Scope.RingTurn, "ringTurn");
            T.Equal("tex/Cross.f45t", n.Scope.Reticle, "the reticle's file");
            T.Equal(1f, n.Scope.ReticleSize, "reticleSize at its default");
            T.True(Block(r.Build.ToJson(), "scope") != null && !Block(r.Build.ToJson(), "scope").Contains("\"reticleSize\""), "reticleSize at its default is left out of the scope block");
            RoundTrip("scope", null, root);
        }

        [TkTest]
        static void MountExportsAndImports()
        {
            var root = Items.SimpleProp("PartMount");
            var go = Items.Child(root, "Rail", new Vector3(0f, 0.1f, 0f));
            var m = go.AddComponent<TubeKitMount>();
            m.length = 0.08f;
            var it = Exp.One(root, out var r);
            var n = Exp.Node(it, "Rail");
            T.Need(n.Mount != null, "the node has a mount");
            T.Equal(PackageReader.Picatinny, n.Mount.Type, "an empty Mount Type is the Picatinny rail");
            T.Near(0.08f, n.Mount.Length, 1e-6f, "length");
            T.True(Block(r.Build.ToJson(), "mount") != null && !Block(r.Build.ToJson(), "mount").Contains("\"type\""), "the mount block leaves the Picatinny type out");
            T.Equal(PackageReader.PartsVersion, r.Checked.Version, "version");
            RoundTrip("mount", null, root);

            // a mount type of the mod's own: the definition, version 6, and minReader 6, and the round trip keeps it
            var profile = Profile("Rail22");
            var own = Items.SimpleProp("PartMountOwn");
            Items.Child(own, "Rail", new Vector3(0f, 0.1f, 0f)).AddComponent<TubeKitMount>().mountType = "own:Rail22";
            var b = Build(profile, own);
            Issues.NoErrors(b.Issues, "a mount of the mod's own type");
            T.Equal(0, b.Issues.CountOf(IssueLevel.Warning), "warnings (" + Issues.Text(b.Issues) + ")");
            T.Need(b.Checked != null && b.Checked.Error == null, "the reader read it");
            T.Equal("own:Rail22", Exp.Node(b.Checked.Items[0], "Rail").Mount?.Type, "the mount's type");
            RoundTrip("mountOwn", profile, own);
        }

        [TkTest]
        static void ProfileMountTypeWritesDefinition()
        {
            var profile = Profile("Dovetail");
            profile.mountTypes[0].template = "extref://footlong.base/1913Rail";
            profile.mountTypes[0].contentId = "extref://yourname.mod/MountType/Dovetail";
            var root = Items.SimpleAttachment("DoveScope");
            root.GetComponent<TubeKitItem>().attachment.mounts = new List<string> { "own:Dovetail" };
            var r = Build(profile, root);
            Issues.NoErrors(r.Issues, "an attachment of the mod's own mount type");
            T.Equal(0, r.Issues.CountOf(IssueLevel.Warning), "warnings (" + Issues.Text(r.Issues) + ")");
            T.Need(r.Checked != null && r.Checked.Error == null, "the reader read it: " + r.Checked?.Error);
            T.Equal(PackageReader.PartsVersion, r.Checked.Version, "version");
            T.Equal(PackageReader.PartsVersion, r.Checked.MinReader, "minReader");
            var d = r.Checked.Definitions.FirstOrDefault(x => x.Kind == "mountType");
            T.Need(d != null, "a mountType definition");
            T.Equal("Dovetail", d.Id, "its id");
            T.Equal("Dovetail", d.Name, "its name");
            T.Equal("extref://footlong.base/1913Rail", d.Template, "its template");
            T.Equal("extref://yourname.mod/MountType/Dovetail", d.ContentId, "its contentId");
            T.Equal("own:Dovetail", string.Join(", ", r.Checked.Items[0].Attachment.Mounts), "the attachment's mounts");
            T.Empty(r.Checked.Warnings, "the reader's warnings");
            RoundTrip("dovetail", profile, root);
        }

        [TkTest]
        static void OlderPackagesKeepTheirVersion()
        {
            var r = Exp.Build(Items.SimpleProp("OldProp"), Items.SimpleAttachment("OldRail"));
            T.Need(r.Checked != null, "the build ran the reader");
            T.Equal(1, r.Checked.Version, "a package of props and attachments: version");
            T.Equal(1, r.Checked.MinReader, "minReader");
            var light = Items.SimpleProp("OldLamp");
            light.AddComponent<TubeKitToggle>().toggleName = "Light";
            var beam = Items.Child(light, "Beam");
            beam.AddComponent<Light>().type = LightType.Spot;
            beam.AddComponent<TubeKitShowWhen>().toggleName = "Light";
            r = Exp.Build(light);
            T.Equal(1, r.Checked?.Version ?? -1, "a prop with a light and a toggle: version");
            // a profile with an empty Mount Types list changes nothing
            var p = Profile();
            r = Build(p, Items.SimpleAttachment("OldRail2"));
            T.Equal(1, r.Checked?.Version ?? -1, "with a profile and no mount type: version");
            T.Equal(1, r.Checked?.MinReader ?? -1, "with a profile and no mount type: minReader");
        }

        static string Repo(params string[] parts)
        {
            var all = new List<string> { Ctx.ProjectFolder, "..", ".." };
            all.AddRange(parts);
            return Path.GetFullPath(Path.Combine(all.ToArray()));
        }

        /// <summary>The format 6 vectors another writer made: imported and exported again, they give the same package.</summary>
        [TkTest]
        static void RoundTripOfPartVectors()
        {
            var report = new List<string>();
            foreach (var name in new[] { "ok_parts", "ok_parts_least" })
            {
                string folder = Repo("tests", "items", "vectors", name);
                if (!T.True(File.Exists(Path.Combine(folder, "items.json")), name + ": the vector is at " + folder)) continue;
                var doc = Exp.ReadFolder(folder);
                var diffs = PackageImporter.RoundTripDiff(folder, Ctx.AssetDir + "/" + name);
                T.Need(diffs != null, name + ": RoundTripDiff returned a list");
                int parts = doc.Items.Sum(i => i.Nodes.Count(n => n.Laser != null || n.Reflex != null || n.Scope != null || n.Mount != null));
                report.Add(name + ": " + doc.Items.Count + " items, " + parts + " parts, " + (diffs.Count == 0 ? "the same" : diffs.Count + " differences"));
                report.AddRange(diffs.Select(d => "  " + d));
                T.True(parts > 0, name + ": the vector has parts");
                T.Empty(diffs, name + ": differences between the package and the export of its import");
            }
            File.WriteAllLines(Path.Combine(Ctx.OutDir, "roundtrip_part_vectors.txt"), report.ToArray());
        }

        // ------------------------------------------------------------------------------------------ checks
        [TkTest]
        static void LaserWithoutGrabPoint()
        {
            var root = Items.SimpleProp("BareLaser");
            var go = Items.Child(root, "Laser", new Vector3(0f, 0.05f, 0.06f));
            go.AddComponent<TubeKitLaser>();
            var r = Exp.Build(root);
            var i = ExpectBuild(r, IssueLevel.Warning, "a laser on an item with no grab point", "laser switch");
            Issues.ContextIs(i, go, "the laser");
            T.True(r.Checked != null && r.Checked.Items.Count == 1 && r.Checked.Items[0].Nodes.All(n => n.Laser == null), "the laser is left out of the package");
            T.Need(i != null && i.Fix != null && i.FixLabel == "Add Grab Point", "the fix is Add Grab Point");
            i.Fix();
            ExportCache.Bump();
            r = Exp.Build(root);
            NoneOf(r, IssueLevel.Warning, "after the fix", "laser switch");
            T.True(r.Checked != null && r.Checked.Items[0].Nodes.Any(n => n.Laser != null), "after the fix the laser is in the package");
        }

        [TkTest]
        static void LaserOffTheRail()
        {
            var root = LaserAttachment("Squint");
            var go = Items.Find(root, "Laser");
            go.transform.localRotation = Quaternion.Euler(0f, 20f, 0f);
            var v = ItemExporter.Validate(root);
            var i = Issues.Expect(v, IssueLevel.Warning, "a laser 20 degrees off the attach point", "degrees off");
            Issues.ContextIs(i, go, "the laser");
            T.Need(i != null && i.Fix != null && i.FixLabel == "Align With Rail", "the fix is Align With Rail");
            i.Fix();
            T.True(Quaternion.Angle(go.transform.rotation, Items.Find(root, "RailPoint").transform.rotation) < 0.01f, "the laser turned to the attach point's rotation");
            T.True(Issues.Find(ItemExporter.Validate(root), IssueLevel.Warning, "degrees off") == null, "no warning after the fix");
            // a sight's lens the same way
            var sight = ScopeAttachment("SquintScope", out var s);
            s.transform.localRotation = Quaternion.Euler(10f, 0f, 0f);
            Issues.Expect(ItemExporter.Validate(sight), IssueLevel.Warning, "a scope 10 degrees off the attach point", "degrees off");
        }

        [TkTest]
        static void TwoSights()
        {
            var root = ScopeAttachment("TwoEyes", out _);
            var extra = Items.Prim(root, PrimitiveType.Quad, "Red Dot", Mats.Plain("Dot", Color.red), new Vector3(0f, 0.06f, 0f), null, new Vector3(0.02f, 0.02f, 1f));
            extra.AddComponent<TubeKitReflexSight>();
            var r = Exp.Build(root);
            var i = ExpectBuild(r, IssueLevel.Error, "two sights in one item", "both sights");
            Issues.ContextIs(i, extra, "the second sight");
        }

        [TkTest]
        static void SightWithoutLens()
        {
            var root = Items.SimpleAttachment("Blind");
            var go = Items.Child(root, "Lens", new Vector3(0f, 0.03f, 0f));
            go.AddComponent<TubeKitReflexSight>();
            var i = ExpectBuild(Exp.Build(root), IssueLevel.Error, "a sight that draws no lens", "lens to draw");
            Issues.ContextIs(i, go, "the sight");
            // a scope's objective that draws nothing
            var scope = ScopeAttachment("BlindScope", out var s);
            s.objective = s.ring;
            ExpectBuild(Exp.Build(scope), IssueLevel.Error, "an objective that draws no mesh", "draws no mesh");
        }

        [TkTest]
        static void ObjectiveAndRingOfTheItem()
        {
            var root = ScopeAttachment("Stray", out var s);
            var outside = new GameObject("Elsewhere");
            s.objective = outside;
            ExpectBuild(Exp.Build(root), IssueLevel.Error, "an objective outside the item", "not a node of this item");
            s.objective = s.gameObject;
            ExpectBuild(Exp.Build(root), IssueLevel.Error, "the eyepiece as its own objective", "its own node");
            s.objective = Items.Find(root, "Objective");
            s.ring = s.gameObject;
            ExpectBuild(Exp.Build(root), IssueLevel.Error, "the eyepiece as its own ring", "its own node");
            s.ring = outside;
            ExpectBuild(Exp.Build(root), IssueLevel.Error, "a ring outside the item", "not a node of this item");
            s.ring = Items.Find(root, "Ring");
            Issues.NoErrors(Exp.Build(root).Issues, "with both set right");
        }

        [TkTest]
        static void ZoomChecks()
        {
            var root = ScopeAttachment("Zoomy", out var s);
            s.zoom = new OptionalRange(3f, 3f);
            var r = Exp.Build(root);
            ExpectBuild(r, IssueLevel.Info, "a ring with one zoom", "turns nothing");
            Issues.NoErrors(r.Issues, "one zoom is allowed");
            s.zoom = new OptionalRange(6f, 2f);
            ExpectBuild(Exp.Build(root), IssueLevel.Error, "the lowest zoom above the highest", "Swap");
            s.zoom = new OptionalRange(0f, 2f);
            ExpectBuild(Exp.Build(root), IssueLevel.Error, "a lowest zoom of 0", "lowest zoom of 0");
            s.zoom = new OptionalRange(1f, 4f);
            s.fieldOfView = new OptionalFloat(95f);
            ExpectBuild(Exp.Build(root), IssueLevel.Error, "a field of view of 95", "Field Of View");
            s.fieldOfView = new OptionalFloat(10f);
            s.ringTurn = new OptionalFloat(0f);
            ExpectBuild(Exp.Build(root), IssueLevel.Error, "a ring turn of 0", "Ring Turn");
        }

        [TkTest]
        static void SizesAboveZero()
        {
            var root = Items.SimpleAttachment("Tiny");
            var lens = Items.Prim(root, PrimitiveType.Quad, "Lens", Mats.Plain("Lens", Color.cyan), new Vector3(0f, 0.03f, 0f), null, new Vector3(0.02f, 0.02f, 1f));
            var rs = lens.AddComponent<TubeKitReflexSight>();
            rs.reticle = Dot("Dot", 16, 16, true);
            rs.reticleSize = 0f;
            ExpectBuild(Exp.Build(root), IssueLevel.Error, "a reticle size of 0", "Reticle Size");
            rs.reticleSize = 1f;
            rs.distance = new OptionalFloat(0f);
            ExpectBuild(Exp.Build(root), IssueLevel.Error, "a distance of 0", "Distance");
            rs.distance = new OptionalFloat(10f);
            rs.brightness = new List<float> { 1f, 0f };
            ExpectBuild(Exp.Build(root), IssueLevel.Error, "a brightness step of 0", "Brightness step");
            rs.brightness = new List<float>();
            Issues.NoErrors(Exp.Build(root).Issues, "with sizes above 0");
        }

        [TkTest]
        static void ReticleNotes()
        {
            var root = Items.SimpleAttachment("Oblong");
            var lens = Items.Prim(root, PrimitiveType.Quad, "Lens", Mats.Plain("Lens", Color.cyan), new Vector3(0f, 0.03f, 0f), null, new Vector3(0.02f, 0.02f, 1f));
            var rs = lens.AddComponent<TubeKitReflexSight>();
            rs.reticle = Dot("Wide", 64, 32, true);
            var r = Exp.Build(root);
            ExpectBuild(r, IssueLevel.Info, "a reticle that is not square", "square");
            Issues.NoErrors(r.Issues, "a wide reticle still exports");
            rs.reticle = Dot("Locked", 32, 32, false);
            ExpectBuild(Exp.Build(root), IssueLevel.Info, "a reticle that is not readable", "Read/Write");
        }

        [TkTest]
        static void UndeclaredMountType()
        {
            var profile = Profile();
            // an attachment's Mounts
            var att = Items.SimpleAttachment("Undeclared");
            att.GetComponent<TubeKitItem>().attachment.mounts = new List<string> { "own:Nope" };
            var r = Build(profile, att);
            var i = ExpectBuild(r, IssueLevel.Error, "an attachment of an undeclared mount type", "own:Nope");
            T.Need(i != null && i.Fix != null && i.FixLabel == "Declare Mount Type", "the fix is Declare Mount Type");
            i.Fix();
            T.True(profile.mountTypes.Any(m => m.id == "Nope" && m.template == "1913Rail"), "the fix added Nope, made from 1913Rail");
            r = Build(profile, att);
            NoneOf(r, IssueLevel.Error, "after the fix", "own:Nope");
            Issues.NoErrors(r.Issues, "after the fix");

            // a mount's Mount Type
            var prop = Items.SimpleProp("UndeclaredRail");
            Items.Child(prop, "Rail", new Vector3(0f, 0.1f, 0f)).AddComponent<TubeKitMount>().mountType = "own:Other";
            i = ExpectBuild(Build(profile, prop), IssueLevel.Error, "a mount of an undeclared mount type", "own:Other");
            T.Need(i != null && i.Fix != null, "the mount's check has a fix");
            i.Fix();
            Issues.NoErrors(Build(profile, prop).Issues, "the mount after the fix");

            // a gun's own rail
            var asset = Starters.Make(StarterKind.Pistol, Ctx.AssetDir + "/Pistol.prefab", "RailPistol", "Rail Pistol", null, false, out string why);
            T.Need(asset != null, "the pistol starter: " + why);
            var gun = Object.Instantiate(asset);
            gun.name = "RailPistol";
            var pt = Items.Child(gun, "TopRail", new Vector3(0f, 0.03f, 0.08f)).AddComponent<TubeKitPoint>();
            pt.role = PointRole.Rail;
            pt.ownRail = true;
            pt.railLength = 0.06f;
            pt.mountType = "own:GunRail";
            i = ExpectBuild(Build(profile, gun), IssueLevel.Error, "a gun's own rail of an undeclared mount type", "own:GunRail");
            T.Need(i != null && i.Fix != null, "the rail's check has a fix");
            i.Fix();
            NoneOf(Build(profile, gun), IssueLevel.Error, "the gun after the fix", "own:GunRail");
        }

        [TkTest]
        static void UnusedMountType()
        {
            var profile = Profile("Spare");
            var r = Build(profile, Items.SimpleProp("NoUse"));
            var i = ExpectBuild(r, IssueLevel.Warning, "a mount type nothing uses", "Spare");
            T.True(i == null || i.Context == profile, "the warning selects the profile");
        }

        [TkTest]
        static void PartsOnTemplateKinds()
        {
            var asset = Starters.Make(StarterKind.Pistol, Ctx.AssetDir + "/Pistol.prefab", "LaserPistol", "Laser Pistol", null, false, out string why);
            T.Need(asset != null, "the pistol starter: " + why);
            var gun = Object.Instantiate(asset);
            gun.name = "LaserPistol";
            var go = Items.Child(gun, "Laser", new Vector3(0f, -0.03f, 0.15f));
            go.AddComponent<TubeKitLaser>();
            var r = Exp.Build(gun);
            var i = ExpectBuild(r, IssueLevel.Warning, "a laser on a gun", "left out");
            Issues.ContextIs(i, go, "the laser");
            T.True(r.Checked == null || r.Checked.Items.All(it => it.Nodes.All(n => n.Laser == null)), "the laser is not in the package");
        }

        [TkTest]
        static void TwoPartsOnOneNode()
        {
            var root = LaserAttachment("Crowded");
            var go = Items.Find(root, "Laser");
            go.AddComponent<TubeKitMount>();
            var i = ExpectBuild(Exp.Build(root), IssueLevel.Error, "a laser and a mount on one node", "A node has one of them");
            Issues.ContextIs(i, go, "the node");
        }

        [TkTest]
        static void LaserAndToggleOnOneButton()
        {
            var root = LaserAttachment("Clash");
            var t = root.AddComponent<TubeKitToggle>();
            t.toggleName = "Light";
            t.button = ToggleButton.Secondary;
            var r = Exp.Build(root);
            var i = ExpectBuild(r, IssueLevel.Warning, "a laser and a Secondary toggle", "one press flips both");
            T.True(i == null || i.Context == t, "the warning selects the toggle");
            t.button = ToggleButton.Trigger;
            NoneOf(Exp.Build(root), IssueLevel.Warning, "with the toggle on Trigger", "one press flips both");
        }

        [TkTest]
        static void PartOnTheRoot()
        {
            var root = Items.SimpleProp("RootLaser");
            root.AddComponent<TubeKitLaser>();
            ExpectBuild(Exp.Build(root), IssueLevel.Error, "a laser on the root", "child node");
        }

        // ------------------------------------------------------------------------------------------ starters
        [TkTest]
        static void StartersPassEveryCheck()
        {
            var report = new List<string>();
            foreach (var (kind, file) in new[] { (StarterKind.RailLaser, "Rail Laser"), (StarterKind.ReflexSight, "Reflex Sight"), (StarterKind.Scope, "Scope") })
            {
                var asset = Starters.Make(kind, Ctx.AssetDir + "/" + file + ".prefab", file.Replace(" ", ""), file, null, false, out string why);
                if (!T.True(asset != null, file + ": the starter made the item: " + why)) continue;
                var v = ItemExporter.Validate(asset);
                Issues.NoErrors(v, file + " (Validate)");
                T.Equal(0, v.CountOf(IssueLevel.Warning), file + ": warnings of Validate (" + Issues.Text(v) + ")");
                var r = Exp.Build(asset);
                Issues.NoErrors(r.Issues, file + " (Build)");
                T.Equal(0, r.Issues.CountOf(IssueLevel.Warning), file + ": warnings of Build (" + Issues.Text(r.Issues) + ")");
                report.Add(file + ": " + Issues.Text(r.Issues));
                if (r.Checked == null || r.Checked.Items.Count != 1) { T.Fail(file + ": the reader read one item"); continue; }
                var it = r.Checked.Items[0];
                T.Equal(PackageReader.PartsVersion, r.Checked.Version, file + ": version");
                T.Equal("attachment", it.Kind, file + ": kind");
                T.True(it.Grab != null && it.Grab.Points.Count == 1 && it.Grab.Points[0].CopyFrom == "Laser_Nstar", file + ": one grab point copying Laser_Nstar");
                switch (kind)
                {
                    case StarterKind.RailLaser:
                        T.True(it.Nodes.Count(n => n.Laser != null) == 1, file + ": one laser");
                        T.Equal("laserlight", it.Attachment?.Kind, file + ": attachment kind");
                        break;
                    case StarterKind.ReflexSight:
                        T.True(it.Nodes.Count(n => n.Reflex != null && n.Primitive == "quad") == 1, file + ": one reflex sight on a Quad");
                        T.Equal("optic", it.Attachment?.Kind, file + ": attachment kind");
                        break;
                    default:
                        var s = it.Nodes.FirstOrDefault(n => n.Scope != null);
                        T.True(s != null && s.Primitive == "quad" && s.Scope.Objective == "Objective" && s.Scope.Ring == "Ring", file + ": a scope on a Quad with its objective and ring");
                        T.Near(new[] { 1f, 6f }, s?.Scope.Zoom, 1e-6f, file + ": zoom 1 to 6");
                        T.Equal("optic", it.Attachment?.Kind, file + ": attachment kind");
                        // a high mount: the line 75 mm over the rail, as the attachments suite needs on the game's M4A1,
                        // with the lenses and the ring on it and the base reaching up to the tube
                        var rail = asset.transform.Find("RailPoint");
                        float line = Starters.ScopeLine;
                        T.True(line >= 0.07f, "the scope's line is high enough to clear a carbine's front sight: " + line);
                        foreach (var n in new[] { "Tube", "Eyepiece", "Objective", "Ring", "Grip" })
                        {
                            var t = asset.transform.Find(n);
                            if (T.True(t != null && rail != null, file + ": has " + n))
                                T.True(Mathf.Abs(t.position.y - rail.position.y - line) < 1e-4f, file + ": " + n + " is " + line * 1000f + " mm over the rail: " + (t.position.y - rail.position.y));
                        }
                        var baseBox = asset.transform.Find("Base")?.GetComponent<BoxCollider>();
                        var tube = asset.transform.Find("Tube")?.GetComponent<CapsuleCollider>();
                        if (T.True(baseBox != null && tube != null && rail != null, file + ": a Box Collider on Base and a Capsule Collider on Tube"))
                        {
                            // a prefab asset has no physics bounds: from the shapes' unit sizes and their scales
                            var b = baseBox.transform;
                            float baseLow = b.position.y - b.lossyScale.y / 2f, baseTop = b.position.y + b.lossyScale.y / 2f;
                            float tubeLow = tube.transform.position.y - tube.transform.lossyScale.x / 2f;
                            T.True(Mathf.Abs(baseLow - rail.position.y) < 1e-4f, file + ": the base stands on the rail: " + (baseLow - rail.position.y));
                            T.True(Mathf.Abs(baseTop - tubeLow) < 1e-4f, file + ": the base reaches the tube: " + baseTop + " and " + tubeLow);
                        }
                        break;
                }
            }
            File.WriteAllLines(Path.Combine(Ctx.OutDir, "starters_parts.txt"), report.ToArray());
        }
        /// <summary>the text of the first object written as "key": { ... } in a JSON text, braces included, or null</summary>
        static string Block(string json, string key)
        {
            int at = json.IndexOf("\"" + key + "\": {", System.StringComparison.Ordinal);
            if (at < 0) return null;
            int start = json.IndexOf('{', at), depth = 0;
            bool text = false;
            for (int i = start; i < json.Length; i++)
            {
                char c = json[i];
                if (text) { if (c == '\\') i++; else if (c == '"') text = false; continue; }
                if (c == '"') text = true;
                else if (c == '{') depth++;
                else if (c == '}' && --depth == 0) return json.Substring(start, i - start + 1);
            }
            return null;
        }
    }
}
