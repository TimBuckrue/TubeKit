// GameObject > TubeKit > Prop, Rail Attachment, and Rail Light: a complete item the game accepts, made of Unity's own
// shapes with URP Lit materials saved beside the prefab, or wrapped around the selected mesh. Values follow the recipes
// docs\recipes\rail-attachment.md and rail-light.md.
// Pistol, Rifle, Magazine, and Round: the kinds made from a template, always from shapes, built in the template's frame
// with the sizes of TubeKit's own test mod (tests\templates\mod), which ran in the game. Gloves: a glove skin on the
// game's tactical gloves, with a base map of colored squares made here and saved beside the prefab, to paint over.
// Each saves the prefab, leaves a copy in the scene to look at, and selects the prefab, so the Inspector edits what the
// build reads.
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace TubeKit.Unity.Editor
{
    internal enum StarterKind { Prop = 0, RailAttachment = 1, RailLight = 2, Pistol = 3, Rifle = 4, Magazine = 5, Round = 6, Gloves = 7, Knife = 8, MuzzleDevice = 9, RailLaser = 20, ReflexSight = 21, Scope = 22 }

    internal static partial class Starters
    {
        const string LitShader = "Universal Render Pipeline/Lit";

        [MenuItem("GameObject/TubeKit/Prop", false, 10)]
        static void PropMenu(MenuCommand c) { FromMenu(StarterKind.Prop, c); }

        [MenuItem("GameObject/TubeKit/Rail Attachment", false, 11)]
        static void AttachmentMenu(MenuCommand c) { FromMenu(StarterKind.RailAttachment, c); }

        [MenuItem("GameObject/TubeKit/Rail Light", false, 12)]
        static void LightMenu(MenuCommand c) { FromMenu(StarterKind.RailLight, c); }

        [MenuItem("GameObject/TubeKit/Pistol", false, 30)]
        static void PistolMenu(MenuCommand c) { FromMenu(StarterKind.Pistol, c); }

        [MenuItem("GameObject/TubeKit/Rifle", false, 31)]
        static void RifleMenu(MenuCommand c) { FromMenu(StarterKind.Rifle, c); }

        [MenuItem("GameObject/TubeKit/Magazine", false, 32)]
        static void MagazineMenu(MenuCommand c) { FromMenu(StarterKind.Magazine, c); }

        [MenuItem("GameObject/TubeKit/Round", false, 33)]
        static void RoundMenu(MenuCommand c) { FromMenu(StarterKind.Round, c); }

        [MenuItem("GameObject/TubeKit/Gloves", false, 34)]
        static void GlovesMenu(MenuCommand c) { FromMenu(StarterKind.Gloves, c); }

        [MenuItem("GameObject/TubeKit/Knife", false, 35)]
        static void KnifeMenu(MenuCommand c) { FromMenu(StarterKind.Knife, c); }

        [MenuItem("GameObject/TubeKit/Muzzle Device", false, 36)]
        static void DeviceMenu(MenuCommand c) { FromMenu(StarterKind.MuzzleDevice, c); }

        [MenuItem("TubeKit/Create/Muzzle Device", false, 106)]
        static void DeviceMenu2() { FromMenu(StarterKind.MuzzleDevice, null); }

        [MenuItem("TubeKit/Create/Knife", false, 105)]
        static void KnifeMenu2() { FromMenu(StarterKind.Knife, null); }

        [MenuItem("TubeKit/Create/Gloves", false, 104)]
        static void GlovesMenu2() { FromMenu(StarterKind.Gloves, null); }

        [MenuItem("TubeKit/Create/Pistol", false, 100)]
        static void PistolMenu2() { FromMenu(StarterKind.Pistol, null); }

        [MenuItem("TubeKit/Create/Rifle", false, 101)]
        static void RifleMenu2() { FromMenu(StarterKind.Rifle, null); }

        [MenuItem("TubeKit/Create/Magazine", false, 102)]
        static void MagazineMenu2() { FromMenu(StarterKind.Magazine, null); }

        [MenuItem("TubeKit/Create/Round", false, 103)]
        static void RoundMenu2() { FromMenu(StarterKind.Round, null); }

        [MenuItem("TubeKit/Create/Prop", false, 80)]
        static void PropMenu2() { FromMenu(StarterKind.Prop, null); }

        [MenuItem("TubeKit/Create/Rail Attachment", false, 81)]
        static void AttachmentMenu2() { FromMenu(StarterKind.RailAttachment, null); }

        [MenuItem("TubeKit/Create/Rail Light", false, 82)]
        static void LightMenu2() { FromMenu(StarterKind.RailLight, null); }

        internal static string DefaultName(StarterKind kind)
        {
            switch (kind)
            {
                case StarterKind.Prop: return "Prop";
                case StarterKind.RailAttachment: return "Rail Attachment";
                case StarterKind.RailLight: return "Rail Light";
                case StarterKind.RailLaser: return "Rail Laser";
                case StarterKind.ReflexSight: return "Reflex Sight";
                case StarterKind.MuzzleDevice: return "Muzzle Device";
                default: return kind.ToString();
            }
        }

        /// <summary>A round, a magazine, a gun, or a glove: made from a template, always from shapes (a glove from a texture).</summary>
        internal static bool IsTemplateKind(StarterKind kind) => kind >= StarterKind.Pistol && kind < StarterKind.RailLaser;

        /// <summary>The game glove the Gloves starter is made from.</summary>
        internal const string GloveTemplate = "Gloves_Tactical_1";

        /// <summary>The game melee item the Knife starter is made from.</summary>
        internal const string KnifeTemplate = "KitchenKnife";

        /// <summary>The game muzzle device the Muzzle Device starter is made from.</summary>
        internal const string DeviceTemplate = "MuzzleDevice_A2FlashHider";

        /// <summary>The game item each template starter is made from.</summary>
        internal static string TemplateOf(StarterKind kind)
        {
            switch (kind)
            {
                case StarterKind.Pistol: return "G17Gen3";
                case StarterKind.Rifle: return "M4A1";
                case StarterKind.Magazine: return "GPistol_9mm_17rd_Magazine";
                case StarterKind.Round: return "Round_9x19mm_FMJ_115gr";
                case StarterKind.Gloves: return GloveTemplate;
                case StarterKind.Knife: return KnifeTemplate;
                case StarterKind.MuzzleDevice: return DeviceTemplate;
                default: return null;
            }
        }

        static void FromMenu(StarterKind kind, MenuCommand command)
        {
            // with several objects selected, Unity calls a GameObject menu item once for each: act once
            if (command != null && command.context != null && Selection.gameObjects.Length > 1 && command.context != Selection.activeGameObject) return;
            var folder = ItemFolder(true);
            if (folder == null) return;
            var selected = Selection.activeGameObject;
            GameObject wrap = null;
            if (!IsTemplateKind(kind) && !IsPartKind(kind) && selected != null && !EditorUtility.IsPersistent(selected) && selected.GetComponentInParent<TubeKitItem>(true) == null
                && selected.GetComponentInChildren<MeshFilter>(true) != null)
            {
                if (PrefabUtility.IsPartOfPrefabInstance(selected) && !PrefabUtility.IsAnyPrefabInstanceRoot(selected))
                {
                    EditorUtility.DisplayDialog("TubeKit", selected.name + " is inside a prefab. Unpack the prefab first, or select nothing to make the item from shapes.", "OK");
                    return;
                }
                wrap = selected;
            }

            var profile = Ui.OpenProfile;
            var name = wrap != null ? wrap.name : DefaultName(kind);
            var path = AssetDatabase.GenerateUniqueAssetPath(folder + "/" + name + ".prefab");
            name = Path.GetFileNameWithoutExtension(path);
            var ids = new HashSet<string>();
            if (profile != null && profile.items != null)
                foreach (var go in profile.items)
                {
                    var it = go != null ? go.GetComponent<TubeKitItem>() : null;
                    if (it != null && !string.IsNullOrEmpty(it.id)) ids.Add(it.id);
                }
            var id = Ui.Unique(Ui.IdFromName(name).Length > 0 ? Ui.IdFromName(name) : "Item", ids, "");

            var instance = Make(kind, path, id, Ui.NameFromId(name), wrap, true, out string why);
            if (instance == null)
            {
                if (why != null) EditorUtility.DisplayDialog("TubeKit", why, "OK");
                return;
            }
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (profile != null && asset != null) AddToProfile(profile, asset);
            SelectMade(instance, asset);
        }

        /// <summary>
        /// After a starter: the prefab asset is selected and pinged, so the Inspector edits what the build reads. The copy
        /// left in the scene is there to look at. Its own changes are a check of their own (SceneCopies).
        /// </summary>
        internal static void SelectMade(GameObject instance, GameObject asset)
        {
            if (asset != null)
            {
                Selection.activeObject = asset;
                EditorGUIUtility.PingObject(asset);
            }
            else if (instance != null) Selection.activeGameObject = instance;
        }

        internal static void AddToProfile(TubeKitModProfile profile, GameObject asset)
        {
            if (profile == null || asset == null) return;
            if (profile.items == null) profile.items = new List<GameObject>();
            if (profile.items.Contains(asset)) return;
            Undo.RecordObject(profile, "Add Item");
            profile.items.Add(asset);
            // a round, a magazine, or a gun needs the TubeKit that reads them, and a glove the one that reads format 7
            if (TemplateGhost.KindOf(asset.GetComponent<TubeKitItem>()) != null && ItemExporter.OlderThan(profile.tubeKitVersion, ItemExporter.TemplateKindsVersion))
                profile.tubeKitVersion = ItemExporter.TemplateKindsVersion;
            if (asset.GetComponent<TubeKitGloves>() != null && ItemExporter.OlderThan(profile.tubeKitVersion, ItemExporter.GlovesVersion))
                profile.tubeKitVersion = ItemExporter.GlovesVersion;
            // format 10: a melee weapon needs the TubeKit that reads it
            if (asset.GetComponent<TubeKitMelee>() != null && ItemExporter.OlderThan(profile.tubeKitVersion, ItemExporter.MeleeVersion))
                profile.tubeKitVersion = ItemExporter.MeleeVersion;
            // format 8: a skin, or a game part on a node, needs the TubeKit that reads them
            if (asset.GetComponent<TubeKitSkin>() != null && ItemExporter.OlderThan(profile.tubeKitVersion, ItemExporter.SkinsVersion))
                profile.tubeKitVersion = ItemExporter.SkinsVersion;
            if (asset.GetComponentInChildren<TubeKitGamePart>(true) != null && ItemExporter.OlderThan(profile.tubeKitVersion, ItemExporter.GamePartsVersion))
                profile.tubeKitVersion = ItemExporter.GamePartsVersion;
            // format 6: a laser, a sight, a scope, or a mount needs the TubeKit that reads them (StartersParts.cs)
            if (HasParts(asset) && ItemExporter.OlderThan(profile.tubeKitVersion, ItemExporter.FormatSixVersion))
                profile.tubeKitVersion = ItemExporter.FormatSixVersion;
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssetIfDirty(profile);
        }

        /// <summary>
        /// The folder for new items: Items beside the open profile. With no profile open, asked for, and kept for this
        /// session only.
        /// </summary>
        static string ItemFolder(bool ask)
        {
            var profile = Ui.OpenProfile;
            var profilePath = profile != null ? AssetDatabase.GetAssetPath(profile) : null;
            if (!string.IsNullOrEmpty(profilePath))
            {
                var dir = (Path.GetDirectoryName(profilePath) ?? "Assets").Replace('\\', '/');
                var items = dir + "/Items";
                EnsureFolder(items);
                return items;
            }
            const string key = "TubeKit.ItemFolder";
            var kept = SessionState.GetString(key, "");
            if (!string.IsNullOrEmpty(kept) && AssetDatabase.IsValidFolder(kept)) return kept;
            string folder = "Assets/TubeKit/Items";
            if (ask && !Application.isBatchMode)
            {
                EnsureFolder("Assets/TubeKit");
                var chosen = EditorUtility.SaveFolderPanel("Folder for New Items", "Assets/TubeKit", "Items");
                if (string.IsNullOrEmpty(chosen)) return null;
                var rel = ToAssetPath(chosen);
                if (rel == null)
                {
                    EditorUtility.DisplayDialog("TubeKit", "The folder must be inside this project's Assets folder. Choose again.", "OK");
                    return null;
                }
                folder = rel;
            }
            EnsureFolder(folder);
            SessionState.SetString(key, folder);
            return folder;
        }

        static string ToAssetPath(string full)
        {
            var root = Path.GetFullPath(Path.GetDirectoryName(Application.dataPath) ?? "").Replace('\\', '/').TrimEnd('/') + "/";
            var f = Path.GetFullPath(full).Replace('\\', '/');
            if (!f.StartsWith(root, StringComparison.OrdinalIgnoreCase)) return null;
            var rel = f.Substring(root.Length).TrimEnd('/');
            return rel == "Assets" || rel.StartsWith("Assets/", StringComparison.Ordinal) ? rel : null;
        }

        internal static void EnsureFolder(string folder)
        {
            H3vrConvert.EnsureAssetFolder(folder);
        }

        // ------------------------------------------------------------------------------------------------ making
        /// <summary>
        /// Makes the item and saves it as a prefab at prefabPath, with its materials beside it. inScene leaves a connected
        /// instance in the open scene and returns it. Otherwise returns the prefab asset. Null with why when it cannot.
        /// </summary>
        internal static GameObject Make(StarterKind kind, string prefabPath, string id, string displayName, GameObject wrap, bool inScene, out string why)
        {
            why = null;
            if (Shader.Find(LitShader) == null)
            {
                why = "URP's Lit shader is not in this project. Run TubeKit > Set Up Project first.";
                return null;
            }
            string folder = Path.GetDirectoryName(prefabPath)?.Replace('\\', '/') ?? "Assets";
            string baseName = Path.GetFileNameWithoutExtension(prefabPath);
            EnsureFolder(folder);

            var root = new GameObject(baseName);
            if (inScene) Undo.RegisterCreatedObjectUndo(root, "Create " + DefaultName(kind));
            var item = root.AddComponent<TubeKitItem>();
            item.id = id;
            item.displayName = displayName;
            bool attachment = kind == StarterKind.RailAttachment || kind == StarterKind.RailLight || IsPartKind(kind);
            item.kind = attachment ? ItemKind.Attachment : ItemKind.Prop;

            try
            {
                if (IsTemplateKind(kind)) TemplateShapes(kind, root, folder, baseName);
                else if (IsPartKind(kind)) PartShapes(kind, root, item, folder, baseName);   // format 6 (StartersParts.cs)
                else if (wrap != null) Wrap(kind, root, item, wrap);
                else Shapes(kind, root, item, folder, baseName);
                if (attachment)
                {
                    item.attachment.mounts = new List<string> { Parts.Picatinny };
                    item.attachment.railSoundsFrom = Parts.RailDonor;
                    // a laser as the game's: while mounted, a hand on its grip holds the gun and switches the laser
                    item.attachment.allowDirectGrab = kind != StarterKind.RailLaser;
                    item.vendo.folders = new List<string> { "item:" + Parts.RailDonor, "game:ToolsAndToys" };
                }
            }
            catch (Exception e)
            {
                why = "The item could not be made: " + e.Message;
                if (!inScene) Object.DestroyImmediate(root);
                return null;
            }

            if (inScene)
            {
                if (wrap == null)
                {
                    var sv = SceneView.lastActiveSceneView;
                    if (sv != null) root.transform.position = sv.pivot;
                }
                var asset = PrefabUtility.SaveAsPrefabAssetAndConnect(root, prefabPath, InteractionMode.UserAction);
                if (asset == null) { why = "Unity did not save " + prefabPath + "."; return null; }
                return root;
            }
            var saved = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            Object.DestroyImmediate(root);
            if (saved == null) why = "Unity did not save " + prefabPath + ".";
            return saved;
        }

        static void Shapes(StarterKind kind, GameObject root, TubeKitItem item, string folder, string baseName)
        {
            switch (kind)
            {
                case StarterKind.Prop:
                {
                    var body = Mat(folder, baseName + " Body", new Color(0.55f, 0.42f, 0.3f), 0f, 0.7f, Color.black);
                    Shape(root, "Body", PrimitiveType.Cube, body, new Vector3(0f, 0.04f, 0f), Quaternion.identity, new Vector3(0.12f, 0.08f, 0.18f), true);
                    item.mass = 0.6f;
                    break;
                }
                case StarterKind.RailAttachment:
                {
                    var steel = Mat(folder, baseName + " Steel", new Color(0.12f, 0.12f, 0.13f), 1f, 0.45f, Color.black);
                    Shape(root, "Body", PrimitiveType.Cube, steel, new Vector3(0f, 0.012f, 0f), Quaternion.identity, new Vector3(0.025f, 0.024f, 0.06f), true);
                    Point(root, "RailPoint", Vector3.zero).AddComponent<TubeKitAttachPoint>();
                    Sensor(root, new Vector3(0f, 0.002f, 0f), new Vector3(0.02f, 0.01f, 0.05f));
                    Grip(root, new Vector3(0f, 0.012f, 0f), Parts.RailDonorPoint);
                    item.mass = 0.08f;
                    item.defaultSurface = Parts.Steel;
                    item.attachment.kind = AttachmentKind.Other;
                    item.attachment.autoRailFootprint = false;
                    item.attachment.railFrom = -0.03f;
                    item.attachment.railTo = 0.03f;
                    break;
                }
                default:
                {
                    var body = Mat(folder, baseName + " Body", new Color(0.1f, 0.1f, 0.11f), 1f, 0.45f, Color.black);
                    var lens = Mat(folder, baseName + " Lens", new Color(1f, 0.95f, 0.85f), 0f, 0.1f, new Color(1f, 0.95f, 0.85f) * 2f);
                    var hull = Point(root, "Hull", Vector3.zero);
                    var hb = hull.AddComponent<BoxCollider>();
                    hb.center = new Vector3(0f, 0.016f, 0f);
                    hb.size = new Vector3(0.032f, 0.032f, 0.11f);
                    var alongZ = Quaternion.Euler(90f, 0f, 0f);
                    Shape(root, "Body", PrimitiveType.Cylinder, body, new Vector3(0f, 0.016f, 0f), alongZ, new Vector3(0.03f, 0.05f, 0.03f), false);
                    var lensGo = Shape(root, "Lens", PrimitiveType.Cylinder, lens, new Vector3(0f, 0.016f, 0.0505f), alongZ, new Vector3(0.026f, 0.001f, 0.026f), false);
                    lensGo.AddComponent<TubeKitShowWhen>().toggleName = "Light";
                    Beam(root, new Vector3(0f, 0.016f, 0.052f));
                    Point(root, "RailPoint", Vector3.zero).AddComponent<TubeKitAttachPoint>();
                    Sensor(root, new Vector3(0f, 0.002f, 0f), new Vector3(0.02f, 0.008f, 0.08f));
                    Grip(root, new Vector3(0f, 0.016f, 0f), "");
                    Toggle(root);
                    item.mass = 0.12f;
                    item.defaultSurface = Parts.Steel;
                    item.attachment.kind = AttachmentKind.LaserLight;
                    item.attachment.autoRailFootprint = false;
                    item.attachment.railFrom = -0.04f;
                    item.attachment.railTo = 0.04f;
                    break;
                }
            }
        }

        /// <summary>
        /// A round, a magazine, or a gun from shapes. The root is the template's root: a gun's model is built in the
        /// template's frame, a magazine's root is the point that meets the well, and a round's is the case head with +z
        /// toward the bullet. Every value the kind's component leaves off is the template's.
        /// </summary>
        static void TemplateShapes(StarterKind kind, GameObject root, string folder, string baseName)
        {
            switch (kind)
            {
                case StarterKind.Pistol:
                {
                    var frameMat = Mat(folder, baseName + " Frame", new Color(0.2f, 0.22f, 0.26f), 0f, 0.6f, Color.black);
                    var slideMat = Mat(folder, baseName + " Slide", new Color(0.12f, 0.12f, 0.13f), 1f, 0.4f, Color.black);
                    root.AddComponent<TubeKitFirearm>().template = TemplateOf(kind);
                    // one silhouette on the G17's own lines: the frame lies under the slide and overlaps its lower edge, the
                    // grip's top ends inside the frame, and the trigger guard joins the grip to the frame. Each shape is a
                    // little narrower than the one it runs into, so no two faces share a plane
                    var frame = Shape(root, "Frame", PrimitiveType.Cube, frameMat, new Vector3(0f, -0.015f, 0.0855f), Quaternion.identity, new Vector3(0.027f, 0.014f, 0.193f), true);
                    frame.AddComponent<TubeKitPart>().role = PartRole.Frame;
                    Shape(root, "Grip", PrimitiveType.Cube, frameMat, new Vector3(0f, -0.054f, 0.024f), Quaternion.Euler(20f, 0f, 0f), new Vector3(0.025f, 0.084f, 0.048f), true);
                    Shape(root, "TriggerGuard", PrimitiveType.Cube, frameMat, new Vector3(0f, -0.051f, 0.0745f), Quaternion.identity, new Vector3(0.012f, 0.004f, 0.059f), false);
                    Shape(root, "TriggerGuardFront", PrimitiveType.Cube, frameMat, new Vector3(0f, -0.0375f, 0.102f), Quaternion.identity, new Vector3(0.012f, 0.031f, 0.004f), false);
                    var slide = Shape(root, "Slide", PrimitiveType.Cube, slideMat, new Vector3(0f, 0.0082f, 0.092f), Quaternion.identity, new Vector3(0.0255f, 0.035f, 0.184f), true);
                    slide.AddComponent<TubeKitPart>().role = PartRole.Slide;
                    Point(root, "Muzzle", new Vector3(0f, 0.0115f, 0.18f)).AddComponent<TubeKitPoint>().role = PointRole.Muzzle;
                    break;
                }
                case StarterKind.Rifle:
                {
                    var body = Mat(folder, baseName + " Receiver", new Color(0.16f, 0.16f, 0.15f), 0.6f, 0.5f, Color.black);
                    var furniture = Mat(folder, baseName + " Furniture", new Color(0.32f, 0.29f, 0.22f), 0f, 0.7f, Color.black);
                    var steel = Mat(folder, baseName + " Steel", new Color(0.1f, 0.1f, 0.11f), 1f, 0.35f, Color.black);
                    root.AddComponent<TubeKitFirearm>().template = TemplateOf(kind);
                    // one silhouette on the M4A1's own lines: the receiver's and the handguard's tops are the template's rails
                    // (y 0.031), the handguard's bottom and sides are its other rails, the barrel ends at the template's
                    // muzzle, and the buffer tube joins the receiver to the stock
                    var receiver = Shape(root, "Receiver", PrimitiveType.Cube, body, new Vector3(0f, -0.007f, -0.0865f), Quaternion.identity, new Vector3(0.032f, 0.076f, 0.207f), true);
                    receiver.AddComponent<TubeKitPart>().role = PartRole.Frame;
                    Shape(root, "Handguard", PrimitiveType.Cube, furniture, new Vector3(0f, 0.0017f, 0.1015f), Quaternion.identity, new Vector3(0.055f, 0.0586f, 0.169f), true);
                    Shape(root, "Barrel", PrimitiveType.Cylinder, steel, new Vector3(0f, 0f, 0.2035f), Quaternion.Euler(90f, 0f, 0f), new Vector3(0.018f, 0.1865f, 0.018f), false);
                    Shape(root, "BufferTube", PrimitiveType.Cylinder, steel, new Vector3(0f, 0.004f, -0.275f), Quaternion.Euler(90f, 0f, 0f), new Vector3(0.03f, 0.088f, 0.03f), false);
                    Shape(root, "Stock", PrimitiveType.Cube, furniture, new Vector3(0f, -0.018f, -0.3125f), Quaternion.identity, new Vector3(0.04f, 0.08f, 0.125f), true);
                    Shape(root, "Grip", PrimitiveType.Cube, furniture, new Vector3(0f, -0.081f, -0.166f), Quaternion.Euler(20f, 0f, 0f), new Vector3(0.03f, 0.095f, 0.045f), true);
                    break;
                }
                case StarterKind.Gloves:
                {
                    // no node: the pickup object is the template's. The base map is the author's to paint
                    var gl = root.AddComponent<TubeKitGloves>();
                    gl.template = TemplateOf(kind);
                    gl.baseMap = GridTexture(folder, baseName + " Base");
                    break;
                }
                case StarterKind.Knife:
                {
                    // on the kitchen knife's own lines: the handle on its handle's collider, and the Blade node on its blade, so
                    // the cut runs where the shape is. The blade's shape is a child, so a model of its own goes under Blade
                    var handleMat = Mat(folder, baseName + " Handle", new Color(0.18f, 0.12f, 0.08f), 0f, 0.7f, Color.black);
                    var steel = Mat(folder, baseName + " Steel", new Color(0.7f, 0.72f, 0.75f), 1f, 0.3f, Color.black);
                    root.AddComponent<TubeKitMelee>().template = TemplateOf(kind);
                    Shape(root, "Handle", PrimitiveType.Cube, handleMat, new Vector3(0f, -0.0012f, -0.0122f), Quaternion.identity, new Vector3(0.019f, 0.028f, 0.122f), true);
                    var blade = Point(root, "Blade", new Vector3(0f, -0.0213f, 0.05f));
                    blade.transform.localRotation = new Quaternion(-0.0275f, -0.0275f, -0.7066f, 0.7066f);
                    var tb = blade.AddComponent<TubeKitBlade>();
                    tb.blade = 0;
                    tb.collidersFromThisNode = true;
                    var shape = Shape(blade, "BladeShape", PrimitiveType.Cube, steel, Vector3.zero, Quaternion.identity, new Vector3(0.01f, 0.046f, 0.207f), true);
                    shape.transform.SetPositionAndRotation(root.transform.TransformPoint(new Vector3(0f, -0.0089f, 0.1508f)), root.transform.rotation);
                    break;
                }
                case StarterKind.MuzzleDevice:
                {
                    // on the A2 flash hider's own lines: the root is the end of its thread, and the body runs to its front
                    var steel = Mat(folder, baseName + " Steel", new Color(0.12f, 0.12f, 0.13f), 1f, 0.45f, Color.black);
                    root.AddComponent<TubeKitMuzzleDevice>().template = TemplateOf(kind);
                    Shape(root, "Body", PrimitiveType.Cylinder, steel, new Vector3(0f, 0f, 0.0236f), Quaternion.Euler(90f, 0f, 0f), new Vector3(0.022f, 0.0236f, 0.022f), false);
                    break;
                }
                case StarterKind.Magazine:
                {
                    var polymer = Mat(folder, baseName + " Body", new Color(0.1f, 0.1f, 0.1f), 0f, 0.65f, Color.black);
                    root.AddComponent<TubeKitMagazine>().template = TemplateOf(kind);
                    Shape(root, "Body", PrimitiveType.Cube, polymer, new Vector3(0f, -0.031f, 0.001f), Quaternion.identity, new Vector3(0.024f, 0.124f, 0.034f), false);
                    Shape(root, "Base", PrimitiveType.Cube, polymer, new Vector3(0f, -0.096f, 0.001f), Quaternion.identity, new Vector3(0.028f, 0.008f, 0.038f), false);
                    break;
                }
                default:
                {
                    var brass = Mat(folder, baseName + " Case", new Color(0.78f, 0.6f, 0.3f), 1f, 0.35f, Color.black);
                    var copper = Mat(folder, baseName + " Bullet", new Color(0.8f, 0.45f, 0.28f), 1f, 0.4f, Color.black);
                    root.AddComponent<TubeKitRound>().template = TemplateOf(kind);
                    var alongZ = Quaternion.Euler(90f, 0f, 0f);
                    Shape(root, "Case", PrimitiveType.Cylinder, brass, new Vector3(0f, 0f, 0.0095f), alongZ, new Vector3(0.0099f, 0.0095f, 0.0099f), false);
                    Shape(root, "Bullet", PrimitiveType.Capsule, copper, new Vector3(0f, 0f, 0.0233f), alongZ, new Vector3(0.009f, 0.0063f, 0.009f), false);
                    break;
                }
            }
        }

        /// <summary>The selected object under a new root: at the bottom of its mesh for an attachment, so the rail meets its underside.</summary>
        static void Wrap(StarterKind kind, GameObject root, TubeKitItem item, GameObject wrap)
        {
            var b = WorldBounds(wrap);
            root.transform.position = kind == StarterKind.Prop ? b.center : new Vector3(b.center.x, b.min.y, b.center.z);
            root.transform.rotation = Quaternion.identity;
            if (wrap.transform.parent != null) Undo.SetTransformParent(root.transform, wrap.transform.parent, "Create Item");
            Undo.SetTransformParent(wrap.transform, root.transform, "Create Item");
            if (wrap.GetComponentInChildren<Collider>(true) == null)
            {
                var mf = wrap.GetComponentInChildren<MeshFilter>(true);
                Undo.AddComponent<BoxCollider>(mf.gameObject);
            }
            var size = b.size;
            float volume = Mathf.Max(1e-6f, size.x * size.y * size.z);
            item.mass = Mathf.Clamp((float)Math.Round(volume * 600f, 3), 0.05f, 10f);
            if (kind == StarterKind.Prop) return;

            var local = new Bounds(root.transform.InverseTransformPoint(b.center), size);
            Point(root, "RailPoint", Vector3.zero).AddComponent<TubeKitAttachPoint>();
            Sensor(root, new Vector3(0f, 0.002f, 0f), new Vector3(Mathf.Min(Mathf.Max(size.x, 0.01f), 0.02f), 0.008f, Mathf.Max(0.02f, size.z * 0.8f)));
            Grip(root, local.center, kind == StarterKind.RailAttachment ? Parts.RailDonorPoint : "");
            item.defaultSurface = Parts.Steel;
            item.attachment.autoRailFootprint = true;
            item.attachment.kind = kind == StarterKind.RailLight ? AttachmentKind.LaserLight : AttachmentKind.Other;
            if (kind == StarterKind.RailLight)
            {
                Beam(root, new Vector3(local.center.x, local.center.y, local.max.z + 0.002f));
                Toggle(root);
            }
        }

        static Bounds WorldBounds(GameObject go)
        {
            var b = new Bounds(go.transform.position, Vector3.zero);
            bool any = false;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                if (!any) { b = r.bounds; any = true; }
                else b.Encapsulate(r.bounds);
            }
            return b;
        }

        // ------------------------------------------------------------------------------------------------ pieces
        static GameObject Point(GameObject root, string name, Vector3 pos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root.transform, false);
            go.transform.localPosition = pos;
            return go;
        }

        static GameObject Shape(GameObject root, string name, PrimitiveType type, Material mat, Vector3 pos, Quaternion rot, Vector3 scale, bool keepCollider)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            if (!keepCollider) Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(root.transform, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            go.transform.localScale = scale;
            var r = go.GetComponent<MeshRenderer>();
            if (r != null && mat != null) r.sharedMaterial = mat;
            return go;
        }

        static void Sensor(GameObject root, Vector3 pos, Vector3 size)
        {
            var go = Point(root, "Sensor", pos);
            go.AddComponent<TubeKitMountSensor>();
            var box = go.AddComponent<BoxCollider>();
            box.size = size;
            box.isTrigger = true;
        }

        static void Grip(GameObject root, Vector3 pos, string copyPoint)
        {
            var g = Point(root, "Grip", pos).AddComponent<TubeKitGrabPoint>();
            g.pointName = "Grip";
            g.copyFrom = Parts.RailDonor;
            g.copyPoint = copyPoint ?? "";
        }

        static void Beam(GameObject root, Vector3 pos)
        {
            var go = Point(root, "Beam", pos);
            var l = go.AddComponent<Light>();
            l.type = LightType.Spot;
            l.color = new Color(1f, 0.95f, 0.85f);
            l.intensity = 3f;
            l.range = 40f;
            l.spotAngle = 35f;
            l.shadows = LightShadows.None;
            go.AddComponent<TubeKitShowWhen>().toggleName = "Light";
        }

        static void Toggle(GameObject root)
        {
            var t = root.AddComponent<TubeKitToggle>();
            t.toggleName = "Light";
            t.button = ToggleButton.Secondary;
            t.startsOn = false;
        }

        /// <summary>
        /// A 512 x 512 color map saved at folder/name.png, or the one already there: an 8 by 8 grid of colored squares with
        /// dark lines between them, each quarter of the texture in its own hue, so where each part of a hand falls on the
        /// texture reads off the game's picture. Made here, nothing of the game's.
        /// </summary>
        internal static Texture2D GridTexture(string folder, string name)
        {
            var path = folder + "/" + name + ".png";
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (existing != null) return existing;
            const int size = 512, cells = 8;
            var hues = new[] { new Color(0.85f, 0.25f, 0.2f), new Color(0.2f, 0.6f, 0.85f), new Color(0.3f, 0.75f, 0.3f), new Color(0.9f, 0.75f, 0.2f) };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    int cx = x * cells / size, cy = y * cells / size;
                    var c = hues[(cx >= cells / 2 ? 1 : 0) + (cy >= cells / 2 ? 2 : 0)];
                    float shade = (cx + cy) % 2 == 0 ? 1f : 0.7f;
                    bool line = x % (size / cells) < 3 || y % (size / cells) < 3;
                    px[y * size + x] = line ? new Color32(30, 30, 30, 255) : (Color32)new Color(c.r * shade, c.g * shade, c.b * shade, 1f);
                }
            var t = new Texture2D(size, size, TextureFormat.RGBA32, false);
            t.SetPixels32(px);
            t.Apply(false);
            File.WriteAllBytes(Path.GetFullPath(path), t.EncodeToPNG());
            Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(path);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>A URP Lit material saved at folder/name.mat, or the one already there.</summary>
        static Material Mat(string folder, string name, Color color, float metal, float roughness, Color emission)
        {
            var path = folder + "/" + name + ".mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null) return existing;
            var m = new Material(Shader.Find(LitShader)) { name = name };
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Metallic", metal);
            m.SetFloat("_Smoothness", 1f - roughness);
            if (emission.maxColorComponent > 0f)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emission);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            AssetDatabase.CreateAsset(m, path);
            return m;
        }
    }
}
