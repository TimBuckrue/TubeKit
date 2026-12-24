// DocShots for the pages of TubeKit 1.2.0's features: a gun skin, a game part, muzzle mounts and mount covers, a gun's
// hands, a part's own motion, the pulled trigger, Preview Rounds, and a TubeKit Grab Point on a gun. DocShots.cs calls
// in here. Developer only.
//
// The fixture's extra items, beside the mod, made once with the rest of the fixture:
//   Threaded/Pistol.prefab  ID ThreadedPistol: the Pistol starter as gun-muzzle-devices.md leaves it, both pistol threads
//                           checked under Muzzle Mounts and a brass Protector with TubeKit Mount Cover at the muzzle, and
//                           a Trigger (a pivot with a Blade under it) bound by role, with Own Motion 0 to 15 degrees about
//                           its own X, as gun-parts-and-points.md sets it
//   Prop.prefab             ID Prop: the Prop starter with a child Game Part (G17Gen3, Whole item) 0.08 m up, as
//                           item-game-part.md makes it before the read
//   Skin.prefab             the Skin starter with ID RedStripe and Name Red Stripe (item-gun-skin.md)
//
// The setups (tools\docs\shots.json):
//   "target": "skin:<ID>"    the TubeKit Skin of the fixture's skin with that ID
//   "itemSheet": "<ID>"      the item sheet the shot needs, in the project's item sheet folder
//                            (unity\DevProject\UserSettings\TubeKit\items). The shot fails, with the command that reads
//                            it, when it is missing
//   "itemSheet": "none"      the shot is taken with no item sheet at all: the folder is an empty one for the shot
//   "skinPaint": true        the skin's G17Gen3 line gets Red Stripe.png, a stripe on clear at the game's base map size
//                            (Assets/_TkDocs/Rail Kit/Textures), in Overlay. Needs "itemSheet"
//   "gamePart": "slide"      a scene shot's copy draws the item sheet's first part whose path names a slide, not the
//                            whole item
//   "previewRounds": N       Preview Rounds on with N rounds loaded, put back after the shot
//   "seeThrough": true       the hand drawn see-through (after "model"), so a part under the finger shows
//   "grabPoint": "<name>"    a child of that name with a TubeKit Grab Point on the target item's prefab, 0.15 m forward
//                            and 0.03 m down, taken off again after the shot
//   "template": false        the template's drawing and its point labels off for the shot (TemplateGhost.Shown, the
//                            maker's own switch), put back after it
//   "select": "none"         a scene shot with nothing selected, so no selection outline shows
//   "gizmos": false          a scene shot without gizmos, such as the colliders' green wire boxes
//   "frameOn": "<child>"     a scene shot framed on that child of the copy, "frameSize" meters across (default 0.1)
//   "topRound": [up, forward, degrees, lean]
//                            the target magazine's prefab gets Own Stack, Top Position the template's top round moved up
//                            and forward in meters, Top Rotation the template's turned by degrees about X (below 0 nose
//                            up), and Lean in degrees when it is not 0, from the template's sheet. Put back after the shot
//   "pickTop": true          a scene shot with the top round's box picked and Unity's Move tool on it (TopRoundHandle)
//   "previewMagazine": true  Preview Magazine on (MagazinePreview), put back after the shot
//   "templateList": true     Template's Points and Parts open on TubeKit Firearm, put back after the shot
//   "reference": [item, side, seeThrough]
//                            a child Reference with TubeKit Reference of that game item on the target item's prefab, side
//                            meters along its x, or at [x, y, z], taken off again after the shot
//   "hideParts": ["<child>"] children of the scene copy switched off for the shot
//   "faintParts": ["<child>"] children of the scene copy drawn see-through in their own color, so what they hide shows
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TubeKit.Backend;
using TubeKit.Unity.Editor;
using UnityEditor;
using UnityEngine;

