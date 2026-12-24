// COPY of src\Levels\Backend\LevelRules.cs (TubeKit). Do not edit here: edit the original and run tools\sync_unity_shared.py.
// The Levels module's rules that need neither the game nor Unity: IDs, scene IDs, the listing state of a level, which
// mod owns a content ID or scene ID, and the placeholder tile's states. Kept free of Unity and game types so the offline
// test (tests\levels\test_levels.py) compiles this file alone on RETUBED's .NET and checks it.
using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;

namespace TubeKit.Backend
{
    /// <summary>where a level stands in the Hub's listing</summary>
    internal enum LevelListing
    {
        Waiting,
        Listed,
        Unavailable,
        Off,
    }

    internal static class LevelRules
    {
        /// <summary>
        /// a level's ambient light in linear space, as Unity's flat ambient light takes it: the color times its intensity,
        /// each channel then from sRGB to linear (the formula of Mathf.GammaToLinearSpace). TubeKit for Unity's Scene view
        /// shows RenderSettings.ambientLight = color × intensity in Flat mode, which Unity converts the same way, so the
        /// game's light probes match the editor. The color is as Unity's color fields write it (sRGB)
        /// </summary>
        internal static float[] AmbientLinear(float[] color, float intensity)
        {
            var o = new float[3];
            for (int i = 0; i < 3; i++)
            {
                double x = Math.Max(0.0, (color != null && i < color.Length ? color[i] : 0f) * (double)intensity);
                o[i] = (float)(x <= 0.04045 ? x / 12.92 : Math.Pow((x + 0.055) / 1.055, 2.4));
            }
            return o;
        }

        /// <summary>the Indoor Range's scene ID (its SceneDef guid): mod levels load its bundle</summary>
        internal const string IndoorRangeGuid = "9970b863e61673f4cb1a96a8180fdb72";

        /// <summary>the top-level objects of the Indoor Range that are its own level content (switched off, never destroyed)</summary>
        internal static readonly string[] IndoorRangeStripRoots =
            { "Lighting", "Architecture", "Decoration", "PaperTargetGroup", "NavMesh", "_NavMesh", "Ground", "perf test sphere" };

        /// <summary>deeper objects of the Indoor Range switched off with the default list: its exit terminal</summary>
        internal static readonly string[] IndoorRangeStripPaths = { "Functional Items/GrinderTerminal Return to hub" };

        /// <summary>top-level objects that always stay: the player, the game's managers, the scene settings, the sound zones, and the VendO</summary>
        internal static readonly string[] AlwaysKept =
            { "CoreSystems", "Functional Items", "_SceneSettings", "[AreaController]", "_SoundZones", "Player" };

        internal const string SandboxModeRef = "extref://footlong.base/GameMode/Sandbox";

        // ---- what a level has when it sets none: TubeKit's defaults, never what the Indoor Range leaves behind

        /// <summary>the sky of a level that sets none: a light blue, the starter level's (sRGB)</summary>
        internal static readonly float[] DefaultSky = { 0.45f, 0.62f, 0.85f, 1f };

        /// <summary>the ambient light of a level that sets none: a neutral gray (sRGB), intensity 1</summary>
        internal static readonly float[] DefaultAmbient = { 0.5f, 0.5f, 0.5f, 1f };
        internal const float DefaultAmbientIntensity = 1f;

        /// <summary>the gunshot tail of a level that sets none: the game's open outdoor tail</summary>
        internal const string DefaultTail = "OutsideOpen";

        /// <summary>the reverb of a level that sets none: none</summary>
        internal const string DefaultReverb = "None";

        /// <summary>the ambience of a level that sets none: silence</summary>
        internal const string DefaultAmbience = "None";

        /// <summary>the sound class a level asked for, or the default when it gave none (null or empty)</summary>
        internal static string SoundOr(string asked, string fallback) => string.IsNullOrEmpty(asked) ? fallback : asked;

        /// <summary>the default scene ID of a level: the MD5 of its content ID (UTF-8), as 32 lower-case hex digits</summary>
        internal static string MakeSceneGuid(string contentId)
        {
            using (var md5 = MD5.Create())
            {
                var b = md5.ComputeHash(Encoding.UTF8.GetBytes(contentId ?? ""));
                var sb = new StringBuilder(32);
                foreach (var x in b) sb.Append(x.ToString("x2"));
                return sb.ToString();
            }
        }

