"""The converter's magazine stack and follower, and a gun's chamber point (tubekit_py.arms, docs\\PORTING_H3VR.md): the
loose parts of a mesh and the follower among them, a body's rake, the template's stack read from its sheet, a stack of
two columns centered and spaced as the model's display rounds and turned to the body's rake, a stack straight or
curved by all its display rounds, every round drawn, and the
action point at the case head of a chambered round. Made-up numbers only: nothing here comes from a real mod."""
import json
import math
import os
import sys
import unittest

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import _support  # noqa: E402
from _support import pptr  # noqa: E402
import test_arms_convert as TA  # noqa: E402

from tubekit_py import arms as A  # noqa: E402
from tubekit_py.unity import level as L  # noqa: E402
from tubekit_py.unity import meshes as MS  # noqa: E402

# a made-up template sheet's stack: the top round centered, the second half across, then two columns 8 mm apart (4 mm
# each side) stepping 5 mm down, all turned 18 degrees nose up like a pistol magazine's rounds
ROT = [0.0, 0.0, 0.0, 1.0]
TILT = list(TA.rx(-18))
ROWS = [{"pos": [0.0, 0.024, -0.013], "rot": TILT}, {"pos": [0.002, 0.014, -0.013], "rot": TILT},
        {"pos": [-0.004, 0.005, -0.013], "rot": TILT}, {"pos": [0.004, 0.0, -0.013], "rot": TILT},
        {"pos": [-0.004, -0.005, -0.013], "rot": TILT}, {"pos": [0.004, -0.01, -0.013], "rot": TILT}]


def box_tris(x0, y0, z0, x1, y1, z1, lean=0.0):
    """the 12 triangles of a box, its top moved by lean along z per meter of height (a body that leans)"""
    def p(x, y, z):
        return (x, y, z + (y - y0) * lean)
    c = [p(x, y, z) for x in (x0, x1) for y in (y0, y1) for z in (z0, z1)]
    q = [(0, 1, 3, 2), (4, 6, 7, 5), (0, 4, 5, 1), (2, 3, 7, 6), (0, 2, 6, 4), (1, 5, 7, 3)]
    out = []
    for a, b, cc, d in q:
        out += [(c[a], c[b], c[cc]), (c[a], c[cc], c[d])]
    return out


class HelpersTest(unittest.TestCase):
    def test_loose_parts_and_a_subset(self):
        # two boxes in one mesh of two submeshes: the outer one split across both, the inner one in the second only
        md = MS.MeshData()
        md.pos, md.subs = [], [[], []]
        for k, tris in enumerate((box_tris(-0.01, -0.05, -0.015, 0.01, 0.05, 0.015), box_tris(-0.008, 0.03, -0.01, 0.008, 0.04, 0.01))):
            for n, t in enumerate(tris):
                base = len(md.pos)
                md.pos += list(t)
                md.subs[1 if k == 1 or n >= 6 else 0] += [base, base + 1, base + 2]
        md.nrm = [(0.0, 1.0, 0.0)] * len(md.pos)
        parts = A._loose_parts(md.pos, md.subs)
        self.assertEqual([len(p) for p in parts], [12, 12])
        self.assertEqual({s for s, _ in parts[0]}, {0, 1})
        self.assertEqual({s for s, _ in parts[1]}, {1})
        sub, kept = A._subset(md, parts[1])
        self.assertEqual(kept, [1])                       # the first submesh is left empty, so it is dropped
        self.assertEqual((len(sub.pos), len(sub.subs), len(sub.subs[0]), len(sub.nrm)), (36, 1, 36, 36))
        self.assertEqual(max(sub.subs[0]), 35)

    def test_the_follower_among_the_parts(self):
        body = [-0.01, -0.05, -0.02, 0.01, 0.06, 0.03]
        follower = ([-0.008, 0.035, -0.005, 0.008, 0.048, 0.028], 32)
        narrow = ([-0.002, 0.04, 0.0, 0.002, 0.05, 0.01], 40)        # a pin, not across the inside
        low = ([-0.008, -0.04, -0.005, 0.008, -0.03, 0.028], 50)      # at the bottom: no empty follower sits there
        outside = ([-0.008, 0.035, 0.04, 0.008, 0.048, 0.05], 60)     # in front of the body
        self.assertEqual(A._follower_pick(body, [narrow, low, outside, follower], 0.056), 3)
        self.assertIsNone(A._follower_pick(body, [narrow, low, outside], 0.056))

    def test_the_rake_of_a_leaning_body(self):
        lean = math.tan(math.radians(13.0))
        self.assertAlmostEqual(A._rake(box_tris(-0.01, -0.05, -0.02, 0.01, 0.06, 0.01, lean)), 13.0, places=3)
        self.assertAlmostEqual(A._rake(box_tris(-0.01, -0.05, -0.02, 0.01, 0.06, 0.01)), 0.0, places=6)

    def test_the_templates_stack_from_its_sheet(self):
        down, angle, step = A._template_column(ROWS)
        for a, b in zip(down, (0.0, -1.0, 0.0)):
            self.assertAlmostEqual(a, b)
        self.assertAlmostEqual(angle, math.degrees(math.atan2(0.008, 0.005)))
        self.assertAlmostEqual(step, math.hypot(0.008, 0.005))
        self.assertIsNone(A._template_column(ROWS[:3]))

    def test_the_turn_from_one_direction_to_another(self):
        q = A._from_to((0.0, -1.0, 0.0), (0.0, -math.cos(math.radians(13)), -math.sin(math.radians(13))))
        for a, b in zip(q, TA.rx(13)):
            self.assertAlmostEqual(a, b)


