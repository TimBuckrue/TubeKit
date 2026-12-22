"""The project template, as a person uses it: `tubekit.py new` copies it, the build compiles it with RETUBED's own
compiler against TubeKit.dll, the release build leaves the self-test out, the packager makes the zip, RETUBED's Mods page
code installs and lists it, and `install` puts the build into a RETUBED folder. tools.cmd is run through cmd once.

    set TUBEKIT_RETUBED=<RETUBED folder>    (see _env.py)
    python tests\\tools\\test_template.py
"""
import json
import os
import subprocess
import sys
import time
import unittest
import zipfile

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import _env  # noqa: E402

import tubekit  # noqa: E402
from tk import dllmeta, modbuild, package  # noqa: E402
from tk.common import ToolError  # noqa: E402
from tk.project import Project  # noqa: E402
from tk.retubed import Retubed  # noqa: E402


def make_install_target(root):
    for rel in ("recompdata/mods/BepInEx/core/BepInEx.dll", "recompdata/mods/BepInEx/plugins/H3VR2-TubeKit/TubeKit.dll",
                "recompdata/game/recomp_player.json"):
        p = os.path.join(root, *rel.split("/"))
        os.makedirs(os.path.dirname(p), exist_ok=True)
        with open(p, "w") as f:
            f.write('{"exe": "Game.exe"}' if rel.endswith(".json") else "x")
    return Retubed(root)