namespace TubeKit.Unity.DevTests
{
    public static partial class DocShots
    {
        const string ItemSheetsWas = "TubeKitTests.DocShots.ItemSheetsWas", RoundsWas = "TubeKitTests.DocShots.RoundsWas",
                     GrabAdded = "TubeKitTests.DocShots.GrabAdded", GhostWas = "TubeKitTests.DocShots.GhostWas",
                     TopWas = "TubeKitTests.DocShots.TopWas", ToolWas = "TubeKitTests.DocShots.ToolWas",
                     MagazineWas = "TubeKitTests.DocShots.MagazineWas", ListWas = "TubeKitTests.DocShots.ListWas",
                     RefAdded = "TubeKitTests.DocShots.RefAdded";
        const string StripeTexture = Fixture + "/Textures/Red Stripe.png";

        // ------------------------------------------------------------------------------------------------ the fixture
        /// <summary>the 1.2.0 pages' items, beside the mod: called once, when the fixture is made</summary>
        static void FeatureFixtures()
        {
            try { ThreadedPistol(); }
            catch (Exception e) { Note("fixture: ThreadedPistol: " + e.Message); }
            try { GamePartProp(); }
            catch (Exception e) { Note("fixture: Prop: " + e.Message); }
            var skin = Starters.MakeSkin(Fixture + "/Items/Skin.prefab", "RedStripe", "Red Stripe", out string why);
            if (skin == null) Note("fixture: Skin: " + why);
        }

        static void ThreadedPistol()
        {
            string folder = Fixture + "/Items/Threaded";
            Starters.EnsureFolder(folder);
            string path = folder + "/Pistol.prefab";
            var asset = Starters.Make(StarterKind.Pistol, path, "ThreadedPistol", "Pistol", null, false, out string why);
            if (asset == null) throw new InvalidOperationException(why);
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var frameMat = AssetDatabase.LoadAssetAtPath<Material>(folder + "/Pistol Frame.mat");
                // the trigger: a pivot at the top of the guard's opening, its blade hanging under it
                var trigger = new GameObject("Trigger");
                trigger.transform.SetParent(root.transform, false);
                trigger.transform.localPosition = new Vector3(0f, -0.031f, 0.083f);
                var part = trigger.AddComponent<TubeKitPart>();
                part.role = PartRole.Trigger;
                // Pivot on: the blade turns about this node, its own pivot, not the template trigger's 20 mm away
                part.pivot = true;
                part.ownMotion = true;
                part.motionType = PartMotionType.Rotation;
                part.motionAxis = PartMotionAxis.X;
                part.motionAt = new[] { 0f, 15f, 0f, 0f };
                var blade = GameObject.CreatePrimitive(PrimitiveType.Cube);
                blade.name = "Blade";
                UnityEngine.Object.DestroyImmediate(blade.GetComponent<Collider>());
                blade.transform.SetParent(trigger.transform, false);
                blade.transform.localPosition = new Vector3(0f, -0.008f, 0f);
                blade.transform.localScale = new Vector3(0.006f, 0.016f, 0.004f);
                if (frameMat != null) blade.GetComponent<MeshRenderer>().sharedMaterial = frameMat;
                // the thread protector of gun-muzzle-devices.md, steps 3 to 5
                var brass = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Pistol Protector" };
                brass.SetColor("_BaseColor", new Color(0.85f, 0.65f, 0.25f));
                brass.SetFloat("_Metallic", 1f);
                brass.SetFloat("_Smoothness", 0.65f);
                AssetDatabase.CreateAsset(brass, folder + "/Pistol Protector.mat");
                var muzzle = root.transform.Find("Muzzle");
                var protector = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                protector.name = "Protector";
                UnityEngine.Object.DestroyImmediate(protector.GetComponent<Collider>());
                protector.transform.SetParent(root.transform, false);
                protector.transform.localPosition = (muzzle != null ? muzzle.localPosition : new Vector3(0f, 0.0115f, 0.18f)) + new Vector3(0f, 0f, 0.008f);
                protector.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                protector.transform.localScale = new Vector3(0.013f, 0.008f, 0.013f);
                protector.GetComponent<MeshRenderer>().sharedMaterial = brass;
                var cover = protector.AddComponent<TubeKitMountCover>();
                cover.mount = CoverMount.Muzzle;
                cover.whileMounted = WhileMounted.Hide;
                // both pistol threads, by the content list's full IDs: the template's narrow one and the large one
                var gun = root.GetComponent<TubeKitFirearm>();
                var types = Ui.Try(() => ContentList.MuzzleMountTypes(), null);
                var tpl = Ui.Try(() => ContentList.GunMuzzleMounts("G17Gen3"), null);
                var chosen = new List<string>();
                if (tpl != null) chosen.AddRange(tpl);
                var large = types?.FirstOrDefault(t => t.EndsWith("MuzzleThreaded_LargePistol", StringComparison.Ordinal));
                if (large != null && !chosen.Contains(large)) chosen.Add(large);
                if (chosen.Count < 2) Note("fixture: ThreadedPistol: the content list has no muzzle mount types, so its Muzzle Mounts are the template's. Refresh it in the TubeKit window");
                else gun.muzzleMounts = chosen;
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        static void GamePartProp()
        {
            string path = Fixture + "/Items/Prop.prefab";
            var asset = Starters.Make(StarterKind.Prop, path, "Prop", "Prop", null, false, out string why);
            if (asset == null) throw new InvalidOperationException(why);
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                // as GameObject > TubeKit > Game Part adds it (Starters.AddGamePart), then step 6's position
                var go = new GameObject("Game Part");
                go.transform.SetParent(root.transform, false);
                go.transform.localPosition = new Vector3(0f, 0.08f, 0f);
                var gp = go.AddComponent<TubeKitGamePart>();
                gp.item = "G17Gen3";
                gp.part = "";
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        /// <summary>"skin:&lt;ID&gt;" -> the fixture's TubeKit Skin of that ID</summary>
        static UnityEngine.Object SkinTarget(string spec)
        {
            string id = spec.Substring(5);
            foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { Fixture + "/Items" }))
            {
                var g = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
                var s = g != null ? g.GetComponent<TubeKitSkin>() : null;
                if (s != null && s.id == id) return s;
            }
            throw new ArgumentException("Rail Kit has no skin " + id);
        }