def two_column_magazine(b, family=4100, capacity=18):
    """a made-up first-game magazine with no follower and three display rounds in two columns, the top one on the
    right 3.5 mm out, the next on the left, all turned 2 degrees nose up"""
    root = b.go("Mag", asset="assets/mag.prefab")
    b.comp(root, "Rigidbody", {"m_Mass": 0.1, "m_Drag": 0, "m_AngularDrag": 0.05, "m_UseGravity": 1})
    body = b.go("Body", parent=root)
    TA.box(b, body)
    TA.collider(b, body, (0.02, 0.1, 0.03))
    places = [(0.0035, 0.056, 0.015), (-0.0035, 0.0505, 0.015), (0.0035, 0.045, 0.015)]
    shown = [b.go("Round", parent=root, pos=p, rot=TA.rx(-2)) for p in places]
    b.script(root, "FVRFireArmMagazine", {"ObjectWrapper": pptr(0), "SpawnLockable": 1, "MagazineType": family,
                                          "RoundType": 18, "m_capacity": capacity, "UsesFollower": 0,
                                          "DisplayBullets": [pptr(g) for g in shown]})
    return root


class StackTest(unittest.TestCase):
    def build(self, rake):
        cv, d = TA.converter(self, items=[{"source": "s", "prefab": "Pistol"}, {"source": "s", "prefab": "Mag"}])
        cv.sheets = os.path.join(d, "sheets")
        TA.made_up_sheets(cv.sheets)
        path = os.path.join(cv.sheets, "GPistol_9mm_17rd_Magazine.template.json")
        with open(path, encoding="utf-8") as fh:
            sh = json.load(fh)
        sh["magazine"]["topRound"] = {"pos": ROWS[0]["pos"], "rot": TILT}
        sh["magazine"]["stacks"] = [ROWS]
        with open(path, "w", encoding="utf-8") as fh:
            json.dump(sh, fh)
        cv.arms = A.Plan(cv)
        old = A.Writer.body_shape
        A.Writer.body_shape = lambda self: {"rake": rake, "split": None}
        self.addCleanup(setattr, A.Writer, "body_shape", old)
        b = _support.Prefabs()
        gun, mag = TA.pistol(b, family=4100, hammer=False), two_column_magazine(b)
        lv = L.Level(b.finish())
        for spec, g in (({"source": "s", "prefab": "Pistol"}, gun), ({"source": "s", "prefab": "Mag"}, mag)):
            cv.arms.add(spec, lv, g, None)
        cv.item(lv, gun, {"source": "s", "prefab": "Pistol"})
        it, why = cv.item(lv, mag, {"source": "s", "prefab": "Mag"})
        self.assertIsNone(why)
        return it["magazine"]

    def test_two_columns_centered_spaced_and_turned_to_the_rake(self):
        m = self.build(13.0)
        self.assertEqual((m["capacity"], m["visibleRounds"]), (18, 18))      # every round drawn, not the three shown
        st = m["stack"]
        self.assertAlmostEqual(st["top"]["pos"][0], 0.0, places=5)            # between the columns, as the game feeds
        # the top display round's case head: half a round (1.55 times the 19.2 mm case) behind its middle, which is
        # turned 2 degrees nose up
        self.assertAlmostEqual(st["top"]["pos"][1], 0.056 - 0.0192 * 1.55 / 2 * math.sin(math.radians(2)), places=5)
        # the columns 7 mm apart as the display rounds, in the template's angle: 7 mm over its sine
        angle = math.atan2(0.008, 0.005)
        self.assertAlmostEqual(st["spacing"], 0.007 / math.sin(angle), places=5)
        # the top round turned so that the template's stack, which turns with it, runs down the body's 13 degrees
        want = A._qmul(TA.rx(13), TILT)
        for a, b in zip(st["top"]["rot"], want):
            self.assertAlmostEqual(a, b, places=5)
        self.assertIsNone(st["curveRadius"])

    def test_without_a_rake_the_top_keeps_the_display_rounds_turn(self):
        st = self.build(None)["stack"]
        for a, b in zip(st["top"]["rot"], TA.rx(-2)):
            self.assertAlmostEqual(a, b, places=5)


