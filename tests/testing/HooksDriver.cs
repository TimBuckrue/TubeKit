// Drives the self-test's hooks for other modules (src\Testing\Backend\SelfTestHooks.cs) outside the game, and prints
// one line per finding for tests\testing\test_hooks.py.
using System;
using System.Reflection;
using TubeKit.Backend;

static class HooksDriver
{
    static int Main()
    {
        // the Levels module finds the failure hook by reflection, by this exact name and signature
        var t = typeof(SelfTestHooks);
        var m = t.GetMethod("AddLevelFailure", BindingFlags.Static | BindingFlags.NonPublic, null,
                            new[] { typeof(Func<string, string>) }, null);
        Console.WriteLine("reflection " + (m != null && m.IsAssembly && m.ReturnType == typeof(void)));
        Console.WriteLine("none " + (SelfTestHooks.Failure("extref://a/Level/x") == null));
        m.Invoke(null, new object[] { (Func<string, string>)(id => throw new InvalidOperationException("a broken check")) });
        m.Invoke(null, new object[] { (Func<string, string>)(id => id.EndsWith("/broken") ? "its files are missing" : null) });
        SelfTestHooks.AddLevelFailure(id => id.EndsWith("/other") ? "" : null);
        SelfTestHooks.AddLevelFailure(null);
        Console.WriteLine("fine " + (SelfTestHooks.Failure("extref://a/Level/fine") == null));
        Console.WriteLine("broken " + SelfTestHooks.Failure("extref://a/Level/broken"));
        Console.WriteLine("empty " + (SelfTestHooks.Failure("extref://a/Level/other") == null));
        SelfTestHooks.AddLevelBlocker(id => id.EndsWith("/slow") ? "still building" : null);
        Console.WriteLine("blocker " + SelfTestHooks.Blocker("extref://a/Level/slow"));
        Console.WriteLine("ready " + (SelfTestHooks.Blocker("extref://a/Level/fine") == null));
        return 0;
    }
}
