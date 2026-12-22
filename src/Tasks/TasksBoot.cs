// The Tasks module's start, called once from Kit.Start: where RETUBED's Python and TubeKit's python\tk_run.py are, and
// the hook that stops every task and child process when the game quits. TubeFeatures.Tasks is available without Python
// too: only Python runs then fail, with the reason.
using System;
using System.IO;

namespace TubeKit.Backend
{
    internal static class TasksBoot
    {
        /// <summary>TubeKit's python\tk_run.py, beside TubeKit.dll</summary>
        internal static string RunnerPath;

        internal static void Boot()
        {
            string dir = null;
            try { dir = Path.GetDirectoryName(typeof(TasksBoot).Assembly.Location); } catch (Exception) { }
            if (string.IsNullOrEmpty(dir)) dir = Path.Combine(BepInEx.Paths.PluginPath, "H3VR2-TubeKit");
            RunnerPath = Path.Combine(Path.Combine(dir, "python"), "tk_run.py");
            Lifecycle.Quitting += TaskRunner.CancelAll;
            try { AppDomain.CurrentDomain.ProcessExit += (s, e) => TaskRunner.CancelAll(); } catch (Exception) { }
            var info = TubeGame.Info;
            KitLog.Detail("tasks: Python " + (info.PythonPath ?? "not found") + ", runner " + RunnerPath + (File.Exists(RunnerPath) ? "" : " (missing)"));
            TubeFeatures.Tasks.SetAvailable();
        }
    }
}