        /// <summary>letters, digits, and underscores, at least one</summary>
        internal static bool IsValidId(string id)
        {
            if (string.IsNullOrEmpty(id)) return false;
            foreach (var c in id)
                if (!(c == '_' || (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9'))) return false;
            return true;
        }

        /// <summary>32 hex digits, in any case</summary>
        internal static bool IsValidGuid(string guid)
        {
            if (guid == null || guid.Length != 32) return false;
            foreach (var c in guid)
                if (!((c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F'))) return false;
            return true;
        }

        /// <summary>null when the content ID has the form extref://&lt;module with a dot&gt;/&lt;rest&gt;, else why not</summary>
        internal static string CheckContentId(string contentId)
        {
            const string prefix = "extref://";
            if (string.IsNullOrEmpty(contentId) || !contentId.StartsWith(prefix, StringComparison.Ordinal))
                return $"the content ID \"{contentId}\" does not start with {prefix}";
            var rest = contentId.Substring(prefix.Length);
            int slash = rest.IndexOf('/');
            if (slash <= 0 || slash == rest.Length - 1)
                return $"the content ID \"{contentId}\" is not of the form extref://<module>/<kind>/<id>";
            if (rest.Substring(0, slash).IndexOf('.') < 0)
                return $"the content ID \"{contentId}\" needs a dot in its module name";
            foreach (var c in contentId)
                if (char.IsWhiteSpace(c)) return $"the content ID \"{contentId}\" has a space in it";
            return null;
        }

        /// <summary>
        /// null when a definition can be listed, else why not. The scene ID is the one the level would use (given or made).
        /// </summary>
        internal static string Validate(string id, string name, bool hasBuild, string contentId, string sceneGuid)
        {
            if (!IsValidId(id)) return $"the level ID \"{id}\" may have only letters, digits, and underscores";
            if (string.IsNullOrEmpty(name)) return $"the level {id} has no Name";
            if (!hasBuild) return $"the level {id} has no Build routine";
            var c = CheckContentId(contentId);
            if (c != null) return c;
            if (!IsValidGuid(sceneGuid)) return $"the scene ID \"{sceneGuid}\" of the level {id} is not 32 hex digits";
            if (string.Equals(sceneGuid, IndoorRangeGuid, StringComparison.OrdinalIgnoreCase))
                return $"the scene ID of the level {id} is the Indoor Range's own. Leave SceneGuid empty or give the level its own";
            return null;
        }

        /// <summary>
        /// where a level stands, and why. Order: a definition error, then the mod turned off, then the module unavailable,
        /// then the content system not up, then an error while listing it.
        /// </summary>
        internal static LevelListing Decide(string invalid, bool modOff, string modOffReason, string moduleUnavailable,
                                            bool contentUp, string applyError, out string reason)
        {
            if (invalid != null) { reason = invalid; return LevelListing.Unavailable; }
            if (modOff) { reason = string.IsNullOrEmpty(modOffReason) ? "the mod is off" : modOffReason; return LevelListing.Off; }
            if (moduleUnavailable != null) { reason = moduleUnavailable; return LevelListing.Unavailable; }
            if (!contentUp) { reason = "the game's content system is not up yet"; return LevelListing.Waiting; }
            if (applyError != null) { reason = applyError; return LevelListing.Unavailable; }
            reason = "";
            return LevelListing.Listed;
        }
    }

    /// <summary>which owner holds a key (a content ID or a scene ID), so two levels never share one. Case-insensitive.</summary>
    internal sealed class LevelClaims
    {
        readonly Dictionary<string, string> owners = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        /// <summary>true when the key is free or already this owner's. Else false, with the owner that holds it</summary>
        internal bool TryClaim(string key, string owner, out string holder)
        {
            lock (owners)
            {
                if (owners.TryGetValue(key ?? "", out holder)) return holder == owner;
                owners[key ?? ""] = owner;
                holder = owner;
                return true;
            }
        }

        internal int Count { get { lock (owners) return owners.Count; } }
    }

    /// <summary>
    /// A placeholder tile's life: shown until removed, then gone for good. It knows which panels have a copy, so each
    /// panel gets exactly one, and a removed tile never comes back.
    /// </summary>
    internal sealed class LevelTileState
    {
        readonly HashSet<int> panels = new HashSet<int>();

        internal bool IsShown { get; private set; } = true;
        internal int Placed { get; private set; }
        internal int Taken { get; private set; }

        /// <summary>
        /// true when this tile should go into the panel now: it is shown, the panel's own levels are in its grid (else the
        /// tile would stand first), and the panel has no copy yet
        /// </summary>
        internal bool Needs(int panel, bool gridFilled) => IsShown && gridFilled && !panels.Contains(panel);

        internal void Put(int panel)
        {
            if (!IsShown || !panels.Add(panel)) return;
            Placed++;
        }

        /// <summary>the panel's copy is gone (the panel was destroyed with its scene)</summary>
        internal void Lost(int panel) => panels.Remove(panel);

        internal int Copies => panels.Count;

        /// <summary>every copy goes. Returns how many were up. A second call does nothing</summary>
        internal int Remove()
        {
            if (!IsShown) return 0;
            IsShown = false;
            int n = panels.Count;
            Taken += n;
            panels.Clear();
            return n;
        }
    }
}
