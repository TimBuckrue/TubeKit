// Drives the Unity-free part of SelfTestArms (src\Testing\ShotReport.cs, FeedReport.cs, src\Testing\Backend\ArmsMath.cs) outside the
// game, and prints one line per finding for tests\testing\test_arms.py.
using System;
using System.Collections.Generic;
using System.Globalization;
using TubeKit;
using TubeKit.Backend;

static class ArmsDriver
{
    static string F(float v) => v.ToString("F3", CultureInfo.InvariantCulture);

    static void Say(string what, object value) => Console.WriteLine(what + " " + (value is float f ? F(f) : Convert.ToString(value, CultureInfo.InvariantCulture)));

    static int Main()
    {
        // the rate: 60 over the mean gap between shots
        Say("rpm", ArmsMath.RoundsPerMinute(new List<float> { 10f, 10.077f, 10.154f, 10.231f }));
        Say("rpm-one", ArmsMath.RoundsPerMinute(new List<float> { 3f }));
        Say("rpm-none", ArmsMath.RoundsPerMinute(new List<float>()));
        Say("rpm-same", ArmsMath.RoundsPerMinute(new List<float> { 2f, 2f }));
        Say("mean", ArmsMath.Mean(new List<float> { 334f, 337f, 340f }));
        Say("mean-none", ArmsMath.Mean(new List<float>()));

        // the bolt's peak per shot: samples from its shot up to the next shot, before the first ignored, -1 skipped
        var peaks = ArmsMath.ShotPeaks(new List<float> { 1f, 2f, 3f },
                                       new List<float> { 0.5f, 1.01f, 1.02f, 1.5f, 2.01f, 2.02f, 2.5f, 3.5f },
                                       new List<float> { 0.95f, 0.5f, 0.99f, 0f, -1f, 0.97f, 0.81f, 0.6f });
        Say("peaks", string.Join(",", peaks.ConvertAll(F)));
        var gap = ArmsMath.ShotPeaks(new List<float> { 1f, 2f }, new List<float> { 2.5f }, new List<float> { 0.9f });
        Say("peaks-gap", string.Join(",", gap.ConvertAll(F)));

        Say("within", ArmsMath.Within(337f, 370.7f * 1.0f, 0.03f) + "," + ArmsMath.Within(337f, 346f, 0.03f) + "," + ArmsMath.Within(0f, 0f, 0.03f));

        // argument checks: null when fine
        Say("shots", (ArmsMath.ShotsArg(0) != null) + "," + (ArmsMath.ShotsArg(1) == null) + "," + (ArmsMath.ShotsArg(1000) == null) + "," + (ArmsMath.ShotsArg(1001) != null));
        Say("hold", (ArmsMath.HoldArg(0f) != null) + "," + (ArmsMath.HoldArg(float.NaN) != null) + "," + (ArmsMath.HoldArg(0.5f) == null) + "," + (ArmsMath.HoldArg(61f) != null));
        Say("limit", (ArmsMath.LimitArg(float.PositiveInfinity) != null) + "," + (ArmsMath.LimitArg(-1f) != null) + "," + (ArmsMath.LimitArg(5f) == null));
        Say("count", (ArmsMath.CountArg(-2) != null) + "," + (ArmsMath.CountArg(-1) == null) + "," + (ArmsMath.CountArg(0) == null));
        Say("round", (ArmsMath.RoundIdArg(" ") != null) + "," + (ArmsMath.RoundIdArg(null) != null) + "," + (ArmsMath.RoundIdArg("Round_9x19mm_FMJ_115gr") == null));
        Say("shots-text", ArmsMath.ShotsArg(0));

        // a semi-automatic report: everything measured
        var c = new ArmsCapture();
        // three firings that let a projectile out, then a hammer on an empty chamber: three shots, one dry
        var speeds = new[] { 336f, 337f, 338f };
        for (int i = 0; i < 3; i++) { c.BeginFire(1f + i); c.Speeds.Add(speeds[i]); c.EndFire(false); }
        c.BeginFire(4f);
        c.EndFire(false);
        c.DryPulls = 2;
        c.Cases = 3;
        foreach (var (t, p) in new[] { (1.01f, 0.92f), (1.02f, 1f), (2.01f, 0.98f), (3.01f, 1f), (3.6f, 0.81f) }) c.Sample(t, p);
        c.Sample(3.7f, -1f);
        var r = ArmsMath.Report(5, c, 14, true, 0.0004f, false, null);
        Say("report", $"{r.ShotsAsked} {r.ShotsFired} {r.MuzzleVelocities.Count} {F(r.MeanVelocity)} {r.CasesEjected} {r.RoundsLeft} {F(r.BoltPeakTravel)} {r.BoltPeaks.Count} {r.BoltHeldOpen} {F(r.RoundsPerMinute)} {r.Problem == null}");
        Say("report-text", r.ToString());

        // the drift: the farthest sample from the start
        var d = new ArmsCapture();
        d.Drift(0.002f); d.Drift(0.0005f); d.Drift(0.004f);
        Say("drift", d.MaxDrift);

        // an automatic report: the rate
        var a = new ArmsCapture();
        foreach (var t in new[] { 5f, 5.077f, 5.154f }) { a.BeginFire(t); a.Speeds.Add(900f); }
        var ra = ArmsMath.Report(0, a, 0, false, 0f, true, null);
        Say("auto", $"{ra.ShotsAsked} {ra.ShotsFired} {F(ra.RoundsPerMinute)} {F(ra.BoltPeakTravel)} {ra.MuzzleVelocities.Count}");
        Say("dry", $"{c.FireTimes.Count} {c.ShotTimes.Count} {c.DryFires} {r.DryPulls}");

        // without the velocity hook every firing counts as a shot
        var nh = new ArmsCapture();
        nh.BeginFire(1f); nh.EndFire(true);
        nh.BeginFire(2f); nh.EndFire(true);
        Say("count-all", $"{nh.ShotTimes.Count} {nh.DryFires}");

        // the hooks' table: not applied, unavailable, applied
        var table = new ArmsHookTable();
        Say("hook-unknown", table.Problem("Testing.Arms.Trigger"));
        table.Set("Testing.Arms.Trigger", null);
        table.Set("Testing.Arms.Velocity", "MissingMethodException: Ballistics.Spawn not found.");
        Say("hook-ok", (table.Problem("Testing.Arms.Trigger") == null) + "," + table.Ok("Testing.Arms.Trigger") + "," + table.Ok("Testing.Arms.Velocity") + "," + table.Known("Testing.Arms.Velocity"));
        Say("hook-missing", table.Problem("Testing.Arms.Trigger", "Testing.Arms.Velocity"));

        // a hook that is unavailable: the shots are still counted, the velocities are not, and the problem says why
        var nv = new ArmsCapture();
        nv.BeginFire(1f); nv.EndFire(true);
        nv.BeginFire(2f); nv.EndFire(true);
        var rn = ArmsMath.Report(2, nv, 15, false, 0f, false, new[] { "Muzzle velocities are not measured. " + table.Problem("Testing.Arms.Velocity") });
        Say("unavailable", $"{rn.ShotsFired} {rn.MuzzleVelocities.Count} {F(rn.MeanVelocity)}");
        Say("unavailable-text", rn.Problem);

        // a call that could not start: nothing fired, the problem says why
        var rs = ArmsMath.Report(3, null, -1, false, 0f, false, new[] { "Arms.Fire works only in a self-test run." });
        Say("refused", $"{rs.ShotsAsked} {rs.ShotsFired} {rs.RoundsLeft} {F(rs.BoltPeakTravel)} {rs.Problem}");

        // the game's own firing threw: counted in the problem
        var e = new ArmsCapture();
        e.BeginFire(1f);
        e.FireErrors.Add("NullReferenceException: x");
        Say("errors", ArmsMath.Report(1, e, 0, false, 0f, false, null).Problem);

        // a feed report: a gun that picks the round up in view, one whose round sits outside the slide's travel, one not measured
        var fine = new FeedReport { Seated = true, RoundsBefore = 18, RoundsAfter = 18, PickUp = 0.62f, Clear = 0.48f };
        var bad = new FeedReport { Seated = true, RoundsBefore = 18, RoundsAfter = 17, PickUp = 0f, Clear = 0f, TakenAtRest = true };
        var none = new FeedReport { Problem = "The gun holds no seated magazine." };
        Say("feed", $"{fine.FeedsInView} {bad.FeedsInView} {none.FeedsInView} {F(none.PickUp)} {none.RoundsBefore}");
        Say("feed-text", fine.ToString());
        Say("feed-bad", bad.ToString());
        Say("feed-none", none.ToString());

        // no text a modder reads has a semicolon
        bool semi = false;
        foreach (var s in new[] { fine.ToString(), bad.ToString(), none.ToString(), r.ToString(), rn.Problem, table.Problem("Testing.Arms.Velocity", "Testing.Arms.Cases"), ArmsMath.HoldArg(0f), ArmsMath.CountArg(-5) })
            if (s != null && s.Contains(";")) semi = true;
        Say("semicolons", semi);
        Say("join", ArmsMath.Join(new[] { "one", null, " ", "two." }) + "|" + (ArmsMath.Join(new string[0]) == null));
        return 0;
    }
}
