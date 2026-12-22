"""The self-test's hooks for other modules (src\\Testing\\Backend\\SelfTestHooks.cs), on RETUBED's .NET: the level
failure hook keeps the exact name and signature the Levels module looks up by reflection, a failure check that throws
or returns an empty text names nothing, the first reason wins, and the level blockers work beside it. LoadLevel's use
of them needs the game.

    set TUBEKIT_RETUBED=<a RETUBED folder set up once>
    python tests\\testing\\test_hooks.py
"""
import os
import sys
import unittest

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import _dotnet  # noqa: E402


@unittest.skipUnless(_dotnet.retubed(), "set TUBEKIT_RETUBED to a RETUBED folder (its .NET runs the driver)")
class HooksTest(unittest.TestCase):
    def test_hooks(self):
        out = _dotnet.run(os.path.join(_dotnet.HERE, "HooksDriver.cs"), ["src/Testing/Backend/SelfTestHooks.cs"], [], self)
        lines = out.splitlines()
        self.assertEqual(lines, ["reflection True", "none True", "fine True", "broken its files are missing", "empty True",
                                 "blocker still building", "ready True"])


if __name__ == "__main__":
    unittest.main()
