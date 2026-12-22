// The Bundles module's start, called once from Kit.Start: the graphics API, and the content system's bundle tables the
// game-shader lookups need. A mod's own bundles need neither, so TubeFeatures.Bundles is available either way. When the
// bundle tables changed in a game update, the game-shader lookups that need them return null, and the hold's Source
// says why.
using System;
using UnityEngine;

namespace TubeKit.Backend
{
    internal static class BundlesBoot
    {
        internal static void Boot()
        {
            GameShaders.Probe();
            string api;
            try { api = SystemInfo.graphicsDeviceType.ToString(); } catch (Exception) { api = "unknown"; }
            if (GameShaders.Problem != null)
                KitLog.Warning("TubeKit cannot load the game's shaders from its content bundles: " + GameShaders.Problem + ". Mod bundles still load.");
            KitLog.Detail("bundles: graphics API " + api + (GameShaders.Problem == null ? ", the content system's bundle tables found" : ""));
            TubeFeatures.Bundles.SetAvailable();
        }
    }
}
