"""The Vendo module's offline test. Nothing here runs the game.

    python tests\\vendo\\test_vendo.py                     run the test
    python tests\\vendo\\test_vendo.py --dll <TubeKit.dll>  also check a TubeKit.dll you built already

It needs a RETUBED folder that has been set up once with mods on, named in the environment:
    TUBEKIT_RETUBED   the RETUBED folder (recompdata\\game, recompdata\\mods\\BepInEx, app\\tools\\roslyn, app\\dotnet)
Without it the test is skipped.

It compiles src\\Vendo\\Backend\\VendoMath.cs and VendoHomeRules.cs (the module's rules, free of Unity and the game)
with VendoOffline.cs and runs it on RETUBED's .NET: picture framing, composition, and the squeeze for pictures drawn true
to 3:1, picture file names and the cache rule, folder IDs and paths on a small tree of folders written in the test,
the listing states, the main page buttons' places, checks, order, and scrolling, and the first game's category table
(src\\Vendo\\h3vr_spawner_folders.json: its references well formed. Whether each folder exists, the vendo suite checks in
the game). When TubeKit builds (or --dll names a build), the folder text parser and the
Tasks module's cache check are run in the built library too.
"""
import json
import os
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

MATH = os.path.join(ROOT, "src", "Vendo", "Backend", "VendoMath.cs")
RULES = os.path.join(ROOT, "src", "Vendo", "Backend", "VendoHomeRules.cs")
TABLE = os.path.join(ROOT, "src", "Vendo", "h3vr_spawner_folders.json")


def given_dll():
    if "--dll" in sys.argv:
        i = sys.argv.index("--dll")
        if i + 1 < len(sys.argv):
            return os.path.abspath(sys.argv[i + 1])
    return None


def run_checks(r, work, dll):
    t = tools(r)
    rt, ver = runtime_dir(t["dotnet"])
    refs = [f for f in sorted(os.listdir(rt)) if f.endswith(".dll")]
    refs = [os.path.join(rt, f) for f in refs if build.is_managed(os.path.join(rt, f))]
    exe = os.path.join(work, "VendoOffline.dll")
    ok, errs, warns, text = build.compile_dll(refs, [MATH, RULES, os.path.join(HERE, "VendoOffline.cs")], exe, build.find_csc(t["roslyn"]),
                                              t["dotnet"], extra=["-target:exe", "-langversion:latest", "-nullable:disable"])
    if not ok:
        raise AssertionError("the offline checks do not compile:\n" + ("\n".join(errs[:40]) or text))
    major = ver.split(".")[0] + ".0"
    with open(os.path.join(work, "VendoOffline.runtimeconfig.json"), "w", encoding="utf-8") as f:
        json.dump({"runtimeOptions": {"tfm": "net" + major, "framework": {"name": "Microsoft.NETCore.App", "version": ver}}}, f)
    env = dict(os.environ, DOTNET_ROOT=os.path.dirname(t["dotnet"]), DOTNET_MULTILEVEL_LOOKUP="0", DOTNET_ROLL_FORWARD="Major",
               DOTNET_CLI_TELEMETRY_OPTOUT="1", DOTNET_NOLOGO="1")
    args = [t["dotnet"], exe, TABLE] + ([dll] if dll else [])
    res = subprocess.run(args, capture_output=True, encoding="utf-8", errors="replace", env=env)
    return warns, res.returncode, res.stdout + res.stderr


def built_dll(r, work):
    """a fresh TubeKit.dll, or None when TubeKit does not build now (another module mid-change)"""
    t = tools(r)
    out = os.path.join(work, "TubeKit.dll")
    ok, errs, _, _ = build.compile_dll(build.references(t["game"], t["bepinex"]), build.sources(), out,
                                       build.find_csc(t["roslyn"]), t["dotnet"])
    if not ok:
        print("TubeKit does not build now, so the checks of the built library are skipped:\n  " + "\n  ".join(errs[:5]))
        return None
    return out


@unittest.skipUnless(retubed(), "set TUBEKIT_RETUBED to a RETUBED folder")
class VendoOfflineTest(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        work = tempfile.mkdtemp(prefix="tubekit_vendo_")
        dll = given_dll() or built_dll(retubed(), work)
        cls.warns, cls.code, cls.out = run_checks(retubed(), work, dll)
        print(cls.out)

    def test_compiles_without_warnings(self):
        self.assertEqual(self.warns, [], "\n".join(self.warns))

    def test_every_check_passes(self):
        failed = [ln for ln in self.out.splitlines() if ln.startswith("FAIL")]
        self.assertEqual(failed, [], "\n".join(failed) or self.out)
        self.assertEqual(self.code, 0, self.out)

    def test_table_is_plain_json(self):
        with open(TABLE, encoding="utf-8") as f:
            doc = json.load(f)
        self.assertEqual(doc["format"], "tubekit.h3vr_spawner_folders")
        self.assertEqual(doc["version"], 1)


if __name__ == "__main__":
    unittest.main(argv=[sys.argv[0]] + [a for a in sys.argv[1:] if a != "--dll" and not a.lower().endswith(".dll")])
