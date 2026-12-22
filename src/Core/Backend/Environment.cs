// Which RETUBED and game build this is. RETUBED's layout: <RETUBED>\RETUBED.exe, <RETUBED>\app\release.json
// ({"version": "0.2.20", "game_build": "v200599", ...}), <RETUBED>\app\python\python.exe, the game in
// <RETUBED>\recompdata\game (BepInEx's Paths.GameRootPath), BepInEx in <RETUBED>\recompdata\mods\BepInEx.
// Nothing here throws: a missing file leaves the value null and the summary says so.
using System;
using System.IO;
using Newtonsoft.Json.Linq;

namespace TubeKit.Backend
{
    internal static class EnvironmentProbe
    {
        internal static GameInfo Read()
        {
            var g = new GameInfo();
            try { g.UnityVersion = UnityEngine.Application.unityVersion; } catch (Exception) { g.UnityVersion = "unknown"; }
            try
            {
                g.GameFolder = BepInEx.Paths.GameRootPath;
                g.BepInExFolder = BepInEx.Paths.BepInExRootPath;
                var root = Path.GetDirectoryName(Path.GetDirectoryName(g.GameFolder.TrimEnd('\\', '/')) ?? "");
                var release = root != null ? Path.Combine(Path.Combine(root, "app"), "release.json") : null;
                if (release != null && File.Exists(release))
                {
                    var j = JObject.Parse(File.ReadAllText(release));
                    g.IsRetubed = true;
                    g.RetubedFolder = root;
                    g.RetubedVersion = (string)j["version"];
                    g.GameBuild = (string)j["game_build"];
                    var py = Path.Combine(Path.Combine(Path.Combine(root, "app"), "python"), "python.exe");
                    g.PythonPath = File.Exists(py) ? py : null;
                }
            }
            catch (Exception e)
            {
                KitLog.Warning("TubeKit could not read RETUBED's release file: " + e.Message);
            }
            g.IsKnownGameBuild = g.GameBuild != null && string.Equals(g.GameBuild, TubeKitInfo.BuiltForGameBuild, StringComparison.OrdinalIgnoreCase);
            g.Summary = g.IsRetubed
                ? $"RETUBED {g.RetubedVersion ?? "unknown"}, game build {g.GameBuild ?? "unknown"}, Unity {g.UnityVersion}"
                : $"not RETUBED, Unity {g.UnityVersion}";
            return g;
        }
    }
}
