"""The level feature "particles" offline: the code tools\\gen_particles.py writes from the one list of fields is
current, the in-game test's package reads as its suite expects, and the round trip cases name every field.

    python tests\\levels\\test_particles.py
"""
import os
import subprocess
import sys
import unittest

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, "..", ".."))
sys.path.insert(0, os.path.join(ROOT, "python"))
sys.path.insert(0, os.path.join(ROOT, "tools"))
from tubekit_py.levelfeatures import particles_spec as S  # noqa: E402
import gen_particles as G  # noqa: E402


class ParticlesTest(unittest.TestCase):
    def test_generated_files_are_current(self):
        r = subprocess.run([sys.executable, "-E", "-s", os.path.join(ROOT, "tools", "gen_particles.py"), "--check"], capture_output=True, text=True)
        self.assertEqual(r.returncode, 0, r.stdout + r.stderr)

    def test_every_field_has_a_round_trip_case_or_a_test_of_its_own(self):
        by_hand = {"material", "streams", "bursts", "subEmitters"}
        for m, n, k in S.all_fields():
            with self.subTest(m + "." + n):
                self.assertTrue(G.case_values(m, n, k) or k[0] in by_hand)

    def test_in_game_packages_read_as_their_suites_expect(self):
        for script in ("make_particles.py", "make_surface.py"):
            with self.subTest(script):
                r = subprocess.run([sys.executable, "-E", "-s", os.path.join(HERE, "mod", script)], capture_output=True, text=True)
                self.assertEqual(r.returncode, 0, r.stdout + r.stderr)


if __name__ == "__main__":
    unittest.main()
