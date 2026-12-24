"""The offline tests of the Unity package's Model folder and its shared copies. Nothing here starts Unity.

    python tests\\unity\\test_unity_model.py

- The shared copies in unity\\com.retubed.tubekit\\Editor\\Shared match their originals (tools\\sync_unity_shared.py),
  and the sync tool finds a copy that differs.
- With TUBEKIT_RETUBED set to a RETUBED folder (as tests\\items\\test_items.py takes it): the Model folder's Unity-free
  files (PackageWriter.cs, PkgCompare.cs, MeshBytes.cs, TextureBytes.cs, TemplateModel.cs, HandShapeModel.cs, and the hand
  sheet's reader HandSheet.cs), compiled with the shared reader and
  tests\\unity\\ModelHarness.cs on RETUBED's .NET:
  - every valid package vector in tests\\items\\vectors and the example of docs\\ITEM_PACKAGE.md: read, written, and
    read again give the same document, writing that again gives the same text, and Python's reader reads the written
    text as the same items,
  - hard text (quotes, control characters, the two line separators, surrogates) is written safely and reads back,
  - the mesh byte core gives the bytes of python\\tubekit_py\\unity\\meshes.py's pack for generated meshes (with and
    without tangents, uv1, colors, 32-bit indices), and packs the converter's bytes back to the same bytes,
  - 16-bit WAV files pass the shared WAV reader, and the texture header matches textures.py's pack_f45t,
  - TemplateModel on every valid vector: the least version and minReader the content needs (the text otherwise the
    same, format 5 only for an item with a hub block), the unused definitions in the reader's own sentences, the canonical order of the tables (numbered,
    complete, the same twice, and read back the same), and references to calibers and fits classified as the reader
    takes them.
  - HandShapeModel: the hand shapes an export writes (no change left out, a main shape's empty game hand left out, a
    state's kept), the reader reads them back the same, the canonical order, the two hand shape packages, and a
    template's grab points and blend IDs found in a hand sheet as the game finds them.
"""
import glob
import json
import os
import random
import shutil
import struct
import subprocess
import sys
import tempfile
import unittest

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, "..", ".."))
PACKAGE = os.path.join(ROOT, "unity", "com.retubed.tubekit")
SHARED = os.path.join(PACKAGE, "Editor", "Shared")
MODEL = os.path.join(PACKAGE, "Editor", "Model")
VECTORS = os.path.join(ROOT, "tests", "items", "vectors")
sys.path.insert(0, os.path.join(ROOT, "python"))
sys.path.insert(0, os.path.join(ROOT, "tools"))
sys.path.insert(0, os.path.join(ROOT, "tests", "items"))
import sync_unity_shared  # noqa: E402
from tubekit_py import itempkg  # noqa: E402
from tubekit_py.unity import meshes, textures  # noqa: E402

SHARED_SOURCES = ["PackageJson.cs", "PackageModel.cs", "PackageReader.cs", "ImportFiles.cs", "WavReader.cs", "HandJoints.cs", "HandChange.cs",
                  "HubMath.cs"]
MODEL_SOURCES = ["PackageWriter.cs", "PkgCompare.cs", "MeshBytes.cs", "TextureBytes.cs", "TemplateModel.cs", "HandShapeModel.cs",
                 "HandSheet.cs"]


def f32(x):
    return struct.unpack("<f", struct.pack("<f", x))[0]


