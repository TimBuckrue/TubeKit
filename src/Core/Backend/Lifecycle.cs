// When the game is ready for registrations, which scene is up, and when the player leaves it.
//
// Game-side (v200596): ContentLoadManager.InitializationComplete runs a handler at once when the content system is
// already up, and again after every re-initialization. SceneManager.sceneLoaded (Single) marks a new scene;
// FLSceneManager.BeforeSceneExit is raised before the player leaves one; FLSceneManager's private _loadingScene and
// _currentScene name the SceneDef. The methods that touch game types are separate and never inlined, so a game build
// without them fails inside a guard (the JIT throws when the method is first called) and the feature says why.
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using Footlong;
using Footlong.Content;
using UnityEngine.SceneManagement;

namespace TubeKit.Backend
{
    internal static class Lifecycle
    {
        sealed class Entry
        {
            internal TubeMod Mod;
            internal string What;
            internal Action Action;
        }

        static readonly List<Entry> contentHandlers = new List<Entry>();
        static bool installed;
        internal static int ContentInits;
        internal static bool ContentUp;
        internal static SceneInfo Current;

        internal static event Action ContentInitialized;
        internal static event Action<SceneInfo> SceneLoaded;
        internal static event Action<SceneInfo> SceneLeaving;
        internal static event Action Quitting;

        const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;

        internal static void Install()
        {
            if (installed) return;
            installed = true;
            try
            {
                HookContent();
                if (!ContentUp) TubeFeatures.Content.Set(FeatureState.Waiting, "the game's content system is not up yet");
            }
            catch (Exception e)
            {
                TubeFeatures.Content.SetUnavailable("the game's content system is not as TubeKit knows it (" + e.GetType().Name + ": " + e.Message + ")");
                KitLog.Error("TubeKit cannot hook the game's content system. Mods cannot register levels or Vendo items. " + e.Message);
            }
            try
            {
                SceneManager.sceneLoaded += OnSceneLoaded;
                HookSceneExit();
                TubeFeatures.Scenes.SetAvailable();
            }
            catch (Exception e)
            {
                TubeFeatures.Scenes.SetUnavailable("the game's scene manager is not as TubeKit knows it (" + e.GetType().Name + ": " + e.Message + ")");
                KitLog.Warning("TubeKit cannot follow the game's scene changes: " + e.Message);
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void HookContent() => ContentLoadManager.InitializationComplete += OnContentInitialized;

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void HookSceneExit() => FLSceneManager.BeforeSceneExit += OnBeforeSceneExit;

        /// <summary>the action runs now when the content system is up, and again after every re-initialization</summary>
        internal static void WhenContentReady(TubeMod mod, string what, Action action)
        {
            if (action == null) return;
            var e = new Entry { Mod = mod, What = what ?? "a content-ready handler", Action = action };
            lock (contentHandlers) contentHandlers.Add(e);
            if (ContentUp) RunEntry(e);
        }

        static void RunEntry(Entry e)
        {
            if (e.Mod != null && e.Mod.Status.State == FeatureState.Off) return;
            Safe.Run(e.Mod?.Log, e.What, e.Action);
        }

        static void OnContentInitialized()
        {
            ContentInits++;
            ContentUp = true;
            TubeFeatures.Content.SetAvailable();
            KitLog.Info($"the game's content system is up (content init #{ContentInits})");
            Entry[] list;
            lock (contentHandlers) list = contentHandlers.ToArray();
            foreach (var e in list) RunEntry(e);
            Raise(ContentInitialized, "a ContentInitialized handler");
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode != LoadSceneMode.Single) return;
            SceneInfo info;
            try { info = Describe(scene); }
            catch (Exception e)
            {
                info = new SceneInfo(scene, null, false, false);
                KitLog.WarningOnce("describe-scene", "TubeKit cannot tell which level a scene is: " + e.Message);
            }
            Current = info;
            KitLog.Detail("scene loaded: " + info);
            var h = SceneLoaded;
            if (h == null) return;
            foreach (Action<SceneInfo> d in h.GetInvocationList())
                Safe.Run(null, "a SceneLoaded handler", () => d(info));
        }

        static void OnBeforeSceneExit()
        {
            var info = Current;
            if (info == null) return;
            var h = SceneLeaving;
            if (h == null) return;
            foreach (Action<SceneInfo> d in h.GetInvocationList())
                Safe.Run(null, "a SceneLeaving handler", () => d(info));
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static SceneInfo Describe(Scene scene)
        {
            var def = CurrentSceneDef();
            string id = def != null ? def.RefId.RefId : null;
            bool hub = def != null && def == CommonSceneDefs.Hub;
            bool sandbox = false;
            try { sandbox = def != null && def.GameMode != null && def.GameMode.RefId.RefId == SandboxModeRef; }
            catch (Exception) { }
            return new SceneInfo(scene, id, hub, sandbox);
        }

        internal const string SandboxModeRef = "extref://footlong.base/GameMode/Sandbox";

        /// <summary>the SceneDef being loaded, else the current one (FLSceneManager's private fields)</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static SceneDef CurrentSceneDef()
        {
            var t = typeof(FLSceneManager);
            var loading = t.GetField("_loadingScene", Any)?.GetValue(null) as SceneDef;
            if (loading != null) return loading;
            var cur = t.GetField("_currentScene", Any)?.GetValue(null) as SceneDef;
            if (cur != null) return cur;
            return SceneSettings.Current != null ? SceneSettings.Current.SceneDef : null;
        }

        internal static void RaiseQuitting() => Raise(Quitting, "a Quitting handler");

        static void Raise(Action ev, string what)
        {
            if (ev == null) return;
            foreach (Action d in ev.GetInvocationList()) Safe.Run(null, what, d);
        }
    }
}
