"""The stack rule's offline test (src\\Items\\Backend\\Templates\\MagazineStack.cs). Nothing here runs the game or Unity.

    python tests\\stack\\test_stack.py

- The Python reference (stack_ref.py) gives the numbers pinned in vectors\\stack.json (written by make_vectors.py):
  what a package leaves on a template's round list, and where each round, dummy round, and follower is placed.
- With TUBEKIT_RETUBED set to a RETUBED folder: MagazineStack.cs, compiled with StackHarness.cs and the package model on
  RETUBED's .NET, gives the same numbers on every case (0.01 mm, 0.0001 of a quaternion component), and it compiles
  without warnings.
- The Unity package's copy (Editor\\Shared\\MagazineStack.cs) is the original, as tools\\sync_unity_shared.py writes it.
"""
import json
import math
import os
import subprocess
import sys
import tempfile
import shutil
import unittest

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, "..", ".."))
sys.path.insert(0, HERE)
sys.path.insert(0, os.path.join(ROOT, "tools"))
sys.path.insert(0, os.path.join(ROOT, "tests"))
import stack_ref  # noqa: E402
import make_vectors  # noqa: E402

VECTORS = os.path.join(HERE, "vectors", "stack.json")
RULE = os.path.join(ROOT, "src", "Items", "Backend", "Templates", "MagazineStack.cs")
MODEL = [os.path.join(ROOT, "src", "Items", "Backend", n) for n in ("PackageModel.cs", "PackageReader.cs", "PackageJson.cs", os.path.join("Hands", "HandJoints.cs"))]
METERS, QUAT = 1e-5, 1e-4


def load():
    with open(VECTORS, encoding="utf-8") as f:
        return json.load(f)["cases"]


def close(test, want, got, where, tol):
    """want and got alike: numbers within tol, the rest equal"""
    if isinstance(want, list):
        test.assertIsInstance(got, list, where)
        test.assertEqual(len(want), len(got), where)
        for i, (a, b) in enumerate(zip(want, got)):
            close(test, a, b, f"{where}[{i}]", tol)
    elif isinstance(want, dict):
        test.assertIsInstance(got, dict, where)
        test.assertEqual(sorted(want), sorted(got), where)
        for k in want:
            close(test, want[k], got[k], f"{where}.{k}", tol)
    elif isinstance(want, float) and not isinstance(want, bool):
        test.assertAlmostEqual(want, got, delta=tol, msg=where)
    else:
        test.assertEqual(want, got, where)


def same_case(test, want, got):
    test.assertEqual((want["topIgnored"], want["stepsNo"]), (got["topIgnored"], got["stepsNo"]), want["name"])
    close(test, want["applied"], got["applied"], want["name"] + ": applied", METERS)
    test.assertEqual([p["loaded"] for p in want["places"]], [p["loaded"] for p in got["places"]], want["name"])
    for a, b in zip(want["places"], got["places"]):
        close(test, a["at"], b["at"], f"{want['name']} with {a['loaded']} rounds", QUAT)