class SharedCopies(unittest.TestCase):
    def test_copies_match(self):
        r = subprocess.run([sys.executable, os.path.join(ROOT, "tools", "sync_unity_shared.py"), "--check"],
                           capture_output=True, encoding="utf-8")
        self.assertEqual(r.returncode, 0, r.stdout + r.stderr)

    def test_check_names_a_copy_that_differs(self):
        tmp = tempfile.mkdtemp(prefix="tk_unity_shared_")
        old = sync_unity_shared.SHARED
        try:
            sync_unity_shared.SHARED = tmp
            self.assertEqual(len(sync_unity_shared.write_all()), len(sync_unity_shared.ORIGINALS))
            self.assertEqual(sync_unity_shared.differing(), [])
            p = os.path.join(tmp, "PackageReader.cs")
            with open(p, "ab") as f:
                f.write(b"// a hand edit\n")
            os.remove(os.path.join(tmp, "VendoMath.cs"))
            bad = dict(sync_unity_shared.differing())
            self.assertEqual(sorted(bad), ["PackageReader.cs", "VendoMath.cs"])
            self.assertEqual(sync_unity_shared.write_all(), ["PackageReader.cs", "VendoMath.cs"])
            self.assertEqual(sync_unity_shared.differing(), [])
            with open(p, "rb") as f:
                first = f.readline()
            self.assertTrue(first.startswith(b"// COPY of src\\Items\\Backend\\PackageReader.cs (TubeKit)."), first)
        finally:
            sync_unity_shared.SHARED = old
            shutil.rmtree(tmp, ignore_errors=True)


# ----------------------------------------------------------------------------- mesh cases
def mesh_cases():
    """generated meshes, each packed by the converter's own pack"""
    rnd = random.Random(45)

    def r(lo=-1.0, hi=1.0):
        return f32(rnd.uniform(lo, hi))

    def unit3():
        while True:
            v = [rnd.uniform(-1, 1) for _ in range(3)]
            n = sum(c * c for c in v) ** 0.5
            if n > 0.1:
                return tuple(f32(c / n) for c in v)

    def grid(nv):
        # positions on 1/128 steps (exact midpoints for the 6-decimal bounds rounding) and free values
        return [(f32(rnd.randint(-64, 64) / 128.0), r(-0.2, 0.3), f32(rnd.randint(-10, 10) / 1024.0)) for _ in range(nv)]

    def tris(nv, count, lo=0):
        return [rnd.randrange(lo, nv) for _ in range(count * 3)]

    cases = []

    def add(name, md, recalc=False):
        md.name = name
        md.recalc_tan = recalc
        flags, blob, ranges, bnd = meshes.pack(md, keep_uv1=True, keep_colors=True)
        flat = lambda a, n: None if a is None else [c for t in a for c in t[:n]]
        cases.append({"name": name, "pos": flat(md.pos, 3), "nrm": flat(md.nrm, 3), "tan": flat(md.tan, 4),
                      "uv0": flat(md.uv0, 2), "uv1": flat(md.uv1, 2), "col": flat(md.col, 4), "subs": md.subs,
                      "recalc": recalc, "pyHex": blob.hex(), "pyFlags": flags, "pyV": md.vcount,
                      "pyI": sum(x[1] for x in ranges), "pySub": ranges, "pyBounds": [round(float(x), 6) for x in bnd]})

    md = meshes.MeshData()
    md.pos = grid(24)
    md.nrm = [unit3() for _ in range(24)]
    # normals on the rounding edge: k.5 / 127 as a float
    md.nrm[0] = (f32(0.5 / 127), f32(-2.5 / 127), f32(63.5 / 127))
    md.tan = [unit3() + (1.0 if rnd.random() < 0.5 else -1.0,) for _ in range(24)]
    md.tan[1] = md.tan[1][:3] + (0.0,)
    md.uv0 = [(r(0, 1), r(0, 4)) for _ in range(24)]
    md.subs = [tris(24, 12)]
    add("tangents", md)

    md = meshes.MeshData()
    md.pos = grid(30)
    md.nrm = [unit3() for _ in range(30)]
    md.uv0 = [(r(), r()) for _ in range(30)]
    md.subs = [tris(30, 9)]
    add("normals_uv0_no_tangents", md)

    md = meshes.MeshData()
    md.pos = grid(30)
    md.nrm = [unit3() for _ in range(30)]
    md.uv0 = [(r(), r()) for _ in range(30)]
    md.subs = [tris(30, 9)]
    add("tangents_to_compute", md, recalc=True)

    md = meshes.MeshData()
    md.pos = grid(17)
    md.nrm = [unit3() for _ in range(17)]
    md.uv0 = [(r(), r()) for _ in range(17)]
    md.uv1 = [(r(0, 1), r(0, 1)) for _ in range(17)]
    md.col = [(f32(rnd.randint(0, 255) / 255.0), f32(rnd.random()), f32(0.5 / 255 * (2 * rnd.randint(0, 254) + 1)), 1.0) for _ in range(17)]
    md.subs = [tris(17, 1), tris(17, 2)]          # 9 indices: the index section is padded to 4 bytes
    add("uv1_colors_two_submeshes", md)

    md = meshes.MeshData()
    md.pos = grid(8)
    md.subs = [tris(8, 5)]
    add("positions_only", md)

    nv = 65536
    md = meshes.MeshData()
    md.pos = [(f32(i / 65536.0), f32((i % 256) / 256.0), 0.0) for i in range(nv)]
    md.nrm = [(0.0, 1.0, 0.0)] * nv
    md.subs = [tris(nv, 20, lo=65000), tris(nv, 3)]
    add("indices_32_bit", md)
    return cases


