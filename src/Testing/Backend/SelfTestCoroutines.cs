// How the self-test steps a suite's coroutines, free of Unity and the game so tests\testing\test_coroutines.py runs it
// offline. SelfTestRunner.Flatten and SelfTestRun.Guard go through it.
using System;
using System.Collections;
using System.Collections.Generic;

namespace TubeKit.Backend
{
    internal static class SelfTestCoroutines
    {
        /// <summary>
        /// steps a coroutine and the coroutines it yields, so an exception anywhere in them is handled here. After a
        /// nested coroutine ends, one frame passes, so a loop of empty coroutines cannot hold the game. When it stops
        /// early (stop says so, a coroutine throws, or the one stepping it disposes it), every coroutine still under way
        /// is disposed, the innermost first, so their finally blocks run as they would in plain code: a suite's
        /// "try { ... } finally { put it back }" around a yield puts it back after a time-out or a failure too
        /// </summary>
        internal static IEnumerator Flatten(IEnumerator root, Action<Exception> failed, Func<bool> stop)
        {
            var stack = new Stack<IEnumerator>();
            stack.Push(root);
            try
            {
                while (stack.Count > 0)
                {
                    if (stop != null && stop()) yield break;
                    var top = stack.Peek();
                    object cur;
                    try
                    {
                        if (!top.MoveNext())
                        {
                            stack.Pop();
                            if (stack.Count == 0) yield break;
                            cur = null;
                        }
                        else
                        {
                            cur = top.Current;
                            if (cur is IEnumerator nested && !ReferenceEquals(nested, top))
                            {
                                stack.Push(nested);
                                continue;
                            }
                        }
                    }
                    catch (Exception e)
                    {
                        // the one that threw has ended: its own finally blocks ran as the exception left it
                        stack.Pop();
                        try { failed?.Invoke(e); } catch (Exception) { }
                        yield break;
                    }
                    yield return cur;
                }
            }
            finally
            {
                while (stack.Count > 0)
                {
                    var e = stack.Pop();
                    try { (e as IDisposable)?.Dispose(); } catch (Exception) { }
                }
            }
        }
    }
}
