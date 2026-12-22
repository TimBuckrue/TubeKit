// The editor's checks of an item, and their fixes. Each test asserts the level and a
// key phrase, not the full sentence, and that the issue points at the object to select.
using System.Linq;
using TubeKit.Unity.Editor;
using UnityEngine;

namespace TubeKit.Unity.DevTests
{
    internal static class ChecksTests
    {
        /// <summary>Validate must find it, and Build must not pass an item with an error.</summary>
        static Issue ExpectError(GameObject root, string what, params string[] phrases)
        {
            var v = ItemExporter.Validate(root);
            T.Need(v != null, "Validate returned a list");
            var i = Issues.Expect(v, IssueLevel.Error, what + " (Validate)", phrases);
            var r = Exp.Build(root);
            T.False(r.Ok, what + ": Build does not pass it");
            Issues.Expect(r.Issues, IssueLevel.Error, what + " (Build)", phrases);
            if (i != null) T.Equal(root.GetComponent<TubeKitItem>().id, i.ItemId, what + ": the issue's item");
            return i;
        }

        [TkTest]
        static void GoodItemsHaveNoErrors()
        {
            Issues.NoErrors(ItemExporter.Validate(Items.SimpleProp("Good")), "a simple prop");
            Issues.NoErrors(ItemExporter.Validate(Items.SimpleAttachment("GoodRail")), "a simple attachment");
        }

        [TkTest]
        static void DuplicateNodeNames()
        {
            var root = Items.SimpleProp("Twins");
            var mat = Mats.Plain("Gray", Color.gray);
            var first = Items.Find(root, "Body");
            var second = Items.Prim(root, PrimitiveType.Sphere, "Body", mat);
            var third = Items.Prim(second, PrimitiveType.Sphere, "Body", mat);
            var i = ExpectError(root, "two nodes named Body", "Body");
            T.Need(i != null, "the issue was found");
            T.True(i.Fix != null && !string.IsNullOrEmpty(i.FixLabel), "the check offers a fix");
            T.True(Issues.IsAbout(i, second) || Issues.IsAbout(i, third), "the issue points at a later one");
            i.Fix();
            T.Equal("Body", first.name, "the first keeps its name");
            var names = Items.Below(root).Select(g => g.name).ToList();
            T.Equal(names.Count, names.Distinct().Count(), "names are unique after the fix: " + string.Join(", ", names));
            Issues.NoErrors(ItemExporter.Validate(root), "after the fix");
        }

        [TkTest]
        static void RootScaleUniformHasFix()
        {
            var root = Items.SimpleProp("Scaled");
            var body = Items.Find(root, "Body");
            var holder = Items.Child(root, "Holder", new Vector3(0.1f, 0f, 0f), Quaternion.Euler(0f, 30f, 0f));
            Items.Box(holder, Vector3.zero, Vector3.one * 0.05f);
            root.transform.localScale = Vector3.one * 2f;
            var before = Items.Below(root).Select(g => (g.name, g.transform.position, g.transform.lossyScale)).ToList();
            var i = ExpectError(root, "a root scale that is not 1", "scale");
            T.Need(i != null, "the issue was found");
            Issues.ContextIs(i, root, "root scale");
            T.Need(i.Fix != null, "a uniform scale has a fix");
            i.Fix();
            T.True((root.transform.localScale - Vector3.one).sqrMagnitude < 1e-8f, "the root's scale is 1 after the fix");
            foreach (var (name, pos, scale) in before)
            {
                var g = Items.Find(root, name);
                T.True((g.transform.position - pos).magnitude < 1e-5f, name + " stays where it was (" + pos + " -> " + g.transform.position + ")");
                T.True((g.transform.lossyScale - scale).magnitude < 1e-5f, name + " keeps its size (" + scale + " -> " + g.transform.lossyScale + ")");
            }
            Issues.NoErrors(ItemExporter.Validate(root), "after the fix");
        }

        [TkTest]
        static void RootScaleNonUniform()
        {
            var root = Items.SimpleProp("Stretched");
            root.transform.localScale = new Vector3(1f, 2f, 1f);
            var i = ExpectError(root, "a root scale that is not uniform", "scale");
            T.True(i == null || i.Fix == null, "a scale that is not uniform has no automatic fix");
        }

        [TkTest]
        static void SkinnedMesh()
        {
            var root = Items.SimpleProp("Skinned");
            var skin = Items.Child(root, "Skin");
            var smr = skin.AddComponent<SkinnedMeshRenderer>();
            smr.sharedMesh = Art.Shared.CanteenCap;
            smr.sharedMaterial = Mats.Plain("Skin", Color.white);
            var i = ExpectError(root, "a skinned mesh", "skinned", "Skin");
            Issues.ContextIs(i, skin, "skinned mesh");
            T.True(i == null || (i.Message ?? "").Contains("Skin"), "the message names the object");
        }

