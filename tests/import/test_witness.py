"""A converted magazine's witness holes (tubekit_py.witness, docs\\PORTING_H3VR.md): holes found in a made-up body's
walls, counted from the bottom one, and read through at every fill against the game's own stack (the control) and
with the top steps and spacing the converter works out. And the converter writes them, with format 4's version, and a
model whose holes already read right gets none. Made-up numbers only: nothing here comes from a real mod or the game.

    python tests\\import\\test_witness.py
"""
import json
import math
import os
import sys
import unittest

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import _support  # noqa: E402,F401
import test_arms_convert as TA  # noqa: E402

from tubekit_py import witness as WH  # noqa: E402
from tubekit_py import itempkg  # noqa: E402
from tubekit_py.items import PackageWriter  # noqa: E402

# a made-up template stack of two columns that feeds from the middle, as the game's single feed draws it: the top round
# centered, the next a full spacing down and half across, then the columns 60 degrees apart, a spacing of 10 mm
SPACING = 0.010
ANGLE = math.radians(60)


def rows():
    out, y = [], 0.024
    angles = [0.0, ANGLE / 2] + [ANGLE] * 4
    for k, a in enumerate(angles):
        side = 1 if (5 - k) % 2 == 0 else -1          # the bottom round of six on the right
        out.append({"pos": [side * SPACING * math.sin(a) / 2, y, -0.013], "rot": [0, 0, 0, 1]})
        y -= SPACING * math.cos(a)
    return out


RADIUS = 0.005                 # a round 10 mm across
LENGTH = 0.03
TOP = [0.0, 0.056, 0.0]
DOWN = [0.0, -1.0, 0.0]
AXIS = [0.0, 0.0, 1.0]
CAPACITY = 18


def wall(x, y0, y1, z0, z1, holes, cell=0.002):
    """a flat wall at x, in square cells of 2 mm, two triangles each, the cells whose middle is in a hole left out"""
    tris = []
    ny, nz = int(round((y1 - y0) / cell)), int(round((z1 - z0) / cell))
    for j in range(ny):
        for i in range(nz):
            ya, za = y0 + j * cell, z0 + i * cell
            yc, zc = ya + cell / 2, za + cell / 2
            if any(abs(yc - hy) < 0.0011 and abs(zc - hz) < 0.0011 for hy, hz in holes):
                continue
            a, b, c, d = (x, ya, za), (x, ya + cell, za), (x, ya + cell, za + cell), (x, ya, za + cell)
            tris += [(a, b, c), (a, c, d)]
    return tris


def body(hole_ys):
    """a made-up magazine body 20 mm wide: two side walls 2 mm thick, the right one with a hole at each height, 2 mm
    across, 4 mm behind the case heads, and full front and back walls"""
    holes = [(y, 0.004) for y in hole_ys]
    tris = wall(0.0105, -0.06, 0.06, -0.012, 0.02, holes) + wall(0.0085, -0.06, 0.06, -0.012, 0.02, holes)
    tris += wall(-0.0105, -0.06, 0.06, -0.012, 0.02, []) + wall(-0.0085, -0.06, 0.06, -0.012, 0.02, [])
    for z in (-0.012, 0.02):
        for y in (-0.06, 0.06):
            tris += [((-0.0105, y, z), (0.0105, y, z), (0.0105, y + 0.002 * (1 if y < 0 else -1), z))]
    return tris


def holes_at(first, labels_ys):
    return [y for _, y in labels_ys]


# hole n's height when the model's stack starts two rounds higher than the game's: the game reads two high through them
PITCH = SPACING * math.cos(ANGLE)           # 5 mm a round along the stack
HIGH = [(n, TOP[1] - (n - 1) * PITCH + 2 * PITCH - 0.002) for n in (5, 7, 9, 11, 13, 15, 17, 18)]


class FindAndCount(unittest.TestCase):
    def test_holes_in_a_wall_are_found_and_counted(self):
        ys = [y for _, y in HIGH]
        found = WH.find_holes(body(ys))
        self.assertEqual(len(found), len(ys))
        self.assertEqual({h["side"] for h in found}, {"+x"})
        got = sorted(h["pos"][1] for h in found)
        for a, b in zip(got, sorted(ys)):
            self.assertAlmostEqual(a, b, delta=0.0004)
        for h in found:
            self.assertAlmostEqual(h["pos"][2], 0.004, delta=0.0004)
            self.assertEqual(h["inward"], [-1.0, 0.0, 0.0])
            self.assertAlmostEqual(h["pos"][0], 0.0105, places=6)          # on the wall's outside
        dl = WH.along(found, TOP, DOWN)
        labels, pitch = WH.counts([d for d, _ in dl], CAPACITY)
        self.assertEqual(labels, [5, 7, 9, 11, 13, 15, 17, 18])
        self.assertAlmostEqual(pitch, PITCH, delta=0.0002)

    def test_a_wall_without_holes_has_none(self):
        self.assertEqual(WH.find_holes(body([])), [])

    def test_counts_need_one_pitch(self):
        self.assertIsNone(WH.counts([0.01, 0.0102, 0.03], 18))          # two holes in one place
        labels, pitch = WH.counts([0.02, 0.04, 0.06], 7)          # two rounds a gap makes 7 rounds as long
        self.assertEqual(labels, [3, 5, 7])
        self.assertAlmostEqual(pitch, 0.01)
        self.assertIsNone(WH.counts([0.01], 18))


