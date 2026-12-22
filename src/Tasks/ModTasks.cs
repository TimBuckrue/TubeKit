using System.Collections.Generic;
using TubeKit.Backend;

namespace TubeKit
{
    /// <summary>
    /// Long work in the background with progress the player can follow: first-start conversions, anything slow. Reach it
    /// as <c>mod.Tasks</c>.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A task's progress goes to the mod's log and so to BepInEx's console: one line at most every 2 seconds and at least
    /// every 10, "Converting the levels: reading textures, 42%, 1 min 05 s". It can also show a placeholder tile in the
    /// Hub's sandbox panel. A failure is one error line that says what to do, and the game goes on.
    /// </para>
    /// <para>
    /// The pattern for first-start work: check the cache in <c>Awake</c>. When it is good, turn the mod's features on at
    /// once. When not, start a task, and turn them on in its <see cref="TaskDefinition.OnSucceeded"/>. Every TubeKit
    /// registration may happen then: TubeKit applies it in the same session.
    /// </para>
    /// <code>
    /// var cache = mod.Tasks.Cache(null, new CacheOptions { Format = 1, MinProducer = "1.0.0" });
    /// if (cache.IsGood) TurnOn();
    /// else mod.Tasks.Start(new TaskDefinition
    /// {
    ///     Name = "Converting the levels",
    ///     Python = new PythonRun { Script = "tools\\convert.py" },
    ///     Cache = cache,
    ///     HubTileText = "My Mod building,\nplease wait...",
    ///     OnSucceeded = t => TurnOn(),
    /// });
    /// </code>
    /// <para>
    /// Call <see cref="Start"/> and <see cref="Cache"/> on the main thread. A task never blocks the main thread. When the
    /// game quits in the middle, the work stops, nothing half-written is ever taken as the cache, and the next start does
    /// the work again.
    /// </para>
    /// </remarks>
    public sealed class ModTasks
    {
        readonly TubeMod mod;
        readonly List<TubeTask> tasks = new List<TubeTask>();

        internal ModTasks(TubeMod mod) { this.mod = mod; }

        /// <summary>The mod this belongs to.</summary>
        public TubeMod Mod => mod;

        /// <summary>The tasks started so far, in the order they were started.</summary>
        public IReadOnlyList<TubeTask> All
        {
            get { lock (tasks) return tasks.ToArray(); }
        }

        /// <summary>
        /// Starts a task. Its work begins at the next frame, on a thread of its own. A task that cannot start (no work, the
        /// mod is off, the module is unavailable) is returned failed, with its error line written and
        /// <see cref="TaskDefinition.OnFailed"/> run at the next frame.
        /// </summary>
        /// <param name="definition">The task.</param>
        /// <returns>The task. Never null.</returns>
        public TubeTask Start(TaskDefinition definition)
        {
            var task = new TubeTask(definition ?? new TaskDefinition());
            lock (tasks) tasks.Add(task);
            TasksBackend.Start(mod, task);
            return task;
        }

        /// <summary>
        /// A cache folder of the mod. Null for <paramref name="name"/> means <see cref="ModPaths.CacheFolder"/> itself. A
        /// name means a folder of that name beside it in BepInEx's cache. <see cref="CacheOptions.FolderOverride"/> wins
        /// over both. Nothing is created until a task writes it.
        /// </summary>
        /// <param name="name">The folder's name, or null.</param>
        /// <param name="options">Format, producer, and override. Null means the defaults.</param>
        /// <returns>The cache folder. Never null. Nothing is created on disk until a task fills it.</returns>
        public CacheFolder Cache(string name = null, CacheOptions options = null)
        {
            var c = new CacheFolder(TasksBackend.CachePath(mod, name, options), options ?? new CacheOptions());
            c.InfoLine = mod.Log.Info;
            c.WarningLine = mod.Log.Warning;
            return c;
        }
    }
}