        // ------------------------------------------------------------------------------------------------ the setups
        /// <summary>the 1.2.0 setups before the window opens. Null when all is set, else why the shot cannot be taken</summary>
        static string FeatureSetup(JValue s)
        {
            PutBackFeatures();
            string sheet = Str(s, "itemSheet");
            if (sheet == "none")
            {
                string empty = Path.Combine(Ctx.ProjectFolder, "Temp", "DocShotsNoItemSheets");
                Directory.CreateDirectory(empty);
                foreach (var f in Directory.GetFiles(empty)) File.Delete(f);
                SessionState.SetString(ItemSheetsWas, ItemSheets.FolderOverride ?? "");
                SessionState.SetBool(ItemSheetsWas + ".On", true);
                ItemSheets.FolderOverride = empty;
            }
            else if (sheet != null && ItemSheets.Get(sheet) == null)
                return "no item sheet of " + sheet + " in " + ItemSheets.Folder + ". Read it first: python tools\\tubekit.py items --ids " + sheet
                       + " --out unity\\DevProject\\UserSettings\\TubeKit\\items --retubed C:\\RETUBED";
            var paint = s != null ? s.Get("skinPaint") : null;
            if (paint != null && paint.Kind == JKind.Bool && paint.Bool)
            {
                string why = SkinPaint(Str(s, "target", ""), sheet);
                if (why != null) return why;
            }
            var rounds = s != null ? s.Get("previewRounds") : null;
            if (rounds != null && rounds.Kind == JKind.Number)
            {
                SessionState.SetString(RoundsWas, (RoundPreview.On ? "1" : "0") + "\n" + RoundPreview.Loaded);
                RoundPreview.On = true;
                RoundPreview.Loaded = (int)rounds.Number;
            }
            var magazine = s != null ? s.Get("previewMagazine") : null;
            if (magazine != null && magazine.Kind == JKind.Bool && magazine.Bool)
            {
                SessionState.SetString(MagazineWas, MagazinePreview.On ? "1" : "0");
                MagazinePreview.On = true;
                MagazinePreview.ForgetAll();
            }
            var list = s != null ? s.Get("templateList") : null;
            if (list != null && list.Kind == JKind.Bool && list.Bool)
            {
                SessionState.SetString(ListWas, EditorPrefs.GetBool(TemplatePointList.OpenKey, false) ? "1" : "0");
                EditorPrefs.SetBool(TemplatePointList.OpenKey, true);
            }
            var ghost = s != null ? s.Get("template") : null;
            if (ghost != null && ghost.Kind == JKind.Bool && !ghost.Bool)
            {
                SessionState.SetString(GhostWas, TemplateGhost.Shown ? "1" : "0");
                TemplateGhost.Shown = false;
            }
            var top = s != null ? s.Get("topRound") : null;
            if (top != null && top.Kind == JKind.Array)
            {
                string why = MoveTopRound(Str(s, "target", ""), top);
                if (why != null) return why;
            }
            var reference = s != null ? s.Get("reference") : null;
            if (reference != null && reference.Kind == JKind.Array)
            {
                string why = AddReference(Str(s, "target", ""), reference);
                if (why != null) return why;
            }
            string grab = Str(s, "grabPoint");
            if (!string.IsNullOrEmpty(grab)) return AddGrabPoint(Str(s, "target", ""), grab);
            return null;
        }

