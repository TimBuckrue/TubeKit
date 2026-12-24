using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TubeKit
{
    /// <summary>The game scene a mod level is built in. The level loads it, keeps its player and managers, and builds on it.</summary>
    public enum BaseScene
    {
        /// <summary>The game's Indoor Range: a sandbox scene with the player, the VendO, and the sandbox rules.</summary>
        IndoorRange,
    }

    /// <summary>
    /// A level's sound: the gunshot tail, the reverb, and the ambience. The names are the game's own classes, such as
    /// "OutsideForest", "Forest", and "Forest1". Null is TubeKit's default: tail "OutsideOpen", no reverb, no ambience.
    /// </summary>
    public sealed class LevelSound
    {
        /// <summary>The tail after a gunshot, such as "OutsideForest". Null is TubeKit's default, "OutsideOpen".</summary>
        public string Tail { get; set; }

        /// <summary>The reverb, such as "Forest". Null is TubeKit's default, "None".</summary>
        public string Reverb { get; set; }

        /// <summary>The game's ambience, such as "Forest1", or "None" for silence (a mod that plays its own). Null is TubeKit's default, "None".</summary>
        public string Ambience { get; set; }
    }

    /// <summary>
    /// A new sandbox level. Fill it in and pass it to <see cref="ModLevels.Add"/>. A level starts empty, with the game's
    /// player, VendO, and systems: a light blue sky, a neutral gray ambient light, and TubeKit's sound until the level
    /// sets its own.
    /// </summary>
    public sealed class LevelDefinition
    {
        /// <summary>The mod's own ID for the level, such as "RailKit_Range". Letters, digits, and underscores.</summary>
        public string Id { get; set; }

        /// <summary>The level's name in the Hub's panel.</summary>
        public string Name { get; set; }

        /// <summary>The text on the level's own page in the panel.</summary>
        public string Description { get; set; } = "";

        /// <summary>
        /// The short text under the name in the panel's grid. Default "Sandbox Scene", as the game's levels. Null shows
        /// <see cref="Description"/>.
        /// </summary>
        public string GridDescription { get; set; } = "Sandbox Scene";

        /// <summary>The picture in the panel. Null means none. See also <see cref="ThumbnailFile"/>.</summary>
        public Sprite Thumbnail { get; set; }

        /// <summary>A PNG or JPG file for the picture, used when <see cref="Thumbnail"/> is null. Read when the level is listed.</summary>
        public string ThumbnailFile { get; set; }

        /// <summary>The game scene the level is built in. Default <see cref="TubeKit.BaseScene.IndoorRange"/>.</summary>
        public BaseScene BaseScene { get; set; } = BaseScene.IndoorRange;

        /// <summary>
        /// Top-level objects of the base scene to switch off before they start, by name. Null means TubeKit's list for the
        /// base scene: its walls, lights, decoration, targets, navigation mesh, ground, and exit terminal, and any other
        /// top-level object with something to draw or touch that the list does not know. The player, the game's
        /// managers, the scene settings, the sound zones, and the VendO always stay. With a list of the mod's own, only
        /// what it names goes off.
        /// </summary>
        public IList<string> StripRoots { get; set; }

        /// <summary>Deeper objects of the base scene to switch off, as paths such as "Functional Items/GrinderTerminal Return to hub".</summary>
        public IList<string> StripPaths { get; set; } = new List<string>();

        /// <summary>
        /// Builds the level, one step per yield, while the view is black and the player cannot move. TubeKit keeps the
        /// view black between steps. Keep each step under <see cref="LevelBuildContext.SliceMilliseconds"/>. An exception
        /// ends the build, sends the player back to the Hub, and writes one error line. Required.
        /// </summary>
        /// <remarks>
        /// Put the ground's colliders on a layer the player walks on, such as the game's Environment layer (3), and set
        /// the spawn point with <see cref="LevelBuildContext.SetSpawn"/>. A build that ends with no ground under the player
        /// fails. For materials, use one of the game's shaders (<see cref="ModBundles.GameShader"/>): Unity's built-in
        /// shaders draw pink in this game.
        /// </remarks>
        public Func<LevelBuildContext, IEnumerator> Build { get; set; }

        /// <summary>
        /// Runs when the player picks the level, before the scene loads. Start reading files here, on a worker thread.
        /// </summary>
        public Action<LevelHandle> OnPicked { get; set; }

        /// <summary>
        /// Runs before the player leaves the level, while it still stands. Put back anything global the level changed
        /// that outlasts the scene. The scene's lighting is not such a thing: the next scene brings its own. Then TubeKit
        /// switches off <see cref="LevelBuildContext.Root"/>.
        /// </summary>
        public Action<LevelHandle> OnLeaving { get; set; }

        /// <summary>
        /// Vault scenes saved in the level belong to it. Default true. A save then names the level's own scene ID and loads
        /// only with the mod. Off: saves are filed under the scene the base scene's own data names, which in game build
        /// v200599 is Proving Grounds, not the Indoor Range.
        /// </summary>
        public bool OwnVaultScenes { get; set; } = true;

        /// <summary>Adds "Return To Hub" to the pause menu, as the game's outdoor levels have. Default true.</summary>
        public bool ReturnToHubButton { get; set; } = true;

        /// <summary>The head camera's far clip in meters. 0 keeps the game's.</summary>
        public float DrawDistance { get; set; }

        /// <summary>The level's sound. Null is TubeKit's default: tail "OutsideOpen", no reverb, no ambience.</summary>
        public LevelSound Sound { get; set; }

        /// <summary>
        /// Builds where enemies can walk, from the colliders under <see cref="LevelBuildContext.Root"/>, after the Build
        /// routine and while the view is still black. The game's enemies and the VendO's Sosig spawner need it. Default
        /// true. Triggers, mesh colliders whose mesh cannot be read, and colliders outside the root are left out.
        /// </summary>
        public bool Navigation { get; set; } = true;

        /// <summary>A full content ID to use instead of the one made from the mod's content module. Keep it between releases.</summary>
        public string ContentId { get; set; }

        /// <summary>
        /// The level's scene ID, 32 hex digits. Null means one made from <see cref="ContentId"/>. Vault saves refer to the
        /// level by it: keep it between releases.
        /// </summary>
        public string SceneGuid { get; set; }

        /// <summary>the package's level this definition was made from (ModLevels.AddPackage), or null for a level built in code</summary>
        internal Backend.LvlLevel PackageLevel;

        /// <summary>items.json beside the package's level, or null</summary>
        internal Backend.PkgDoc PackageItems;

        /// <summary>the item package's folder, or null: the level features read their own files from it (LevelContext.ReadFiles)</summary>
        internal string PackageFolder;

        /// <summary>
        /// false for a level a feature builds elsewhere and lists itself, such as a shooting course (built on its stage of
        /// the Dynamic Shooting scene, listed in that scene's course picker): it is never in the Hub's sandbox panel
        /// </summary>
        internal bool ListedInHub = true;
    }

    /// <summary>A level the mod added.</summary>
    public sealed class LevelHandle
    {
        internal LevelHandle(ModLevels owner, LevelDefinition definition, string contentId, string sceneGuid, Feature status)
        {
            Owner = owner;
            Definition = definition;
            ContentId = contentId;
            SceneGuid = sceneGuid;
            Status = status;
        }

        internal ModLevels Owner { get; }

        /// <summary>the backend's record of the level</summary>
        internal Backend.LevelEntry Entry;

        /// <summary>What the mod asked for.</summary>
        public LevelDefinition Definition { get; }

        /// <summary>The level's content ID.</summary>
        public string ContentId { get; }

        /// <summary>The level's scene ID.</summary>
        public string SceneGuid { get; }

        /// <summary>
        /// Available while the Hub's panel lists the level. Waiting before the content system is up. Unavailable with the
        /// reason when the definition is incomplete, its IDs are taken, or this game build lacks what levels need. Off after
        /// <see cref="TubeMod.Disable"/>.
        /// </summary>
        public Feature Status { get; }

        /// <summary>True while the player is in this level (also while it is being built).</summary>
        public bool IsCurrent { get; internal set; }

        /// <summary>True once the current build finished.</summary>
        public bool IsBuilt { get; internal set; }

        /// <summary>The reason the last build failed ("step: reason"), or null. Cleared when the player picks the level again.</summary>
        public string FailReason { get; internal set; }

        /// <summary>
        /// Raised on the main thread after the level was built and the view started to fade in. A handler that throws is
        /// logged in the mod's log.
        /// </summary>
        public event Action<LevelHandle> Built;

        /// <summary>
        /// Raised on the main thread after the level's scene is gone and its tracked objects are destroyed. Also after a
        /// failed build. A handler that throws is logged in the mod's log.
        /// </summary>
        public event Action<LevelHandle> Unloaded;

        internal void RaiseBuilt() => Raise(Built, "a Built handler");
        internal void RaiseUnloaded() => Raise(Unloaded, "an Unloaded handler");

        void Raise(Action<LevelHandle> ev, string what)
        {
            if (ev == null) return;
            foreach (Action<LevelHandle> d in ev.GetInvocationList())
                Backend.Safe.Run(Owner?.Mod?.Log, (Definition?.Name ?? ContentId) + ": " + what, () => d(this));
        }

        /// <summary>the name for log lines</summary>
        internal string Label => string.IsNullOrEmpty(Definition?.Name) ? (Definition?.Id ?? ContentId) : Definition.Name;
    }


    /// <summary>What a level's <see cref="LevelDefinition.Build"/> routine works with.</summary>
    /// <remarks>
    /// The routine runs on the main thread, one step per yield, while the view is black and the player cannot move. It
    /// may yield what a Unity coroutine yields: null for the next frame, a wait, or another routine, which runs as a step
    /// of this one.
    /// </remarks>
    public sealed class LevelBuildContext
    {
        readonly System.Diagnostics.Stopwatch slice = new System.Diagnostics.Stopwatch();
        internal readonly List<UnityEngine.Object> Tracked = new List<UnityEngine.Object>();
        internal Backend.LevelBuilder Builder;
        internal string FailStep, FailText;
        internal bool Building;

        internal LevelBuildContext(LevelHandle level, Scene scene, Transform root)
        {
            Level = level;
            Scene = scene;
            Root = root;
        }

        /// <summary>The level being built.</summary>
        public LevelHandle Level { get; }

        /// <summary>The loaded base scene.</summary>
        public Scene Scene { get; }

        /// <summary>
        /// An object in the scene to put the level under. It goes with the scene. TubeKit switches it off when the build
        /// fails, and when the player leaves, after <see cref="LevelDefinition.OnLeaving"/>. A light the level makes
        /// elsewhere stays on until the scene unloads.
        /// </summary>
        public Transform Root { get; }

        /// <summary>The time one step may take before it yields, in milliseconds. Default 30.</summary>
        public int SliceMilliseconds { get; set; } = 30;

        /// <summary>True when the current step has used its <see cref="SliceMilliseconds"/>: yield now.</summary>
        public bool TimeUp => slice.IsRunning && slice.ElapsedMilliseconds >= SliceMilliseconds;

        /// <summary>The objects of the base scene that were switched off.</summary>
        public IReadOnlyList<string> Stripped { get; internal set; } = new string[0];

        /// <summary>Top-level objects of the base scene with something to draw or touch that TubeKit's list does not know. A game update may have added them.</summary>
        public IReadOnlyList<string> UnknownRoots { get; internal set; } = new string[0];

        /// <summary>The player's head camera, or null.</summary>
        public Camera HeadCamera { get; internal set; }

        /// <summary>
        /// Keeps an asset made for the level (a texture, a material, a mesh, a clip) and destroys it when the level goes.
        /// Objects in the scene go by themselves. Tracking the same asset twice keeps it once.
        /// </summary>
        /// <typeparam name="T">The asset's type.</typeparam>
        /// <param name="asset">The asset.</param>
        /// <returns>The same asset.</returns>
        public T Track<T>(T asset) where T : UnityEngine.Object
        {
            if (asset != null && !Tracked.Contains(asset)) Tracked.Add(asset);
            return asset;
        }

        /// <summary>
        /// Sets where the player stands and where the game's reset puts them, and moves the player there. TubeKit looks
        /// for the ground below the point (from 3 meters above it, down to 20 meters), and places the player again when
        /// the build ends, so ground made after this call counts.
        /// </summary>
        /// <remarks>
        /// Ground counts only on a layer the player walks on, such as the game's Environment layer (3). The player falls
        /// through a collider on Unity's Default layer. When the build ends with no such ground below the spawn point (or
        /// below the player, when the level set none), the build fails with that reason and the player goes back to the
        /// Hub.
        /// </remarks>
        /// <param name="position">A point on the ground.</param>
        /// <param name="rotation">The way the player faces. Only its turn about the vertical counts.</param>
        public void SetSpawn(Vector3 position, Quaternion rotation) => Builder?.SetSpawn(position, rotation);

        /// <summary>
        /// Ends the build with a reason, after the current step. The player goes back to the Hub, and one error line names
        /// the step. Does nothing once the level is built.
        /// </summary>
        /// <param name="step">The step that failed, such as "reading the cache".</param>
        /// <param name="reason">Why.</param>
        public void Fail(string step, string reason)
        {
            if (!Building || FailStep != null) return;
            FailStep = string.IsNullOrEmpty(step) ? "the Build routine" : step;
            FailText = string.IsNullOrEmpty(reason) ? "no reason given" : reason;
        }

        internal void StartSlice() => slice.Restart();
        internal void StopSlice() => slice.Stop();
    }

    /// <summary>
    /// The levels of an item package's <c>levels.json</c>, added with <see cref="ModLevels.AddPackage"/>. A level made in
    /// TubeKit for Unity is one of these.
    /// </summary>
    public sealed class LevelPackage
    {
        internal readonly List<LevelHandle> LevelList = new List<LevelHandle>();
        internal readonly Dictionary<string, string> SkippedMap = new Dictionary<string, string>();

        internal LevelPackage(string folder, Feature status)
        {
            Folder = folder;
            Status = status;
        }

        /// <summary>The package's folder.</summary>
        public string Folder { get; }

        /// <summary>
        /// Available when <c>levels.json</c> was read. Otherwise the reason: the item package was not read, the file is
        /// missing, it needs a newer TubeKit, or a mistake in its top level.
        /// </summary>
        public Feature Status { get; }

        /// <summary>The level file format of <c>levels.json</c>, or 0 when it was not read.</summary>
        public int FormatVersion { get; internal set; }

        /// <summary>The levels added, in the file's order. Each one's own <see cref="LevelHandle.Status"/> says whether the Hub lists it.</summary>
        public IReadOnlyList<LevelHandle> Levels => LevelList.ToArray();

        /// <summary>The levels left out, each with the reason. The key is the level's ID, or <c>levels[N]</c> when it has no usable ID.</summary>
        public IReadOnlyDictionary<string, string> Skipped => new Dictionary<string, string>(SkippedMap);

        /// <summary>The level with this ID in the file, or null.</summary>
        /// <param name="id">The level's ID, as <see cref="LevelDefinition.Id"/>.</param>
        /// <returns>The level, or null when the file has none of that ID or left it out.</returns>
        public LevelHandle Level(string id)
        {
            foreach (var l in LevelList) if (l.Definition.Id == id) return l;
            return null;
        }
    }

    /// <summary>The placeholder tile in the Hub's sandbox panel while a mod prepares its levels.</summary>
    /// <remarks>
    /// It is the panel's own grid item, with a black picture and the text on it, last in the grid. It is not a level:
    /// nothing is listed, saved, or selectable. Every sandbox panel gets one, also panels the game builds later.
    /// </remarks>
    public sealed class PreparingTile
    {
        internal readonly Backend.LevelTileState State = new Backend.LevelTileState();
        /// <summary>the tile's copy in each panel, by the panel's instance ID</summary>
        internal readonly Dictionary<int, GameObject> Copies = new Dictionary<int, GameObject>();
        internal readonly TubeMod Mod;

        internal PreparingTile(TubeMod mod, string text)
        {
            Mod = mod;
            Text = text;
        }

        /// <summary>The tile's text.</summary>
        public string Text { get; }

        /// <summary>True until <see cref="Remove"/>.</summary>
        public bool IsShown => State.IsShown;

        /// <summary>
        /// Takes the tile out of every panel, at once. A mod's levels added in the same frame take its place. Call it on
        /// the main thread. From another thread, the tile goes at the next frame. A second call does nothing.
        /// </summary>
        public void Remove() => Backend.PreparingTiles.Remove(this);
    }
}
