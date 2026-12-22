using System;
using System.Collections.Generic;
using System.Threading;
using TubeKit.Backend;

namespace TubeKit
{
    /// <summary>Where a task stands.</summary>
    public enum TaskState
    {
        /// <summary>Waiting to start, or for its lock (another copy of the game holds the cache).</summary>
        Waiting,

        /// <summary>Working.</summary>
        Running,

        /// <summary>Finished and succeeded.</summary>
        Succeeded,

        /// <summary>Finished and failed. <see cref="TubeTask.FailReason"/> says why.</summary>
        Failed,

        /// <summary>Stopped because the game is closing. The next start does the work again.</summary>
        Stopped,
    }

    /// <summary>What a task's work reports through. Safe to use from any thread.</summary>
    public sealed class TaskProgress
    {
        internal TaskProgress(CancellationToken stop) { Stop = stop; }

        internal TaskRunner Runner;

        /// <summary>Set when the game is closing. Work should end soon after.</summary>
        public CancellationToken Stop { get; }

        /// <summary>
        /// The folder the work writes into: for a task with a <see cref="TaskDefinition.Cache"/>, the fresh, empty work
        /// folder TubeKit made beside the cache (<c>&lt;cache&gt;.new-&lt;process ID&gt;</c>), which becomes the cache when
        /// the work succeeded. Write <c>manifest.json</c> there last. After the commit it names the cache
        /// itself. Null for a task without a cache.
        /// </summary>
        public string Folder { get; internal set; }

        /// <summary>
        /// A stage begins: the percent at its start and end, and how long it usually takes. TubeKit moves the percent
        /// along that time on its own, and stops short of the end (at most 95% of the way) until the next stage.
        /// </summary>
        /// <param name="name">The stage's name for the player, such as "reading textures".</param>
        /// <param name="fromPercent">The percent at its start.</param>
        /// <param name="toPercent">The percent at its end.</param>
        /// <param name="usualSeconds">Its usual length on an average PC.</param>
        public void Stage(string name, double fromPercent, double toPercent, double usualSeconds) =>
            Runner?.OnStage(name, fromPercent, toPercent, usualSeconds);

        /// <summary>A step worth showing the player, as one log line. It goes to the task's log file too.</summary>
        /// <param name="text">The line.</param>
        public void Say(string text) => Runner?.OnSay(text, false);

        /// <summary>A warning for the player, as one log line. It goes to the task's log file too.</summary>
        /// <param name="text">The line.</param>
        public void Warn(string text) => Runner?.OnSay(text, true);

        /// <summary>
        /// Detail for the task's own log file only: <c>&lt;cache&gt;.task_log.txt</c>, or, for a task without a cache,
        /// <c>BepInEx\cache\&lt;FolderName&gt;.&lt;task name&gt;.task_log.txt</c>. The last 15 lines are kept in
        /// <see cref="TubeTask.Tail"/>.
        /// </summary>
        /// <param name="text">The line.</param>
        public void Detail(string text) => Runner?.OnDetail(text);
    }

    /// <summary>A background task. Fill it in and pass it to <see cref="ModTasks.Start"/>.</summary>
    public sealed class TaskDefinition
    {
        /// <summary>What the task does, for the player's progress lines, such as "Converting the levels".</summary>
        public string Name { get; set; } = "Working";

        /// <summary>
        /// The work, run on a worker thread. It must not touch Unity objects. Report through the
        /// <see cref="TaskProgress"/>, and end soon after <see cref="TaskProgress.Stop"/> is set. Throw to fail: the
        /// exception's message becomes the reason. Set this, or <see cref="Python"/>. With a <see cref="Cache"/>, the work
        /// writes into <see cref="TaskProgress.Folder"/>, a fresh folder TubeKit creates empty before the work starts, and
        /// it writes <c>manifest.json</c> there last.
        /// </summary>
        public Action<TaskProgress> Work { get; set; }

