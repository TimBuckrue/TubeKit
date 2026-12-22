using System;
using System.Collections.Generic;
using BepInEx.Logging;

namespace TubeKit
{
    /// <summary>
    /// A mod's log. Lines go to the mod's own BepInEx log source, so the console and <c>LogOutput.log</c> show the mod's
    /// name in front of each line. TubeKit writes a mod's errors here too, never in its own log.
    /// </summary>
    /// <remarks>
    /// The rule for players: one clear line per event, that says what happened and what to do. Details for a developer
    /// go to <see cref="Debug"/> or <see cref="Verbose"/>.
    /// </remarks>
    public sealed class ModLog
    {
        readonly ManualLogSource source;
        readonly HashSet<string> once = new HashSet<string>();

        internal ModLog(ManualLogSource source) { this.source = source; }

        /// <summary>BepInEx's log source of the mod.</summary>
        public ManualLogSource Source => source;

        /// <summary>When true, <see cref="Verbose"/> lines are written at the Info level. Off by default.</summary>
        public bool VerboseEnabled { get; set; }

        /// <summary>A line for the player: a step worth seeing.</summary>
        /// <param name="text">The line.</param>
        public void Info(string text) => source.LogInfo(text);

        /// <summary>A line the player should notice: the mod is ready, or done.</summary>
        /// <param name="text">The line.</param>
        public void Message(string text) => source.LogMessage(text);

        /// <summary>Something is wrong, and the mod goes on.</summary>
        /// <param name="text">The line.</param>
        public void Warning(string text) => source.LogWarning(text);

        /// <summary>Something failed. Say what to do in the same line.</summary>
        /// <param name="text">The line.</param>
        public void Error(string text) => source.LogError(text);

        /// <summary>Detail for a developer. Hidden unless BepInEx shows the Debug level.</summary>
        /// <param name="text">The line.</param>
        public void Debug(string text) => source.LogDebug(text);

        /// <summary>Detail for a developer: Info when <see cref="VerboseEnabled"/> is on, Debug otherwise.</summary>
        /// <param name="text">The line.</param>
        public void Verbose(string text)
        {
            if (VerboseEnabled) source.LogInfo(text);
            else source.LogDebug(text);
        }

        /// <summary>A warning written only the first time for this key in this session.</summary>
        /// <param name="key">Any text that names the event.</param>
        /// <param name="text">The line.</param>
        public void WarningOnce(string key, string text)
        {
            lock (once) if (!once.Add("w:" + key)) return;
            source.LogWarning(text);
        }

        /// <summary>An info line written only the first time for this key in this session.</summary>
        /// <param name="key">Any text that names the event.</param>
        /// <param name="text">The line.</param>
        public void InfoOnce(string key, string text)
        {
            lock (once) if (!once.Add("i:" + key)) return;
            source.LogInfo(text);
        }

        /// <summary>
        /// A failure: one Error line, "<paramref name="what"/> failed: type: message", and the stack at the Debug level.
        /// </summary>
        /// <param name="what">What was being done, such as "building the level".</param>
        /// <param name="e">The exception.</param>
        public void Exception(string what, Exception e)
        {
            if (e == null) { source.LogError(what + " failed."); return; }
            source.LogError($"{what} failed: {e.GetType().Name}: {e.Message}");
            source.LogDebug(e.ToString());
        }
    }
}
