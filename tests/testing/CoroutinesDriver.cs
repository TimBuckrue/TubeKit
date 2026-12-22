// Drives the self-test's coroutine stepper (src\Testing\Backend\SelfTestCoroutines.cs) outside the game, as the runner
// and SelfTestRun.Guard use it, and prints one line per case for tests\testing\test_coroutines.py. Each line is the
// order of what happened: a step, a finally block, a failure handed to the runner.
using System;
using System.Collections;
using System.Collections.Generic;
using TubeKit.Backend;

static class CoroutinesDriver
{
    static readonly List<string> seen = new List<string>();

    // a part that sets something, works for a few frames inside try, and puts it back in finally, as the generated gun
    // test's Pace and Unpace do
    static IEnumerator Paced(string name, IEnumerator inner)
    {
        seen.Add(name + " set");
        try { yield return inner; }
        finally { seen.Add(name + " back"); }
    }

    static IEnumerator Frames(string name, int n)
    {
        for (int i = 0; i < n; i++)
        {
            seen.Add(name + " " + i);
            yield return null;
        }
    }

    static IEnumerator Throws(string name)
    {
        seen.Add(name + " 0");
        yield return null;
        throw new InvalidOperationException("broken");
    }

    // a suite: a guarded part, then a line after it, as FireEverything does
    static IEnumerator Suite(Func<IEnumerator> part, Func<bool> ended)
    {
        yield return SelfTestCoroutines.Flatten(part(), e => seen.Add("part failed " + e.Message), ended);
        seen.Add("suite goes on");
    }

    static void Drive(IEnumerator e, int most)
    {
        for (int i = 0; i < most && e.MoveNext(); i++) { }
    }

    static void Case(string name, Action body)
    {
        seen.Clear();
        body();
        Console.WriteLine(name + ": " + string.Join(", ", seen));
    }

    static int Main()
    {
        // the part runs to its end: set, frames, back, and the suite goes on
        Case("end", () => Drive(SelfTestCoroutines.Flatten(Suite(() => Paced("pace", Frames("f", 2)), null),
                                                           e => seen.Add("suite failed"), null), 100));

        // a part that throws inside the try: its finally runs, the failure is handed on, and the suite goes on
        Case("throw", () => Drive(SelfTestCoroutines.Flatten(Suite(() => Paced("pace", Throws("t")), null),
                                                             e => seen.Add("suite failed"), null), 100));

        // the run times out mid-way: the suite's stepper stops, and the part's finally still runs
        bool ended = false;
        Case("timeout", () =>
        {
            var e = SelfTestCoroutines.Flatten(Suite(() => Paced("pace", Frames("f", 10)), () => ended),
                                               x => seen.Add("suite failed"), () => ended);
            Drive(e, 3);
            ended = true;
            Drive(e, 100);
        });

        // two levels of try and finally inside one part: the innermost is put back first
        Case("nested", () =>
        {
            bool stop = false;
            var e = SelfTestCoroutines.Flatten(Paced("outer", Paced("inner", Frames("f", 10))), null, () => stop);
            Drive(e, 2);
            stop = true;
            Drive(e, 100);
        });

        // the one stepping it disposes it (as a parent stepper does): the finally blocks run
        Case("disposed", () =>
        {
            var e = SelfTestCoroutines.Flatten(Paced("pace", Frames("f", 10)), null, null);
            Drive(e, 2);
            ((IDisposable)e).Dispose();
        });
        return 0;
    }
}
