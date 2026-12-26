"""The wrist menu module's offline test. Nothing here runs the game.

    python tests\\wristmenu\\test_wristmenu.py

The rules of the module that need no game (the state value TubeKit's page takes, the RETUBED list's screens of five, the
screens of a page's rows, the row to field mapping, the places and the Facility lock, the buttons' checks, and where the
RETUBED tab goes in the tab row) are in src\\WristMenu\\Backend\\WristMenuRules.cs. This test compiles that file with
WristRulesTest.cs on RETUBED's own .NET and runs it.

TubeKit as a client of RETUBED's own wrist page (src\\WristMenu\\Backend\\WristHostClient.cs, with the Settings module's
SettingsBook.cs) runs against host\\WristHandshakeStandIn.cs, a stand-in of RETUBED's handshake compiled as
PortTest.Game.dll, as the real one is named, with host\\WristHostTest.cs.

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

PURE = [os.path.join(ROOT, "src", "WristMenu", "Backend", "WristMenuRules.cs"),
        os.path.join(ROOT, "src", "WristMenu", "Backend", "WristHostClient.cs")]
TEST = os.path.join(HERE, "WristRulesTest.cs")
BOOK = os.path.join(ROOT, "src", "Settings", "Backend", "SettingsBook.cs")
STAND_IN = os.path.join(HERE, "host", "WristHandshakeStandIn.cs")
HOST_TEST = os.path.join(HERE, "host", "WristHostTest.cs")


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
            # code only: the client names RETUBED's assembly in a string, to find it by reflection
            code = re.sub(r'"[^"\n]*"', '""', re.sub(r"//.*", "", text))
            for word in ("UnityEngine", "BepInEx", "Footlong", "PortTest", "TubeMod", "SettingsPage", "SettingsRow"):
                self.assertNotIn(word, code, f"{os.path.basename(path)} names {word}")

    def test_never_state_57(self):
        with open(PURE[0], encoding="utf-8") as f:
            text = f.read()
        self.assertIn("StateBase = 0x54420000", text)


def runtime():
    r = retubed()
    dotnet = os.path.join(r, "app", "dotnet", "dotnet.exe")
    csc = build.find_csc(os.path.join(r, "app", "tools", "roslyn"))
    base = os.path.join(os.path.dirname(dotnet), "shared", "Microsoft.NETCore.App")
    vers = sorted(os.listdir(base), key=lambda v: [int(x) if x.isdigit() else 0 for x in v.split(".")])
    rt, ver = os.path.join(base, vers[-1]), vers[-1]
    refs = [f for f in sorted(glob.glob(os.path.join(rt, "*.dll"))) if build.is_managed(f)]
    return dotnet, csc, refs, ver


def run_exe(test, dotnet, exe, ver):
    major = ver.split(".")[0] + ".0"
    with open(os.path.splitext(exe)[0] + ".runtimeconfig.json", "w", encoding="utf-8") as f:
        json.dump({"runtimeOptions": {"tfm": "net" + major, "framework": {"name": "Microsoft.NETCore.App", "version": ver}}}, f)
    env = dict(os.environ, DOTNET_ROOT=os.path.dirname(dotnet), DOTNET_MULTILEVEL_LOOKUP="0", DOTNET_ROLL_FORWARD="Major",
               DOTNET_CLI_TELEMETRY_OPTOUT="1", DOTNET_NOLOGO="1")
    res = subprocess.run([dotnet, exe], capture_output=True, encoding="utf-8", errors="replace", env=env)
    print(res.stdout.strip())
    test.assertEqual(res.returncode, 0, res.stdout + res.stderr)


@unittest.skipUnless(retubed(), "set TUBEKIT_RETUBED to a RETUBED folder")
class Rules(unittest.TestCase):
    def test_rules(self):
        dotnet, csc, refs, ver = runtime()
        work = tempfile.mkdtemp(prefix="tubekit_wrist_")
        exe = os.path.join(work, "WristRulesTest.dll")
        ok, errs, warns, text = build.compile_dll(refs, PURE[:1] + [TEST], exe, csc, dotnet,
                                                  extra=["-target:exe", "-nullable:disable"])
        self.assertTrue(ok, "the test does not compile:\n" + ("\n".join(errs[:40]) or text))
        self.assertEqual(warns, [], "the test compiles with warnings:\n" + "\n".join(warns))
        run_exe(self, dotnet, exe, ver)


@unittest.skipUnless(retubed(), "set TUBEKIT_RETUBED to a RETUBED folder")
class HostClient(unittest.TestCase):
    def test_client_against_the_stand_in(self):
        dotnet, csc, refs, ver = runtime()
        work = tempfile.mkdtemp(prefix="tubekit_wristhost_")
        host = os.path.join(work, "PortTest.Game.dll")
        ok, errs, warns, text = build.compile_dll(refs, [STAND_IN], host, csc, dotnet, extra=["-nullable:disable"])
        self.assertTrue(ok, "the stand-in does not compile:\n" + ("\n".join(errs[:40]) or text))
        exe = os.path.join(work, "WristHostTest.dll")
        ok, errs, warns, text = build.compile_dll(refs + [host], [PURE[1], BOOK, HOST_TEST], exe, csc, dotnet,
                                                  extra=["-target:exe", "-nullable:disable"])
        self.assertTrue(ok, "the test does not compile:\n" + ("\n".join(errs[:40]) or text))
        self.assertEqual(warns, [], "the test compiles with warnings:\n" + "\n".join(warns))
        run_exe(self, dotnet, exe, ver)

    def test_stand_in_matches_the_design(self):
        """the stand-in has every member the client binds, with the design note's signatures"""
        with open(STAND_IN, encoding="utf-8") as f:
            text = f.read()
        for sig in ("const int Version = 2",
                    "static void Claim(string client, string version)",
                    "static void OnMenu(Action<object> b",
                    "static object AddPage(object menu, string key, string title)",
                    "static object AddRow(object page, string kind, string label, Func<string[]> options, Func<int> get, Action<int> set, Action press)",
                    "static void SetShown(object item, Func<bool> shown)",
                    "static void SetEnabled(object row, Func<bool> enabled, string reason)",
                    "static object AddButton(object menu, string id, string title, Action press)",
                    "static void Remove(object item)",
                    "static void Refresh()",
                    "static bool ShowPage(object menu, object page)",
                    "static void SetOrder(object button, int order)",
                    "static void SetEnabledReason(object row, Func<bool> enabled, Func<string> reason)"):
            self.assertIn(sig, text)


if __name__ == "__main__":
    unittest.main()
