// Where imported items came from. Unity needs each asset type in a file of its own name.
using UnityEngine;

namespace TubeKit.Unity
{
    /// <summary>
    /// Written by the importer beside the assets it made from a converted package: where they came from, and whether
    /// the converter marked them as shippable. Items point at it, and the exporter carries it into the package.
    /// </summary>
    public sealed class TubeKitImportRecord : ScriptableObject
    {
        [Tooltip("What the package's items.json says its source is.")]
        public string source = "";

        public string producer = "";

        [Tooltip("The package's origin marker (tubekit.origin.json), as it was. Empty: it had none.")]
        [TextArea(2, 8)] public string originJson = "";

        [Tooltip("Off: the converter marked the content as someone else's. It is not shipped unless the profile says it is yours.")]
        public bool shippable = true;

        public string importedOn = "";

        [Tooltip("The folder or file the import read.")]
        public string importedFromPath = "";
    }
}
