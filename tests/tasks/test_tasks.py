"""The Tasks module offline: the cache store (good, partial, old, damaged, run-time files, the lock held here and by
another process, a stale lock, leftovers, the commit and its rollback, migration), the progress relay over a fake clock,
quoting, and whole tasks (C# work, and Python runs of tests\\tasks\\mod\\tools\\fake_converter.py through
python\\tk_run.py on RETUBED's Python: success, every failure, a stop in the middle with the script's own child, a
crash's leftovers, the parent watch, two starters in one game, and a second copy of the game holding the lock).

    set TUBEKIT_RETUBED=C:\\RETUBED
    python tests\\tasks\\test_tasks.py

Nothing here runs the game. Without TUBEKIT_RETUBED the test is skipped.
"""
import os
import shutil
import subprocess
import sys
import tempfile
import unittest

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import _cs  # noqa: E402

SOURCES = ("Tasks/TaskTypes.cs", "Tasks/Backend/CacheStore.cs", "Tasks/Backend/ProgressRelay.cs",
           "Tasks/Backend/ChildProcess.cs", "Tasks/Backend/TaskRunner.cs", "Core/GameInfo.cs", "Core/TubeKitInfo.cs")


@unittest.skipUnless(_cs.retubed(), "set TUBEKIT_RETUBED to a RETUBED folder that has been set up once")
class TasksTest(unittest.TestCase):
    def test_tasks(self):
        tmp = tempfile.mkdtemp(prefix="tk_tasks_")
        self.addCleanup(shutil.rmtree, tmp, True)
        dotnet, dll, env = _cs.compile_test(os.path.join(_cs.HERE, "TasksTest.cs"), SOURCES, os.path.join(tmp, "bin"))
        python = _cs.python()
        self.assertIsNotNone(python, "TUBEKIT_RETUBED has no app\\python\\python.exe")
        runner = os.path.join(_cs.ROOT, "python", "tk_run.py")
        conv = os.path.join(_cs.HERE, "mod", "tools", "fake_converter.py")
        t = subprocess.run([dotnet, dll, os.path.join(tmp, "scratch"), python, runner, conv], capture_output=True,
                           encoding="utf-8", errors="replace", env=env, timeout=600)
        print(t.stdout)
        if t.stderr:
            print(t.stderr)
        self.assertEqual(t.returncode, 0, t.stdout + t.stderr)
        self.assertIn(" 0 failed", t.stdout)


if __name__ == "__main__":
    unittest.main()
