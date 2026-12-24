"""`tubekit.py items`, --item-sheets on `templates` and `hands` (tools\\tk\\itemsheet.py), and the packagers' rule for
item sheets. Nothing here runs the game.

  * the arguments: --ids read and checked, --for reading a package's skins, game parts, and templates, the default
    folder (a Unity project's UserSettings, else the user folder);
  * the game's itemsheet.json read, refused when it is missing, not finished, or damaged;
  * the Markdown page of the sample item in tests\\itemsheet\\vectors: the marker line, the materials, the renderers,
    and the paths a game part may name;
  * the command against a stand-in game (fake_item_game.py): the game's arguments, an ID without an item, a mesh file
    that does not read, a run that did not finish, no pictures;
  * `templates --item-sheets` and `hands --item-sheets`: both sheets in one start of the stand-in, and an item sheet's
    problem makes the command fail;
  * the mod packager refuses every file of an item sheet, and TubeKit's own layout leaves them out.

    python tests\\tools\\test_itemsheet_tool.py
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
from tk import itemsheet as IS  # noqa: E402
from tk import kitpack  # noqa: E402
from tk import package as pkg  # noqa: E402
from tk.common import ToolError  # noqa: E402

HERE = os.path.dirname(os.path.abspath(__file__))
FAKE = os.path.join(HERE, "fake_item_game.py")
FAKE_HANDS = os.path.join(HERE, "fake_hand_game.py")
FAKE_SHEETS = os.path.join(HERE, "fake_sheet_game.py")
VECTORS = os.path.join(_env.ROOT, "tests", "itemsheet", "vectors")


def write(path, text):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, "w", encoding="utf-8") as f:
        f.write(text)
    return path


class Arguments(unittest.TestCase):
    def setUp(self):
        self.tmp, cleanup = _env.temp("tk_items_args_")
        self.addCleanup(cleanup)

    def test_ids(self):
        self.assertEqual(IS.parse_ids(" G17Gen3, M4A1,,G17Gen3 "), ["G17Gen3", "M4A1"])
        self.assertEqual(IS.parse_ids(None), [])
        for bad in ("-tubekit-selftest", 'a"b', "a;b"):
            with self.subTest(bad), self.assertRaises(ToolError) as e:
                IS.parse_ids(bad)
            self.assertEqual(e.exception.code, 2)
            self.assertIn("--ids:", str(e.exception))

    def test_for_package(self):
        items = {"format": "tubekit.items", "version": 8, "minReader": 8, "items": [
            {"id": "Box", "kind": "prop", "nodes": [{"name": "A"}, {"name": "S", "gamePart": {"item": "G17Gen3", "part": "Slide"}},
                                                    {"name": "M", "gamePart": {"item": "M4A1"}}, "junk"]},
            {"id": "R", "kind": "round", "round": {"template": "Round_9x19mm_FMJ_115gr"}},
            {"id": "G", "kind": "firearm_from_template", "firearm": {"template": "G17Gen3"}}, "junk"],
            "skins": [{"id": "A", "items": ["G22Gen3", "G17Gen3"]}, {"id": "B", "items": "nope"}, 3]}
        write(os.path.join(self.tmp, "pkg", "items.json"), json.dumps(items))
        self.assertEqual(IS.ids_from_package(os.path.join(self.tmp, "pkg")),
                         ["G22Gen3", "G17Gen3", "M4A1", "Round_9x19mm_FMJ_115gr"])
        write(os.path.join(self.tmp, "none", "items.json"), json.dumps({"items": [{"id": "Lamp", "kind": "prop"}]}))
        for folder in ("none", "missing"):
            with self.subTest(folder), self.assertRaises(ToolError):
                IS.ids_from_package(os.path.join(self.tmp, folder))

    def test_default_out(self):
        r = TR.make_retubed(os.path.join(self.tmp, "RETUBED"))
        out = IS.default_out(r, self.tmp)
        self.assertTrue(out.endswith(os.path.join("TubeKit", "items", "0.2.14_v200596")), out)
        self.assertFalse(os.path.normcase(out).startswith(os.path.normcase(_env.ROOT)))
        unity = os.path.join(self.tmp, "MyUnityProject")
        for d in ("Assets", "ProjectSettings"):
            os.makedirs(os.path.join(unity, d))
        self.assertEqual(IS.default_out(r, unity), os.path.join(unity, "UserSettings", "TubeKit", "items"))


class RunFileAndPages(unittest.TestCase):
    def setUp(self):
        self.tmp, cleanup = _env.temp("tk_items_pages_")
        self.addCleanup(cleanup)
        for f in os.listdir(VECTORS):
            shutil.copy(os.path.join(VECTORS, f), self.tmp)
        self.run_path = os.path.join(self.tmp, IS.RUN_FILE)

    def test_run_file(self):
        self.assertEqual(IS.summary(IS.read_run(self.run_path)), "1 item sheet, 1 problem")
        with open(self.run_path, encoding="utf-8") as f:
            doc = json.load(f)
        for change, why in ((dict(complete=False), "itemsheet.json was not finished"),
                            (dict(format="tubekit.item"), "itemsheet.json is not a TubeKit item sheet"),
                            (dict(minReader=2), "does not read: minReader: this sheet needs a newer TubeKit")):
            with self.subTest(why), self.assertRaises(IS.RunError) as e:
                IS.read_run(write(os.path.join(self.tmp, "x", IS.RUN_FILE), json.dumps(dict(doc, **change))))
            self.assertIn(why, str(e.exception))
        with self.assertRaises(IS.RunError) as e:
            IS.read_run(write(os.path.join(self.tmp, "cut", IS.RUN_FILE), '{"format": "tubekit.itemsheet",'))
        self.assertEqual(str(e.exception), "itemsheet.json is cut off or damaged")
        with self.assertRaises(IS.RunError) as e:
            IS.read_run(os.path.join(self.tmp, "none", IS.RUN_FILE))
        self.assertEqual(str(e.exception), "no itemsheet.json")

    def test_page(self):
        pages, bad = IS.write_pages(IS.read_run(self.run_path), self.tmp)
        self.assertEqual(bad, [])
        self.assertEqual([os.path.basename(p) for p in pages], ["SamplePistol.item.md"])
        with open(pages[0], encoding="utf-8") as f:
            page = f.read()
        self.assertTrue(page.startswith(IS.MD_MARKER))
        self.assertIn("Do not publish it.", page)
        self.assertIn("# SamplePistol: Sample Pistol (item sheet)", page)
        self.assertIn("| `SamplePistol` | Shader Graphs/Footlong Standard | SamplePistol_BC | 2048 x 2048 | yes | Frame, Slide |", page)
        self.assertIn("| `SampleMetal` | Shader Graphs/Footlong Standard | none |  | yes | Slide |", page)
        self.assertIn("| `SampleSight` | Made/Up Lens | SampleSight_BC | 512 x 512 | no | Slide/Sight |", page)
        self.assertIn("| `Slide` | SampleSlide | 4 | 2 | SamplePistol, SampleMetal | yes |", page)
        self.assertIn("- `\"\"` (the whole item)\n- `Frame`\n- `Slide`\n- `Slide/Sight`\n", page)
        self.assertNotIn(";", page)
        self.assertTrue(IS.is_item_sheet_file(pages[0]))

    def test_files_that_do_not_read(self):
        with open(os.path.join(self.tmp, "SamplePistol.1.itemmesh"), "ab") as f:
            f.write(b"\x00")
        pages, bad = IS.write_pages(IS.read_run(self.run_path), self.tmp)
        self.assertEqual(pages, [])
        self.assertEqual(bad, ["SamplePistol: its meshes do not read: SamplePistol.1.itemmesh: file: there are bytes after the last hand."])
        write(os.path.join(self.tmp, "SamplePistol.item.json"), '{"format": "tubekit.item"}')
        pages, bad = IS.write_pages(IS.read_run(self.run_path), self.tmp)
        self.assertEqual(bad, ["SamplePistol: its file does not read: version: must be a whole number, 1 or more."])

    def test_missing_picture(self):
        os.remove(os.path.join(self.tmp, "SamplePistol.SampleSight_BC.item.png"))
        pages, bad = IS.write_pages(IS.read_run(self.run_path), self.tmp)
        self.assertEqual(len(pages), 1)
        self.assertEqual(bad, ["SamplePistol: its pictures are missing: SamplePistol.SampleSight_BC.item.png"])

    def test_names_match_the_reader(self):
        m = IS._module()
        self.assertEqual((IS.RUN_FILE, IS.ITEM_SUFFIX, IS.MESH_SUFFIX, IS.PICTURE_SUFFIX, IS.PAGE_SUFFIX, IS.MD_MARKER),
                         (m.RUN_FILE, m.ITEM_SUFFIX, m.MESH_SUFFIX, m.PICTURE_SUFFIX, m.PAGE_SUFFIX, m.MD_MARKER))


class Command(unittest.TestCase):
    def setUp(self):
        self.tmp, cleanup = _env.temp("tk_items_cmd_")
        self.addCleanup(cleanup)
        self.r = TR.make_retubed(os.path.join(self.tmp, "RETUBED"))
        self.out = os.path.join(self.tmp, "out")
        self.items = os.path.join(self.tmp, "items")
        for k in ("FAKE_ITEMS_MODE", "FAKE_HANDS_MODE", "FAKE_SHEETS_MODE"):
            old = os.environ.get(k)
            self.addCleanup(lambda k=k, old=old: os.environ.__setitem__(k, old) if old is not None else os.environ.pop(k, None))

    def tk(self, command, fake, out, *extra):
        return tubekit.main([command, "--retubed", self.r.root, "--out", out, "--window", "normal",
                             "--tubekit", os.path.join(self.r.plugins, "H3VR2-TubeKit", "TubeKit.dll"),
                             "--fake-game", fake] + list(extra))

    def run_items(self, mode, *extra):
        os.environ["FAKE_ITEMS_MODE"] = mode
        return self.tk("items", FAKE, self.items, *extra)

    def item_args(self):
        with open(os.path.join(self.items, "fake_item_args.json")) as f:
            return json.load(f)

    def test_sheet(self):
        self.assertEqual(self.run_items("write", "--ids", "SamplePistol"), 0)
        for n in ("itemsheet.json", "SamplePistol.item.json", "SamplePistol.item.md", "SamplePistol.0.itemmesh",
                  "SamplePistol.SamplePistol_BC.item.png", "run.json"):
            self.assertTrue(os.path.isfile(os.path.join(self.items, n)), n)
        args = self.item_args()
        self.assertEqual(os.path.normcase(args[args.index("-tubekit-item-sheet") + 1]), os.path.normcase(self.items))
        self.assertEqual(args[args.index("-tubekit-item-ids") + 1], "SamplePistol")
        self.assertNotIn("-tubekit-item-no-textures", args)
        for other in ("-tubekit-selftest", "-tubekit-content-list", "-tubekit-template-sheets", "-tubekit-hand-sheet"):
            self.assertNotIn(other, args)
        with open(os.path.join(self.items, "run.json")) as f:
            self.assertEqual(json.load(f)["reason"], "1 item sheet, 0 problems")

    def test_no_textures(self):
        self.assertEqual(self.run_items("write", "--ids", "SamplePistol", "--no-textures"), 0)
        self.assertIn("-tubekit-item-no-textures", self.item_args())
        self.assertFalse(os.path.exists(os.path.join(self.items, "SamplePistol.SamplePistol_BC.item.png")))

    def test_an_id_without_an_item(self):
        self.assertEqual(self.run_items("write", "--ids", "SamplePistol,Nope"), 1)
        self.assertTrue(os.path.isfile(os.path.join(self.items, "SamplePistol.item.md")))

    def test_for_a_package(self):
        pkgdir = os.path.join(self.tmp, "pkg")
        write(os.path.join(pkgdir, "items.json"), json.dumps({"version": 8, "items": [], "skins": [{"items": ["SampleRifle"]}]}))
        self.assertEqual(self.run_items("write", "--ids", "SamplePistol", "--for", pkgdir), 1)
        args = self.item_args()
        self.assertEqual(args[args.index("-tubekit-item-ids") + 1], "SamplePistol,SampleRifle")

    def test_broken_mesh(self):
        self.assertEqual(self.run_items("broken", "--ids", "SamplePistol"), 1)
        self.assertFalse(os.path.exists(os.path.join(self.items, "SamplePistol.item.md")))

    def test_unfinished(self):
        self.assertEqual(self.run_items("cut", "--ids", "SamplePistol"), 1)
        self.assertFalse(os.path.exists(os.path.join(self.items, "SamplePistol.item.md")))

    def test_no_ids(self):
        self.assertEqual(self.run_items("write"), 2)
        self.assertEqual(self.run_items("write", "--ids", "a;b"), 2)
        self.assertFalse(os.path.exists(os.path.join(self.items, "itemsheet.json")))

    def test_hands_with_item_sheets(self):
        os.environ["FAKE_HANDS_MODE"] = "write"
        os.environ["FAKE_ITEMS_MODE"] = "write"
        self.assertEqual(self.tk("hands", FAKE_HANDS, self.out, "--items", "SamplePistol", "--item-sheets", "--items-out", self.items), 0)
        with open(os.path.join(self.out, "fake_args.json")) as f:
            args = json.load(f)
        self.assertIn("-tubekit-hand-sheet", args)
        self.assertEqual(args[args.index("-tubekit-item-ids") + 1], "SamplePistol")
        self.assertTrue(os.path.isfile(os.path.join(self.out, "SamplePistol.hand.md")))
        self.assertTrue(os.path.isfile(os.path.join(self.items, "SamplePistol.item.md")))
        with open(os.path.join(self.out, "run.json")) as f:
            self.assertEqual(json.load(f)["reason"], "2 hand models, 1 item, 0 problems, 1 item sheet, 0 problems")

    def test_hands_without_item_sheets(self):
        os.environ["FAKE_HANDS_MODE"] = "write"
        self.assertEqual(self.tk("hands", FAKE_HANDS, self.out, "--items", "SamplePistol", "--items-out", self.items), 0)
        with open(os.path.join(self.out, "fake_args.json")) as f:
            self.assertNotIn("-tubekit-item-sheet", json.load(f))
        self.assertFalse(os.path.exists(self.items))

    def test_hands_item_sheet_unfinished(self):
        os.environ["FAKE_HANDS_MODE"] = "write"
        os.environ["FAKE_ITEMS_MODE"] = "cut"
        self.assertEqual(self.tk("hands", FAKE_HANDS, self.out, "--items", "SamplePistol", "--item-sheets", "--items-out", self.items), 1)
        with open(os.path.join(self.out, "run.json")) as f:
            self.assertEqual(json.load(f)["reason"], "itemsheet.json was not finished")

    def test_templates_with_item_sheets(self):
        os.environ["FAKE_SHEETS_MODE"] = "write"
        os.environ["FAKE_ITEMS_MODE"] = "write"
        self.assertEqual(self.tk("templates", FAKE_SHEETS, self.out, "--ids", "SamplePistol", "--item-sheets", "--items-out", self.items), 0)
        self.assertTrue(os.path.isfile(os.path.join(self.out, "SamplePistol.template.json")))
        self.assertTrue(os.path.isfile(os.path.join(self.items, "SamplePistol.item.md")))
        # a template the item stand-in does not have: an item sheet's problem fails the command
        self.assertEqual(self.tk("templates", FAKE_SHEETS, self.out, "--ids", "SamplePistol,SampleRound", "--item-sheets",
                                 "--items-out", self.items), 1)


class Packagers(unittest.TestCase):
    def setUp(self):
        self.tmp, cleanup = _env.temp("tk_items_pack_")
        self.addCleanup(cleanup)

    def test_is_item_sheet_file(self):
        self.assertTrue(IS.is_item_sheet_file(write(os.path.join(self.tmp, "a", "itemsheet.json"), '{"format": "tubekit.itemsheet"}')))
        self.assertFalse(IS.is_item_sheet_file(write(os.path.join(self.tmp, "b", "itemsheet.json"), '{"format": "mine"}')))
        self.assertTrue(IS.is_item_sheet_file(write(os.path.join(self.tmp, "G17Gen3.item.json"), '{\n "format": "tubekit.item",\n "version": 1}')))
        self.assertFalse(IS.is_item_sheet_file(write(os.path.join(self.tmp, "mine.item.json"), '{"format": "something"}')))
        for n in ("G17Gen3.0.ITEMMESH", "G17Gen3.G17Gen3_BC.item.png", "G17Gen3.item.md"):
            self.assertTrue(IS.is_item_sheet_file(os.path.join(self.tmp, n)), n)
        self.assertFalse(IS.is_item_sheet_file(write(os.path.join(self.tmp, "notes.md"), "# my notes\n")))
        self.assertTrue(IS.is_item_sheet_file(write(os.path.join(self.tmp, "renamed.md"), IS.MD_MARKER + " a sheet -->\n")))
        self.assertFalse(IS.is_item_sheet_file(write(os.path.join(self.tmp, "items.json"), '{"format": "tubekit.items"}')))

    def test_mod_packager_refuses_item_sheet_files(self):
        root = os.path.join(self.tmp, "MyMod")
        dll = write(os.path.join(root, "build", "release", "MyMod.dll"), "dll")
        files = [("MyMod.dll", dll)]
        for rel, text in (("notes/itemsheet.json", '{"format": "tubekit.itemsheet"}'), ("notes/G17Gen3.0.itemmesh", "TKHM"),
                          ("notes/G17Gen3.item.json", '{"format": "tubekit.item"}'), ("notes/G17Gen3.item.md", "# x\n"),
                          ("notes/G17Gen3.G17Gen3_BC.item.png", "png"), ("notes/page.md", IS.MD_MARKER + " a sheet -->\n"),
                          ("items/items.json", '{"format": "tubekit.items"}'), ("art/skin.png", "png"),
                          ("notes/README.md", "# a page of my own\n")):
            files.append((rel, write(os.path.join(root, *rel.split("/")), text)))

        class Project:
            pass

        class Retubed:
            def managed(self):
                return None
        p = Project()
        p.root = root
        problems, _ = pkg.check_files(p, files, Retubed(), dll)
        self.assertEqual(sorted(problems), sorted(
            f"{n}: an item sheet file. It describes your own game and holds its art, so it never ships."
            for n in ("notes/itemsheet.json", "notes/G17Gen3.0.itemmesh", "notes/G17Gen3.item.json", "notes/G17Gen3.item.md",
                      "notes/G17Gen3.G17Gen3_BC.item.png", "notes/page.md")))

    def test_kit_layout_leaves_item_sheet_files_out(self):
        repo = os.path.join(self.tmp, "repo")
        write(os.path.join(repo, "src", "Core", "TubeKitInfo.cs"), 'Version = "1.0.0"')
        write(os.path.join(repo, "python", "tubekit_py", "__init__.py"), "")
        write(os.path.join(repo, "python", "tubekit_py", "itemsheet.json"), '{"format": "tubekit.itemsheet"}')
        write(os.path.join(repo, "python", "tubekit_py", "G17Gen3.0.itemmesh"), "TKHM")
        write(os.path.join(repo, "docs", "ITEM_SHEET.md"), "# The item sheet format\n")
        write(os.path.join(repo, "docs", "schemas", "G17Gen3.item.json"), '{"format": "tubekit.item"}')
        write(os.path.join(repo, "docs", "recipes", "page.md"), IS.MD_MARKER + " a sheet -->\n")
        write(os.path.join(repo, "template", "tubekit.json"), "{}")
        write(os.path.join(repo, "template", "notes", "G17Gen3.item.md"), "# x\n")
        write(os.path.join(repo, "unity", "com.retubed.tubekit", "package.json"), "{}")
        write(os.path.join(repo, "unity", "com.retubed.tubekit", "Editor", "x.itemmesh"), "TKHM")
        write(os.path.join(repo, "unity", "com.retubed.tubekit", "Editor", "x.G_BC.item.png"), "png")
        dll = write(os.path.join(self.tmp, "TubeKit.dll"), "dll")
        dest = kitpack.layout(dll, os.path.join(self.tmp, "H3VR2-TubeKit"), repo=repo)
        got = []
        for dp, _, fns in os.walk(dest):
            got += [os.path.relpath(os.path.join(dp, f), dest).replace(os.sep, "/") for f in fns]
        for kept in ("python/tubekit_py/__init__.py", "docs/ITEM_SHEET.md", "template/tubekit.json",
                     "unity/com.retubed.tubekit/package.json", "tools/tk/itemsheet.py"):
            self.assertIn(kept, got)
        self.assertEqual([g for g in got if g.endswith((".itemmesh", ".item.json", ".item.md", ".item.png", "/itemsheet.json", "page.md"))], [])


if __name__ == "__main__":
    unittest.main()
