"""The offline test of mod items in the Hub and the Facility. Nothing here runs the game.

    python tests\\vendo\\test_hub.py

It needs a RETUBED folder that has been set up once with mods on, named in the environment:
    TUBEKIT_RETUBED   the RETUBED folder (recompdata\\game, recompdata\\mods\\BepInEx, app\\tools\\roslyn, app\\dotnet)
Without it the compiled checks are skipped, and the source checks still run.

- src\\Vendo\\Backend\\HubMath.cs, compiled with the item package reader and tests\\vendo\\HubOffline.cs on RETUBED's .NET:
  its own checks (the limits are the reader's, the draws are steady and win at the chance's rate, independent between
  items, the Facility levels an author's list names and the warnings for the others, the level unlock with level 1 as
  no gate, the RecyclR's share on the table of the game's prices, and code-made options).
- The draw against a second implementation here (FNV-1a and SplitMix64), and the RecyclR's share against the game's
  rule written here in single precision, on a grid of seeds, items, prices, efficiencies, and loaded rounds.
- The chip roll never draws from the game's random: HubBackend.cs and HubMath.cs name no random of the game, of Unity,
  or of .NET, so a run with the same seed gives the game the same draws whether TubeKit rolls or not.
"""
import json
import os
import re
import struct
import subprocess
import sys
import tempfile
import unittest

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, "..", ".."))
sys.path.insert(0, os.path.join(ROOT, "tools"))
sys.path.insert(0, os.path.join(ROOT, "tests"))
import build  # noqa: E402
from test_api import retubed, runtime_dir, tools  # noqa: E402

BACKEND = os.path.join(ROOT, "src", "Items", "Backend")
SOURCES = [os.path.join(ROOT, "src", "Vendo", "Backend", "HubMath.cs"), os.path.join(BACKEND, "PackageJson.cs"),
           os.path.join(BACKEND, "PackageModel.cs"), os.path.join(BACKEND, "PackageReader.cs"),
           os.path.join(BACKEND, "Hands", "HandJoints.cs"), os.path.join(HERE, "HubOffline.cs")]
M64 = (1 << 64) - 1


# ---------------------------------------------------------------------------------------------- the rules, again
def seed_of(vendo_seed, content_id):
    h = 14695981039346656037
    for b in content_id.encode("utf-8"):
        h ^= b
        h = (h * 1099511628211) & M64
    return h ^ (((vendo_seed & 0xFFFFFFFF) * 0x9E3779B97F4A7C15) & M64)


def mix(z):
    z = (z + 0x9E3779B97F4A7C15) & M64
    z = ((z ^ (z >> 30)) * 0xBF58476D1CE4E5B9) & M64
    z = ((z ^ (z >> 27)) * 0x94D049BB133111EB) & M64
    return z ^ (z >> 31)


def draw(vendo_seed, content_id):
    return (mix(seed_of(vendo_seed, content_id)) >> 11) * (1.0 / 9007199254740992.0)


def f32(x):
    return struct.unpack("<f", struct.pack("<f", x))[0]


def recycle(price, efficiency, rounds=()):
    """the game's RecyclR: the price and the unfired rounds' prices summed, each times the efficiency in single
    precision, cut toward zero"""
    total = list(price)
    for r in rounds:
        total = [a + b for a, b in zip(total, r)]
    e = f32(efficiency)
    return [int(f32(e * f32(float(t)))) for t in total]


def cases():
    ids = ["extref://tubekit.test.hub/Item/HubMag", "extref://tubekit.test.hub/Item/HubRound", "extref://a.b/Item/Ä_ünïcode", ""]
    seeds = [0, 1, -1, 2147483647, -2147483648, 12345, -987654, 31337]
    draws = [{"seed": s, "id": i, "chance": c} for s in seeds for i in ids for c in (0.25, 0.5)]
    prices = [(160, 0, 340), (380, 0, 1900), (260, 300, 100), (50, 0, 50), (0, 0, 0), (30000, 30000, 30000), (1, 1, 1), (7, 13, 999)]
    effs = [0.135, 0.15, 0.17, 0.185, 0.215, 0.25, 0.29, 0.335, 0.385, 0.44, 0.5]
    recycles = []
    for p in prices:
        for e in effs:
            for n in (0, 1, 17, 30):
                recycles.append({"name": "%s at %s with %d rounds" % (p, e, n), "price": list(p), "efficiency": e, "rounds": [[0, 1, 1]] * n})
    return {"draws": draws, "recycles": recycles}


# ---------------------------------------------------------------------------------------------- compile and run
def compile_tool(r, work):
    t = tools(r)
    rt, ver = runtime_dir(t["dotnet"])
    refs = [os.path.join(rt, f) for f in sorted(os.listdir(rt)) if f.endswith(".dll") and build.is_managed(os.path.join(rt, f))]
    exe = os.path.join(work, "HubOffline.dll")
    ok, errs, warns, text = build.compile_dll(refs, SOURCES, exe, build.find_csc(t["roslyn"]), t["dotnet"],
                                              extra=["-target:exe", "-langversion:latest", "-nullable:disable"])
    if not ok:
        raise AssertionError("the offline checks do not compile:\n" + ("\n".join(errs[:40]) or text))
    major = ver.split(".")[0] + ".0"
    with open(os.path.join(work, "HubOffline.runtimeconfig.json"), "w", encoding="utf-8") as f:
        json.dump({"runtimeOptions": {"tfm": "net" + major, "framework": {"name": "Microsoft.NETCore.App", "version": ver}}}, f)
    return exe, warns


