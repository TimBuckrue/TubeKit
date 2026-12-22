"""The protocol lines, the log, the lock, the parent watch, and the exit codes (tubekit_py.progress)."""
import os
import subprocess
import sys
import threading
import time
import unittest

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import _support  # noqa: E402
from tubekit_py import progress as PG  # noqa: E402


class ProtocolTest(unittest.TestCase):
    def test_stages_and_lines(self):
        lines = []
        pg = PG.Progress([("open", "opening", 1), ("items", "items", 3)], on=True, out=lines.append)
        pg.seen("unrelated")
        pg.seen("open the files")
        pg.seen("open again")               # the same stage does not start twice
        pg.say("Hello.")
        pg.warn("Careful.")
        pg.seen("items 1/2")
        pg.fail("It broke.")
        pg.done()
        self.assertEqual(lines[0], "@@TK stage 0 25 1 opening")
        self.assertEqual(lines[1], "@@TK say Hello.")
        self.assertEqual(lines[2], "@@TK warn Careful.")
        self.assertEqual(lines[3], "@@TK stage 25 100 3 items")
        self.assertEqual(lines[4], "@@TK fail It broke.")
        self.assertTrue(lines[5].startswith("@@TK done "))

    def test_off_prints_nothing_and_tag_is_kept(self):
        lines = []
        PG.Progress([("a", "a", 1)], on=False, out=lines.append).say("x")
        self.assertEqual(lines, [])
        PG.Progress([], on=True, tag="@@F45", out=lines.append).say("x")
        self.assertEqual(lines, ["@@F45 say x"])

    def test_begin_by_name(self):
        lines = []
        pg = PG.Progress([("a", "first", 1), ("b", "second", 1)], on=True, out=lines.append)
        pg.begin("second")
        self.assertEqual(lines, ["@@TK stage 50 100 1 second"])

    def test_runlog_writes_file_and_relays(self):
        d = _support.tmpdir(self)
        lines = []
        pg = PG.Progress([("go", "going", 1)], on=True, out=lines.append)
        log = PG.RunLog(os.path.join(d, "sub", "log.txt"), pg, echo=False)
        log("go now")
        log.say("A line.")
        log.warn("A warning.")
        log.close()
        with open(os.path.join(d, "sub", "log.txt"), encoding="utf-8") as f:
            text = f.read()
        self.assertIn("go now", text)
        self.assertIn("WARNING: A warning.", text)
        self.assertEqual(log.warnings, ["A warning."])
        self.assertIn("@@TK stage 0 100 1 going", lines)
        self.assertIn("@@TK warn A warning.", lines)

    def test_exit_codes_are_the_original_mods(self):
        self.assertEqual((PG.EXIT_SOURCE_NOT_FOUND, PG.EXIT_FAILED, PG.EXIT_NOT_VERIFIED, PG.EXIT_PARENT_ENDED,
                          PG.EXIT_BAD_OUT, PG.EXIT_LOCKED, PG.EXIT_NO_SPACE), (2, 3, 4, 5, 6, 7, 8))
        for code in range(0, 9):
            self.assertIn(code, PG.EXIT_MESSAGES)

    def test_joined(self):
        self.assertEqual(PG.joined(["a"]), "a")
        self.assertEqual(PG.joined(["a", "b"]), "a and b")
        self.assertEqual(PG.joined(["a", "b", "c"]), "a, b, and c")


class LockTest(unittest.TestCase):
    def test_second_lock_is_refused_until_released(self):
        d = _support.tmpdir(self)
        out = os.path.join(d, "cache")
        a = PG.take_lock(out)
        self.assertIsNotNone(a)
        self.assertTrue(os.path.isfile(out + ".lock"))
        self.assertIsNone(PG.take_lock(out))
        a.release()
        b = PG.take_lock(out)
        self.assertIsNotNone(b)
        b.release()

    def test_lock_held_by_another_process(self):
        d = _support.tmpdir(self)
        out = os.path.join(d, "cache")
        code = ("import sys, time; sys.path.insert(0, sys.argv[1]); from tubekit_py import progress as P; "
                "l = P.take_lock(sys.argv[2]); print('held' if l else 'refused', flush=True); time.sleep(30)")
        p = subprocess.Popen([sys.executable, "-B", "-c", code, _support.PY, out], stdout=subprocess.PIPE, text=True)
        try:
            self.assertEqual(p.stdout.readline().strip(), "held")
            self.assertIsNone(PG.take_lock(out))
        finally:
            p.kill()
            p.wait()
            p.stdout.close()
        lk = PG.take_lock(out)
        self.assertIsNotNone(lk, "the system releases the lock when the process ends")
        lk.release()

    def test_free_space_of_a_folder_not_made_yet(self):
        d = _support.tmpdir(self)
        self.assertGreater(PG.free_space(os.path.join(d, "not", "yet")), 0)


class ParentWatchTest(unittest.TestCase):
    def test_ends_when_the_parent_ends(self):
        p = subprocess.Popen([sys.executable, "-c", "import time; time.sleep(1.5)"])
        ended = threading.Event()
        self.assertTrue(PG.watch_parent(p.pid, log=lambda *_: None, on_end=ended.set))
        self.assertFalse(ended.is_set())
        p.wait()
        self.assertTrue(ended.wait(10))

    def test_no_pid_no_watch(self):
        self.assertFalse(PG.watch_parent(0))


if __name__ == "__main__":
    unittest.main()