        /// <summary>a child Reference with TubeKit Reference on the target item's prefab, for the shot</summary>
        static string AddReference(string target, JValue v)
        {
            if (!target.StartsWith("item:", StringComparison.Ordinal)) return "setup.reference needs an item target";
            string rest = target.Substring(5);
            int cut = rest.IndexOfAny(new[] { '/', ':' });
            string id = cut < 0 ? rest : rest.Substring(0, cut);
            var prefab = ItemPrefab(Profile(), id);
            if (prefab == null) return "Rail Kit has no item " + id;
            if (prefab.transform.Find("Reference") != null) return null;
            string path = AssetDatabase.GetAssetPath(prefab);
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var go = new GameObject("Reference") { tag = "EditorOnly" };
                go.transform.SetParent(root.transform, false);
                var at = v.Items.Count > 1 ? v.Items[1] : null;
                if (at != null && at.Kind == JKind.Array && at.Items != null && at.Items.Count == 3)
                    go.transform.localPosition = new Vector3((float)at.Items[0].Number, (float)at.Items[1].Number, (float)at.Items[2].Number);
                else go.transform.localPosition = new Vector3(at != null && at.Kind == JKind.Number ? (float)at.Number : 0f, 0f, 0f);
                var r = go.AddComponent<TubeKitReference>();
                r.item = v.Items.Count > 0 ? v.Items[0].String ?? "" : "";
                r.seeThrough = v.Items.Count > 2 && v.Items[2].Kind == JKind.Bool && v.Items[2].Bool;
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            SessionState.SetString(RefAdded, path);
            ExportCache.Bump();
            return null;
        }

        /// <summary>the target magazine's prefab with its top round moved from the template's, as "topRound" says</summary>
        static string MoveTopRound(string target, JValue top)
        {
            if (!target.StartsWith("item:", StringComparison.Ordinal)) return "setup.topRound needs an item target";
            string rest = target.Substring(5);
            int cut = rest.IndexOfAny(new[] { '/', ':' });
            string id = cut < 0 ? rest : rest.Substring(0, cut);
            var prefab = ItemPrefab(Profile(), id);
            var m = prefab != null ? prefab.GetComponent<TubeKitMagazine>() : null;
            if (m == null) return "Rail Kit has no magazine " + id;
            var sheet = TemplateSheets.Get(TemplateSheets.TemplateOf(m), "magazine");
            var t = sheet?.Magazine?.TopRound;
            if (t == null) return "setup.topRound needs the template sheet of " + TemplateSheets.TemplateOf(m) + " with its top round";
            float N(int k) => top.Items.Count > k && top.Items[k].Kind == JKind.Number ? (float)top.Items[k].Number : 0f;
            string path = AssetDatabase.GetAssetPath(prefab);
            SessionState.SetString(TopWas, path + "\t" + EditorJsonUtility.ToJson(m));
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var c = root.GetComponent<TubeKitMagazine>();
                c.ownStack = true;
                c.stack.topPosition = new OptionalVector3(TopRoundHandle.Tidy(SheetMath.V(t.Pos) + new Vector3(0f, N(0), N(1))));
                c.stack.topRotation = new OptionalRotation(TopRoundHandle.Tidy(SheetMath.Q(t.Rot) * Quaternion.Euler(N(2), 0f, 0f)));
                if (N(3) != 0f) c.stack.lean = new OptionalFloat(N(3));
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            ExportCache.Bump();
            return null;
        }

