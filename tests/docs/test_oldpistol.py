"""The docs' first-game mod OldPistol (tests\\docs\\shotmod\\h3vr): the folder kept in the repository is what TubeKit's own
converter writes for it today. It is made again into a temporary folder by make_oldpistol.py and compared file by file,
so a change of the converter that changes the window's rows (report.json), Hand Work (HANDWORK.md), or the templates
(choices.json) fails here until the folder is made again:

    python tests\\docs\\shotmod\\h3vr\\make_oldpistol.py

Nothing here starts Unity or the game.
"""
import json
import os
import shutil
import subprocess
import sys
import tempfile
import unittest

HERE = os.path.dirname(os.path.abspath(__file__))
MAKER = os.path.join(HERE, "shotmod", "h3vr", "make_oldpistol.py")
KEPT = os.path.join(HERE, "shotmod", "h3vr", "OldPistol")


class OldPistolTest(unittest.TestCase):
    def test_the_kept_folder_is_what_the_converter_writes(self):
        out = tempfile.mkdtemp(prefix="tk_oldpistol_")
        self.addCleanup(shutil.rmtree, out, True)
        target = os.path.join(out, "OldPistol")
        r = subprocess.run([sys.executable, MAKER, target], capture_output=True, text=True)
        self.assertEqual(r.returncode, 0, r.stdout + r.stderr)
        made, kept = sorted(os.listdir(target)), sorted(os.listdir(KEPT))
        self.assertEqual(made, kept, "the files differ: make the folder again with make_oldpistol.py")
        for f in made:
            with open(os.path.join(target, f), "rb") as a, open(os.path.join(KEPT, f), "rb") as b:
                self.assertEqual(a.read(), b.read(), f + " differs: make the folder again with make_oldpistol.py")

    def test_it_is_the_mod_the_pages_show(self):
        with open(os.path.join(KEPT, "report.json"), encoding="utf-8") as fh:
            rep = json.load(fh)
        self.assertEqual([(i["id"], i["kind"]) for i in rep["items"]],
                         [("OldPistol", "firearm_from_template"), ("OldPistolMagazine", "magazine"), ("OldPistolRound", "round")])
        self.assertEqual(rep["skipped"], {})
        self.assertTrue(rep["shippable"])
        # the window's "No sheet of ..." line: the converter ran with no sheets and asked for these
        self.assertEqual(rep["arms"]["sheetsWanted"], ["G17Gen3", "GPistol_9mm_17rd_Magazine", "Round_9x19mm_FMJ_115gr"])
        gun = rep["arms"]["items"]["mod:OldPistol"]
        self.assertEqual(gun["template"], "G17Gen3")
        self.assertTrue(gun["unbound"], "the gun's row says M not, with at least one part left unbound")


if __name__ == "__main__":
    unittest.main(verbosity=2)
