// .f45t files in a project show as textures: the texture is the asset's main object and can go on a material. The
// file itself is never changed, so an exported package writes it back byte for byte.
using System.IO;
using UnityEditor.AssetImporters;
using UnityEngine;

namespace TubeKit.Unity.Editor
{
    [ScriptedImporter(Version, "f45t")]
    internal sealed class F45TImporter : ScriptedImporter
    {
        /// <summary>raise when what the importer makes changes, so Unity imports every .f45t file again</summary>
        internal const int Version = 1;

        public override void OnImportAsset(AssetImportContext ctx)
        {
            string name = Path.GetFileNameWithoutExtension(ctx.assetPath);
            string why;
            Texture2D tex;
            try
            {
                tex = F45T.ToTexture(File.ReadAllBytes(ctx.assetPath), name, out why);
            }
            catch (IOException e)
            {
                tex = null;
                why = "The file could not be read (" + e.Message + ").";
            }
            if (tex == null)
            {
                tex = Placeholder(name);
                ctx.LogImportWarning("The texture file " + ctx.assetPath + " shows as a placeholder. " + why);
            }
            ctx.AddObjectToAsset("texture", tex);
            ctx.SetMainObject(tex);
        }

        /// <summary>a 4 x 4 checker in magenta and black, the usual sign of a texture that is missing</summary>
        static Texture2D Placeholder(string name)
        {
            var t = new Texture2D(4, 4, TextureFormat.RGBA32, false, false) { name = name, filterMode = FilterMode.Point };
            var px = new Color32[16];
            for (int k = 0; k < 16; k++)
                px[k] = ((k & 1) ^ ((k >> 2) & 1)) == 0 ? new Color32(255, 0, 255, 255) : new Color32(0, 0, 0, 255);
            t.SetPixels32(px);
            t.Apply(false, false);
            return t;
        }
    }
}
