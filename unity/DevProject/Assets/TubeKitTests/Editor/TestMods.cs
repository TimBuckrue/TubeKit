// The test mods, built the way an author builds them: generated art saved as assets, URP materials, prefabs with
// TubeKit's components, and a profile per mod. Field Kit, Rail Bits, and Work Light hold props and attachments. Sidearm,
// Carbine, and Own Cartridge hold rounds, magazines, and guns made from game templates, drawn by Unity's shapes, with the
// sizes and bindings of TubeKit's own test mod (tests\templates\mod\items). Shaped Sidearm holds a copy of the Sidearm
// pistol and a block, each with the hands shaped on its grip. Everything goes under Assets/_TkMods (and
// Assets/_Local for the import of a first-game mod), which git ignores.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TubeKit.Unity.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace TubeKit.Unity.DevTests
{
    internal static class TestMods
    {
        internal const string Root = "Assets/_TkMods";
        internal const string LocalImport = "Assets/_Local/Imported";
        const string Author = "TubeKit_Tests";
        const string Donor = "Laser_Nstar";

        internal static ArtSet ModArt => Art.Make(Root + "/Art");

        /// <summary>What the last MakeAll could not make as it should, one line each: a hand not mirrored.</summary>
        internal static readonly List<string> Failures = new List<string>();

        /// <summary>Field Kit, Rail Bits, Work Light, Sidearm, Carbine, Own Cartridge, and Shaped Sidearm. Returns their profiles.</summary>
        internal static List<TubeKitModProfile> MakeAll(List<string> log)
        {
            Files.EnsureAssetFolder(Root);
            Failures.Clear();
            var list = new List<TubeKitModProfile>
            {
                MakeFieldKit(log), MakeRailBits(log), MakeWorkLight(log), MakeSidearm(log), MakeCarbine(log), MakeOwnCartridge(log),
                MakeShapedSidearm(log),
            };
            AssetDatabase.SaveAssets();
            return list;
        }

        static GameObject SaveItem(GameObject sceneRoot, string folder, List<string> log)
        {
            var asset = Items.SavePrefab(sceneRoot, folder);
            UnityEngine.Object.DestroyImmediate(sceneRoot);
            var issues = ItemExporter.Validate(asset);
            log.Add("  " + asset.name + ": " + (issues.Count == 0 ? "no problems" : Issues.Text(issues)));
            return asset;
        }

        internal static TubeKitModProfile Profile(string folder, string file, Action<TubeKitModProfile> set)
        {
            Files.EnsureAssetFolder(folder);
            string path = folder + "/" + file + ".asset";
            var p = AssetDatabase.LoadAssetAtPath<TubeKitModProfile>(path);
            bool made = p == null;
            if (made) p = ScriptableObject.CreateInstance<TubeKitModProfile>();
            p.author = Author;
            p.zipNamespace = Author;
            p.version = "1.0.0";
            p.tubeKitVersion = "1.0.0";
            p.code = ModCodeMode.Generated;
            p.items.Clear();
            set(p);
            if (made) AssetDatabase.CreateAsset(p, path);
            EditorUtility.SetDirty(p);
            return p;
        }

        static Material Lit(string folder, string name, Color color, float smoothness, float metal, Action<Material> more = null)
        {
            var m = Mats.Plain(name, color, smoothness, metal);
            more?.Invoke(m);
            return Mats.Save(m, folder + "/Materials");
        }

        // ------------------------------------------------------------------------------------------ Field Kit
        static TubeKitModProfile MakeFieldKit(List<string> log)
        {
            var art = ModArt;
            string folder = Root + "/FieldKit";
            log.Add("Field Kit");
            var canvas = Mats.Save(Mats.LitAllMaps("FieldKit_Canvas", art, Color.white), folder + "/Materials");
            var steel = Lit(folder, "FieldKit_Steel", new Color(0.42f, 0.43f, 0.45f), 1f, 1f, m =>
            {
                m.SetTexture("_MetallicGlossMap", art.SteelMetal);
                m.EnableKeyword("_METALLICSPECGLOSSMAP");
                m.SetTexture("_OcclusionMap", art.SteelOcclusion);
                m.EnableKeyword("_OCCLUSIONMAP");
            });
            var crateMat = Lit(folder, "FieldKit_Crate", Color.white, 0.2f, 0f, m => m.SetTexture("_BaseMap", art.CrateColor));

            // the canteen: a two-part mesh of its own, several colliders with surfaces, an impact sound, a taken picture
            var canteen = Items.Root("Canteen", ItemKind.Prop, "Field Canteen");
            var ci = canteen.GetComponent<TubeKitItem>();
            ci.mass = 1.1f;
            ci.drag = 0.05f;
            ci.defaultSurface = "WoodSpruce_48mm";
            ci.impactSound = art.Thud;
            ci.vendo.folders.Add("path:Tools and Toys/Field Kit");
            ci.vendo.description = "A field canteen with a steel cap, made from generated art for TubeKit's tests.";
            var body = Items.Child(canteen, "Body");
            Items.Draw(body, art.CanteenBody, canvas, steel).shadowCastingMode = ShadowCastingMode.On;
            var cap1 = body.AddComponent<UnityEngine.CapsuleCollider>();
            cap1.center = new Vector3(0f, 0.1f, 0f);
            cap1.radius = 0.05f;
            cap1.height = 0.2f;
            var strap = Items.Child(canteen, "Strap", new Vector3(0.052f, 0.1f, 0f));
            Items.Box(strap, Vector3.zero, new Vector3(0.006f, 0.14f, 0.03f));
            var cap = Items.Child(body, "Cap", new Vector3(0f, 0.214f, 0f));
            Items.Draw(cap, art.CanteenCap, steel).shadowCastingMode = ShadowCastingMode.On;
            var capCol = cap.AddComponent<UnityEngine.SphereCollider>();
            capCol.center = new Vector3(0f, 0.01f, 0f);
            capCol.radius = 0.017f;
            cap.AddComponent<TubeKitSurface>().surface = "MildSteel_10mm";
            Items.Grab(cap, "Neck", "LootItem_JuiceGlass", new Vector3(0f, -0.03f, 0f));
            var png = Seam.TakePicture(canteen, "ThreeQuarter", 30f, 15f, out string why);
            if (png != null)
            {
                Files.EnsureAssetFolder(folder + "/Icons");
                string iconPath = folder + "/Icons/Canteen.png";
                File.WriteAllBytes(Files.Full(iconPath), png);
                AssetDatabase.ImportAsset(iconPath, ImportAssetOptions.ForceSynchronousImport);
                Art.SetImporter(iconPath, TexUse.Icon);
                ci.vendo.icon = AssetDatabase.LoadAssetAtPath<Texture2D>(iconPath);
                log.Add("  the canteen's picture was taken");
            }
            else log.Add("  the canteen has no taken picture: " + why);
            var canteenAsset = SaveItem(canteen, folder + "/Items", log);

            // the crate: vertex colors, a second UV set, and a drawn picture (no icon)
            var crate = Items.Root("Crate", ItemKind.Prop, "Supply Crate");
            var cr = crate.GetComponent<TubeKitItem>();
            cr.mass = 4f;
            cr.impactSound = art.Thud;
            cr.vendo.folders.Add("path:Tools and Toys/Field Kit");
            cr.vendo.description = "A wooden crate. Its picture is drawn by TubeKit in the game.";
            var cb = Items.Child(crate, "Box");
            Items.Draw(cb, art.Crate, crateMat).shadowCastingMode = ShadowCastingMode.On;
            Items.Box(cb, new Vector3(0f, 0.15f, 0f), new Vector3(0.42f, 0.3f, 0.32f));
            cb.AddComponent<TubeKitSurface>().surface = "WoodSpruce_48mm";
            var crateAsset = SaveItem(crate, folder + "/Items", log);

            return Profile(folder, "Field Kit", p =>
            {
                p.guid = "tubekit.test.fieldkit";
                p.modName = "Field Kit";
                p.assemblyName = "TubeKitTestFieldKit";
                p.description = "A canteen and a crate, made from generated art for TubeKit's tests.";
                p.source = "Field Kit by " + Author;
                p.items.Add(canteenAsset);
                p.items.Add(crateAsset);
            });
        }

        // ------------------------------------------------------------------------------------------ Rail Bits
        static GameObject RailItem(string id, string name, Mesh mesh, Material mat, float halfLength, List<string> log, string folder, Action<TubeKitItem> set)
        {
            var art = ModArt;
            var root = Items.Root(id, ItemKind.Attachment, name);
            var item = root.GetComponent<TubeKitItem>();
            item.mass = 0.04f;
            item.attachSound = art.Click;
            item.detachSound = art.Click;
            item.attachment.kind = AttachmentKind.Other;
            item.attachment.railSoundsFrom = Donor;
            item.vendo.folders.Add("item:" + Donor);
            item.vendo.folders.Add("game:ToolsAndToys");
            var body = Items.Child(root, "Body");
            Items.Draw(body, mesh, mat);
            Items.Box(body, mesh.bounds.center, mesh.bounds.size);
            body.AddComponent<TubeKitSurface>().surface = "MildSteel_10mm";
            Items.Child(root, "RailPoint").AddComponent<TubeKitAttachPoint>();
            var sensor = Items.Child(root, "Sensor", new Vector3(0f, 0.002f, 0f));
            sensor.AddComponent<TubeKitMountSensor>();
            Items.Box(sensor, Vector3.zero, new Vector3(0.02f, 0.008f, halfLength * 2f - 0.01f));
            Items.Grab(body, "Grip", Donor, new Vector3(0f, 0.012f, 0f)).copyPoint = "_MainGrip";
            set(item);
            return SaveItem(root, folder + "/Items", log);
        }

        static TubeKitModProfile MakeRailBits(List<string> log)
        {
            var art = ModArt;
            string folder = Root + "/RailBits";
            log.Add("Rail Bits");
            var polymer = Lit(folder, "RailBits_Polymer", new Color(0.12f, 0.12f, 0.11f), 0.35f, 0f, m =>
            {
                m.SetTexture("_BumpMap", art.CanvasNormal);
                m.SetFloat("_BumpScale", 0.4f);
                m.EnableKeyword("_NORMALMAP");
            });
            var alloy = Lit(folder, "RailBits_Alloy", new Color(0.16f, 0.16f, 0.17f), 0.55f, 1f);
            var cover = RailItem("RailCover", "Rail Cover", art.RailCover, polymer, 0.04f, log, folder, i =>
            {
                i.attachment.autoRailFootprint = true;
                i.vendo.description = "A polymer cover for a Picatinny rail.";
            });
            var riser = RailItem("Riser", "Rail Riser", art.Riser, alloy, 0.03f, log, folder, i =>
            {
                i.mass = 0.09f;
                i.attachment.autoRailFootprint = false;
                i.attachment.railFrom = -0.03f;
                i.attachment.railTo = 0.03f;
                i.vendo.description = "A short riser for a Picatinny rail.";
                i.vendo.related.Add("RailCover");
            });
            return Profile(folder, "Rail Bits", p =>
            {
                p.guid = "tubekit.test.railbits";
                p.modName = "Rail Bits";
                p.assemblyName = "TubeKitTestRailBits";
                p.description = "A rail cover and a riser, listed beside the game's lasers, for TubeKit's tests.";
                p.source = "Rail Bits by " + Author;
                p.items.Add(cover);
                p.items.Add(riser);
            });
        }

        // ------------------------------------------------------------------------------------------ Work Light
        static TubeKitModProfile MakeWorkLight(List<string> log)
        {
            var art = ModArt;
            string folder = Root + "/WorkLight";
            log.Add("Work Light");
            var body = Lit(folder, "WorkLight_Body", new Color(0.1f, 0.1f, 0.11f), 0.55f, 1f);
            var lensMat = new Material(Mats.Need(Mats.Unlit)) { name = "WorkLight_Lens" };
            lensMat.SetColor("_BaseColor", new Color(1f, 0.95f, 0.85f, 1f));
            Mats.Transparent(lensMat, 2);
            lensMat = Mats.Save(lensMat, folder + "/Materials");

            var root = Items.Root("WorkLight", ItemKind.Attachment, "Work Light");
            var item = root.GetComponent<TubeKitItem>();
            item.mass = 0.12f;
            item.attachment.kind = AttachmentKind.LaserLight;
            item.attachment.autoRailFootprint = false;
            item.attachment.railFrom = -0.04f;
            item.attachment.railTo = 0.04f;
            item.attachment.railSoundsFrom = Donor;
            item.attachSound = art.Click;
            item.detachSound = art.Click;
            item.vendo.folders.Add("item:" + Donor);
            item.vendo.folders.Add("game:ToolsAndToys");
            item.vendo.description = "A plain light for any Picatinny rail. Tap B or Y to switch it.";
            var toggle = root.AddComponent<TubeKitToggle>();
            toggle.toggleName = "Light";
            toggle.button = ToggleButton.Secondary;
            toggle.soundOn = art.Click;
            toggle.soundOff = art.Click;

            var hull = Items.Child(root, "Hull");
            Items.Box(hull, new Vector3(0f, 0.016f, 0f), new Vector3(0.032f, 0.032f, 0.11f));
            hull.AddComponent<TubeKitSurface>().surface = "MildSteel_10mm";
            Items.Grab(hull, "Grip", Donor, new Vector3(0f, 0.03f, -0.02f));
            Items.Draw(Items.Child(root, "Body"), art.LightBody, body).shadowCastingMode = ShadowCastingMode.On;
            var lens = Items.Child(root, "Lens", new Vector3(0f, 0.016f, 0.0505f));
            Items.Draw(lens, art.LightLens, lensMat);
            lens.AddComponent<TubeKitShowWhen>().toggleName = "Light";
            var beam = Items.Child(root, "Beam", new Vector3(0f, 0.016f, 0.052f));
            var light = beam.AddComponent<Light>();
            light.type = LightType.Spot;
            light.color = new Color(1f, 0.95f, 0.85f);
            light.intensity = 3f;
            light.range = 40f;
            light.spotAngle = 35f;
            light.innerSpotAngle = 21f;
            light.shadows = LightShadows.None;
            beam.AddComponent<TubeKitShowWhen>().toggleName = "Light";
            Items.Child(root, "RailPoint").AddComponent<TubeKitAttachPoint>();
            var sensor = Items.Child(root, "Sensor", new Vector3(0f, 0.002f, 0f));
            sensor.AddComponent<TubeKitMountSensor>();
            Items.Box(sensor, Vector3.zero, new Vector3(0.02f, 0.008f, 0.08f));
            var asset = SaveItem(root, folder + "/Items", log);

            return Profile(folder, "Work Light", p =>
            {
                p.guid = "tubekit.test.worklight";
                p.modName = "Work Light";
                p.assemblyName = "TubeKitTestWorkLight";
                p.description = "A rail light with a switch, for TubeKit's tests.";
                p.source = "Work Light by " + Author;
                p.items.Add(asset);
            });
        }

        // ------------------------------------------------------------------------------------------ rounds, magazines, guns
        const string Round9 = "Round_9x19mm_FMJ_115gr", PistolMag = "GPistol_9mm_17rd_Magazine", Pistol = "G17Gen3", Rifle = "M4A1";

        /// <summary>A round of one capsule: its origin at the case head, +z toward the bullet, a 9x19 cartridge's size.</summary>
        static GameObject Cartridge(string id, string name, Material brass)
        {
            var root = Items.Root(id, ItemKind.Prop, name);
            root.AddComponent<TubeKitRound>().template = Round9;
            Items.Prim(root, PrimitiveType.Capsule, "Cartridge", brass, new Vector3(0f, 0f, 0.01485f), Quaternion.Euler(90f, 0f, 0f),
                       new Vector3(0.0099f, 0.01485f, 0.0099f));
            return root;
        }

        /// <summary>
        /// A pistol magazine of one box standing as the template's does: long along y in the magazine's own frame, its
        /// top 0.025 m above the root (the point that meets the well, just under the top round), 0.028 by 0.038 across.
        /// </summary>
        static GameObject PistolMagazine(string id, string name, Material body, float length)
        {
            var root = Items.Root(id, ItemKind.Prop, name);
            var m = root.AddComponent<TubeKitMagazine>();
            m.template = PistolMag;
            m.colliders = ColliderSource.Template;
            Items.Prim(root, PrimitiveType.Cube, "Body", body, new Vector3(0f, 0.025f - length / 2f, 0f), null, new Vector3(0.028f, length, 0.038f));
            return root;
        }

        /// <summary>
        /// A slide of one box on G17Gen3, bound by role, built in the template's frame: the template's root is the
        /// item's root.
        /// </summary>
        static GameObject Slide(GameObject gun, Material mat, bool collider)
        {
            var slide = Items.Prim(gun, PrimitiveType.Cube, "Slide", mat, new Vector3(0f, 0.0082f, 0.092f), null, new Vector3(0.0255f, 0.035f, 0.184f));
            if (collider) Items.Box(slide, Vector3.zero, Vector3.one);
            slide.AddComponent<TubeKitPart>().role = PartRole.Slide;
            return slide;
        }

        /// <summary>
        /// The Sidearm pistol in the scene: a frame and a slide bound by role, a grip, a muzzle point, a trigger of its
        /// own layout, and the nodes' colliders.
        /// </summary>
        static GameObject SidearmPistol(string id, string name, Material slate, Material orange)
        {
            var gun = Items.Root(id, ItemKind.Prop, name);
            var fc = gun.AddComponent<TubeKitFirearm>();
            fc.template = Pistol;
            fc.mass = new OptionalFloat(0.9f);
            fc.hideTemplate = FirearmHide.All;
            fc.colliders = ColliderSource.Nodes;
            var frame = Items.Prim(gun, PrimitiveType.Cube, "Frame", slate, new Vector3(0f, -0.035f, 0.085f), null, new Vector3(0.028f, 0.03f, 0.19f));
            Items.Box(frame, Vector3.zero, Vector3.one);
            frame.AddComponent<TubeKitPart>().role = PartRole.Frame;
            var grip = Items.Prim(gun, PrimitiveType.Cube, "Grip", slate, new Vector3(0f, -0.085f, 0.035f), Quaternion.Euler(18f, 0f, 0f), new Vector3(0.032f, 0.1f, 0.05f));
            Items.Box(grip, Vector3.zero, Vector3.one);
            Slide(gun, orange, true);
            Items.Child(gun, "Muzzle", new Vector3(0f, 0.0115f, 0.18f)).AddComponent<TubeKitPoint>().role = PointRole.Muzzle;
            // a trigger of its own layout: bound to the Trigger role with Pivot on, so the G17's trigger is moved to this
            // node's origin (a centimeter or two from its own) and the blade below turns about it
            var trigger = Items.Child(gun, "Trigger", new Vector3(0f, -0.042f, 0.07f));
            Items.Prim(trigger, PrimitiveType.Cube, "TriggerBlade", orange, new Vector3(0f, -0.012f, 0f), null, new Vector3(0.006f, 0.022f, 0.006f));
            var tp = trigger.AddComponent<TubeKitPart>();
            tp.role = PartRole.Trigger;
            tp.pivot = true;
            return gun;
        }

        // ------------------------------------------------------------------------------------------ Sidearm
        static TubeKitModProfile MakeSidearm(List<string> log)
        {
            string folder = Root + "/Sidearm";
            log.Add("Sidearm");
            var brass = Lit(folder, "Sidearm_Brass", new Color(0.85f, 0.65f, 0.25f), 0.65f, 1f);
            var teal = Lit(folder, "Sidearm_Teal", new Color(0.1f, 0.55f, 0.55f), 0.4f, 0f);
            var slate = Lit(folder, "Sidearm_Slate", new Color(0.2f, 0.22f, 0.26f), 0.5f, 0.6f);
            var orange = Lit(folder, "Sidearm_Orange", new Color(0.95f, 0.45f, 0.1f), 0.4f, 0f);

            // the round: a 9x19 load 10 % faster than its template
            var round = Cartridge("Sidearm9", "Sidearm 9x19 +P", brass);
            round.GetComponent<TubeKitRound>().velocityScale = new OptionalFloat(1.1f);
            round.GetComponent<TubeKitItem>().vendo.description = "A 9x19 load 10 % faster than the game's 115 grain. For TubeKit's tests.";
            var roundAsset = SaveItem(round, folder + "/Items", log);

            // the magazine: 33 rounds on the G-pistol fit, with the template's colliders
            var mag = PistolMagazine("Sidearm33", "Sidearm 33-round magazine", teal, 0.21f);
            var mc = mag.GetComponent<TubeKitMagazine>();
            mc.capacity = new OptionalInt(33);
            mc.mass = new OptionalFloat(0.12f);
            mag.GetComponent<TubeKitItem>().vendo.description = "A 33-round magazine of the G-pistol fit. For TubeKit's tests.";
            var magAsset = SaveItem(mag, folder + "/Items", log);

            var gun = SidearmPistol("SidearmPistol", "Sidearm pistol", slate, orange);
            gun.GetComponent<TubeKitItem>().vendo.description = "A pistol on the G17 drawn by boxes. For TubeKit's tests.";
            var gunAsset = SaveItem(gun, folder + "/Items", log);

            return Profile(folder, "Sidearm", p =>
            {
                p.guid = "tubekit.test.sidearm";
                p.modName = "Sidearm";
                p.assemblyName = "TubeKitTestSidearm";
                p.tubeKitVersion = "1.0.0";
                p.description = "A pistol, a 33-round magazine, and a hot 9x19 load on game templates, for TubeKit's tests.";
                p.source = "Sidearm by " + Author;
                p.definitions.Clear();
                p.items.Add(roundAsset);
                p.items.Add(magAsset);
                p.items.Add(gunAsset);
            });
        }

        // ------------------------------------------------------------------------------------------ Carbine
        static TubeKitModProfile MakeCarbine(List<string> log)
        {
            string folder = Root + "/Carbine";
            log.Add("Carbine");
            var olive = Lit(folder, "Carbine_Olive", new Color(0.33f, 0.36f, 0.22f), 0.35f, 0f);
            var tan = Lit(folder, "Carbine_Tan", new Color(0.62f, 0.52f, 0.36f), 0.35f, 0f);

            // a rifle on M4A1 that hides only what it binds: the rest of the template is drawn as it is
            var gun = Items.Root("CarbineRifle", ItemKind.Prop, "Carbine");
            var fc = gun.AddComponent<TubeKitFirearm>();
            fc.template = Rifle;
            fc.hideTemplate = FirearmHide.Bound;
            fc.colliders = ColliderSource.Template;
            fc.slideTravel = new OptionalFloat(0.08f);
            // a handguard block bound by the template's object name (the M4A1's top handguard rail, which moves with
            // the receiver), and a stock block bound by role. The places are in the template's frame
            var handguard = Items.Prim(gun, PrimitiveType.Cube, "Handguard", olive, new Vector3(0f, 0.035f, 0.2f), null, new Vector3(0.055f, 0.055f, 0.2f));
            var hp = handguard.AddComponent<TubeKitPart>();
            hp.role = PartRole.ObjectName;
            hp.objectName = "_HandguardRailTop";
            var stock = Items.Prim(gun, PrimitiveType.Cube, "Stock", tan, new Vector3(0f, 0.005f, -0.24f), null, new Vector3(0.045f, 0.09f, 0.2f));
            stock.AddComponent<TubeKitPart>().role = PartRole.Stock;
            gun.GetComponent<TubeKitItem>().vendo.description = "An M4A1 with a handguard and a stock of its own. For TubeKit's tests.";
            var gunAsset = SaveItem(gun, folder + "/Items", log);

            return Profile(folder, "Carbine", p =>
            {
                p.guid = "tubekit.test.carbine";
                p.modName = "Carbine";
                p.assemblyName = "TubeKitTestCarbine";
                p.tubeKitVersion = "1.0.0";
                p.description = "A rifle on the game's M4A1 with a handguard and a stock of its own, for TubeKit's tests.";
                p.source = "Carbine by " + Author;
                p.definitions.Clear();
                p.items.Add(gunAsset);
            });
        }

        // ------------------------------------------------------------------------------------------ Own Cartridge
        static TubeKitModProfile MakeOwnCartridge(List<string> log)
        {
            string folder = Root + "/OwnCartridge";
            log.Add("Own Cartridge");
            var copper = Lit(folder, "OwnCartridge_Copper", new Color(0.8f, 0.4f, 0.25f), 0.65f, 1f);
            var purple = Lit(folder, "OwnCartridge_Purple", new Color(0.45f, 0.2f, 0.6f), 0.4f, 0f);
            var slate = Lit(folder, "OwnCartridge_Slate", new Color(0.2f, 0.22f, 0.26f), 0.5f, 0.6f);
            const string Caliber = "own:OwnCartridge9", Fit = "own:OwnCartridgeMag";

            // a round of the mod's own caliber
            var round = Cartridge("OwnCartridgeRound", "Own Cartridge round", copper);
            round.GetComponent<TubeKitRound>().caliber = Caliber;
            round.GetComponent<TubeKitItem>().vendo.description = "A round of a caliber of its own. For TubeKit's tests.";
            var roundAsset = SaveItem(round, folder + "/Items", log);

            // a magazine of the mod's own fit, holding only that caliber
            var mag = PistolMagazine("OwnCartridgeMag", "Own Cartridge magazine", purple, 0.13f);
            var mc = mag.GetComponent<TubeKitMagazine>();
            mc.fit = Fit;
            mc.calibers = new List<string> { Caliber };
            mag.GetComponent<TubeKitItem>().vendo.description = "A magazine of a fit and a caliber of its own. For TubeKit's tests.";
            var magAsset = SaveItem(mag, folder + "/Items", log);

            // a pistol that takes only them: the slide bound, the rest of the template drawn
            var gun = Items.Root("OwnCartridgePistol", ItemKind.Prop, "Own Cartridge pistol");
            var fc = gun.AddComponent<TubeKitFirearm>();
            fc.template = Pistol;
            fc.hideTemplate = FirearmHide.Bound;
            fc.calibers = new List<string> { Caliber };
            fc.fits = new List<string> { Fit };
            Slide(gun, slate, false);
            gun.GetComponent<TubeKitItem>().vendo.description = "A pistol that takes only the Own Cartridge round and magazine. For TubeKit's tests.";
            var gunAsset = SaveItem(gun, folder + "/Items", log);

            return Profile(folder, "Own Cartridge", p =>
            {
                p.guid = "tubekit.test.owncartridge";
                p.modName = "Own Cartridge";
                p.assemblyName = "TubeKitTestOwnCartridge";
                p.tubeKitVersion = "1.0.0";
                p.description = "A caliber and a magazine fit of its own, with a round, a magazine, and a pistol for them, for TubeKit's tests.";
                p.source = "Own Cartridge by " + Author;
                p.definitions.Clear();
                p.definitions.Add(new TubeKitDefinition { kind = DefinitionKind.Caliber, id = "OwnCartridge9", displayName = "Own Cartridge 9 mm", template = "RoundType_9x19mmParabellum" });
                p.definitions.Add(new TubeKitDefinition { kind = DefinitionKind.MagazineFit, id = "OwnCartridgeMag", displayName = "Own Cartridge magazine", template = "RC_Magazine_GPistol_9mm_FullSize" });
                p.items.Add(roundAsset);
                p.items.Add(magAsset);
                p.items.Add(gunAsset);
            });
        }

        // ------------------------------------------------------------------------------------------ Shaped Sidearm
        const string ShapedPistolId = "ShapedSidearmPistol", ShapedBlockId = "ShapedGripBlock";

        /// <summary>
        /// A copy of the Sidearm pistol under a GUID of its own with the hands shaped on its main grip, and a block whose
        /// grab point copies the hold of Laser_Nstar with a shaped hand. Each shape is built as the tool builds it: the
        /// right hand changed through the component's own helpers, the left filled by the tool's mirror, which reads the
        /// game's shapes from the project's hand sheet (tubekit.py hands --items G17Gen3,Laser_Nstar).
        /// </summary>
        static TubeKitModProfile MakeShapedSidearm(List<string> log)
        {
            string folder = Root + "/ShapedSidearm";
            log.Add("Shaped Sidearm");
            var teal = Lit(folder, "ShapedSidearm_Teal", new Color(0.1f, 0.55f, 0.55f), 0.4f, 0f);
            var slate = Lit(folder, "ShapedSidearm_Slate", new Color(0.2f, 0.22f, 0.26f), 0.5f, 0.6f);
            var orange = Lit(folder, "ShapedSidearm_Orange", new Color(0.95f, 0.45f, 0.1f), 0.4f, 0f);

            // the pistol: the main grip's right index finger and thumb closed a little, the trigger state's index finger
            // bent of its own, and the left hand of both shapes mirrored from the right
            var gun = SidearmPistol(ShapedPistolId, "Shaped Sidearm pistol", slate, orange);
            gun.GetComponent<TubeKitItem>().vendo.description = "The Sidearm pistol with the hands shaped on its grip. For TubeKit's tests.";
            var grip = HandMenus.AddFor(gun.GetComponent<TubeKitFirearm>(), "_MainGrip");
            grip.SetJoint(HandShape.Main, false, "index2", Quaternion.Euler(14f, 0f, 0f));
            grip.SetJoint(HandShape.Main, false, "index3", Quaternion.Euler(8f, 0f, 0f));
            grip.SetJoint(HandShape.Main, false, "thumb2", Quaternion.Euler(12f, 0f, 0f));
            grip.SetJoint("TRIGGER_PRESS", false, "index2", Quaternion.Euler(18f, 0f, 0f));
            Mirror(grip, log);
            var gunAsset = SaveItem(gun, folder + "/Items", log);

            // the block: the hold of the game's laser, its right hand's middle, ring, and little fingers closed and the
            // wrist moved 5 mm along the block, the left hand mirrored
            var block = Items.Root(ShapedBlockId, ItemKind.Prop, "Shaped grip block");
            var bi = block.GetComponent<TubeKitItem>();
            bi.mass = 0.3f;
            bi.vendo.folders.Add("path:Tools and Toys/Shaped Sidearm");
            bi.vendo.description = "A block that copies the hold of a game laser, with the hand shaped on it. For TubeKit's tests.";
            var body = Items.Child(block, "Body");
            var box = Items.Prim(body, PrimitiveType.Cube, "Block", teal, Vector3.zero, null, new Vector3(0.03f, 0.03f, 0.12f));
            Items.Box(box, Vector3.zero, Vector3.one);
            var point = Items.Grab(body, "Grip", Donor);
            point.copyPoint = "_MainGrip";
            var hold = HandMenus.AddTo(point);
            foreach (var finger in new[] { "middle2", "ring2", "little2" })
                hold.SetJoint(HandShape.Main, false, finger, Quaternion.Euler(15f, 0f, 0f));
            hold.Hand(HandShape.Main, false).SetWrist(new Vector3(0f, 0f, 0.005f), Quaternion.identity);
            Mirror(hold, log);
            var blockAsset = SaveItem(block, folder + "/Items", log);

            return Profile(folder, "Shaped Sidearm", p =>
            {
                p.guid = "tubekit.test.shapedsidearm";
                p.modName = "Shaped Sidearm";
                p.assemblyName = "TubeKitTestShapedSidearm";
                p.tubeKitVersion = "1.0.0";
                p.description = "The Sidearm pistol and a block with the hands shaped on their grips, for TubeKit's tests.";
                p.source = "Shaped Sidearm by " + Author;
                p.definitions.Clear();
                p.items.Add(gunAsset);
                p.items.Add(blockAsset);
            });
        }

        /// <summary>
        /// The left hand of every shape filled from the right by the tool's own mirror (Mirror All to Left). Without the
        /// game's shapes of the grab point in the project's hand sheet nothing is mirrored, and the run fails.
        /// </summary>
        static void Mirror(TubeKitHandShapes shapes, List<string> log)
        {
            var ctx = HandContext.Of(shapes);
            if (!ctx.Ready)
            {
                string why = shapes.transform.root.name + ": the left hand was not mirrored: " + ctx.Missing
                             + " Read the hands first: tubekit.py hands --items G17Gen3,Laser_Nstar --out <project>\\UserSettings\\TubeKit\\hands.";
                log.Add("  " + why);
                Failures.Add(why);
                return;
            }
            HandTool.Mirror(ctx, true, true);
            foreach (var s in shapes.shapes)
                log.Add("  " + shapes.transform.root.name + " " + (s.IsMain ? "main" : s.shape) + ": right " + HandData.Words(s.right, s.IsMain)
                        + ", left " + HandData.Words(s.left, s.IsMain));
        }

        // ------------------------------------------------------------------------------------------ Imported
        /// <summary>
        /// Imports a converted package (package) or converts and imports a first-game mod (from) into Assets/_Local,
        /// changes each item as an author would, and makes the Imported profile.
        /// </summary>
        internal static TubeKitModProfile ImportFirstGame(string from, string package, List<string> log, string assetFolder = LocalImport, string profileFolder = Root + "/Imported")
        {
            var options = new ImportOptions { Overwrite = true };
            ImportResult r;
            if (!string.IsNullOrEmpty(package))
            {
                log.Add("importing the package " + Path.GetFileName(package.TrimEnd('\\', '/')));
                r = PackageImporter.Import(Path.GetFullPath(package), assetFolder, options);
            }
            else
            {
                log.Add("converting and importing " + Path.GetFileName(from.TrimEnd('\\', '/')));
                r = H3vrImport.ConvertAndImport(Path.GetFullPath(from), assetFolder, options, line => log.Add("  " + line));
            }
            if (r == null) throw new InvalidOperationException("The import returned no result.");
            foreach (var i in r.Issues) log.Add("  " + i);
            foreach (var s in r.Skipped) log.Add("  not imported: " + s.Key + ": " + s.Value);
            if (!r.Ok || r.Prefabs.Count == 0) throw new InvalidOperationException("The import failed or made no items.");
            var changed = new List<GameObject>();
            foreach (var prefab in r.Prefabs)
            {
                string path = AssetDatabase.GetAssetPath(prefab);
                var contents = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    var item = contents.GetComponent<TubeKitItem>();
                    if (!item.displayName.EndsWith(" (ported)", StringComparison.Ordinal)) item.displayName += " (ported)";
                    if (!string.IsNullOrEmpty(item.vendo.name) && !item.vendo.name.EndsWith(" (ported)", StringComparison.Ordinal)) item.vendo.name += " (ported)";
                    item.vendo.folders = new List<string> { "path:Tools and Toys/Ported" };
                    PrefabUtility.SaveAsPrefabAsset(contents, path);
                    log.Add("  " + item.id + ": now " + item.displayName);
                }
                finally { PrefabUtility.UnloadPrefabContents(contents); }
                changed.Add(AssetDatabase.LoadAssetAtPath<GameObject>(path));
            }
            var profile = Profile(profileFolder, "Imported", p =>
            {
                p.guid = "tubekit.test.imported";
                p.modName = "Imported";
                p.assemblyName = "TubeKitTestImported";
                p.description = "A converted first-game mod, imported, changed, and exported, for TubeKit's tests.";
                p.source = r.Record != null && !string.IsNullOrEmpty(r.Record.source) ? r.Record.source : "a converted first-game mod";
                p.convertedItemsAreMine = false;
                p.items.AddRange(changed);
                // the package's own calibers and fits, which its rounds, magazines, and guns name as own:<id>, as the
                // window's import gives them to its profile
                p.definitions.Clear();
                Definitions(p, r.Definitions, log);
                p.tubeKitVersion = NeededVersion(changed, p.definitions.Count > 0);
            });
            foreach (var g in changed)
                log.Add("  " + g.name + ": " + Issues.Text(ItemExporter.Validate(g)));
            AssetDatabase.SaveAssets();
            return profile;
        }

        /// <summary>An import's definitions into a profile, each replacing one of the same ID.</summary>
        internal static void Definitions(TubeKitModProfile p, IEnumerable<TubeKitDefinition> defs, List<string> log)
        {
            if (p.definitions == null) p.definitions = new List<TubeKitDefinition>();
            foreach (var d in defs ?? new TubeKitDefinition[0])
            {
                if (d == null) continue;
                var copy = new TubeKitDefinition { kind = d.kind, id = d.id, displayName = d.displayName, template = d.template, contentId = d.contentId };
                int at = p.definitions.FindIndex(x => x != null && (x.id ?? "").Trim() == (d.id ?? "").Trim());
                if (at >= 0) p.definitions[at] = copy;
                else p.definitions.Add(copy);
                log?.Add("  definition " + (d.kind == DefinitionKind.Caliber ? "caliber " : "magazine fit ") + d.id);
            }
        }

        /// <summary>The oldest TubeKit the items need: ItemExporter.TemplateKindsVersion with a round, a magazine, a gun, or definitions, else 1.0.0, the first release.</summary>
        internal static string NeededVersion(IEnumerable<GameObject> items, bool definitions)
        {
            bool kinds = definitions || items.Any(g => g != null && (g.GetComponent<TubeKitRound>() || g.GetComponent<TubeKitMagazine>() || g.GetComponent<TubeKitFirearm>()));
            return kinds ? ItemExporter.TemplateKindsVersion : "1.0.0";
        }

        // ------------------------------------------------------------------------------------------ finding a profile
        /// <summary>A profile by its asset path, its file name, or its mod name.</summary>
        internal static TubeKitModProfile Find(string nameOrPath)
        {
            if (string.IsNullOrEmpty(nameOrPath)) return null;
            var direct = AssetDatabase.LoadAssetAtPath<TubeKitModProfile>(nameOrPath.Replace('\\', '/'));
            if (direct) return direct;
            foreach (var g in AssetDatabase.FindAssets("t:TubeKitModProfile"))
            {
                string path = AssetDatabase.GUIDToAssetPath(g);
                var p = AssetDatabase.LoadAssetAtPath<TubeKitModProfile>(path);
                if (!p) continue;
                if (string.Equals(p.modName, nameOrPath, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(Path.GetFileNameWithoutExtension(path), nameOrPath, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(p.guid, nameOrPath, StringComparison.OrdinalIgnoreCase))
                    return p;
            }
            return null;
        }
    }
}
