using System;
using TubeKit.Backend;
using UnityEngine.SceneManagement;

namespace TubeKit
{
    /// <summary>One loaded scene, as TubeKit sees it.</summary>
    public sealed class SceneInfo
    {
        internal SceneInfo(Scene scene, string contentId, bool isHub, bool isSandbox)
        {
            Scene = scene;
            ContentId = contentId;
            IsHub = isHub;
            IsSandbox = isSandbox;
        }

        /// <summary>Unity's scene.</summary>
        public Scene Scene { get; }

        /// <summary>Unity's name for the scene.</summary>
        public string Name => Scene.IsValid() ? Scene.name : "";

        /// <summary>
        /// The content ID of the level, such as <c>extref://footlong.base/Scene/Sandbox_IndoorRange</c>, or a mod level's
        /// own ID. Null when the game named none.
        /// </summary>
        public string ContentId { get; }

        /// <summary>True in the Hub.</summary>
        public bool IsHub { get; }

        /// <summary>True in a sandbox level, the game's or a mod's.</summary>
        public bool IsSandbox { get; }

        /// <summary>The scene's name and content ID, for a log line.</summary>
        public override string ToString() => $"{Name} ({ContentId ?? "no content ID"}{(IsHub ? ", Hub" : "")}{(IsSandbox ? ", sandbox" : "")})";
    }

    /// <summary>
    /// The game as a whole: what it is, when it is ready, and which scene is up. Every event here runs on the main thread,
    /// and a handler that throws is logged and the others still run.
    /// </summary>
    public static class TubeGame
    {
        static GameInfo info;

        /// <summary>The RETUBED release, the game build, Unity, and folders. Read at TubeKit's start.</summary>
        public static GameInfo Info
        {
            get
            {
                if (info == null) info = EnvironmentProbe.Read();
                return info;
            }
        }

        /// <summary>True once the game's content system is up. Registrations take effect from then on.</summary>
        public static bool IsContentReady => Lifecycle.ContentUp;

        /// <summary>How many times the content system has initialized in this session.</summary>
        public static int ContentInitCount => Lifecycle.ContentInits;

        /// <summary>
        /// Raised each time the content system finishes initializing. Prefer <see cref="TubeMod.WhenContentReady"/>, which
        /// also runs at once when the content system is already up.
        /// </summary>
        public static event Action ContentInitialized
        {
            add => Lifecycle.ContentInitialized += value;
            remove => Lifecycle.ContentInitialized -= value;
        }

        /// <summary>The scene loaded last, or null before the first one.</summary>
        public static SceneInfo CurrentScene => Lifecycle.Current;

        /// <summary>Raised after a scene was loaded (not for scenes loaded on top of another).</summary>
        public static event Action<SceneInfo> SceneLoaded
        {
            add => Lifecycle.SceneLoaded += value;
            remove => Lifecycle.SceneLoaded -= value;
        }

        /// <summary>Raised when the player is about to leave the current scene.</summary>
        public static event Action<SceneInfo> SceneLeaving
        {
            add => Lifecycle.SceneLeaving += value;
            remove => Lifecycle.SceneLeaving -= value;
        }

        /// <summary>Raised once when the game is closing. Stop background work and child processes here.</summary>
        public static event Action Quitting
        {
            add => Lifecycle.Quitting += value;
            remove => Lifecycle.Quitting -= value;
        }

        /// <summary>True once the game is closing.</summary>
        public static bool IsQuitting => Host.Quitting;

        /// <summary>True on Unity's main thread. Unity objects may only be touched there.</summary>
        public static bool IsMainThread => Host.IsMainThread;

        /// <summary>
        /// Runs the action on the main thread at the next frame. Any thread may call this. An exception in the action is
        /// logged in TubeKit's log.
        /// </summary>
        /// <param name="action">The work.</param>
        public static void Post(Action action) => Host.Post(action);

        /// <summary>
        /// True when the game runs without a headset (RETUBED's desktop start, or no VR runtime). Read it on the main
        /// thread.
        /// </summary>
        public static bool DesktopMode
        {
            get
            {
                try { return !UnityEngine.XR.XRSettings.isDeviceActive; }
                catch (Exception) { return true; }
            }
        }

        /// <summary>True when the game's command line has this argument, in any case.</summary>
        /// <param name="name">The argument, such as "-mymod-debug".</param>
        /// <returns>True when the argument is there.</returns>
        public static bool HasArg(string name)
        {
            foreach (var a in Environment.GetCommandLineArgs())
                if (string.Equals(a, name, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        /// <summary>The argument after <paramref name="name"/> on the game's command line, or null.</summary>
        /// <param name="name">The argument, such as "-mymod-out".</param>
        /// <returns>The value, or null when the argument is missing or has nothing after it.</returns>
        public static string ArgValue(string name)
        {
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i + 1 < args.Length; i++)
                if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase)) return args[i + 1];
            return null;
        }
    }
}