@unittest.skipUnless(_env.READY, _env.WHY)
class TemplateTest(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.tmp, cls.cleanup = _env.temp("tk_template_")
        cls.r = _env.retubed()
        cls.tk = _env.tubekit_dll()
        os.environ["TUBEKIT_DLL"] = cls.tk
        _env.use_recomp()
        cls.folder = os.path.join(cls.tmp, "Cool Lights")
        code = tubekit.main(["new", cls.folder, "--author", "tester", "--retubed", cls.r.root])
        assert code == 0
        cls.p = Project.load(cls.folder)
        cls.lines = []
        cls.dev = modbuild.build(cls.p, cls.r, release=False, tubekit=cls.tk, say=cls.lines.append)
        cls.rel = modbuild.build(cls.p, cls.r, release=True, tubekit=cls.tk, say=cls.lines.append)

    @classmethod
    def tearDownClass(cls):
        cls.cleanup()

    def test_new_fills_in_the_names(self):
        p = self.p
        self.assertEqual((p.guid, p.name, p.author, p.assembly, p.package_name, p.version, p.tubekit),
                         ("tester.coollights", "Cool Lights", "tester", "CoolLights", "Cool_Lights", "1.0.0", "0.1.0"))
        self.assertEqual(os.path.normcase(p.retubed), os.path.normcase(self.r.root))
        for f in ("src/CoolLights.cs", "src/SelfTestCoolLights.cs", "CoolLights.csproj", "build.cmd", "tools.cmd",
                  "package.cmd", "test.cmd", "README.md", "LICENSE", ".gitignore"):
            self.assertTrue(os.path.isfile(os.path.join(self.folder, *f.split("/"))), f)
        with open(os.path.join(self.folder, "src", "CoolLights.cs"), encoding="utf-8") as f:
            text = f.read()
        self.assertIn("namespace CoolLights", text)
        self.assertNotIn("MyMod", text)
        self.assertEqual(p.problems(), [])
        self.assertEqual(p.suites(), ["main"])
        self.assertEqual(tubekit.main(["new", self.folder]), 2)          # not empty: refused

    def test_new_sound_mod(self):
        """--sounds: items shipped, the TubeKit that reads sounds.json asked for, and a sounds.json TubeKit's checker takes"""
        import json
        from tk import VERSION
        folder = os.path.join(self.tmp, "Loud Shots")
        self.assertEqual(tubekit.main(["new", folder, "--author", "tester", "--sounds"]), 0)
        p = Project.load(folder)
        self.assertEqual((p.items, p.tubekit), ("items", VERSION))
        self.assertTrue(os.path.isdir(os.path.join(folder, "items", "sounds")))
        with open(os.path.join(folder, "items", "sounds.json"), encoding="utf-8") as f:
            data = json.load(f)
        self.assertEqual((data["format"], data["version"], data["replace"]), ("tubekit.sounds", 1, []))
        sys.path.insert(0, os.path.join(_env.ROOT, "python"))
        from tubekit_py import soundpkg
        doc = soundpkg.check_file(os.path.join(folder, "items", "sounds.json"))
        self.assertIsNone(doc["error"])
        self.assertEqual([m for m in doc["messages"] if m[0] == "error"], [])

    def test_builds(self):
        self.assertTrue(any("0 errors, 0 warnings" in ln for ln in self.lines), self.lines)
        dev = dllmeta.read(self.dev, self.r)
        rel = dllmeta.read(self.rel, self.r)
        self.assertEqual(dev["configuration"], "Development")
        self.assertEqual(rel["configuration"], "Release")
        self.assertIn(("CoolLights", "SelfTests"), dev["types"])
        self.assertFalse([t for t in rel["types"] if t[1].startswith("SelfTest")], rel["types"])
        pl = rel["plugins"][0]
        self.assertEqual((pl["guid"], pl["name"], pl["version"]), ("tester.coollights", "Cool Lights", "1.0.0"))
        self.assertIn(["retubed.tubekit", "0.1.0"], pl["deps"])
        self.assertEqual(rel["company"], "tester")
        self.assertTrue(rel["description"])
        self.assertIn("TubeKit", [n for n, _ in rel["references"]])
        self.assertTrue(os.path.isfile(os.path.join(self.folder, "obj", "ModInfo.cs")))

    def test_package_and_mods_page(self):
        out = os.path.join(self.tmp, "dist1")
        lines = []
        path = package.package(self.p, self.r, out_dir=out, tubekit=self.tk, say=lines.append)
        self.assertEqual(os.path.basename(path), "tester-Cool_Lights-1.0.0.zip")
        with zipfile.ZipFile(path) as z:
            names = z.namelist()
            man = json.loads(z.read("manifest.json"))
            dates = {i.date_time for i in z.infolist()}
        self.assertEqual(names, ["manifest.json", "CoolLights.dll", "README.md", "LICENSE"])
        self.assertEqual(man, {"name": "Cool_Lights", "version_number": "1.0.0", "description": self.p.description,
                               "website_url": "", "dependencies": ["H3VR2-TubeKit-0.1.0"]})
        self.assertEqual(dates, {package.STAMP})
        if self.r.modman():
            self.assertTrue(any("listed as Cool Lights 1.0.0 by tester" in ln for ln in lines), lines)
        # the same files give the same zip
        with open(path, "rb") as f:
            first = f.read()
        time.sleep(1.1)
        again = package.package(self.p, self.r, out_dir=out, build=False, tubekit=self.tk, say=lambda s: None)
        with open(again, "rb") as f:
            self.assertEqual(f.read(), first)

    def test_install(self):
        target = make_install_target(os.path.join(self.tmp, "InstallHere"))
        dest = modbuild.install(self.p, target, self.dev, say=lambda s: None)
        self.assertEqual(os.path.normcase(dest), os.path.normcase(os.path.join(target.plugins, "CoolLights")))
        self.assertTrue(os.path.isfile(os.path.join(dest, "CoolLights.dll")))
        # a copy installed from a zip as well: BepInEx would load both, so it is refused
        other = os.path.join(target.plugins, "tester-Cool_Lights")
        os.makedirs(other)
        with open(os.path.join(other, "CoolLights.dll"), "w") as f:
            f.write("x")
        with self.assertRaises(ToolError) as e:
            modbuild.install(self.p, target, self.dev, say=lambda s: None)
        self.assertIn("Another copy", str(e.exception))

    def test_test_stages_only_the_developer_build(self):
        # after a release build, `test` must stage the developer build alone (build\\release holds the same plugin)
        self.assertTrue(os.path.isfile(self.rel))
        os.environ["FAKE_GAME_MODE"] = "pass"
        out = os.path.join(self.tmp, "testout")
        code = tubekit.main(["test", "--project", self.folder, "--suite", "main", "--out", out, "--window", "normal",
                             "--fake-game", os.path.join(_env.ROOT, "tests", "testing", "fake_game.py")])
        self.assertEqual(code, 0)
        plugins = os.path.join(out, "_stage", "BepInEx", "plugins")
        dlls = sorted(os.path.relpath(p, plugins) for p in __import__("glob").glob(os.path.join(plugins, "**", "*.dll"), recursive=True))
        self.assertEqual(dlls, [os.path.join("CoolLights", "CoolLights.dll"), os.path.join("H3VR2-TubeKit", "TubeKit.dll")])
        # the same TubeKit as the build, with TubeKit's python folder and data file beside it
        tk = os.path.join(plugins, "H3VR2-TubeKit")
        self.assertTrue(os.path.isfile(os.path.join(tk, "python", "tk_run.py")))
        self.assertTrue(os.path.isfile(os.path.join(tk, "python", "tubekit_py", "data", "h3vr_spawner_folders.json")))
        with open(os.path.join(tk, "TubeKit.dll"), "rb") as f, open(self.tk, "rb") as g:
            self.assertEqual(f.read(), g.read())

    def test_same_guid_twice_is_refused(self):
        from tk import runner
        os.environ["FAKE_GAME_MODE"] = "pass"
        twice = os.path.join(self.tmp, "twice")
        os.makedirs(os.path.join(twice, "release"))
        os.makedirs(os.path.join(twice, "copy"))
        import shutil
        shutil.copy2(self.dev, twice)
        shutil.copy2(self.rel, os.path.join(twice, "release"))     # a release folder is never staged
        opts = runner.Options(retubed=self.r, mods=[twice], tubekit=self.tk, request="tester.coollights:main",
                              out=os.path.join(self.tmp, "twiceout"), window="normal",
                              fake_game=os.path.join(_env.ROOT, "tests", "testing", "fake_game.py"))
        code, s = runner.run(opts, say=lambda x: None)
        self.assertEqual(code, 0)
        shutil.copy2(self.rel, os.path.join(twice, "copy"))         # but a second copy elsewhere is
        with self.assertRaises(ToolError) as e:
            runner.run(opts, say=lambda x: None)
        self.assertIn("tester.coollights", str(e.exception))
        self.assertIn("same plugin", str(e.exception))

    @unittest.skipUnless(sys.platform == "win32", "cmd")
    def test_tools_cmd(self):
        env = dict(os.environ, TUBEKIT_TOOLS=os.path.join(_env.ROOT, "tools"), TUBEKIT_DLL=self.tk)
        r = subprocess.run(["cmd", "/c", os.path.join(self.folder, "tools.cmd"), "build", "--release"],
                           capture_output=True, encoding="utf-8", errors="replace", env=env, cwd=self.tmp)
        self.assertEqual(r.returncode, 0, r.stdout + r.stderr)
        self.assertIn("built the release", r.stdout)


if __name__ == "__main__":
    unittest.main()
