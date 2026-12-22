"""The Bundles module offline: the bundle header reader on the test mod's bundles (the good one, the Android one, the
copy) and on made-up files, and the reasons a bundle gives. What needs Unity (loading, isSupported, the game's shaders)
is checked in the game by the test mod in tests\\bundles\\mod.

    set TUBEKIT_RETUBED=C:\\RETUBED
    python tests\\bundles\\test_bundles.py
"""
import os
import shutil
import subprocess
import sys
import tempfile
import unittest

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, "..", "tasks"))
import _cs  # noqa: E402

SOURCES = ("Bundles/Backend/BundleHeader.cs", "Bundles/Backend/BundleReasons.cs")


@unittest.skipUnless(_cs.retubed(), "set TUBEKIT_RETUBED to a RETUBED folder that has been set up once")
class BundlesTest(unittest.TestCase):
    def test_bundles(self):
        tmp = tempfile.mkdtemp(prefix="tk_bundles_")
        self.addCleanup(shutil.rmtree, tmp, True)
        dotnet, dll, env = _cs.compile_test(os.path.join(HERE, "BundlesTest.cs"), SOURCES, os.path.join(tmp, "bin"))
        t = subprocess.run([dotnet, dll, os.path.join(HERE, "mod"), os.path.join(tmp, "scratch")], capture_output=True,
                           encoding="utf-8", errors="replace", env=env, timeout=120)
        print(t.stdout)
        self.assertEqual(t.returncode, 0, t.stdout + t.stderr)
        self.assertIn(" 0 failed", t.stdout)


if __name__ == "__main__":
    unittest.main()
