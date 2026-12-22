// Prefabs to a package: one test per mapping of a component to the package. Each builds an item as an author would,
// exports it, and looks at what TubeKit's own reader made of the package (ExportResult.Checked).
using System.IO;
using System.Linq;
using TubeKit.Backend;
using TubeKit.Unity.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace TubeKit.Unity.DevTests
{
    internal static class ExportTests
    {
        const float Tol = 1e-4f;

        [TkTest]
        static void ItemFields()
        {
            var root = Items.SimpleProp("Thing");
            var item = root.GetComponent<TubeKitItem>();
            item.displayName = "A Thing";
            item.mass = 0.75f;
            item.overrideRecoilMass = true;
            item.recoilMass = 2.5f;
            item.drag = 0.1f;
            item.angularDrag = 0.2f;
            item.gravity = false;
            item.kinematic = true;
            item.contentId = "extref://tubekit.test.old/Item/Thing";
            var it = Exp.One(root);
            T.Equal("Thing", it.Id, "id");
            T.Equal("prop", it.Kind, "kind");
            T.Equal("A Thing", it.Name, "name");
            T.Near(0.75f, it.Mass, Tol, "mass");
            T.True(it.RecoilMass.HasValue && Mathf.Abs(it.RecoilMass.Value - 2.5f) < Tol, "recoilMass 2.5, got " + it.RecoilMass);
            T.Near(0.1f, it.Drag, Tol, "drag");
            T.Near(0.2f, it.AngularDrag, Tol, "angularDrag");
            T.Equal(false, it.Gravity, "gravity");
            T.Equal(true, it.Kinematic, "kinematic");
            T.Equal("extref://tubekit.test.old/Item/Thing", it.ContentId, "contentId");
        }

        [TkTest]
        static void ItemDefaults()
        {
            var root = Items.SimpleProp("Plain");
            root.GetComponent<TubeKitItem>().overrideRecoilMass = false;
            var it = Exp.One(root);
            T.False(it.RecoilMass.HasValue, "no recoilMass without the override");
            T.Equal(null, it.ContentId, "no contentId when it is empty");
            T.Equal(true, it.Gravity, "gravity");
            T.Equal(false, it.Kinematic, "kinematic");
            T.Need(it.Grab != null, "a grabbable item has a grab part");
        }

        [TkTest]
        static void Transforms()
        {
            var root = Items.Root("Frame");
            root.transform.position = new Vector3(1f, 2f, 3f);
            root.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
            var mat = Mats.Plain("Gray", Color.gray);
            var a = Items.Prim(root, PrimitiveType.Cube, "A", mat, new Vector3(0.1f, 0.2f, 0.3f), Quaternion.Euler(10f, 20f, 30f), new Vector3(1f, 2f, 3f));
            var b = Items.Prim(a, PrimitiveType.Sphere, "B", mat, new Vector3(0f, 0.05f, 0f), Quaternion.Euler(0f, 0f, 45f), new Vector3(0.5f, 0.5f, 0.5f));
            var it = Exp.One(root);
            var na = Exp.Node(it, "A");
            var nb = Exp.Node(it, "B");
            T.Equal(null, na.Parent, "a child of the root has no parent");
            T.Equal("A", nb.Parent, "a grandchild's parent");
            T.Near(Exp.V(a.transform.localPosition), na.Pos, Tol, "A pos (the root's own position is ignored)");
            Exp.NearRot(Exp.Q(a.transform.localRotation), na.Rot, Tol, "A rot (the root's own rotation is ignored)");
            T.Near(Exp.V(a.transform.localScale), na.Scale, Tol, "A scale");
            T.Near(Exp.V(b.transform.localPosition), nb.Pos, Tol, "B pos");
            Exp.NearRot(Exp.Q(b.transform.localRotation), nb.Rot, Tol, "B rot");
            T.Near(Exp.V(b.transform.localScale), nb.Scale, Tol, "B scale");
            T.False(Exp.HasNode(it, "Frame"), "the root is not a node when it holds nothing");
            T.Equal(2, it.Nodes.Count, "nodes");
        }

        [TkTest]
        static void RootHoldingMeshGetsExtraNode()
        {
            var art = Art.Shared;
            var root = Items.Root("Bottle");
            root.transform.position = new Vector3(5f, 0f, 0f);
            root.transform.rotation = Quaternion.Euler(0f, 30f, 0f);
            var steel = Mats.Plain("Steel", new Color(0.4f, 0.4f, 0.42f), 0.6f, 1f);
            Items.Draw(root, art.CanteenCap, steel);
            root.AddComponent<SphereCollider>().radius = 0.02f;
            Items.Prim(root, PrimitiveType.Cube, "Label", steel, new Vector3(0f, 0.01f, 0.02f), null, Vector3.one * 0.01f);
            var it = Exp.One(root);
            var n = Exp.Node(it, "Bottle");
            T.True(n.Mesh.HasValue, "the root's node has the root's mesh");
            T.Equal(1, n.Colliders.Count, "the root's node has the root's collider");
            T.Near(new[] { 0f, 0f, 0f }, n.Pos, Tol, "the root's node has no position");
            Exp.NearRot(new[] { 0f, 0f, 0f, 1f }, n.Rot, Tol, "the root's node has no rotation");
            T.Near(new[] { 1f, 1f, 1f }, n.Scale, Tol, "the root's node has no scale");
            T.Equal(null, n.Parent, "the root's node hangs on the item's root");
            T.True(Exp.HasNode(it, "Label"), "the root's children are still nodes");
        }

        [TkTest]
        static void Primitives()
        {
            var root = Items.Root("Shapes");
            var mat = Mats.Plain("Gray", Color.gray);
            var kinds = new[] { (PrimitiveType.Sphere, "sphere"), (PrimitiveType.Cube, "cube"), (PrimitiveType.Cylinder, "cylinder"), (PrimitiveType.Quad, "quad"), (PrimitiveType.Capsule, "capsule") };
            foreach (var (type, name) in kinds) Items.Prim(root, type, "P_" + name, mat, Vector3.zero, null, new Vector3(0.1f, 0.2f, 0.3f));
            var it = Exp.One(root);
            foreach (var (type, name) in kinds)
            {
                var n = Exp.Node(it, "P_" + name);
                T.Equal(name, n.Primitive, "P_" + name + ": primitive");
                T.False(n.Mesh.HasValue, "P_" + name + ": no mesh with a primitive");
                T.Equal(1, n.Materials.Count, "P_" + name + ": one material");
                T.Near(new[] { 0.1f, 0.2f, 0.3f }, n.Scale, Tol, "P_" + name + ": the scale sizes it");
            }
            var r = Exp.Build(root);
            T.Equal(0, r.Checked.Meshes.Count, "built-in shapes write no mesh");
        }

        [TkTest]
        static void PrimitivesFromEitherSource()
        {
            // In Unity 6 the mesh of GameObject.CreatePrimitive (New-Sphere.fbx, New-Cylinder.fbx, New-Capsule.fbx) and the
            // built-in resources Sphere.fbx, Cylinder.fbx, and Capsule.fbx are two objects: the old ones are shapes of
            // other sizes (in the game the old cylinder is 2 x 2 x 2, the old capsule 2 x 4 x 2). Only the editor's shapes
            // export as primitives, which the game draws at the editor's size. An old shape, and a plane of either set,
            // export as the meshes they are, so they look in the game as in the editor
            var root = Items.Root("TwoSources");
            var mat = Mats.Plain("Gray", Color.gray);
            var kinds = new[] { (PrimitiveType.Sphere, "sphere", "Sphere.fbx"), (PrimitiveType.Cylinder, "cylinder", "Cylinder.fbx"), (PrimitiveType.Capsule, "capsule", "Capsule.fbx") };
            foreach (var (type, name, resource) in kinds)
            {
                Items.Prim(root, type, "Made_" + name, mat);
                var builtin = Resources.GetBuiltinResource<Mesh>(resource);
                T.Need(builtin != null, "the built-in resource " + resource);
                Items.Draw(Items.Child(root, "Builtin_" + name), builtin, mat);
            }
            Items.Prim(root, PrimitiveType.Plane, "Made_plane", mat);
            var oldPlane = Resources.GetBuiltinResource<Mesh>("Plane.fbx");
            if (oldPlane != null) Items.Draw(Items.Child(root, "Builtin_plane"), oldPlane, mat);
            var it = Exp.One(root, out var r);
            int meshes = 0;
            foreach (var (type, name, resource) in kinds)
            {
                T.Equal(name, Exp.Node(it, "Made_" + name).Primitive, "CreatePrimitive's " + name + " exports as the primitive");
                var made = root.transform.Find("Made_" + name).GetComponent<MeshFilter>().sharedMesh;
                var old = Resources.GetBuiltinResource<Mesh>(resource);
                var n = Exp.Node(it, "Builtin_" + name);
                if (old == made)
                {
                    T.Equal(name, n.Primitive, resource + " is the editor's own mesh in this Unity: it exports as the primitive");
                    continue;
                }
                T.Equal(null, n.Primitive, resource + " (" + Vec(old.bounds.size) + ") is not exported as the primitive");
                T.True(n.Mesh.HasValue, resource + " exports as the mesh it is");
                meshes++;
            }
            var plane = Exp.Node(it, "Made_plane");
            T.True(plane.Primitive == null && plane.Mesh.HasValue, "a plane, which a package has no primitive for, exports as a mesh");
            meshes++;
            if (oldPlane != null && oldPlane != root.transform.Find("Made_plane").GetComponent<MeshFilter>().sharedMesh)
            {
                var bp = Exp.Node(it, "Builtin_plane");
                T.True(bp.Primitive == null && bp.Mesh.HasValue, "Plane.fbx exports as a mesh");
                meshes++;
            }
            T.Equal(meshes, r.Checked.Meshes.Count, "a mesh is written for each old shape and each plane, none for an editor's shape");
        }

        static string Vec(Vector3 v) => v.x.ToString("0.###") + " x " + v.y.ToString("0.###") + " x " + v.z.ToString("0.###");

        [TkTest]
        static void SubmeshMaterials()
        {
            var art = Art.Shared;
            var root = Items.Root("Canteen");
            var canvas = Mats.Plain("Canvas", Color.white, 0.2f);
            var steel = Mats.Plain("Steel", new Color(0f, 0f, 1f), 0.7f, 1f);
            Items.Draw(Items.Child(root, "Body"), art.CanteenBody, canvas, steel);
            var it = Exp.One(root, out var r);
            var n = Exp.Node(it, "Body");
            T.Need(n.Mesh.HasValue, "the node has a mesh");
            var layout = r.Checked.Mesh(n.Mesh.Value);
            T.Equal(2, layout.Sub.Count, "the mesh's submeshes");
            T.Equal(2, n.Materials.Count, "one material per submesh");
            if (n.Materials.Count == 2)
            {
                T.True(n.Materials[0] != n.Materials[1], "two materials, two IDs");
                var m1 = r.Checked.Material(n.Materials[1]);
                T.Need(m1 != null, "the second material is in the package");
                T.Near(new[] { 0f, 0f, 1f, 1f }, m1.Color, 1e-3f, "the second submesh's material is Steel's color, in order");
                T.Near(1f, m1.Metal, 1e-3f, "Steel's metal");
                var m0 = r.Checked.Material(n.Materials[0]);
                T.Near(0.8f, m0 != null ? m0.Roughness : -1f, 1e-3f, "Canvas's roughness is 1 - smoothness");
            }
            T.Equal(layout.V, art.CanteenBody.vertexCount, "the mesh's vertices");
        }

        [TkTest]
        static void CastShadows()
        {
            var root = Items.Root("Shadows");
            var mat = Mats.Plain("Gray", Color.gray);
            Items.Prim(root, PrimitiveType.Cube, "On", mat).GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.On;
            Items.Prim(root, PrimitiveType.Cube, "Off", mat).GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            var it = Exp.One(root);
            T.Equal(true, Exp.Node(it, "On").CastShadows, "a renderer that casts shadows");
            T.Equal(false, Exp.Node(it, "Off").CastShadows, "a renderer that does not");
        }

        [TkTest]
        static void BoxCollider()
        {
            var root = Items.Root("Boxed");
            var n0 = Items.Child(root, "Hull", new Vector3(0f, 0.1f, 0f), null, new Vector3(2f, 2f, 2f));
            Items.Box(n0, new Vector3(0.01f, 0.02f, 0.03f), new Vector3(0.1f, 0.2f, 0.3f));
            var c = Exp.Node(Exp.One(root), "Hull").Colliders;
            T.Need(c.Count == 1, "one collider, got " + c.Count);
            T.Equal("box", c[0].Shape, "shape");
            T.Near(new[] { 0.01f, 0.02f, 0.03f }, c[0].Center, Tol, "center, in the node's space");
            T.Near(new[] { 0.1f, 0.2f, 0.3f }, c[0].Size, Tol, "size, in the node's space");
        }

        [TkTest]
        static void SphereCollider()
        {
            var root = Items.Root("Ball");
            var s = Items.Child(root, "Ball").AddComponent<UnityEngine.SphereCollider>();
            s.center = new Vector3(0f, 0.05f, 0f);
            s.radius = 0.04f;
            var c = Exp.Node(Exp.One(root), "Ball").Colliders;
            T.Need(c.Count == 1, "one collider, got " + c.Count);
            T.Equal("sphere", c[0].Shape, "shape");
            T.Near(new[] { 0f, 0.05f, 0f }, c[0].Center, Tol, "center");
            T.Near(0.04f, c[0].Radius, Tol, "radius");
        }

        [TkTest]
        static void CapsuleCollider()
        {
            var root = Items.Root("Pill");
            var s = Items.Child(root, "Pill").AddComponent<UnityEngine.CapsuleCollider>();
            s.center = new Vector3(0.01f, 0f, 0f);
            s.radius = 0.02f;
            s.height = 0.15f;
            s.direction = 0;
            var c = Exp.Node(Exp.One(root), "Pill").Colliders;
            T.Need(c.Count == 1, "one collider, got " + c.Count);
            T.Equal("capsule", c[0].Shape, "shape");
            T.Near(new[] { 0.01f, 0f, 0f }, c[0].Center, Tol, "center");
            T.Near(0.02f, c[0].Radius, Tol, "radius");
            T.Near(0.15f, c[0].Height, Tol, "height");
            T.Equal(0, c[0].Axis, "axis (x)");
        }

        [TkTest]
        static void ConvexMeshCollider()
        {
            var art = Art.Shared;
            var root = Items.Root("Hull");
            var go = Items.Child(root, "Shell");
            var mc = go.AddComponent<MeshCollider>();
            mc.sharedMesh = art.CanteenCap;
            mc.convex = true;
            var it = Exp.One(root, out var r);
            var c = Exp.Node(it, "Shell").Colliders;
            T.Need(c.Count == 1, "one collider, got " + c.Count);
            T.Equal("convexMesh", c[0].Shape, "shape");
            T.Need(c[0].Mesh.HasValue, "the collider names a mesh");
            var layout = r.Checked.Mesh(c[0].Mesh.Value);
            T.Need(layout != null, "the collider's mesh is in the package");
            T.Equal(art.CanteenCap.vertexCount, layout.V, "the collider's mesh");
        }

        [TkTest]
        static void SurfacesPerObjectAndDefault()
        {
            var root = Items.Root("Surfaced");
            root.GetComponent<TubeKitItem>().defaultSurface = "WoodSpruce_48mm";
            var steel = Items.Child(root, "Steel");
            Items.Box(steel, Vector3.zero, Vector3.one * 0.1f);
            steel.AddComponent<UnityEngine.SphereCollider>().radius = 0.05f;
            steel.AddComponent<TubeKitSurface>().surface = "MildSteel_10mm";
            var wood = Items.Child(root, "Wood");
            Items.Box(wood, Vector3.zero, Vector3.one * 0.1f);
            var it = Exp.One(root);
            foreach (var c in Exp.Node(it, "Steel").Colliders) T.Equal("MildSteel_10mm", c.Surface, "a collider with a TubeKit Surface on its object");
            T.Equal("WoodSpruce_48mm", Exp.Node(it, "Wood").Colliders.FirstOrDefault()?.Surface, "a collider without one takes the item's default");
        }

        [TkTest]
        static void SurfaceNoneIsNull()
        {
            var root = Items.Root("Bare");
            Items.Box(Items.Child(root, "Body"), Vector3.zero, Vector3.one * 0.1f);
            T.Equal(null, Exp.Node(Exp.One(root), "Body").Colliders.FirstOrDefault()?.Surface, "no surface and no default: the game's default (null)");
        }

        [TkTest]
        static void SpotLight()
        {
            var root = Items.Root("Torch");
            var go = Items.Child(root, "Beam", new Vector3(0f, 0.016f, 0.052f));
            var l = go.AddComponent<Light>();
            l.type = LightType.Spot;
            l.color = new Color(1f, 0.5f, 0.25f);
            l.intensity = 3f;
            l.range = 40f;
            l.spotAngle = 35f;
            l.innerSpotAngle = 20f;
            l.shadows = LightShadows.Soft;
            var n = Exp.Node(Exp.One(root), "Beam");
            T.Need(n.Light != null, "the node has a light");
            T.Equal("spot", n.Light.Type, "type");
            T.Near(new[] { 1f, 0.5f, 0.25f, 1f }, n.Light.Color, 1e-3f, "color, as set on the light");
            T.Near(3f, n.Light.Intensity, Tol, "intensity");
            T.Near(40f, n.Light.Range, Tol, "range");
            T.Near(35f, n.Light.SpotAngle, Tol, "spotAngle");
            T.True(n.Light.InnerAngle.HasValue && Mathf.Abs(n.Light.InnerAngle.Value - 20f) < 1e-3f, "innerAngle 20, got " + n.Light.InnerAngle);
            T.Equal(true, n.Light.Shadows, "shadows");
        }

        [TkTest]
        static void SpotLightDefaultInnerAngle()
        {
            var root = Items.Root("Torch");
            var l = Items.Child(root, "Beam").AddComponent<Light>();
            l.type = LightType.Spot;
            l.spotAngle = 40f;
            l.innerSpotAngle = 24f;    // 0.6 of the spot angle: the format's default
            l.shadows = LightShadows.None;
            var n = Exp.Node(Exp.One(root), "Beam");
            T.Need(n.Light != null, "the node has a light");
            T.False(n.Light.InnerAngle.HasValue, "an inner angle of 0.6 of the spot angle is written as none");
            T.Equal(false, n.Light.Shadows, "no shadows");
        }

        [TkTest]
        static void PointLight()
        {
            var root = Items.Root("Bulb");
            var l = Items.Child(root, "Glow").AddComponent<Light>();
            l.type = LightType.Point;
            l.range = 5f;
            l.intensity = 2f;
            var n = Exp.Node(Exp.One(root), "Glow");
            T.Need(n.Light != null, "the node has a light");
            T.Equal("point", n.Light.Type, "type");
            T.Near(5f, n.Light.Range, Tol, "range");
            T.Near(2f, n.Light.Intensity, Tol, "intensity");
        }

        [TkTest]
        static void Roles()
        {
            var root = Items.SimpleAttachment("Roles");
            var mat = Mats.Plain("Gray", Color.gray);
            Items.Child(root, "Front").AddComponent<TubeKitPoint>().role = PointRole.Muzzle;
            Items.Child(root, "Mag").AddComponent<TubeKitPoint>().role = PointRole.Magazine;
            Items.Child(root, "Port").AddComponent<TubeKitPoint>().role = PointRole.Ejection;
            var it = Exp.One(root);
            T.Equal("attachPoint", Exp.Node(it, "RailPoint").Role, "TubeKit Attach Point");
            T.Equal("mountTrigger", Exp.Node(it, "Sensor").Role, "TubeKit Mount Sensor");
            T.Equal("muzzle", Exp.Node(it, "Front").Role, "TubeKit Point, muzzle");
            T.Equal("magazine", Exp.Node(it, "Mag").Role, "TubeKit Point, magazine");
            T.Equal("ejection", Exp.Node(it, "Port").Role, "TubeKit Point, ejection");
            T.Equal(null, Exp.Node(it, "Body").Role, "a node without a role");
        }

        [TkTest]
        static void MountSensorCollidersAreTheTrigger()
        {
            var root = Items.SimpleAttachment("Sensing");
            var sensor = Items.Find(root, "Sensor");
            sensor.GetComponent<UnityEngine.BoxCollider>().isTrigger = false;
            var it = Exp.One(root);
            var c = Exp.Node(it, "Sensor").Colliders;
            T.Equal(1, c.Count, "the sensor's box is written though it is not marked as a trigger");
            T.Equal("box", c.FirstOrDefault()?.Shape, "its shape");
            T.Near(new[] { 0.02f, 0.008f, 0.05f }, c.FirstOrDefault()?.Size, Tol, "its size");
        }

        [TkTest]
        static void OtherTriggersLeftOut()
        {
            var root = Items.SimpleProp("Triggered");
            var zone = Items.Child(root, "Zone");
            Items.Box(zone, Vector3.zero, Vector3.one * 0.2f).isTrigger = true;
            var r = Exp.Build(root);
            Issues.NoErrors(r.Issues, "export");
            Issues.Expect(r.Issues, IssueLevel.Warning, "a trigger collider that is not a mount sensor's", "trigger");
            T.Need(r.Checked != null && r.Checked.Items.Count == 1, "the item was written");
            var zoneNode = r.Checked.Items[0].Nodes.FirstOrDefault(n => n.Name == "Zone");
            T.True(zoneNode == null || zoneNode.Colliders.Count == 0, "the trigger collider is left out");
        }

        [TkTest]
        static void TogglesAndShowWhen()
        {
            var art = Art.Shared;
            var root = Items.SimpleAttachment("Switchy");
            var t1 = root.AddComponent<TubeKitToggle>();
            t1.toggleName = "Light";
            t1.button = ToggleButton.Trigger;
            t1.startsOn = true;
            t1.worksWhileAttached = false;
            t1.maxPress = 0.4f;
            t1.soundOn = art.Click;
            t1.soundOff = art.Thud;
            var t2 = root.AddComponent<TubeKitToggle>();
            t2.toggleName = "Laser";
            var lens = Items.Prim(root, PrimitiveType.Sphere, "Lens", Mats.Plain("Lens", Color.white), new Vector3(0f, 0.012f, 0.03f), null, Vector3.one * 0.01f);
            lens.AddComponent<TubeKitShowWhen>().toggleName = "Light";
            var it = Exp.One(root, out var r);
            T.Equal(2, it.Toggles.Count, "toggles");
            var a = it.Toggles.FirstOrDefault(x => x.Name == "Light");
            T.Need(a != null, "the toggle Light");
            T.Equal("trigger", a.Button, "button");
            T.Equal(true, a.On, "on");
            T.Equal(false, a.WhileAttached, "whileAttached");
            T.Near(0.4f, a.MaxPress, Tol, "maxPress");
            T.True(a.SoundOn != null && r.Checked.Sound(a.SoundOn) != null, "soundOn names a sound of the package");
            T.True(a.SoundOff != null && r.Checked.Sound(a.SoundOff) != null && a.SoundOff != a.SoundOn, "soundOff names another sound");
            var b = it.Toggles.FirstOrDefault(x => x.Name == "Laser");
            T.Need(b != null, "the toggle Laser");
            T.Equal("secondary", b.Button, "a default toggle's button");
            T.Equal(false, b.On, "a default toggle is off");
            T.Equal(true, b.WhileAttached, "a default toggle works while attached");
            T.Equal(null, b.SoundOn, "a toggle without sounds");
            T.Equal("Light", Exp.Node(it, "Lens").ShowWhen, "showWhen");
            T.Equal(null, Exp.Node(it, "Body").ShowWhen, "a node without Show When");
        }

        [TkTest]
        static void GrabFlags()
        {
            var root = Items.SimpleProp("Grabby");
            var item = root.GetComponent<TubeKitItem>();
            item.distanceGrab = false;
            item.distanceGrabWhileKinematic = true;
            item.twoHanded = true;
            item.hoverVolume = false;
            item.pullToPalm = false;
            var g = Exp.One(root).Grab;
            T.Need(g != null, "a grab part");
            T.Equal(false, g.Distance, "distance");
            T.Equal(true, g.DistanceWhileKinematic, "distanceWhileKinematic");
            T.Equal(true, g.TwoHanded, "twoHanded");
            T.Equal(false, g.Volume, "volume");
            T.Equal(false, g.PullToPalm, "pullToPalm");
        }

        [TkTest]
        static void NotGrabbable()
        {
            var root = Items.SimpleProp("Fixed");
            root.GetComponent<TubeKitItem>().grabbable = false;
            T.Equal(null, Exp.One(root).Grab, "no hand can take it: grab is null");
        }

        [TkTest]
        static void GrabPoints()
        {
            var root = Items.SimpleProp("Held");
            var body = Items.Find(root, "Body");
            var g = Items.Grab(body, "Grip", "Laser_Nstar", new Vector3(0f, 0.03f, -0.03f), Quaternion.Euler(45f, 0f, 0f));
            g.copyPoint = "_MainGrip";
            g.shape = GrabShape.Edge;
            g.edgeLength = 0.05f;
            g.slide = true;
            g.nearOnly = true;
            g.hands = GrabHands.Left;
            g.distanceMultiplier = 2f;
            g.copiesAround = 4;
            g.copiesAxis = new Vector3(0f, 0f, 1f);
            var rear = Items.Grab(root, "RearObject", "LootItem_JuiceGlass", new Vector3(0f, 0f, -0.05f));
            rear.pointName = "Rear";
            var it = Exp.One(root);
            T.Need(it.Grab != null, "a grab part");
            T.Equal(2, it.Grab.Points.Count, "grab points");
            var p = it.Grab.Points.FirstOrDefault(x => x.Name == "Grip");
            T.Need(p != null, "a grab point named as its GameObject when its name is empty");
            T.Equal("Body", p.Node, "node: the parent's node");
            T.Equal("Laser_Nstar", p.CopyFrom, "copyFrom");
            T.Equal("_MainGrip", p.CopyPoint, "copyPoint");
            T.Near(new[] { 0f, 0.03f, -0.03f }, p.Pos, Tol, "pos in the node's space");
            Exp.NearRot(Exp.Q(Quaternion.Euler(45f, 0f, 0f)), p.Rot, Tol, "rot in the node's space");
            T.Equal("edge", p.Shape, "shape");
            T.Near(0.05f, p.EdgeLength, Tol, "edgeLength");
            T.Equal(true, p.Slide, "slide");
            T.Equal(true, p.NearOnly, "nearOnly");
            T.Equal("left", p.Hands, "hands");
            T.Near(2f, p.DistanceMultiplier, Tol, "distanceMultiplier");
            T.Equal(4, p.CopiesAround, "copiesAround");
            T.Near(new[] { 0f, 0f, 1f }, p.CopiesAxis, Tol, "copiesAxis");
            var q = it.Grab.Points.FirstOrDefault(x => x.Name == "Rear");
            T.Need(q != null, "a grab point named by its point name");
            T.Equal(null, q.Node, "a grab point on the root hangs on the root");
            T.Equal(null, q.CopyPoint, "an empty copyPoint is null");
            T.Equal("point", q.Shape, "default shape");
            T.Equal("both", q.Hands, "default hands");
            T.False(Exp.HasNode(it, "Grip") || Exp.HasNode(it, "RearObject"), "a grab point is not a node");
        }

        [TkTest]
        static void AttachmentFields()
        {
            var root = Items.SimpleAttachment("Scope");
            var a = root.GetComponent<TubeKitItem>().attachment;
            a.kind = AttachmentKind.Optic;
            a.mounts = new System.Collections.Generic.List<string> { PackageReader.Picatinny, "own:SmallRail" };
            a.autoRailFootprint = false;
            a.railFrom = -0.03f;
            a.railTo = 0.04f;
            a.allowDirectGrab = false;
            a.railSoundsFrom = "Laser_Nstar";
            var it = Exp.One(root);
            T.Equal("attachment", it.Kind, "kind");
            T.Need(it.Attachment != null, "an attachment part");
            T.Equal("optic", it.Attachment.Kind, "attachment kind");
            T.Equal(string.Join(",", PackageReader.Picatinny, "own:SmallRail"), string.Join(",", it.Attachment.Mounts), "mounts");
            T.Near(new[] { -0.03f, 0.04f }, it.Attachment.RailFootprint, Tol, "railFootprint");
            T.Equal(false, it.Attachment.AllowDirectGrab, "allowDirectGrab");
            T.Equal("Laser_Nstar", it.Attachment.RailSoundsFrom, "railSoundsFrom");
        }

        [TkTest]
        static void AttachmentDefaults()
        {
            var root = Items.SimpleAttachment("Cover");
            var a = root.GetComponent<TubeKitItem>().attachment;
            a.kind = AttachmentKind.LaserLight;
            a.mounts.Clear();
            a.autoRailFootprint = true;
            a.railSoundsFrom = "";
            var it = Exp.One(root);
            T.Need(it.Attachment != null, "an attachment part");
            T.Equal("laserlight", it.Attachment.Kind, "attachment kind");
            T.Equal(PackageReader.Picatinny, string.Join(",", it.Attachment.Mounts), "no mounts means the Picatinny rail");
            T.Equal(null, it.Attachment.RailFootprint, "the drawn length: railFootprint null");
            T.Equal(null, it.Attachment.RailSoundsFrom, "no rail sounds");
            T.Equal(true, it.Attachment.AllowDirectGrab, "allowDirectGrab");
        }

        [TkTest]
        static void Sounds()
        {
            var art = Art.Shared;
            var root = Items.SimpleAttachment("Noisy");
            var item = root.GetComponent<TubeKitItem>();
            item.attachSound = art.Click;
            item.detachSound = art.Click;
            item.impactSound = art.Thud;
            var it = Exp.One(root, out var r);
            T.True(it.Sounds.ContainsKey("attach") && it.Sounds.ContainsKey("detach") && it.Sounds.ContainsKey("impact"), "attach, detach, and impact are set: " + string.Join(", ", it.Sounds.Keys));
            if (it.Sounds.Count == 3)
            {
                T.Equal(it.Sounds["attach"], it.Sounds["detach"], "one clip for two events is one sound");
                T.True(it.Sounds["impact"] != it.Sounds["attach"], "another clip is another sound");
            }
            T.Equal(2, r.Checked.Sounds.Count, "sounds in the package");
            foreach (var s in r.Checked.Sounds)
                T.True(r.Build.Files.TryGetValue(s.File, out var wav) && WavReader.Decode(wav, out _) != null, "the sound " + s.Id + " is a WAV file the game reads");
        }

        [TkTest]
        static void NoSounds()
        {
            T.Equal(0, Exp.One(Items.SimpleProp("Quiet")).Sounds.Count, "an item without clips has no sounds");
        }

        [TkTest]
        static void VendoFields()
        {
            var root = Items.SimpleProp("Listed");
            var v = root.GetComponent<TubeKitItem>().vendo;
            v.listed = true;
            v.name = "Shown Name";
            v.type = VendoType.Tool;
            v.folders = new System.Collections.Generic.List<string> { "path:Tools and Toys/Tests", "game:ToolsAndToys" };
            v.related = new System.Collections.Generic.List<string> { "Laser_Nstar" };
            v.description = "A test item.";
            v.icon = Art.Shared.Icon;
            var it = Exp.One(root, out var r);
            T.Need(it.Vendo != null, "a VendO part");
            T.Equal("Shown Name", it.Vendo.Name, "name");
            T.Equal("tool", it.Vendo.Type, "type");
            T.Equal("path:Tools and Toys/Tests|game:ToolsAndToys", string.Join("|", it.Vendo.Folders), "folders, in order");
            T.Equal("Laser_Nstar", string.Join("|", it.Vendo.Related), "related");
            T.Equal("A test item.", it.Vendo.Description, "description");
            T.Equal("icons/Listed.png", it.Vendo.Icon, "icon");
            T.True(it.Vendo.Icon != null && r.Build.Files.ContainsKey(it.Vendo.Icon), "the picture is in the package");
            if (it.Vendo.Icon != null && r.Build.Files.TryGetValue(it.Vendo.Icon, out var png))
            {
                Pixels.DecodePng(png, out int w, out int h);
                T.Equal("1024 x 512", w + " x " + h, "the picture's size");
            }
        }

        [TkTest]
        static void VendoDefaults()
        {
            var prop = Items.SimpleProp("Prop");
            var it = Exp.One(prop);
            T.Need(it.Vendo != null, "a listed item has a VendO part");
            T.Equal("Prop", it.Vendo.Name, "an empty name is the item's name");
            T.Equal("misc", it.Vendo.Type, "Auto on a prop is misc");
            T.Equal(null, it.Vendo.Icon, "no picture: TubeKit draws one (icon null)");
            var att = Items.SimpleAttachment("Att");
            T.Equal("attachment", Exp.One(att).Vendo?.Type, "Auto on an attachment is attachment");
        }

        [TkTest]
        static void VendoNotListed()
        {
            var root = Items.SimpleProp("Hidden");
            root.GetComponent<TubeKitItem>().vendo.listed = false;
            T.Equal(null, Exp.One(root).Vendo, "an item the VendO does not list has vendo null");
        }

        [TkTest]
        static void SharedAssetsWrittenOnce()
        {
            var art = Art.Shared;
            var lit = Mats.LitAllMaps("Shared", art, Color.white);
            var other = new Material(lit) { name = "SharedToo" };
            other.SetColor("_BaseColor", new Color(1f, 0f, 0f));
            GameObject Make(string id)
            {
                var root = Items.Root(id);
                Items.Draw(Items.Child(root, "Body"), art.CanteenCap, lit);
                Items.Draw(Items.Child(root, "Copy"), art.CanteenCap, other);
                root.GetComponent<TubeKitItem>().impactSound = art.Thud;
                return root;
            }
            var r = Exp.Build(Make("One"), Make("Two"));
            Issues.NoErrors(r.Issues, "export");
            T.Need(r.Checked != null && r.Checked.Error == null, "the package was read");
            T.Equal(2, r.Checked.Items.Count, "items");
            T.Equal(1, r.Checked.Meshes.Count, "one mesh used by four nodes is written once");
            T.Equal(2, r.Checked.Materials.Count, "two materials used by two items are written once each");
            T.Equal(1, r.Checked.Sounds.Count, "one clip used by two items is written once");
            var bases = r.Checked.Materials.Select(m => m.Base).Distinct().ToList();
            T.Equal(1, bases.Count, "two materials with the same base map name one file");
            int maps = r.Checked.Materials.Sum(m => new[] { m.Base, m.Normal, m.Packed, m.EmissionMap }.Count(x => x != null));
            int files = r.Build.Files.Keys.Count(k => k.EndsWith(".f45t"));
            T.True(files <= 4 && files < maps, "the same texture is written once: " + files + " files for " + maps + " map slots");
        }

        [TkTest]
        static void InactiveAndEditorOnlyLeftOut()
        {
            var root = Items.SimpleProp("Partial");
            var mat = Mats.Plain("Gray", Color.gray);
            var off = Items.Prim(root, PrimitiveType.Cube, "Off", mat);
            Items.Prim(off, PrimitiveType.Cube, "UnderOff", mat);
            Items.Grab(off, "GripUnderOff", "Laser_Nstar");
            off.SetActive(false);
            var dev = Items.Prim(root, PrimitiveType.Cube, "Dev", mat);
            Items.Prim(dev, PrimitiveType.Cube, "UnderDev", mat);
            dev.tag = "EditorOnly";
            var it = Exp.One(root);
            foreach (var n in new[] { "Off", "UnderOff", "Dev", "UnderDev" })
                T.False(Exp.HasNode(it, n), n + " is left out");
            T.True(Exp.HasNode(it, "Body"), "an active node is kept");
            T.Equal(0, it.Grab?.Points.Count ?? 0, "a grab point under an inactive object is left out");
        }

        [TkTest]
        static void IgnoredThingsGiveOneNote()
        {
            var plain = Items.SimpleProp("Calm");
            var baseline = Exp.Build(plain).Issues.CountOf(IssueLevel.Info);
            var busy = Items.SimpleProp("Busy");
            busy.AddComponent<Rigidbody>();
            var body = Items.Find(busy, "Body");
            body.AddComponent<AudioSource>();
            body.AddComponent<Animator>();
            body.layer = 5;
            var r = Exp.Build(busy);
            Issues.NoErrors(r.Issues, "export");
            T.Equal(0, r.Issues.CountOf(IssueLevel.Warning), "warnings for things that are ignored");
            T.Equal(baseline + 1, r.Issues.CountOf(IssueLevel.Info), "one note for the item (" + Issues.Text(r.Issues) + ")");
        }

        [TkTest]
        static void ExportWritesPackage()
        {
            var art = Art.Shared;
            var root = Items.SimpleAttachment("Written");
            Items.Draw(Items.Child(root, "Shell"), art.RailCover, Mats.LitAllMaps("Shell", art, Color.white));
            root.GetComponent<TubeKitItem>().attachSound = art.Click;
            root.GetComponent<TubeKitItem>().vendo.icon = art.Icon;
            string folder = Path.Combine(Ctx.DiskDir, "items");
            var r = ItemExporter.Export(new[] { root }, folder, new ExportOptions { Source = "TubeKit tests" });
            T.Need(r != null && r.Ok, "Export: " + Issues.Text(r?.Issues));
            T.Equal(Path.GetFullPath(folder), r.Folder == null ? null : Path.GetFullPath(r.Folder), "the folder it was written to");
            var doc = Exp.ReadFolder(folder);
            T.Equal(null, doc.Error, "the game's reader reads the folder with its files");
            T.Equal(1, doc.Items.Count, "items");
            T.Empty(doc.Skipped.Select(s => s.Key + ": " + s.Value), "skipped");
            T.Equal(ItemExporter.Producer, doc.Producer, "producer");
            T.Equal("TubeKit tests", doc.Source, "source");
            foreach (var m in doc.Materials)
                foreach (var p in new[] { m.Base, m.Normal, m.Packed, m.EmissionMap }.Where(x => x != null))
                {
                    var bytes = File.ReadAllBytes(Path.Combine(folder, p));
                    T.True(ImportFiles.ReadTexture(bytes, out _, out string why), p + " is a texture file the game reads: " + why);
                }
        }

        [TkTest]
        static void ExportOfErrorsWritesNothing()
        {
            var root = Items.SimpleProp("Bad-Id");
            string folder = Path.Combine(Ctx.DiskDir, "items");
            var r = ItemExporter.Export(new[] { root }, folder, new ExportOptions());
            T.Need(r != null, "Export returned a result");
            T.False(r.Ok, "an item with an error does not export");
            T.Equal(null, r.Folder, "nothing was written");
            T.False(File.Exists(Path.Combine(folder, "items.json")), "no items.json");
        }

        [TkTest]
        static void PrefabAssetsExport()
        {
            var root = Items.SimpleAttachment("FromAsset");
            var asset = Items.SavePrefab(root, Ctx.AssetDir);
            var it = Exp.One(asset);
            T.True(Exp.HasNode(it, "Body") && Exp.HasNode(it, "Sensor"), "a prefab asset exports as its scene copy does");
        }

        [TkTest]
        static void OriginMarkerCarried()
        {
            var record = ScriptableObject.CreateInstance<TubeKitImportRecord>();
            record.source = "a first-game mod";
            record.originJson = "{\n  \"shippable\": false,\n  \"reason\": \"Converted from a mod that is not the author's own.\"\n}\n";
            record.shippable = false;
            AssetDatabase.CreateAsset(record, Ctx.AssetDir + "/Record.asset");
            var root = Items.SimpleProp("Ported");
            root.GetComponent<TubeKitItem>().importedFrom = record;

            string notMine = Path.Combine(Ctx.DiskDir, "notmine");
            var r1 = ItemExporter.Export(new[] { root }, notMine, new ExportOptions { ConvertedItemsAreMine = false });
            T.Need(r1 != null && r1.Ok, "Export: " + Issues.Text(r1?.Issues));
            T.True(ImportFiles.ReadOrigin(notMine, out bool ship1, out _), "the package has the origin marker again");
            T.Equal(false, ship1, "the marker says it may not be shipped");

            string mine = Path.Combine(Ctx.DiskDir, "mine");
            var r2 = ItemExporter.Export(new[] { root }, mine, new ExportOptions { ConvertedItemsAreMine = true });
            T.Need(r2 != null && r2.Ok, "Export: " + Issues.Text(r2?.Issues));
            T.True(ImportFiles.ReadOrigin(mine, out bool ship2, out _), "with converted items are my own work, the marker is written");
            T.Equal(true, ship2, "and it says so (shippable)");

            string own = Path.Combine(Ctx.DiskDir, "own");
            var r3 = ItemExporter.Export(new[] { Items.SimpleProp("Fresh") }, own, new ExportOptions());
            T.Need(r3 != null && r3.Ok, "Export: " + Issues.Text(r3?.Issues));
            T.False(ImportFiles.ReadOrigin(own, out _, out _), "an item made in the editor gets no marker");
        }
    }
}
