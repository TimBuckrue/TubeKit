"""The recipe parser and the ownership marking: which outputs may be shipped."""
import copy
import json
import os
import sys
import unittest

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import _support  # noqa: E402
from tubekit_py import cache as C  # noqa: E402
from tubekit_py import origin as O  # noqa: E402
from tubekit_py import recipe as R  # noqa: E402

GOOD = {
    "format": "tubekit.recipe", "version": 1, "name": "Test", "producerVersion": "1.0.0", "cacheFormat": 2,
    "sources": [
        {"id": "mine", "files": ["bundles/data", "bundles/late_data"], "own": True},
        {"id": "pack", "mod": "../OldMod", "own": True},
        {"id": "game", "h3vr": "h3vr_Data/StreamingAssets/some_bundle", "own": False},
    ],
    "defaults": {"grab": {"copyFrom": "Laser_Nstar"}},
    "items": [{"source": "mine", "prefab": "Thing", "id": "Thing_1", "kind": "prop", "mass": 0.5},
              {"source": "game", "asset": "assets/x.prefab"}],
    "all": [{"source": "pack"}],
}


def errors(doc):
    try:
        R.parse(doc, "C:\\RETUBED\\recipes", "r.json")
    except R.RecipeError as e:
        return str(e).splitlines()
    return []


class RecipeTest(unittest.TestCase):
    def test_good_recipe(self):
        rc = R.parse(copy.deepcopy(GOOD), os.path.join("C:\\", "RETUBED", "recipes"), "r.json")
        self.assertEqual(rc.cache_format, 2)
        self.assertEqual(rc.producer_version, "1.0.0")
        self.assertEqual(rc.sources["mine"].paths[0], os.path.normpath("C:\\RETUBED\\recipes\\bundles\\data"))
        self.assertEqual(rc.sources["pack"].paths[0], os.path.normpath("C:\\RETUBED\\OldMod"))
        self.assertEqual(rc.sources["game"].kind, "h3vr")
        self.assertFalse(rc.shippable)
        self.assertEqual([s.id for s in rc.used_sources()], ["mine", "game", "pack"])
        self.assertNotIn("RETUBED", rc.sources["mine"].what())         # no local path in a description

    def test_own_is_required_and_h3vr_is_never_own(self):
        d = copy.deepcopy(GOOD)
        del d["sources"][0]["own"]
        self.assertTrue(any("sources[0].own: is required" in e for e in errors(d)))
        d = copy.deepcopy(GOOD)
        d["sources"][2]["own"] = True
        self.assertTrue(any("never the mod author's own" in e for e in errors(d)))

    def test_mistakes_each_reported(self):
        d = copy.deepcopy(GOOD)
        d["format"] = "x"
        d["version"] = 9
        d["sources"][1]["id"] = "mine"
        d["sources"][2]["h3vr"] = "../outside"
        d["items"][0]["source"] = "nope"
        d["items"][1]["prefab"] = "both"
        d["items"][0]["mass"] = 0
        e = errors(d)
        for want in ("format:", "version: is 9", "sources[1].id: mine is used twice", "sources[2].h3vr",
                     "items[0].source", "items[1]: needs exactly one", "items[0].mass"):
            self.assertTrue(any(want in x for x in e), (want, e))

    def test_nothing_to_convert(self):
        d = copy.deepcopy(GOOD)
        d["items"], d["all"] = [], []
        self.assertTrue(any("converts nothing" in e for e in errors(d)))

    def test_load_reports_bad_json(self):
        p = os.path.join(_support.tmpdir(self), "bad.json")
        with open(p, "w") as f:
            f.write("{ not json")
        with self.assertRaises(R.RecipeError):
            R.load(p)


class OriginTest(unittest.TestCase):
    def test_own_sources_may_ship(self):
        rec = O.record([{"id": "a", "kind": "mod", "own": True, "what": "a mod"}])
        self.assertTrue(rec["shippable"])

    def test_one_foreign_source_makes_it_unshippable(self):
        rec = O.record([{"id": "a", "kind": "mod", "own": True, "what": "a mod"},
                        {"id": "b", "kind": "mod", "own": False, "what": "someone's mod"}])
        self.assertFalse(rec["shippable"])
        self.assertIn("someone's mod", rec["reason"])

    def test_h3vr_is_never_shippable_even_if_marked(self):
        rec = O.record([{"id": "g", "kind": "h3vr", "own": True, "what": "H3VR"}])
        self.assertFalse(rec["shippable"])
        self.assertFalse(rec["sources"][0]["own"])

    def test_marker_file_and_checks(self):
        d = _support.tmpdir(self)
        out = C.OutputFolder(d)
        self.assertEqual(O.may_ship(d), (True, "It has no origin marker."))
        O.write(out, [{"id": "g", "kind": "h3vr", "own": False, "what": "H3VR, a bundle"}])
        ok, why = O.may_ship(d)
        self.assertFalse(ok)
        self.assertIn("Never put it in a mod's zip", why)
        self.assertEqual(O.check(d), [])
        # a hand-edited marker that claims more than its sources allow is caught
        p = os.path.join(d, O.MARKER)
        with open(p) as f:
            m = json.load(f)
        m["shippable"] = True
        with open(p, "w") as f:
            json.dump(m, f)
        self.assertTrue(O.check(d))
        # a marker of a newer version, or one that is not JSON, is not shipped
        m["version"] = 2
        with open(p, "w") as f:
            json.dump(m, f)
        self.assertFalse(O.may_ship(d)[0])
        with open(p, "w") as f:
            f.write("{")
        self.assertFalse(O.may_ship(d)[0])


if __name__ == "__main__":
    unittest.main()
