"""`tubekit.py hands` (tools\\tk\\hands.py) and the packagers' rule for hand sheets. Nothing here runs the game.

  * the arguments: --items and --gloves read and checked, --for reading a package's game items, the default folder
    (a Unity project's UserSettings, else the user folder);
  * the game's hand.json read, refused when it is missing, not finished, or damaged;
  * the Markdown pages of the sample sheet in tests\\hands\\vectors: the marker line, the joints, the models, the grab
    points, the blend IDs, and which shapes are mirrors;
  * the command against a stand-in game (fake_hand_game.py): the game's arguments, an ID without an item, a file that
    does not read, a run that did not finish;
  * the mod packager refuses every file of a hand sheet, and TubeKit's own layout leaves them out.

    python tests\\tools\\test_hands.py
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
from tk import hands as HK  # noqa: E402
from tk import kitpack  # noqa: E402
from tk import package as pkg  # noqa: E402
from tk.common import ToolError  # noqa: E402

FAKE = os.path.join(_env.ROOT, "tests", "tools", "fake_hand_game.py")
VECTORS = os.path.join(_env.ROOT, "tests", "hands", "vectors")


def write(path, text):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, "w", encoding="utf-8") as f:
        f.write(text)
    return path


class Arguments(unittest.TestCase):
    def setUp(self):
        self.tmp, cleanup = _env.temp("tk_hands_args_")
        self.addCleanup(cleanup)

    def test_ids(self):
        self.assertEqual(HK.parse_ids(" G17Gen3, M4A1,,G17Gen3,extref://footlong.base/Shooting Gloves ", "--items"),
                         ["G17Gen3", "M4A1", "extref://footlong.base/Shooting Gloves"])
        self.assertEqual(HK.parse_ids(None, "--items"), [])
        for bad in ("-tubekit-selftest", 'a"b', "a;b", " -x"):
            with self.subTest(bad), self.assertRaises(ToolError) as e:
                HK.parse_ids(bad, "--items")
            self.assertEqual(e.exception.code, 2)
        self.assertEqual(HK.parse_gloves("Gloves_Camo_1,ALL,Shooting Gloves"), ["all", "Gloves_Camo_1", "Shooting Gloves"])
        self.assertEqual(HK.parse_gloves(""), [])

    def test_for_package(self):
        items = {"format": "tubekit.items", "version": 2, "items": [
            {"id": "Lamp", "kind": "prop", "name": "Lamp", "nodes": [],
             "grab": {"points": [{"node": "Body", "copyFrom": "LootItem_JuiceGlass"}, {"copyFrom": "Laser_Nstar"}]}},
            {"id": "Cover", "kind": "attachment", "grab": {"points": [{"copyFrom": "Laser_Nstar", "copyPoint": "_MainGrip"}]}},
            {"id": "R", "kind": "round", "round": {"template": "Round_9x19mm_FMJ_115gr"}},
            {"id": "G", "kind": "firearm_from_template", "firearm": {"template": "G17Gen3"}, "grab": {"points": [{"copyFrom": "M4A1"}]}},
            {"id": "Bare", "kind": "prop", "grab": None}, "junk"]}
        write(os.path.join(self.tmp, "pkg", "items.json"), json.dumps(items))
        want = ["LootItem_JuiceGlass", "Laser_Nstar", "Round_9x19mm_FMJ_115gr", "G17Gen3"]
        self.assertEqual(HK.ids_from_package(os.path.join(self.tmp, "pkg")), want)
        write(os.path.join(self.tmp, "none", "items.json"), json.dumps({"items": [{"id": "Lamp", "kind": "prop"}]}))
        for folder in ("none", "missing"):
            with self.subTest(folder), self.assertRaises(ToolError):
                HK.ids_from_package(os.path.join(self.tmp, folder))

    def test_default_out(self):
        r = TR.make_retubed(os.path.join(self.tmp, "RETUBED"))
        out = HK.default_out(r, self.tmp)
        self.assertTrue(out.endswith(os.path.join("TubeKit", "hands", "0.2.14_v200596")), out)
        self.assertFalse(os.path.normcase(out).startswith(os.path.normcase(_env.ROOT)))
        unity = os.path.join(self.tmp, "MyUnityProject")
        for d in ("Assets", "ProjectSettings"):
            os.makedirs(os.path.join(unity, d))
        self.assertEqual(HK.default_out(r, unity), os.path.join(unity, "UserSettings", "TubeKit", "hands"))


class RunFileAndPages(unittest.TestCase):
    def setUp(self):
        self.tmp, cleanup = _env.temp("tk_hands_pages_")
        self.addCleanup(cleanup)
        for f in os.listdir(VECTORS):
            shutil.copy(os.path.join(VECTORS, f), self.tmp)
        self.run_path = os.path.join(self.tmp, HK.RUN_FILE)

    def test_run_file(self):
        self.assertEqual(HK.summary(HK.read_run(self.run_path)), "2 hand models, 1 item, 1 problem")
        with open(self.run_path, encoding="utf-8") as f:
            doc = json.load(f)
        for change, why in ((dict(complete=False), "was not finished"), (dict(format="tubekit.template"), "is not a TubeKit hand sheet"),
                            (dict(minReader=2), "does not read: minReader: this sheet needs a newer TubeKit")):
            with self.subTest(why), self.assertRaises(HK.RunError) as e:
                HK.read_run(write(os.path.join(self.tmp, "x", HK.RUN_FILE), json.dumps(dict(doc, **change))))
            self.assertIn(why, str(e.exception))
        with self.assertRaises(HK.RunError) as e:
            HK.read_run(write(os.path.join(self.tmp, "cut", HK.RUN_FILE), '{"format": "tubekit.hand",'))
        self.assertEqual(str(e.exception), "hand.json is cut off or damaged")
        with self.assertRaises(HK.RunError) as e:
            HK.read_run(os.path.join(self.tmp, "none", HK.RUN_FILE))
        self.assertEqual(str(e.exception), "no hand.json")

    def test_pages(self):
        pages, bad = HK.write_pages(HK.read_run(self.run_path), self.tmp)
        self.assertEqual(bad, [])
        self.assertEqual([os.path.basename(p) for p in pages], ["hand.md", "SamplePistol.hand.md"])
        with open(pages[0], encoding="utf-8") as f:
            top = f.read()
        with open(pages[1], encoding="utf-8") as f:
            item = f.read()
        self.assertTrue(top.startswith(HK.MD_MARKER) and item.startswith(HK.MD_MARKER))
        self.assertIn("Do not publish it.", top)
        self.assertIn("| `wrist` | Wrist | the grab point | palm |", top)
        self.assertIn("| `index2` | IndexProximal | `index1` | index |", top)
        self.assertIn("times -1, 1, 1, and its rotation's x, y, z, and w times 1, -1, -1, 1.", top)
        self.assertIn("| `bare` | the bare hand | none, the bare hand | left | 5 vertices, 3 triangles | 5 vertices, 3 triangles | SampleSkin |", top)
        self.assertIn("| `SampleGlove` | Sample Glove | SampleGlove | right | none | 5 vertices, 3 triangles | SampleCloth, SampleSkin |", top)
        self.assertIn("| `SamplePistol` | Sample Pistol | 2 | 3 | [SamplePistol.hand.md](SamplePistol.hand.md) |", top)
        self.assertIn("- Nope: the game has no item Nope", top)
        self.assertIn("| SampleSkin | Made/Up Lit | 0.9000, 0.7500, 0.6500, 1.0000 | SampleSkin_Color.hand.png | "
                      "SampleSkin_Normal.hand.png | SampleSkin_Pbr.hand.png (occlusion, roughness, metal, unused) | "
                      "color _BaseColor, baseMap _BaseMap, normalMap _BumpMap, normalScale _BumpScale, packedMap _PbrMap, "
                      "packedScale _OccRoughMetal |", top)
        self.assertIn("# SamplePistol: Sample Pistol (hand shapes)", item)
        self.assertIn("| _MainGrip | `_MainGrip` | yes | 0.0000, -0.0200, -0.0300 | 15.0, 0.0, 0.0 | Point | both | 3 |", item)
        self.assertIn("| `TRIGGER_PRESS` | `_MainGrip` |", item)
        self.assertIn("| main | | | | | | Sample_MainGrip | yes |", item)
        self.assertIn("| 1 | `TRIGGER_TOUCH` | Custom | both | index |  | Sample_TriggerTouch | fingers only |", item)
        self.assertIn("| 2 | `TRIGGER_PRESS` | Custom | both | index | 1 | Sample_TriggerPress | no |", item)
        self.assertIn("| 3 | `MAGRELEASE_TOUCH` | subpose | right | all |  | none |  |", item)
        self.assertIn("| main | | | | | | Sample_Slide | one hand |", item)
        for name, text in (("hand.md", top), ("item", item)):
            with self.subTest(name):
                self.assertNotIn(";", text)
        for p in pages:
            self.assertTrue(HK.is_hand_file(p))

    def test_files_that_do_not_read(self):
        write(os.path.join(self.tmp, "SamplePistol.handitem.json"), '{"format": "tubekit.handitem"}')
        with open(os.path.join(self.tmp, "bare.handmesh"), "ab") as f:
            f.write(b"\x00")
        os.remove(os.path.join(self.tmp, "SampleCloth_Color.hand.png"))
        pages, bad = HK.write_pages(HK.read_run(self.run_path), self.tmp)
        self.assertEqual([os.path.basename(p) for p in pages], ["hand.md"])
        self.assertEqual(bad, ["bare: its hand model does not read: file: there are bytes after the last hand.",
                               "SampleGlove: its maps are missing: SampleCloth_Color.hand.png",
                               "SamplePistol: its file does not read: version: must be a whole number, 1 or more."])

    def test_marker_matches_the_reader(self):
        hs = HK._module()
        self.assertEqual((HK.MD_MARKER, HK.RUN_FILE, HK.ITEM_SUFFIX, HK.MESH_SUFFIX, HK.PAGE_SUFFIX, HK.TEXTURE_SUFFIX),
                         (hs.MD_MARKER, hs.RUN_FILE, hs.ITEM_SUFFIX, hs.MESH_SUFFIX, hs.PAGE_SUFFIX, hs.TEXTURE_SUFFIX))


class Command(unittest.TestCase):
    def setUp(self):
        self.tmp, cleanup = _env.temp("tk_hands_cmd_")
        self.addCleanup(cleanup)
        self.r = TR.make_retubed(os.path.join(self.tmp, "RETUBED"))
        self.out = os.path.join(self.tmp, "out")
        old = os.environ.get("FAKE_HANDS_MODE")
        self.addCleanup(lambda: os.environ.__setitem__("FAKE_HANDS_MODE", old) if old is not None else os.environ.pop("FAKE_HANDS_MODE", None))

    def run_cmd(self, mode, *extra):
        os.environ["FAKE_HANDS_MODE"] = mode
        return tubekit.main(["hands", "--retubed", self.r.root, "--out", self.out, "--window", "normal",
                             "--tubekit", os.path.join(self.r.plugins, "H3VR2-TubeKit", "TubeKit.dll"),
                             "--fake-game", FAKE] + list(extra))

    def args(self):
        with open(os.path.join(self.out, "fake_args.json")) as f:
            return json.load(f)

    def test_sheet(self):
        self.assertEqual(self.run_cmd("write", "--items", "SamplePistol", "--gloves", "Shooting Gloves,all"), 0)
        for n in ("hand.json", "hand.md", "bare.handmesh", "SampleGlove.handmesh", "SamplePistol.handitem.json",
                  "SamplePistol.hand.md", "SampleSkin_Color.hand.png", "run.json"):
            self.assertTrue(os.path.isfile(os.path.join(self.out, n)), n)
        args = self.args()
        self.assertEqual(os.path.normcase(args[args.index("-tubekit-hand-sheet") + 1]), os.path.normcase(self.out))
        self.assertEqual(args[args.index("-tubekit-hand-gloves") + 1], "all,Shooting Gloves")
        self.assertEqual(args[args.index("-tubekit-hand-items") + 1], "SamplePistol")
        self.assertNotIn("-tubekit-hand-no-textures", args)
        for other in ("-tubekit-selftest", "-tubekit-content-list", "-tubekit-template-sheets"):
            self.assertNotIn(other, args)
        plugins = os.path.join(self.out, "_stage", "BepInEx", "plugins")
        self.assertFalse(os.path.exists(os.path.join(plugins, "SomeoneElse")))
        self.assertTrue(os.path.isfile(os.path.join(plugins, "H3VR2-TubeKit", "TubeKit.dll")))
        with open(os.path.join(self.out, "run.json")) as f:
            self.assertEqual(json.load(f)["reason"], "2 hand models, 1 item, 0 problems")

    def test_no_items(self):
        self.assertEqual(self.run_cmd("write", "--no-textures"), 0)
        args = self.args()
        self.assertIn("-tubekit-hand-no-textures", args)
        self.assertNotIn("-tubekit-hand-gloves", args)
        self.assertNotIn("-tubekit-hand-items", args)
        self.assertTrue(os.path.isfile(os.path.join(self.out, "hand.md")))

    def test_an_id_without_an_item(self):
        self.assertEqual(self.run_cmd("write", "--items", "SamplePistol,Nope"), 1)
        self.assertTrue(os.path.isfile(os.path.join(self.out, "SamplePistol.hand.md")))
        self.assertFalse(os.path.exists(os.path.join(self.out, "Nope.hand.md")))

    def test_for_a_package(self):
        pkgdir = os.path.join(self.tmp, "items")
        write(os.path.join(pkgdir, "items.json"), json.dumps({"items": [
            {"id": "C", "kind": "prop", "grab": {"points": [{"copyFrom": "SamplePistol"}]}},
            {"id": "G", "kind": "firearm_from_template", "firearm": {"template": "SampleRifle"}}]}))
        self.assertEqual(self.run_cmd("write", "--items", "SampleKnife", "--for", pkgdir), 1)
        args = self.args()
        self.assertEqual(args[args.index("-tubekit-hand-items") + 1], "SampleKnife,SamplePistol,SampleRifle")

    def test_a_file_that_does_not_read(self):
        self.assertEqual(self.run_cmd("broken", "--items", "SamplePistol"), 1)
        self.assertFalse(os.path.exists(os.path.join(self.out, "SamplePistol.hand.md")))
        self.assertTrue(os.path.isfile(os.path.join(self.out, "hand.md")))

    def test_unfinished(self):
        self.assertEqual(self.run_cmd("cut", "--items", "SamplePistol"), 1)
        self.assertFalse(os.path.exists(os.path.join(self.out, "hand.md")))

    def test_bad_ids(self):
        self.assertEqual(self.run_cmd("write", "--items", "a;b"), 2)
        self.assertEqual(self.run_cmd("write", "--gloves", '"x"'), 2)
        self.assertFalse(os.path.exists(os.path.join(self.out, "hand.json")))


class Packagers(unittest.TestCase):
    def setUp(self):
        self.tmp, cleanup = _env.temp("tk_hands_pack_")
        self.addCleanup(cleanup)

    def test_is_hand_file(self):
        hand = write(os.path.join(self.tmp, "a", "hand.json"), '{"format": "tubekit.hand", "version": 1}')
        other = write(os.path.join(self.tmp, "b", "hand.json"), '{"format": "something else"}')
        self.assertTrue(HK.is_hand_file(hand))
        self.assertFalse(HK.is_hand_file(other))
        for n in ("G17Gen3.handitem.json", "bare.HANDMESH", "G17Gen3.hand.md", "ShootingGlove.hand.png"):
            self.assertTrue(HK.is_hand_file(os.path.join(self.tmp, n)), n)
        self.assertFalse(HK.is_hand_file(write(os.path.join(self.tmp, "notes.md"), "# my notes\n")))
        self.assertTrue(HK.is_hand_file(write(os.path.join(self.tmp, "renamed.md"), HK.MD_MARKER + " a sheet -->\n")))

    def test_mod_packager_refuses_hand_files(self):
        root = os.path.join(self.tmp, "MyMod")
        dll = write(os.path.join(root, "build", "release", "MyMod.dll"), "dll")
        files = [("MyMod.dll", dll)]
        for rel, text in (("notes/hand.json", '{"format": "tubekit.hand"}'), ("notes/bare.handmesh", "TKHM"),
                          ("notes/G17Gen3.handitem.json", "{}"), ("notes/G17Gen3.hand.md", "# x\n"), ("notes/Skin.hand.png", "png"),
                          ("art/skin.png", "png"),
                          ("notes/hand.md", HK.MD_MARKER + " a sheet -->\n"), ("data/hand.json", '{"mine": true}'),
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
        self.assertEqual(sorted(problems), sorted(f"{n}: a hand sheet file. It describes your own game, so it never ships."
                                                  for n in ("notes/hand.json", "notes/bare.handmesh", "notes/G17Gen3.handitem.json",
                                                            "notes/G17Gen3.hand.md", "notes/hand.md", "notes/Skin.hand.png")))

    def test_kit_layout_leaves_hand_files_out(self):
        repo = os.path.join(self.tmp, "repo")
        write(os.path.join(repo, "src", "Core", "TubeKitInfo.cs"), 'Version = "0.2.0"')
        write(os.path.join(repo, "python", "tubekit_py", "__init__.py"), "")
        write(os.path.join(repo, "python", "tubekit_py", "hand.json"), '{"format": "tubekit.hand"}')
        write(os.path.join(repo, "python", "tubekit_py", "bare.handmesh"), "TKHM")
        write(os.path.join(repo, "docs", "HAND_SHEET.md"), "# The hand sheet format\n")
        write(os.path.join(repo, "docs", "schemas", "tubekit.hand.v1.json"), "{}")
        write(os.path.join(repo, "docs", "schemas", "G17Gen3.handitem.json"), "{}")
        write(os.path.join(repo, "docs", "recipes", "page.md"), HK.MD_MARKER + " a sheet -->\n")
        write(os.path.join(repo, "template", "tubekit.json"), "{}")
        write(os.path.join(repo, "template", "notes", "G17Gen3.hand.md"), "# x\n")
        write(os.path.join(repo, "unity", "com.retubed.tubekit", "package.json"), "{}")
        write(os.path.join(repo, "unity", "com.retubed.tubekit", "Editor", "x.handmesh"), "TKHM")
        write(os.path.join(repo, "unity", "com.retubed.tubekit", "Editor", "x.hand.png"), "png")
        dll = write(os.path.join(self.tmp, "TubeKit.dll"), "dll")
        dest = kitpack.layout(dll, os.path.join(self.tmp, "H3VR2-TubeKit"), repo=repo)
        got = []
        for dp, _, fns in os.walk(dest):
            got += [os.path.relpath(os.path.join(dp, f), dest).replace(os.sep, "/") for f in fns]
        for kept in ("python/tubekit_py/__init__.py", "docs/HAND_SHEET.md", "docs/schemas/tubekit.hand.v1.json",
                     "template/tubekit.json", "unity/com.retubed.tubekit/package.json", "tools/tk/hands.py"):
            self.assertIn(kept, got)
        self.assertEqual([g for g in got if g.endswith((".handmesh", ".handitem.json", ".hand.md", ".hand.png", "/hand.json", "page.md"))], [])


if __name__ == "__main__":
    unittest.main()
