"""`tubekit.py templates` (tools\\tk\\templates.py) and the packagers' rule for template sheets. Nothing here runs the game.

  * the arguments: --ids read and checked, --for reading a package's templates, the default folder (a Unity project's
    UserSettings, else the user folder);
  * the game's run file read, refused when it is not finished, damaged, or newer;
  * the Markdown page of each sample sheet in tests\\sheets\\vectors: the marker line, the parts with their roles, the
    points, and the values;
  * the command against a stand-in game (fake_sheet_game.py): the game's arguments, no installed mod staged, an ID
    without a sheet, a sheet that does not read, a run that did not finish;
  * the mod packager refuses a sheet and its page, and TubeKit's own layout leaves them out.

    python tests\\tools\\test_templates.py
"""
import json
import os
import shutil
import sys
import unittest

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import _env  # noqa: E402

sys.path.insert(0, os.path.join(_env.ROOT, "tests", "testing"))
import test_runner as TR  # noqa: E402

import tubekit  # noqa: E402
from tk import kitpack  # noqa: E402
from tk import package as pkg  # noqa: E402
from tk import templates as T  # noqa: E402
from tk.common import ToolError  # noqa: E402

FAKE = os.path.join(_env.ROOT, "tests", "tools", "fake_sheet_game.py")
VECTORS = os.path.join(_env.ROOT, "tests", "sheets", "vectors")


def write(path, text):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, "w", encoding="utf-8") as f:
        f.write(text)
    return path


class Arguments(unittest.TestCase):
    def setUp(self):
        self.tmp, cleanup = _env.temp("tk_tpl_args_")
        self.addCleanup(cleanup)

    def test_ids(self):
        self.assertEqual(T.parse_ids(" G17Gen3, M4A1,,G17Gen3,extref://footlong.base/Round_9x19mm_FMJ_115gr "),
                         ["G17Gen3", "M4A1", "extref://footlong.base/Round_9x19mm_FMJ_115gr"])
        self.assertEqual(T.parse_ids(None), [])
        for bad in ("G17 Gen3", "-tubekit-selftest", 'a"b', "a;b"):
            with self.subTest(bad), self.assertRaises(ToolError) as e:
                T.parse_ids(bad)
            self.assertEqual(e.exception.code, 2)

    def test_for_package(self):
        items = {"format": "tubekit.items", "version": 2, "items": [
            {"id": "Lamp", "kind": "prop", "name": "Lamp", "nodes": []},
            {"id": "R", "kind": "round", "round": {"template": "Round_9x19mm_FMJ_115gr"}},
            {"id": "M", "kind": "magazine", "magazine": {"template": "GPistol_9mm_17rd_Magazine"}},
            {"id": "G", "kind": "firearm_from_template", "firearm": {"template": "G17Gen3", "shotSoundFrom": "M4A1"}},
            {"id": "G2", "kind": "firearm_from_template", "firearm": {"template": "G17Gen3"}},
            {"id": "Bad", "kind": "magazine", "magazine": None}]}
        write(os.path.join(self.tmp, "pkg", "items.json"), json.dumps(items))
        want = ["Round_9x19mm_FMJ_115gr", "GPistol_9mm_17rd_Magazine", "G17Gen3"]
        self.assertEqual(T.ids_from_package(os.path.join(self.tmp, "pkg")), want)
        self.assertEqual(T.ids_from_package(os.path.join(self.tmp, "pkg", "items.json")), want)
        write(os.path.join(self.tmp, "props", "items.json"), json.dumps({"items": [items["items"][0]]}))
        for folder in ("props", "missing"):
            with self.subTest(folder), self.assertRaises(ToolError):
                T.ids_from_package(os.path.join(self.tmp, folder))
        write(os.path.join(self.tmp, "damaged", "items.json"), "{")
        with self.assertRaises(ToolError):
            T.ids_from_package(os.path.join(self.tmp, "damaged"))

    def test_default_out(self):
        r = TR.make_retubed(os.path.join(self.tmp, "RETUBED"))
        out = T.default_out(r, self.tmp)
        self.assertTrue(out.endswith(os.path.join("TubeKit", "templates", "0.2.14_v200596")), out)
        self.assertFalse(os.path.normcase(out).startswith(os.path.normcase(_env.ROOT)))
        unity = os.path.join(self.tmp, "MyUnityProject")
        for d in ("Assets", "ProjectSettings"):
            os.makedirs(os.path.join(unity, d))
        self.assertEqual(T.default_out(r, unity), os.path.join(unity, "UserSettings", "TubeKit", "templates"))