        /// <summary>after the hand setups: the hand drawn see-through</summary>
        static void FeatureHands(JValue s)
        {
            var see = s != null ? s.Get("seeThrough") : null;
            if (see != null && see.Kind == JKind.Bool && see.Bool) HandTool.SeeThrough = true;
        }

        /// <summary>everything FeatureSetup changed, put back: after every shot, and before the next one's setup</summary>
        static void PutBackFeatures()
        {
            if (SessionState.GetBool(ItemSheetsWas + ".On", false))
            {
                ItemSheets.FolderOverride = SessionState.GetString(ItemSheetsWas, "");
                SessionState.SetBool(ItemSheetsWas + ".On", false);
            }
            string ghost = SessionState.GetString(GhostWas, "");
            if (ghost.Length > 0)
            {
                TemplateGhost.Shown = ghost == "1";
                SessionState.SetString(GhostWas, "");
            }
            string listWas = SessionState.GetString(ListWas, "");
            if (listWas.Length > 0)
            {
                EditorPrefs.SetBool(TemplatePointList.OpenKey, listWas == "1");
                SessionState.SetString(ListWas, "");
            }
            string magWas = SessionState.GetString(MagazineWas, "");
            if (magWas.Length > 0)
            {
                MagazinePreview.On = magWas == "1";
                SessionState.SetString(MagazineWas, "");
            }
            string rounds = SessionState.GetString(RoundsWas, "");
            if (rounds.Length > 0)
            {
                var v = rounds.Split('\n');
                RoundPreview.On = v[0] == "1";
                if (v.Length > 1 && int.TryParse(v[1], out int n)) RoundPreview.Loaded = n;
                SessionState.SetString(RoundsWas, "");
            }
            if (SessionState.GetString(ToolWas, "").Length > 0)
            {
                TopRoundHandle.Drop();
                if (int.TryParse(SessionState.GetString(ToolWas, ""), out int tool)) Tools.current = (Tool)tool;
                SessionState.SetString(ToolWas, "");
            }
            string topWas = SessionState.GetString(TopWas, "");
            if (topWas.Length > 0)
            {
                SessionState.SetString(TopWas, "");
                int tab = topWas.IndexOf('\t');
                string topPath = tab > 0 ? topWas.Substring(0, tab) : null;
                if (topPath != null && AssetDatabase.LoadAssetAtPath<GameObject>(topPath) != null)
                {
                    var root = PrefabUtility.LoadPrefabContents(topPath);
                    try
                    {
                        var c = root.GetComponent<TubeKitMagazine>();
                        if (c != null)
                        {
                            EditorJsonUtility.FromJsonOverwrite(topWas.Substring(tab + 1), c);
                            PrefabUtility.SaveAsPrefabAsset(root, topPath);
                        }
                    }
                    finally { PrefabUtility.UnloadPrefabContents(root); }
                    ExportCache.Bump();
                }
            }
            string refPath = SessionState.GetString(RefAdded, "");
            if (refPath.Length > 0)
            {
                SessionState.SetString(RefAdded, "");
                if (AssetDatabase.LoadAssetAtPath<GameObject>(refPath) != null)
                {
                    var root = PrefabUtility.LoadPrefabContents(refPath);
                    try
                    {
                        var node = root.transform.Find("Reference");
                        if (node != null)
                        {
                            UnityEngine.Object.DestroyImmediate(node.gameObject);
                            PrefabUtility.SaveAsPrefabAsset(root, refPath);
                        }
                    }
                    finally { PrefabUtility.UnloadPrefabContents(root); }
                }
            }
            string added = SessionState.GetString(GrabAdded, "");
            if (added.Length > 0)
            {
                SessionState.SetString(GrabAdded, "");
                var a = added.Split('\t');
                if (a.Length == 2 && AssetDatabase.LoadAssetAtPath<GameObject>(a[0]) != null)
                {
                    var root = PrefabUtility.LoadPrefabContents(a[0]);
                    try
                    {
                        var node = root.transform.Find(a[1]);
                        if (node != null)
                        {
                            UnityEngine.Object.DestroyImmediate(node.gameObject);
                            PrefabUtility.SaveAsPrefabAsset(root, a[0]);
                        }
                    }
                    finally { PrefabUtility.UnloadPrefabContents(root); }
                }
            }
        }

