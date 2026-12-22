// For other modules' backends: SelfTestRun.LoadLevel waits until no blocker names a reason. The Levels module adds one
// that says "the level is still being built" until its mod level is built, so a suite starts its checks on a level
// that is there. Nothing here runs unless a self-test was asked for.
using System;
using System.Collections.Generic;

namespace TubeKit.Backend
{
    internal static class SelfTestHooks
    {
        static readonly List<Func<string, string>> blockers = new List<Func<string, string>>();

        /// <summary>adds a blocker: given the level's content ID, it returns null when ready, else why not</summary>
        internal static void AddLevelBlocker(Func<string, string> blocker)
        {
            if (blocker == null) return;
            lock (blockers) blockers.Add(blocker);
        }

        static readonly List<Func<string, string>> failures = new List<Func<string, string>>();

        /// <summary>
        /// adds a failure check: given the level's content ID, it returns null, or the reason the level will never load.
        /// LoadLevel calls each one every frame while it waits, and ends at once on a reason. The Levels module finds this
        /// method by reflection, by this exact name and signature
        /// </summary>
        internal static void AddLevelFailure(Func<string, string> failure)
        {
            if (failure == null) return;
            lock (failures) failures.Add(failure);
        }

        /// <summary>the first reason a level will never load, or null. A check that throws names nothing</summary>
        internal static string Failure(string contentId)
        {
            Func<string, string>[] list;
            lock (failures) list = failures.ToArray();
            foreach (var f in list)
            {
                string why;
                try { why = f(contentId); }
                catch (Exception) { why = null; }
                if (!string.IsNullOrEmpty(why)) return why;
            }
            return null;
        }

        /// <summary>the first reason a level is not ready, or null</summary>
        internal static string Blocker(string contentId)
        {
            Func<string, string>[] list;
            lock (blockers) list = blockers.ToArray();
            foreach (var b in list)
            {
                string why;
                try { why = b(contentId); }
                catch (Exception e) { why = "a readiness check failed (" + e.GetType().Name + ")"; }
                if (why != null) return why;
            }
            return null;
        }
    }
}