        [TkTest]
        static void NonConvexMeshCollider()
        {
            var root = Items.SimpleProp("Concave");
            var go = Items.Child(root, "Shell");
            var mc = go.AddComponent<MeshCollider>();
            mc.sharedMesh = Art.Shared.CanteenCap;
            mc.convex = false;
            var i = ExpectError(root, "a mesh collider that is not convex", "convex");
            Issues.ContextIs(i, go, "non-convex collider");
        }

        [TkTest]
        static void WheelCollider()
        {
            var root = Items.SimpleProp("Wheeled");
            root.AddComponent<Rigidbody>();
            var go = Items.Child(root, "Wheel");
            go.AddComponent<UnityEngine.WheelCollider>();
            var i = ExpectError(root, "a wheel collider", "wheel");
            Issues.ContextIs(i, go, "wheel collider");
        }

        [TkTest]
        static void DirectionalLight()
        {
            var root = Items.SimpleProp("Sunny");
            var go = Items.Child(root, "Sun");
            go.AddComponent<Light>().type = LightType.Directional;
            var i = ExpectError(root, "a light that is neither spot nor point", "spot", "point", "light");
            Issues.ContextIs(i, go, "directional light");
        }

        [TkTest]
        static void MissingMaterial()
        {
            var root = Items.SimpleProp("Bare");
            var go = Items.Child(root, "Naked");
            Items.Draw(go, Art.Shared.CanteenCap, new Material[] { null });
            var i = ExpectError(root, "a renderer without a material", "material");
            Issues.ContextIs(i, go, "missing material");
        }

        [TkTest]
        static void FewerMaterialsThanSubmeshes()
        {
            var root = Items.SimpleProp("Short");
            var go = Items.Child(root, "Body2");
            Items.Draw(go, Art.Shared.CanteenBody, Mats.Plain("Only", Color.white));
            var i = ExpectError(root, "a two-part mesh with one material", "material");
            Issues.ContextIs(i, go, "too few materials");
        }

        [TkTest]
        static void UnsupportedShader()
        {
            var root = Items.SimpleProp("Odd");
            var shader = Shader.Find("Sprites/Default");
            T.Need(shader != null, "the shader Sprites/Default exists");
            var mat = new Material(shader) { name = "SpriteLook" };
            var go = Items.Child(root, "Sprite");
            Items.Draw(go, Art.Shared.CanteenCap, mat);
            var i = ExpectError(root, "a material on a shader the bridge does not know", "SpriteLook");
            T.True(i == null || (i.Message ?? "").Contains("Sprites/Default"), "the message names the shader: " + i?.Message);
            T.False(MaterialBridge.IsSupported(shader), "IsSupported is false for it");
        }

        [TkTest]
        static void MountSensorWithoutBox()
        {
            var root = Items.SimpleAttachment("NoBox");
            var sensor = Items.Find(root, "Sensor");
            Object.DestroyImmediate(sensor.GetComponent<UnityEngine.BoxCollider>());
            sensor.AddComponent<UnityEngine.SphereCollider>().radius = 0.01f;
            var i = ExpectError(root, "a mount sensor without a box collider", "box");
            Issues.ContextIs(i, sensor, "mount sensor");
        }

        [TkTest]
        static void GrabPointWithChildren()
        {
            var root = Items.SimpleProp("Crowded");
            var g = Items.Grab(Items.Find(root, "Body"), "Grip", "Laser_Nstar");
            Items.Child(g.gameObject, "Inside");
            var i = ExpectError(root, "a grab point with a child", "grab");
            Issues.ContextIs(i, g.gameObject, "grab point");
        }

        [TkTest]
        static void GrabPointWithMesh()
        {
            var root = Items.SimpleProp("Drawn");
            var g = Items.Grab(Items.Find(root, "Body"), "Grip", "Laser_Nstar");
            Items.Draw(g.gameObject, Art.Shared.CanteenCap, Mats.Plain("Gray", Color.gray));
            var i = ExpectError(root, "a grab point with a mesh", "grab");
            Issues.ContextIs(i, g.gameObject, "grab point");
        }

        [TkTest]
        static void GrabPointScaled()
        {
            var root = Items.SimpleProp("Big");
            var g = Items.Grab(Items.Find(root, "Body"), "Grip", "Laser_Nstar");
            g.transform.localScale = Vector3.one * 2f;
            var i = ExpectError(root, "a grab point with a scale that is not 1", "scale");
            Issues.ContextIs(i, g.gameObject, "grab point");
        }

