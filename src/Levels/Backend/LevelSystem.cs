// Every mod's levels: their definitions checked once, listed in the game's content tables at every content
// initialization, added to sandbox panels that are already open, taken out when their mod is turned off, and built
// when the player enters one. The game calls are in LevelGame. The build is LevelBuilder.
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace TubeKit.Backend
{
    /// <summary>the backend's record of one level</summary>
    internal sealed class LevelEntry
    {
        internal TubeMod Mod;
        internal LevelHandle Handle;
        /// <summary>why the definition cannot be listed, or null</summary>
        internal string Invalid;
        /// <summary>why the last listing failed, or null</summary>
        internal string ApplyError;
        /// <summary>the level's SceneDef, made once (typed as Unity's so this class never names a game type)</summary>
        internal UnityEngine.Object Def;
        internal Sprite FileSprite;
        internal string FileSpriteFrom;
        internal int Builds;
        internal bool PickedThisTime;

        internal string Label => Handle.Label;
    }

    internal static class LevelSystem
    {
        static readonly List<LevelEntry> entries = new List<LevelEntry>();
        static readonly LevelClaims contentIds = new LevelClaims(), sceneGuids = new LevelClaims();
        static readonly HashSet<TubeMod> watched = new HashSet<TubeMod>();
        static bool booted;
        static Harmony harmony;

        /// <summary>why levels cannot work on this game build, or null</summary>
        internal static string Unavailable;

        /// <summary>true when the prefix on the scene transition is in (OnPicked runs when the level is picked)</summary>
        internal static bool PickedPatched;

        internal static void Boot()
        {
            booted = true;
            LevelTeardown.Boot();
            string why = null;
            try { why = LevelGame.Probe(); }
            catch (Exception e) { why = "the game's sandbox levels are not as TubeKit knows them (" + e.GetType().Name + ": " + e.Message + ")"; }
            if (why == null && TubeFeatures.Content.State == FeatureState.Unavailable) why = "TubeKit cannot use the game's content system";
            if (why == null && TubeFeatures.Scenes.State == FeatureState.Unavailable) why = "TubeKit cannot follow the game's scene changes";
            if (why != null)
            {
                Unavailable = why;
                TubeFeatures.Levels.SetUnavailable(why);
                PreparingTiles.Boot(why);
                KitLog.Warning("Mod levels are off: " + why + ".");
                return;
            }
            harmony = new Harmony(TubeKitInfo.Guid + "/levels");
            try
            {
                LevelGame.PatchPicked(harmony, typeof(LevelSystem).GetMethod(nameof(BeforeTransition), BindingFlags.NonPublic | BindingFlags.Static));
                PickedPatched = true;
            }
            catch (Exception e)
            {
                KitLog.Warning("TubeKit cannot see when a mod level is picked, so OnPicked runs when its scene has loaded: " + e.Message);
            }
            try { LevelGame.PatchGrid(harmony, typeof(LevelSystem).GetMethod(nameof(AfterGridSetScene), BindingFlags.NonPublic | BindingFlags.Static)); }
            catch (Exception e)
            {
                KitLog.Warning("TubeKit cannot change the sandbox panel's grid text, so mod levels show their Description there: " + e.Message);
            }
            string tile = LevelGame.ProbeTile();
            PreparingTiles.Boot(tile);
            if (tile != null) KitLog.Warning("The placeholder tile in the Hub's sandbox panel is off: " + tile + ".");
            Lifecycle.SceneLoaded += OnSceneLoaded;
            Lifecycle.SceneLeaving += OnSceneLeaving;
            Lifecycle.WhenContentReady(null, "TubeKit: listing mod levels", ListAll);
            SelfTestReadiness();
            TubeFeatures.Levels.SetAvailable();
        }

        // ------------------------------------------------------------------------------------------------ self-test

        /// <summary>
        /// The self-test's LoadLevel waits for a mod level until it is built (a blocker). When the Testing module offers
        /// SelfTestHooks.AddLevelFailure(Func&lt;string, string&gt;), a level whose build failed also ends that wait at
        /// once with the reason. Looked up by name so this builds before Testing has it.
        /// </summary>
        static void SelfTestReadiness()
        {
            try
            {
                SelfTestHooks.AddLevelBlocker(NotReady);
                var m = typeof(SelfTestHooks).GetMethod("AddLevelFailure", BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static,
                    null, new[] { typeof(Func<string, string>) }, null);
                if (m != null) m.Invoke(null, new object[] { (Func<string, string>)BuildFailed });
            }
            catch (Exception e) { KitLog.Debug("the self-test's level readiness hooks: " + e.Message); }
        }

        static LevelEntry FindById(string contentId)
        {
            if (string.IsNullOrEmpty(contentId)) return null;
            foreach (var e in Snapshot())
                if (string.Equals(e.Handle.ContentId, contentId, StringComparison.OrdinalIgnoreCase)) return e;
            return null;
        }

        /// <summary>null when the mod level is built (or the ID is not a mod level), else why it is not ready</summary>
        static string NotReady(string contentId)
        {
            var e = FindById(contentId);
            if (e == null) return null;
            var h = e.Handle;
            if (h.FailReason != null) return "building the level failed at " + h.FailReason;
            if (!h.IsBuilt) return "the level is still being built";
            return null;
        }

        /// <summary>the reason the mod level's last build failed, or null. Picking the level again clears it</summary>
        static string BuildFailed(string contentId)
        {
            var e = FindById(contentId);
            if (e == null || e.Handle.IsBuilt || e.Handle.FailReason == null) return null;
            return "building the level failed at " + e.Handle.FailReason;
        }

        static LevelEntry[] Snapshot()
        {
            lock (entries) return entries.ToArray();
        }

        /// <summary>every level added so far, valid or not, in the order they were added</summary>
        internal static LevelEntry[] All() => Snapshot();

        internal static LevelEntry Find(UnityEngine.Object def)
        {
            if (def == null) return null;
            foreach (var e in Snapshot())
                if (e.Def != null && ReferenceEquals(e.Def, def)) return e;
            return null;
        }

        static bool ModOff(TubeMod mod) => mod != null && mod.Status.State == FeatureState.Off;

        // ------------------------------------------------------------------------------------------------ adding

        internal static void Add(TubeMod mod, LevelHandle handle)
        {
            var d = handle.Definition;
            var e = new LevelEntry { Mod = mod, Handle = handle };
            handle.Entry = e;
            e.Invalid = LevelRules.Validate(d.Id, d.Name, d.Build != null, handle.ContentId, handle.SceneGuid);
            if (e.Invalid == null && !Enum.IsDefined(typeof(BaseScene), d.BaseScene))
                e.Invalid = $"the base scene {(int)d.BaseScene} of the level {d.Id} is not one TubeKit knows";
            if (e.Invalid == null)
            {
                string owner = mod.Name + "'s level " + d.Id;
                if (!contentIds.TryClaim(handle.ContentId, owner, out var holder))
                    e.Invalid = $"the content ID {handle.ContentId} is taken by {holder}";
                else if (!sceneGuids.TryClaim(handle.SceneGuid, owner, out holder))
                    e.Invalid = $"the scene ID {handle.SceneGuid} is taken by {holder}";
            }
            lock (entries) entries.Add(e);
            if (e.Invalid != null) mod.Log.Error($"The level {handle.Label} is not added: {e.Invalid}.");
            Watch(mod);
            if (TubeGame.IsMainThread) Refresh(e, true);
            else Host.Post(() => Refresh(e, true));
        }

        static void Watch(TubeMod mod)
        {
            lock (watched) if (!watched.Add(mod)) return;
            mod.Status.Changed += f =>
            {
                if (f.State != FeatureState.Off) return;
                foreach (var e in Snapshot())
                {
                    if (e.Mod != mod) continue;
                    Take(e);
                    Refresh(e, false);
                }
            };
        }

        // ------------------------------------------------------------------------------------------------ listing

        /// <summary>lists the level when it can be, and sets its status. With panels, also adds it to open panels</summary>
        static void Refresh(LevelEntry e, bool panels)
        {
            if (!booted && Unavailable == null) Unavailable = "TubeKit's Levels module did not start";
            bool off = ModOff(e.Mod);
            if (e.Invalid == null && !off && Unavailable == null && Lifecycle.ContentUp && e.Handle.Definition.ListedInHub) Apply(e);
            var state = LevelRules.Decide(e.Invalid, off, e.Mod.Status.Reason, Unavailable, Lifecycle.ContentUp, e.ApplyError, out var reason);
            e.Handle.Status.Set(Map(state), reason);
            if (state == LevelListing.Listed && panels && e.Handle.Definition.ListedInHub) AddToPanels(new[] { e });
        }

        static FeatureState Map(LevelListing s)
        {
            switch (s)
            {
                case LevelListing.Listed: return FeatureState.Available;
                case LevelListing.Off: return FeatureState.Off;
                case LevelListing.Unavailable: return FeatureState.Unavailable;
                default: return FeatureState.Waiting;
            }
        }

        static void Apply(LevelEntry e)
        {
            string error;
            try { error = LevelGame.List(e, BaseGuid(e.Handle.Definition.BaseScene), Thumbnail(e)); }
            catch (Exception x)
            {
                var inner = x is TargetInvocationException && x.InnerException != null ? x.InnerException : x;
                error = "listing it failed (" + inner.GetType().Name + ": " + inner.Message + ")";
                e.Mod.Log.Debug(inner.ToString());
            }
            if (error != null && error != e.ApplyError)
                e.Mod.Log.Error($"The level {e.Label} is not in the Hub's sandbox panel: {error}.");
            e.ApplyError = error;
        }

        /// <summary>runs at every content initialization: the tables are new, so every level goes in again</summary>
        static void ListAll()
        {
            var all = Snapshot();
            if (all.Length == 0) return;
            var listed = new List<LevelEntry>();
            foreach (var e in all)
            {
                Refresh(e, false);
                if (e.Handle.Status.IsAvailable && e.Handle.Definition.ListedInHub) listed.Add(e);
            }
            KitLog.Info($"TubeKit listed {listed.Count} of {all.Length} mod level(s) in the Hub's sandbox panel (content init #{Lifecycle.ContentInits})");
            if (listed.Count > 0) AddToPanels(listed);
        }

        static void AddToPanels(IList<LevelEntry> list)
        {
            int n;
            try { n = LevelGame.AddToOpenPanels(list); }
            catch (Exception x)
            {
                KitLog.Debug("adding mod levels to the open sandbox panel: " + x);
                n = -1;
            }
            if (n >= 0) return;
            foreach (var e in list)
                e.Mod.Log.Info($"The level {e.Label} appears in the Hub's sandbox panel the next time the Hub loads.");
        }

        /// <summary>out of the tables and the open panels (the mod was turned off)</summary>
        static void Take(LevelEntry e)
        {
            try
            {
                LevelGame.Unlist(e);
                LevelGame.RemoveFromOpenPanels(e);
            }
            catch (Exception x) { e.Mod.Log.Warning($"The level {e.Label} could not be taken out of the Hub's sandbox panel: {x.Message}"); }
        }

        internal static string BaseGuid(BaseScene b) => LevelRules.IndoorRangeGuid;

        /// <summary>the level's picture: its sprite, else its file, read once</summary>
        static Sprite Thumbnail(LevelEntry e)
        {
            var d = e.Handle.Definition;
            if (d.Thumbnail != null) return d.Thumbnail;
            if (string.IsNullOrEmpty(d.ThumbnailFile)) return null;
            var path = Path.IsPathRooted(d.ThumbnailFile) ? d.ThumbnailFile : e.Mod.Paths.InPlugin(d.ThumbnailFile);
            if (e.FileSpriteFrom == path) return e.FileSprite;
            e.FileSpriteFrom = path;
            e.FileSprite = null;
            try
            {
                var tex = new Texture2D(2, 2, TextureFormat.RGBA32, true) { name = "TubeKit level picture " + d.Id };
                if (!ImageConversion.LoadImage(tex, File.ReadAllBytes(path), false))
                {
                    UnityEngine.Object.Destroy(tex);
                    throw new InvalidDataException("it is not a PNG or JPG");
                }
                tex.hideFlags = HideFlags.DontUnloadUnusedAsset;
                tex.wrapMode = TextureWrapMode.Clamp;
                var s = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
                s.name = tex.name;
                s.hideFlags = HideFlags.DontUnloadUnusedAsset;
                e.FileSprite = s;
            }
            catch (Exception x)
            {
                e.Mod.Log.Warning($"The picture of the level {e.Label} was not read from {path}: {x.Message}");
            }
            return e.FileSprite;
        }

        // ------------------------------------------------------------------------------------------------ patches

        /// <summary>prefix on FLSceneManager.SceneTransitionAsync(SceneDef, SceneTransitionPlayerState, bool)</summary>
        static void BeforeTransition(object sceneDef)
        {
            try
            {
                var e = Find(sceneDef as UnityEngine.Object);
                if (e == null) return;
                e.PickedThisTime = true;
                // a new attempt: the last failure no longer counts
                if (!e.Handle.IsCurrent) e.Handle.FailReason = null;
                RunPicked(e);
            }
            catch (Exception x) { KitLog.Debug("a level was picked: " + x); }
        }

        internal static void RunPicked(LevelEntry e)
        {
            var cb = e.Handle.Definition.OnPicked;
            if (cb != null) Safe.Run(e.Mod.Log, e.Label + ": OnPicked", () => cb(e.Handle));
        }

        /// <summary>postfix on SandboxGridItem.SetScene: a mod level's grid text</summary>
        static void AfterGridSetScene(object __instance, object sceneDef)
        {
            try
            {
                var e = Find(sceneDef as UnityEngine.Object);
                if (e != null) LevelGame.GridItemShown(__instance, e);
            }
            catch (Exception x) { KitLog.Debug("the grid text of a mod level: " + x); }
        }

        // ------------------------------------------------------------------------------------------------ scenes

        static void OnSceneLoaded(SceneInfo info)
        {
            var def = LevelGame.CurrentDef();
            var e = Find(def);
            if (e == null) return;
            LevelBuilder.Begin(e, info.Scene);
        }

        static void OnSceneLeaving(SceneInfo info)
        {
            var b = LevelBuilder.Active;
            if (b != null) b.Leaving();
        }
    }
}
