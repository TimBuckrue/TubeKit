// A package to prefabs: the prefab against the document, component by component, the
// export of an import (the same document, texture bytes, and mesh bytes), a second import over the first, skipped
// items, the origin marker, and the same round trip on a converted package given with -tkFixture.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using TubeKit.Backend;
using TubeKit.Unity.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace TubeKit.Unity.DevTests
{
    internal static class ImportTests
    {
        const float Tol = 1e-4f;

        /// <summary>A package of two items from generated art, written to a disk folder. Returns the folder.</summary>
        internal static string WriteArtPackage(string folder, bool notShippable = false)
        {
            var art = Art.Shared;
            var b = new PackageBuild(new IssueList());
            b.Doc.Producer = ItemExporter.Producer;
            b.Doc.Source = "TubeKit tests: generated art";
            string F(string name, Color32[] px, int w, int h, F45T.Kind kind)
            {
                var bytes = F45T.FromPixels(px, w, h, kind, out string why);
                T.Need(bytes != null, "FromPixels " + name + ": " + why);
                return b.AddTextureFile(name, bytes);
            }
            b.Doc.Materials.Add(new PkgMaterial
            {
                Id = "Canvas", Base = F("canvas", Art.CanvasColorPixels(128, 128), 128, 128, F45T.Kind.ColorAlpha),
                Normal = F("canvas_n", Art.NormalFromHeight(128, 128, Art.CanvasHeight, 6f), 128, 128, F45T.Kind.Normal),
                Packed = F("canvas_p", Art.Fill(64, 32, new Color32(230, 200, 10, 255)), 64, 32, F45T.Kind.Packed),
                EmissionMap = F("glow_e", Art.EmissionPixels(100, 60), 100, 60, F45T.Kind.Emission),
                Color = new[] { 1f, 0.95f, 0.9f, 1f }, NormalScale = 0.8f, Emission = new[] { 1f, 1f, 1f, 1f }, Tiling = new[] { 2f, 2f },
            });
            b.Doc.Materials.Add(new PkgMaterial { Id = "Steel", Color = new[] { 0.4f, 0.4f, 0.42f, 1f }, Roughness = 0.35f, Metal = 1f });
            b.Doc.Materials.Add(new PkgMaterial { Id = "Glow", Color = new[] { 1f, 0.95f, 0.85f, 1f }, Blend = "additive" });
            int body = b.AddMesh(art.CanteenBody, art.CanteenBody), cap = b.AddMesh(art.CanteenCap, art.CanteenCap), cover = b.AddMesh(art.RailCover, art.RailCover);
            string click = b.AddSound(art.Click, art.Click), thud = b.AddSound(art.Thud, art.Thud);
            T.Need(body >= 0 && cap >= 0 && cover >= 0 && click != null && thud != null, "the art was added: " + Issues.Text(b.Issues));

            var canteen = new PkgItem { Id = "Canteen", Kind = "prop", Name = "Canteen", Mass = 1.1f, Drag = 0.05f, RecoilMass = 0.9f, ContentId = "extref://tubekit.test.old/Item/Canteen" };
            var nb = new PkgNode { Name = "Body", Mesh = body, CastShadows = true };
            nb.Materials.Add("Canvas");
            nb.Materials.Add("Steel");
            nb.Colliders.Add(new PkgCollider { Shape = "capsule", Center = new[] { 0f, 0.1f, 0f }, Radius = 0.05f, Height = 0.2f, Axis = 1, Surface = "WoodSpruce_48mm" });
            nb.Colliders.Add(new PkgCollider { Shape = "box", Center = new[] { 0.05f, 0.1f, 0f }, Size = new[] { 0.01f, 0.12f, 0.03f }, Surface = "WoodSpruce_48mm" });
            var nc = new PkgNode { Name = "Cap", Parent = "Body", Pos = new[] { 0f, 0.2f, 0f }, Rot = new[] { 0f, 0.38268343f, 0f, 0.92387953f }, Mesh = cap };
            nc.Materials.Add("Steel");
            nc.Colliders.Add(new PkgCollider { Shape = "sphere", Radius = 0.017f, Center = new[] { 0f, 0.01f, 0f }, Surface = "MildSteel_10mm" });
            nc.Colliders.Add(new PkgCollider { Shape = "convexMesh", Mesh = cap, Surface = "MildSteel_10mm" });
            canteen.Nodes.Add(nb);
            canteen.Nodes.Add(nc);
            canteen.Grab = new PkgGrab { TwoHanded = true };
            canteen.Grab.Points.Add(new PkgGrabPoint { Name = "Neck", Node = "Cap", CopyFrom = "LootItem_JuiceGlass", Pos = new[] { 0f, -0.03f, 0f } });
            canteen.Sounds["impact"] = thud;
            canteen.Vendo = new PkgVendo { Name = "Canteen", Type = "misc", Description = "A field canteen.", Icon = b.AddIcon("Canteen", art.Icon, art.Icon) };
            canteen.Vendo.Folders.Add("path:Tools and Toys/Field Kit");
            b.Doc.Items.Add(canteen);

            var lamp = new PkgItem { Id = "Lamp", Kind = "attachment", Name = "Rail Lamp", Mass = 0.12f };
            var hull = new PkgNode { Name = "Hull" };
            hull.Colliders.Add(new PkgCollider { Shape = "box", Center = new[] { 0f, 0.016f, 0f }, Size = new[] { 0.032f, 0.032f, 0.11f }, Surface = "MildSteel_10mm" });
            var shell = new PkgNode { Name = "Shell", Mesh = cover };
            shell.Materials.Add("Steel");
            var lb = new PkgNode { Name = "Body", Primitive = "cylinder", Pos = new[] { 0f, 0.016f, 0f }, Rot = new[] { 0.70710678f, 0f, 0f, 0.70710678f }, Scale = new[] { 0.03f, 0.05f, 0.03f } };
            lb.Materials.Add("Steel");
            var lens = new PkgNode { Name = "Lens", Parent = "Body", Primitive = "sphere", Pos = new[] { 0f, 1.01f, 0f }, Scale = new[] { 0.8f, 0.05f, 0.8f }, ShowWhen = "Light" };
            lens.Materials.Add("Glow");
            var beam = new PkgNode
            {
                Name = "Beam", Pos = new[] { 0f, 0.016f, 0.052f }, ShowWhen = "Light",
                Light = new PkgLight { Type = "spot", Color = new[] { 1f, 0.95f, 0.85f, 1f }, Intensity = 3f, Range = 40f, SpotAngle = 35f, InnerAngle = 15f, Shadows = true },
            };
            var glow = new PkgNode { Name = "Glow", Parent = "Hull", Light = new PkgLight { Type = "point", Range = 2f, Intensity = 0.5f } };
            var point = new PkgNode { Name = "RailPoint", Role = "attachPoint" };
            var sensor = new PkgNode { Name = "Sensor", Role = "mountTrigger", Pos = new[] { 0f, 0.002f, 0f } };
            sensor.Colliders.Add(new PkgCollider { Shape = "box", Size = new[] { 0.02f, 0.008f, 0.08f } });
            var front = new PkgNode { Name = "Front", Parent = "Hull", Role = "muzzle", Pos = new[] { 0f, 0.016f, 0.055f } };
            foreach (var n in new[] { hull, shell, lb, lens, beam, glow, point, sensor, front }) lamp.Nodes.Add(n);
            lamp.Toggles.Add(new PkgToggle { Name = "Light", Button = "secondary", SoundOn = click, SoundOff = click });
            lamp.Toggles.Add(new PkgToggle { Name = "Strobe", Button = "trigger", On = true, WhileAttached = false, MaxPress = 0.3f });
            lamp.Grab = new PkgGrab { Distance = false, Volume = false, PullToPalm = false, DistanceWhileKinematic = true };
            lamp.Grab.Points.Add(new PkgGrabPoint
            {
                Name = "Grip", Node = "Hull", CopyFrom = "Laser_Nstar", CopyPoint = "_MainGrip", Pos = new[] { 0f, 0.03f, -0.03f },
                Rot = new[] { 0.38268343f, 0f, 0f, 0.92387953f }, Shape = "edge", EdgeLength = 0.04f, Slide = true, Hands = "right",
                DistanceMultiplier = 1.5f, CopiesAround = 2, CopiesAxis = new[] { 0f, 0f, 1f },
            });
            lamp.Grab.Points.Add(new PkgGrabPoint { Name = "Rear", CopyFrom = "Laser_Nstar", NearOnly = true });
            lamp.Attachment = new PkgAttachment { Kind = "laserlight", RailFootprint = new[] { -0.04f, 0.04f }, RailSoundsFrom = "Laser_Nstar", AllowDirectGrab = false };
            lamp.Attachment.Mounts.Add(PackageReader.Picatinny);
            lamp.Sounds["attach"] = click;
            lamp.Sounds["detach"] = click;
            lamp.Vendo = new PkgVendo { Name = "Lamp in the VendO", Type = "attachment", Description = "A rail lamp." };
            lamp.Vendo.Folders.Add("item:Laser_Nstar");
            lamp.Vendo.Folders.Add("game:ToolsAndToys");
            lamp.Vendo.Related.Add("Canteen");
            b.Doc.Items.Add(lamp);

            var check = b.Check(out _);
            T.Need(check != null && check.Error == null && check.Skipped.Count == 0, "the generated package is good: " + check?.Error + " " + string.Join(" | ", check?.Skipped.Select(s => s.Key + ": " + s.Value) ?? new string[0]));
            if (notShippable)
                b.AddFile(ImportFiles.OriginMarker, Encoding.UTF8.GetBytes("{\n  \"shippable\": false,\n  \"reason\": \"Converted from a mod that is not the author's own.\"\n}\n"));
            b.WriteTo(folder);
            return folder;
        }

        static ImportResult Import(string pkg, string assetFolder, ImportOptions options = null)
        {
            var r = PackageImporter.Import(pkg, assetFolder, options ?? new ImportOptions());
            T.Need(r != null, "Import returned a result");
            Issues.NoErrors(r.Issues, "import");
            return r;
        }

        // ------------------------------------------------------------------------------------------ the prefab
        [TkTest]
        static void PrefabMatchesDocument()
        {
            string pkg = WriteArtPackage(Ctx.Disk("pkg"));
            var doc = Exp.ReadFolder(pkg);
            var r = Import(pkg, Ctx.AssetDir + "/Imported");
            T.Equal(Ctx.AssetDir + "/Imported", r.AssetFolder, "the asset folder");
            T.Equal(doc.Items.Count, r.Prefabs.Count, "one prefab per item");
            T.Empty(r.Skipped.Select(s => s.Key + ": " + s.Value), "skipped");
            for (int k = 0; k < Math.Min(doc.Items.Count, r.Prefabs.Count); k++)
            {
                T.True(AssetDatabase.Contains(r.Prefabs[k]), doc.Items[k].Id + ": the prefab is an asset");
                CheckPrefab(doc, doc.Items[k], r.Prefabs[k], pkg);
            }
            foreach (var sub in new[] { "Textures", "Meshes", "Materials", "Sounds", "Icons", "Items" })
                T.True(AssetDatabase.IsValidFolder(r.AssetFolder + "/" + sub), "the folder " + sub + " was made");
            T.True(File.Exists(Files.Full(r.AssetFolder + "/Textures/canvas.f45t")), "textures are copied as .f45t files");
            T.True(Files.SameBytes(File.ReadAllBytes(Path.Combine(pkg, "tex", "canvas.f45t")), File.ReadAllBytes(Files.Full(r.AssetFolder + "/Textures/canvas.f45t"))), "and copied byte for byte");
            T.True(AssetDatabase.LoadAssetAtPath<GameObject>(r.AssetFolder + "/Items/Canteen.prefab") != null, "Items/<id>.prefab");
        }

        static string Surface(GameObject go, TubeKitItem item)
        {
            var s = go.GetComponent<TubeKitSurface>();
            if (s != null && !string.IsNullOrEmpty(s.surface)) return s.surface;
            return string.IsNullOrEmpty(item.defaultSurface) ? null : item.defaultSurface;
        }

        static string Lower(Enum e) => e.ToString().ToLowerInvariant();

        /// <summary>The prefab against the document, component by component.</summary>
        internal static void CheckPrefab(PkgDoc doc, PkgItem it, GameObject prefab, string pkgFolder)
        {
            string p = it.Id + ": ";
            var item = prefab.GetComponent<TubeKitItem>();
            T.Need(item != null, p + "the root has a TubeKit Item");
            T.Equal(it.Id, item.id, p + "id");
            T.Equal(it.Name, item.displayName, p + "name");
            T.Equal(it.Kind, item.kind == ItemKind.Attachment ? "attachment" : "prop", p + "kind");
            T.Equal(it.ContentId ?? "", item.contentId ?? "", p + "contentId");
            T.Near(it.Mass, item.mass, Tol, p + "mass");
            T.Equal(it.RecoilMass.HasValue, item.overrideRecoilMass, p + "recoil mass override");
            if (it.RecoilMass.HasValue) T.Near(it.RecoilMass.Value, item.recoilMass, Tol, p + "recoilMass");
            T.Near(it.Drag, item.drag, Tol, p + "drag");
            T.Near(it.AngularDrag, item.angularDrag, Tol, p + "angularDrag");
            T.Equal(it.Gravity, item.gravity, p + "gravity");
            T.Equal(it.Kinematic, item.kinematic, p + "kinematic");
            T.Equal(it.Grab != null, item.grabbable, p + "grabbable");
            if (it.Grab != null)
            {
                T.Equal(it.Grab.Distance, item.distanceGrab, p + "distance grab");
                T.Equal(it.Grab.DistanceWhileKinematic, item.distanceGrabWhileKinematic, p + "distance grab while kinematic");
                T.Equal(it.Grab.TwoHanded, item.twoHanded, p + "two-handed");
                T.Equal(it.Grab.Volume, item.hoverVolume, p + "hover volume");
                T.Equal(it.Grab.PullToPalm, item.pullToPalm, p + "pull to palm");
            }
            T.Equal(it.Sounds.ContainsKey("attach"), item.attachSound != null, p + "attach sound");
            T.Equal(it.Sounds.ContainsKey("detach"), item.detachSound != null, p + "detach sound");
            T.Equal(it.Sounds.ContainsKey("impact"), item.impactSound != null, p + "impact sound");
            if (it.Attachment != null)
            {
                var a = item.attachment;
                T.Equal(it.Attachment.Kind, Lower(a.kind), p + "attachment kind");
                var mounts = a.mounts.Count == 0 ? new List<string> { PackageReader.Picatinny } : a.mounts;
                T.Equal(string.Join(",", it.Attachment.Mounts), string.Join(",", mounts), p + "mounts");
                T.Equal(it.Attachment.RailFootprint == null, a.autoRailFootprint, p + "auto rail footprint");
                if (it.Attachment.RailFootprint != null) T.Near(it.Attachment.RailFootprint, new[] { a.railFrom, a.railTo }, Tol, p + "rail footprint");
                T.Equal(it.Attachment.AllowDirectGrab, a.allowDirectGrab, p + "allowDirectGrab");
                T.Equal(it.Attachment.RailSoundsFrom ?? "", a.railSoundsFrom ?? "", p + "railSoundsFrom");
            }
            var v = item.vendo;
            T.Equal(it.Vendo != null, v.listed, p + "listed in the VendO");
            if (it.Vendo != null)
            {
                T.True(v.name == it.Vendo.Name || (string.IsNullOrEmpty(v.name) && it.Vendo.Name == it.Name), p + "VendO name " + it.Vendo.Name + ", got " + v.name);
                string type = v.type == VendoType.Auto ? (it.Kind == "attachment" ? "attachment" : "misc") : Lower(v.type);
                T.Equal(it.Vendo.Type, type, p + "VendO type");
                T.Equal(string.Join("|", it.Vendo.Folders), string.Join("|", v.folders), p + "VendO folders");
                T.Equal(string.Join("|", it.Vendo.Related), string.Join("|", v.related), p + "VendO related");
                T.Equal(it.Vendo.Description ?? "", v.description ?? "", p + "VendO description");
                T.Equal(it.Vendo.Icon != null, v.icon != null, p + "VendO picture");
                if (v.icon != null) T.Equal("1024 x 512", v.icon.width + " x " + v.icon.height, p + "picture size");
            }

            // toggles on the root
            var toggles = prefab.GetComponents<TubeKitToggle>();
            T.Equal(it.Toggles.Count, toggles.Length, p + "toggles");
            foreach (var t in it.Toggles)
            {
                var c = toggles.FirstOrDefault(x => x.toggleName == t.Name);
                if (!T.True(c != null, p + "a toggle named " + t.Name)) continue;
                T.Equal(t.Button, Lower(c.button), p + t.Name + ": button");
                T.Equal(t.On, c.startsOn, p + t.Name + ": on");
                T.Equal(t.WhileAttached, c.worksWhileAttached, p + t.Name + ": whileAttached");
                T.Near(t.MaxPress, c.maxPress, Tol, p + t.Name + ": maxPress");
                T.Equal(t.SoundOn != null, c.soundOn != null, p + t.Name + ": soundOn");
                T.Equal(t.SoundOff != null, c.soundOff != null, p + t.Name + ": soundOff");
            }

            // nodes
            var below = Items.Below(prefab);
            var grabObjects = below.Where(g => g.GetComponent<TubeKitGrabPoint>() != null).ToList();
            var nodeObjects = below.Except(grabObjects).ToList();
            T.Equal(it.Nodes.Count, nodeObjects.Count, p + "node GameObjects (" + string.Join(", ", nodeObjects.Select(g => g.name)) + ")");
            foreach (var n in it.Nodes)
            {
                string q = p + n.Name + ": ";
                var go = nodeObjects.FirstOrDefault(g => g.name == n.Name);
                if (!T.True(go != null, q + "a GameObject")) continue;
                var parent = go.transform.parent.gameObject;
                T.Equal(n.Parent ?? prefab.name, parent == prefab ? prefab.name : parent.name, q + "parent");
                T.Near(n.Pos, Exp.V(go.transform.localPosition), Tol, q + "pos");
                Exp.NearRot(n.Rot, Exp.Q(go.transform.localRotation), Tol, q + "rot");
                T.Near(n.Scale, Exp.V(go.transform.localScale), Tol, q + "scale");
                var mf = go.GetComponent<MeshFilter>();
                var mr = go.GetComponent<MeshRenderer>();
                if (n.Mesh.HasValue)
                {
                    var layout = doc.Mesh(n.Mesh.Value);
                    if (T.True(mf != null && mf.sharedMesh != null, q + "a mesh"))
                    {
                        T.Equal(layout.V, mf.sharedMesh.vertexCount, q + "the mesh's vertices");
                        T.Equal(layout.Sub.Count, mf.sharedMesh.subMeshCount, q + "the mesh's submeshes");
                        T.True(AssetDatabase.Contains(mf.sharedMesh), q + "the mesh is an asset");
                    }
                }
                else if (n.Primitive != null)
                {
                    T.True(mf != null && mf.sharedMesh != null && ItemPass.PrimitiveOf(mf.sharedMesh) == n.Primitive, q + "Unity's own " + n.Primitive + " mesh, got " + (mf != null && mf.sharedMesh != null ? mf.sharedMesh.name : "none"));
                }
                else T.True(mf == null || mf.sharedMesh == null, q + "no mesh");
                if (n.Mesh.HasValue || n.Primitive != null)
                {
                    if (T.True(mr != null, q + "a renderer"))
                    {
                        T.Equal(n.Materials.Count, mr.sharedMaterials.Length, q + "materials");
                        foreach (var m in mr.sharedMaterials)
                        {
                            T.True(m != null && m.shader.name == MaterialBridge.PreviewShader, q + "a material on the preview shader");
                            T.True(m != null && AssetDatabase.Contains(m), q + "the material is an asset");
                        }
                        for (int k = 0; k < Math.Min(n.Materials.Count, mr.sharedMaterials.Length); k++)
                            if (VendoMath.SafeFilePart(n.Materials[k]) == n.Materials[k])     // an unsafe ID is renamed (an accepted difference)
                                T.Equal(n.Materials[k], mr.sharedMaterials[k] ? mr.sharedMaterials[k].name : null, q + "material " + k + " in order");
                        T.Equal(n.CastShadows, mr.shadowCastingMode != ShadowCastingMode.Off, q + "castShadows");
                    }
                }
                // colliders, in order of shape
                var cols = go.GetComponents<Collider>();
                T.Equal(n.Colliders.Count, cols.Length, q + "colliders");
                string surface = Surface(go, item);
                foreach (var c in n.Colliders)
                {
                    string cq = q + c.Shape + " collider: ";
                    T.Equal(n.Colliders.FirstOrDefault(x => x.Surface != null)?.Surface, surface, cq + "surface (the node keeps its first named surface)");
                    switch (c.Shape)
                    {
                        case "box":
                            var bx = cols.OfType<BoxCollider>().FirstOrDefault(x => Vector3.Distance(x.size, new Vector3(c.Size[0], c.Size[1], c.Size[2])) < Tol);
                            if (T.True(bx != null, cq + "a box of that size")) T.Near(c.Center, Exp.V(bx.center), Tol, cq + "center");
                            break;
                        case "sphere":
                            var sp = cols.OfType<SphereCollider>().FirstOrDefault(x => Mathf.Abs(x.radius - c.Radius) < Tol);
                            if (T.True(sp != null, cq + "a sphere of that radius")) T.Near(c.Center, Exp.V(sp.center), Tol, cq + "center");
                            break;
                        case "capsule":
                            var cp = cols.OfType<CapsuleCollider>().FirstOrDefault(x => Mathf.Abs(x.radius - c.Radius) < Tol && Mathf.Abs(x.height - c.Height) < Tol);
                            if (T.True(cp != null, cq + "a capsule of that size"))
                            {
                                T.Equal(c.Axis, cp.direction, cq + "axis");
                                T.Near(c.Center, Exp.V(cp.center), Tol, cq + "center");
                            }
                            break;
                        default:
                            var mc = cols.OfType<MeshCollider>().FirstOrDefault();
                            if (T.True(mc != null && mc.sharedMesh != null, cq + "a mesh collider"))
                            {
                                T.True(mc.convex, cq + "convex");
                                T.Equal(doc.Mesh(c.Mesh.Value).V, mc.sharedMesh.vertexCount, cq + "its mesh");
                            }
                            break;
                    }
                    if (n.Role == "mountTrigger") T.True(cols.All(x => x.isTrigger), cq + "a mount sensor's colliders are triggers");
                }
                // light
                var light = go.GetComponent<Light>();
                T.Equal(n.Light != null, light != null, q + "light");
                if (n.Light != null && light != null)
                {
                    T.Equal(n.Light.Type, light.type == LightType.Spot ? "spot" : light.type == LightType.Point ? "point" : light.type.ToString(), q + "light type");
                    T.Near(n.Light.Color, new[] { light.color.r, light.color.g, light.color.b, light.color.a }, 1e-3f, q + "light color");
                    T.Near(n.Light.Intensity, light.intensity, Tol, q + "intensity");
                    T.Near(n.Light.Range, light.range, Tol, q + "range");
                    if (n.Light.Type == "spot")
                    {
                        T.Near(n.Light.SpotAngle, light.spotAngle, Tol, q + "spot angle");
                        T.Near(n.Light.InnerAngle ?? n.Light.SpotAngle * 0.6f, light.innerSpotAngle, 1e-3f, q + "inner angle");
                    }
                    T.Equal(n.Light.Shadows, light.shadows != LightShadows.None, q + "shadows");
                }
                // role and show-when
                string role = go.GetComponent<TubeKitAttachPoint>() ? "attachPoint" : go.GetComponent<TubeKitMountSensor>() ? "mountTrigger"
                            : go.GetComponent<TubeKitPoint>() is TubeKitPoint tp && tp ? Lower(tp.role) : null;
                T.Equal(n.Role, role, q + "role");
                var sw = go.GetComponent<TubeKitShowWhen>();
                T.Equal(n.ShowWhen, sw ? sw.toggleName : null, q + "showWhen");
            }

            // grab points
            int expectPoints = it.Grab?.Points.Count ?? 0;
            T.Equal(expectPoints, grabObjects.Count, p + "grab point GameObjects");
            if (it.Grab != null)
                foreach (var g in it.Grab.Points)
                {
                    string q = p + "grab point " + g.Name + ": ";
                    var go = grabObjects.FirstOrDefault(x => (string.IsNullOrEmpty(x.GetComponent<TubeKitGrabPoint>().pointName) ? x.name : x.GetComponent<TubeKitGrabPoint>().pointName) == g.Name);
                    if (!T.True(go != null, q + "a GameObject")) continue;
                    var c = go.GetComponent<TubeKitGrabPoint>();
                    var parent = go.transform.parent.gameObject;
                    T.Equal(g.Node ?? prefab.name, parent.name, q + "hangs on its node");
                    T.Near(g.Pos, Exp.V(go.transform.localPosition), Tol, q + "pos");
                    Exp.NearRot(g.Rot, Exp.Q(go.transform.localRotation), Tol, q + "rot");
                    T.Near(new[] { 1f, 1f, 1f }, Exp.V(go.transform.localScale), Tol, q + "scale 1");
                    T.Equal(g.CopyFrom, c.copyFrom, q + "copyFrom");
                    T.Equal(g.CopyPoint ?? "", c.copyPoint ?? "", q + "copyPoint");
                    T.Equal(g.Shape, Lower(c.shape), q + "shape");
                    T.Near(g.EdgeLength, c.edgeLength, Tol, q + "edgeLength");
                    T.Equal(g.Slide, c.slide, q + "slide");
                    T.Equal(g.NearOnly, c.nearOnly, q + "nearOnly");
                    T.Equal(g.Hands, Lower(c.hands), q + "hands");
                    T.Near(g.DistanceMultiplier, c.distanceMultiplier, Tol, q + "distanceMultiplier");
                    T.Equal(g.CopiesAround, c.copiesAround, q + "copiesAround");
                    T.Near(g.CopiesAxis, Exp.V(c.copiesAxis), Tol, q + "copiesAxis");
                }
        }

        // ------------------------------------------------------------------------------------------ round trip
        /// <summary>Orders what may come back in another order, so the tests' own comparison sees the content.</summary>
        internal static void Normalize(PkgDoc d)
        {
            d.Materials.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));
            d.Sounds.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));
            foreach (var it in d.Items)
            {
                it.Nodes.Sort((a, b) => string.CompareOrdinal(a.Name, b.Name));
                it.Toggles.Sort((a, b) => string.CompareOrdinal(a.Name, b.Name));
                it.Grab?.Points.Sort((a, b) => string.CompareOrdinal(a.Name, b.Name));
                foreach (var n in it.Nodes)
                {
                    // a node keeps one surface: the first named one of its colliders (an accepted difference)
                    string first = n.Colliders.FirstOrDefault(c => c.Surface != null)?.Surface;
                    foreach (var c in n.Colliders) c.Surface = first;
                }
            }
        }

        /// <summary>
        /// Every difference between a package and the export of its import: the document (the package's PkgCompare, and
        /// the tests' own comparison of the content), the texture files' bytes, and the mesh blobs' bytes. Each line
        /// starts with the item it is about, or "package".
        /// </summary>
        internal static List<string> RoundTrip(string original, string reexported, bool strict = true)
        {
            var lines = new List<string>();
            var a = Exp.ReadFolder(original);
            var b = Exp.ReadFolder(reexported);
            if (a.Error != null) { lines.Add("package: the original does not read: " + a.Error); return lines; }
            if (b.Error != null) { lines.Add("package: the export does not read: " + b.Error); return lines; }
            foreach (var s in b.Skipped) lines.Add(s.Key + ": skipped in the export: " + s.Value);
            // strict: the document itself, in the agreed order. The producer is expected to differ: the exporter is the producer.
            if (strict)
                foreach (var d in PkgCompare.Diff(a, b, 1e-4f) ?? new List<string>())
                    if (!d.StartsWith("producer", StringComparison.Ordinal)) lines.Add("PkgCompare: " + d);

            byte[] binA = File.Exists(Path.Combine(original, "meshes.bin")) ? File.ReadAllBytes(Path.Combine(original, "meshes.bin")) : new byte[0];
            byte[] binB = File.Exists(Path.Combine(reexported, "meshes.bin")) ? File.ReadAllBytes(Path.Combine(reexported, "meshes.bin")) : new byte[0];
            byte[] Blob(PkgDoc d, byte[] bin, int id)
            {
                var m = d.Mesh(id);
                return m == null ? null : Files.Slice(bin, m.Off, PackageReader.MeshBytes(m.V, m.I, m.Flags));
            }
            byte[] Tex(string folder, string rel) => rel == null ? null : File.Exists(Path.Combine(folder, rel)) ? File.ReadAllBytes(Path.Combine(folder, rel)) : null;

            foreach (var ia in a.Items)
            {
                var ib = b.Items.FirstOrDefault(x => x.Id == ia.Id);
                if (ib == null) { lines.Add(ia.Id + ": missing from the export"); continue; }
                foreach (var na in ia.Nodes)
                {
                    var nb = ib.Nodes.FirstOrDefault(x => x.Name == na.Name);
                    if (nb == null) continue;
                    if (na.Mesh.HasValue && nb.Mesh.HasValue && !Files.SameBytes(Blob(a, binA, na.Mesh.Value), Blob(b, binB, nb.Mesh.Value)))
                        lines.Add(ia.Id + ": node " + na.Name + ": the mesh blob's bytes differ");
                    for (int k = 0; k < Math.Min(na.Materials.Count, nb.Materials.Count); k++)
                    {
                        var ma = a.Material(na.Materials[k]);
                        var mb = b.Material(nb.Materials[k]);
                        if (ma == null || mb == null) continue;
                        foreach (var (slot, pa, pb) in new[] { ("base", ma.Base, mb.Base), ("normal", ma.Normal, mb.Normal), ("packed", ma.Packed, mb.Packed), ("emissionMap", ma.EmissionMap, mb.EmissionMap) })
                        {
                            if (pa == null && pb == null) continue;
                            if (!Files.SameBytes(Tex(original, pa), Tex(reexported, pb)))
                                lines.Add(ia.Id + ": material " + ma.Id + ": the " + slot + " texture's bytes differ (" + pa + " / " + pb + ")");
                        }
                    }
                }
            }
            foreach (var ib in b.Items) if (a.Items.All(x => x.Id != ib.Id)) lines.Add(ib.Id + ": in the export only");

            Normalize(a);
            Normalize(b);
            var own = DocDiff.Compare(a, b, 1e-4f, "Producer", "Meshes", "Mesh", "Base", "Normal", "Packed", "EmissionMap", "File", "Icon", "Index");
            foreach (var d in own)
            {
                string who = "package";
                if (d.StartsWith("doc.Items[", StringComparison.Ordinal))
                {
                    int end = d.IndexOf(']');
                    who = end > 10 ? d.Substring(10, end - 10) : who;
                }
                lines.Add(who + ": " + d);
            }
            return lines;
        }

        /// <summary>
        /// A package of two items made the way an author makes one: prefabs from generated art, URP materials with
        /// maps, exported by ItemExporter. Its document is in the agreed order by construction. Returns the folder.
        /// </summary>
        internal static string ExportedArtPackage(string folder)
        {
            var art = Art.Shared;
            var canvas = Mats.LitAllMaps("Canvas", art, Color.white);
            var steel = Mats.Plain("Steel", new Color(0.4f, 0.4f, 0.42f), 0.65f, 1f);
            var glow = new Material(Mats.Need(Mats.Unlit)) { name = "Glow" };
            glow.SetColor("_BaseColor", new Color(1f, 0.95f, 0.85f, 1f));
            Mats.Transparent(glow, 2);

            var canteen = Items.Root("Canteen", ItemKind.Prop, "Canteen");
            var ci = canteen.GetComponent<TubeKitItem>();
            ci.mass = 1.1f;
            ci.drag = 0.05f;
            ci.overrideRecoilMass = true;
            ci.recoilMass = 0.9f;
            ci.contentId = "extref://tubekit.test.old/Item/Canteen";
            ci.twoHanded = true;
            ci.defaultSurface = "WoodSpruce_48mm";
            ci.impactSound = art.Thud;
            ci.vendo.folders.Add("path:Tools and Toys/Field Kit");
            ci.vendo.description = "A field canteen.";
            ci.vendo.icon = art.Icon;
            var body = Items.Child(canteen, "Body");
            Items.Draw(body, art.CanteenBody, canvas, steel).shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            var capsule = body.AddComponent<CapsuleCollider>();
            capsule.center = new Vector3(0f, 0.1f, 0f);
            capsule.radius = 0.05f;
            capsule.height = 0.2f;
            var cap = Items.Child(body, "Cap", new Vector3(0f, 0.2f, 0f), Quaternion.Euler(0f, 45f, 0f));
            Items.Draw(cap, art.CanteenCap, steel);
            var sphere = cap.AddComponent<SphereCollider>();
            sphere.center = new Vector3(0f, 0.01f, 0f);
            sphere.radius = 0.017f;
            var hullMesh = cap.AddComponent<MeshCollider>();
            hullMesh.sharedMesh = art.CanteenCap;
            hullMesh.convex = true;
            cap.AddComponent<TubeKitSurface>().surface = "MildSteel_10mm";
            Items.Grab(cap, "Neck", "LootItem_JuiceGlass", new Vector3(0f, -0.03f, 0f));

            var lamp = Items.Root("Lamp", ItemKind.Attachment, "Rail Lamp");
            var li = lamp.GetComponent<TubeKitItem>();
            li.mass = 0.12f;
            li.attachSound = art.Click;
            li.detachSound = art.Click;
            li.distanceGrab = false;
            li.hoverVolume = false;
            li.pullToPalm = false;
            li.distanceGrabWhileKinematic = true;
            li.attachment.kind = AttachmentKind.LaserLight;
            li.attachment.autoRailFootprint = false;
            li.attachment.railFrom = -0.04f;
            li.attachment.railTo = 0.04f;
            li.attachment.railSoundsFrom = "Laser_Nstar";
            li.attachment.allowDirectGrab = false;
            li.vendo.name = "Lamp in the VendO";
            li.vendo.folders.Add("item:Laser_Nstar");
            li.vendo.folders.Add("game:ToolsAndToys");
            li.vendo.related.Add("Canteen");
            li.vendo.description = "A rail lamp.";
            var t1 = lamp.AddComponent<TubeKitToggle>();
            t1.toggleName = "Light";
            t1.soundOn = art.Click;
            t1.soundOff = art.Click;
            var t2 = lamp.AddComponent<TubeKitToggle>();
            t2.toggleName = "Strobe";
            t2.button = ToggleButton.Trigger;
            t2.startsOn = true;
            t2.worksWhileAttached = false;
            t2.maxPress = 0.3f;
            var hull = Items.Child(lamp, "Hull");
            Items.Box(hull, new Vector3(0f, 0.016f, 0f), new Vector3(0.032f, 0.032f, 0.11f));
            hull.AddComponent<TubeKitSurface>().surface = "MildSteel_10mm";
            var grip = Items.Grab(hull, "Grip", "Laser_Nstar", new Vector3(0f, 0.03f, -0.03f), Quaternion.Euler(45f, 0f, 0f));
            grip.copyPoint = "_MainGrip";
            grip.shape = GrabShape.Edge;
            grip.edgeLength = 0.04f;
            grip.slide = true;
            grip.hands = GrabHands.Right;
            grip.distanceMultiplier = 1.5f;
            grip.copiesAround = 2;
            grip.copiesAxis = new Vector3(0f, 0f, 1f);
            var glowNode = Items.Child(hull, "Glow");
            var point = glowNode.AddComponent<Light>();
            point.type = LightType.Point;
            point.range = 2f;
            point.intensity = 0.5f;
            Items.Child(hull, "Front", new Vector3(0f, 0.016f, 0.055f)).AddComponent<TubeKitPoint>().role = PointRole.Muzzle;
            Items.Draw(Items.Child(lamp, "Shell"), art.RailCover, steel);
            var lb = Items.Prim(lamp, PrimitiveType.Cylinder, "Body", steel, new Vector3(0f, 0.016f, 0f), Quaternion.Euler(90f, 0f, 0f), new Vector3(0.03f, 0.05f, 0.03f));
            Items.Prim(lb, PrimitiveType.Sphere, "Lens", glow, new Vector3(0f, 1.01f, 0f), null, new Vector3(0.8f, 0.05f, 0.8f)).AddComponent<TubeKitShowWhen>().toggleName = "Light";
            var beam = Items.Child(lamp, "Beam", new Vector3(0f, 0.016f, 0.052f));
            var spot = beam.AddComponent<Light>();
            spot.type = LightType.Spot;
            spot.color = new Color(1f, 0.95f, 0.85f);
            spot.intensity = 3f;
            spot.range = 40f;
            spot.spotAngle = 35f;
            spot.innerSpotAngle = 15f;
            spot.shadows = LightShadows.Soft;
            beam.AddComponent<TubeKitShowWhen>().toggleName = "Light";
            Items.Child(lamp, "RailPoint").AddComponent<TubeKitAttachPoint>();
            var sensor = Items.Child(lamp, "Sensor", new Vector3(0f, 0.002f, 0f));
            sensor.AddComponent<TubeKitMountSensor>();
            Items.Box(sensor, Vector3.zero, new Vector3(0.02f, 0.008f, 0.08f));
            var rear = Items.Grab(lamp, "Rear", "Laser_Nstar");
            rear.nearOnly = true;

            var e = ItemExporter.Export(new[] { canteen, lamp }, folder, new ExportOptions { Source = "TubeKit tests: generated art" });
            T.Need(e != null && e.Ok, "the generated items export: " + Issues.Text(e?.Issues));
            return folder;
        }

        [TkTest]
        static void ExportOfImportIsTheSame()
        {
            string pkg = ExportedArtPackage(Ctx.Disk("pkg"));
            var r = Import(pkg, Ctx.AssetDir + "/Imported");
            string again = Path.Combine(Ctx.DiskDir, "again");
            var doc = Exp.ReadFolder(pkg);
            var e = ItemExporter.Export(r.Prefabs, again, new ExportOptions { Source = doc.Source });
            T.Need(e != null && e.Ok, "the imported prefabs export: " + Issues.Text(e?.Issues));
            Issues.NoErrors(e.Issues, "export of the import");
            T.Equal(0, e.Issues.CountOf(IssueLevel.Warning), "warnings in the export of the import (" + Issues.Text(e.Issues) + ")");
            var lines = RoundTrip(pkg, again);
            File.WriteAllLines(Path.Combine(Ctx.OutDir, "roundtrip_generated.txt"), lines.Count == 0 ? new[] { "no differences" } : lines.ToArray());
            T.Empty(lines, "differences between the package and the export of its import");
        }

        [TkTest]
        static void ImportersOwnRoundTrip()
        {
            string pkg = ExportedArtPackage(Ctx.Disk("pkg"));
            var r = Import(pkg, Ctx.AssetDir + "/Imported");
            var diffs = PackageImporter.RoundTripDiff(pkg, r.AssetFolder);
            T.Need(diffs != null, "RoundTripDiff returned a list");
            T.Empty(diffs.Where(d => !d.StartsWith("producer", StringComparison.Ordinal)), "PackageImporter.RoundTripDiff");
        }

        [TkTest]
        static void HandBuiltPackageRoundTripKeepsContent()
        {
            // a document built by hand in another order than the exporter's: the content, the texture bytes, and the
            // mesh bytes come back, compared without regard to order
            string pkg = WriteArtPackage(Ctx.Disk("pkg"));
            var r = Import(pkg, Ctx.AssetDir + "/Imported");
            string again = Path.Combine(Ctx.DiskDir, "again");
            var e = ItemExporter.Export(r.Prefabs, again, new ExportOptions { Source = Exp.ReadFolder(pkg).Source });
            T.Need(e != null && e.Ok, "the imported prefabs export: " + Issues.Text(e?.Issues));
            var lines = RoundTrip(pkg, again, strict: false);
            File.WriteAllLines(Path.Combine(Ctx.OutDir, "roundtrip_handbuilt.txt"), lines.Count == 0 ? new[] { "no differences" } : lines.ToArray());
            T.Empty(lines, "differences in content between the hand-built package and the export of its import");
        }

        [TkTest]
        static void ImportTwiceKeepsGuids()
        {
            string pkg = WriteArtPackage(Ctx.Disk("pkg"));
            string folder = Ctx.AssetDir + "/Imported";
            var r1 = Import(pkg, folder);
            var before = AssetDatabase.FindAssets("", new[] { folder }).ToDictionary(g => AssetDatabase.GUIDToAssetPath(g), g => g);
            T.Need(before.Count > 0, "the first import made assets");
            var profile = ScriptableObject.CreateInstance<TubeKitModProfile>();
            profile.items.AddRange(r1.Prefabs);
            AssetDatabase.CreateAsset(profile, Ctx.AssetDir + "/Profile.asset");
            AssetDatabase.SaveAssets();
            var r2 = Import(pkg, folder, new ImportOptions { Overwrite = true });
            T.Equal(r1.Prefabs.Count, r2.Prefabs.Count, "prefabs");
            foreach (var kv in before)
                T.Equal(kv.Value, AssetDatabase.AssetPathToGUID(kv.Key), "the GUID of " + kv.Key);
            var after = AssetDatabase.FindAssets("", new[] { folder }).Select(AssetDatabase.GUIDToAssetPath).ToList();
            T.Empty(after.Where(p => !before.ContainsKey(p)), "assets the second import added");
            Resources.UnloadUnusedAssets();
            var reloaded = AssetDatabase.LoadAssetAtPath<TubeKitModProfile>(Ctx.AssetDir + "/Profile.asset");
            T.True(reloaded != null && reloaded.items.All(x => x != null), "a profile's references to the prefabs hold");
            for (int k = 0; k < r1.Prefabs.Count && k < r2.Prefabs.Count; k++)
                T.Equal(AssetDatabase.GetAssetPath(r1.Prefabs[k]), AssetDatabase.GetAssetPath(r2.Prefabs[k]), "prefab " + k + " is replaced in place");
        }

        [TkTest]
        static void ImportAddsToProfile()
        {
            string pkg = WriteArtPackage(Ctx.Disk("pkg"));
            var profile = ScriptableObject.CreateInstance<TubeKitModProfile>();
            AssetDatabase.CreateAsset(profile, Ctx.AssetDir + "/Profile.asset");
            var r = Import(pkg, Ctx.AssetDir + "/Imported", new ImportOptions { AddTo = profile });
            T.Equal(r.Prefabs.Count, profile.items.Count, "the imported items are added to the profile");
            T.True(r.Prefabs.All(profile.items.Contains), "and they are the prefabs made");
        }

        [TkTest]
        static void ImportAddsConvertedSoundsToProfile()
        {
            // the converter's sounds.json beside items.json: a converted item's own sound, kept to it
            string pkg = WriteArtPackage(Ctx.Disk("pkg"));
            var tone = new float[2205];
            for (int i = 0; i < tone.Length; i++) tone[i] = 0.3f * Mathf.Sin(2f * Mathf.PI * 330f * i / 44100f);
            Directory.CreateDirectory(Path.Combine(pkg, "sounds"));
            File.WriteAllBytes(Path.Combine(pkg, "sounds", "made_up_tone.wav"), Art.Wav(tone, 44100));
            File.WriteAllText(Path.Combine(pkg, "sounds.json"),
                "{\"format\":\"tubekit.sounds\",\"version\":1,\"replace\":[{\"sound\":\"event:/Example/Canteen/Open\"," +
                "\"files\":[\"sounds/made_up_tone.wav\"],\"items\":[\"own:Canteen\"],\"volume\":[0.9,1.1]}]}");
            var profile = ScriptableObject.CreateInstance<TubeKitModProfile>();
            AssetDatabase.CreateAsset(profile, Ctx.AssetDir + "/Profile.asset");
            string folder = Ctx.AssetDir + "/Imported";
            var r = Import(pkg, folder, new ImportOptions { AddTo = profile });
            T.Need(r.Ok, "the import works: " + Issues.Text(r.Issues));
            T.Equal(1, profile.soundReplacements.Count, "the replacement is in the profile's Sound Replacements");
            var row = profile.soundReplacements[0];
            T.Equal("event:/Example/Canteen/Open", row.sound, "its sound");
            T.Equal("own:Canteen", row.items, "kept to the converted item");
            T.Equal(new Vector2(0.9f, 1.1f), row.volume, "its volume");
            T.True(row.clips.Count == 1 && row.clips[0] != null, "its clip is imported");
            T.Equal(folder + "/Sounds/made_up_tone.wav", AssetDatabase.GetAssetPath(row.clips[0]), "beside the package's sounds");
            // importing again replaces the line in place, and adds no second one
            Import(pkg, folder, new ImportOptions { AddTo = profile, Overwrite = true });
            T.Equal(1, profile.soundReplacements.Count, "one line after a second import");
        }

        [TkTest]
        static void ReservedAndSkippedNotImported()
        {
            string pkg = Ctx.Disk("pkg");
            File.WriteAllText(Path.Combine(pkg, "items.json"),
                "{\"format\":\"tubekit.items\",\"version\":1,\"materials\":[{\"id\":\"M\"}],\"items\":[" +
                "{\"id\":\"Good\",\"kind\":\"prop\",\"name\":\"Good\",\"nodes\":[{\"name\":\"Body\",\"primitive\":\"cube\",\"materials\":[\"M\"]}]}," +
                "{\"id\":\"Bullet\",\"kind\":\"round\",\"name\":\"Bullet\",\"nodes\":[{\"name\":\"Body\"}]}," +
                "{\"id\":\"Broken\",\"kind\":\"prop\",\"name\":\"Broken\",\"nodes\":[{\"name\":\"Body\",\"scale\":[1,0,1]}]}]}");
            var r = PackageImporter.Import(pkg, Ctx.AssetDir + "/Imported", new ImportOptions());
            T.Need(r != null, "Import returned a result");
            T.Equal(1, r.Prefabs.Count, "only the good item is imported");
            var bullet = r.Skipped.FirstOrDefault(s => s.Key == "Bullet");
            // a round in a package of version 1: format 2's kinds need "version": 2
            T.True(bullet.Value != null && bullet.Value.IndexOf("version", StringComparison.OrdinalIgnoreCase) >= 0, "a kind the package's version does not have is listed with the reason: " + bullet.Value);
            var broken = r.Skipped.FirstOrDefault(s => s.Key == "Broken");
            T.True(broken.Value != null && broken.Value.Contains("scale"), "an item the reader skipped is listed with the reason: " + broken.Value);
            var ids = AssetDatabase.FindAssets("t:Prefab", new[] { Ctx.AssetDir + "/Imported" })
                .Select(g => AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(g)))
                .Select(g => { var c = g != null ? g.GetComponent<TubeKitItem>() : null; return c != null ? c.id : null; }).ToList();
            T.False(ids.Contains("Bullet") || ids.Contains("Broken"), "no prefab is made for them: " + string.Join(", ", ids));
        }

        [TkTest]
        static void BrokenPackageIsAnError()
        {
            string pkg = Ctx.Disk("pkg");
            File.WriteAllText(Path.Combine(pkg, "items.json"), "{\"format\":\"something else\",\"version\":1,\"items\":[]}");
            var r = PackageImporter.Import(pkg, Ctx.AssetDir + "/Imported", new ImportOptions());
            T.Need(r != null, "Import returned a result");
            T.False(r.Ok, "a package the reader refuses does not import");
            Issues.Expect(r.Issues, IssueLevel.Error, "the reader's reason", "format");
            T.Equal(0, r.Prefabs.Count, "no prefabs");
        }

        [TkTest]
        static void OriginKeptAndCarried()
        {
            string pkg = WriteArtPackage(Ctx.Disk("pkg"), notShippable: true);
            var r = Import(pkg, Ctx.AssetDir + "/Imported");
            T.Need(r.Record != null, "the import keeps a record");
            T.True(AssetDatabase.Contains(r.Record), "the record is an asset beside the others");
            T.Equal(false, r.Record.shippable, "the record says the content may not be shipped");
            T.True((r.Record.originJson ?? "").Contains("shippable"), "the marker is kept as it was");
            T.True(r.Prefabs.All(p => p.GetComponent<TubeKitItem>().importedFrom == r.Record), "the items point at the record");
            string notMine = Path.Combine(Ctx.DiskDir, "notmine");
            var e1 = ItemExporter.Export(r.Prefabs, notMine, new ExportOptions { ConvertedItemsAreMine = false });
            T.Need(e1 != null && e1.Ok, "export: " + Issues.Text(e1?.Issues));
            T.True(ImportFiles.ReadOrigin(notMine, out bool s1, out _) && !s1, "the export gets the marker again, not shippable");
            string mine = Path.Combine(Ctx.DiskDir, "mine");
            var e2 = ItemExporter.Export(r.Prefabs, mine, new ExportOptions { ConvertedItemsAreMine = true });
            T.Need(e2 != null && e2.Ok, "export: " + Issues.Text(e2?.Issues));
            T.True(ImportFiles.ReadOrigin(mine, out bool s2, out _) && s2, "with converted items are my own work, the marker says shippable");
        }

        [TkTest]
        static void ShippablePackageRecord()
        {
            string pkg = WriteArtPackage(Ctx.Disk("pkg"));
            var r = Import(pkg, Ctx.AssetDir + "/Imported");
            T.True(r.Record == null || r.Record.shippable, "a package without a marker is shippable");
            string out1 = Path.Combine(Ctx.DiskDir, "out");
            var e = ItemExporter.Export(r.Prefabs, out1, new ExportOptions());
            T.Need(e != null && e.Ok, "export: " + Issues.Text(e?.Issues));
            T.True(!ImportFiles.ReadOrigin(out1, out bool s, out _) || s, "its export is not marked as not shippable");
        }

        // ------------------------------------------------------------------------------------------ -tkFixture
        [TkTest]
        static void ExternalPackageRoundTrip()
        {
            var fixtures = Cli.List("-tkFixture");
            if (fixtures.Count == 0) T.Skip("no -tkFixture <folder>[,<folder>] was given: the round trip of a converted package was not run");
            foreach (var f in fixtures)
            {
                string folder = Path.GetFullPath(f);
                string name = Files.Safe(Path.GetFileName(folder.TrimEnd('\\', '/')));
                if (!T.True(File.Exists(Path.Combine(folder, "items.json")), name + ": the fixture folder has items.json")) continue;
                var report = new List<string> { "fixture: " + name };
                try
                {
                    var doc = Exp.ReadFolder(folder);
                    report.Add("items: " + doc.Items.Count + ", skipped by the reader: " + doc.Skipped.Count + ", materials: " + doc.Materials.Count + ", meshes: " + doc.Meshes.Count + ", sounds: " + doc.Sounds.Count);
                    bool marked = ImportFiles.ReadOrigin(folder, out bool shippable, out _);
                    report.Add("origin marker: " + (marked ? (shippable ? "shippable" : "not shippable") : "none"));
                    string assets = "Assets/_Local/Fixture/" + name;
                    var r = PackageImporter.Import(folder, assets, new ImportOptions());
                    T.Need(r != null, name + ": Import returned a result");
                    foreach (var i in r.Issues) report.Add("import " + i);
                    foreach (var s in r.Skipped) report.Add(s.Key + ": not imported: " + s.Value);
                    T.True(r.Ok, name + ": the import has no errors");
                    T.Equal(doc.Items.Count, r.Prefabs.Count, name + ": one prefab per item the reader read");
                    if (marked) T.True(r.Record != null && r.Record.shippable == shippable, name + ": the record keeps the marker's shippable " + shippable);
                    for (int k = 0; k < Math.Min(doc.Items.Count, r.Prefabs.Count); k++)
                    {
                        int before = T.Current.Failures.Count;
                        CheckPrefab(doc, doc.Items[k], r.Prefabs[k], folder);
                        var failed = T.Current.Failures.Skip(before).ToList();
                        report.Add(doc.Items[k].Id + ": prefab " + (failed.Count == 0 ? "matches the document" : "differs: " + string.Join(" | ", failed)));
                    }
                    string again = Path.Combine(Ctx.DiskDir, name);
                    var e = ItemExporter.Export(r.Prefabs, again, new ExportOptions { Source = doc.Source, ConvertedItemsAreMine = false });
                    T.Need(e != null, name + ": Export returned a result");
                    foreach (var i in e.Issues) report.Add("export " + i);
                    if (!T.True(e.Ok, name + ": the export of the import has no errors")) continue;
                    var lines = RoundTrip(folder, again);
                    foreach (var it in doc.Items)
                    {
                        var mine = lines.Where(l => l.StartsWith(it.Id + ":", StringComparison.Ordinal)).ToList();
                        report.Add(it.Id + ": round trip " + (mine.Count == 0 ? "the same" : mine.Count + " differences"));
                        report.AddRange(mine.Select(l => "  " + l));
                        T.Empty(mine, name + ": " + it.Id + ": round-trip differences");
                    }
                    var general = lines.Where(l => doc.Items.All(it => !l.StartsWith(it.Id + ":", StringComparison.Ordinal))).ToList();
                    report.AddRange(general.Select(l => "  " + l));
                    T.Empty(general, name + ": round-trip differences of the package");
                    // design section 7: only a record that is not shippable carries the marker into the export
                    bool againMarked = ImportFiles.ReadOrigin(again, out bool s2, out _);
                    report.Add("export's origin marker: " + (againMarked ? (s2 ? "shippable" : "not shippable") : "none"));
                    if (marked && !shippable) T.True(againMarked && !s2, name + ": the export carries the marker, not shippable");
                    else T.False(againMarked && !s2, name + ": a shippable package's export is not marked as not shippable");
                    if (marked && shippable) T.False(againMarked, name + ": a shippable record writes no marker");
                    var own = PackageImporter.RoundTripDiff(folder, r.AssetFolder);
                    report.Add("RoundTripDiff: " + (own == null || own.Count == 0 ? "the same" : own.Count + " differences"));
                    if (own != null) report.AddRange(own.Select(l => "  " + l));
                }
                finally
                {
                    File.WriteAllLines(Path.Combine(Ctx.OutDir, "fixture_" + name + ".txt"), report.ToArray());
                }
            }
        }
    }
}