def one_column_magazine(b, places, family=4100, capacity=10):
    """a made-up first-game magazine with no follower and display rounds at the given case-head places (x, y, z), each
    turned 5 degrees nose down. The rounds carry no mesh, so each is a 9x19 round centered on its origin: the places
    are shifted half a round forward to put the case heads where asked"""
    root = b.go("Mag", asset="assets/mag.prefab")
    b.comp(root, "Rigidbody", {"m_Mass": 0.1, "m_Drag": 0, "m_AngularDrag": 0.05, "m_UseGravity": 1})
    body = b.go("Body", parent=root)
    TA.box(b, body)
    half = 0.0192 * 1.55 / 2
    turn = TA.rx(5)
    fwd = (0.0, -math.sin(math.radians(5)), math.cos(math.radians(5)))
    shown = [b.go("Round", parent=root, pos=tuple(p[k] + fwd[k] * half for k in range(3)), rot=turn) for p in places]
    b.script(root, "FVRFireArmMagazine", {"ObjectWrapper": pptr(0), "SpawnLockable": 1, "MagazineType": family,
                                          "RoundType": 18, "m_capacity": capacity, "UsesFollower": 0,
                                          "DisplayBullets": [pptr(g) for g in shown]})
    return root


# made-up display rounds, case heads in mm (y, z), top first. A straight column 9.5 mm a round with a hand-placed
# wobble of up to 0.9 mm that changes sides, and a column on a 200 mm curve with a wobble of up to 0.3 mm
WOBBLY = [(40.0, -12.0), (30.4, -12.9), (21.1, -11.8), (11.4, -12.6), (2.0, -11.4), (-7.6, -12.3), (-17.0, -11.5),
          (-26.5, -12.4)]
ARC_R, ARC_STEP = 0.2, 0.0095
ARC_WOBBLE = [0.0, 0.0003, -0.0002, 0.0001, -0.0003, 0.0002, 0.0, -0.0001, 0.0002, -0.0002]


def arc_rounds():
    """ten case heads on a 200 mm circle whose center lies ahead of the column, so the bottom rounds swing forward
    as in a rifle magazine, with a small wobble along the radius"""
    out = []
    for k, w in enumerate(ARC_WOBBLE):
        a = -k * ARC_STEP / ARC_R
        r = ARC_R + w
        out.append((0.04 + r * math.sin(a), -0.01 + ARC_R - r * math.cos(a)))
    return out


