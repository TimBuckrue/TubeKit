// The guard every call into mod code and every Harmony patch body goes through: an exception becomes one log line in
// the mod's own log source and never reaches the game.
using System;
using System.Collections;

namespace TubeKit.Backend
{
    internal static class Safe
    {
        /// <summary>runs the action. An exception is logged as one line ("what failed: Type: message") and swallowed</summary>
        internal static bool Run(ModLog log, string what, Action action)
        {
            if (action == null) return true;
            try { action(); return true; }
            catch (Exception e)
            {
                Report(log, what, e);
                return false;
            }
        }

        internal static T Run<T>(ModLog log, string what, Func<T> func, T fallback)
        {
            if (func == null) return fallback;
            try { return func(); }
            catch (Exception e)
            {
                Report(log, what, e);
                return fallback;
            }
        }

        /// <summary>steps a coroutine by hand so an exception in it ends only it, with one log line</summary>
        internal static IEnumerator Wrap(ModLog log, string what, IEnumerator inner, Action<Exception> failed = null)
        {
            while (true)
            {
                object cur;
                try
                {
                    if (!inner.MoveNext()) yield break;
                    cur = inner.Current;
                }
                catch (Exception e)
                {
                    Report(log, what, e);
                    if (failed != null) Run(log, what + " (its failure handler)", () => failed(e));
                    yield break;
                }
                yield return cur;
            }
        }

        internal static void Report(ModLog log, string what, Exception e)
        {
            var inner = e is System.Reflection.TargetInvocationException && e.InnerException != null ? e.InnerException : e;
            if (log != null) log.Exception(what, inner);
            else
            {
                KitLog.Error($"{what} failed: {inner.GetType().Name}: {inner.Message}");
                KitLog.Debug(inner.ToString());
            }
        }
    }
}