        /// <summary>the skin's line of its item's material with the stripe on its Base Map, in Overlay</summary>
        static string SkinPaint(string target, string sheetId)
        {
            if (!target.StartsWith("skin:", StringComparison.Ordinal)) return "setup.skinPaint needs a skin: target";
            var sheet = sheetId != null && sheetId != "none" ? ItemSheets.Get(sheetId) : null;
            if (sheet == null) return "setup.skinPaint needs setup.itemSheet with the skin's item";
            var mat = sheet.Materials.FirstOrDefault(m => m.Standard && m.Size != null && m.Name == sheetId)
                      ?? sheet.Materials.FirstOrDefault(m => m.Standard && m.Size != null);
            if (mat == null) return "the item sheet of " + sheetId + " has no material with a base map";
            int w = mat.Size[0], h = mat.Size.Length > 1 ? mat.Size[1] : mat.Size[0];
            // a red stripe across the middle, everything else clear: only the author's own paint, as the page says
            var px = new Color32[w * h];
            int from = (int)(h * 0.44f), to = (int)(h * 0.52f);
            for (int y = 0; y < h; y++)
            {
                var c = y >= from && y < to ? new Color32(200, 30, 30, 255) : new Color32(0, 0, 0, 0);
                for (int x = 0; x < w; x++) px[y * w + x] = c;
            }
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            try
            {
                tex.SetPixels32(px);
                tex.Apply(false);
                Starters.EnsureFolder(Path.GetDirectoryName(StripeTexture).Replace('\\', '/'));
                File.WriteAllBytes(Path.Combine(Ctx.ProjectFolder, StripeTexture), tex.EncodeToPNG());
            }
            finally { UnityEngine.Object.DestroyImmediate(tex); }
            AssetDatabase.ImportAsset(StripeTexture, ImportAssetOptions.ForceSynchronousImport);
            var imp = AssetImporter.GetAtPath(StripeTexture) as TextureImporter;
            if (imp != null)
            {
                imp.alphaIsTransparency = true;
                imp.maxTextureSize = Math.Max(2048, Mathf.NextPowerOfTwo(Math.Max(w, h)));
                imp.SaveAndReimport();
            }
            var stripe = AssetDatabase.LoadAssetAtPath<Texture2D>(StripeTexture);
            if (stripe == null) return "Unity did not import " + StripeTexture;
            var skin = (TubeKitSkin)SkinTarget(target);
            if (skin.materials == null) skin.materials = new List<TubeKitSkinMaterial>();
            var line = skin.materials.FirstOrDefault(m => m != null && m.material == mat.Name);
            if (line == null) skin.materials.Add(line = new TubeKitSkinMaterial { material = mat.Name });
            line.mode = SkinMode.Overlay;
            line.baseMap = stripe;
            EditorUtility.SetDirty(skin);
            AssetDatabase.SaveAssets();
            ExportCache.Bump();
            return null;
        }

        /// <summary>a child with a TubeKit Grab Point on the target item's prefab, for the shot</summary>
        static string AddGrabPoint(string target, string name)
        {
            if (!target.StartsWith("item:", StringComparison.Ordinal)) return "setup.grabPoint needs an item target";
            string rest = target.Substring(5);
            int cut = rest.IndexOfAny(new[] { '/', ':' });
            string id = cut < 0 ? rest : rest.Substring(0, cut);
            var prefab = ItemPrefab(Profile(), id);
            if (prefab == null) return "Rail Kit has no item " + id;
            if (prefab.transform.Find(name) != null) return null;
            string path = AssetDatabase.GetAssetPath(prefab);
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var go = new GameObject(name);
                go.transform.SetParent(root.transform, false);
                go.transform.localPosition = new Vector3(0f, -0.03f, 0.15f);
                go.AddComponent<TubeKitGrabPoint>();
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            SessionState.SetString(GrabAdded, path + "\t" + name);
            ExportCache.Bump();
            return null;
        }

