// How a mod level comes down when the player leaves it.
//
// Two crashes on Unity's graphics thread (tlsf_free inside GfxVersionManager::GarbageCollect, which frees the version
// lists of destroyed graphics resources), each while a level built at run time was left for the Hub, put the old order
// under suspicion: the base scene's lighting written back at the game's BeforeSceneExit (RenderSettings, and the
// scene's own LightProbes asset), and the tracked assets destroyed at the first Host update after the builder's
// OnDestroy, which in the frame of a scene activation is the same frame as the scene's own teardown. The order now:
//   - At BeforeSceneExit: the mod's OnLeaving, the level's part switched off, the head camera's draw distance back.
//     Nothing is written into the base scene's lighting. The next scene brings its own RenderSettings and
//     LightmapSettings, and the game unloads the base scene's bundle (AssetBundle.Unload(true), from FLSceneManager's
//     sceneLoaded handler) as soon as the next scene has loaded, with the scene's light probes in it.
//   - LateFrames frames after the next scene has loaded: the tracked assets are destroyed, the base scene's light probes
//     are put back only if they are still loaded (something kept the bundle), and Unloaded is raised.
// A failed build still puts the whole lighting back at once, because the player stands in the base scene until the Hub
// has loaded.
//
// The developer build reads these switches from the command line, one token each, to compare the old order with this
// one in a loop (tests\levels\mod\SelfTestLevelsLoop.cs). The release build has none of them, and the defaults are the
// code.
//   -tubekit-levels-teardown=today                       the old order: restore at leaving, destroy at the unload
//   -tubekit-levels-restore=leave|leave-noprobes|after|none   when the base scene's lighting is put back (after)
//   -tubekit-levels-destroy=unload|leaving|late          when the tracked assets are destroyed (late)
//   -tubekit-levels-destroy-frames=N                     the frames "late" waits after the next scene loaded (10)
using System;
using System.Collections;
using UnityEngine;

namespace TubeKit.Backend
{
    internal static class LevelTeardown
    {
        /// <summary>when the base scene's lighting is put back as the player leaves</summary>
        internal enum Restore
        {
            /// <summary>at BeforeSceneExit, light probes included (the old order)</summary>
            Leave,
            /// <summary>at BeforeSceneExit, without writing the light probes</summary>
            LeaveNoProbes,
            /// <summary>nothing at BeforeSceneExit. The light probes after the scene unloaded, when they are still loaded</summary>
            After,
            /// <summary>never</summary>
            None,
        }

        /// <summary>when the tracked assets are destroyed</summary>
        internal enum DestroyAt
        {
            /// <summary>at the first Host update after the builder's OnDestroy (the old order)</summary>
            Unload,
            /// <summary>at BeforeSceneExit, right after the level's part is switched off</summary>
            Leaving,
            /// <summary>LateFrames frames after the next scene has loaded</summary>
            Late,
        }

        internal static Restore RestoreMode = Restore.After;
        internal static DestroyAt DestroyMode = DestroyAt.Late;
        internal static int LateFrames = 10;

        /// <summary>the longest the late step waits for the next scene, in real seconds</summary>
        const float WaitLimit = 60f;

        static bool booted;
        static int loads, loadsAtExit = -1;

        /// <summary>the scene loads (Single) seen so far</summary>
        internal static int Loads => loads;

        internal static void Boot()
        {
            if (booted) return;
            booted = true;
            Lifecycle.SceneLoaded += _ => loads++;
            Lifecycle.SceneLeaving += _ => loadsAtExit = loads;
            bool given = false;
#if !RELEASE
            given = ReadSwitches();
#endif
            string line = "levels: leaving a level: " + Describe();
            if (given) KitLog.Info(line + " (set on the command line)");
            else KitLog.Detail(line);
        }

        internal static string Describe() =>
            "lighting " + (RestoreMode == Restore.Leave ? "put back at leaving"
                : RestoreMode == Restore.LeaveNoProbes ? "put back at leaving, light probes not written"
                : RestoreMode == Restore.After ? "left to the next scene, light probes put back after the unload when still loaded"
                : "never put back") +
            ", tracked assets destroyed " + When();

        /// <summary>when the tracked assets go, for log lines</summary>
        internal static string When() =>
            DestroyMode == DestroyAt.Unload ? "at the unload"
                : DestroyMode == DestroyAt.Leaving ? "at leaving"
                : LateFrames + " frames after the next scene loaded";

        /// <summary>
        /// Runs the work LateFrames frames after the next scene has loaded, at most WaitLimit real seconds later. The
        /// next scene is the one after the last BeforeSceneExit, or none when no transition is under way. Runs it at once
        /// when TubeKit's host is missing.
        /// </summary>
        internal static void AfterNextScene(Action work)
        {
            if (work == null) return;
            int mark = loadsAtExit >= 0 && loadsAtExit == loads ? loads : -1;
            if (Host.Instance == null || Host.Run(Late(mark, work)) == null)
                Safe.Run(null, "taking down a level", work);
        }

        static IEnumerator Late(int mark, Action work)
        {
            float until = Time.realtimeSinceStartup + WaitLimit;
            while (mark >= 0 && loads == mark && Time.realtimeSinceStartup < until) yield return null;
            for (int i = 0; i < LateFrames; i++) yield return null;
            Safe.Run(null, "taking down a level", work);
        }

#if !RELEASE
        /// <summary>the investigation's switches. True when one was given. "teardown=today" goes first, so the others change it in any order</summary>
        static bool ReadSwitches()
        {
            bool any = false;
            var args = new System.Collections.Generic.List<string>(Environment.GetCommandLineArgs());
            args.Sort((a, b) => (IsToday(b) ? 1 : 0) - (IsToday(a) ? 1 : 0));
            foreach (var raw in args)
            {
                if (raw == null || !raw.StartsWith("-tubekit-levels-", StringComparison.OrdinalIgnoreCase)) continue;
                int eq = raw.IndexOf('=');
                string name = (eq < 0 ? raw : raw.Substring(0, eq)).ToLowerInvariant();
                string value = eq < 0 ? "" : raw.Substring(eq + 1).Trim().ToLowerInvariant();
                bool ok = true;
                switch (name)
                {
                    case "-tubekit-levels-teardown":
                        if (value == "today") { RestoreMode = Restore.Leave; DestroyMode = DestroyAt.Unload; }
                        else ok = false;
                        break;
                    case "-tubekit-levels-restore":
                        if (value == "leave") RestoreMode = Restore.Leave;
                        else if (value == "leave-noprobes") RestoreMode = Restore.LeaveNoProbes;
                        else if (value == "after") RestoreMode = Restore.After;
                        else if (value == "none") RestoreMode = Restore.None;
                        else ok = false;
                        break;
                    case "-tubekit-levels-destroy":
                        if (value == "unload") DestroyMode = DestroyAt.Unload;
                        else if (value == "leaving") DestroyMode = DestroyAt.Leaving;
                        else if (value == "late") DestroyMode = DestroyAt.Late;
                        else ok = false;
                        break;
                    case "-tubekit-levels-destroy-frames":
                        if (int.TryParse(value, out var n) && n >= 0 && n <= 600) LateFrames = n;
                        else ok = false;
                        break;
                    default:
                        continue;
                }
                if (ok) any = true;
                else KitLog.Warning("levels: the switch " + raw + " is not known, so it is ignored.");
            }
            return any;
        }

        static bool IsToday(string a) => a != null && a.StartsWith("-tubekit-levels-teardown=", StringComparison.OrdinalIgnoreCase);
#endif
    }
}