        /// <summary>A Python script to run on RETUBED's Python instead of <see cref="Work"/>.</summary>
        public PythonRun Python { get; set; }

        /// <summary>
        /// The cache the task fills. TubeKit takes its lock first (a second copy of the game waits, then uses the cache the
        /// first one made), gives the work a fresh folder, and on success puts it in the cache's place and checks it. The
        /// work must write a <c>manifest.json</c> that passes <see cref="CacheFolder.Check"/>, or the task fails. Null
        /// means the task writes no cache.
        /// </summary>
        public CacheFolder Cache { get; set; }

        /// <summary>
        /// Text for the placeholder tile in the Hub's sandbox panel while the task runs, such as "My Mod building,\nplease
        /// wait...". The tile goes in the frame the task ends. Null means no tile.
        /// </summary>
        public string HubTileText { get; set; }

        /// <summary>The least time between two progress lines, in seconds. Default 2. A line comes at least every 10 seconds.</summary>
        public double ProgressEvery { get; set; } = 2.0;

        /// <summary>
        /// Runs on the task's worker thread after the work succeeded: with a <see cref="Cache"/>, after the new cache took
        /// its place and passed its check, with the lock still held. It also runs when another copy of the game made the
        /// cache meanwhile. Read a large cache here, off the main thread, and keep what <see cref="OnSucceeded"/> needs. It
        /// must not touch Unity objects. Throw to fail the task: its error line says "its result could not be used" with
        /// the exception's message, <see cref="OnFailed"/> runs, and the cache stays in place. Null means nothing to do.
        /// </summary>
        public Action<TubeTask> AfterCommit { get; set; }

        /// <summary>
        /// Runs on the main thread when the task succeeded, after <see cref="AfterCommit"/> and before
        /// <see cref="TubeTask.Finished"/>.
        /// </summary>
        public Action<TubeTask> OnSucceeded { get; set; }

        /// <summary>
        /// Runs on the main thread when the task failed or stopped, after its error line was written. Leave the features
        /// that need the work off here. The game goes on.
        /// </summary>
        public Action<TubeTask> OnFailed { get; set; }
    }

    /// <summary>A task the mod started.</summary>
    public sealed class TubeTask
    {
        internal TubeTask(TaskDefinition definition) { Definition = definition; }

        internal TaskRunner Runner;

        /// <summary>What the mod asked for.</summary>
        public TaskDefinition Definition { get; }

        /// <summary>Where it stands.</summary>
        public TaskState State { get; internal set; } = TaskState.Waiting;

        /// <summary>The percent shown in the last progress line. 100 once it succeeded.</summary>
        public int Percent { get; internal set; }

        /// <summary>Why it failed or stopped, as one sentence for the player, or null.</summary>
        public string FailReason { get; internal set; }

        /// <summary>The seconds it took, once finished.</summary>
        public double Seconds { get; internal set; }

        /// <summary>The last lines of its detail output, kept for a failure report.</summary>
        public IReadOnlyList<string> Tail { get; internal set; } = new string[0];

        /// <summary>Raised on the main thread once, when it succeeded, failed, or stopped.</summary>
        public event Action<TubeTask> Finished;

        internal void RaiseFinished() => Finished?.Invoke(this);

        /// <summary>
        /// Waits on the main thread, in a coroutine, until the task finished and its callbacks ran.
        /// </summary>
        public System.Collections.IEnumerator Wait()
        {
            while (State == TaskState.Waiting || State == TaskState.Running) yield return null;
        }
    }

