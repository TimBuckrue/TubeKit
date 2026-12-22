// SEAM. Owner: the Import helper. Keep each signature, replace each body.
//
// An item package to editable prefabs, and a first-game mod to an item package through TubeKit's converter.
// The work is in ImportRun (the package), ItemPrefab (one item), H3vrConvert (the converter), and ImportRoundTrip.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace TubeKit.Unity.Editor
{
    internal sealed class ImportOptions
    {
        /// <summary>Assets of an earlier import of the same package are replaced in place, so references to them hold.</summary>
        internal bool Overwrite = true;
        /// <summary>A profile the imported items are added to, or null.</summary>
        internal TubeKitModProfile AddTo;
        /// <summary>
        /// For a first-game mod: the author made it, or may share it. The converter's origin marker then says the
        /// items may be shipped. Off: they are marked as someone else's work.
        /// </summary>
        internal bool ModIsMine;
        /// <summary>
        /// For a first-game mod: a game item's ID, such as Laser_Nstar, whose hold every converted item copies with one
        /// grab point. Empty: no grab point, and the hand holds an item where it takes it.
        /// </summary>
        internal string GrabCopyFrom = "";
        /// <summary>For a first-game mod: a game item's ID whose rail clicks converted attachments use. Empty: none.</summary>
        internal string RailSoundsFrom = "";
        /// <summary>
        /// For a first-game mod: a folder of template sheets. With sheets in it, the converter lines rounds,
        /// magazines, and guns up with their templates. Empty: none.
        /// </summary>
        internal string SheetsFolder = "";
        /// <summary>
        /// For a first-game mod: a disk folder of the project where the converter's choices are kept between imports
        /// (choices.json), with its last report (report.json and HANDWORK.md). Empty: nothing is kept.
        /// </summary>
        internal string KeepFolder = "";
        /// <summary>For a first-game mod: the author's content listing (content.json). With it, the converter chooses only game items that exist and can be templates. Empty: none.</summary>
        internal string ContentListing = "";
    }

    internal sealed class ImportResult
    {
        internal IssueList Issues = new IssueList();
        /// <summary>The item prefabs that were made, in the package's order.</summary>
        internal readonly List<GameObject> Prefabs = new List<GameObject>();
        /// <summary>Items the package holds that were not imported: the ID and the reason.</summary>
        internal readonly List<KeyValuePair<string, string>> Skipped = new List<KeyValuePair<string, string>>();
        internal TubeKitImportRecord Record;
        /// <summary>
        /// The package's calibers and magazine fits of its own, as a profile holds them. With ImportOptions.AddTo they
        /// are also added to that profile, each replacing one of the same ID.
        /// </summary>
        internal readonly List<TubeKitDefinition> Definitions = new List<TubeKitDefinition>();
        /// <summary>
        /// format 6: the package's mount types of its own, as a profile holds them. With ImportOptions.AddTo they are also
        /// added to that profile, each replacing one of the same ID.
        /// </summary>
        internal readonly List<TubeKitMountType> MountTypes = new List<TubeKitMountType>();
        /// <summary>The asset folder the import wrote, such as "Assets/FieldKit".</summary>
        internal string AssetFolder;
        internal bool Ok { get { return Issues != null && !Issues.HasErrors; } }
    }

    internal static class PackageImporter
    {
        /// <summary>
        /// Reads the package in packageFolder (a folder with items.json) and makes, under assetFolder (such as
        /// "Assets/FieldKit"), its textures, meshes, materials, sounds, pictures, and one prefab per item.
        /// </summary>
        internal static ImportResult Import(string packageFolder, string assetFolder, ImportOptions options)
        {
            return ImportRun.Run(packageFolder, assetFolder, options, null);
        }

        /// <summary>
        /// For the tests: imports the package, exports the imported prefabs again, and returns what differs between the
        /// two documents, then every texture and mesh whose bytes differ. Empty: the round trip holds.
        /// </summary>
        internal static List<string> RoundTripDiff(string packageFolder, string assetFolder)
        {
            return ImportRoundTrip.Diff(packageFolder, assetFolder);
        }
    }

    internal static class H3vrImport
    {
        /// <summary>
        /// Converts a first-game mod (a zip, a folder, or a bundle) with TubeKit's converter into a temporary folder,
        /// then imports the package. onLine gets the converter's output, line by line. Blocks until done.
        /// </summary>
        internal static ImportResult ConvertAndImport(string modPath, string assetFolder, ImportOptions options, Action<string> onLine)
        {
            return H3vrConvert.Run(modPath, assetFolder, options, onLine);
        }
    }
}
