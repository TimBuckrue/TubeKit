// Everything the self-test needs of the game, each in its own method that is never inlined: a game update that removed
// a member makes only that method fail (the JIT throws when it is first called), inside the caller's guard.
//
// Game side (v200596): Footlong.Pause (IsPaused, PauseGame, ForceUnpauseGame), Singleton<Player>.I (Head, PauseMenu),
// PauseMenu (buttons, buttonActions, ButtonAction, modal, ModelConfirm), FLSceneManager (IsLoadingNewScene,
// _loadingScreen, SceneTransitionAsync), SceneSettings.Current.SceneDef, CommonSceneDefs.Hub, ExternalReference<T>,
// ContentLoadManager.GetAssetsOfType<ItemDef>, Items.SpawnItemAsync, Items.ClearUnequippedItems. Unity: URP's
// UniversalAdditionalCameraData for the pictures' post-processing.
using System;
using System.Runtime.CompilerServices;
using Footlong;
using Footlong.Content;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace TubeKit.Backend
{
    internal static class SelfTestGame
    {
        /// <summary>null when every game member the self-test uses is there, else what is missing</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static string Probe()
        {
            try
            {
                return Missing();
            }
            catch (Exception e)
            {
                return e.GetType().Name + ": " + e.Message;
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static string Missing()
        {
            var need = new (Type type, string[] members)[]
            {
                (typeof(Pause), new[] { "IsPaused", "PauseGame", "ForceUnpauseGame", "BlockPauseUnpause" }),
                (typeof(FLSceneManager), new[] { "IsLoadingNewScene", "_loadingScreen", "SceneTransitionAsync" }),
                (typeof(SceneSettings), new[] { "Current", "SceneDef" }),
                (typeof(Player), new[] { "Head", "PauseMenu" }),
                (typeof(PauseMenu), new[] { "buttons", "buttonActions", "ButtonAction", "modal", "ModelConfirm" }),
                (typeof(CommonSceneDefs), new[] { "Hub" }),
                (typeof(Items), new[] { "SpawnItemAsync", "ClearUnequippedItems" }),
            };
            const System.Reflection.BindingFlags any = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic |
                                                     System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Instance;
            foreach (var (type, members) in need)
                foreach (var m in members)
                    if (type.GetMember(m, any).Length == 0) return type.Name + "." + m + " is missing";
            return null;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static bool IsPaused() => Pause.IsPaused;

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void ForceUnpause() => Pause.ForceUnpauseGame();

        /// <summary>
        /// Takes a pause off inside a scene change. While the game loads a scene it refuses every pause and unpause
        /// (Pause.BlockPauseUnpause), so a pause that slipped in just before, as a window losing focus gives, would hold
        /// the scene change at time scale 0 for good. The block is lifted for this one call and put back.
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void ForceUnpauseInTransition()
        {
            bool blocked = Pause.BlockPauseUnpause;
            Pause.BlockPauseUnpause = false;
            try { Pause.ForceUnpauseGame(); }
            finally { Pause.BlockPauseUnpause = blocked; }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void PauseGame() => Pause.PauseGame();

        /// <summary>a scene transition or its loading screen is up</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static bool Transitioning()
        {
            if (FLSceneManager.IsLoadingNewScene) return true;
            var ls = FLSceneManager._loadingScreen;
            return ls != null && ls.isActiveAndEnabled && ls.gameObject.activeInHierarchy;
        }

        /// <summary>the player is there, no transition runs, no loading screen is shown, and the scene has its settings</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static bool Settled() => Unsettled() == null;

        /// <summary>null when settled, else every condition not yet met, for a log line</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static string Unsettled()
        {
            var why = new System.Collections.Generic.List<string>();
            if (Singleton<Player>.I == null) why.Add("no player");
            if (FLSceneManager.IsLoadingNewScene) why.Add("a scene is loading");
            var ls = FLSceneManager._loadingScreen;
            // a loading screen object that is hidden does not count: only one that is shown
            if (ls != null && ls.isActiveAndEnabled && ls.gameObject.activeInHierarchy) why.Add("the loading screen is shown");
            if (SceneSettings.Current == null && UnityEngine.Object.FindAnyObjectByType<SceneSettings>() == null) why.Add("no SceneSettings");
            return why.Count == 0 ? null : string.Join(", ", why);
        }

        /// <summary>whether the scene now up is this level: by its SceneSettings, or by the scene manager's own record</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static bool IsScene(string contentId)
        {
            if (string.IsNullOrEmpty(contentId)) return false;
            if (string.Equals(SceneId(), contentId, StringComparison.OrdinalIgnoreCase)) return true;
            var def = Lifecycle.CurrentSceneDef();
            return def != null && string.Equals(def.RefId.RefId, contentId, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>the scene manager's own record of the scene, for a log line</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static string ManagerSceneId()
        {
            var def = Lifecycle.CurrentSceneDef();
            return def != null ? def.RefId.RefId : null;
        }

        /// <summary>the scene's own definition says it is the Hub</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static bool InHub()
        {
            var s = SceneSettings.Current ?? UnityEngine.Object.FindAnyObjectByType<SceneSettings>();
            return s != null && s.SceneDef != null && s.SceneDef == CommonSceneDefs.Hub;
        }

        /// <summary>the content ID of the scene now up, or null</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static string SceneId()
        {
            var s = SceneSettings.Current ?? UnityEngine.Object.FindAnyObjectByType<SceneSettings>();
            return s != null && s.SceneDef != null ? s.SceneDef.RefId.RefId : null;
        }

        /// <summary>starts the transition to a level as the sandbox panel does. Null when started, else why not</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static string StartLevel(string contentId)
        {
            var def = ExternalReference<SceneDef>.Create(contentId).GetAsset();
            if (def == null) return "no level has this content ID";
            FLSceneManager.SceneTransitionAsync(def, def.GameMode != null && def.GameMode.KeepPlayerStateFromHub, true);
            return null;
        }

        /// <summary>the transition the wrist menu makes to the Hub</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void StartHubTransition() =>
            FLSceneManager.SceneTransitionAsync(CommonSceneDefs.Hub, keepPlayerState: false, keepPlayerHealth: false);

        /// <summary>the pause menu's first button can be pressed (it is there, shown, and has an action)</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static bool HasPauseButton()
        {
            var pl = Singleton<Player>.I;
            var pm = pl != null ? pl.PauseMenu : null;
            return pm != null && pm.buttons != null && pm.buttons.Length > 0 && pm.buttons[0] != null && pm.buttons[0].activeSelf
                   && pm.buttonActions != null && pm.buttonActions.Length > 0 && pm.buttonActions[0] != null;
        }

        /// <summary>presses the pause menu's first button, and confirms when the menu asks</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void PressPauseButton()
        {
            var pm = Singleton<Player>.I.PauseMenu;
            pm.ButtonAction(0);
            if (pm.modal != null && pm.modal.activeInHierarchy) pm.ModelConfirm();
        }

        /// <summary>an item definition by content ID, or by the game's item name ("Laser_Nstar"), as an object</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static UnityEngine.Object FindItem(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (id.StartsWith("extref://", StringComparison.OrdinalIgnoreCase))
                return ExternalReference<ItemDef>.Create(id).GetAsset();
            foreach (var d in ContentLoadManager.GetAssetsOfType<ItemDef>())
                if (d != null && string.Equals(d.name, id, StringComparison.OrdinalIgnoreCase)) return d;
            return null;
        }

        /// <summary>spawns an item through the game's own spawning; done gets the object or null, and the error</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static async void SpawnAsync(UnityEngine.Object item, Vector3 at, Action<GameObject, string> done)
        {
            GameObject g = null;
            string error = null;
            try { g = await Items.SpawnItemAsync((ItemDef)item, at, Quaternion.identity); }
            catch (Exception e) { error = e.GetType().Name + ": " + e.Message; }
            try { done(g, error); } catch (Exception) { }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void ClearUnequipped() => Items.ClearUnequippedItems();

        /// <summary>the player's head camera, else the main camera</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static Camera HeadCamera()
        {
            var pl = Singleton<Player>.I;
            if (pl != null && pl.Head != null)
            {
                var c = pl.Head.GetComponent<Camera>() ?? pl.Head.GetComponentInChildren<Camera>();
                if (c != null) return c;
            }
            return Camera.main;
        }

        /// <summary>gives a picture camera the head camera's post-processing and volume layers (URP)</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void CopyPipelineData(Camera cam, Camera head)
        {
            var data = cam.GetComponent<UniversalAdditionalCameraData>() ?? cam.gameObject.AddComponent<UniversalAdditionalCameraData>();
            var hd = head != null ? head.GetComponent<UniversalAdditionalCameraData>() : null;
            data.renderPostProcessing = hd == null || hd.renderPostProcessing;
            if (hd != null) data.volumeLayerMask = hd.volumeLayerMask;
        }
    }
}
