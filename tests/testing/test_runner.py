"""The test runner (tools\\tk\\runner.py) against a stand-in game (fake_game.py), offline: the staging of a private
mods folder, the game's arguments, and every way a run can end: passed, failed, a game that hangs, a game that hangs
with a child process, a game that does not close after its results, a run cut off, a game that ends before TubeKit
started, and a damaged results file. Each must end with the right verdict, and only the processes the runner started
may be ended. Needs nothing but Python.

    python tests\\testing\\test_runner.py
"""
import json
import os
import subprocess
import sys
import tempfile
import time
import unittest
import zipfile

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, "..", ".."))
sys.path.insert(0, os.path.join(ROOT, "tools"))

from tk import runner, winproc  # noqa: E402
from tk import results as R  # noqa: E402
from tk.common import ToolError  # noqa: E402
from tk.retubed import Retubed  # noqa: E402

FAKE = os.path.join(HERE, "fake_game.py")
REQUEST = "tester.fakemod:main"


def make_retubed(root, exe="Game.exe"):
    """a RETUBED folder with only what the runner reads"""
    def put(rel, data=b"x"):
        p = os.path.join(root, *rel.split("/"))
        os.makedirs(os.path.dirname(p), exist_ok=True)
        with open(p, "wb") as f:
            f.write(data)
    put("app/release.json", b'{"version": "0.2.14", "game_build": "v200596"}')
    put("recompdata/mods/BepInEx/core/BepInEx.Preloader.dll")
    put("recompdata/mods/BepInEx/core/BepInEx.dll")
    put("recompdata/mods/BepInEx/plugins/H3VR2-TubeKit/TubeKit.dll", b"tubekit")
    put("recompdata/mods/BepInEx/plugins/H3VR2-TubeKit/tools/tubekit.py", b"# tools")
    put("recompdata/mods/BepInEx/plugins/SomeoneElse/Other.dll", b"a player's own mod")
    put("recompdata/mods/BepInEx/config/BepInEx.cfg", b"[Logging.Console]\nEnabled = true\n")
    put("recompdata/mods/doorstop/winhttp.dll", b"loader")
    put("recompdata/game/recomp_player.json", json.dumps({"exe": exe}).encode())
    put("recompdata/game/Game.exe")
    return Retubed(root)


def alive(pid):
    return any(p == pid for p, _, _ in winproc.processes())


