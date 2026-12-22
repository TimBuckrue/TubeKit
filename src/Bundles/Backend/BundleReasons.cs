// The sentences a bundle's status gives, one per failure, each naming the file, the Unity versions, and the shaders.
// No Unity type: tests\bundles\ checks them on .NET. They carry the modding guide's rules, so a modder who reads only the
// log still learns what to change.
using System;
using System.Collections.Generic;

namespace TubeKit.Backend
{
    internal static class BundleReasons
    {
        internal const string Target = "StandaloneWindows64";

        internal static string Missing(string name, string folder) =>
            $"{name} is missing from {folder}. Install the mod again from its zip.";

        internal static string NotABundle(string name) =>
            $"{name} is not a Unity asset bundle.";

        internal static string WrongPlatform(string name, string platform, string gameUnity) =>
            $"{name} was built for {platform}, not for {Target}. Build it again for {Target} with Unity {gameUnity}.";

        internal static string WrongUnity(string name, string built, string gameUnity)
        {
            string s = $"{name} was built with Unity {built}, and the game runs Unity {gameUnity}. Build it again with Unity {gameUnity} for {Target}.";
            if (built != null && (built.StartsWith("5.") || built.StartsWith("4.")))
                s += " A bundle made for H3VR does not load in this game. Port its content with TubeKit's converter.";
            return s;
        }

        internal static string SameContents(string name) =>
            $"{name} did not load because a bundle with the same contents is already loaded.";

        internal static string DidNotLoad(string name, string built, string gameUnity) =>
            built != null && built != gameUnity
                ? WrongUnity(name, built, gameUnity)
                : $"{name} did not load. Build it with Unity {gameUnity} for {Target}, with Vulkan in the graphics APIs.";

        internal static string WrongGraphicsApi(string name, string api) =>
            $"{name} holds shaders, and the game runs on {api}. Mod shaders work on Vulkan and Direct3D 11 only.";

        /// <summary>null when nothing is missing or unsupported</summary>
        internal static string Shaders(string name, IList<string> missing, IList<string> unsupported)
        {
            bool m = missing != null && missing.Count > 0, u = unsupported != null && unsupported.Count > 0;
            if (!m && !u) return null;
            var parts = new List<string>();
            if (m) parts.Add($"it has no shader {Join(missing, "or")}");
            if (u) parts.Add(unsupported.Count == 1 ? $"shader {unsupported[0]} cannot run on this PC" : $"shaders {Join(unsupported, "and")} cannot run on this PC");
            string s = $"{name} loaded, but {string.Join(", and ", parts.ToArray())}.";
            s += u
                ? " Build its shaders for URP 17.3 with Vulkan in the graphics APIs, and give their passes no LightMode tag."
                : " Check the shader names in the bundle.";
            return s;
        }

        /// <summary>"A", "A or B", "A, B, or C" (Oxford comma)</summary>
        internal static string Join(IList<string> items, string word)
        {
            if (items == null || items.Count == 0) return "";
            if (items.Count == 1) return items[0];
            if (items.Count == 2) return items[0] + " " + word + " " + items[1];
            var head = new string[items.Count - 1];
            for (int i = 0; i < head.Length; i++) head[i] = items[i];
            return string.Join(", ", head) + ", " + word + " " + items[items.Count - 1];
        }

        /// <summary>what Unity's own error lines during the load say, as a reason, or null</summary>
        internal static string FromUnityLog(string name, IList<string> lines, string built, string gameUnity)
        {
            if (lines == null) return null;
            foreach (var l in lines)
            {
                if (l == null) continue;
                var t = l.ToLowerInvariant();
                if (t.Contains("another assetbundle with the same files is already loaded"))
                    return SameContents(name);
                if (t.Contains("build target") || t.Contains("another platform") || t.Contains("not compatible with this platform"))
                {
                    int at = t.LastIndexOf("is:", StringComparison.Ordinal);
                    if (at >= 0 && int.TryParse(t.Substring(at + 3).Trim().TrimEnd('.'), out var n))
                        return WrongPlatform(name, BundleHeader.PlatformName(n), gameUnity);
                    return WrongPlatform(name, "another platform", gameUnity);
                }
                if (t.Contains("not compatible with this newer version") || t.Contains("unity version") || t.Contains("serialized file version"))
                    return WrongUnity(name, built ?? "another version", gameUnity);
            }
            return null;
        }
    }
}
