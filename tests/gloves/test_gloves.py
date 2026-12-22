"""The glove test mod's offline checks. Nothing here runs the game.

    python tests\\gloves\\test_gloves.py

- The package in tests\\gloves\\mod\\items is what make_package.py writes, byte for byte.
- TubeKit's reference validator (python\\tubekit_py\\itempkg.py) reads it as format 7: both gloves, nothing skipped,
  no warning, each on its template with its base map.
- Each texture is a .f45t TubeKit reads: DXT1, 512 x 512, every mip, a color map (not linear), its data the length its
  header says. The grid's four quarters have their colors where the UV layout puts them (DXT1's first color of a block
  in the middle of each quarter's light cell), and the stripes' first stripe is magenta.
- The mod's tubekit.json lists every suite its sources add, and its pair suites are among them.
"""
import filecmp
import os
import re
import shutil
import struct
import sys
import tempfile
import unittest

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, "..", ".."))
MOD = os.path.join(HERE, "mod")
DOCS = os.path.join(ROOT, "tests", "docs", "shotmod", "items", "gloves")
sys.path.insert(0, os.path.join(ROOT, "python"))
sys.path.insert(0, HERE)
from tubekit_py import itempkg  # noqa: E402
import make_package  # noqa: E402


def rgb565(c):
    return ((c >> 11) & 31) * 255 // 31, ((c >> 5) & 63) * 255 // 63, (c & 31) * 255 // 31


class GloveTestMod(unittest.TestCase):
    def test_package_is_current(self):
        """both packages, the test mod's and the docs' sample gloves, are what make_package.py writes"""
        tmp = tempfile.mkdtemp()
        try:
            old = make_package.PACKAGE, make_package.DOCS_PACKAGE
            make_package.PACKAGE, make_package.DOCS_PACKAGE = os.path.join(tmp, "items"), os.path.join(tmp, "docs")
            try:
                make_package.main()
            finally:
                make_package.PACKAGE, make_package.DOCS_PACKAGE = old
            for made, kept, files in ((os.path.join(tmp, "items"), os.path.join(MOD, "items"), ("items.json", "tex/grid.f45t", "tex/stripes.f45t")),
                                      (os.path.join(tmp, "docs"), DOCS, ("items.json", "tex/grid.f45t"))):
                cmp = filecmp.dircmp(made, kept)
                self.assertEqual((cmp.left_only, cmp.right_only), ([], []), kept)
                for rel in files:
                    a, b = os.path.join(made, *rel.split("/")), os.path.join(kept, *rel.split("/"))
                    self.assertTrue(filecmp.cmp(a, b, shallow=False), b + " is not what make_package.py writes: run it")
        finally:
            shutil.rmtree(tmp, ignore_errors=True)

    def test_docs_gloves_read(self):
        """the docs' sample gloves read as the page's Gloves: format 7, on Gloves_Tactical_1"""
        d = itempkg.read_folder(DOCS)
        self.assertIsNone(d["error"])
        self.assertEqual((d["version"], d["items"], d["skipped"], d["warnings"]), (7, ["Gloves"], [], []))
        self.assertEqual(d["itemData"][0]["gloves"]["template"], "Gloves_Tactical_1")

    def test_package_reads(self):
        d = itempkg.read_folder(os.path.join(MOD, "items"))
        self.assertIsNone(d["error"])
        self.assertEqual((d["version"], d["items"], d["skipped"], d["warnings"]), (7, ["TestGridGloves", "TestStripeGloves", "TestCamoGridGloves"], [], []))
        g = {it["id"]: it["gloves"] for it in d["itemData"]}
        self.assertEqual((g["TestGridGloves"]["template"], g["TestGridGloves"]["base"]), ("Gloves_Tactical_1", "tex/grid.f45t"))
        self.assertEqual((g["TestStripeGloves"]["template"], g["TestStripeGloves"]["base"]), ("Gloves_Utility_1", "tex/stripes.f45t"))

    def texture(self, name):
        with open(os.path.join(MOD, "items", "tex", name), "rb") as f:
            b = f.read()
        self.assertEqual(b[:4], b"F45T")
        version, flags, w, h, fmt, mips, length = struct.unpack_from("<HHIIIII", b, 4)
        self.assertEqual((version, flags & 1, w, h, fmt, mips), (1, 0, 512, 512, 10, 10))
        need = sum(max(1, (512 >> m) // 4) ** 2 * 8 for m in range(10))
        self.assertEqual((length, len(b)), (need, 28 + need))
        return b[28:]

    def block(self, data, x, y):
        """the first color of the DXT1 block of mip 0 at a pixel, y from the top of the picture (rows are stored bottom first)"""
        row = (511 - y) // 4
        c0, = struct.unpack_from("<H", data, (row * 128 + x // 4) * 8)
        return rgb565(c0)

    def test_grid_colors_where_the_uv_layout_puts_them(self):
        data = self.texture("grid.f45t")
        # a light cell of each quarter: cells of 32 pixels, light where the cell's column and row add up even
        for (x, y), name in (((8 + 64, 8 + 64), "red"), ((8 + 320, 8 + 64), "green"), ((8 + 64, 8 + 320), "blue"), ((8 + 320, 8 + 320), "yellow")):
            want = make_package.PATTERN_COLORS[name]
            got = self.block(data, x, y)
            self.assertTrue(all(abs(a - b) <= 8 for a, b in zip(got, want)), "%s at %d, %d: %s" % (name, x, y, got))
        self.assertEqual(self.block(data, 1, 1), (255, 255, 255))

    def test_stripes(self):
        data = self.texture("stripes.f45t")
        got = self.block(data, 100, 20)
        want = make_package.STRIPE_COLORS["magenta"]
        self.assertTrue(all(abs(a - b) <= 8 for a, b in zip(got, want)), got)
        self.assertEqual(self.block(data, 100, 2), (0, 0, 0))

    def test_suites_listed(self):
        import json
        with open(os.path.join(MOD, "tubekit.json"), encoding="utf-8") as f:
            tk = json.load(f)
        found = []
        for name in sorted(os.listdir(os.path.join(MOD, "src"))):
            with open(os.path.join(MOD, "src", name), encoding="utf-8") as f:
                found += re.findall(r'SelfTest\.Suite\("([^"]+)"', f.read())
        self.assertEqual(sorted(found), sorted(tk["suites"]))
        self.assertTrue(set(tk["pairSuites"]) <= set(tk["suites"]))
        self.assertEqual(tk["items"], "items")


if __name__ == "__main__":
    unittest.main()
