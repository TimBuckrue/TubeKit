"""The packager refuses what must not ship. Each test starts from a good mod made from the template and breaks one
thing: a name, a stale or developer DLL, a version, the TubeKit dependency, a file of the game or BepInEx, a build
leftover, the cache, content marked as not the author's own, a path that leaves the folder, a size limit, and the first
game's code.

    set TUBEKIT_RETUBED=<RETUBED folder>    (see _env.py)
    python tests\\tools\\test_package.py
"""
import glob
import json
import os
import shutil
import sys
import time
import unittest

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import _env  # noqa: E402

import tubekit  # noqa: E402
from tk import dllmeta, modbuild, package  # noqa: E402
from tk.common import ToolError  # noqa: E402
from tk.project import Project  # noqa: E402


@unittest.skipUnless(_env.READY, _env.WHY)
class PackageRefusals(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.tmp, cls.cleanup = _env.temp("tk_pkg_")
        cls.r = _env.retubed()
        cls.tk = _env.tubekit_dll()
        _env.use_recomp()
        cls.good = os.path.join(cls.tmp, "Good")
        assert tubekit.main(["new", cls.good, "--name", "Good Mod", "--author", "tester", "--retubed", cls.r.root]) == 0
        cls.n = 0

    @classmethod
    def tearDownClass(cls):
        cls.cleanup()

    def copy(self):
        type(self).n += 1
        d = os.path.join(self.tmp, f"case{self.n}")
        shutil.copytree(self.good, d)
        return d

    def edit_json(self, d, **kw):
        p = os.path.join(d, "tubekit.json")
        with open(p, encoding="utf-8") as f:
            data = json.load(f)
        data.update(kw)
        with open(p, "w", encoding="utf-8") as f:
            json.dump(data, f)

    def edit_source(self, d, old, new):
        p = glob.glob(os.path.join(d, "src", "GoodMod.cs"))[0]
        with open(p, encoding="utf-8") as f:
            text = f.read()
        self.assertIn(old, text)
        with open(p, "w", encoding="utf-8") as f:
            f.write(text.replace(old, new))

    def refused(self, d, *expect, build=True):
        p = Project.load(d)
        with self.assertRaises(ToolError) as e:
            package.package(p, self.r, out_dir=os.path.join(d, "dist"), build=build, tubekit=self.tk, say=lambda s: None)
        msg = str(e.exception)
        for x in expect:
            self.assertIn(x, msg)
        self.assertFalse(glob.glob(os.path.join(d, "dist", "*.zip")), "a zip was made")
        return msg

    def test_good(self):
        d = self.copy()
        p = Project.load(d)
        path = package.package(p, self.r, out_dir=os.path.join(d, "dist"), tubekit=self.tk, say=lambda s: None)
        self.assertTrue(os.path.isfile(path))

    def test_author_rule(self):
        d = self.copy()
        self.edit_json(d, author="some-one")
        self.refused(d, '"namespace"')
        d = self.copy()
        self.edit_json(d, author="Some One", namespace="bad-team")
        self.refused(d, '"namespace"')

    def test_namespace(self):
        # a team's name as the zip's first part and its plugins folder; the Mods page still names the person
        d = self.copy()
        self.edit_json(d, author="Some One", namespace="H3VR2")
        p = Project.load(d)
        lines = []
        path = package.package(p, self.r, out_dir=os.path.join(d, "dist"), tubekit=self.tk, say=lines.append)
        self.assertEqual(os.path.basename(path), "H3VR2-Good_Mod-1.0.0.zip")
        self.assertEqual(dllmeta.read(p.dll(True), self.r)["company"], "Some One")
        if self.r.modman():
            self.assertTrue(any("listed as Good Mod 1.0.0 by Some One" in ln for ln in lines), lines)

    def test_version_rule(self):
        d = self.copy()
        self.edit_json(d, version="1.0")
        self.refused(d, '"version"')

    def test_stale_dll(self):
        d = self.copy()
        p = Project.load(d)
        modbuild.build(p, self.r, release=True, tubekit=self.tk, say=lambda s: None)
        time.sleep(1.1)
        src = glob.glob(os.path.join(d, "src", "*.cs"))[0]
        os.utime(src, None)
        self.refused(d, "older than", build=False)

    def test_developer_build(self):
        d = self.copy()
        p = Project.load(d)
        dev = modbuild.build(p, self.r, release=False, tubekit=self.tk, say=lambda s: None)
        os.makedirs(os.path.dirname(p.dll(True)), exist_ok=True)
        shutil.copy2(dev, p.dll(True))
        self.refused(d, "not the release build", "holds the self-test", build=False)

    def test_version_mismatch(self):
        d = self.copy()
        p = Project.load(d)
        modbuild.build(p, self.r, release=True, tubekit=self.tk, say=lambda s: None)
        self.edit_json(d, version="1.1.0")
        self.refused(d, "version 1.0.0", build=False)

    def test_no_tubekit_dependency(self):
        d = self.copy()
        self.edit_source(d, "    [BepInDependency(TubeKitInfo.Guid, ModInfo.TubeKit)]\n", "")
        self.refused(d, "has no [BepInDependency")

    def test_dependency_without_minimum(self):
        d = self.copy()
        self.edit_source(d, "[BepInDependency(TubeKitInfo.Guid, ModInfo.TubeKit)]", "[BepInDependency(TubeKitInfo.Guid)]")
        self.refused(d, "no minimum version")

    def test_dependency_other_minimum(self):
        d = self.copy()
        self.edit_source(d, "[BepInDependency(TubeKitInfo.Guid, ModInfo.TubeKit)]", '[BepInDependency(TubeKitInfo.Guid, "0.9.0")]')
        self.refused(d, "asks for TubeKit 0.9.0, tubekit.json says 1.0.0")

    def test_newer_than_built_against(self):
        d = self.copy()
        self.edit_json(d, tubekit="9.0.0")
        self.refused(d, "newer than the TubeKit it was built against")

    def test_game_and_bepinex_files(self):
        d = self.copy()
        managed = self.r.managed()
        shutil.copy2(os.path.join(managed, "UnityEngine.CoreModule.dll"), os.path.join(d, "Renamed.dll"))
        for n in ("UnityPlayer.dll", "0Harmony.dll", "winhttp.dll", "TubeKit.dll"):
            with open(os.path.join(d, n), "w") as f:
                f.write("x")
        self.edit_json(d, package={"name": "Good_Mod", "files": ["README.md", "Renamed.dll", "UnityPlayer.dll",
                                                                  "0Harmony.dll", "winhttp.dll", "TubeKit.dll"]})
        msg = self.refused(d, "Renamed.dll: a copy of a file of the game", "UnityPlayer.dll", "0Harmony.dll", "winhttp.dll")
        self.assertIn("TubeKit.dll", msg)

    def test_leftovers_and_cache(self):
        d = self.copy()
        os.makedirs(os.path.join(d, "cache"))
        os.makedirs(os.path.join(d, "extra", "obj"))
        for rel in ("cache/data.bin", "notes.tmp", "extra/obj/x.txt"):
            with open(os.path.join(d, *rel.split("/")), "w") as f:
                f.write("x")
        self.edit_json(d, package={"name": "Good_Mod", "files": ["README.md", "cache", "notes.tmp", "extra"]})
        self.refused(d, "cache/data.bin", "notes.tmp: a build leftover", "extra/obj/x.txt")

    def test_not_the_authors_own(self):
        d = self.copy()
        os.makedirs(os.path.join(d, "items"))
        with open(os.path.join(d, "items", "items.json"), "w") as f:
            json.dump({"format": "tubekit.items", "version": 1, "items": [], "shareable": False}, f)
        self.edit_json(d, items="items")
        self.refused(d, "not the author's own")

    def campaigns_folder(self, d, text):
        os.makedirs(os.path.join(d, "items"))
        with open(os.path.join(d, "items", "campaigns.json"), "w", encoding="utf-8") as f:
            f.write(text)
        self.edit_json(d, items="items")

    def test_campaigns_only(self):
        # an items folder with a campaigns.json and no item package is packaged, with no manifest.json
        d = self.copy()
        self.campaigns_folder(d, json.dumps({"format": "tubekit.campaigns", "version": 1, "campaigns": [
            {"id": "Short", "name": "Short", "loadouts": [{"game": "FLoadout_0_Scavenger"}],
             "stages": [{"level": "FLevel_Bunker4_Habs"}]}]}))
        p = Project.load(d)
        path = package.package(p, self.r, out_dir=os.path.join(d, "dist"), tubekit=self.tk, say=lambda s: None)
        import zipfile
        with zipfile.ZipFile(path) as z:
            self.assertIn("items/campaigns.json", z.namelist())

    def test_campaigns_only_with_a_mistake(self):
        d = self.copy()
        self.campaigns_folder(d, json.dumps({"format": "tubekit.campaigns", "version": 1, "campaigns": [
            {"id": "Short", "name": "Short", "loadouts": [{"game": "FLoadout_0_Scavenger"}], "stages": []}]}))
        self.refused(d, "items: campaigns.json: campaign Short: stages is empty.")

    def test_empty_items_folder(self):
        d = self.copy()
        os.makedirs(os.path.join(d, "items"))
        with open(os.path.join(d, "items", "notes.txt"), "w") as f:
            f.write("x")
        self.edit_json(d, items="items")
        self.refused(d, 'the folder items holds no items.json or campaigns.json')

    def test_converter_marker(self):
        d = self.copy()
        os.makedirs(os.path.join(d, "items"))
        with open(os.path.join(d, "items", "tubekit.origin.json"), "w") as f:
            json.dump({"format": "tubekit.origin", "version": 1, "shippable": False,
                       "sources": [{"id": "game", "kind": "h3vr", "own": False, "what": "H3VR"}],
                       "reason": "It holds content converted from H3VR, which is not the mod author's own."}, f)
        self.edit_json(d, items="items")
        self.refused(d, "items/tubekit.origin.json: It holds content converted from H3VR")
        with open(os.path.join(d, "items", "tubekit.origin.json"), "w") as f:
            f.write("{not json")
        self.refused(d, "cannot be read")

    def test_path_outside(self):
        d = self.copy()
        with open(os.path.join(self.tmp, "outside.txt"), "w") as f:
            f.write("x")
        self.edit_json(d, package={"name": "Good_Mod", "files": ["README.md", "../outside.txt"]})
        self.refused(d, "leaves the mod's folder")

    def test_link(self):
        d = self.copy()
        target = os.path.join(self.tmp, "linked.txt")
        with open(target, "w") as f:
            f.write("x")
        try:
            os.symlink(target, os.path.join(d, "link.txt"))
        except OSError:
            self.skipTest("this account cannot make links")
        self.edit_json(d, package={"name": "Good_Mod", "files": ["README.md", "link.txt"]})
        self.refused(d, "a link")

    def test_size_limit(self):
        d = self.copy()
        old = package.MAX_ONE
        package.MAX_ONE = 10
        try:
            self.refused(d, "512 MB a file")
        finally:
            package.MAX_ONE = old

    def test_first_game_code(self):
        d = self.copy()
        p = Project.load(d)
        dll = modbuild.build(p, self.r, release=True, tubekit=self.tk, say=lambda s: None)
        real = dllmeta.read

        def fake(path, r):
            info = real(path, r)
            if os.path.normcase(path) == os.path.normcase(dll):
                info["first_game"] = True
            return info
        dllmeta.read = fake
        try:
            self.refused(d, "FistVR", build=False)
        finally:
            dllmeta.read = real


if __name__ == "__main__":
    unittest.main()