class StackShapeTest(unittest.TestCase):
    def test_a_straight_column_with_a_wobble_is_straight(self):
        pts = [(y / 1000, z / 1000) for y, z in WOBBLY]
        self.assertIsNone(A._stack_curve(pts))
        # the old rule read the first three rounds as a circle of a few centimeters
        _, r, _ = A._circle_fit(pts[:3])
        self.assertLess(r, 0.1)

    def test_a_curved_column_with_a_wobble_is_curved(self):
        r = A._stack_curve(arc_rounds())
        self.assertIsNotNone(r)
        self.assertAlmostEqual(r, ARC_R, delta=0.01)

    def test_three_or_two_rounds_are_straight(self):
        self.assertIsNone(A._stack_curve(arc_rounds()[:3]))
        self.assertIsNone(A._stack_curve(arc_rounds()[:2]))

    def test_a_curve_no_magazine_has_is_straight(self):
        # rounds 9.5 mm apart on a 10 mm circle: no magazine column, so straight
        pts = [(0.01 * math.sin(k * 0.95), 0.01 * math.cos(k * 0.95)) for k in range(5)]
        self.assertIsNone(A._stack_curve(pts))

    def convert(self, places, columns=False):
        cv, d = TA.converter(self, items=[{"source": "s", "prefab": "Pistol"}, {"source": "s", "prefab": "Mag"}])
        old = A.Writer.body_shape
        A.Writer.body_shape = lambda self: {"rake": None, "split": None}
        self.addCleanup(setattr, A.Writer, "body_shape", old)
        b = _support.Prefabs()
        gun = TA.pistol(b, family=4100, hammer=False)
        mag = two_column_magazine(b) if columns else one_column_magazine(b, places)
        lv = L.Level(b.finish())
        for spec, g in (({"source": "s", "prefab": "Pistol"}, gun), ({"source": "s", "prefab": "Mag"}, mag)):
            cv.arms.add(spec, lv, g, None)
        cv.item(lv, gun, {"source": "s", "prefab": "Pistol"})
        it, why = cv.item(lv, mag, {"source": "s", "prefab": "Mag"})
        self.assertIsNone(why)
        return it

    def test_a_wobbly_straight_magazine_converts_straight_spaced_by_all_its_rounds(self):
        it = self.convert([(0.0, y / 1000, z / 1000) for y, z in WOBBLY])
        st = it["magazine"]["stack"]
        self.assertIsNone(st["curveRadius"])
        # the run from the top case head to the bottom one over its seven steps, not the first step alone (9.6 mm)
        top, bottom = WOBBLY[0], WOBBLY[-1]
        self.assertAlmostEqual(st["spacing"], math.dist(top, bottom) / 7 / 1000, places=5)
        self.assertNotIn("perRound", st)
        for a, b2 in zip(st["top"]["pos"], (0.0, 0.040, -0.012)):
            self.assertAlmostEqual(a, b2, places=4)
        self.assertIn("stack: 8 display rounds in the model: visibleRounds 10, straight in one column, 9.50 mm a round, "
                      "the top at the topmost round", "\n".join(it["_notes"]))

    def test_a_curved_magazine_converts_curved_spaced_along_its_curve(self):
        it = self.convert([(0.0, y, z) for y, z in arc_rounds()])
        st = it["magazine"]["stack"]
        self.assertAlmostEqual(st["curveRadius"], ARC_R, delta=0.01)
        self.assertAlmostEqual(st["spacing"], ARC_STEP, delta=0.0001)
        self.assertRegex("\n".join(it["_notes"]), r"curved in one column of (19[89]|20[012]) mm radius, 9.50 mm a round")

    def test_three_rounds_in_two_columns_are_a_straight_stack_centered_between_them(self):
        it = self.convert(None, columns=True)
        st = it["magazine"]["stack"]
        self.assertIsNone(st["curveRadius"])
        self.assertAlmostEqual(st["top"]["pos"][0], 0.0, places=5)
        # the mean step across the zigzag: 7 mm across and 5.5 mm down each time
        self.assertAlmostEqual(st["spacing"], math.hypot(0.007, 0.0055), places=4)
        self.assertIn("straight in two columns", "\n".join(it["_notes"]))
        self.assertIn("centered between the columns", "\n".join(it["_notes"]))


class ActionPointTest(unittest.TestCase):
    def test_the_action_is_the_case_head_behind_the_first_games_chamber(self):
        # the first game's chamber at (0, 0.03, 0.05): the case head is half a round back along its +z
        cv, d = TA.converter(self)
        b = _support.Prefabs()
        root = TA.pistol(b, hammer=False)
        lv = L.Level(b.finish())
        ch = next(g for g in lv.walk(root) if lv.gos[g]["m_Name"] == "_Chamber")
        half = 0.0192 * 1.55 / 2               # a 9x19 round without its sheet: 1.55 times its 19.2 mm case
        head = A._case_head(lv, ch, root, 2 * half)
        m = lv.relative(ch, root)
        fwd = [m[2], m[6], m[10]]
        for k in range(3):
            self.assertAlmostEqual(head[k], m[3 + 4 * k] - fwd[k] * half)
        it, why = cv.item(lv, root, {"source": "s", "prefab": "Pistol"})
        nodes = {n["name"]: n for n in it["nodes"]}
        self.assertEqual(nodes[it["firearm"]["points"]["action"]]["pos"], A.r5(head))


if __name__ == "__main__":
    unittest.main()
