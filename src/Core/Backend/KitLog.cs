// TubeKit's own log source ("TubeKit"). Mods log through their own ModLog, never through this.
using System.Collections.Generic;
using BepInEx.Logging;

namespace TubeKit.Backend
{
    internal static class KitLog
    {
        static ManualLogSource source;
        static readonly HashSet<string> once = new HashSet<string>();
        internal static bool Verbose;

        internal static ManualLogSource Source
        {
            get
            {
                if (source == null) source = Logger.CreateLogSource(TubeKitInfo.Name);
                return source;
            }
        }

        internal static void Use(ManualLogSource s) { if (s != null) source = s; }

        internal static void Info(string text) => Source.LogInfo(text);
        internal static void Warning(string text) => Source.LogWarning(text);
        internal static void Error(string text) => Source.LogError(text);
        internal static void Debug(string text) => Source.LogDebug(text);
        internal static void Message(string text) => Source.LogMessage(text);

        internal static void Detail(string text)
        {
            if (Verbose) Source.LogInfo(text);
            else Source.LogDebug(text);
        }

        internal static void WarningOnce(string key, string text)
        {
            lock (once) if (!once.Add(key)) return;
            Source.LogWarning(text);
        }

        internal static void InfoOnce(string key, string text)
        {
            lock (once) if (!once.Add(key)) return;
            Source.LogInfo(text);
        }
    }
}
