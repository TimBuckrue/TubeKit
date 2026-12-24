"""turn_grips.py's offline test. Nothing here runs the game.

    python tests\\handgrips\\test_turn_grips.py

Stand-in hand sheets carry the turns the in-game suite hand-grips measured on the game's own items: the vertical
foregrip's grip (340, 0, 180) from its attach point, and the coffee mug's grip (270, 90, 0) in its root's frame. Turned
by the rule of Turn as the Game's, the test items' Grips are what items.json holds, and a sheet without attach is refused
for the foregrip with the line the inspector gives.
"""
import copy
import json
import os
import shutil
import sys
import tempfile
import unittest

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, "..", ".."))
sys.path.insert(0, HERE)
sys.path.insert(0, os.path.join(ROOT, "tests", "hands"))
import turn_grips  # noqa: E402
import test_handsheet as TH  # noqa: E402


def euler(x, y, z):
    q = TH._euler(x, y, z)
    return [round(c, 6) + 0.0 for c in TH.H._qnorm(q)]




class TurnGrips(unittest.TestCase):
    def setUp(self):
        self.dir = tempfile.mkdtemp(prefix="tk_turn_grips_")
        with open(os.path.join(ROOT, "tests", "hands", "vectors", "SamplePistol.handitem.json"), encoding="utf-8") as f:
            base = json.load(f)
        g = base["grabPoints"][0]
        for item, rot, attach in (("Foregrip_KVertForegrip", euler(20, 0, 0), {"pos": [0, -0.0111, 0.0219], "rot": euler(340, 0, 180)}),
                                  ("LootItem_CoffeeMug", euler(270, 90, 0), None)):
            d = copy.deepcopy(base)
            d["id"], d["contentId"] = item, "extref://footlong.base/" + item
            gp = copy.deepcopy(g)
            gp["rot"] = rot
            gp["attach"] = attach
            d["grabPoints"] = [gp]
            with open(os.path.join(self.dir, item + ".handitem.json"), "w", encoding="utf-8") as f:
                json.dump(d, f)

    def tearDown(self):
        shutil.rmtree(self.dir, ignore_errors=True)

    def test_items_json_is_what_the_rule_gives(self):
        self.assertEqual(turn_grips.main(["--hands", self.dir, "--check"]), 0)

    def test_the_foregrip_takes_the_turn_from_its_attach_point(self):
        self.assertEqual(turn_grips.turn(self.dir, "Foregrip_KVertForegrip", turn_grips.GRIPS[0][2]), euler(340, 0, 180))
        self.assertEqual(turn_grips.turn(self.dir, "LootItem_CoffeeMug", None), euler(270, 90, 0))

    def test_an_older_sheet_is_refused_for_an_attachment(self):
        p = os.path.join(self.dir, "Foregrip_KVertForegrip.handitem.json")
        with open(p, encoding="utf-8") as f:
            d = json.load(f)
        d["grabPoints"][0].pop("attach")
        with open(p, "w", encoding="utf-8") as f:
            json.dump(d, f)
        with self.assertRaises(SystemExit) as e:
            turn_grips.turn(self.dir, "Foregrip_KVertForegrip", turn_grips.GRIPS[0][2])
        self.assertIn("Read Hands again.", str(e.exception))


if __name__ == "__main__":
    unittest.main()