class RunnerTest(unittest.TestCase):
    def setUp(self):
        old = os.environ.pop("TUBEKIT_DLL", None)
        if old:
            self.addCleanup(os.environ.__setitem__, "TUBEKIT_DLL", old)
        self.tmp = tempfile.mkdtemp(prefix="tk_runner_")
        self.addCleanup(lambda: subprocess.run(["cmd", "/c", "rmdir", "/s", "/q", self.tmp], capture_output=True))
        self.r = make_retubed(os.path.join(self.tmp, "RETUBED"))
        self.mod = os.path.join(self.tmp, "FakeMod")
        os.makedirs(self.mod)
        with open(os.path.join(self.mod, "FakeMod.dll"), "wb") as f:
            f.write(b"mod")
        self.out = os.path.join(self.tmp, "out")
        self.lines = []

    def run_fake(self, mode, timeout=60, **kw):
        os.environ["FAKE_GAME_MODE"] = mode
        opts = runner.Options(retubed=self.r, mods=[self.mod], request=REQUEST, out=self.out, timeout=timeout,
                              fake_game=FAKE, window="normal", **kw)
        return runner.run(opts, say=self.lines.append)

    def test_pass(self):
        code, s = self.run_fake("pass")
        self.assertEqual(code, 0, self.lines)
        self.assertTrue(s["passed"])
        self.assertEqual((s["checks_passed"], s["checks_failed"]), (2, 0))
        with open(os.path.join(self.out, "run.json"), encoding="utf-8") as f:
            self.assertTrue(json.load(f)["passed"])
        self.assertTrue(any(ln.startswith("PASS " + REQUEST) for ln in self.lines), self.lines)
        # the staged folder: BepInEx's core, TubeKit's installed folder whole, the mod, a config of its own
        bep = os.path.join(self.out, "_stage", "BepInEx")
        self.assertTrue(os.path.isfile(os.path.join(bep, "core", "BepInEx.Preloader.dll")))
        self.assertTrue(os.path.isfile(os.path.join(bep, "plugins", "H3VR2-TubeKit", "TubeKit.dll")))
        self.assertTrue(os.path.isfile(os.path.join(bep, "plugins", "H3VR2-TubeKit", "tools", "tubekit.py")))
        self.assertTrue(os.path.isfile(os.path.join(bep, "plugins", "FakeMod", "FakeMod.dll")))
        self.assertFalse(os.path.exists(os.path.join(bep, "plugins", "SomeoneElse")), "a player's own mod was staged")
        with open(os.path.join(bep, "config", "BepInEx.cfg"), encoding="utf-8") as f:
            self.assertIn("Enabled = false", f.read())
        # the player's own files are as they were
        with open(os.path.join(self.r.bepinex, "config", "BepInEx.cfg"), encoding="utf-8") as f:
            self.assertIn("Enabled = true", f.read())
        self.assertTrue(os.path.isdir(os.path.join(self.out, "userdata")))
        self.assertTrue(os.path.isfile(os.path.join(self.out, "LogOutput.log")))

    def test_arguments(self):
        self.run_fake("pass", keep=False)
        with open(os.path.join(self.out, "fake_args.json"), encoding="utf-8") as f:
            args = json.load(f)
        def val(n):
            return args[args.index(n) + 1]
        self.assertEqual(val("-tubekit-selftest"), REQUEST)
        self.assertEqual(os.path.normcase(val("-tubekit-selftest-out")), os.path.normcase(self.out))
        self.assertEqual(os.path.normcase(val("-recomp-userdata")), os.path.normcase(os.path.join(self.out, "userdata")))
        self.assertEqual(val("--doorstop-enabled"), "true")
        self.assertTrue(val("--doorstop-target-assembly").endswith(os.path.join("_stage", "BepInEx", "core", "BepInEx.Preloader.dll")))
        self.assertEqual(val("--enable-console"), "false")
        self.assertEqual(val("-screen-fullscreen"), "0")
        self.assertNotIn("-tubekit-selftest-keep", args)
        # the real start: RETUBED's Python with gamestart.py, --desktop and the rest added there
        opts = runner.Options(retubed=self.r, request=REQUEST, out=self.out, sound=False, opening=False)
        cmd = runner.command(opts, ["-x"])
        self.assertTrue(cmd[3].endswith("gamestart.py"), cmd)
        self.assertEqual(cmd[-2:], ["--", "-x"])
        self.assertNotIn("--sound", cmd)
        env = runner.environment(opts, os.path.join(self.out, "logs"))
        self.assertEqual(env["RETUBED_NO_CONSOLE"], "1")
        self.assertNotIn("RECOMPLAUNCHER_DATA", env)

    def test_fail(self):
        code, s = self.run_fake("fail")
        self.assertEqual(code, 1)
        self.assertEqual((s["checks_passed"], s["checks_failed"]), (1, 1))
        self.assertTrue(any("FAIL second" in ln for ln in self.lines), self.lines)

    def test_hang_is_ended(self):
        t0 = time.time()
        code, s = self.run_fake("hang", timeout=4)
        self.assertEqual(code, 1)
        self.assertTrue(s["timed_out"])
        self.assertLess(time.time() - t0, 40)
        self.assertIn("stopped by the runner", s["reason"])
        with open(os.path.join(self.out, "fake_pid.txt")) as f:
            pid = int(f.read())
        time.sleep(0.5)
        self.assertFalse(alive(pid), "the fake game still runs")

    def test_hang_with_a_child_is_ended_whole(self):
        code, s = self.run_fake("hang-child", timeout=5)
        self.assertEqual(code, 1)
        with open(os.path.join(self.out, "fake_child_pid.txt")) as f:
            child = int(f.read())
        time.sleep(0.5)
        self.assertFalse(alive(child), "the game's child process still runs")

    def test_results_then_hang(self):
        old = runner.GRACE
        runner.GRACE = 1
        try:
            code, s = self.run_fake("done-hang", timeout=60)
        finally:
            runner.GRACE = old
        self.assertEqual(code, 0, s)
        self.assertFalse(s["timed_out"])

    def pid(self, name):
        with open(os.path.join(self.out, name)) as f:
            return int(f.read())

    def test_ended_before_the_next_run(self):
        # a game that wrote complete results and never exits (a frozen run) is ended, with its child, before run()
        # returns, so the next suite never meets it
        old = runner.GRACE
        runner.GRACE = 1
        try:
            code, s = self.run_fake("done-hang-child", timeout=60)
            first, child = self.pid("fake_pid.txt"), self.pid("fake_child_pid.txt")
            self.assertFalse(alive(first), "the game still runs after run() returned")
            self.assertFalse(alive(child), "the game's child still runs after run() returned")
            self.assertEqual(s["left_running"], [])
            code2, s2 = self.run_fake("pass")
            self.assertEqual(code2, 0)
        finally:
            runner.GRACE = old

    def test_ended_without_a_job_object(self):
        # when Windows refuses the job object, the processes seen below the started one are ended one by one
        old_add, old = winproc.Job.add, runner.GRACE
        winproc.Job.add = lambda self, p: False
        runner.GRACE = 1
        try:
            self.run_fake("done-hang-child", timeout=60)
            self.assertFalse(alive(self.pid("fake_pid.txt")))
            self.assertFalse(alive(self.pid("fake_child_pid.txt")))
        finally:
            winproc.Job.add, runner.GRACE = old_add, old

    def test_partial(self):
        code, s = self.run_fake("partial")
        self.assertEqual(code, 1)
        self.assertIn("did not end", s["reason"])

    def test_early_exit_without_bepinex(self):
        code, s = self.run_fake("early")
        self.assertEqual(code, 1)
        self.assertIn("BepInEx did not start", s["reason"])

    def test_tubekit_missing_in_the_game(self):
        code, s = self.run_fake("no-tubekit")
        self.assertEqual(code, 1)
        self.assertIn("TubeKit did not load", s["reason"])

    def test_damaged_results(self):
        code, s = self.run_fake("damaged")
        self.assertEqual(code, 1)
        self.assertIn("cut off or damaged", s["reason"])

    def test_stale_results_are_removed_first(self):
        self.run_fake("pass")
        code, s = self.run_fake("early")
        self.assertEqual(code, 1, "an earlier run's results were taken for this run's")

    def test_refuses_while_the_game_runs(self):
        # a RETUBED whose game program is the Python running this test: it is running now
        r = make_retubed(os.path.join(self.tmp, "Busy"), exe=os.path.abspath(sys.executable))
        opts = runner.Options(retubed=r, mods=[self.mod], request=REQUEST, out=self.out, window="normal")
        with self.assertRaises(ToolError) as e:
            runner.run(opts, say=self.lines.append)
        self.assertEqual(e.exception.code, 2)
        self.assertIn("is running", str(e.exception))

    @unittest.skipUnless(sys.platform == "win32", "folder links as Windows makes them")
    def test_running_game_is_seen_through_a_folder_link(self):
        # Windows names a running program by its real place, so a RETUBED folder reached through a link must still match
        import _winapi
        from tk import winproc
        link = os.path.join(self.tmp, "LinkToPython")
        _winapi.CreateJunction(os.path.dirname(os.path.abspath(sys.executable)), link)
        try:
            through = os.path.join(link, os.path.basename(sys.executable))
            pids = [pid for pid, _ in winproc.running([through])]
            self.assertIn(os.getpid(), pids)
        finally:
            os.rmdir(link)

    def test_loader_put_back(self):
        loader = runner.Loader(self.r)
        beside = os.path.join(self.r.game, "winhttp.dll")
        self.assertEqual(loader.place(), "placed")
        self.assertTrue(os.path.isfile(beside))
        loader.restore()
        self.assertFalse(os.path.exists(beside))
        # one RETUBED put there itself (mods on) stays
        with open(beside, "wb") as f:
            f.write(b"loader")
        self.assertEqual(loader.place(), "there")
        loader.restore()
        self.assertTrue(os.path.isfile(beside))
        # another program's file is never replaced
        with open(beside, "wb") as f:
            f.write(b"someone else's")
        with self.assertRaises(ToolError):
            loader.place()

    def test_zip_staging(self):
        z = os.path.join(self.tmp, "tester-Fake_Mod-1.0.0.zip")
        with zipfile.ZipFile(z, "w") as f:
            f.writestr("manifest.json", json.dumps({"name": "Fake_Mod", "version_number": "1.0.0"}))
            f.writestr("FakeMod.dll", b"mod")
            f.writestr("config/tester.fakemod.cfg", b"[General]\n")
        plugins = os.path.join(self.tmp, "stage", "BepInEx", "plugins")
        os.makedirs(plugins)
        dest = runner.stage_mod(z, plugins)
        self.assertEqual(os.path.basename(dest), "tester-Fake_Mod")
        self.assertTrue(os.path.isfile(os.path.join(dest, "FakeMod.dll")))
        self.assertTrue(os.path.isfile(os.path.join(self.tmp, "stage", "BepInEx", "config", "tester.fakemod.cfg")))
        bad = os.path.join(self.tmp, "bad.zip")
        with zipfile.ZipFile(bad, "w") as f:
            f.writestr("../escape.dll", b"x")
        with self.assertRaises(ToolError):
            runner.stage_mod(bad, plugins)

    def test_without_tubekit_stages_no_tubekit(self):
        code, s = self.run_fake("pass", without_tubekit=True)
        self.assertEqual(code, 0, self.lines)
        bep = os.path.join(self.out, "_stage", "BepInEx")
        self.assertTrue(os.path.isfile(os.path.join(bep, "plugins", "FakeMod", "FakeMod.dll")))
        self.assertEqual([p for p in os.listdir(os.path.join(bep, "plugins"))], ["FakeMod"])

    def test_without_tubekit_refuses_a_mod_that_carries_it(self):
        with open(os.path.join(self.mod, "TubeKit.dll"), "wb") as f:
            f.write(b"tubekit")
        with self.assertRaises(ToolError) as e:
            self.run_fake("pass", without_tubekit=True)
        self.assertIn("TubeKit would be loaded", str(e.exception))

    def test_without_tubekit_refuses_the_installed_mods(self):
        with self.assertRaises(ToolError):
            self.run_fake("pass", without_tubekit=True, installed=True)

    def test_a_game_that_outlives_its_run_is_ended(self):
        class Fake:
            def __init__(self):
                self.left = [(4242, "Game.exe")]
            def game_running(self):
                return list(self.left)
        fake = Fake()
        ended = []
        old = winproc.terminate
        def term(pid, code=1):
            ended.append(pid)
            fake.left = []
            return True
        winproc.terminate = term
        try:
            left = runner.end_game_program(fake, say=self.lines.append, wait=0.2, after=0.5)
        finally:
            winproc.terminate = old
        self.assertEqual((ended, left), ([4242], []))
        self.assertTrue(any("did not close" in ln for ln in self.lines), self.lines)

    def test_a_game_that_cannot_be_ended_is_reported(self):
        class Stuck:
            def game_running(self):
                return [(4243, "Game.exe")]
        old = winproc.terminate
        winproc.terminate = lambda pid, code=1: False
        try:
            left = runner.end_game_program(Stuck(), say=self.lines.append, wait=0.2, after=0.3)
        finally:
            winproc.terminate = old
        self.assertEqual(left, [4243])

    def test_results_file_name(self):
        self.assertEqual(R.file_name("a.b", "main"), "a.b.main.selftest.json")
        self.assertEqual(R.file_name("a:b", "x"), "a_b.x.selftest.json")


