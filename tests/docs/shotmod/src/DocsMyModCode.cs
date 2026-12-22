// My Mod's code from the code pages of TubeKit 4 Weenies (docs\weenies\code-*.md), copied as the pages show it, so
// the pictures show what the reader's code makes. Each part is registered only for the suite that pictures it
// (DocsCode.Suite, read from the game's command line), so the other suites' pictures (Tools and Toys in docs-start, the
// Hub's sandbox panel) show the game and Rail Kit as their pages describe them:
//   docs-vendo          MyVendoItem (the Target Plate in Tools and Toys, code-vendo-item.md) and MyRailLamp
//                       (code-runtime-item.md)
//   docs-vendo-folders  MyVendoFolder, MyVendoItem with its Folders line (code-vendo-folders.md), and MyVendoButtons
//                       (code-vendo-buttons.md)
//   docs-levels         MyLevel (code-sandbox-level.md)
//   docs-campaigns      campaigns.json beside the DLL, Deep Shift (campaign-first.md)
// The one change from the pages: MyVendoItem.Add takes inFolder, the Folders line code-vendo-folders.md adds. When a
// page's code changes, change it here too.
using System;
using System.Collections;
using TubeKit;
using UnityEngine;

namespace TubeKitDocsShots
{
    internal static class DocsCode
    {
        /// <summary>the suite this start of the game runs (-tubekit-selftest &lt;GUID&gt;:&lt;suite&gt;), or null</summary>
        internal static string Suite()
        {
            try
            {
                var args = Environment.GetCommandLineArgs();
                for (int i = 0; i + 1 < args.Length; i++)
                    if (args[i] == "-tubekit-selftest")
                    {
                        string r = args[i + 1];
                        int c = r.LastIndexOf(':');
                        return c >= 0 ? r.Substring(c + 1) : r;
                    }
            }
            catch (Exception) { }
            return null;
        }

        /// <summary>registers the pages' code that the suite pictures</summary>
        internal static void Add(TubeMod mod, string suite)
        {
            if (suite == "docs-vendo")
            {
                MyVendoItem.Add(mod, inFolder: false);
                MyRailLamp.Add(mod);
            }
            else if (suite == "docs-vendo-folders")
            {
                MyVendoFolder.Add(mod);
                MyVendoItem.Add(mod, inFolder: true);
                MyVendoButtons.Add(mod);
            }
            else if (suite == "docs-levels")
                MyLevel.Add(mod);
            else if (suite == "docs-campaigns")
                mod.Campaigns.LoadFile("campaigns.json");      // campaign-first.md, step 6
        }
    }

    // ---------------------------------------------------------------------------------------------- code-vendo-item.md
    internal static class MyVendoItem
    {
        internal static VendoItem Plate;

        internal static void Add(TubeMod mod, bool inFolder)
        {
            var def = new VendoItemDefinition
            {
                Id = "TargetPlate",
                Name = "Target Plate",
                Description = "A steel plate on a stand, to shoot at.",
                Type = VendoItemType.Misc,
                MassKg = 12f,
                Bounds = new Bounds(new Vector3(0f, 0.5f, 0f), new Vector3(0.4f, 1f, 0.4f)),
                Icon = VendoIcon.Drawn(() => Build(mod, Vector3.zero, Quaternion.identity, ItemMode.Inert)?.Root),
                Placement = VendoPlacement.InFrontOfVendo,
                Spawn = request => Spawn(mod, request),
            };
            if (inFolder) def.Folders.Add(VendoFolderRef.Own("MyMod"));   // code-vendo-folders.md
            Plate = mod.Vendo.Add(def);
        }

        static IEnumerator Spawn(TubeMod mod, VendoSpawnRequest request)
        {
            BuiltItem plate = Build(mod, request.Position, request.Rotation, ItemMode.Live);
            if (plate == null) request.Fail("the target plate could not be built");
            else request.Done(plate.Root);
            yield break;
        }