class RunFileAndPages(unittest.TestCase):
    def setUp(self):
        self.tmp, cleanup = _env.temp("tk_tpl_pages_")
        self.addCleanup(cleanup)

    def run_file(self, **kw):
        data = dict({"format": 1, "kind": "tubekit-template-sheets", "asked": [], "sheets": [], "problems": [], "complete": True}, **kw)
        return write(os.path.join(self.tmp, T.RUN_FILE), json.dumps(data))

    def test_run_file(self):
        self.assertEqual(T.read_run(self.run_file(sheets=[{"id": "x", "file": "x.template.json"}, "junk"],
                                                  problems=["y: no", 5]))["sheets"], [{"id": "x", "file": "x.template.json"}])
        for kw, why in (({"complete": False}, "was not finished"), ({"format": 2}, "newer than"),
                        ({"kind": "tubekit-content"}, "is not a TubeKit template sheets file")):
            with self.subTest(why), self.assertRaises(T.RunError) as e:
                T.read_run(self.run_file(**kw))
            self.assertIn(why, str(e.exception))
        write(os.path.join(self.tmp, T.RUN_FILE), '{"format": 1,')
        with self.assertRaises(T.RunError):
            T.read_run(os.path.join(self.tmp, T.RUN_FILE))
        with self.assertRaises(T.RunError) as e:
            T.read_run(os.path.join(self.tmp, "none", T.RUN_FILE))
        self.assertEqual(str(e.exception), "no templates.json")

    def pages(self):
        for f in os.listdir(VECTORS):
            shutil.copy(os.path.join(VECTORS, f), self.tmp)
        sheets = [{"id": n, "kind": k, "file": n + ".template.json"}
                  for n, k in (("SamplePistol", "firearm"), ("SampleMagazine", "magazine"), ("SampleRound", "round"))]
        pages, bad = T.write_pages(T.read_run(self.run_file(sheets=sheets)), self.tmp)
        self.assertEqual(bad, [])
        self.assertEqual([os.path.basename(p) for p in pages], ["SamplePistol.md", "SampleMagazine.md", "SampleRound.md"])
        out = {}
        for p in pages:
            with open(p, encoding="utf-8") as f:
                out[os.path.basename(p)[:-3]] = f.read()
        return out

    def test_pages(self):
        pages = self.pages()
        gun = pages["SamplePistol"]
        self.assertTrue(gun.startswith(T.MD_MARKER))
        self.assertIn("# SamplePistol: Sample Pistol (gun)", gun)
        self.assertIn("Do not publish it.", gun)
        self.assertIn("| Slide | `Slide` | slide | yes | 0.0000, 0.0300, 0.0200 | 0.0, 0.0, 0.0 |  | "
                      "0.0000, 0.0000, 0.0000 | 0.0260, 0.0300, 0.1900 |  |", gun)
        self.assertIn("| SamplePistol | `` | frame |", gun)
        self.assertIn("| Slide *repeats* | `_Phys/Slide#2` |", gun)
        self.assertIn("capsule r 0.0140 h 0.1000 along y at 0.0000, -0.0500, -0.0400 (solid)", gun)
        self.assertIn("sphere r 0.0070 at 0.0000, 0.0300, 0.1000 (solid, off)", gun)
        self.assertIn("| muzzle | `_Muzzle` | 0.0000, 0.0280, 0.0960 | 0.0, 0.0, 0.0 | firearm.points.muzzle |", gun)
        self.assertIn('| rail:_TopRail | `_TopRail` |', gun)
        self.assertIn('firearm.points["rail:_TopRail"] |', gun)
        self.assertIn("| well | `_Magwell` | 0.0000, -0.0300, -0.0350 | -15.0, 0.0, 0.0 | read only |", gun)
        self.assertIn("| `firearm.slideTravel` | 0.03 | m |", gun)
        self.assertIn("- Fire modes: SemiAuto, Safe", gun)
        self.assertIn("- The action point moves: `Slide`, `Barrel`, `_Muzzle`, `_Chamber`, `_Magwell` (the muzzle", gun)
        self.assertIn("- The muzzle point moves: `_Muzzle`", gun)
        self.assertIn("- Calibers: `RoundType_Sample9`", gun)
        mag = pages["SampleMagazine"]
        self.assertIn("| `magazine.stack.curveRadius` | straight | m |", mag)
        self.assertIn("| top round | | 0.0000, 0.0240, -0.0130 | -18.0, 0.0, 0.0 | magazine.stack.top moves it |", mag)
        self.assertIn("- Follower: `Follower`", mag)
        self.assertIn("- Rounds the template draws in itself: `Follower/DummyRound`", mag)
        self.assertIn("| 1 | 2 | 0.0043, 0.0165, -0.0130 | -18.0, 0.0, 0.0 |", mag)
        self.assertIn("| 2 | 1 | 0.0000, 0.0240, -0.0130 | -18.0, 0.0, 0.0 |", mag)
        self.assertIn("## Problems", mag)
        rnd = pages["SampleRound"]
        self.assertIn("- Live round: `Bullet_Live`, `Case_Live`, box 0.0100, 0.0100, 0.0295 at 0.0000, 0.0000, 0.0147", rnd)
        self.assertIn("| `round.velocity` | 350.5 | m/s |", rnd)
        self.assertIn("damageScale` and `.dragScale` multiply them): 1 and none", rnd)
        self.assertNotIn("## Points", rnd)
        for name, text in pages.items():
            with self.subTest(name):
                self.assertNotIn(";", text.replace("&lt;", "").replace("&gt;", ""))
                self.assertTrue(T.is_sheet_file(os.path.join(self.tmp, name + ".md")))

    def test_bad_sheet_listed(self):
        write(os.path.join(self.tmp, "Bad.template.json"), '{"format": "tubekit.template"}')
        pages, bad = T.write_pages(T.read_run(self.run_file(sheets=[{"id": "Bad", "file": "Bad.template.json"}])), self.tmp)
        self.assertEqual(pages, [])
        self.assertEqual(bad, ["Bad: the sheet does not read: version: must be a whole number, 1 or more."])

    def test_marker_matches_the_reader(self):
        sm = T._sheet_module()
        self.assertEqual(T.MD_MARKER, sm.MD_MARKER)
        self.assertEqual(T.SHEET_SUFFIX, sm.SUFFIX)


