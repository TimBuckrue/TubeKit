// The main-thread host: one MonoBehaviour on TubeKit's own plugin object. It runs work posted from other threads, runs
// coroutines for mods, and raises TubeGame.Quitting. Everything a mod hands to TubeKit runs inside a guard (Safe), so
// no exception from a mod reaches the game.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading;
using UnityEngine;

namespace TubeKit.Backend
{
    internal sealed class Host : MonoBehaviour
    {
        static readonly object gate = new object();
        static readonly Queue<Action> queue = new Queue<Action>();
        static int mainThreadId = -1;
        internal static Host Instance;
        internal static volatile bool Quitting;

        internal static bool IsMainThread => mainThreadId >= 0 && Thread.CurrentThread.ManagedThreadId == mainThreadId;

        /// <summary>called once, on the main thread, from Kit.Start</summary>
        internal static void Attach(GameObject on)
        {
            if (Instance != null) return;
            mainThreadId = Thread.CurrentThread.ManagedThreadId;
            Instance = on.GetComponent<Host>() ?? on.AddComponent<Host>();
        }

        /// <summary>runs the action on the main thread at the next frame (any thread may call this)</summary>
        internal static void Post(Action action)
        {
            if (action == null) return;
            lock (gate) queue.Enqueue(action);
        }

        /// <summary>starts a coroutine on the host. Null when there is no host yet: the routine then starts at the next frame</summary>
        internal static Coroutine Run(IEnumerator routine)
        {
            if (routine == null) return null;
            if (Instance == null)
            {
                KitLog.Warning("a coroutine was started before TubeKit's host existed. It starts at the next frame.");
                Post(() => Run(routine));
                return null;
            }
            return Instance.StartCoroutine(routine);
        }

        void Update()
        {
            int n;
            lock (gate) n = queue.Count;
            // only what was queued before this frame: work that posts more work runs at the next frame
            for (int i = 0; i < n; i++)
            {
                Action a;
                lock (gate)
                {
                    if (queue.Count == 0) break;
                    a = queue.Dequeue();
                }
                try { a(); }
                catch (Exception e) { KitLog.Warning("posted work failed: " + e.GetType().Name + ": " + e.Message); }
            }
        }

        void OnApplicationQuit()
        {
            if (Quitting) return;
            Quitting = true;
            Lifecycle.RaiseQuitting();
        }
    }
}