        internal static BuiltItem Build(TubeMod mod, Vector3 position, Quaternion rotation, ItemMode mode)
        {
            var steel = mod.Items.GameMaterial(new MaterialDescription
            {
                Name = "Target Plate steel",
                Color = new Color(0.3f, 0.3f, 0.32f),
                Metal = 1f,
                Roughness = 0.5f,
            });
            var cube = mod.Items.PrimitiveMesh(PrimitiveType.Cube);
            var spec = new ItemSpec
            {
                Name = "Target Plate",
                MassKg = 12f,
                Nodes =
                {
                    new ItemNode
                    {
                        Name = "Plate", Mesh = cube, Materials = new[] { steel },
                        Position = new Vector3(0f, 0.85f, 0f), Scale = new Vector3(0.3f, 0.3f, 0.01f),
                        Colliders = { new ItemCollider { Size = Vector3.one, Surface = "MildSteel_10mm" } },
                    },
                    new ItemNode
                    {
                        Name = "Stand", Mesh = cube, Materials = new[] { steel },
                        Position = new Vector3(0f, 0.35f, 0f), Scale = new Vector3(0.04f, 0.7f, 0.04f),
                        Colliders = { new ItemCollider { Size = Vector3.one, Surface = "MildSteel_10mm" } },
                    },
                    new ItemNode
                    {
                        Name = "Foot", Mesh = cube, Materials = new[] { steel },
                        Position = new Vector3(0f, 0.01f, 0f), Scale = new Vector3(0.4f, 0.02f, 0.4f),
                        Colliders = { new ItemCollider { Size = Vector3.one } },
                    },
                },
            };
            return mod.Items.Build(spec, position, rotation, mode);
        }
    }

    // ------------------------------------------------------------------------------------------- code-vendo-folders.md
    internal static class MyVendoFolder
    {
        internal static VendoFolder Folder;

        internal static void Add(TubeMod mod)
        {
            Folder = mod.Vendo.AddFolder(new VendoFolderDefinition
            {
                Id = "MyMod",
                Name = "My Mod",
                Parent = VendoFolderRef.Game("ToolsAndToys"),
            });
        }
    }

    // ------------------------------------------------------------------------------------------- code-vendo-buttons.md
    internal static class MyVendoButtons
    {
        internal static VendoButton Folder, Settings;

        internal static void Add(TubeMod mod)
        {
            Folder = mod.Vendo.AddButton(new VendoButtonDefinition
            {
                Id = "MyMod",
                Name = "MY MOD",
                Color = new Color32(214, 118, 38, 255),
                Press = VendoButtonAction.OpenFolder(VendoFolderRef.Own("MyMod")),
            });
            Settings = mod.Vendo.AddButton(new VendoButtonDefinition
            {
                Id = "MySettings",
                Name = "MY SETTINGS",
                Order = 1,
                SandboxOnly = false,
                Press = VendoButtonAction.OpenSettings(mod.Settings.Pages[0]),
            });
        }
    }

    // -------------------------------------------------------------------------------------------- code-runtime-item.md
    internal static class MyRailLamp
    {
        const string Donor = "Laser_Nstar";
        static readonly Quaternion AlongZ = Quaternion.Euler(90f, 0f, 0f);
        internal static VendoItem Lamp;

        internal static void Add(TubeMod mod)
        {
            Lamp = mod.Vendo.Add(new VendoItemDefinition
            {
                Id = "RailLamp",
                Name = "Rail Lamp",
                Description = "A lamp for any Picatinny rail. Hold it and tap B or Y to switch it.",
                Type = VendoItemType.Attachment,
                MassKg = 0.12f,
                Folders = { VendoFolderRef.OfGameItem(Donor) },
                Icon = VendoIcon.Drawn(() => Build(mod, Vector3.zero, Quaternion.identity, ItemMode.Inert)?.Root,
                                       new DrawnIconOptions { View = IconView.Side }),
                Spawn = request => Spawn(mod, request),
            });
        }

        static IEnumerator Spawn(TubeMod mod, VendoSpawnRequest request)
        {
            if (!request.MustFinishNow)
                yield return mod.Items.Template(Donor).Wait();
            BuiltItem lamp = Build(mod, request.Position, request.Rotation, ItemMode.Live);
            if (lamp == null)
            {
                request.Fail("the rail lamp could not be built");
                yield break;
            }
            lamp.Toggled += (item, toggle, on) => mod.Log.Info("Rail Lamp " + (on ? "on" : "off"));
            request.Done(lamp.Root);
        }

