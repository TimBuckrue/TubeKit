"""The self-test results file: what TubeKit writes in the game (src\\Testing\\Backend\\SelfTestSession.cs, run here on
RETUBED's .NET with a small driver) and what the runner reads (tools\\tk\\results.py) must agree, including the
"complete" marker, text with quotes, line breaks, and Unicode separators, and a run ended twice. The reader's verdicts
are checked on made-up files too.

    set TUBEKIT_RETUBED=<a RETUBED folder set up once>     (for the .NET part; the rest needs nothing)
    python tests\\testing\\test_results.py
"""
import glob
import json
import os
import shutil
import subprocess
import sys
import tempfile
import unittest

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, "..", ".."))
sys.path.insert(0, os.path.join(ROOT, "tools"))

from tk import results as R  # noqa: E402
from tk.modbuild import find_csc, is_managed  # noqa: E402


def retubed():
    d = os.environ.get("TUBEKIT_RETUBED")
    return d if d and os.path.isfile(os.path.join(d, "app", "dotnet", "dotnet.exe")) else None


def sample(**kw):
    d = {"format": 1, "kind": "tubekit-selftest", "request": "a.b:main", "complete": True, "exit": 0, "end": "finished",
         "reason": "", "stage": "s", "checks": [{"n": 1, "what": "x", "ok": True, "detail": ""}]}
    d.update(kw)
    return d