def run(r, exe, *args):
    t = tools(r)
    env = dict(os.environ, DOTNET_ROOT=os.path.dirname(t["dotnet"]), DOTNET_MULTILEVEL_LOOKUP="0", DOTNET_ROLL_FORWARD="Major",
               DOTNET_CLI_TELEMETRY_OPTOUT="1", DOTNET_NOLOGO="1")
    return subprocess.run([t["dotnet"], exe] + list(args), capture_output=True, encoding="utf-8", errors="replace", env=env)


@unittest.skipUnless(retubed(), "set TUBEKIT_RETUBED to a RETUBED folder")
class HubOfflineTest(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.work = tempfile.mkdtemp(prefix="tubekit_hub_")
        cls.exe, cls.warns = compile_tool(retubed(), cls.work)
        cls.checks = run(retubed(), cls.exe, "checks")
        print(cls.checks.stdout)
        path = os.path.join(cls.work, "cases.json")
        cls.cases = cases()
        with open(path, "w", encoding="utf-8") as f:
            json.dump(cls.cases, f, ensure_ascii=False)
        res = run(retubed(), cls.exe, path)
        if res.returncode != 0:
            raise AssertionError(res.stdout + res.stderr)
        cls.lines = [json.loads(ln) for ln in res.stdout.splitlines() if ln.strip()]

    def test_compiles_without_warnings(self):
        self.assertEqual(self.warns, [], "\n".join(self.warns))

    def test_own_checks_pass(self):
        failed = [ln for ln in self.checks.stdout.splitlines() if ln.startswith("FAIL")]
        self.assertEqual(failed, [], "\n".join(failed) or self.checks.stdout + self.checks.stderr)
        self.assertEqual(self.checks.returncode, 0, self.checks.stdout + self.checks.stderr)

    def test_draws_match_the_rule_written_here(self):
        got = [x for x in self.lines if x["kind"] == "draw"]
        self.assertEqual(len(got), len(self.cases["draws"]))
        for c, g in zip(self.cases["draws"], got):
            with self.subTest(seed=c["seed"], id=c["id"]):
                self.assertEqual(int(g["mixed"]), mix(seed_of(c["seed"], c["id"])))
                self.assertEqual(g["draw"], draw(c["seed"], c["id"]))
                self.assertEqual(g["wins"], draw(c["seed"], c["id"]) < f32(c["chance"]))

    def test_recycles_match_the_game_rule_written_here(self):
        got = [x for x in self.lines if x["kind"] == "recycle"]
        self.assertEqual(len(got), len(self.cases["recycles"]))
        for c, g in zip(self.cases["recycles"], got):
            with self.subTest(c["name"]):
                self.assertEqual(g["got"], recycle(c["price"], c["efficiency"], c["rounds"]))


class SourceRules(unittest.TestCase):
    def read(self, *rel):
        with open(os.path.join(ROOT, *rel), encoding="utf-8") as f:
            return f.read()

    def test_the_roll_never_draws_the_games_random(self):
        for rel in (("src", "Vendo", "Backend", "HubBackend.cs"), ("src", "Vendo", "Backend", "HubMath.cs")):
            code = "\n".join(ln.split("//")[0] for ln in self.read(*rel).splitlines())
            for word in ("DeterministicRandom", "UnityEngine.Random", "Random.", "System.Random", "new Random", ".random", "deterministicRandom"):
                self.assertNotIn(word, code, "%s draws a random: %s" % (os.path.join(*rel), word))

    def test_the_roll_spends_no_loot_budget(self):
        code = self.read("src", "Vendo", "Backend", "HubBackend.cs")
        self.assertNotIn("RemainingBudget", code)
        self.assertNotIn("MaterialBudget", code)

    def test_the_selling_waits_for_the_saves_switch(self):
        code = self.read("src", "Vendo", "Backend", "HubBackend.cs")
        self.assertRegex(code, r"Selling => Status\.IsAvailable && SaveSwitch\.VaultBooted")
        # every entry point of the game asks Selling, or goes through All(), which does
        for name in ("AfterRewards", "BeforeLevelReward", "Roll"):
            body = code[code.index("static void " + name):]
            body = body[:body.index("\n        }\n")]
            self.assertTrue("Selling" in body or "All()" in body, name)
        self.assertRegex(code, r"internal static List<Sold> All\(\)\s*\{\s*var list = new List<Sold>\(\);\s*if \(!Selling\) return list;")

    def test_props_and_attachments_need_a_price(self):
        code = self.read("src", "Vendo", "Backend", "HubBackend.cs")
        self.assertIn("needsPrice: d.Template == null", code)
        self.assertNotIn("only rounds, magazines, and guns made from a game item are sold yet", code)

    def test_the_recycle_guard_touches_only_tubekit_items(self):
        code = self.read("src", "Vendo", "Backend", "RecycleStrays.cs")
        body = code[code.index("internal static bool IsStray(GameObject go)"):]
        body = body[:body.index("\n        }\n")]
        first = [ln.strip() for ln in body.splitlines() if ln.strip().startswith("if")][0]
        self.assertEqual(first, "if (go == null || go.GetComponent<TubeKitItem>() == null) return false;")


if __name__ == "__main__":
    unittest.main()
