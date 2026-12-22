// The Import module's start, called once from Kit.Start. It needs nothing of the game: it checks the texture formats
// this GPU loads and RETUBED's Texture Quality group, logs what it found at the Debug level, and sets
// TubeFeatures.Import. Owner: the Import module.
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;

namespace TubeKit.Backend
{
    internal static class ImportBoot
    {
        internal static void Boot()
        {
            try
            {
                Probe();
                TubeFeatures.Import.SetAvailable();
            }
            catch (Exception e)
            {
                TubeFeatures.Import.SetUnavailable("Unity's texture and mesh loading could not be checked (" + e.GetType().Name + ": " + e.Message + ").");
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void Probe()
        {
            var missing = new List<string>();
            foreach (var f in new[] { TextureFormat.DXT1, TextureFormat.DXT5, TextureFormat.BC7, TextureFormat.BC4, TextureFormat.BC5, TextureFormat.BC6H })
                if (!SystemInfo.SupportsTextureFormat(f)) missing.Add(f.ToString());
            bool group = TextureMipmapLimitGroups.HasGroup(ImportUnity.WorldGroup);
            ImportUnity.ResetChecks();     // checked again at the first texture: RETUBED may add the group later
            KitLog.Debug("Import: " + (missing.Count == 0 ? "every converted texture format loads" : "this GPU does not load " + string.Join(", ", missing))
                         + (group ? ", and Texture Quality applies to world textures." : ", and there is no Texture Quality group yet."));
        }
    }
}
