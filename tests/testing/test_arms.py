"""The Unity-free part of SelfTestArms (src\\Testing\\ShotReport.cs, FeedReport.cs, and src\\Testing\\Backend\\ArmsMath.cs), on
RETUBED's .NET: the rate from the shots' times, a shot as a firing that let a projectile out, the bolt's peak per shot, the mean velocity, the argument checks, the
report a call gives when a hook is not available or the call cannot start, and that no text in it has a semicolon. The
calls on a gun need the game: TubeKit's test mod tests\\templates\\mod runs them.

    set TUBEKIT_RETUBED=<a RETUBED folder set up once>
    python tests\\testing\\test_arms.py
"""
import os
import sys
import unittest

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import _dotnet  # noqa: E402

SOURCES = ["src/Testing/ShotReport.cs", "src/Testing/FeedReport.cs", "src/Testing/Backend/ArmsMath.cs"]


@unittest.skipUnless(_dotnet.retubed(), "set TUBEKIT_RETUBED to a RETUBED folder (its .NET runs the driver)")
class ArmsTest(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.out = None

    def lines(self):
        if ArmsTest.out is None:
            text = _dotnet.run(os.path.join(_dotnet.HERE, "ArmsDriver.cs"), SOURCES, [], self)
            ArmsTest.out = dict(ln.split(" ", 1) for ln in text.splitlines() if " " in ln)
        return ArmsTest.out

    def test_rate(self):
        o = self.lines()
        self.assertEqual(o["rpm"], "779.221")       # three gaps of 77 ms, as the game's M4A1
        self.assertEqual(o["rpm-one"], "0.000")
        self.assertEqual(o["rpm-none"], "0.000")
        self.assertEqual(o["rpm-same"], "0.000")
        self.assertEqual(o["auto"], "0 3 779.222 -1.000 3")

    def test_velocity_and_bolt(self):
        o = self.lines()
        self.assertEqual(o["mean"], "337.000")
        self.assertEqual(o["mean-none"], "0.000")
        self.assertEqual(o["peaks"], "0.990,0.970,0.600")
        self.assertEqual(o["peaks-gap"], "0.900")
        self.assertEqual(o["drift"], "0.004")
        self.assertEqual(o["within"], "False,True,False")

    def test_report(self):
        o = self.lines()
        self.assertEqual(o["report"], "5 3 3 337.000 3 14 0.993 3 True 0.000 True")
        self.assertEqual(o["report-text"], "3 of 5 shots, 2 dry, 337.0 m/s mean of 3, 3 cases, 14 left, bolt 0.993, held open, moved 0 mm, drift at most 0.0 mm")
        # a firing with no projectile is a dry firing, not a shot. Without the velocity hook every firing is a shot
        self.assertEqual(o["dry"], "4 3 1 2")
        self.assertEqual(o["count-all"], "2 0")
        self.assertEqual(o["errors"], "The game's own firing threw 1 time(s), first NullReferenceException: x.")

    def test_arguments(self):
        o = self.lines()
        for key in ("shots", "hold", "limit", "count", "round"):
            self.assertNotIn("False", o[key], key)
        self.assertEqual(o["shots-text"], "shots must be from 1 to 1000, not 0.")

    def test_hook_unavailable(self):
        o = self.lines()
        self.assertEqual(o["hook-unknown"], "The hook Testing.Arms.Trigger was not applied.")
        self.assertEqual(o["hook-ok"], "True,True,False,True")
        self.assertEqual(o["hook-missing"], "The hook Testing.Arms.Velocity is not available on this game build "
                                            "(MissingMethodException: Ballistics.Spawn not found).")
        self.assertEqual(o["unavailable"], "2 0 0.000")
        self.assertEqual(o["unavailable-text"], "Muzzle velocities are not measured. The hook Testing.Arms.Velocity is not "
                                                "available on this game build (MissingMethodException: Ballistics.Spawn not found).")
        self.assertEqual(o["refused"], "3 0 -1 -1.000 Arms.Fire works only in a self-test run.")

    def test_feed(self):
        o = self.lines()
        # in view only when the pick-up point is inside the travel: 0 is a round outside it, -1 not measured
        self.assertEqual(o["feed"], "True False False -1.000 -1")
        self.assertEqual(o["feed-text"], "seated True, 18 rounds before and 18 after, no round taken with the slide closed, "
                                         "picked up at 0.620 of the travel, clear at 0.480")
        self.assertEqual(o["feed-bad"], "seated True, 18 rounds before and 17 after, a round taken with the slide closed, "
                                        "picked up at 0.000 of the travel, clear at 0.000")
        self.assertTrue(o["feed-none"].endswith(". The gun holds no seated magazine."), o["feed-none"])

    def test_text(self):
        o = self.lines()
        self.assertEqual(o["semicolons"], "False")
        self.assertEqual(o["join"], "one. two.|True")


if __name__ == "__main__":
    unittest.main()