class Command(unittest.TestCase):
    def setUp(self):
        self.tmp, cleanup = _env.temp("tk_tpl_cmd_")
        self.addCleanup(cleanup)
        self.r = TR.make_retubed(os.path.join(self.tmp, "RETUBED"))
        self.out = os.path.join(self.tmp, "out")
        old = os.environ.get("FAKE_SHEETS_MODE")
        self.addCleanup(lambda: os.environ.__setitem__("FAKE_SHEETS_MODE", old) if old is not None else os.environ.pop("FAKE_SHEETS_MODE", None))

    def run_cmd(self, mode, *extra):
        os.environ["FAKE_SHEETS_MODE"] = mode
        return tubekit.main(["templates", "--retubed", self.r.root, "--out", self.out, "--window", "normal",
                             "--tubekit", os.path.join(self.r.plugins, "H3VR2-TubeKit", "TubeKit.dll"),
                             "--fake-game", FAKE] + list(extra))

    def args(self):
        with open(os.path.join(self.out, "fake_args.json")) as f:
            return json.load(f)

    def test_sheets(self):
        self.assertEqual(self.run_cmd("write", "--ids", "SamplePistol,SampleRound"), 0)
        for n in ("templates.json", "SamplePistol.template.json", "SamplePistol.md", "SampleRound.template.json", "SampleRound.md",
                  "run.json"):
            self.assertTrue(os.path.isfile(os.path.join(self.out, n)), n)
        args = self.args()
        self.assertEqual(os.path.normcase(args[args.index("-tubekit-template-sheets") + 1]), os.path.normcase(self.out))
        self.assertEqual(args[args.index("-tubekit-template-ids") + 1], "SamplePistol,SampleRound")
        self.assertNotIn("-tubekit-selftest", args)
        self.assertNotIn("-tubekit-content-list", args)
        plugins = os.path.join(self.out, "_stage", "BepInEx", "plugins")
        self.assertFalse(os.path.exists(os.path.join(plugins, "SomeoneElse")))     # the game alone, with TubeKit
        self.assertTrue(os.path.isfile(os.path.join(plugins, "H3VR2-TubeKit", "TubeKit.dll")))
        with open(os.path.join(self.out, "run.json")) as f:
            self.assertEqual(json.load(f)["reason"], "2 sheets, 0 IDs without one")

    def test_an_id_without_a_sheet(self):
        self.assertEqual(self.run_cmd("write", "--ids", "SampleMagazine,Nope"), 1)
        self.assertTrue(os.path.isfile(os.path.join(self.out, "SampleMagazine.md")))
        self.assertFalse(os.path.exists(os.path.join(self.out, "Nope.md")))

    def test_for_a_package(self):
        pkgdir = os.path.join(self.tmp, "items")
        write(os.path.join(pkgdir, "items.json"), json.dumps({"items": [
            {"id": "R", "kind": "round", "round": {"template": "SampleRound"}},
            {"id": "G", "kind": "firearm_from_template", "firearm": {"template": "SamplePistol"}}]}))
        self.assertEqual(self.run_cmd("write", "--ids", "SampleMagazine", "--for", pkgdir), 0)
        args = self.args()
        self.assertEqual(args[args.index("-tubekit-template-ids") + 1], "SampleMagazine,SampleRound,SamplePistol")

    def test_a_sheet_that_does_not_read(self):
        self.assertEqual(self.run_cmd("broken", "--ids", "SamplePistol,SampleRound"), 1)
        self.assertFalse(os.path.exists(os.path.join(self.out, "SamplePistol.md")))
        self.assertTrue(os.path.isfile(os.path.join(self.out, "SampleRound.md")))

    def test_unfinished(self):
        self.assertEqual(self.run_cmd("cut", "--ids", "SamplePistol"), 1)
        self.assertFalse(os.path.exists(os.path.join(self.out, "SamplePistol.md")))

    def test_no_ids(self):
        self.assertEqual(self.run_cmd("write"), 2)
        self.assertEqual(self.run_cmd("write", "--ids", "a b"), 2)
        self.assertFalse(os.path.exists(os.path.join(self.out, "templates.json")))