class ReaderTest(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.mkdtemp(prefix="tk_results_")
        self.addCleanup(shutil.rmtree, self.tmp, True)

    def put(self, data, text=None):
        p = os.path.join(self.tmp, "r.json")
        with open(p, "w", encoding="utf-8") as f:
            f.write(text if text is not None else json.dumps(data))
        return p

    def test_verdicts(self):
        self.assertTrue(R.read(self.put(sample())).verdict()[0])
        ok, why = R.read(self.put(sample(complete=False, end="running", exit=-1))).verdict()
        self.assertFalse(ok)
        self.assertIn("did not end", why)
        ok, why = R.read(self.put(sample(checks=[]))).verdict()
        self.assertFalse(ok)
        self.assertIn("no check", why)
        ok, why = R.read(self.put(sample(exit=3, end="stage-timeout", reason="stage 'x' took more than 60 s",
                                         checks=[{"what": "watchdog", "ok": False}]))).verdict()
        self.assertFalse(ok)
        self.assertIn("stage 'x'", why)
        ok, why = R.read(self.put(sample(exit=5, end="nothing-ran", reason="no suite", checks=[]))).verdict()
        self.assertFalse(ok)
        # a file that says it passed but holds a failed check is not a pass
        self.assertFalse(R.read(self.put(sample(checks=[{"what": "x", "ok": False}]))).passed)

    def test_refusals(self):
        with self.assertRaises(R.ResultsError):
            R.read(os.path.join(self.tmp, "missing.json"))
        with self.assertRaises(R.ResultsError):
            R.read(self.put(None, text='{"format": 1, "kind": "tubekit-sel'))
        with self.assertRaises(R.ResultsError):
            R.read(self.put({"format": 1, "kind": "something else"}))
        with self.assertRaises(R.ResultsError) as e:
            R.read(self.put(sample(format=2)))
        self.assertIn("newer", str(e.exception))


@unittest.skipUnless(retubed(), "set TUBEKIT_RETUBED to a RETUBED folder (its .NET runs the writer)")
class WriterTest(unittest.TestCase):
    def test_writer_and_reader_agree(self):
        r = retubed()
        dotnet = os.path.join(r, "app", "dotnet", "dotnet.exe")
        shared = sorted(glob.glob(os.path.join(r, "app", "dotnet", "shared", "Microsoft.NETCore.App", "*")))[-1]
        refs = [f for f in glob.glob(os.path.join(shared, "*.dll")) if is_managed(f)]
        tmp = tempfile.mkdtemp(prefix="tk_writer_")
        self.addCleanup(shutil.rmtree, tmp, True)
        exe = os.path.join(tmp, "SessionDriver.dll")
        srcs = [os.path.join(HERE, "SessionDriver.cs"), os.path.join(ROOT, "src", "Testing", "Backend", "SelfTestSession.cs")]
        rsp = os.path.join(tmp, "d.rsp")
        with open(rsp, "w", encoding="utf-8") as f:
            f.write("\n".join(["-nologo", "-noconfig", "-nostdlib+", "-target:exe", "-langversion:9.0", "-warnaserror+",
                               f'-out:"{exe}"'] + [f'-r:"{x}"' for x in refs] + [f'"{s}"' for s in srcs]) + "\n")
        env = dict(os.environ, DOTNET_ROOT=os.path.dirname(dotnet), DOTNET_MULTILEVEL_LOOKUP="0",
                   DOTNET_ROLL_FORWARD="Major", DOTNET_NOLOGO="1", DOTNET_CLI_TELEMETRY_OPTOUT="1")
        c = subprocess.run([dotnet, find_csc(os.path.join(r, "app", "tools", "roslyn")), "-noconfig", "@" + rsp],
                           capture_output=True, encoding="utf-8", errors="replace", env=env)
        self.assertEqual(c.returncode, 0, c.stdout + c.stderr)
        with open(os.path.join(tmp, "SessionDriver.runtimeconfig.json"), "w") as f:
            json.dump({"runtimeOptions": {"tfm": "net10.0", "framework": {"name": "Microsoft.NETCore.App",
                                                                          "version": os.path.basename(shared)}}}, f)
        out = os.path.join(tmp, "out")
        p = subprocess.run([dotnet, exe, out], capture_output=True, encoding="utf-8", env=env)
        self.assertEqual(p.returncode, 0, p.stdout + p.stderr)
        # ended once (the second end is refused), a check after the end is refused, no .tmp file left
        self.assertEqual(p.stdout.split(), ["True", "False", "True", "False"])
        name = R.file_name("tester.mod:x", "main")
        self.assertEqual(name, "tester.mod_x.main.selftest.json")
        running = R.read(os.path.join(out, "running.json"))
        self.assertFalse(running.complete)
        self.assertEqual(running["end"], "running")
        self.assertFalse(running.verdict()[0])
        res = R.read(os.path.join(out, name))
        self.assertTrue(res.complete)
        self.assertEqual((res["exit"], res["end"], res["passed"], res["failed"]), (1, "finished", 2, 1))
        self.assertEqual(res["mod"], {"guid": "tester.mod:x", "name": 'Test "Mod"', "version": "1.2.3", "suites": ["main", "other"]})
        self.assertEqual((res["tubekit"], res["retubed"], res["game"], res["unity"]), ("0.1.0", "0.2.14", "v200596", "6000.3.3f1"))
        self.assertEqual(res["focus_unpauses"], 2)
        self.assertEqual(res["stages"], ["first stage", "second stage"])
        self.assertEqual([c["what"] for c in res.checks], ["a passing check", "a failing check", "a third check"])
        self.assertEqual([c["stage"] for c in res.checks], ["first stage", "first stage", "second stage"])
        bad = res.checks[1]
        self.assertIn("line one\nline two", bad["detail"])
        self.assertIn(chr(0x2028), bad["detail"])
        self.assertIn('a quote " and a backslash \\', bad["detail"])
        self.assertIn(chr(0xE9), bad["detail"])
        self.assertTrue(all(c["seconds"] >= 0 and c["at"] >= 0 for c in res.checks))
        self.assertEqual(res["pictures"], [{"name": "view", "file": "main_view.png", "brightness": 123.456}])
        with open(os.path.join(out, name), encoding="utf-8") as f:
            text = f.read()
        self.assertTrue(text.rstrip().endswith('"complete": true\n}'), text[-80:])
        with open(os.path.join(out, "tester.mod_x.main.selftest.txt"), encoding="utf-8") as f:
            lines = f.read().splitlines()
        self.assertTrue(lines[0].startswith("check 01 PASS a passing check: value 1"), lines)
        self.assertTrue(any(ln.startswith("check 02 FAIL a failing check") for ln in lines), lines)
        self.assertFalse(res.verdict()[0])


if __name__ == "__main__":
    unittest.main()
