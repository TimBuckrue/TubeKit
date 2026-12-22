"""TubeKit's offline test: it compiles TubeKit with no warnings, and its public API is the one checked in.

    python tests\\test_api.py                 run the test
    python tests\\test_api.py --update        write the current API to tests\\api\\TubeKit.api.txt (after a change
                                             you mean to make; review the diff before committing it)

It needs a RETUBED folder that has been set up once with mods on, named in the environment:
    TUBEKIT_RETUBED   the RETUBED folder (recompdata\\game, recompdata\\mods\\BepInEx, app\\tools\\roslyn, app\\dotnet)
Without it the test is skipped. Nothing here runs the game.

The listing (tests\\ApiListing.cs, run on RETUBED's .NET) reads TubeKit.dll's metadata: one line per public type and
member, sorted. A change to the public API changes the listing, so it fails this test until the listing is updated on
purpose. The test also fails when a public signature names a type of the game (Footlong) or of RETUBED (PortTest):
mods see only TubeKit's own types, Unity's, BepInEx's, and .NET's.
"""
import difflib
import glob
import json
import os
import subprocess
import sys
import tempfile
import unittest

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, ".."))
sys.path.insert(0, os.path.join(ROOT, "tools"))
import build  # noqa: E402

LISTING = os.path.join(HERE, "api", "TubeKit.api.txt")
FORBIDDEN = ("Footlong", "PortTest", "FistVR")


def retubed():
    return os.environ.get("TUBEKIT_RETUBED")


def tools(r):
    return dict(game=os.path.join(r, "recompdata", "game"), bepinex=os.path.join(r, "recompdata", "mods", "BepInEx"),
                roslyn=os.path.join(r, "app", "tools", "roslyn"), dotnet=os.path.join(r, "app", "dotnet", "dotnet.exe"))


def runtime_dir(dotnet):
    """the newest Microsoft.NETCore.App of RETUBED's .NET, and its version"""
    base = os.path.join(os.path.dirname(dotnet), "shared", "Microsoft.NETCore.App")
    vers = sorted(os.listdir(base), key=lambda v: [int(x) if x.isdigit() else 0 for x in v.split(".")])
    return os.path.join(base, vers[-1]), vers[-1]


def listing(r, work):
    """(build warnings, the API listing text) of a fresh build of TubeKit"""
    t = tools(r)
    out = os.path.join(work, "TubeKit.dll")
    ok, errs, warns, text = build.compile_dll(build.references(t["game"], t["bepinex"]), build.sources(), out,
                                              build.find_csc(t["roslyn"]), t["dotnet"], doc=os.path.join(work, "TubeKit.xml"))
    if not ok:
        raise AssertionError("TubeKit does not compile:\n" + ("\n".join(errs[:40]) or text))
    rt, ver = runtime_dir(t["dotnet"])
    refs = [f for f in sorted(glob.glob(os.path.join(rt, "*.dll"))) if build.is_managed(f)]
    tool = os.path.join(work, "ApiListing.dll")
    ok2, errs2, _, text2 = build.compile_dll(refs, [os.path.join(HERE, "ApiListing.cs")], tool, build.find_csc(t["roslyn"]),
                                             t["dotnet"], extra=["-target:exe", "-langversion:latest", "-nullable:disable"])
    if not ok2:
        raise AssertionError("the listing tool does not compile:\n" + ("\n".join(errs2[:40]) or text2))
    major = ver.split(".")[0] + ".0"
    with open(os.path.join(work, "ApiListing.runtimeconfig.json"), "w", encoding="utf-8") as f:
        json.dump({"runtimeOptions": {"tfm": "net" + major, "framework": {"name": "Microsoft.NETCore.App", "version": ver}}}, f)
    env = dict(os.environ, DOTNET_ROOT=os.path.dirname(t["dotnet"]), DOTNET_MULTILEVEL_LOOKUP="0", DOTNET_ROLL_FORWARD="Major",
               DOTNET_CLI_TELEMETRY_OPTOUT="1", DOTNET_NOLOGO="1")
    res = subprocess.run([t["dotnet"], tool, out], capture_output=True, encoding="utf-8", errors="replace", env=env)
    if res.returncode != 0:
        raise AssertionError("the listing tool failed:\n" + res.stdout + res.stderr)
    return warns, res.stdout.replace("\r\n", "\n")


@unittest.skipUnless(retubed(), "set TUBEKIT_RETUBED to a RETUBED folder")
class ApiTest(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.work = tempfile.mkdtemp(prefix="tubekit_api_")
        cls.warns, cls.text = listing(retubed(), cls.work)

    def test_no_warnings(self):
        self.assertEqual(self.warns, [], "TubeKit compiles with warnings:\n" + "\n".join(self.warns))

    def test_listing_unchanged(self):
        self.assertTrue(os.path.isfile(LISTING), f"no {LISTING}: run python tests\\test_api.py --update")
        with open(LISTING, encoding="utf-8") as f:
            want = f.read().replace("\r\n", "\n")
        if want != self.text:
            diff = "".join(difflib.unified_diff(want.splitlines(True), self.text.splitlines(True), "checked in", "built", n=0))
            self.fail("TubeKit's public API changed. If you meant it, run python tests\\test_api.py --update and "
                      "review the diff.\n" + diff[:8000])

    def test_no_game_types(self):
        bad = [ln for ln in self.text.splitlines() if any(w in ln for w in FORBIDDEN)]
        self.assertEqual(bad, [], "public signatures name game or RETUBED types:\n" + "\n".join(bad))


def main():
    if "--update" in sys.argv:
        r = retubed()
        if not r:
            sys.exit("set TUBEKIT_RETUBED to a RETUBED folder")
        warns, text = listing(r, tempfile.mkdtemp(prefix="tubekit_api_"))
        os.makedirs(os.path.dirname(LISTING), exist_ok=True)
        with open(LISTING, "w", encoding="utf-8", newline="\n") as f:
            f.write(text)
        print(f"{LISTING}: {len(text.splitlines())} lines; {len(warns)} build warnings")
        return 0
    unittest.main(argv=[sys.argv[0]] + [a for a in sys.argv[1:] if a != "--update"])


if __name__ == "__main__":
    sys.exit(main())
