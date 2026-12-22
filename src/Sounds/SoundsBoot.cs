// The Sounds module's start, called once from Kit.Start: it checks every game member the module names (SoundGame.Probe)
// and sets TubeFeatures.Sounds. It patches nothing: the patch goes in when a mod registers its first replacement or the
// sound names switch is on (SoundSystem.Start). TubeKit's own config switch is read here:
//
//     [Sounds]
//     LogSoundNames = false
//
// On: every game sound is written to the log the first time it is heard, with the item it plays on (TubeSounds.Recording).
using System;
using BepInEx.Configuration;

namespace TubeKit.Backend
{
    internal static class SoundsBoot
    {
        internal const string Section = "Sounds", Key = "LogSoundNames";
        static ConfigEntry<bool> entry;

        /// <summary>from TubeKitPlugin.Awake, before the modules start</summary>
        internal static void Bind(ConfigFile config)
        {
            try
            {
                entry = config.Bind(Section, Key, false,
                    "Write the name of every game sound to the log the first time it plays, with the item it plays on, for finding the sound a mod replaces. Read at start.");
            }
            catch (Exception e) { KitLog.Warning("TubeKit could not read its Sounds setting: " + e.Message); }
        }

        internal static void Boot()
        {
            string missing;
            try { missing = SoundGame.Probe(); }
            catch (Exception e) { missing = e.GetType().Name + ": " + e.Message; }
            if (missing != null)
            {
                TubeFeatures.Sounds.SetUnavailable("this game build has no " + missing + ", which TubeKit's sound replacement needs");
                KitLog.Warning("TubeKit's sound replacement is off: " + TubeFeatures.Sounds.Reason + ". The game's own sounds play.");
                return;
            }
            TubeFeatures.Sounds.SetAvailable();
            if (entry != null && entry.Value)
            {
                SoundSystem.LogNames = true;
                SoundSystem.SetRecording(true);
                KitLog.Info("sounds: the name of every game sound goes to the log the first time it plays (" + Section + "." + Key + ")");
            }
        }
    }
}
