// Drives the self-test's results writer (src\Testing\Backend\SelfTestSession.cs) outside the game, on RETUBED's .NET,
// so the offline test can read what it writes with the runner's reader. Usage: SessionDriver <out folder>
using System;
using System.IO;
using TubeKit.Backend;

static class SessionDriver
{
    static int Main(string[] args)
    {
        string outFolder = args[0];
        var s = new SelfTestSession("tester.mod:x", "main", outFolder, "1.0.0", "0.2.14", "v200596", "6000.3.3f1");
        s.Prepare();
        s.ModName = "Test \"Mod\"";
        s.ModVersion = "1.2.3";
        s.KnownSuites = new[] { "main", "other" };
        s.SetStage("first stage", 60);
        s.Line(s.AddCheck("a passing check", true, "value 1"));
        s.Line(s.AddCheck("a failing check", false, "line one\nline two, a tab\there, a quote \" and a backslash \\, " +
                                                     (char)0x2028 + " and " + (char)0x2029 + " and " + (char)0xE9));
        s.SetStage("second stage", 30);
        s.AddPicture("view", "main_view.png", 123.456);
        s.FocusUnpauses = 2;
        s.Line(s.AddCheck("a third check", true, ""));
        s.Write();
        File.Copy(s.JsonPath, Path.Combine(outFolder, "running.json"), true);
        bool first = s.MarkEnd(1, SelfTestSession.EndFinished, "1 check(s) failed");
        bool second = s.MarkEnd(3, SelfTestSession.EndStageTimeout, "late");
        string after = s.AddCheck("after the end", true, "");
        s.Write();
        Console.WriteLine(first + " " + second + " " + (after == null) + " " + File.Exists(s.JsonPath + ".tmp"));
        return 0;
    }
}
