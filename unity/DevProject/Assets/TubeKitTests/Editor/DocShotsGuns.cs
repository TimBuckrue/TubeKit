// DocShots for the gun pages of TubeKit 4 Weenies (docs\weenies\gun-*.md): the fixture's guns beside the Pistol,
// Magazine, and Round, and the setups their pictures need. DocShots.cs calls in here. Developer only.
//
// The fixture's guns, each made as its page makes it (beside the mod, not in it, like the Pistol): the Rifle, Shotgun,
// BoltRifle, BreakShotgun, BlockRifle, and Revolver of PageGuns.cs, which GunsInGame.cs makes the same way.
//
// The setups (tools\docs\shots.json):
//   "sheets": ["ID", ...]   the template sheets the shot needs. The shot fails, with the command that makes them, when
//                           one is missing from the project's sheet folder (unity\DevProject\UserSettings\TubeKit\templates)
//   "sheets": "none"        the shot is taken with no sheet at all: the sheet folder is an empty one for the shot
//   "set": {"Component.path": value}   serialized fields of the target's GameObject set for the shot and put back after
//                           it, such as "TubeKitItem.hub.meat.value": 40 or "TubeKitRound.velocityScale.set": true
//   "definitions": "long9"  the profile has the caliber Long9 and the fit Long9Fit of gun-own-cartridge.md for the shot
//   "well": true            the scene copy gets a Well point and a Well Entry point 32 mm below it (gun-parts-and-points.md)
//   "wellAt": [x, y, z]     with "well", the Well point there instead, such as high in the grip, where a magazine seats
//   "frame": "sheet"        a scene shot frames the template's sheet with the item, not the item's own shapes alone
using System;
using System.Collections.Generic;
using System.Globalization;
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
        // ------------------------------------------------------------------------------------------------ the fixture's guns
        /// <summary>the gun pages' guns, beside the mod (PageGuns.cs): called once, when the fixture is made</summary>
        static void GunFixtures(TubeKitModProfile p)
        {
            foreach (var g in PageGuns.All)
                if (PageGuns.Make(Fixture + "/Items", g, out string why) == null) Note("fixture: " + g.Id + ": " + why);
        }

        // ------------------------------------------------------------------------------------------------ the setups
        const string SheetsWas = "TubeKitTests.DocShots.SheetsWas", SetWas = "TubeKitTests.DocShots.SetWas",
                     DefsOn = "TubeKitTests.DocShots.Defs";

        /// <summary>a scene shot's framing: the template's sheet with the item ("frame": "sheet"), or null for the item's own</summary>
        static Bounds? frameOverride;
        /// <summary>a scene shot's zoom ("zoom": a factor on the view's size, smaller is closer), 1 by default</summary>
        static float frameZoom = 1f;
        /// <summary>"frame": "parts": frameOverride is the whole view, not added to the gun's own box</summary>
        static bool frameParts;
        const string ToolsWas = "TubeKitTests.DocShots.ToolsHidden";

        /// <summary>the gun setups before the window opens. Null when all is set, else why the shot cannot be taken</summary>
        static string GunSetup(JValue s, Func<UnityEngine.Object> target)
        {
            PutBackGuns();
            // the TubeKit window's checklist names the content list's game build when it is not RETUBED's: a picture
            // would show that warning row
            string runs = TubeKitSettings.GameBuild, listed = ContentList.GameBuild;
            if (!string.IsNullOrEmpty(runs) && !string.IsNullOrEmpty(listed) && !string.Equals(runs.Trim(), listed.Trim(), StringComparison.OrdinalIgnoreCase))
                return "the project's game content list is from game build " + listed + ", RETUBED runs " + runs + ". Refresh it first in the TubeKit window.";
            var sheets = s != null ? s.Get("sheets") : null;
            if (sheets != null && sheets.Kind == JKind.String && sheets.String == "none")
            {
                string empty = Path.Combine(Ctx.ProjectFolder, "Temp", "DocShotsNoSheets");
                Directory.CreateDirectory(empty);
                foreach (var f in Directory.GetFiles(empty)) File.Delete(f);
                SessionState.SetString(SheetsWas, TemplateSheets.FolderOverride ?? "");
                SessionState.SetBool(SheetsWas + ".On", true);
                TemplateSheets.FolderOverride = empty;
            }
            else if (sheets != null && sheets.Items != null)
            {
                var missing = sheets.Items.Where(x => x != null && x.Kind == JKind.String && TemplateSheets.Read(x.String)?.Sheet == null).Select(x => x.String).ToList();
                if (missing.Count > 0)
                    return "no template sheet of " + string.Join(", ", missing) + " in " + TemplateSheets.Folder + ". Make them first: python tools\\tubekit.py templates --ids "
                           + string.Join(",", missing) + " --out unity\\DevProject\\UserSettings\\TubeKit\\templates --retubed C:\\RETUBED";
                // the Template Sheet line of the Inspector shows the sheet's game build: a sheet of an older build than
                // RETUBED runs would put that build in the picture
                string build = TubeKitSettings.GameBuild;
                var stale = build == null ? new List<string>() : sheets.Items
                    .Where(x => x != null && x.Kind == JKind.String)
                    .Select(x => x.String)
                    .Where(id => { var g = TemplateSheets.Read(id)?.Sheet?.Game; return !string.IsNullOrEmpty(g) && g != build; })
                    .ToList();
                if (stale.Count > 0)
                    return "the template sheet of " + string.Join(", ", stale) + " was made on another game build than RETUBED's " + build + ". Make them again: python tools\\tubekit.py templates --ids "
                           + string.Join(",", stale) + " --out unity\\DevProject\\UserSettings\\TubeKit\\templates --retubed C:\\RETUBED";
            }
            // the hand pages' setups (DocShotsHands.cs)
            string handWhy = HandSetup(s, Str(s, "target", "profile"));
            if (handWhy != null) return handWhy;
            if (Str(s, "definitions") == "long9") Definitions(true);
            else if (Str(s, "definitions") != null) return "setup.definitions is \"long9\" or nothing";
            var set = s != null ? s.Get("set") : null;
            if (set != null && set.Fields != null)
            {
                string why = SetFields(set, target());
                if (why != null) return why;
            }
            return null;
        }

        /// <summary>everything GunSetup changed, put back: after every shot, and before the next one's setup</summary>
        static void PutBackGuns()
        {
            frameOverride = null;
            frameParts = false;
            frameZoom = 1f;
            if (SessionState.GetBool(ToolsWas + ".On", false))
            {
                Tools.hidden = SessionState.GetBool(ToolsWas, false);
                SessionState.SetBool(ToolsWas + ".On", false);
            }
            PutBackHands();
            PutBackImport();
            if (SessionState.GetBool(SheetsWas + ".On", false))
            {
                TemplateSheets.FolderOverride = SessionState.GetString(SheetsWas, "");
                SessionState.SetBool(SheetsWas + ".On", false);
            }
            if (SessionState.GetBool(DefsOn, false)) Definitions(false);
            string was = SessionState.GetString(SetWas, "");
            if (was.Length > 0)
            {
                foreach (var line in was.Split('\n'))
                {
                    var parts = line.Split('\t');
                    if (parts.Length != 4) continue;
                    var comp = AssetDatabase.LoadAssetAtPath<GameObject>(parts[0]);
                    var c = comp != null ? comp.GetComponent(parts[1]) : null;
                    if (c == null) continue;
                    using (var so = new SerializedObject(c))
                    {
                        var p = so.FindProperty(parts[2]);
                        if (p == null) continue;
                        Write(p, parts[3]);
                        so.ApplyModifiedPropertiesWithoutUndo();
                    }
                    EditorUtility.SetDirty(c);
                }
                SessionState.SetString(SetWas, "");
                AssetDatabase.SaveAssets();
            }
        }

        /// <summary>"Component.path": value on the target's GameObject (the prefab), the old values kept to put back</summary>
        static string SetFields(JValue set, UnityEngine.Object target)
        {
            var go = target as GameObject ?? (target as Component)?.gameObject;
            if (go == null) return "setup.set needs an item target";
            string assetPath = AssetDatabase.GetAssetPath(go.transform.root.gameObject);
            if (string.IsNullOrEmpty(assetPath)) return "setup.set works on a prefab of the fixture";
            var was = new List<string>();
            foreach (var kv in set.Fields)
            {
                int dot = kv.Key.IndexOf('.');
                if (dot <= 0) return "setup.set: " + kv.Key + " is not Component.path";
                string type = kv.Key.Substring(0, dot), path = kv.Key.Substring(dot + 1);
                var c = go.GetComponent(type);
                if (c == null) return "setup.set: " + go.name + " has no " + type;
                using (var so = new SerializedObject(c))
                {
                    var p = so.FindProperty(path);
                    if (p == null) return "setup.set: " + type + " has no field " + path;
                    was.Add(AssetDatabase.GetAssetPath(c.gameObject.transform.root.gameObject) + "\t" + type + "\t" + path + "\t" + Read(p));
                    string value = kv.Value.Kind == JKind.Bool ? (kv.Value.Bool ? "true" : "false")
                                 : kv.Value.Kind == JKind.Number ? kv.Value.Number.ToString(CultureInfo.InvariantCulture)
                                 : kv.Value.String ?? "";
                    if (!Write(p, value)) return "setup.set: " + type + "." + path + " is a " + p.propertyType + ", which DocShots does not set";
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
                EditorUtility.SetDirty(c);
            }
            SessionState.SetString(SetWas, string.Join("\n", was));
            AssetDatabase.SaveAssets();
            return null;
        }

        static string Read(SerializedProperty p)
        {
            switch (p.propertyType)
            {
                case SerializedPropertyType.Boolean: return p.boolValue ? "true" : "false";
                case SerializedPropertyType.Integer:
                case SerializedPropertyType.Enum: return p.intValue.ToString(CultureInfo.InvariantCulture);
                case SerializedPropertyType.Float: return p.floatValue.ToString("R", CultureInfo.InvariantCulture);
                case SerializedPropertyType.String: return p.stringValue ?? "";
                default: return "";
            }
        }

        static bool Write(SerializedProperty p, string v)
        {
            switch (p.propertyType)
            {
                case SerializedPropertyType.Boolean: p.boolValue = v == "true"; return true;
                case SerializedPropertyType.Integer:
                case SerializedPropertyType.Enum: p.intValue = (int)double.Parse(v, CultureInfo.InvariantCulture); return true;
                case SerializedPropertyType.Float: p.floatValue = float.Parse(v, CultureInfo.InvariantCulture); return true;
                case SerializedPropertyType.String: p.stringValue = v; return true;
                default: return false;
            }
        }

        /// <summary>the profile with gun-own-cartridge.md's caliber and fit, or without them again</summary>
        static void Definitions(bool on)
        {
            var p = Profile();
            if (p.definitions == null) p.definitions = new List<TubeKitDefinition>();
            p.definitions.RemoveAll(d => d != null && (d.id == "Long9" || d.id == "Long9Fit"));
            if (on)
            {
                p.definitions.Add(new TubeKitDefinition { kind = DefinitionKind.Caliber, id = "Long9", displayName = "9x21 Long", template = "RoundType_9x19mmParabellum" });
                p.definitions.Add(new TubeKitDefinition { kind = DefinitionKind.MagazineFit, id = "Long9Fit", displayName = "9x21 Long Magazine", template = "RC_Magazine_GPistol_9mm_FullSize" });
            }
            SessionState.SetBool(DefsOn, on);
            EditorUtility.SetDirty(p);
            AssetDatabase.SaveAssetIfDirty(p);
        }

        /// <summary>a scene shot's copy, as its setup asks: the well's two points, and the framing of the template's sheet</summary>
        static void GunScene(JValue s, GameObject copy)
        {
            // "tools": "hidden": no move handle on the selection, so it hides nothing of the drawing (put back after the shot)
            if (Str(s, "tools") == "hidden")
            {
                if (!SessionState.GetBool(ToolsWas + ".On", false)) SessionState.SetBool(ToolsWas, Tools.hidden);
                SessionState.SetBool(ToolsWas + ".On", true);
                Tools.hidden = true;
            }
            var zoom = s != null ? s.Get("zoom") : null;
            if (zoom != null && zoom.Kind == JKind.Number && zoom.Number > 0.05) frameZoom = (float)zoom.Number;
            HandScene(s, copy);
            var well = s != null ? s.Get("well") : null;
            if (well != null && well.Kind == JKind.Bool && well.Bool)
            {
                // the Rail Kit pistol's well, in the middle of its grip, turned as the grip (20 degrees), and its entry 32 mm down along it
                var turn = Quaternion.Euler(20f, 0f, 0f);
                var w = new GameObject("Well");
                w.transform.SetParent(copy.transform, false);
                w.transform.localPosition = new Vector3(0f, -0.06f, 0.022f);
                var at = s.Get("wellAt");
                if (at != null && at.Items != null && at.Items.Count == 3)
                    w.transform.localPosition = new Vector3((float)at.Items[0].Number, (float)at.Items[1].Number, (float)at.Items[2].Number);
                w.transform.localRotation = turn;
                w.AddComponent<TubeKitPoint>().role = PointRole.Well;
                var e = new GameObject("Well Entry");
                e.transform.SetParent(copy.transform, false);
                e.transform.localPosition = w.transform.localPosition - turn * Vector3.up * 0.032f;
                e.transform.localRotation = turn;
                e.AddComponent<TubeKitPoint>().role = PointRole.WellEntry;
            }
            if (Str(s, "frame") == "parts")
            {
                // close on the shapes bound to the template's moving parts, with the template drawn around them
                Bounds? pb = null;
                foreach (var part in copy.GetComponentsInChildren<TubeKitPart>(true))
                    foreach (var r in part.GetComponentsInChildren<Renderer>(true))
                    {
                        if (pb == null) pb = r.bounds;
                        else { var y = pb.Value; y.Encapsulate(r.bounds); pb = y; }
                    }
                frameOverride = pb;
                frameParts = true;
                return;
            }
            if (Str(s, "frame") != "sheet") return;
            var kindComp = (Component)copy.GetComponent<TubeKitFirearm>() ?? (Component)copy.GetComponent<TubeKitMagazine>() ?? copy.GetComponent<TubeKitRound>();
            var sheet = kindComp != null ? TemplateSheets.Get(TemplateSheets.TemplateOf(kindComp), TemplateSheets.KindOf(kindComp)) : null;
            if (sheet == null) return;
            Bounds? b = null;
            foreach (var o in sheet.Objects)
            {
                if (!o.Drawn || o.Box == null) continue;
                var x = SheetMath.Around(SheetMath.Place(o), o.Box);
                x.center = copy.transform.TransformPoint(x.center);
                if (b == null) b = x;
                else { var y = b.Value; y.Encapsulate(x); b = y; }
            }
            frameOverride = b;
        }
    }
}