class KitPairSuites(unittest.TestCase):
    """test-kit leaves out the suites that run only as steps of tests\\saves\\run_pair.py, and says so in one line"""

    def test_split(self):
        from tk import kittests
        run, left = kittests.split_suites(["saves", "saves-vault", "saves-missing"], {"extra": {}}, ["saves-missing"])
        self.assertEqual(run, ["saves", "saves-vault", "extra"])
        self.assertEqual(left, ["saves-missing"])
        self.assertEqual(kittests.split_suites(["a"], {}, []), (["a"], []))
        line = kittests.pair_line(["templates-player-restart", "saves-missing", "templates-player", "saves-missing"])
        self.assertEqual(line, "Left out, they run only in tests\\saves\\run_pair.py: saves-missing, templates-player, "
                               "templates-player-restart. See the command in that file's help.")
        self.assertEqual(line.count("\n"), 0)

    def test_the_pair_suites_of_the_repository(self):
        from tk.project import Project
        t = Project.at(os.path.join(ROOT, "tests", "templates", "mod"))
        s = Project.at(os.path.join(ROOT, "tests", "saves", "mod"))
        h = Project.at(os.path.join(ROOT, "tests", "hub", "mod"))
        self.assertEqual(t.pair_suites(), ["templates-player", "templates-player-restart"])
        self.assertEqual(s.pair_suites(), ["saves-missing", "hub-missing", "saves-switch", "saves-switch-restart"])
        self.assertEqual(h.pair_suites(), ["hub-upload", "hub-upload-restart", "hub-built", "hub-built-restart"])
        # still suites of the mod, so tubekit.py test (run_pair.py's steps) runs them by name
        for p in (t, s, h):
            self.assertTrue(set(p.pair_suites()) <= set(p.suites()))
        # the suites that run alone stay in test-kit: the vault's, the template save's, and the Hub's turn the switch on
        # themselves
        self.assertNotIn("templates-save", t.pair_suites())
        self.assertNotIn("saves-vault", s.pair_suites())
        for alone in ("hub", "hub-chips", "hub-leak", "hub-facility"):
            self.assertNotIn(alone, h.pair_suites())

    def test_run_all_leaves_them_out(self):
        with open(os.path.join(ROOT, "tools", "tk", "kittests.py"), encoding="utf-8") as f:
            src = f.read()
        self.assertIn("suites, pair = split_suites(p.suites(), expect, p.pair_suites())", src)
        self.assertIn("say(pair_line(left_out))", src)


if __name__ == "__main__":
    unittest.main()