def retubed():
    return os.environ.get("TUBEKIT_RETUBED")


def valid_vector_files():
    out = []
    for d in sorted(glob.glob(os.path.join(VECTORS, "*"))):
        p = os.path.join(d, "items.json")
        e = os.path.join(d, "expected.json")
        if not os.path.isfile(p) or not os.path.isfile(e):
            continue
        with open(e, encoding="utf-8") as f:
            if json.load(f)["package"] == "error":
                continue
        out.append(p)
    return out


def doc_example(tmp):
    with open(os.path.join(ROOT, "docs", "ITEM_PACKAGE.md"), encoding="utf-8") as f:
        text = f.read()
    start = text.index("```json", text.index("## A complete example")) + len("```json")
    body = text[start:text.index("```", start)]
    p = os.path.join(tmp, "example_items.json")
    with open(p, "w", encoding="utf-8", newline="\n") as f:
        f.write(body)
    return p


@unittest.skipUnless(retubed(), "set TUBEKIT_RETUBED to a RETUBED folder for the C# side")
class ModelHarness(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        import build
        r = retubed()
        dotnet = os.path.join(r, "app", "dotnet", "dotnet.exe")
        base = os.path.join(os.path.dirname(dotnet), "shared", "Microsoft.NETCore.App")
        ver = sorted(os.listdir(base), key=lambda v: [int(x) if x.isdigit() else 0 for x in v.split(".")])[-1]
        refs = [f for f in sorted(glob.glob(os.path.join(base, ver, "*.dll"))) if build.is_managed(f)]
        cls.work = tempfile.mkdtemp(prefix="tk_unity_model_")
        tool = os.path.join(cls.work, "ModelHarness.dll")
        srcs = ([os.path.join(HERE, "ModelHarness.cs")] + [os.path.join(SHARED, f) for f in SHARED_SOURCES]
                + [os.path.join(MODEL, f) for f in MODEL_SOURCES])
        ok, errs, warns, text = build.compile_dll(refs, srcs, tool, build.find_csc(os.path.join(r, "app", "tools", "roslyn")), dotnet,
                                                  extra=["-target:exe", "-langversion:9.0", "-nullable:disable"])
        if not ok:
            raise AssertionError("the harness does not compile:\n" + ("\n".join(errs[:40]) or text))
        cls.warnings = [w for w in warns if "\\Model\\" in w or "\\tests\\unity\\" in w]
        with open(os.path.join(cls.work, "ModelHarness.runtimeconfig.json"), "w", encoding="utf-8") as f:
            json.dump({"runtimeOptions": {"tfm": "net" + ver.split(".")[0] + ".0", "framework": {"name": "Microsoft.NETCore.App", "version": ver}}}, f)
        cls.env = dict(os.environ, DOTNET_ROOT=os.path.dirname(dotnet), DOTNET_MULTILEVEL_LOOKUP="0", DOTNET_ROLL_FORWARD="Major",
                       DOTNET_CLI_TELEMETRY_OPTOUT="1", DOTNET_NOLOGO="1")
        cls.cmd = [dotnet, tool]

    @classmethod
    def tearDownClass(cls):
        shutil.rmtree(cls.work, ignore_errors=True)

    def run_tool_lines(self, *args):
        r = subprocess.run(self.cmd + list(args), capture_output=True, encoding="utf-8", env=self.env)
        self.assertEqual(r.returncode, 0, r.stderr)
        return r.stdout.splitlines()

    def run_tool(self, *args):
        r = subprocess.run(self.cmd + list(args), capture_output=True, encoding="utf-8", errors="surrogatepass", env=self.env)
        self.assertEqual(r.returncode, 0, r.stdout + r.stderr)
        return [json.loads(ln) for ln in r.stdout.splitlines() if ln.strip()]

    def test_no_warnings_in_model_files(self):
        self.assertEqual(self.warnings, [])

    def test_writer_round_trip(self):
        out = os.path.join(self.work, "written")
        os.makedirs(out, exist_ok=True)
        files = valid_vector_files() + [doc_example(self.work)]
        self.assertGreater(len(files), 8)
        results = self.run_tool("roundtrip", out, *files)
        self.assertEqual(len(results), len(files))
        for src, res in zip(files, results):
            name = os.path.basename(os.path.dirname(src)) if src.endswith(os.sep + "items.json") else os.path.basename(src)
            with self.subTest(name):
                self.assertIsNone(res["error"])
                self.assertEqual(res["diffs"], [], "read, write, read differs")
                self.assertTrue(res["stable"], "writing what was read back gives other text")
                if res["items"]:
                    self.assertTrue(res["seen"].startswith("items[0].mass: "), res["seen"])
                with open(res["out"], encoding="utf-8") as f:
                    written = f.read()
                json.loads(written)          # plain JSON for any other reader
                if name == "example_items.json":
                    self.assertEqual(res["items"], 2)
                    continue
                # Python's reference validator reads the written text as the same items, with the vector's files
                folder = os.path.join(self.work, "pkg_" + name)
                shutil.copytree(os.path.dirname(src), folder)
                os.remove(os.path.join(folder, "expected.json"))
                with open(os.path.join(folder, "items.json"), "w", encoding="utf-8", newline="\n") as f:
                    f.write(written)
                a, b = itempkg.read_folder(os.path.dirname(src)), itempkg.read_folder(folder)
                self.assertIsNone(b["error"])
                self.assertEqual(b["items"], a["items"])
                import test_items
                self.assertEqual([test_items.digest(i) for i in b["itemData"]], [test_items.digest(i) for i in a["itemData"]])

    def test_numbers_as_people_write_them(self):
        """the package writer (JsonOut.Float) and the converter's (items.number) write the same plain text for a float"""
        import struct
        from tubekit_py import items as I
        values = [80.0, 1500.0, 0.025, 0.2, 0.19999996, 1e-5, -2.5e-6, 1e-7, 9.9e-8, 123456789.0, 1e14, 1e16, 3.4e38,
                  1.0, -1.0, 0.5, 1.17549435e-38, 65536.0, 0.0001, 12.75, 1e-9]
        hexes = ["%08x" % struct.unpack("<I", struct.pack("<f", v))[0] for v in values]
        got = self.run_tool_lines("numbers", *hexes)
        want = [I.number(v) for v in values]
        self.assertEqual(got, want)
        for s in got[:8] + got[9:11]:
            self.assertNotIn("E", s)
        self.assertEqual([got[8], got[11], got[12], got[20]], ["9.9E-08", "1E+16", "3.4E+38", "1E-09"])
        self.assertEqual(got[:6], ["80", "1500", "0.025", "0.2", "0.19999996", "0.00001"])
        for s, v in zip(got, values):
            if not s.startswith('"'):
                f = struct.unpack("<f", struct.pack("<f", float(s)))[0]
                self.assertEqual(f, struct.unpack("<f", struct.pack("<f", v))[0], s)

    def test_hard_text(self):
        res = self.run_tool("strings")[0]
        self.assertTrue(res["noLiteralSeparators"])
        self.assertTrue(res["noControl"])
        self.assertEqual(res["diffs"], [])
        self.assertEqual(res["producer"], res["want"])
        self.assertIn("\\u2028", res["json"])
        self.assertIn("\\ud800", res["json"])
        self.assertEqual(json.loads(res["json"])["producer"], res["want"])

    def test_mesh_bytes_match_python(self):
        cases = mesh_cases()
        path = os.path.join(self.work, "mesh_cases.json")
        with open(path, "w", encoding="utf-8") as f:
            json.dump({"cases": cases}, f)
        results = self.run_tool("mesh", path)
        packs = [x for x in results if "refuse" not in x]
        self.assertEqual(len(packs), len(cases))
        for c, res in zip(cases, packs):
            with self.subTest(c["name"]):
                self.assertNotIn("error", res, res.get("error"))
                self.assertEqual(res["flags"], c["pyFlags"])
                self.assertEqual(res["hex"], c["pyHex"], "the bytes differ from meshes.pack")
                self.assertEqual((res["v"], res["i"]), (c["pyV"], c["pyI"]))
                self.assertEqual(res["sub"], c["pySub"])
                self.assertEqual([f32(float(x)) for x in res["bounds"]], [f32(x) for x in c["pyBounds"]])
                self.assertEqual(res["name2"], c["name"])
                self.assertNotIn("unpackError", res, res.get("unpackError"))
                self.assertNotIn("repackError", res, res.get("repackError"))
                self.assertEqual(res["repackHex"], c["pyHex"], "unpacked and packed again, the bytes differ")
                self.assertEqual(res["repackFlags"], c["pyFlags"])
                self.assertEqual(res["repackSub"], c["pySub"])
                self.assertTrue(res["damageCaught"])
        flags = {c["name"]: c["pyFlags"] for c in cases}
        self.assertEqual(flags["indices_32_bit"] & 16, 16)
        self.assertEqual(flags["tangents_to_compute"] & 64, 64)
        self.assertEqual(flags["uv1_colors_two_submeshes"] & (8 | 32), 8 | 32)
        refusals = [x for x in results if "refuse" in x]
        self.assertEqual(len(refusals), 5)
        for x in refusals:
            with self.subTest(x["refuse"]):
                self.assertTrue(x["refused"])
                self.assertTrue(x["why"])

    def test_template_model(self):
        files = valid_vector_files()
        results = self.run_tool("templates", *files)
        self.assertEqual(len(results), len(files) + 1)
        names = {}
        for src, res in zip(files, results):
            name = os.path.basename(os.path.dirname(src))
            names[name] = res
            with self.subTest(name):
                self.assertIsNone(res["error"])
                self.assertTrue(res["unusedSame"], "the unused definitions differ from the reader's warnings")
                self.assertTrue(res["versionRight"], (res["version"], res["minReader"]))
                self.assertEqual(res["versionDiffs"], [])
                self.assertTrue(res["numbered"])
                self.assertTrue(res["refs"])
                self.assertEqual(res["idempotent"], [])
                self.assertEqual(res["canonicalReads"], [])
        # the vectors this rests on
        self.assertEqual((names["ok_minimal"]["version"], names["ok_minimal"]["minReader"]), (1, 1))
        self.assertEqual((names["ok_round_full"]["version"], names["ok_round_full"]["minReader"]), (2, 1))
        self.assertEqual((names["ok_all_kinds"]["version"], names["ok_all_kinds"]["minReader"]), (2, 2))
        self.assertEqual(names["ok_round_full"]["meshesUsed"], 2)
        self.assertGreater(names["ok_unused_definitions"]["unused"], 0)
        self.assertGreater(names["ok_half_used_definitions"]["unused"], 0)
        self.assertEqual(names["ok_all_kinds"]["unused"], 0)
        self.assertEqual((names["ok_steps_and_rails"]["version"], names["ok_steps_and_rails"]["minReader"]), (4, 1))
        # each field of format 4 alone makes the package version 4
        for alone in ("ok_well_entry_only", "ok_steps_only", "ok_rail_only"):
            self.assertEqual(names[alone]["version"], 4, alone)
        self.assertEqual((names["steps_and_rails_in_version_3"]["version"], names["steps_and_rails_in_version_3"]["minReader"]), (2, 1))
        # a hub block makes the package version 5, and a package whose hub blocks were ignored needs only version 2
        for hub in ("ok_hub", "ok_hub_fields_alone", "hub_warnings", "hub_mistakes", "ok_hub_built"):
            self.assertEqual((names[hub]["version"], names[hub]["minReader"]), (5, 1), hub)
        self.assertEqual((names["hub_in_version_4"]["version"], names["hub_in_version_4"]["minReader"]), (2, 1))
        # props and attachments whose hub blocks were all left out (no price) need only format 1
        self.assertEqual((names["hub_built_mistakes"]["version"], names["hub_built_mistakes"]["minReader"]), (1, 1))
        refs = results[-1]
        self.assertGreater(refs["refs"], 10)
        self.assertEqual(refs["wrong"], [])

    def test_template_test_mod_packages(self):
        mod = os.path.join(ROOT, "tests", "templates", "mod", "items")
        files = [os.path.join(mod, "items.json"), os.path.join(mod, "own", "items.json"), os.path.join(mod, "format4", "items.json")]
        results = self.run_tool("templates", *files)[:-1]
        # format4's package holds a gun with format 8's hands, so it is version 8 with minReader 1
        self.assertEqual([(r["version"], r["minReader"]) for r in results], [(2, 1), (2, 2), (8, 1)])
        for r in results:
            with self.subTest(r["file"]):
                self.assertIsNone(r["error"])
                self.assertTrue(r["unusedSame"])
                self.assertEqual(r["unused"], 0)
                self.assertEqual(r["versionDiffs"], [])
                self.assertEqual(r["canonicalReads"], [])

    def test_hand_shapes(self):
        vector = os.path.join(VECTORS, "ok_hand_shapes", "items.json")
        mod = os.path.join(ROOT, "tests", "hands", "mod", "items", "items.json")
        sheet = os.path.join(ROOT, "tests", "hands", "vectors", "SamplePistol.handitem.json")
        results = self.run_tool("hands", vector, mod, sheet)
        self.assertGreater(len(results), 25)
        for res in results:
            with self.subTest(res["case"]):
                self.assertTrue(res["ok"], res["got"])

    def test_wav(self):
        for res in self.run_tool("wav"):
            with self.subTest(res["channels"]):
                self.assertIsNone(res["error"])
                self.assertEqual((res["gotChannels"], res["gotRate"], res["gotFrames"]), (res["channels"], res["rate"], res["frames"]))
                self.assertLess(res["worst"], 2.0 / 32768)

    def test_texture(self):
        results = self.run_tool("texture")
        for res in results[:-1]:
            with self.subTest(f"{res['fmt']} {res['w']}x{res['h']}"):
                self.assertTrue(res["read"], res["why"])
                self.assertTrue(res["chainSizes"])
                py = textures.pack_f45t(res["fmt"], res["w"], res["h"], res["mips"], bytes(res["dataLen"]), res["linear"])
                self.assertEqual(res["headerHex"], py[:28].hex())
                self.assertEqual(res["dataLen"], textures.chain_size(res["fmt"], res["w"], res["h"], res["mips"]))
        last = results[-1]
        self.assertEqual(last["up4"], [4, 4, 8, 1024])
        self.assertTrue(last["flatResize"])
        self.assertTrue(last["flatMips"])
        self.assertEqual(last["srgbGray"], 188)
        self.assertEqual(last["linearGray"], 128)


if __name__ == "__main__":
    unittest.main()