class Reference(unittest.TestCase):
    def test_vectors_are_the_references(self):
        cases = load()
        self.assertEqual([c["name"] for c in cases], [c[0] for c in make_vectors.CASES])
        for c in cases:
            with self.subTest(c["name"]):
                applied, ignored, steps_no = stack_ref.apply(c["column"], c["package"], c["ownFit"])
                got = {"name": c["name"], "topIgnored": ignored, "stepsNo": steps_no, "applied": make_vectors.r6({k: applied[k] for k in applied}),
                       "places": [{"loaded": p["loaded"], "at": make_vectors.r6(stack_ref.places(applied, p["loaded"]))} for p in c["places"]]}
                same_case(self, c, got)

    def test_what_the_cases_show(self):
        by = {c["name"]: c for c in load()}
        # a full straight column: the last round 9 spacings under the top, the follower just as far under its rest
        s = by["straight"]["places"][-1]["at"]
        self.assertAlmostEqual(s["rounds"][-1][0][1], 0.024 - 9 * 0.0099, places=7)
        self.assertAlmostEqual(s["follower"][0][1], 0.02 - 9 * 0.0099, places=7)
        # the template's straight stack keeps its straight length, a curved one is lengthened by the new rounds' pitch
        self.assertEqual(by["slanted double"]["applied"]["straight"], 0.0)
        self.assertAlmostEqual(by["curved lengthened"]["applied"]["straight"], 0.02 + 10 * 0.0079 * 0.57, places=6)
        # rounds drawn: the package's, and one for a template that drew one
        self.assertEqual(len(by["curved lengthened"]["places"][-1]["at"]["rounds"]), 12)
        self.assertEqual(len(by["draws one"]["places"][-1]["at"]["rounds"]), 1)
        # two columns: the rounds below the straight ones change sides with an odd and an even count, the top two stay in line
        sd = by["slanted double"]["places"]
        self.assertLess(sd[2]["at"]["rounds"][2][0][0] * sd[3]["at"]["rounds"][2][0][0], 0)
        self.assertEqual((sd[3]["at"]["rounds"][0][0][0], sd[3]["at"]["rounds"][1][0][0]), (0.0, 0.0))
        # the curve keeps the template's side, and a top round on the template's fit is ignored
        self.assertLess(by["own drum"]["applied"]["curvature"], 0)
        self.assertTrue(by["top on the template's fit"]["topIgnored"])
        self.assertEqual(by["steps refused"]["stepsNo"], "its stack curves, and top steps take a straight stack")
        self.assertIsNone(by["steps refused"]["applied"]["topSteps"])
        # a moved top round: the top round at its new place
        self.assertEqual(by["own top"]["places"][0]["at"]["rounds"][0][0], [0.0, 0.03, -0.01])
        # format 9: the top round on the template's fit is used, not ignored
        f9 = by["format 9 top on the template's fit"]
        self.assertFalse(f9["topIgnored"])
        self.assertEqual(f9["places"][0]["at"]["rounds"][0][0], [0.0, 0.027, -0.012])
        # a lean forward: each round 1 spacing further down the leaned line, the rounds keep their turn, and the follower
        # stays as far under the last round as without the lean
        lf = by["lean forward"]["places"][-1]["at"]
        k = 9
        self.assertAlmostEqual(lf["rounds"][k][0][1], 0.024 - k * 0.0099 * math.cos(math.radians(6)), places=6)
        self.assertAlmostEqual(lf["rounds"][k][0][2], -0.013 + k * 0.0099 * math.sin(math.radians(6)), places=6)
        self.assertEqual(lf["rounds"][k][1], [0.0, 0.0, 0.0, 1.0])
        straight = by["straight"]["places"][-1]["at"]
        gap_plain = [a - b for a, b in zip(straight["follower"][0], straight["rounds"][-1][0])]
        gap_lean = [a - b for a, b in zip(lf["follower"][0], lf["rounds"][-1][0])]
        for a, b in zip(gap_plain, gap_lean):
            self.assertAlmostEqual(a, b, places=6)
        # a stack that runs along the round has no side to lean to: the line stays
        self.assertEqual(by["lean along the round"]["applied"]["axis"], [0.0, 0.0, 1.0])
        self.assertIsNone(by["follower still"]["places"][0]["at"]["follower"])
        self.assertIsNone(by["places of its own"]["places"][0]["at"])


def retubed():
    return os.environ.get("TUBEKIT_RETUBED")


class SharedCopy(unittest.TestCase):
    def test_the_unity_copy_is_the_original(self):
        import sync_unity_shared
        self.assertIn("src\\Items\\Backend\\Templates\\MagazineStack.cs", sync_unity_shared.ORIGINALS)
        bad = [x for x in sync_unity_shared.differing() if x[0] == "MagazineStack.cs"]
        self.assertEqual(bad, [])


@unittest.skipUnless(retubed(), "set TUBEKIT_RETUBED to a RETUBED folder for the C# side")
class CSharp(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        import build
        from test_api import runtime_dir, tools
        t = tools(retubed())
        rt, ver = runtime_dir(t["dotnet"])
        refs = [os.path.join(rt, f) for f in sorted(os.listdir(rt)) if f.endswith(".dll") and build.is_managed(os.path.join(rt, f))]
        cls.work = tempfile.mkdtemp(prefix="tk_stack_")
        exe = os.path.join(cls.work, "StackHarness.dll")
        ok, errs, warns, text = build.compile_dll(refs, [RULE] + MODEL + [os.path.join(HERE, "StackHarness.cs")], exe, build.find_csc(t["roslyn"]),
                                                  t["dotnet"], extra=["-target:exe", "-langversion:9.0", "-nullable:disable"])
        if not ok:
            raise AssertionError("the harness does not compile:\n" + ("\n".join(errs[:40]) or text))
        cls.warnings = [w for w in warns if "MagazineStack" in w]
        with open(os.path.join(cls.work, "StackHarness.runtimeconfig.json"), "w", encoding="utf-8") as f:
            json.dump({"runtimeOptions": {"tfm": "net" + ver.split(".")[0] + ".0", "framework": {"name": "Microsoft.NETCore.App", "version": ver}}}, f)
        env = dict(os.environ, DOTNET_ROOT=os.path.dirname(t["dotnet"]), DOTNET_MULTILEVEL_LOOKUP="0", DOTNET_ROLL_FORWARD="Major",
                   DOTNET_CLI_TELEMETRY_OPTOUT="1", DOTNET_NOLOGO="1")
        r = subprocess.run([t["dotnet"], exe, VECTORS], capture_output=True, encoding="utf-8", errors="replace", env=env)
        if r.returncode != 0:
            raise AssertionError(r.stdout + r.stderr)
        cls.results = [json.loads(ln) for ln in r.stdout.splitlines() if ln.strip()]

    @classmethod
    def tearDownClass(cls):
        shutil.rmtree(cls.work, ignore_errors=True)

    def test_no_warnings(self):
        self.assertEqual(self.warnings, [])

    def test_same_numbers(self):
        cases = load()
        self.assertEqual([c["name"] for c in cases], [g["name"] for g in self.results])
        for want, got in zip(cases, self.results):
            with self.subTest(want["name"]):
                same_case(self, want, got)


if __name__ == "__main__":
    unittest.main()