    /// <summary>
    /// A Python script run on RETUBED's own Python, isolated from any Python the player has. TubeKit's
    /// <c>tubekit_py</c> package is on its path.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The script prints lines that start with the <see cref="Tag"/> for the player, as the
    /// <c>tubekit_py.progress</c> module writes them: <c>say &lt;text&gt;</c>, <c>warn &lt;text&gt;</c>,
    /// <c>stage &lt;from&gt; &lt;to&gt; &lt;seconds&gt; &lt;name&gt;</c>, <c>fail &lt;reason&gt;</c>, and
    /// <c>done &lt;seconds&gt;</c>. Every other line goes to the task's log file only. The tag is also in the environment
    /// variable <c>TUBEKIT_TAG</c>.
    /// </para>
    /// <para>
    /// TubeKit starts <c>python.exe -E -s -B -u -X utf8 &lt;TubeKit&gt;\python\tk_run.py &lt;script&gt; &lt;arguments&gt;
    /// [--out &lt;folder&gt;] --parent-pid &lt;game&gt;</c> with no window, at below-normal priority, in the script's folder
    /// (or <c>tk_run.py -m &lt;module&gt; ...</c> in the mod's folder for a <see cref="Module"/>).
    /// The script ends when the game ends: <c>tk_run.py</c> watches the game's process, and TubeKit also stops it when the
    /// game quits.
    /// </para>
    /// </remarks>
    public sealed class PythonRun
    {
        /// <summary>The script, a path beside the DLL such as "tools\convert.py", or a full path. Set this, or <see cref="Module"/>.</summary>
        public string Script { get; set; }

        /// <summary>
        /// A module to run as <c>python -m</c> instead of a <see cref="Script"/>, such as "tubekit_py" for TubeKit's
        /// converter (<c>Arguments = { "convert", "recipe.json", "--progress", "--no-lock" }</c>). The mod's folder is the
        /// working folder and comes first on the path, then TubeKit's python folder, so a package beside the mod's DLL and
        /// TubeKit's <c>tubekit_py</c> are both found. Null means the script runs.
        /// </summary>
        public string Module { get; set; }

        /// <summary>
        /// The script's arguments. TubeKit adds <c>--out &lt;folder&gt;</c> for a task with a cache (the fresh folder to
        /// write), and <c>--parent-pid &lt;game&gt;</c> unless <see cref="PassParentPid"/> is false. A script that parses
        /// its arguments must accept both.
        /// </summary>
        public IList<string> Arguments { get; set; } = new List<string>();

        /// <summary>
        /// Whether TubeKit adds <c>--parent-pid &lt;game&gt;</c> to the arguments. Default true. Turn it off for a command
        /// that does not take it, such as <c>tubekit_py find-h3vr</c>. The run still ends with the game: <c>tk_run.py</c>
        /// watches the game's process through the environment variable <c>TUBEKIT_GAME_PID</c>.
        /// </summary>
        public bool PassParentPid { get; set; } = true;

        /// <summary>
        /// The converter's own log file in the work folder, such as "extract_log.txt", for a task with a cache. When the
        /// run fails, it is copied beside the cache as <c>&lt;cache&gt;.&lt;file name&gt;</c> before the work folder is
        /// deleted, and the error line names it. When the run succeeds, it stays in the new cache, and a copy an earlier
        /// failure left beside the cache is deleted. Null keeps nothing (TubeKit's own <c>&lt;cache&gt;.task_log.txt</c>
        /// has every line the script printed either way).
        /// </summary>
        public string KeepLog { get; set; }

        /// <summary>The prefix of progress lines. Default "@@TK ".</summary>
        public string Tag { get; set; } = "@@TK ";

        /// <summary>
        /// Sentences for the player by exit code, used when the script gave no <c>fail</c> line. 0 is success. Codes 2 and
        /// above are the script's own. Each is shown as it is, followed by where the log file is.
        /// </summary>
        public IDictionary<int, string> ExitMessages { get; set; } = new Dictionary<int, string>();
    }

    /// <summary>Options for a cache folder.</summary>
    public sealed class CacheOptions
    {
        /// <summary>
        /// The cache's format number. A cache of another format is made again. Raise it when the files' layout changes.
        /// </summary>
        public int Format { get; set; } = 1;

        /// <summary>
        /// The oldest producer version accepted, such as "2.11.1". A cache made by an older producer is made again. Null
        /// accepts any.
        /// </summary>
        public string MinProducer { get; set; }