        [TkTest]
        static void GrabPointWithoutDonor()
        {
            var root = Items.SimpleProp("Donorless");
            var g = Items.Grab(Items.Find(root, "Body"), "Grip", "");
            var i = ExpectError(root, "a grab point that copies no game item", "copy", "game item");
            Issues.ContextIs(i, g.gameObject, "grab point");
        }

        [TkTest]
        static void AttachmentWithoutAttachPoint()
        {
            var root = Items.SimpleAttachment("Pointless");
            Object.DestroyImmediate(Items.Find(root, "RailPoint"));
            var v = ItemExporter.Validate(root);
            var i = Issues.ExpectWarningOrError(v, "an attachment without an attach point", "attach point", "Attach Point", "attachPoint");
            if (i != null) T.Equal("Pointless", i.ItemId, "the issue's item");
        }

        [TkTest]
        static void AttachPointOnProp()
        {
            var root = Items.SimpleProp("PropWithPoint");
            Items.Child(root, "RailPoint").AddComponent<TubeKitAttachPoint>();
            ExpectError(root, "an attach point on a prop", "attach");
        }

        [TkTest]
        static void TwoNodesWithOneRole()
        {
            var root = Items.SimpleAttachment("TwoPoints");
            var extra = Items.Child(root, "RailPoint2");
            extra.AddComponent<TubeKitAttachPoint>();
            ExpectError(root, "two attach points", "attach");
        }

        [TkTest]
        static void ShowWhenUnknownToggle()
        {
            var root = Items.SimpleProp("Lost");
            var go = Items.Find(root, "Body");
            go.AddComponent<TubeKitShowWhen>().toggleName = "Nothing";
            var i = ExpectError(root, "Show When naming no toggle", "Nothing");
            Issues.ContextIs(i, go, "show when");
        }

        [TkTest]
        static void TwoTogglesOneName()
        {
            var root = Items.SimpleProp("Doubled");
            root.AddComponent<TubeKitToggle>().toggleName = "Light";
            root.AddComponent<TubeKitToggle>().toggleName = "Light";
            ExpectError(root, "two toggles named Light", "Light");
        }

        [TkTest]
        static void TwoItemsOneId()
        {
            var a = Items.SimpleProp("Same");
            var b = Items.SimpleProp("Same");
            var r = Exp.Build(a, b);
            T.False(r.Ok, "two items with one ID do not build");
            Issues.Expect(r.Issues, IssueLevel.Error, "two items with the ID Same", "Same");
        }

        [TkTest]
        static void BadId()
        {
            var i = ExpectError(Items.SimpleProp("Can-teen"), "an ID with a hyphen", "ID");
            T.True(i == null || i.Context != null, "the issue points at the item");
            ExpectError(Items.SimpleProp(""), "an empty ID", "ID");
        }

        [TkTest]
        static void EmptyName()
        {
            var root = Items.SimpleProp("Nameless");
            root.GetComponent<TubeKitItem>().displayName = "";
            ExpectError(root, "an item with no name", "name");
        }

        [TkTest]
        static void NoNodes()
        {
            // The design does not say whether Validate finds it: the export must, at the latest from the game's own check.
            var r = Exp.Build(Items.Root("Empty"));
            T.False(r.Ok, "an item with nothing under its root does not build");
            Issues.Expect(r.Issues, IssueLevel.Error, "an item with nothing under its root", "node", "empty", "nothing");
        }

        [TkTest]
        static void ContextIsTheObject()
        {
            var root = Items.SimpleProp("Pointing");
            var deep = Items.Child(Items.Find(root, "Body"), "Deep");
            var mc = deep.AddComponent<MeshCollider>();
            mc.sharedMesh = Art.Shared.CanteenCap;
            mc.convex = false;
            var r = Exp.Build(root);
            var i = Issues.Find(r.Issues, IssueLevel.Error, "convex");
            T.Need(i != null, "the export reports the collider: " + Issues.Text(r.Issues));
            Issues.ContextIs(i, deep, "Build's issue");
            var asset = Items.SavePrefab(root, Ctx.AssetDir);
            var v = ItemExporter.Validate(asset);
            var j = Issues.Find(v, IssueLevel.Error, "convex");
            T.Need(j != null, "Validate of the prefab asset reports it");
            T.True(Issues.IsAbout(j, Items.Find(asset, "Deep")), "for a prefab asset, the issue points at the object inside the asset");
        }
    }
}
