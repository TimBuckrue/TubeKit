// A script as a child process of the game: its command line, its output read on two threads, and stopping it. No Unity
// or BepInEx type, so tests\tasks\ runs the same code outside the game. Generalized from the original mod's Converter.
//
// The child is started without a window, at below-normal priority, and put in a Windows job object that ends it, and
// everything it started, when the game's process ends for any reason (a crash included). The script also watches the
// game's process itself (tk_run.py, --parent-pid), and TubeKit kills it on quitting. Under Wine or Proton the job object
// may not be available: the other two still apply.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace TubeKit.Backend
{
    internal sealed class ChildProcess : IDisposable
    {
        readonly Queue<string> lines = new Queue<string>();
        readonly List<Thread> readers = new List<Thread>();
        Process p;
        int exitCode = int.MinValue;
        static readonly List<ChildProcess> running = new List<ChildProcess>();

        /// <summary>
        /// RETUBED's Python runs tk_run.py isolated from the player's own Python setup: -E ignores PYTHON* variables, -s
        /// the user's site-packages, -B writes no .pyc files into the mod's folder, -u is unbuffered, -X utf8 writes UTF-8
        /// </summary>
        // module: a module to run as "-m module" instead of the script, or null
        // parentPid: add "--parent-pid N" (tk_run.py watches the game either way, through TUBEKIT_GAME_PID)
        internal static List<string> PythonArguments(string runner, string script, string module, IEnumerable<string> args, string outDir,
                                                     int gamePid, bool parentPid = true)
        {
            var a = new List<string> { "-E", "-s", "-B", "-u", "-X", "utf8", runner };
            if (!string.IsNullOrEmpty(module)) { a.Add("-m"); a.Add(module); }
            else a.Add(script);
            if (args != null)
                foreach (var x in args)
                    if (x != null) a.Add(x);
            if (!string.IsNullOrEmpty(outDir)) { a.Add("--out"); a.Add(outDir); }
            if (parentPid)
            {
                a.Add("--parent-pid");
                a.Add(gamePid.ToString());
            }
            return a;
        }

        /// <summary>a Windows command line that gives back exactly these arguments</summary>
        internal static string Quote(IList<string> args)
        {
            var parts = new List<string>();
            foreach (var a in args)
            {
                if (a.Length > 0 && a.IndexOfAny(new[] { ' ', '\t', '"' }) < 0) { parts.Add(a); continue; }
                var sb = new StringBuilder("\"");
                int slashes = 0;
                foreach (char c in a)
                {
                    if (c == '\\') { slashes++; continue; }
                    sb.Append('\\', c == '"' ? slashes * 2 + 1 : slashes);
                    slashes = 0;
                    sb.Append(c);
                }
                sb.Append('\\', slashes * 2).Append('"');   // backslashes before the closing quote are doubled
                parts.Add(sb.ToString());
            }
            return string.Join(" ", parts.ToArray());
        }

        /// <summary>starts it at below-normal priority with no window. Throws when it cannot start</summary>
        internal void Start(string exe, IList<string> args, string workingDir, IDictionary<string, string> env = null)
        {
            var psi = new ProcessStartInfo(exe, Quote(args))
            {
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true,
                RedirectStandardInput = false, WindowStyle = ProcessWindowStyle.Hidden,
                WorkingDirectory = workingDir ?? "",
                StandardOutputEncoding = new UTF8Encoding(false), StandardErrorEncoding = new UTF8Encoding(false),
            };
            if (env != null)
                foreach (var kv in env)
                    psi.EnvironmentVariables[kv.Key] = kv.Value;
            p = new Process { StartInfo = psi };
            p.Start();
            Job.Add(p);
            try { p.PriorityClass = ProcessPriorityClass.BelowNormal; } catch (Exception) { }
            lock (running) running.Add(this);
            Read(p.StandardOutput, "out");
            Read(p.StandardError, "err");
        }

        void Read(StreamReader r, string which)
        {
            var t = new Thread(() =>
            {
                try
                {
                    string s;
                    while ((s = r.ReadLine()) != null)
                        lock (lines) { if (lines.Count < 20000) lines.Enqueue(s); }
                }
                catch (Exception) { }
            }) { IsBackground = true, Name = "TubeKit child output (" + which + ")" };
            readers.Add(t);
            t.Start();
        }

        internal int Id { get { try { return p?.Id ?? 0; } catch (Exception) { return 0; } } }

        internal bool HasExited
        {
            get
            {
                try { return p == null || p.HasExited; }
                catch (Exception) { return true; }
            }
        }

        internal int ExitCode
        {
            get
            {
                if (exitCode != int.MinValue) return exitCode;
                try { exitCode = p.ExitCode; } catch (Exception) { exitCode = -1; }
                return exitCode;
            }
        }

        internal bool TryRead(out string line)
        {
            lock (lines)
            {
                line = lines.Count > 0 ? lines.Dequeue() : null;
                return line != null;
            }
        }

        /// <summary>after it exited: waits until both output streams are read to their end</summary>
        internal void WaitForOutput(int milliseconds = 5000)
        {
            try { p?.WaitForExit(milliseconds); } catch (Exception) { }
            foreach (var t in readers) t.Join(2000);
        }

        /// <summary>ends it and what it started. Safe to call twice and from any thread</summary>
        internal void Kill()
        {
            try { if (p == null || p.HasExited) return; }
            catch (Exception) { return; }
            // .NET's Kill(true) ends the whole tree. Mono may lack it or not implement it: then taskkill does
            try
            {
                var tree = typeof(Process).GetMethod("Kill", new[] { typeof(bool) });
                if (tree != null)
                {
                    tree.Invoke(p, new object[] { true });
                    return;
                }
            }
            catch (Exception) { }
            try { if (Environment.OSVersion.Platform == PlatformID.Win32NT) TaskKillTree(p.Id); } catch (Exception) { }
            try { if (!p.HasExited) p.Kill(); } catch (Exception) { }
        }

        static void TaskKillTree(int pid)
        {
            try
            {
                var psi = new ProcessStartInfo("taskkill", "/T /F /PID " + pid) { UseShellExecute = false, CreateNoWindow = true };
                using (var k = Process.Start(psi)) k?.WaitForExit(3000);
            }
            catch (Exception) { }
        }

        /// <summary>kills every child this process started that still runs (the game is quitting)</summary>
        internal static void KillAll()
        {
            ChildProcess[] all;
            lock (running) all = running.ToArray();
            foreach (var c in all) c.Kill();
        }

        public void Dispose()
        {
            lock (running) running.Remove(this);
            try { p?.Dispose(); } catch (Exception) { }
        }

        /// <summary>one job object for the game's children: closed by the system when the game ends, which ends them</summary>
        static class Job
        {
            static IntPtr handle;
            static bool tried;

            internal static void Add(Process child)
            {
                try
                {
                    if (Environment.OSVersion.Platform != PlatformID.Win32NT) return;
                    lock (typeof(Job))
                    {
                        if (!tried)
                        {
                            tried = true;
                            handle = Create();
                        }
                    }
                    if (handle != IntPtr.Zero) AssignProcessToJobObject(handle, child.Handle);
                }
                catch (Exception) { }
            }

            static IntPtr Create()
            {
                var h = CreateJobObject(IntPtr.Zero, null);
                if (h == IntPtr.Zero) return IntPtr.Zero;
                var info = new JOBOBJECT_EXTENDED_LIMIT_INFORMATION();
                info.BasicLimitInformation.LimitFlags = 0x2000;   // JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE
                int size = Marshal.SizeOf(typeof(JOBOBJECT_EXTENDED_LIMIT_INFORMATION));
                var ptr = Marshal.AllocHGlobal(size);
                try
                {
                    Marshal.StructureToPtr(info, ptr, false);
                    if (!SetInformationJobObject(h, 9, ptr, (uint)size))   // JobObjectExtendedLimitInformation
                    {
                        CloseHandle(h);
                        return IntPtr.Zero;
                    }
                }
                finally { Marshal.FreeHGlobal(ptr); }
                return h;
            }

            [StructLayout(LayoutKind.Sequential)]
            struct JOBOBJECT_BASIC_LIMIT_INFORMATION
            {
                public long PerProcessUserTimeLimit;
                public long PerJobUserTimeLimit;
                public uint LimitFlags;
                public UIntPtr MinimumWorkingSetSize;
                public UIntPtr MaximumWorkingSetSize;
                public uint ActiveProcessLimit;
                public UIntPtr Affinity;
                public uint PriorityClass;
                public uint SchedulingClass;
            }

            [StructLayout(LayoutKind.Sequential)]
            struct IO_COUNTERS
            {
                public ulong ReadOperationCount, WriteOperationCount, OtherOperationCount, ReadTransferCount, WriteTransferCount, OtherTransferCount;
            }

            [StructLayout(LayoutKind.Sequential)]
            struct JOBOBJECT_EXTENDED_LIMIT_INFORMATION
            {
                public JOBOBJECT_BASIC_LIMIT_INFORMATION BasicLimitInformation;
                public IO_COUNTERS IoInfo;
                public UIntPtr ProcessMemoryLimit;
                public UIntPtr JobMemoryLimit;
                public UIntPtr PeakProcessMemoryUsed;
                public UIntPtr PeakJobMemoryUsed;
            }

            [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
            static extern IntPtr CreateJobObject(IntPtr attributes, string name);

            [DllImport("kernel32.dll")]
            static extern bool SetInformationJobObject(IntPtr job, int infoClass, IntPtr info, uint length);

            [DllImport("kernel32.dll")]
            static extern bool AssignProcessToJobObject(IntPtr job, IntPtr process);

            [DllImport("kernel32.dll")]
            static extern bool CloseHandle(IntPtr handle);
        }
    }
}
