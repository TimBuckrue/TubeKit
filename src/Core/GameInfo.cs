using System;
using System.IO;

namespace TubeKit
{
    /// <summary>
    /// What TubeKit found at start: the RETUBED release, the game build, Unity's version, and the folders a mod may need.
    /// Read it from <see cref="TubeGame.Info"/>.
    /// </summary>
    /// <remarks>
    /// On RETUBED the values come from <c>app\release.json</c> beside the game. Under another host (a future official PC
    /// release, say) <see cref="IsRetubed"/> is false and the RETUBED values are null. Code that needs RETUBED should check
    /// <see cref="IsRetubed"/> first.
    /// </remarks>
    public sealed class GameInfo
    {
        internal GameInfo() { }

        /// <summary>True when the game runs under RETUBED (its <c>app\release.json</c> was found).</summary>
        public bool IsRetubed { get; internal set; }

        /// <summary>RETUBED's version, such as "0.2.20". Null when not under RETUBED.</summary>
        public string RetubedVersion { get; internal set; }

        /// <summary>The game build as RETUBED names it, such as "v200599". Null when unknown.</summary>
        public string GameBuild { get; internal set; }

        /// <summary>True when <see cref="GameBuild"/> is the build this TubeKit was made for.</summary>
        public bool IsKnownGameBuild { get; internal set; }

        /// <summary>The Unity version the game runs on, such as "6000.3.3f1".</summary>
        public string UnityVersion { get; internal set; }

        /// <summary>The RETUBED folder, the one with <c>RETUBED.exe</c> in it. Null when not under RETUBED.</summary>
        public string RetubedFolder { get; internal set; }

        /// <summary>The game's own folder (<c>recompdata\game</c> under RETUBED).</summary>
        public string GameFolder { get; internal set; }

        /// <summary>BepInEx's folder (the one with <c>core</c>, <c>plugins</c>, and <c>config</c> in it).</summary>
        public string BepInExFolder { get; internal set; }

        /// <summary>RETUBED's own Python (<c>app\python\python.exe</c>). Null when it is not there.</summary>
        public string PythonPath { get; internal set; }

        /// <summary>One line for the log: RETUBED, the game build, and Unity.</summary>
        public string Summary { get; internal set; } = "";

        /// <summary>True when RETUBED's version is the given one or newer. False when not under RETUBED.</summary>
        /// <param name="version">A version such as "0.2.14".</param>
        /// <returns>True when RETUBED is that version or newer.</returns>
        public bool RetubedAtLeast(string version)
        {
            if (RetubedVersion == null) return false;
            return Versions.Compare(RetubedVersion, version) >= 0;
        }

        /// <summary>The <see cref="Summary"/>.</summary>
        public override string ToString() => Summary;
    }

    /// <summary>Compares version strings such as "0.2.14" and "1.0.0-beta.1".</summary>
    public static class Versions
    {
        /// <summary>
        /// Below 0 when <paramref name="a"/> is older than <paramref name="b"/>, 0 when equal, above 0 when newer. Missing
        /// parts count as 0. A pre-release ("-beta") is older than the same version without one. Text that is not a
        /// version compares as older than any version.
        /// </summary>
        /// <param name="a">The first version.</param>
        /// <param name="b">The second version.</param>
        /// <returns>Below 0, 0, or above 0, as the summary says.</returns>
        public static int Compare(string a, string b)
        {
            Parse(a, out var pa, out var pre_a, out bool okA);
            Parse(b, out var pb, out var pre_b, out bool okB);
            if (!okA || !okB) return okA == okB ? 0 : (okA ? 1 : -1);
            for (int i = 0; i < 4; i++)
                if (pa[i] != pb[i]) return pa[i].CompareTo(pb[i]);
            if (pre_a == pre_b) return 0;
            if (pre_a.Length == 0) return 1;
            if (pre_b.Length == 0) return -1;
            return string.CompareOrdinal(pre_a, pre_b);
        }

        static void Parse(string v, out int[] parts, out string pre, out bool ok)
        {
            parts = new int[4];
            pre = "";
            ok = false;
            if (string.IsNullOrWhiteSpace(v)) return;
            v = v.Trim().TrimStart('v', 'V');
            int dash = v.IndexOf('-');
            if (dash >= 0) { pre = v.Substring(dash + 1); v = v.Substring(0, dash); }
            int plus = v.IndexOf('+');
            if (plus >= 0) v = v.Substring(0, plus);
            var s = v.Split('.');
            if (s.Length == 0 || s.Length > 4) return;
            for (int i = 0; i < s.Length; i++)
                if (!int.TryParse(s[i], out parts[i]) || parts[i] < 0) return;
            ok = true;
        }
    }
}
