"""The wrist menu module's offline test. Nothing here runs the game.

    python tests\\wristmenu\\test_wristmenu.py

The rules of the module that need no game (the state value TubeKit's page takes, the RETUBED list's screens of five, the
screens of a page's rows, the row to field mapping, the places and the Facility lock, the buttons' checks, and where the
RETUBED tab goes in the tab row) are in src\\WristMenu\\Backend\\WristMenuRules.cs. This test compiles that file with
WristRulesTest.cs on RETUBED's own .NET and runs it.

It needs a RETUBED folder that has been set up once, named in the environment:
    TUBEKIT_RETUBED   the RETUBED folder (app\\tools\\roslyn, app\\dotnet)
Without it the compiled part is skipped. The check that the file stays free of Unity, BepInEx, and the game always runs.
"""
import glob
import json
import os
import re
import subprocess
import sys
import tempfile
import unittest

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, "..", ".."))
sys.path.insert(0, os.path.join(ROOT, "tools"))
import build  # noqa: E402

PURE = [os.path.join(ROOT, "src", "WristMenu", "Backend", "WristMenuRules.cs")]
TEST = os.path.join(HERE, "WristRulesTest.cs")


def retubed():
    return os.environ.get("TUBEKIT_RETUBED")


class PureFiles(unittest.TestCase):
    def test_no_unity_bepinex_or_game(self):
        for path in PURE:
            with open(path, encoding="utf-8") as f:
                text = f.read()
            usings = re.findall(r"^\s*using\s+([\w.]+)\s*;", text, re.M)
            bad = [u for u in usings if not (u == "System" or u.startswith("System."))]
            self.assertEqual(bad, [], f"{os.path.basename(path)} must use System only, it uses {bad}")
            for word in ("UnityEngine", "BepInEx", "Footlong", "PortTest", "TubeMod", "SettingsPage", "SettingsRow"):
                self.assertNotIn(word, re.sub(r"//.*", "", text), f"{os.path.basename(path)} names {word}")

    def test_never_state_57(self):
        with open(PURE[0], encoding="utf-8") as f:
            text = f.read()
        self.assertIn("StateBase = 0x54420000", text)


@unittest.skipUnless(retubed(), "set TUBEKIT_RETUBED to a RETUBED folder")
class Rules(unittest.TestCase):
    def test_rules(self):
        r = retubed()
        dotnet = os.path.join(r, "app", "dotnet", "dotnet.exe")
        csc = build.find_csc(os.path.join(r, "app", "tools", "roslyn"))
        base = os.path.join(os.path.dirname(dotnet), "shared", "Microsoft.NETCore.App")
        vers = sorted(os.listdir(base), key=lambda v: [int(x) if x.isdigit() else 0 for x in v.split(".")])
        rt, ver = os.path.join(base, vers[-1]), vers[-1]
        refs = [f for f in sorted(glob.glob(os.path.join(rt, "*.dll"))) if build.is_managed(f)]
        work = tempfile.mkdtemp(prefix="tubekit_wrist_")
        exe = os.path.join(work, "WristRulesTest.dll")
        ok, errs, warns, text = build.compile_dll(refs, PURE + [TEST], exe, csc, dotnet,
                                                  extra=["-target:exe", "-nullable:disable"])
        self.assertTrue(ok, "the test does not compile:\n" + ("\n".join(errs[:40]) or text))
        self.assertEqual(warns, [], "the test compiles with warnings:\n" + "\n".join(warns))
        major = ver.split(".")[0] + ".0"
        with open(os.path.join(work, "WristRulesTest.runtimeconfig.json"), "w", encoding="utf-8") as f:
            json.dump({"runtimeOptions": {"tfm": "net" + major, "framework": {"name": "Microsoft.NETCore.App", "version": ver}}}, f)
        env = dict(os.environ, DOTNET_ROOT=os.path.dirname(dotnet), DOTNET_MULTILEVEL_LOOKUP="0", DOTNET_ROLL_FORWARD="Major",
                   DOTNET_CLI_TELEMETRY_OPTOUT="1", DOTNET_NOLOGO="1")
        res = subprocess.run([dotnet, exe], capture_output=True, encoding="utf-8", errors="replace", env=env)
        print(res.stdout.strip())
        self.assertEqual(res.returncode, 0, res.stdout + res.stderr)


if __name__ == "__main__":
    unittest.main()
