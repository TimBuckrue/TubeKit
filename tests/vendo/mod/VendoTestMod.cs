// The Vendo module's test mod: a BepInEx plugin that uses TubeKit's VendO API as a mod would, and declares the "vendo"
// self-test suite (SelfTestVendo.cs).
//
//   folder  "TubeKit Test" in Tools and Toys (AddFolder)
//   item    "Test Crate": a supplied picture drawn true to 3:1 (test_picture_3x1.png beside the DLL, squeezed by TubeKit),
//           in the mod's folder, a 30 cm box built by the spawn callback
//   item    "Test Block": a drawn picture (three-quarter view), in the first of a folder that does not exist and Tools and
//           Toys > Gadgets, a tall box placed in front of the VendO
//   item    "Test Light": a drawn side view, beside the game's rail laser Laser_Nstar, listed while LightListed is true
//   rename  the laser folder shown as "Lasers and Tests" while RenameOn is true
//   buttons on the VendO's main page, and their suite "buttons" (SelfTestVendoButtons.cs)
using System.Collections;
using BepInEx;
using TubeKit;
using UnityEngine;

namespace TubeKitVendoTest
{
    [BepInPlugin(Guid, "TubeKit Vendo Test", "0.1.0")]
    [BepInDependency(TubeKitInfo.Guid, "1.0.0")]
    public partial class VendoTestMod : BaseUnityPlugin
    {
        public const string Guid = "tubekit.test.vendo";
        public const string FolderName = "TubeKit Test", RenamedName = "Lasers and Tests";

        internal TubeMod Mod;
        static TubeMod Kit;
        /// <summary>whether Test Block's kept picture was there when the mod loaded: TubeKit draws a missing one soon after a level loads</summary>
        static bool BlockPictureKept;
        internal VendoFolder Folder;
        internal VendoItem Crate, Block, Light;
        internal Feature Rename;
        internal static bool LightListed = true, RenameOn = true;
        internal static int Built;

        void Awake()
        {
            Mod = TubeMod.Register(this);
            Kit = Mod;
            try { BlockPictureKept = System.IO.File.Exists(System.IO.Path.Combine(Mod.Paths.EnsureCacheFolder(), "vendo_TestBlock.png")); }
            catch (System.Exception) { BlockPictureKept = false; }
            Folder = Mod.Vendo.AddFolder(new VendoFolderDefinition
            {
                Id = "TubeKitTest",
                Name = FolderName,
                Parent = VendoFolderRef.Game("ToolsAndToys"),
            });
            Crate = Mod.Vendo.Add(new VendoItemDefinition
            {
                Id = "TestCrate",
                Name = "Test Crate",
                Description = "A 30 cm box. Added by TubeKit's Vendo test.",
                Type = VendoItemType.Misc,
                MassKg = 2f,
                Bounds = new Bounds(Vector3.zero, Vector3.one * 0.3f),
                Folders = { VendoFolderRef.Own("TubeKitTest") },
                Icon = VendoIcon.FromFile(Mod.Paths.InPlugin("test_picture_3x1.png"), trueAspect: true),
                Spawn = r => MakeBox(r, "VendoTest Crate", new Vector3(0.3f, 0.3f, 0.3f), new Color(0.75f, 0.55f, 0.3f)),
            });
            Block = Mod.Vendo.Add(new VendoItemDefinition
            {
                Id = "TestBlock",
                Name = "Test Block",
                Description = "A tall box that stands in front of the VendO. Added by TubeKit's Vendo test.",
                Type = VendoItemType.Tool,
                MassKg = 20f,
                Bounds = new Bounds(new Vector3(0f, 0.5f, 0f), new Vector3(0.6f, 1f, 0.4f)),
                Folders = { VendoFolderRef.FirstOf(VendoFolderRef.Game("ToolsAndToys/NoSuchFolder"), VendoFolderRef.Game("ToolsAndToys/Gadgets")) },
                Icon = VendoIcon.Drawn(() => Model(new Vector3(0.6f, 1f, 0.4f), new Color(0.3f, 0.5f, 0.8f))),
                Placement = VendoPlacement.InFrontOfVendo,
                Spawn = r => MakeBox(r, "VendoTest Block", new Vector3(0.6f, 1f, 0.4f), new Color(0.3f, 0.5f, 0.8f), 0.5f),
            });
            Light = Mod.Vendo.Add(new VendoItemDefinition
            {
                Id = "TestLight",
                Name = "Test Light",
                Description = "A small box beside the game's lasers. Added by TubeKit's Vendo test.",
                Type = VendoItemType.Attachment,
                MassKg = 0.2f,
                Bounds = new Bounds(Vector3.zero, new Vector3(0.03f, 0.03f, 0.12f)),
                Folders = { VendoFolderRef.OfGameItem("Laser_Nstar") },
                Icon = VendoIcon.Drawn(() => Model(new Vector3(0.03f, 0.03f, 0.12f), new Color(0.6f, 0.6f, 0.6f)), new DrawnIconOptions { View = IconView.Side }),
                AvailableWhen = () => LightListed,
                Spawn = r => MakeBox(r, "VendoTest Light", new Vector3(0.03f, 0.03f, 0.12f), new Color(0.6f, 0.6f, 0.6f)),
            });
            Rename = Mod.Vendo.RenameFolder(VendoFolderRef.OfGameItem("Laser_Nstar"), RenamedName, () => RenameOn);
            AddButtons();
            AddSuites();
        }

        /// <summary>the spawn callback: a box with a body, built after one frame (at once when the game cannot wait)</summary>
        static IEnumerator MakeBox(VendoSpawnRequest r, string name, Vector3 size, Color color, float lift = 0f)
        {
            if (!r.MustFinishNow) yield return null;
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.localScale = size;
            go.transform.SetPositionAndRotation(r.Position + Vector3.up * lift, r.Rotation);
            Paint(go, color);
            var rb = go.AddComponent<Rigidbody>();
            rb.mass = 1f;
            Built++;
            r.Done(go);
        }

        /// <summary>the picture's model: a box with a renderer only, switched off, as an inert copy is</summary>
        static GameObject Model(Vector3 size, Color color)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.Destroy(go.GetComponent<Collider>());
            go.transform.localScale = size;
            Paint(go, color);
            go.SetActive(false);
            return go;
        }

        /// <summary>
        /// a plain material on the game's standard shader, from TubeKit's Items module: one color, flat normals, no
        /// occlusion, so a picture of the box is a fair sample. Without it, the level's own material with its maps taken out
        /// </summary>
        static void Paint(GameObject go, Color color)
        {
            var r = go.GetComponent<MeshRenderer>();
            Material mat = null;
            try { mat = Kit != null ? Kit.Items.GameMaterial("VendoTest plain", color: color) : null; } catch (System.Exception) { }
            if (mat == null)
            {
                Material best = null;
                foreach (var mr in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
                {
                    var m = mr != null ? mr.sharedMaterial : null;
                    if (m != null && m.shader != null && m.shader.name == "Shader Graphs/Footlong Standard") { best = m; break; }
                }
                if (best == null) return;
                mat = new Material(best);
                foreach (var name in mat.GetTexturePropertyNames())
                    mat.SetTexture(name, name == "_BaseMap" || name == "_MainTex" ? Texture2D.whiteTexture : null);
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
                if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            }
            r.sharedMaterial = mat;
        }
    }
}
