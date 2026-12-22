// The items Batch.Screenshots shows for rounds, magazines, and guns: the starter pistol, saved once under
// Assets/_TkShots/Templates, and a profile with definitions that lists it. The sheets come from -tkSheets <folder>, or
// TubeKit's sample sheets (tests\sheets\vectors) when it is not given. A sheet is never copied into the project.
using System;
using System.Collections.Generic;
using System.IO;
using TubeKit.Unity.Editor;
using UnityEditor;
using UnityEngine;

namespace TubeKit.Unity.DevTests
{
    internal static class TemplateShots
    {
        const string Folder = "Assets/_TkShots/Templates";
        const string PistolPath = Folder + "/Shot Pistol.prefab";
        const string ProfilePath = Folder + "/Shot Profile.asset";

        /// <summary>-tkSheets, or the sample sheets of the repository.</summary>
        internal static string SheetFolder()
        {
            string given = Cli.Get("-tkSheets");
            if (!string.IsNullOrEmpty(given)) return Path.GetFullPath(given);
            return Path.GetFullPath(Path.Combine(Ctx.ProjectFolder, "..", "..", "tests", "sheets", "vectors"));
        }

        /// <summary>G17Gen3 when the folder has its sheet, else the first gun sheet in it, else G17Gen3.</summary>
        internal static string GunTemplate(string folder)
        {
            if (File.Exists(Path.Combine(folder, "G17Gen3" + TemplateSheet.Suffix))) return "G17Gen3";
            if (Directory.Exists(folder))
            {
                var files = Directory.GetFiles(folder, "*" + TemplateSheet.Suffix);
                Array.Sort(files, StringComparer.OrdinalIgnoreCase);
                foreach (var f in files)
                {
                    var r = TemplateSheetReader.ReadFile(f);
                    if (r.Sheet != null && r.Sheet.Kind == "firearm")
                        return Path.GetFileName(f).Substring(0, Path.GetFileName(f).Length - TemplateSheet.Suffix.Length);
                }
            }
            return "G17Gen3";
        }

        /// <summary>The starter pistol on the template, made once and kept.</summary>
        internal static GameObject Pistol(string template)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(PistolPath);
            if (asset == null)
            {
                Files.EnsureAssetFolder(Folder);
                asset = Starters.Make(StarterKind.Pistol, PistolPath, "ShotPistol", "Shot Pistol", null, false, out string why);
                if (asset == null) throw new InvalidOperationException("The starter pistol could not be made: " + why);
            }
            var gun = asset.GetComponent<TubeKitFirearm>();
            if (gun != null && gun.template != template)
            {
                var root = PrefabUtility.LoadPrefabContents(PistolPath);
                try
                {
                    root.GetComponent<TubeKitFirearm>().template = template;
                    PrefabUtility.SaveAsPrefabAsset(root, PistolPath);
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
                asset = AssetDatabase.LoadAssetAtPath<GameObject>(PistolPath);
            }
            return asset;
        }

        /// <summary>A profile with a caliber and a magazine fit of its own, listing the pistol.</summary>
        internal static TubeKitModProfile Profile(GameObject pistol)
        {
            var p = AssetDatabase.LoadAssetAtPath<TubeKitModProfile>(ProfilePath);
            if (p != null) return p;
            Files.EnsureAssetFolder(Folder);
            p = ScriptableObject.CreateInstance<TubeKitModProfile>();
            p.guid = "tubekit.test.shots";
            p.modName = "Shot Mod";
            p.author = "tubekit";
            p.tubeKitVersion = ItemExporter.TemplateKindsVersion;
            p.definitions = new List<TubeKitDefinition>
            {
                new TubeKitDefinition { kind = DefinitionKind.Caliber, id = "Long9", displayName = "9x21 Long", template = "RoundType_9x19mmParabellum" },
                new TubeKitDefinition { kind = DefinitionKind.MagazineFit, id = "Long9Fit", displayName = "9x21 Long Magazine", template = "RC_Magazine_GPistol_9mm_FullSize" },
            };
            if (pistol != null) p.items.Add(pistol);
            AssetDatabase.CreateAsset(p, ProfilePath);
            AssetDatabase.SaveAssets();
            return p;
        }
    }
}
