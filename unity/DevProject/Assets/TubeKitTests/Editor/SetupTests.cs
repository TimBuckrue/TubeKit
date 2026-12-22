// Set Up Project and the VendO picture camera. Both are found by name: the UI
// helper's classes may not exist yet, and a missing one fails with "not implemented yet".
using System;
using System.IO;
using System.Linq;
using TubeKit.Backend;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace TubeKit.Unity.DevTests
{
    internal static class SetupTests
    {
        static int Count(string filter) => AssetDatabase.FindAssets(filter).Length;

        [TkTest]
        static void SetUpProjectTwice()
        {
            var run = Seam.ProjectSetupRunBatch();
            if (run == null) throw new NotImplementedException("ProjectSetup.RunBatch");
            Seam.Call(run);
            int pipelines = Count("t:UniversalRenderPipelineAsset"), profiles = Count("t:TubeKitModProfile"), prefabs = Count("t:Prefab"), materials = Count("t:Material");
            T.True(GraphicsSettings.defaultRenderPipeline != null, "a render pipeline is assigned");
            T.Equal(ColorSpace.Linear, PlayerSettings.colorSpace, "linear color");
            T.True(profiles >= 1, "a sample profile was made");
            Seam.Call(run);
            T.Equal(pipelines, Count("t:UniversalRenderPipelineAsset"), "pipeline assets after a second run");
            T.Equal(profiles, Count("t:TubeKitModProfile"), "profiles after a second run");
            T.Equal(prefabs, Count("t:Prefab"), "prefabs after a second run");
            T.Equal(materials, Count("t:Material"), "materials after a second run");
            T.True(GraphicsSettings.defaultRenderPipeline != null, "a render pipeline is still assigned");
        }

        [TkTest]
        static void SampleItemsAreGood()
        {
            var run = Seam.ProjectSetupRunBatch();
            if (run == null) throw new NotImplementedException("ProjectSetup.RunBatch");
            Seam.Call(run);
            var samples = AssetDatabase.FindAssets("t:Prefab")
                .Select(g => AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(g)))
                .Where(g => g && g.GetComponent<TubeKitItem>() && !AssetDatabase.GetAssetPath(g).StartsWith("Assets/_Tk") && !AssetDatabase.GetAssetPath(g).StartsWith("Assets/_Local"))
                .ToList();
            T.True(samples.Count >= 3, "the sample items (a prop, a rail cover, and a rail light): " + samples.Count);
            foreach (var s in samples) Issues.NoErrors(TubeKit.Unity.Editor.ItemExporter.Validate(s), "the sample " + s.name);
            T.True(samples.Any(s => s.GetComponent<TubeKitItem>().kind == ItemKind.Attachment), "a sample attachment");
            T.True(samples.Any(s => s.GetComponent<TubeKitToggle>() != null), "a sample with a toggle (the rail light)");
        }
    }

    internal static class PictureTests
    {
        [TkTest]
        static void TakePicture()
        {
            if (Seam.PictureCapture() == null) throw new NotImplementedException("PictureCamera.Capture");
            var art = Art.Shared;
            var root = Items.Root("Pictured");
            Items.Draw(Items.Child(root, "Body"), art.CanteenBody, Mats.LitAllMaps("Canvas", art, Color.white), Mats.Plain("Steel", new Color(0.4f, 0.4f, 0.42f), 0.7f, 1f));
            var png = Seam.TakePicture(root, "ThreeQuarter", 30f, 15f, out string why);
            T.Need(png != null, "Capture gave a picture: " + why);
            File.WriteAllBytes(Path.Combine(Ctx.OutDir, "picture_canteen.png"), png);
            var px = Pixels.DecodePng(png, out int w, out int h);
            T.Need(px != null, "the picture is a PNG");
            T.Equal("1024 x 512", w + " x " + h, "size");
            var corner = Pixels.Mean(px, w, h, 6, 6, 4);
            T.Near(VendoMath.GroundR, corner.x, 14f, "the ground's red in a corner");
            T.Near(VendoMath.GroundG, corner.y, 14f, "the ground's green in a corner");
            T.Near(VendoMath.GroundB, corner.z, 14f, "the ground's blue in a corner");
            int far = 0;
            for (int i = 0; i < px.Length; i += 7)
            {
                var c = px[i];
                if (Math.Abs(c.r - VendoMath.GroundR) + Math.Abs(c.g - VendoMath.GroundG) + Math.Abs(c.b - VendoMath.GroundB) > 60) far++;
            }
            T.True(far > px.Length / 7 / 50, "the item is drawn: " + far + " sampled pixels are not the ground");
            T.True(px.All(c => c.a == 255), "the picture is opaque");
        }

        [TkTest]
        static void SideViewOfAttachment()
        {
            if (Seam.PictureCapture() == null) throw new NotImplementedException("PictureCamera.Capture");
            var root = Items.SimpleAttachment("SideView");
            var png = Seam.TakePicture(root, "Side", 0f, 0f, out string why);
            T.Need(png != null, "Capture gave a picture: " + why);
            File.WriteAllBytes(Path.Combine(Ctx.OutDir, "picture_side.png"), png);
            Pixels.DecodePng(png, out int w, out int h);
            T.Equal("1024 x 512", w + " x " + h, "size");
        }
    }
}
