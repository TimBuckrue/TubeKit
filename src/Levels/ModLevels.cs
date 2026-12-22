using System.Collections.Generic;
using TubeKit.Backend;

namespace TubeKit
{
    /// <summary>A mod's sandbox levels in the Hub's panel. Reach it as <c>mod.Levels</c>.</summary>
    /// <remarks>
    /// <para>
    /// A level is a game scene (<see cref="LevelDefinition.BaseScene"/>) that the mod's <see cref="LevelDefinition.Build"/>
    /// routine changes into the level, while the view is black. The level has its own content ID and scene ID, so the
    /// panel lists it beside the game's levels and vault scenes saved in it stay apart from the base scene's.
    /// </para>
    /// <para>
    /// Add levels at any time. TubeKit lists them when the game's content system is up and after every time it
    /// initializes, and adds them to a panel that is already open.
    /// </para>
    /// <para>
    /// When the player leaves the level, <see cref="LevelDefinition.OnLeaving"/> runs and the level's part is switched
    /// off. The next scene brings its own lighting. A few frames after it has loaded, every asset the build tracked
    /// (<see cref="LevelBuildContext.Track{T}"/>) is destroyed.
    /// </para>
    /// </remarks>
    /// <example>
    /// <code>
    /// mod.Levels.Add(new LevelDefinition
    /// {
    ///     Id = "Quarry",
    ///     Name = "Quarry",
    ///     Description = "An open pit with steel targets.",
    ///     ThumbnailFile = "quarry.png",
    ///     Build = BuildQuarry,
    /// });
    ///
    /// IEnumerator BuildQuarry(LevelBuildContext ctx)
    /// {
    ///     var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
    ///     floor.transform.SetParent(ctx.Root, false);
    ///     floor.transform.localScale = new Vector3(40f, 1f, 40f);
    ///     floor.transform.position = new Vector3(0f, -0.5f, 0f);
    ///     yield return null;
    ///     ctx.SetSpawn(Vector3.zero, Quaternion.identity);
    /// }
    /// </code>
    /// </example>
    public sealed class ModLevels
    {
        readonly TubeMod mod;
        readonly List<LevelHandle> levels = new List<LevelHandle>();

        internal ModLevels(TubeMod mod) { this.mod = mod; }

        /// <summary>The mod this belongs to.</summary>
        public TubeMod Mod => mod;

        /// <summary>The levels added so far.</summary>
        public IReadOnlyList<LevelHandle> All
        {
            get { lock (levels) return levels.ToArray(); }
        }

        /// <summary>The mod's level the player is in, or null.</summary>
        public LevelHandle Current
        {
            get
            {
                lock (levels)
                    foreach (var l in levels)
                        if (l.IsCurrent) return l;
                return null;
            }
        }

        /// <summary>
        /// Adds a level. Adding one with an ID already used by this mod returns that level. Any thread may call this: from
        /// another thread, the level is listed at the next frame.
        /// </summary>
        /// <remarks>
        /// A definition that is incomplete, or whose content ID or scene ID another level holds, is not listed: its
        /// <see cref="LevelHandle.Status"/> is <see cref="FeatureState.Unavailable"/> with the reason, and one error line
        /// in the mod's log says it. TubeKit reads the definition's content ID and scene ID once, here. Name, description,
        /// and picture are read again each time the level is listed.
        /// </remarks>
        /// <param name="definition">The level. <see cref="LevelDefinition.Id"/>, <see cref="LevelDefinition.Name"/>, and <see cref="LevelDefinition.Build"/> are required.</param>
        /// <returns>The level. Never null.</returns>
        public LevelHandle Add(LevelDefinition definition)
        {
            definition = definition ?? new LevelDefinition();
            LevelHandle level;
            lock (levels)
            {
                foreach (var l in levels)
                    if (l.Definition.Id == definition.Id) return l;
                string id = string.IsNullOrEmpty(definition.ContentId) ? mod.ContentId("Scene", definition.Id ?? "") : definition.ContentId;
                string guid = string.IsNullOrEmpty(definition.SceneGuid) ? LevelRules.MakeSceneGuid(id) : definition.SceneGuid.ToLowerInvariant();
                var status = new Feature("level " + (definition.Name ?? definition.Id), FeatureState.Waiting, "the game's content system is not up yet");
                level = new LevelHandle(this, definition, id, guid, status);
                levels.Add(level);
            }
            LevelSystem.Add(mod, level);
            return level;
        }

        /// <summary>
        /// Adds the levels of an item package: its <c>levels.json</c>, as TubeKit for Unity exports a level made in the
        /// editor. Each level goes through <see cref="Add"/> with a build routine of TubeKit's own, so it is listed,
        /// loaded, and left as any level is. Call it on the main thread, after <see cref="ModItems.LoadPackage"/>.
        /// </summary>
        /// <remarks>
        /// <para>
        /// The routine draws the level's nodes with the package's meshes and materials on the game's standard shader,
        /// puts every node on the layer the player walks on, gives each collider its surface, and sets the level's sun,
        /// sky, ambient light, and fog. It places the player at the level's start and the VendO at the level's VendO
        /// place, and widens the area where bullets fly to the level's size. When the player leaves, the sky and that
        /// area go back, and every mesh, texture, and material the level made is destroyed with the level.
        /// </para>
        /// <para>
        /// A file the reader cannot use makes the result unavailable with the reason and one error line. A level with a
        /// mistake is left out with one warning line, in <see cref="LevelPackage.Skipped"/>. See docs\LEVEL_PACKAGE.md.
        /// </para>
        /// </remarks>
        /// <example>
        /// <code>
        /// var items = mod.Items.LoadPackage("items");
        /// var levels = mod.Levels.AddPackage(items);
        /// if (!levels.Status.IsAvailable) mod.Log.Error("No levels: " + levels.Status.Reason);
        /// </code>
        /// </example>
        /// <param name="package">The item package, with <c>levels.json</c> beside its <c>items.json</c>.</param>
        /// <returns>The levels read. Never null.</returns>
        public LevelPackage AddPackage(ItemPackage package)
        {
            return Safe.Run(mod.Log, "adding the levels of a package", () => LevelPackages.Add(mod, this, package),
                            null) ?? LevelPackages.Unavailable(mod, package, "the levels could not be added. See the log");
        }

        /// <summary>
        /// Shows one placeholder tile in the Hub's sandbox panel, last in its grid, in the panel's own style, until
        /// <see cref="PreparingTile.Remove"/>. It cannot be selected. Every panel the game builds meanwhile gets one too.
        /// Use it while the mod prepares its levels in the background. Any thread may call this.
        /// </summary>
        /// <param name="text">The text on the tile, such as "My Mod building,\nplease wait...". Two short lines fit.</param>
        /// <returns>The tile. Never null.</returns>
        public PreparingTile ShowPreparingTile(string text)
        {
            var tile = new PreparingTile(mod, text ?? "");
            PreparingTiles.Show(tile);
            return tile;
        }
    }
}
