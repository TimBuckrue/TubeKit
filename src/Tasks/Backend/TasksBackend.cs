// The game side of ModTasks: the mod's log, the main-thread host, the guard, RETUBED's Python, and the placeholder tile
// (through the Levels module's public ShowPreparingTile), handed to a TaskRunner.
using System;
using System.IO;
using System.Text;

namespace TubeKit.Backend
{
    internal static class TasksBackend
    {
        internal static string CachePath(TubeMod mod, string name, CacheOptions options)
        {
            var o = options?.FolderOverride?.Trim().Trim('"');
            if (!string.IsNullOrEmpty(o))
            {
                try { return Path.GetFullPath(o); }
                catch (Exception e)
                {
                    mod.Log.WarningOnce("tasks-override:" + o, $"The cache folder {o} is not a usable path ({e.Message.TrimEnd('.')}). The mod's own cache folder is used.");
                }
            }
            if (string.IsNullOrEmpty(name)) return mod.Paths.CacheFolder;
            return Path.Combine(BepInEx.Paths.CachePath, name);
        }

        internal static void Start(TubeMod mod, TubeTask task)
        {
            var d = task.Definition;
            string name = string.IsNullOrEmpty(d.Name) ? "Working" : d.Name;
            string refuse = null;
            if (!TubeFeatures.Tasks.IsAvailable) refuse = $"{name} cannot start because TubeKit's Tasks module is unavailable ({TubeFeatures.Tasks.Reason.TrimEnd('.')}).";
            else if (mod.Status.State == FeatureState.Off) refuse = $"{name} does not start because {mod.Name} is off.";
            else if (d.Work == null && d.Python == null) refuse = $"{name} has no work to do. This is a fault in the mod.";
            else if (TubeGame.IsQuitting) refuse = $"{name} does not start because the game is closing.";
            if (refuse != null)
            {
                mod.Log.Error(refuse);
                task.FailReason = refuse;
                task.State = TaskState.Failed;
                Host.Post(() =>
                {
                    if (d.OnFailed != null) Safe.Run(mod.Log, name + ": OnFailed", () => d.OnFailed(task));
                    Safe.Run(mod.Log, name + ": a Finished handler", task.RaiseFinished);
                });
                return;
            }
            if (d.Work != null && d.Python != null)
                mod.Log.Debug($"{name} has both C# work and a Python script. The script runs.");

            var info = TubeGame.Info;
            string expected = info.RetubedFolder != null ? Path.Combine(Path.Combine(Path.Combine(info.RetubedFolder, "app"), "python"), "python.exe") : null;
            var env = new TaskEnv
            {
                Info = mod.Log.Info,
                Warning = mod.Log.Warning,
                Error = mod.Log.Error,
                Debug = mod.Log.Debug,
                Post = Host.Post,
                Guard = (what, a) => Safe.Run(mod.Log, what, a),
                Python = info.PythonPath,
                PythonMissing = expected != null
                    ? $"{name} needs the Python that comes with RETUBED, and it is not at {expected}. Update RETUBED."
                    : $"{name} needs the Python that comes with RETUBED, and the game does not run under RETUBED.",
                Runner = TasksBoot.RunnerPath,
                PluginFolder = mod.Paths.PluginFolder,
                LogFile = Path.Combine(BepInEx.Paths.CachePath, mod.Paths.FolderName + "." + FileName(name) + ".task_log.txt"),
            };
            var runner = new TaskRunner(task, env);
            task.Runner = runner;
            if (d.Cache != null)
            {
                d.Cache.InfoLine = mod.Log.Info;
                d.Cache.WarningLine = mod.Log.Warning;
            }

            Action begin = () =>
            {
                PreparingTile tile = null;
                if (d.HubTileText != null)
                    tile = Safe.Run(mod.Log, name + ": showing its tile", () => mod.Levels.ShowPreparingTile(d.HubTileText), null);
                env.Finishing = () => tile?.Remove();
                runner.Begin();
            };
            Host.Post(begin);
        }

        static string FileName(string s)
        {
            var sb = new StringBuilder();
            foreach (char c in s)
                sb.Append(char.IsLetterOrDigit(c) || c == '-' || c == '_' ? c : '_');
            var r = sb.ToString().Trim('_');
            return r.Length == 0 ? "task" : (r.Length > 60 ? r.Substring(0, 60) : r);
        }
    }
}
