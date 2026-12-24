"""The skin test mod's offline checks. Nothing here runs the game.

    python tests\\skins\\test_skins.py

- The packages in tests\\skins\\mod\\items are what make_package.py writes, byte for byte.
- TubeKit's reference validator reads them as format 8: the four skins, and of the mistakes package the five it reads
  and the one with a missing file skipped with its reason.
- The paint texture is a DXT5 .f45t TubeKit reads, with every mip, and each part of it has the color and alpha the
  overlay suite expects where make_package.py says.
- The mod's tubekit.json lists every suite its sources add.
"""
import filecmp
import json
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
sys.path.insert(0, os.path.join(ROOT, "python"))
sys.path.insert(0, HERE)
from tubekit_py import itempkg  # noqa: E402
import make_package  # noqa: E402


def rgb565(c):
    return ((c >> 11) & 31) * 255 // 31, ((c >> 5) & 63) * 255 // 63, (c & 31) * 255 // 31


class SkinTestMod(unittest.TestCase):
    def test_packages_are_current(self):
        tmp = tempfile.mkdtemp()
        try:
            old = make_package.PACKAGE, make_package.MISTAKES, make_package.PARTS
            make_package.PACKAGE = os.path.join(tmp, "items")
            make_package.MISTAKES = os.path.join(make_package.PACKAGE, "mistakes")
            make_package.PARTS = os.path.join(make_package.PACKAGE, "parts")
            try:
                make_package.main()
            finally:
                make_package.PACKAGE, make_package.MISTAKES, make_package.PARTS = old
            for rel in ("items.json", "tex/grid.f45t", "tex/paint.f45t", "mistakes/items.json", "mistakes/tex/paint.f45t", "parts/items.json"):
                a, b = os.path.join(tmp, "items", *rel.split("/")), os.path.join(MOD, "items", *rel.split("/"))
                self.assertTrue(os.path.isfile(b) and filecmp.cmp(a, b, shallow=False), b + " is not what make_package.py writes: run it")
        finally:
            shutil.rmtree(tmp, ignore_errors=True)

    def test_package_reads(self):
        d = itempkg.read_folder(os.path.join(MOD, "items"))
        self.assertIsNone(d["error"])
        self.assertEqual((d["version"], d["items"], d["skippedSkins"], d["warnings"]), (8, [], [], []))
        self.assertEqual([s["id"] for s in d["skins"]], list(make_package.SKINS))
        self.assertEqual([s["name"] for s in d["skins"]], list(make_package.SKINS.values()))

    def test_mistakes_read(self):
        d = itempkg.read_folder(os.path.join(MOD, "items", "mistakes"))
        self.assertIsNone(d["error"])
        self.assertEqual([s["id"] for s in d["skins"]], ["NoSuchItem", "NoSuchMaterial", "OtherShader", "StillLoads", "TintOnlyNoBase"])
        self.assertEqual(d["skippedSkins"], [["MissingFile", "materials[0].base: the file tex/none.f45t is missing."]])

    def test_parts_read(self):
        d = itempkg.read_folder(os.path.join(MOD, "items", "parts"))
        self.assertIsNone(d["error"])
        self.assertEqual((d["version"], d["minReader"], d["items"], d["skipped"], d["warnings"]),
                         (8, 8, ["PartBox", "PartNoColliders", "PartMistakes"], [], []))
        box = d["itemData"][0]
        self.assertEqual([n["gamePart"] for n in box["nodes"]],
                         [None, {"item": "G17Gen3", "part": "G17Gen3_Slide", "colliders": False}, {"item": "Modern1911", "part": "", "colliders": True}])

    def test_paint(self):
        with open(os.path.join(MOD, "items", "tex", "paint.f45t"), "rb") as f:
            b = f.read()
        self.assertEqual(b[:4], b"F45T")
        version, flags, w, h, fmt, mips, length = struct.unpack_from("<HHIIIII", b, 4)
        self.assertEqual((version, flags & 1, w, h, fmt, mips), (1, 0, 512, 512, 12, 10))
        need = sum(max(1, (512 >> m) // 4) ** 2 * 16 for m in range(10))
        self.assertEqual((length, len(b)), (need, 28 + need))
        data = b[28:]

        def block(x, y):
            """alpha and first color of mip 0's block at a pixel, y from the top of the picture"""
            off = (((511 - y) // 4) * 128 + x // 4) * 16
            c0, = struct.unpack_from("<H", data, off + 8)
            return data[off], rgb565(c0)
        self.assertEqual(block(100, 100)[0], 0)
        a, c = block(400, 100)
        self.assertEqual(a, 255)
        self.assertTrue(all(abs(p - q) <= 8 for p, q in zip(c, make_package.PAINT_TOP)), c)
        a, c = block(400, 400)
        self.assertEqual(a, 255)
        self.assertTrue(all(abs(p - q) <= 8 for p, q in zip(c, make_package.PAINT_BOTTOM)), c)
        self.assertEqual(block(240, 300)[0], 128)

    def test_suites_listed(self):
        with open(os.path.join(MOD, "tubekit.json"), encoding="utf-8") as f:
            tk = json.load(f)
        found = []
        for name in sorted(os.listdir(os.path.join(MOD, "src"))):
            with open(os.path.join(MOD, "src", name), encoding="utf-8") as f:
                found += re.findall(r'SelfTest\.Suite\("([^"]+)"', f.read())
        self.assertEqual(sorted(found), sorted(tk["suites"]))
        self.assertEqual((tk["items"], tk["tubekit"]), ("items", "1.2.0"))


if __name__ == "__main__":
    unittest.main()