        /// <summary>a scene shot's own view, once it is made: nothing selected, no gizmos</summary>
        static void FeatureView(JValue s, SceneView sv)
        {
            if (Str(s, "select") == "none") Selection.activeObject = null;
            var gizmos = s != null ? s.Get("gizmos") : null;
            if (gizmos != null && gizmos.Kind == JKind.Bool && !gizmos.Bool) sv.drawGizmos = false;
            var pick = s != null ? s.Get("pickTop") : null;
            if (pick != null && pick.Kind == JKind.Bool && pick.Bool)
            {
                var m = TopRoundHandle.Target();
                if (m == null) Note("  pickTop: no magazine with Preview Rounds and Own Stack on is selected");
                else
                {
                    SessionState.SetString(ToolWas, ((int)Tools.current).ToString());
                    Tools.current = Tool.Move;
                    TopRoundHandle.Pick(m);
                }
            }
        }

        /// <summary>a scene shot's copy: the framing on one child, and the game part's slide</summary>
        static void FeatureScene(JValue s, GameObject copy)
        {
            // "hideParts": children of the copy switched off for the shot, so what they hide shows: the magazine's Body
            // hides the rounds, which then draw only as outlines
            var hide = s != null ? s.Get("hideParts") : null;
            if (hide != null && hide.Items != null)
                foreach (var h in hide.Items)
                {
                    if (h == null || h.Kind != JKind.String) continue;
                    var t = copy.transform.Find(h.String);
                    if (t == null) Note("  hideParts: the copy has no child " + h.String);
                    else t.gameObject.SetActive(false);
                }
            var faint = s != null ? s.Get("faintParts") : null;
            if (faint != null && faint.Items != null)
            {
                var shader = Shader.Find(MaterialBridge.UrpLit);
                foreach (var h in faint.Items)
                {
                    if (h == null || h.Kind != JKind.String) continue;
                    var t = copy.transform.Find(h.String);
                    if (t == null) { Note("  faintParts: the copy has no child " + h.String); continue; }
                    if (shader == null) { Note("  faintParts: no URP Lit shader"); break; }
                    foreach (var r in t.GetComponentsInChildren<Renderer>(true))
                    {
                        var was = r.sharedMaterial;
                        var c = was == null ? Color.gray : was.HasProperty("_BaseColor") ? was.GetColor("_BaseColor") : was.HasProperty("_Color") ? was.color : Color.gray;
                        c.a = 0.3f;
                        var m = new Material(shader) { name = "DocShots faint part", hideFlags = HideFlags.DontSave };
                        m.SetColor("_BaseColor", c);
                        ItemDraw.SeeThrough(m);
                        r.sharedMaterial = m;
                    }
                }
            }
            string on = Str(s, "frameOn");
            if (!string.IsNullOrEmpty(on))
            {
                var t = copy.transform.Find(on);
                if (t == null) Note("  frameOn: the copy has no child " + on);
                else
                {
                    var size = s.Get("frameSize");
                    float m = size != null && size.Kind == JKind.Number && size.Number > 0.01 ? (float)size.Number : 0.1f;
                    frameOverride = new Bounds(t.position, Vector3.one * m);
                    frameParts = true;
                }
            }
            if (Str(s, "gamePart") != "slide") return;
            foreach (var gp in copy.GetComponentsInChildren<TubeKitGamePart>(true))
            {
                var sheet = ItemSheets.Get(gp.item);
                if (sheet == null) continue;
                var slide = sheet.PartPaths().FirstOrDefault(p => p.Length > 0 && p.Substring(p.LastIndexOf('/') + 1).IndexOf("Slide", StringComparison.OrdinalIgnoreCase) >= 0);
                if (slide == null) { Note("  gamePart: the item sheet of " + gp.item + " has no part named for a slide"); continue; }
                gp.part = slide;
                Note("  gamePart: " + gp.item + "/" + slide);
            }
        }
    }
}