class Reading(unittest.TestCase):
    def setUp(self):
        self.st = WH.template_stack(rows(), SPACING)
        self.holes = WH.find_holes(body([y for _, y in HIGH]))

    def test_the_template_stack_from_its_rows(self):
        st = self.st
        for a, b in zip(st["down"], DOWN):
            self.assertAlmostEqual(a, b)
        self.assertEqual(st["bottom"], 1.0)
        self.assertAlmostEqual(st["factors"][0][0], 1.0)
        self.assertAlmostEqual(st["factors"][1][0], math.cos(ANGLE / 2))
        self.assertAlmostEqual(st["regular"][0], math.cos(ANGLE))
        # the game's lengths: a spacing, then the blend, then the regular step
        ls = WH.game_lengths(st, SPACING, 6)
        self.assertAlmostEqual(ls[1], SPACING)
        self.assertAlmostEqual(ls[2], SPACING * (1 + math.cos(ANGLE / 2)))
        self.assertAlmostEqual(ls[3] - ls[2], PITCH)
        # top steps replace the first lengths, and the game's steps follow from the last
        ds = WH.drawn_lengths(st, SPACING, 6, [0.002, 0.002, 0.002])
        self.assertAlmostEqual(ds[3], 0.006)
        self.assertAlmostEqual(ds[5] - ds[4], PITCH)
        self.assertAlmostEqual(ds[4] - ds[3], ls[4] - ls[3])

    def test_the_game_reads_high_and_the_plan_reads_right_at_every_fill(self):
        dl = WH.along(self.holes, TOP, DOWN)
        hs = [h for _, h in dl]
        labels = [5, 7, 9, 11, 13, 15, 17, 18]
        # the control: the game's own stack, read through the holes, shows holes past 9 with 9 rounds: it reads high
        control = {n: got for n, got, _ in WH.reading(hs, labels, self.st, TOP, DOWN, AXIS, SPACING, CAPACITY, RADIUS, LENGTH)}
        self.assertEqual(control[9][:4], [5, 7, 9, 11])
        self.assertEqual(control[4][:1], [5])
        self.assertEqual(control[18], labels)
        p = WH.plan(self.holes, CAPACITY, self.st, TOP, DOWN, AXIS, SPACING, RADIUS, LENGTH)
        self.assertEqual(p["labels"], labels)
        self.assertLess(p["before"], p["of"])
        self.assertEqual((p["right"], p["of"]), (19, 19))
        self.assertEqual(len(p["steps"]), 4)                    # the rounds under the top one, down to the first hole's count
        self.assertLess(sum(p["steps"][:3]) + RADIUS, 0.012 - 0.001)  # with 4, the bottom round's edge stays clear of hole 5
        self.assertAlmostEqual(p["spacing"] * math.cos(ANGLE), p["pitch"], places=5)
        after = {n: (got, want) for n, got, want in WH.reading(hs, labels, self.st, TOP, DOWN, AXIS, p["spacing"], CAPACITY,
                                                               RADIUS, LENGTH, p["steps"])}
        for n in (0, 4, 5, 6, 9, 10, 17, 18):
            self.assertEqual(after[n][0], after[n][1], "fill %d" % n)
        self.assertEqual(after[9][0], [5, 7, 9])
        self.assertEqual(after[4][0], [])

    def test_holes_cut_for_the_games_stack_need_no_steps(self):
        # each hole where the game's own bottom round would show it and the next would not
        ls = WH.game_lengths(self.st, SPACING, CAPACITY)
        ys = [TOP[1] - ls[n - 1] - (RADIUS - PITCH / 2) for n in (5, 7, 9, 11, 13, 15, 17, 18)]
        holes = WH.find_holes(body(ys))
        p = WH.plan(holes, CAPACITY, self.st, TOP, DOWN, AXIS, SPACING, RADIUS, LENGTH)
        self.assertEqual(p["before"], p["of"])


class Converter(unittest.TestCase):
    def test_the_writer_marks_format_4(self):
        w = PackageWriter.__new__(PackageWriter)
        w.definitions, w.items, w.materials, w.sounds = [], [], [], []
        w.producer, w.source = "t", "t"

        class Ix:
            index = []
        w.meshes = Ix()
        w.items = [{"id": "M", "kind": "magazine", "magazine": {"template": "X", "stack": {"topSteps": [0.002]}}}]
        self.assertEqual(w.doc({})["version"], 4)
        w.items = [{"id": "G", "kind": "firearm_from_template", "firearm": {"template": "X", "rails": [{"node": "R", "length": 0}]}}]
        self.assertEqual(w.doc({})["version"], 4)
        w.items = [{"id": "G", "kind": "firearm_from_template", "firearm": {"template": "X", "points": {"wellEntry": "Mouth"}}}]
        self.assertEqual(w.doc({})["version"], 4, "a well entry alone is format 4")
        w.items = [{"id": "G", "kind": "firearm_from_template", "firearm": {"template": "X", "points": {"well": "Well"}}}]
        self.assertEqual(w.doc({})["version"], 2)

    def test_a_package_with_steps_and_rails_passes_the_validator(self):
        d = {"format": "tubekit.items", "version": 4, "minReader": 1, "materials": [], "meshes": [], "items": [
            {"id": "M", "kind": "magazine", "name": "M", "nodes": [{"name": "Body"}],
             "magazine": {"template": "GPistol_9mm_17rd_Magazine", "capacity": 18,
                          "stack": {"spacing": 0.0092, "curveRadius": None, "topSteps": [0.0023] * 4}}},
            {"id": "G", "kind": "firearm_from_template", "name": "G", "nodes": [{"name": "Frame"}, {"name": "Under", "parent": "Frame"}],
             "firearm": {"template": "M1911A1", "rails": [{"node": "Under", "length": 0}]}}]}
        r = itempkg.read(json.dumps(d))
        self.assertIsNone(r["error"])
        self.assertEqual(sorted(r["items"]), ["G", "M"])
        self.assertEqual(r["warnings"], [])


if __name__ == "__main__":
    unittest.main()