        /// <summary>
        /// A folder to use instead of the mod's cache folder, such as one a player set in the config. Null or empty means
        /// <see cref="ModPaths.CacheFolder"/> or a named folder under BepInEx's cache.
        /// </summary>
        public string FolderOverride { get; set; }

        /// <summary>
        /// Names of files the mod writes into the cache at run time (such as drawn pictures), which the check skips whether
        /// they are present, missing, or of another size. Paths use "/". "*" matches within one folder name, so
        /// "vendo_*.png" matches only at the top. A name that ends in "/*" matches everything below that folder. Default
        /// "vendo_*.png" and "runtime/*".
        /// </summary>
        public IList<string> RunTimeFiles { get; set; } = new List<string> { "vendo_*.png", "runtime/*" };
    }

    /// <summary>
    /// A folder of data the mod can make again, checked by its manifest. It lives in BepInEx's cache folder and survives
    /// updates and removal of the mod.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A cache is good when its <c>manifest.json</c> says <c>"complete": true</c>, has the <see cref="CacheOptions.Format"/>
    /// as <c>"format"</c>, a producer version (<c>"extractor"</c>) no older than <see cref="CacheOptions.MinProducer"/>, and
    /// every file it lists in <c>"files"</c> (<c>{"path/name": {"size": N}}</c>) at its listed size. Write the manifest
    /// last. Its lock is a file held open beside it, <c>&lt;folder&gt;.lock</c>, which the system lets go when the game
    /// ends, so a crash never leaves it stuck.
    /// </para>
    /// <para>Every member reads or moves files only: any thread may call them.</para>
    /// </remarks>
    public sealed class CacheFolder
    {
        internal CacheFolder(string path, CacheOptions options)
        {
            Path = path;
            Options = options ?? new CacheOptions();
        }

        internal Action<string> InfoLine = _ => { }, WarningLine = _ => { };

        /// <summary>The cache folder's full path.</summary>
        public string Path { get; }

        /// <summary>The options it was made with.</summary>
        public CacheOptions Options { get; }

        /// <summary>Null when the cache is good, else why not as a short sentence, such as "the cache is incomplete".</summary>
        /// <returns>Null when the cache is good, else the reason.</returns>
        public string Check() => CacheStore.Check(Path, Options.Format, Options.MinProducer, Options.RunTimeFiles);

        /// <summary>True when <see cref="Check"/> returns null.</summary>
        public bool IsGood => Check() == null;

        /// <summary>
        /// True when the folder is missing, empty, or holds a manifest: one TubeKit may replace. A folder a player chose that
        /// holds other files is never replaced or deleted.
        /// </summary>
        public bool IsOurs => CacheStore.IsOurs(Path);

        /// <summary>
        /// Takes the lock, or returns null when another copy of the game (or another task of this one) holds it. Dispose the
        /// result to let go.
        /// </summary>
        /// <returns>The lock, or null when another holds it.</returns>
        public IDisposable TryLock() => CacheStore.TryLock(Path);

        /// <summary>
        /// Moves a cache from an older place (an earlier release's folder) here, when this folder is missing or empty and
        /// the old one is ours. One log line when it moved, and one warning when it could not.
        /// </summary>
        /// <param name="oldPath">The older folder.</param>
        /// <returns>True when it moved.</returns>
        public bool MoveFrom(string oldPath)
        {
            var r = CacheStore.MoveFrom(oldPath, Path, out var why);
            if (r == CacheStore.Moved.Moved)
                InfoLine($"Moved the cache from {oldPath} to {Path}, where updates of the mod keep it.");
            else if (r == CacheStore.Moved.Failed)
                WarningLine($"The cache in {oldPath} could not be moved to {Path} ({(why ?? "unknown reason").TrimEnd('.')}).");
            return r == CacheStore.Moved.Moved;
        }
    }
}