class Packagers(unittest.TestCase):
    def setUp(self):
        self.tmp, cleanup = _env.temp("tk_tpl_pack_")
        self.addCleanup(cleanup)

    def test_mod_packager_refuses_sheets(self):
        root = os.path.join(self.tmp, "MyMod")
        dll = write(os.path.join(root, "build", "release", "MyMod.dll"), "dll")
        files = [("MyMod.dll", dll)]
        for rel, text in (("notes/G17Gen3.template.json", "{}"), ("notes/G17Gen3.md", "# my own words\n"),
                          ("notes/Lone.md", T.MD_MARKER + " a sheet -->\n"), ("notes/README.md", "# a page of my own\n"),
                          ("data/thing.json", "{}")):
            files.append((rel, write(os.path.join(root, *rel.split("/")), text)))

        class Project:
            pass

        class Retubed:
            def managed(self):
                return None
        p = Project()
        p.root = root
        problems, _ = pkg.check_files(p, files, Retubed(), dll)
        self.assertEqual(sorted(problems), sorted(f"{n}: a template sheet. It describes your own game, so it never ships."
                                                  for n in ("notes/G17Gen3.template.json", "notes/G17Gen3.md", "notes/Lone.md")))

    def test_kit_layout_leaves_sheets_out(self):
        repo = os.path.join(self.tmp, "repo")
        write(os.path.join(repo, "src", "Core", "TubeKitInfo.cs"), 'Version = "1.0.0"')
        write(os.path.join(repo, "python", "tubekit_py", "__init__.py"), "")
        write(os.path.join(repo, "python", "tubekit_py", "G17Gen3.template.json"), "{}")
        write(os.path.join(repo, "python", "tubekit_py", "G17Gen3.md"), "# x\n")
        write(os.path.join(repo, "docs", "TEMPLATE_SHEET.md"), "# The template sheet format\n")
        write(os.path.join(repo, "docs", "schemas", "tubekit.template.v1.json"), "{}")
        write(os.path.join(repo, "docs", "schemas", "M4A1.template.json"), "{}")
        write(os.path.join(repo, "docs", "recipes", "page.md"), T.MD_MARKER + " a sheet -->\n")
        write(os.path.join(repo, "template", "tubekit.json"), "{}")
        write(os.path.join(repo, "template", "notes", "G17Gen3.template.json"), "{}")
        write(os.path.join(repo, "unity", "com.retubed.tubekit", "package.json"), "{}")
        write(os.path.join(repo, "unity", "com.retubed.tubekit", "Editor", "X.template.json"), "{}")
        dll = write(os.path.join(self.tmp, "TubeKit.dll"), "dll")
        dest = kitpack.layout(dll, os.path.join(self.tmp, "H3VR2-TubeKit"), repo=repo)
        got = []
        for dp, _, fns in os.walk(dest):
            got += [os.path.relpath(os.path.join(dp, f), dest).replace(os.sep, "/") for f in fns]
        for kept in ("python/tubekit_py/__init__.py", "docs/TEMPLATE_SHEET.md", "docs/schemas/tubekit.template.v1.json",
                     "template/tubekit.json", "unity/com.retubed.tubekit/package.json", "tools/tk/templates.py"):
            self.assertIn(kept, got)
        self.assertEqual([g for g in got if g.endswith(".template.json") or g.endswith("G17Gen3.md") or g.endswith("page.md")], [])


if __name__ == "__main__":
    unittest.main()
