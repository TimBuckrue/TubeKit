"""The tools behind TubeKit 4 Weenies: the callout drawer (tools\\docs\\annotate.py), the shot list
(tools\\docs\\shots.json, tools\\docs\\shots.py), and the whole-tree checker (tools\\docs\\check_weenies.py). Offline, needs
Pillow (RETUBED's Python has it).

    python tests\\docs\\test_weenies_tools.py
"""
import argparse
import json
import math
import os
import shutil
import sys
import tempfile
import unittest

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, "..", ".."))
sys.path.insert(0, os.path.join(ROOT, "tools", "docs"))
sys.dont_write_bytecode = True

from PIL import Image  # noqa: E402

import annotate as A  # noqa: E402
import check_weenies as C  # noqa: E402
import shots as S  # noqa: E402


def two_tone(w=800, h=400):
    """left half black, right half white"""
    im = Image.new("RGB", (w, h), (0, 0, 0))
    im.paste((255, 255, 255), (w // 2, 0, w, h))
    return im


def near(c, want, tol=60):
    return all(abs(a - b) <= tol for a, b in zip(c, want))


class SpecTest(unittest.TestCase):
    def test_good_spec(self):
        spec = {"marks": [{"box": [10, 10, 50, 20], "n": 1}, {"at": [5, 5], "n": 2},
                          {"arrow": [[0, 0], [10, 10]]}], "crop": [0, 0, 100, 100], "dim": [10, 10, 50, 20]}
        self.assertEqual(A.problems(spec, (200, 200)), [])

    def test_bad_specs(self):
        cases = [
            ({"marks": [{"box": [0, 0, 10, 10], "at": [1, 1], "n": 1}]}, "exactly one"),
            ({"marks": [{"at": [1, 1]}]}, "needs n"),
            ({"marks": [{"at": [1, 1], "n": 1}, {"at": [2, 2], "n": 1}]}, "used twice"),
            ({"marks": [{"at": [1, 1], "n": 1}, {"at": [2, 2], "n": 3}]}, "no gap"),
            ({"marks": [{"box": [0, 0, 0, 10], "n": 1}]}, "above 0"),
            ({"marks": [{"box": [0, 0, 5, 5], "n": 1, "badge": "middle"}]}, "badge must be"),
            ({"units": "cm"}, "units"),
            ({"dim_amount": 2}, "dim_amount"),
            ({"colour": 1}, "unknown key"),
            ({"crop": [150, 0, 100, 100]}, "outside"),
        ]
        for spec, words in cases:
            p = A.problems(spec, (200, 200))
            self.assertTrue(any(words in x for x in p), f"{spec}: {p}")

    def test_target_must_exist(self):
        self.assertTrue(A.problems({"crop": "nope"}, None, {"there": [0, 0, 1, 1]}))
        self.assertEqual(A.problems({"crop": "there"}, None, {"there": [0, 0, 1, 1]}), [])


class ResolveTest(unittest.TestCase):
    def test_crop_scale_and_transform(self):
        res = A.resolve({"crop": [100, 50, 2400, 600], "marks": []}, (3000, 1000))
        size, to, s = A.layout(res)
        self.assertEqual(size, (1200, 300))
        self.assertAlmostEqual(s, 0.5)
        self.assertEqual(to(100, 50), (0, 0))
        self.assertEqual(to(2500, 650), (1200, 300))

    def test_never_scaled_up(self):
        size, _, s = A.layout(A.resolve({"marks": []}, (400, 300)))
        self.assertEqual((size, s), ((400, 300), 1.0))

    def test_crop_pad_stays_inside(self):
        res = A.resolve({"crop": [10, 10, 50, 50], "crop_pad": 20}, (100, 100))
        self.assertEqual(res["crop"], [0, 0, 80, 80])

    def test_points_and_targets(self):
        side = {"pixelsPerPoint": 1.5, "targets": {"button": [10, 20, 30, 40]}}
        res = A.resolve({"units": "pt", "marks": [{"box": "button", "n": 1}, {"at": [10, 10], "n": 2}]},
                        (600, 600), side)
        self.assertEqual(res["marks"][0]["box"], [15, 30, 45, 60])
        self.assertEqual(res["marks"][1]["at"], [15, 15])

    def test_fractions(self):
        res = A.resolve({"units": "frac", "marks": [{"at": [0.5, 0.25], "n": 1}]}, (800, 400))
        self.assertEqual(res["marks"][0]["at"], [400, 100])


class RenderTest(unittest.TestCase):
    def test_box_reads_on_dark_and_light(self):
        out = A.render(two_tone(), {"marks": [{"box": [100, 100, 150, 100]}, {"box": [550, 100, 150, 100]}]})
        self.assertEqual(out.size, (800, 400))
        for x in (100, 550):                               # the accent just outside each box's left edge, half way down
            c = out.getpixel((x - A.STROKE // 2, 150))
            self.assertTrue(near(c, A.ACCENT), f"accent at {x}: {c}")
        # the halo outside the line on white is dark, so the line has an edge on light backgrounds
        self.assertLess(sum(out.getpixel((550 - A.STROKE - A.HALO_EXTRA + 1, 150))), 3 * 160)

    def test_the_border_never_covers_what_the_box_frames(self):
        im = two_tone()
        out = A.render(im, {"marks": [{"box": [100, 100, 150, 100], "n": 1, "badge": "tl"},
                                      {"box": [550, 100, 150, 100], "n": 2, "badge": "right"}]})
        for x0 in (100, 550):
            for x in range(x0, x0 + 150):
                for y in (100, 150, 199):
                    self.assertEqual(out.getpixel((x, y)), im.getpixel((x, y)), (x, y))

    def test_a_box_at_the_edge_widens_the_picture_in_its_own_color(self):
        im = Image.new("RGB", (400, 200), (30, 40, 50))
        im.paste((220, 220, 220), (0, 50, 60, 70))          # text at the very left edge
        out = A.render(im, {"marks": [{"box": [0, 45, 70, 30], "n": 1, "badge": "left"}]})
        e = A.STROKE + A.HALO_EXTRA
        left = out.size[0] - 400
        self.assertGreaterEqual(left, e + A.BADGE + A.HALO_EXTRA)
        self.assertEqual(out.size[1], 200)
        self.assertEqual(out.getpixel((1, 190)), (30, 40, 50))          # the margin, in the picture's own color
        for x in range(0, 60):                                         # the text is whole, moved right by the margin
            self.assertEqual(out.getpixel((left + x, 60)), (220, 220, 220), x)
        self.assertEqual(A.covers(im, {"marks": [{"box": [0, 45, 70, 30], "n": 1, "badge": "left"}]}), [])

    def test_the_margins_keep_to_the_widest_a_page_allows(self):
        im = Image.new("RGB", (2400, 300), (30, 40, 50))
        out = A.render(im, {"marks": [{"box": [0, 100, 2400, 50], "n": 1, "badge": "left"}]})
        self.assertLessEqual(out.size[0], A.MAX_WIDTH)

    def test_a_picture_without_marks_is_its_capture(self):
        im = two_tone()
        self.assertEqual(list(A.render(im, {"marks": []}).getdata()), list(im.getdata()))
        self.assertEqual(list(A.render(im, {"crop": [10, 10, 300, 200]}).getdata()),
                         list(im.crop((10, 10, 310, 210)).getdata()))

    def test_covers_finds_text_under_a_border_and_a_badge(self):
        im = Image.new("RGB", (600, 300), (40, 40, 40))
        for x in range(100, 300, 6):                          # a word right above the box: strokes of a light text
            im.paste((210, 210, 210), (x, 88, x + 2, 97))
            im.paste((210, 210, 210), (x, 92, x + 5, 94))
        box = {"box": [100, 100, 300, 60], "n": 1, "badge": "right"}
        got = A.covers(im, {"marks": [box]})
        self.assertEqual([(n, w) for n, w, _ in got], [(1, "border")])
        moved = dict(box, box=[100, 110, 300, 50])           # clear of the word
        self.assertEqual(A.covers(im, {"marks": [moved]}), [])
        said = dict(box, covers="the word above, on purpose")
        self.assertEqual(A.covers(im, {"marks": [said]}), [])
        on = {"at": [200, 92], "n": 1}                        # a badge on the word
        self.assertEqual([(n, w) for n, w, _ in A.covers(im, {"marks": [on]})], [(1, "badge")])
        # a straight panel edge along the strip is not text
        plain = Image.new("RGB", (600, 300), (40, 40, 40))
        plain.paste((90, 90, 90), (0, 95, 600, 96))
        self.assertEqual(A.covers(plain, {"marks": [box]}), [])

    def test_covers_finds_what_the_old_inward_border_hid(self):
        im = Image.new("RGB", (600, 300), (40, 40, 40))
        for x in range(104, 300, 6):                          # text right inside the box's left and top edges
            im.paste((210, 210, 210), (x, 102, x + 2, 110))
        box = {"box": [100, 100, 300, 60], "n": 1, "badge": "right"}
        self.assertTrue(A.covers(im, {"marks": [box]}, old=True))
        self.assertEqual(A.covers(im, {"marks": [box]}), [])

    def test_badge_has_number_on_accent(self):
        out = A.render(two_tone(), {"marks": [{"at": [200, 200], "n": 1}]})
        accent = sum(1 for x in range(186, 215) for y in range(186, 215) if near(out.getpixel((x, y)), A.ACCENT, 40))
        self.assertGreater(accent, 250, "the badge is filled with the accent")
        whites = sum(1 for x in range(192, 209) for y in range(190, 211) if min(out.getpixel((x, y))) > 200)
        self.assertGreater(whites, 10, "the digit is drawn in white")

    def test_a_badge_at_the_edge_gets_a_margin(self):
        out = A.render(two_tone(), {"marks": [{"at": [0, 0], "n": 1}]})
        r = A.BADGE / 2 + A.HALO_EXTRA
        self.assertEqual(out.size, (800 + math.ceil(r), 400 + math.ceil(r)))
        c = round(r)
        self.assertTrue(near(out.getpixel((c - 11, c + 6)), A.ACCENT, 90))

    def test_dim_darkens_outside_only(self):
        im = Image.new("RGB", (400, 200), (200, 200, 200))
        out = A.render(im, {"dim": [100, 50, 200, 100], "dim_amount": 0.5})
        self.assertTrue(near(out.getpixel((10, 10)), (100, 100, 100), 4))
        self.assertTrue(near(out.getpixel((200, 100)), (200, 200, 200), 2))

    def test_crop_and_width(self):
        out = A.render(Image.new("RGB", (3000, 1500), (40, 40, 40)), {"crop": [0, 0, 2400, 1200]})
        self.assertEqual(out.size, (1200, 600))

    def test_arrow(self):
        out = A.render(two_tone(), {"marks": [{"arrow": [[100, 300], [300, 100]], "n": 1}]})
        mid = out.getpixel((200, 200))
        self.assertTrue(near(mid, A.ACCENT), mid)

    def test_bad_spec_raises(self):
        with self.assertRaises(A.SpecError):
            A.render(two_tone(), {"marks": [{"at": [1, 1]}]})

    def test_files_carry_their_note(self):
        d = tempfile.mkdtemp()
        try:
            src = os.path.join(d, "raw.png")
            two_tone().save(src)
            png, jpg, ph = (os.path.join(d, n) for n in ("a.png", "b.jpg", "c.png"))
            A.annotate_file(src, {"marks": []}, png, shot_id="a")
            A.annotate_file(src, {"marks": []}, jpg, shot_id="b")
            A.save(A.placeholder("c"), ph, "placeholder c")
            self.assertEqual(A.note_of(png), "annotated a")
            self.assertEqual(A.note_of(jpg), "annotated b")
            self.assertFalse(A.is_placeholder(png))
            self.assertTrue(A.is_placeholder(ph))
        finally:
            shutil.rmtree(d, True)


class ShotListTest(unittest.TestCase):
    def test_the_real_shot_list_is_valid(self):
        rep = C.Report()
        shots = C.load_shots(C.SHOTS, rep)
        self.assertEqual(rep.errors, [], "\n".join(rep.errors))
        self.assertGreater(len(shots), 0)
        for sid, s in shots.items():
            self.assertEqual(S.setup_problems(s), [], sid)

    def test_setup_problems(self):
        self.assertTrue(S.setup_problems({"kind": "unity", "setup": {"open": "menu"}}))
        self.assertTrue(S.setup_problems({"kind": "game", "setup": {}}))
        self.assertTrue(S.setup_problems({"kind": "launcher", "setup": {}}))

    def test_raw_names(self):
        self.assertEqual(S.game_picture_name("docs-start", "crate_in_vendo"), "docs-start_crate_in_vendo.png")


INDEX = """# Weenies

| Page | What it does |
| --- | --- |
| [First](start-first.md) <!-- page: start-first.md --> | One. |
| Second (not written yet) <!-- page: start-second.md --> | Two. |

| I want to | Read |
| --- | --- |
| do one | [First](start-first.md) <!-- find: start-first.md --> |
| do two | Second (not written yet) <!-- find: start-second.md --> |
"""

TUTORIAL = """<!-- kind: tutorial -->
# First

A thing.

## What you will make

A thing.

![The VendO with the item](img/shot-one.png)

Press **Spawn** (1 in the picture).

## What you need

Nothing.

## Steps

1. Do it.

## Check it worked

It works.

## If it did not work

| You see | Do this |
| --- | --- |
| x | y |

## Next

- [Index](README.md)
"""


class CheckerTest(unittest.TestCase):
    def setUp(self):
        self.d = tempfile.mkdtemp()
        self.root = os.path.join(self.d, "weenies")
        os.makedirs(os.path.join(self.root, "img"))
        self.write("README.md", INDEX)
        self.write("start-first.md", TUTORIAL)
        self.shots = {"format": 1, "shots": [
            {"id": "shot-one", "kind": "unity", "pages": ["start-first.md"], "callouts": ["Spawn"], "annotate": {}},
            {"id": "shot-two", "kind": "game", "pages": ["start-second.md"], "annotate": {}}]}
        A.save(A.placeholder("shot-one", (400, 200)), os.path.join(self.root, "img", "shot-one.png"),
               "placeholder shot-one")

    def tearDown(self):
        shutil.rmtree(self.d, True)

    def write(self, name, text):
        with open(os.path.join(self.root, name), "w", encoding="utf-8") as f:
            f.write(text)

    def run_check(self, release=False):
        p = os.path.join(self.d, "shots.json")
        with open(p, "w", encoding="utf-8") as f:
            json.dump(self.shots, f)
        rep, pages, shots = C.check(self.root, p, release)
        return rep

    def errors(self, words, **kw):
        errs = self.run_check(**kw).errors
        self.assertTrue(any(words in e for e in errs), f"no error with '{words}' in:\n" + "\n".join(errs))

    def test_clean_tree(self):
        rep = self.run_check()
        self.assertEqual(rep.errors, [], "\n".join(rep.errors))
        self.assertTrue(any("placeholder" in w for w in rep.warnings))

    def test_release_refuses_placeholders_and_unwritten(self):
        self.errors("placeholder", release=True)
        self.errors("start-second.md: not written yet", release=True)

    def test_link_to_unwritten_page(self):
        self.write("start-first.md", TUTORIAL.replace("- [Index](README.md)", "- [Second](start-second.md)"))
        self.errors("which is not written yet")

    def test_page_not_in_index(self):
        self.write("stray.md", "# Stray\n")
        self.errors("index does not list")

    def test_written_page_still_marked_todo(self):
        self.write("start-second.md", "# Second\n")
        self.errors("its row must link it")
        self.errors("the finder's row must link it")

    def test_finder_names_unknown_page(self):
        self.write("README.md", INDEX + "| do three | Third (not written yet) <!-- find: start-third.md --> |\n")
        self.errors("has no row in the index")

    def test_missing_picture_and_unknown_shot(self):
        os.remove(os.path.join(self.root, "img", "shot-one.png"))
        self.write("start-first.md", TUTORIAL + "\n![A thing](img/nobody.png)\n")
        self.errors("no such picture")
        self.errors("no shot 'nobody'")

    def test_orphan_picture(self):
        A.save(A.placeholder("x", (100, 50)), os.path.join(self.root, "img", "stray.png"), "placeholder x")
        self.errors("a picture of no shot")

    def test_callout_number(self):
        self.write("start-first.md", TUTORIAL.replace("(1 in the picture)", "(2 in the picture)"))
        self.errors("callouts [1]")

    def test_shot_of_written_page_not_shown(self):
        self.write("start-first.md", TUTORIAL.replace("![The VendO with the item](img/shot-one.png)", "")
                   .replace("Press **Spawn** (1 in the picture).", ""))
        self.errors("does not show this shot")

    def test_tutorial_headings(self):
        self.write("start-first.md", TUTORIAL.replace("## Check it worked", "## Did it work"))
        self.errors("Missing: Check it worked")

    def test_prose_rules(self):
        self.write("start-first.md", TUTORIAL.replace("It works.", "It simply works!"))
        self.errors("exclamation")
        self.errors("filler")

    def test_code_is_not_prose(self):
        self.write("start-first.md", TUTORIAL.replace("It works.", "It works.\n\n```text\nPASS!\n```\n"))
        self.assertEqual(self.run_check().errors, [])

    def test_bad_alt(self):
        self.write("start-first.md", TUTORIAL.replace("The VendO with the item", "screenshot"))
        self.errors("alt text")

    def test_dead_anchor(self):
        self.write("start-first.md", TUTORIAL + "\nSee [steps](#nowhere).\n")
        self.errors("anchor")


class Sandbox(unittest.TestCase):
    """shots.py with its raw, picture, and work folders in a temporary folder"""

    def setUp(self):
        self.d = tempfile.mkdtemp()
        self.saved = (S.RAW, S.IMG, S.WORK, S.SCALE_BACKUP, S.PACKAGE_BACKUP, S.PROJECT_LINK)
        S.RAW, S.IMG, S.WORK = (os.path.join(self.d, n) for n in ("raw", "img", "work"))
        S.SCALE_BACKUP = os.path.join(S.WORK, "unity_scale_backup.json")
        S.PACKAGE_BACKUP = os.path.join(S.WORK, "packages_backup.json")
        S.PROJECT_LINK = os.path.join(self.d, "no_link")        # never the real project's Packages files
        os.makedirs(S.IMG)

    def tearDown(self):
        S.RAW, S.IMG, S.WORK, S.SCALE_BACKUP, S.PACKAGE_BACKUP, S.PROJECT_LINK = self.saved
        shutil.rmtree(self.d, True)

    def run_main(self, argv, **kw):
        import contextlib
        import io
        buf = io.StringIO()
        with contextlib.redirect_stdout(buf):
            code = kw.pop("call")(argv) if "call" in kw else S.main(argv)
        return code, buf.getvalue()


def game_shots():
    return [s for s in S.load() if s["kind"] == "game"]


class GameShotsTest(Sandbox):
    def test_every_game_shot_has_a_suite_of_the_shot_mod(self):
        with open(os.path.join(S.SHOT_MOD, "tubekit.json"), encoding="utf-8") as f:
            suites = json.load(f)["suites"]
        for s in game_shots():
            self.assertIn(s["setup"]["suite"], suites, s["id"])

    def test_every_game_picture_is_taken_by_its_suite(self):
        """each picture name a shot asks for is one its suite's source gives run.Picture, Frame, or VendoPicture"""
        src = {}
        for f in glob_cs():
            with open(f, encoding="utf-8") as fh:
                src[os.path.basename(f)] = fh.read()
        text = "\n".join(src.values())
        for s in game_shots():
            self.assertIn('"' + s["setup"]["picture"] + '"', text, s["id"])

    def test_dry_run_prints_every_suite_command_and_picture(self):
        retubed = os.path.join(self.d, "RETUBED")
        code, out = self.run_main(["game", "--retubed", retubed])
        self.assertEqual(code, 0, out)
        for s in game_shots():
            suite = s["setup"]["suite"]
            self.assertIn(f"\n{suite}:\n", out)
            self.assertIn(S.game_picture_name(suite, s["setup"]["picture"]) + " -> raw\\" + s["id"] + ".png", out)
        self.assertIn("--config", out)
        self.assertIn(os.path.join(retubed, "app", "python", "python.exe"), out)
        self.assertIn("no RETUBED.exe", out)

    def test_plan_commands(self):
        plan = S.game_plan(game_shots(), r"C:\RETUBED", r"C:\tk\TubeKit.dll")
        suites = [p[0] for p in plan]
        self.assertEqual(suites, sorted(set(suites)))
        for suite, cmd, out, names in plan:
            self.assertEqual(cmd[1:4], [S.TUBEKIT_PY, "test", "--project"])
            self.assertEqual(cmd[cmd.index("--suite") + 1], suite)
            self.assertEqual(cmd[cmd.index("--config") + 1], S.SHOT_CONFIG)
            self.assertEqual(cmd[cmd.index("--tubekit") + 1], r"C:\tk\TubeKit.dll")
            self.assertTrue(out.startswith(S.WORK))

    def test_run_copies_and_annotates_from_a_fake_result_folder(self):
        """a run of each suite faked: the PNGs the game would leave, in the runner's folder layout"""
        from PIL import Image
        retubed = os.path.join(self.d, "RETUBED")
        os.makedirs(os.path.join(retubed, "app", "python"))
        for f in ("RETUBED.exe", os.path.join("app", "python", "python.exe")):
            open(os.path.join(retubed, f), "wb").close()
        missing = game_shots()[-1]["id"]                         # one picture the fake game does not make
        made = []

        def fake(cmd):
            out = cmd[cmd.index("--out") + 1]
            suite = cmd[cmd.index("--suite") + 1]
            for s in game_shots():
                if s["setup"]["suite"] == suite and s["id"] != missing:
                    p = os.path.join(out, "selftest", S.game_picture_name(suite, s["setup"]["picture"]))
                    os.makedirs(os.path.dirname(p), exist_ok=True)
                    Image.new("RGB", (1600, 900), (90, 120, 150)).save(p)
                    made.append(s["id"])
            return 0

        a = argparse.Namespace(retubed=retubed, tubekit=None, only=None, run=True)
        code, out = self.run_main(None, call=lambda _: S.cmd_game(a, run_process=fake))
        self.assertEqual(code, 1, "a picture that was not made is a failed run")
        self.assertIn(f"{missing}: not taken", out)
        for sid in made:
            self.assertTrue(os.path.isfile(os.path.join(S.RAW, sid + ".png")), sid)
            pic = os.path.join(S.IMG, sid + ".jpg")
            self.assertTrue(os.path.isfile(pic), sid)
            self.assertEqual(A.note_of(pic), "annotated " + sid)
            # 1600 x 900 shown at the widest a page allows, or the shot's crop (fractions) of it at that scale
            crop = next(s for s in game_shots() if s["id"] == sid).get("annotate", {}).get("crop") or [0, 0, 1, 1]
            w, h = 1600 * crop[2], 900 * crop[3]
            k = min(1.0, 1200 / w)
            with Image.open(pic) as im:
                self.assertEqual(im.size, (round(w * k), round(h * k)), sid)
        self.assertFalse(os.path.isfile(os.path.join(S.IMG, missing + ".jpg")))

    def test_a_failed_suite_is_a_failed_run(self):
        retubed = os.path.join(self.d, "RETUBED")
        os.makedirs(os.path.join(retubed, "app", "python"))
        for f in ("RETUBED.exe", os.path.join("app", "python", "python.exe")):
            open(os.path.join(retubed, f), "wb").close()
        a = argparse.Namespace(retubed=retubed, tubekit=None, only=game_shots()[0]["id"], run=True)
        code, out = self.run_main(None, call=lambda _: S.cmd_game(a, run_process=lambda cmd: 1))
        self.assertEqual(code, 1)
        self.assertIn("exit status 1", out)


def launcher_shots():
    return [s for s in S.load() if s["kind"] == "launcher"]


def fake_retubed(d):
    """a RETUBED folder with the files cmd_launcher looks for, and BepInEx's zip in its download cache"""
    retubed = os.path.join(d, "RETUBED")
    for f in ("RETUBED.exe", os.path.join("app", "python", "python.exe"),
              os.path.join("app", "converter", "recomp", "release", "gui.py"),
              os.path.join("recompdata", "cache", "downloads", "BepInEx_win_x64_5.4.23.6.zip")):
        os.makedirs(os.path.dirname(os.path.join(retubed, f)), exist_ok=True)
        open(os.path.join(retubed, f), "wb").close()
    return retubed


def fake_zip(path, manifest, files=("Mod.dll",)):
    import zipfile
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with zipfile.ZipFile(path, "w") as z:
        z.writestr("manifest.json", json.dumps(manifest, indent=2) + "\n")
        for f in files:
            z.writestr(f, b"x")
    return path


class LauncherShotsTest(Sandbox):
    """shots.py launcher with gui.py, kit-package, and RETUBED.exe faked: what each shot's data folder is brought to,
    the window's command and environment, and the pictures copied and annotated"""

    def setUp(self):
        super().setUp()
        import launchershots as L
        self.L = L
        self.lsaved = (L.WORK, L.INPUTS)
        L.WORK = os.path.join(S.WORK, "launcher")
        L.INPUTS = os.path.join(L.WORK, "_inputs")
        self.retubed = fake_retubed(self.d)
        self.railkit = fake_zip(os.path.join(self.d, "dist", "yourname-Rail_Kit-1.0.0.zip"),
                                {"name": "Rail_Kit", "version_number": "1.0.0", "description": "A box.", "website_url": "",
                                 "dependencies": ["H3VR2-TubeKit-1.0.0"]}, ("RailKit.dll", "items/items.json"))
        self.gui_calls = []

    def tearDown(self):
        self.L.WORK, self.L.INPUTS = self.lsaved
        super().tearDown()

    def fake_gui(self, cmd):
        data = cmd[cmd.index("--data") + 1]
        args = cmd[4:cmd.index("--data")]
        self.assertEqual(cmd[:4], [os.path.join(self.retubed, "app", "python", "python.exe"), "-E", "-s",
                                   os.path.join(self.retubed, "app", "converter", "recomp", "release", "gui.py")])
        self.assertTrue(os.path.isdir(data) and data.startswith(self.L.WORK), data)
        self.gui_calls.append((os.path.basename(os.path.dirname(data)), args))
        if args[:2] == ["mods", "on"]:
            os.makedirs(os.path.join(data, "mods"), exist_ok=True)
            with open(os.path.join(data, "mods", "updates.json"), "w") as f:      # as an earlier look would leave it
                f.write("{}")
        return 0, '{"e": "line", "text": "done"}\n{"e": "result", "ok": true}\n'

    def fake_process(self, cmd, env=None):
        """kit-package makes TubeKit's zip; RETUBED.exe leaves its picture"""
        if cmd[1] == S.TUBEKIT_PY:
            self.assertEqual(cmd[2], "kit-package")
            fake_zip(os.path.join(cmd[cmd.index("--out") + 1], "H3VR2-TubeKit-1.0.0.zip"),
                     {"name": "TubeKit", "version_number": "1.0.0"}, ("TubeKit.dll",))
            return 0
        self.assertEqual(cmd[0], os.path.join(self.retubed, "RETUBED.exe"))
        self.windows.append((cmd, env))
        shot = next(s for s in launcher_shots() if cmd[cmd.index("--auto") + 1].startswith(s["setup"]["auto"][:12])
                    and os.path.basename(os.path.dirname(cmd[cmd.index("--data") + 1])) == s["id"])
        # as the window numbers its pictures (Retubed.cs Shot): an earlier one of the page first, the shot's own last
        folder = cmd[cmd.index("--shots") + 1]
        Image.new("RGB", (100, 100), (200, 0, 0)).save(os.path.join(folder, "02_mods.png"))
        Image.new("RGB", (566, 457), (40, 40, 40)).save(os.path.join(folder, "05_" + shot["setup"]["picture"] + ".png"))
        later = os.path.getmtime(os.path.join(folder, "02_mods.png")) + 5
        os.utime(os.path.join(folder, "05_" + shot["setup"]["picture"] + ".png"), (later, later))
        return 0

    def run_launcher(self, **kw):
        self.windows = []
        a = argparse.Namespace(retubed=self.retubed, tubekit=os.path.join(self.d, "TubeKit.dll"), tubekit_zip=None,
                               railkit_zip=self.railkit, only=kw.get("only"), run=True)
        open(a.tubekit, "wb").close()
        return self.run_main(None, call=lambda _: S.cmd_launcher(a, gui_run=self.fake_gui, run_process=self.fake_process,
                                                                 running=kw.get("running", lambda: [])))

    def test_every_launcher_shot_has_a_stage(self):
        for s in launcher_shots():
            self.assertEqual(S.setup_problems(s), [], s["id"])
        self.assertTrue(self.L.setup_problems({"auto": "modspage;drop={other};exit", "picture": "mods", "stage": {"updates": "off"}}))
        self.assertTrue(self.L.setup_problems({"auto": "modspage;exit", "picture": "mods", "stage": {"install": ["{tubekit_zip}"], "updates": "off"}}))

    def test_each_shot_is_staged_in_a_fresh_data_folder_of_its_own(self):
        code, out = self.run_launcher()
        self.assertEqual(code, 0, out)
        by = {}
        for shot, args in self.gui_calls:
            by.setdefault(shot, []).append(args)
        cache = os.path.join(self.retubed, "recompdata", "cache", "downloads", "BepInEx_win_x64_5.4.23.6.zip")
        self.assertEqual(by["start-install-tubekit-mods-on"], [["set", "--updates", "off"]])
        self.assertEqual(by["start-install-tubekit-installed"], [["set", "--updates", "off"], ["mods", "on", "--source", cache]])
        self.assertEqual(by["release-needs-tubekit-row"], [["set", "--updates", "off"], ["mods", "on", "--source", cache]])
        offer = by["release-auto-update-offer"]
        self.assertEqual(offer[0], ["set", "--updates", "on"])
        self.assertEqual(offer[2][:2], ["mods", "install"])
        self.assertTrue(offer[2][2].endswith("H3VR2-TubeKit-1.0.0.zip"), offer[2])
        self.assertEqual(offer[3], ["mods", "auto", "off"])
        # the Rail Kit installed for the update shot names its repository, as tubekit.py package writes it
        import zipfile
        with zipfile.ZipFile(offer[2][3]) as z:
            man = json.loads(z.read("manifest.json").decode("utf-8"))
            self.assertEqual(sorted(z.namelist()), ["RailKit.dll", "items/items.json", "manifest.json"])
        self.assertEqual(man["github"], "yourname/RailKit")
        self.assertEqual(list(man)[-1], "github")
        self.assertEqual(man["version_number"], "1.0.0")
        self.assertTrue(offer[2][3].startswith(self.L.INPUTS))
        self.assertFalse(os.path.isfile(os.path.join(self.L.WORK, "release-auto-update-offer", "data", "mods", "updates.json")))
        # the windows: --data of the shot, the files put in, offline
        self.assertEqual(len(self.windows), 4)
        for cmd, env in self.windows:
            data = cmd[cmd.index("--data") + 1]
            self.assertTrue(data.startswith(self.L.WORK) and not data.startswith(self.retubed), data)
            self.assertNotIn("{", cmd[cmd.index("--auto") + 1])
            self.assertTrue(env["RETUBED_UPDATE_FEED"].startswith("file:"), env)
            auto = cmd[cmd.index("--auto") + 1]
            if "drop=" in auto:
                self.assertIn("H3VR2-TubeKit-1.0.0.zip;exit", auto)
            if "install=" in auto:
                self.assertIn("install=" + self.railkit + ";select=bepinex:yourname.railkit", auto)
            if "updates" in auto.split(";"):
                routes_path = env["RETUBED_MOD_UPDATE_FAKE"]
                with open(routes_path, encoding="utf-8") as f:
                    routes = json.load(f)
                api = "https://api.github.com/repos/yourname/RailKit/releases/latest"
                self.assertEqual(routes[api][0], 200)
                with open(os.path.join(os.path.dirname(routes_path), routes[api][2]), encoding="utf-8") as f:
                    rel = json.load(f)
                self.assertEqual(rel["tag_name"], "v1.1.0")
                (asset,) = rel["assets"]
                self.assertEqual(asset["name"], "yourname-Rail_Kit-1.1.0.zip")
                blob_path = os.path.join(os.path.dirname(routes_path), routes[asset["browser_download_url"]][2])
                import hashlib
                with open(blob_path, "rb") as f:
                    blob = f.read()
                self.assertEqual(asset["size"], len(blob))
                self.assertEqual(asset["digest"], "sha256:" + hashlib.sha256(blob).hexdigest())
                with zipfile.ZipFile(blob_path) as z:
                    self.assertEqual(json.loads(z.read("manifest.json"))["version_number"], "1.1.0")
            else:
                self.assertNotIn("RETUBED_MOD_UPDATE_FAKE", env)
        for s in launcher_shots():
            self.assertTrue(os.path.isfile(os.path.join(S.RAW, s["id"] + ".png")), s["id"])
            with Image.open(os.path.join(S.RAW, s["id"] + ".png")) as im:
                self.assertEqual(im.size, (566, 457), s["id"] + ": the shot's own numbered picture, the newest")
            self.assertEqual(A.note_of(os.path.join(S.IMG, s["id"] + ".png")), "annotated " + s["id"])

    def test_refused_while_a_game_runs(self):
        code, out = self.run_launcher(running=lambda: [r"C:\RETUBED\recompdata\game\RETUBED.exe"])
        self.assertEqual(code, 2)
        self.assertIn("refuses to install mods", out)
        self.assertEqual(self.gui_calls, [])

    def test_a_game_is_told_from_the_window(self):
        procs = lambda: [(1, 0, "RETUBED.exe"), (2, 0, "RETUBED.exe"), (3, 0, "python.exe")]
        paths = {1: r"C:\RETUBED\RETUBED.exe", 2: r"C:\RETUBED\recompdata\game\RETUBED.exe", 3: r"C:\x\python.exe"}
        got = self.L.game_running(procs, paths.get, lambda p: p.endswith(r"game\RETUBED_Data"))
        self.assertEqual(got, [paths[2]])

    def test_without_the_rail_kit_zip_it_names_the_unity_shots(self):
        a = argparse.Namespace(retubed=self.retubed, tubekit=None, tubekit_zip=None, railkit_zip=None,
                               only="release-needs-tubekit-row", run=True)
        saved = self.L.RAILKIT_ZIP
        self.L.RAILKIT_ZIP = os.path.join(self.d, "none.zip")
        try:
            code, out = self.run_main(None, call=lambda _: S.cmd_launcher(a, gui_run=self.fake_gui, run_process=self.fake_process,
                                                                         running=lambda: []))
        finally:
            self.L.RAILKIT_ZIP = saved
        self.assertEqual(code, 2)
        self.assertIn("shots.py unity --run", out)


def glob_cs():
    import glob
    return glob.glob(os.path.join(S.SHOT_MOD, "src", "*.cs"))


def put(path, data):
    with open(path, "wb") as f:
        f.write(data)


def got(path):
    with open(path, "rb") as f:
        return f.read()


class FakePrefs:
    def __init__(self, value=None):
        self.value = value
        self.history = []

    def get(self, name):
        assert name == S.SCALE_PREF
        return self.value

    def set(self, name, value):
        assert name == S.SCALE_PREF
        self.value = value
        self.history.append(value)


class UnityShotsTest(Sandbox):
    def test_pref_names_are_unitys(self):
        # a value Unity itself wrote on this kind of PC: "Scene/Constrain Proportions Scale Handle_h912141304"
        self.assertEqual(S.pref_hash("Scene/Constrain Proportions Scale Handle"), 912141304)
        self.assertEqual(S.pref_value_name("CustomEditorUIScale"), "CustomEditorUIScale_h2320999155")

    def test_scale_is_set_for_the_run_and_put_back(self):
        for before in (None, 125):
            prefs = FakePrefs(before)
            seen = []
            a = argparse.Namespace(unity=sys.executable, retubed=self.d, scale=150, only=None, run=True)
            code, out = self.run_main(None, call=lambda _: S.cmd_unity(a, prefs=prefs, run_process=lambda c, e: seen.append(
                (prefs.value, e["TUBEKIT_RETUBED"], c)) or 0))
            self.assertEqual(seen[0][0], 150, "Unity starts with the scale set")
            self.assertEqual(seen[0][1], os.path.abspath(self.d))
            self.assertIn("TubeKit.Unity.DevTests.DocShots.Run", seen[0][2])
            self.assertNotIn("-batchmode", seen[0][2])
            self.assertEqual(prefs.value, before, "put back after the run")
            self.assertFalse(os.path.isfile(S.SCALE_BACKUP))

    def test_scale_is_put_back_after_a_failed_run(self):
        prefs = FakePrefs(None)

        def boom(c, e):
            raise RuntimeError("Unity crashed")
        a = argparse.Namespace(unity=sys.executable, retubed=self.d, scale=150, only=None, run=True)
        with self.assertRaises(RuntimeError):
            self.run_main(None, call=lambda _: S.cmd_unity(a, prefs=prefs, run_process=boom))
        self.assertIsNone(prefs.value)
        self.assertFalse(os.path.isfile(S.SCALE_BACKUP))

    def test_a_scale_left_by_an_interrupted_run_is_put_back_first(self):
        prefs = FakePrefs(110)
        S.set_scale(prefs, 150)                                   # an interrupted run: backup written, never undone
        self.assertEqual(prefs.value, 150)
        self.assertTrue(S.restore_scale(prefs).endswith("110 percent"))
        self.assertEqual(prefs.value, 110)
        self.assertIsNone(S.restore_scale(prefs))

    def test_run_collects_pictures_with_their_sidecars(self):
        from PIL import Image
        prefs = FakePrefs(None)
        unity = [s for s in S.load() if s["kind"] == "unity"]
        first = unity[0]["id"]

        def fake(c, e):
            out = c[c.index("-docOut") + 1]
            os.makedirs(out, exist_ok=True)
            Image.new("RGB", (1140, 1290), (60, 60, 60)).save(os.path.join(out, first + ".png"))
            with open(os.path.join(out, first + ".json"), "w") as f:
                json.dump({"id": first, "pixelsPerPoint": 1.5, "targets": {}}, f)
            with open(os.path.join(out, "docshots.txt"), "w") as f:
                f.write(f"{first}: taken, 1140 x 1290 pixels\n")
            return 0
        a = argparse.Namespace(unity=sys.executable, retubed=self.d, scale=150, only=None, run=True)
        code, out = self.run_main(None, call=lambda _: S.cmd_unity(a, prefs=prefs, run_process=fake))
        self.assertEqual(code, 1, "shots DocShots did not take fail the run")
        self.assertIn(f"{first}: taken", out)
        self.assertTrue(os.path.isfile(os.path.join(S.RAW, first + ".json")))
        self.assertTrue(os.path.isfile(os.path.join(S.IMG, first + ".png")))
        self.assertIn(f"{unity[1]['id']}: not taken", out)

    def test_dry_run(self):
        a = ["unity", "--unity", os.path.join(self.d, "Unity.exe"), "--retubed", r"C:\RETUBED"]
        code, out = self.run_main(a)
        self.assertEqual(code, 0, out)
        self.assertIn("-executeMethod TubeKit.Unity.DevTests.DocShots.Run", out)
        self.assertIn("UI Scaling: 150 percent", out)
        self.assertIn("not found", out)

    def test_packages_pinned_and_put_back_byte_for_byte(self):
        proj = os.path.join(self.d, "Packages")
        os.makedirs(proj)
        manifest, lock = os.path.join(proj, "manifest.json"), os.path.join(proj, "packages-lock.json")
        raw_m = b'{\r\n  "dependencies": {\r\n    "com.retubed.tubekit": "file:../../com.retubed.tubekit",\r\n    "x": "1"\r\n  }\r\n}\r\n'
        raw_l = b'{"dependencies": {"com.retubed.tubekit": {"version": "file:../../com.retubed.tubekit"}}}'
        put(manifest, raw_m)
        put(lock, raw_l)
        S.pin_package(manifest=manifest, lock=lock, package=r"C:\pkg\com.retubed.tubekit")
        self.assertIn(b'"file:C:/pkg/com.retubed.tubekit"', got(manifest))
        self.assertIn(b"\r\n", got(manifest))
        put(lock, b"rewritten by Unity")                  # Unity resolves again during the run
        self.assertTrue(S.restore_packages())
        self.assertEqual(got(manifest), raw_m)
        self.assertEqual(got(lock), raw_l)
        self.assertIsNone(S.restore_packages(), "nothing left to put back")

    def test_packages_left_by_a_killed_run_come_back_at_the_next_start(self):
        proj = os.path.join(self.d, "P")
        os.makedirs(proj)
        manifest, lock = os.path.join(proj, "manifest.json"), os.path.join(proj, "packages-lock.json")
        put(manifest, b'{"dependencies": {"com.retubed.tubekit": "file:../../com.retubed.tubekit"}}')
        S.pin_package(manifest=manifest, lock=lock, package=r"C:\pkg")
        # the run was killed here; the lock file did not exist before and must not exist after
        put(lock, b"made during the run")
        self.assertTrue(S.restore_packages())
        self.assertEqual(got(manifest), b'{"dependencies": {"com.retubed.tubekit": "file:../../com.retubed.tubekit"}}')
        self.assertFalse(os.path.exists(lock))

    def test_project_link(self):
        self.assertEqual(S.link_state(os.path.join(self.d, "nothing")), "none")
        self.assertEqual(S.link_state(self.d), "other")                  # a folder that is not the project
        cmd = S.unity_command("Unity.exe", None, self.d, S.PROJECT_LINK)
        self.assertEqual(cmd[cmd.index("-projectPath") + 1], S.PROJECT_LINK)

    def test_setup_steps(self):
        base = {"kind": "unity", "setup": {"open": "tubekit-window", "fields": False, "run": "build-install"}}
        self.assertEqual(S.setup_problems(base), [])
        self.assertTrue(S.setup_problems({"kind": "unity", "setup": {"open": "properties", "run": "build-install"}}))
        self.assertTrue(S.setup_problems({"kind": "unity", "setup": {"open": "properties", "fold": ["Physic"]}}))
        self.assertTrue(S.setup_problems({"kind": "unity", "setup": {"open": "tubekit-window", "fields": "no"}}))
        own = {"kind": "unity", "setup": {"open": "properties", "target": "profile", "code": "own-source"}}
        self.assertEqual(S.setup_problems(own), [])
        self.assertTrue(S.setup_problems({"kind": "unity", "setup": {"open": "properties", "code": "generated"}}))
        self.assertTrue(S.setup_problems({"kind": "unity", "setup": {"open": "properties", "target": "item:Crate", "code": "own-source"}}))

    def test_size_and_units_rules(self):
        base = {"kind": "unity", "setup": {"open": "properties", "target": "item:Crate"}}
        self.assertEqual(S.setup_problems(base), [])
        tall = dict(base, setup=dict(base["setup"], size=[520, 1200]))
        self.assertTrue(any("larger than" in p for p in S.setup_problems(tall)))
        px = dict(base, annotate={"marks": [{"at": [10, 10], "n": 1}]})
        self.assertTrue(any("points" in p for p in S.setup_problems(px)))
        pt = dict(base, annotate={"units": "pt", "marks": [{"at": [10, 10], "n": 1}]})
        self.assertEqual(S.setup_problems(pt), [])

    def test_points_need_the_sidecar(self):
        with self.assertRaises(A.SpecError):
            A.resolve({"units": "pt", "marks": [{"at": [10, 10], "n": 1}]}, (300, 300))

    def test_points_land_on_the_same_place_at_any_scale(self):
        spec = {"units": "pt", "crop": [10, 10, 200, 100], "marks": [{"box": [20, 20, 40, 10], "n": 1}]}
        for ppp in (1.0, 1.25, 1.5):
            res = A.resolve(spec, (int(400 * ppp), int(300 * ppp)), {"pixelsPerPoint": ppp})
            self.assertEqual([round(v / ppp, 6) for v in res["marks"][0]["box"]], [20, 20, 40, 10])
            size, to, s = A.layout(res)
            self.assertEqual(size, (round(200 * ppp), round(100 * ppp)))


GEOMETRY = os.path.join(ROOT, "unity", "DevProject", "Assets", "TubeKitTests", "Editor", "DocShotsGeometry.cs")


@unittest.skipUnless(os.environ.get("TUBEKIT_RETUBED"), "set TUBEKIT_RETUBED to a RETUBED folder for DocShots' geometry (C#)")
class DocShotsGeometryTest(unittest.TestCase):
    """DocShotsGeometry.cs with tests\\docs\\DocShotsGeometryTest.cs, compiled and run on RETUBED's .NET: the first
    picture run's numbers as the fixture, calibrations at 100, 125, and 150 percent, placing, and the pixel checks"""

    def test_geometry(self):
        import glob
        import subprocess
        sys.path.insert(0, os.path.join(ROOT, "tools"))
        from tk import modbuild
        from tk import retubed as rt
        r = rt.Retubed(os.environ["TUBEKIT_RETUBED"])
        base = os.path.join(os.path.dirname(r.dotnet), "shared", "Microsoft.NETCore.App")
        ver = sorted(os.listdir(base), key=lambda v: [int(x) if x.isdigit() else 0 for x in v.split(".")])[-1]
        refs = [f for f in sorted(glob.glob(os.path.join(base, ver, "*.dll"))) if modbuild.is_managed(f)]
        work = tempfile.mkdtemp(prefix="tk_docshots_geometry_")
        try:
            exe = os.path.join(work, "Geometry.dll")
            env = dict(os.environ, DOTNET_ROOT=os.path.dirname(r.dotnet), DOTNET_MULTILEVEL_LOOKUP="0", DOTNET_ROLL_FORWARD="Major",
                       DOTNET_CLI_TELEMETRY_OPTOUT="1", DOTNET_NOLOGO="1")
            args = [r.dotnet, modbuild.find_csc(r.roslyn), "-nologo", "-noconfig", "-nostdlib+", "-target:exe", "-langversion:9.0",
                    "-warn:4", "-out:" + exe] + ["-r:" + f for f in refs] + [GEOMETRY, os.path.join(HERE, "DocShotsGeometryTest.cs")]
            p = subprocess.run(args, capture_output=True, encoding="utf-8", errors="replace", env=env)
            self.assertEqual(p.returncode, 0, p.stdout + p.stderr)
            self.assertNotIn(": warning ", p.stdout, p.stdout)
            with open(os.path.join(work, "Geometry.runtimeconfig.json"), "w", encoding="utf-8") as f:
                json.dump({"runtimeOptions": {"tfm": "net" + ver.split(".")[0] + ".0",
                                              "framework": {"name": "Microsoft.NETCore.App", "version": ver}}}, f)
            p = subprocess.run([r.dotnet, exe], capture_output=True, encoding="utf-8", errors="replace", env=env)
            self.assertEqual(p.returncode, 0, p.stdout + p.stderr)
            import re
            m = re.search(r"checks: (\d+) passed, (\d+) failed", p.stdout)
            self.assertTrue(m and int(m.group(1)) >= 25 and m.group(2) == "0", p.stdout)
        finally:
            shutil.rmtree(work, True)


class FakeUnity:
    def __init__(self, ends_at=None):
        self.ends_at, self.killed, self.pid, self.t = ends_at, False, 4242, 0

    def poll(self):
        if self.killed:
            return 1
        return 0 if self.ends_at is not None and self.t >= self.ends_at else None


class WatchdogTest(Sandbox):
    def run_watch(self, proc, script, loading_until=0, **kw):
        """script: {second: line to add to docshots.txt}. Unity's log grows every step until loading_until"""
        log = os.path.join(self.d, "docshots.txt")
        ulog = os.path.join(self.d, "unity.log")
        with open(ulog, "w", encoding="utf-8") as f:
            f.write("Loading packages\nAn error occurred while resolving packages:\n  Project has invalid dependencies:\n"
                    "    com.retubed.tubekit: The file [C:\\com.retubed.tubekit\\package.json] cannot be found\n")
        clock = {"t": 0}

        def sleep(n):
            clock["t"] += n
            proc.t = clock["t"]
            if clock["t"] <= loading_until:
                with open(ulog, "a", encoding="utf-8") as f:
                    f.write(f"compiling {clock['t']}\n")
            for at in sorted(script):
                if at <= clock["t"]:
                    with open(log, "a", encoding="utf-8") as f:
                        f.write(script.pop(at) + "\n")
        stopped = []
        code, why = S.watch(proc, log, ulog, now=lambda: clock["t"], sleep=sleep, stop=lambda p: (stopped.append(p.pid), setattr(p, "killed", True)), **kw)
        return code, why, stopped, clock["t"]

    def test_a_dialog_before_any_script_is_stopped_with_the_package_line(self):
        code, why, stopped, t = self.run_watch(FakeUnity(), {})
        self.assertEqual((code, stopped), (1, [4242]))
        self.assertIn("stood still for 90 s", why)
        self.assertIn("package.json] cannot be found", why)
        self.assertLess(t, 100)

    def test_a_slow_project_load_is_not_stopped(self):
        """Unity loading and compiling for three minutes keeps writing its log: DocShots' first line at 200 s is in time"""
        code, why, stopped, t = self.run_watch(FakeUnity(ends_at=260), {200: "Unity ...", 250: "done"}, loading_until=200)
        self.assertEqual((code, why, stopped), (0, None, []))

    def test_a_run_that_goes_quiet_is_stopped(self):
        code, why, stopped, t = self.run_watch(FakeUnity(), {10: "Unity ...", 20: "calibration ok", 40: "shot one: taken"})
        self.assertEqual(stopped, [4242])
        self.assertIn("nothing for 5 minutes", why)
        self.assertTrue(340 <= t <= 350, t)

    def test_a_run_that_ends_is_not_stopped(self):
        code, why, stopped, t = self.run_watch(FakeUnity(ends_at=120), {10: "a", 60: "b", 110: "done"})
        self.assertEqual((code, why, stopped), (0, None, []))

    def test_cmd_unity_reports_the_reason(self):
        a = argparse.Namespace(unity=sys.executable, retubed=self.d, scale=150, only=None, run=True, link=False)
        prefs = FakePrefs(None)
        code, out = self.run_main(None, call=lambda _: S.cmd_unity(a, prefs=prefs, run_process=lambda c, e: (print("Unity was stopped: the reason"), 1)[1]))
        self.assertEqual(code, 1)
        self.assertIn("Unity was stopped: the reason", out)
        self.assertIsNone(prefs.value, "the scale is put back")


class GeneratedTest(unittest.TestCase):
    """the reference pages generated from the code, and the docs' level packages and campaign file"""

    def test_generated_reference_pages_are_current(self):
        import gen_weenies_ref as G
        pages = G.build()
        for name, text in pages.items():
            path = os.path.join(G.OUT, name)
            self.assertTrue(os.path.isfile(path), name + " is missing: run python tools\\docs\\gen_weenies_ref.py")
            with open(path, encoding="utf-8") as f:
                self.assertEqual(f.read(), text, name + " is out of date: run python tools\\docs\\gen_weenies_ref.py")

    def test_every_menu_item_of_the_code_is_described(self):
        import gen_weenies_ref as G
        self.assertIn("**TubeKit > Create > Level**", G.page_menus())
        self.assertIn("| [TubeKit Level](#tubekit-level) |", G.page_components())

    def test_docs_levels_are_current_and_readable(self):
        sys.path.insert(0, HERE)
        sys.path.insert(0, os.path.join(ROOT, "python"))
        import make_docs_levels as M
        from tubekit_py import itempkg, levelpkg
        for key, folder in M.PACKAGES.items():
            dusk = key == "yard_dusk"
            for name, want in (("items.json", M.items_json()), ("levels.json", M.levels_json(dusk))):
                with open(os.path.join(folder, name), encoding="utf-8") as f:
                    self.assertEqual(json.load(f), want, f"{key}\\{name} is not what make_docs_levels.py writes: run it")
            with open(os.path.join(folder, "items.json"), encoding="utf-8") as f:
                items = itempkg.read(f.read())
            self.assertIsNone(items["error"], key)
            with open(os.path.join(folder, "levels.json"), encoding="utf-8") as f:
                got = levelpkg.read(f.read(), items, lambda rel: os.path.getsize(os.path.join(folder, rel)) if os.path.isfile(os.path.join(folder, rel)) else -1)
            self.assertEqual((got["error"], got["levels"], got["skipped"], got["warnings"]), (None, ["Yard"], [], []), key)

    def test_docs_campaign_file_passes_the_checker(self):
        sys.path.insert(0, os.path.join(ROOT, "python"))
        from tubekit_py import campaignpkg
        with open(os.path.join(S.SHOT_MOD, "campaigns.json"), encoding="utf-8") as f:
            text = f.read()
        doc = campaignpkg.read_and_check(text)
        self.assertIsNone(doc["error"])
        self.assertEqual([(c["id"], c["valid"]) for c in doc["campaigns"]], [("DeepShift", True)])
        self.assertEqual(doc["messages"], [])
        # the page shows the same file
        with open(os.path.join(ROOT, "docs", "weenies", "campaign-first.md"), encoding="utf-8") as f:
            page = f.read()
        block = page[page.index("```json\n", page.index("1. Open Notepad")) + 8:]
        block = "\n".join(ln[3:] if ln.startswith("   ") else ln for ln in block[:block.index("```")].split("\n"))
        self.assertEqual(json.loads(block), json.loads(text), "campaign-first.md step 1 and tests\\docs\\shotmod\\campaigns.json differ")


class RealTreeTest(unittest.TestCase):
    def test_weenies_tree(self):
        rep, pages, shots = C.check()
        self.assertEqual(rep.errors, [], "\n".join(rep.errors))
        self.assertGreater(len(pages), 60)


if __name__ == "__main__":
    unittest.main(verbosity=2)