        static BuiltItem Build(TubeMod mod, Vector3 position, Quaternion rotation, ItemMode mode)
        {
            Mesh cylinder = mod.Items.PrimitiveMesh(PrimitiveType.Cylinder);
            var body = mod.Items.GameMaterial(new MaterialDescription
            {
                Name = "Rail Lamp body", Color = new Color(0.1f, 0.1f, 0.11f), Metal = 1f, Roughness = 0.45f,
            });
            var lens = mod.Items.GameMaterial(new MaterialDescription
            {
                Name = "Rail Lamp lens", Color = new Color(1f, 0.95f, 0.85f), Blend = MaterialBlend.Additive,
            });
            var spec = new ItemSpec
            {
                Name = "Rail Lamp",
                MassKg = 0.12f,
                Nodes =
                {
                    new ItemNode
                    {
                        Name = "Hull",
                        Colliders = { new ItemCollider { Center = new Vector3(0f, 0.016f, 0f), Size = new Vector3(0.032f, 0.032f, 0.11f), Surface = "MildSteel_10mm" } },
                    },
                    new ItemNode
                    {
                        Name = "Body", Mesh = cylinder, Materials = new[] { body },
                        Position = new Vector3(0f, 0.016f, 0f), Rotation = AlongZ, Scale = new Vector3(0.03f, 0.05f, 0.03f),
                    },
                    new ItemNode
                    {
                        Name = "Lens", Mesh = cylinder, Materials = new[] { lens }, ShowWhen = "Light",
                        Position = new Vector3(0f, 0.016f, 0.0505f), Rotation = AlongZ, Scale = new Vector3(0.026f, 0.001f, 0.026f),
                    },
                    new ItemNode
                    {
                        Name = "Beam", ShowWhen = "Light", Position = new Vector3(0f, 0.016f, 0.052f),
                        Light = new ItemLight { Type = LightType.Spot, Color = new Color(1f, 0.95f, 0.85f), Intensity = 3f, Range = 40f, SpotAngle = 35f },
                    },
                    new ItemNode { Name = "RailPoint", Role = ItemRoles.AttachPoint },
                    new ItemNode
                    {
                        Name = "Sensor", Role = ItemRoles.MountTrigger, Position = new Vector3(0f, 0.002f, 0f),
                        Colliders = { new ItemCollider { Size = new Vector3(0.02f, 0.008f, 0.08f) } },
                    },
                },
                Toggles = { new ItemToggle { Name = "Light", Button = ItemButton.Secondary } },
                Grab = new GrabSpec { GrabPoints = { new GrabPointSpec { Node = "Hull", CopyFrom = Donor } } },
                Attachment = new AttachmentSpec
                {
                    Kind = AttachmentKind.LaserLight,
                    RailFootprint = new Vector2(-0.04f, 0.04f),
                    RailSoundsFrom = Donor,
                },
            };
            return mod.Items.Build(spec, position, rotation, mode);
        }
    }

    // ------------------------------------------------------------------------------------------- code-sandbox-level.md
    internal static class MyLevel
    {
        const int EnvironmentLayer = 3;
        internal static LevelHandle Level;

        internal static void Add(TubeMod mod)
        {
            Level = mod.Levels.Add(new LevelDefinition
            {
                Id = "MyRange",
                Name = "My Range",
                Description = "A wide green field with a row of posts.",
                Build = context => Build(mod, context),
            });
        }

        static IEnumerator Build(TubeMod mod, LevelBuildContext context)
        {
            var grass = mod.Items.GameMaterial("MyRange ground", color: new Color(0.35f, 0.42f, 0.25f));
            var wood = mod.Items.GameMaterial("MyRange post", color: new Color(0.45f, 0.33f, 0.2f));
            if (grass == null || wood == null)
            {
                context.Fail("making materials", "the game's standard shader is not loaded");
                yield break;
            }
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            ground.layer = EnvironmentLayer;
            ground.transform.SetParent(context.Root, false);
            ground.transform.localScale = new Vector3(40f, 1f, 40f);
            ground.GetComponent<Renderer>().sharedMaterial = grass;
            yield return null;
            for (int i = 0; i < 20; i++)
            {
                var post = GameObject.CreatePrimitive(PrimitiveType.Cube);
                post.name = "Post " + i;
                post.layer = EnvironmentLayer;
                post.transform.SetParent(context.Root, false);
                post.transform.localPosition = new Vector3(0f, 1f, 10f + i * 10f);
                post.transform.localScale = new Vector3(0.3f, 2f, 0.3f);
                post.GetComponent<Renderer>().sharedMaterial = wood;
                if (context.TimeUp) yield return null;
            }
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.transform.SetParent(context.Root, false);
            sun.type = LightType.Directional;
            sun.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            context.SetSpawn(new Vector3(0f, 0f, -3f), Quaternion.identity);
        }
    }
}
