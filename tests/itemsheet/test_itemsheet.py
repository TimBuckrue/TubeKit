"""The item sheet's offline tests (docs\\ITEM_SHEET.md). Nothing here runs the game or Unity.

    python tests\\itemsheet\\test_itemsheet.py

- The sample sheet in tests\\itemsheet\\vectors is made up (make_vectors.py) and is what it writes.
- The Python reader (python\\tubekit_py\\itemsheet.py) on the vectors and on broken copies of them, each with the path
  of its mistake. Each renderer's entry is checked against its mesh file. What a skin may name and what a game part
  may name.
- The format page's example reads.
- With TUBEKIT_RETUBED set to a RETUBED folder: the Unity package's reader (Editor\\Model\\ItemSheet.cs with
  HandSheet.cs, HandJoints, and the shared JSON reader), compiled with tests\\itemsheet\\ItemSheetHarness.cs on
  RETUBED's .NET, reads every vector and broken copy as the Python reader does: the same values and the same mistake
  with the same text, and checks each renderer against its file alike.
"""
import copy
import glob
import json
import os
import re
import shutil
import subprocess
import sys
import tempfile
import unittest

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, "..", ".."))
PACKAGE = os.path.join(ROOT, "unity", "com.retubed.tubekit")
sys.path.insert(0, os.path.join(ROOT, "python"))
sys.path.insert(0, os.path.join(ROOT, "tools"))
sys.path.insert(0, HERE)
from tubekit_py import itemsheet as I  # noqa: E402
import make_vectors as MV  # noqa: E402

VECTORS = MV.VECTORS


# ---- the digests: the same text as ItemSheetHarness.cs's ------------------------------------------------------------
def n(x):
    import struct
    v = round(struct.unpack("<f", struct.pack("<f", x))[0], 5)
    return "0" if v == 0 else ("%.5f" % v).rstrip("0").rstrip(".")


def v(a):
    return "(" + " ".join(n(x) for x in a) + ")"


def t(s):
    return "-" if s is None else s


def b(x):
    return "1" if x else "0"


def digest_run(s):
    out = [f"run {s['version']} {s['minReader']} {t(s['tubekit'])} {t(s['retubed'])} {t(s['game'])} {t(s['unity'])} {t(s['written'])}"]
    out += [f"item {i['id']} {t(i['contentId'])} {i['name']} {i['file']}" for i in s["items"]]
    return out + ["problem " + p for p in s["problems"]]


def digest_item(s):
    out = [f"item {s['version']} {s['minReader']} {s['id']} {s['contentId']} {s['name']} {t(s['tubekit'])} {t(s['retubed'])} "
           f"{t(s['game'])} {t(s['unity'])} {t(s['written'])}"]
    out += [f"object {o['path']}|{o['name']} {t(o['parent'])} {o['parentIndex']} {v(o['pos'])}{v(o['rot'])}{v(o['scale'])} "
            f"{b(o['active'])}{b(o['item'])}" for o in s["objects"]]
    out += [f"renderer {r['path']} {r['object']} {r['file']} {t(r['mesh'])} {b(r['skinned'])}{b(r['enabled'])} {r['vertices']} "
            f"{r['triangles']} {r['submeshes']} [{' '.join(t(m) for m in r['materials'])}] {b(r['own'])}" for r in s["renderers"]]
    out += [f"material {m['name']} {t(m['shader'])} {t(m['texture'])} {'-' if m['size'] is None else '%dx%d' % tuple(m['size'])} "
            f"{t(m['baseMap'])} {'-' if m['color'] is None else v(m['color'])} {b(m['shader'] == I.STANDARD_SHADER)}"
            for m in s["materials"]]
    out.append("own [" + " ".join(I.own_materials(s)) + "]")
    out.append("parts [" + " ".join(p or "(whole)" for p in I.part_paths(s)) + "]")
    return out + ["problem " + p for p in s["problems"]]


def read_any(path):
    low = path.lower()
    if low.endswith(I.MESH_SUFFIX):
        r = I.read_mesh_file(path)
        return r, ["mesh " + str(r["mesh"]["left"]["vertices"] if r["mesh"]["left"] else 0)] if r["mesh"] else []
    if low.endswith(I.ITEM_SUFFIX):
        r = I.read_file(path)
        return r, digest_item(r["item"]) if r["item"] else []
    r = I.read_run_file(path)
    return r, digest_run(r["run"]) if r["run"] else []


# ---- broken copies: (name, file, change, the mistake's path) --------------------------------------------------------
def _set(path, value):
    def f(doc):
        o = doc
        for k in path[:-1]:
            o = o[k]
        o[path[-1]] = value
    return f


def _drop(path):
    def f(doc):
        o = doc
        for k in path[:-1]:
            o = o[k]
        del o[path[-1]]
    return f


ITEM = "SamplePistol.item.json"
RUN = "itemsheet.json"
BROKEN = [
    ("format", ITEM, _set(["format"], "tubekit.hand"), "format", 'format: must be "tubekit.item".'),
    ("version", ITEM, _set(["version"], 0), "version", None),
    ("minReader", ITEM, _set(["minReader"], 2), "minReader", "minReader: this sheet needs a newer TubeKit (item sheet format 2)."),
    ("no id", ITEM, _drop(["id"]), "id", "id: must be text that is not empty."),
    ("no content id", ITEM, _set(["contentId"], ""), "contentId", None),
    ("name", ITEM, _set(["name"], 3), "name", "name: must be text or null."),
    ("header", ITEM, _set(["game"], 1), "game", None),
    ("no objects", ITEM, _set(["objects"], []), "objects", "objects: must be a list, the root first."),
    ("object", ITEM, _set(["objects", 1], "Frame"), "objects[1]", None),
    ("object name", ITEM, _drop(["objects", 1, "name"]), "objects[1].name", None),
    ("object path", ITEM, _set(["objects", 1, "path"], None), "objects[1].path", None),
    ("path twice", ITEM, _set(["objects", 2, "path"], "Frame"), "objects[2].path", "objects[2].path: appears twice."),
    ("root path", ITEM, _set(["objects", 0, "path"], "Root"), "objects[0].path", 'objects[0].path: must be "" for the root.'),
    ("root parent", ITEM, _set(["objects", 0, "parent"], ""), "objects[0].parent", "objects[0].parent: must be null for the root."),
    ("empty path", ITEM, _set(["objects", 1, "path"], ""), "objects[1].path", None),
    ("parent later", ITEM, _set(["objects", 2, "parent"], "Slide/Sight"), "objects[2].parent",
     "objects[2].parent: must be the path of an object listed before it."),
    ("pos", ITEM, _set(["objects", 2, "pos"], [0, 1]), "objects[2].pos", "objects[2].pos: must be 3 numbers."),
    ("rot", ITEM, _set(["objects", 2, "rot"], [0, 0, 0, 2]), "objects[2].rot", "objects[2].rot: must be 4 numbers of length 1."),
    ("scale", ITEM, _set(["objects", 2, "scale"], "big"), "objects[2].scale", None),
    ("active", ITEM, _set(["objects", 2, "active"], 1), "objects[2].active", "objects[2].active: must be true or false."),
    ("root item", ITEM, _set(["objects", 0, "item"], True), "objects[0].item",
     "objects[0].item: must be false: the root is never an item of its own."),
    ("renderers", ITEM, _set(["renderers"], {}), "renderers", "renderers: must be a list."),
    ("renderer", ITEM, _set(["renderers", 0], 1), "renderers[0]", None),
    ("renderer path", ITEM, _set(["renderers", 0, "path"], "Nope"), "renderers[0].path", "renderers[0].path: must be the path of an object."),
    ("renderer file", ITEM, _set(["renderers", 0, "file"], "a/b.itemmesh"), "renderers[0].file",
     "renderers[0].file: must be a file name that ends with .itemmesh."),
    ("file twice", ITEM, _set(["renderers", 1, "file"], "SAMPLEPISTOL.0.itemmesh"), "renderers[1].file", "renderers[1].file: appears twice."),
    ("mesh", ITEM, _set(["renderers", 0, "mesh"], 1), "renderers[0].mesh", None),
    ("skinned", ITEM, _set(["renderers", 0, "skinned"], "no"), "renderers[0].skinned", None),
    ("vertices", ITEM, _set(["renderers", 0, "vertices"], 0), "renderers[0].vertices", "renderers[0].vertices: must be a whole number, 1 or more."),
    ("triangles", ITEM, _set(["renderers", 0, "triangles"], -1), "renderers[0].triangles", None),
    ("submeshes", ITEM, _drop(["renderers", 0, "submeshes"]), "renderers[0].submeshes", None),
    ("materials count", ITEM, _set(["renderers", 1, "materials"], ["SamplePistol"]), "renderers[1].materials",
     "renderers[1].materials: must have one entry per submesh."),
    ("material entry", ITEM, _set(["renderers", 0, "materials"], [""]), "renderers[0].materials",
     "renderers[0].materials: must be material names or null."),
    ("materials", ITEM, _set(["materials"], "x"), "materials", None),
    ("material", ITEM, _set(["materials", 0], []), "materials[0]", "materials[0]: must be an object."),
    ("material name", ITEM, _set(["materials", 1, "name"], ""), "materials[1].name", None),
    ("name twice", ITEM, _set(["materials", 1, "name"], "SamplePistol"), "materials[1].name", "materials[1].name: appears twice."),
    ("shader", ITEM, _set(["materials", 0, "shader"], 1), "materials[0].shader", None),
    ("no size", ITEM, _drop(["materials", 0, "size"]), "materials[0].size", "materials[0].size: must be 2 whole numbers, 1 or more."),
    ("size", ITEM, _set(["materials", 1, "size"], [0, 2]), "materials[1].size", None),
    ("size half", ITEM, _set(["materials", 0, "size"], [2048.5, 2048]), "materials[0].size", None),
    ("base map", ITEM, _set(["materials", 0, "baseMap"], "x.png"), "materials[0].baseMap",
     "materials[0].baseMap: must be a file name that ends with .item.png, or null."),
    ("color", ITEM, _set(["materials", 0, "color"], [1, 1, 1]), "materials[0].color", "materials[0].color: must be 4 numbers or null."),
    ("unknown material", ITEM, _set(["renderers", 1, "materials", 1], "Nope"), "renderers[1].materials[1]",
     "renderers[1].materials[1]: must name a material of the list or be null."),
    ("problems", ITEM, _set(["problems"], [1]), "problems", "problems: must be a list of text."),
    ("run format", RUN, _set(["format"], "tubekit.item"), "format", 'format: must be "tubekit.itemsheet".'),
    ("run complete", RUN, _set(["complete"], False), "complete", "complete: must be true: the run that wrote the sheet did not finish."),
    ("run items", RUN, _set(["items"], {}), "items", None),
    ("run item id", RUN, _set(["items", 0, "id"], ""), "items[0].id", None),
    ("run item twice", RUN, lambda d: d["items"].append(dict(d["items"][0])), "items[1].id", "items[1].id: appears twice."),
    ("run item file", RUN, _set(["items", 0, "file"], "SamplePistol.json"), "items[0].file",
     "items[0].file: must be a file name that ends with .item.json."),
    ("run problems", RUN, _set(["problems"], "x"), "problems", None),
]

STILL_OK = [
    ("no size without texture", ITEM, _drop(["materials", 1, "color"])),
    ("null material", ITEM, _set(["renderers", 1, "materials", 1], None)),
    ("no lists", RUN, lambda d: (d.pop("items"), d.pop("problems"))),
    ("newer version", ITEM, _set(["version"], 2)),
    ("unknown field", ITEM, _set(["extra"], {"a": 1})),
    ("no name", ITEM, _drop(["name"])),
]

# mesh files that do not match their renderer: (name, file, mesh bytes, the mistake's path)
MISMATCH = [
    ("two hands", MV.mesh_bytes(MV.QUAD, MV.QUAD_UV, [[0, 2, 1, 1, 2, 3]], hands=2), "renderers[0].file", "renderers[0].file: must hold one mesh."),
    ("right hand", MV.mesh_bytes(MV.QUAD, MV.QUAD_UV, [[0, 2, 1, 1, 2, 3]], side=1), "renderers[0].file", None),
    ("a joint", MV.mesh_bytes(MV.QUAD, MV.QUAD_UV, [[0, 2, 1, 1, 2, 3]], joints=(1,)), "renderers[0].file",
     "renderers[0].file: must have one bone that is no joint."),
    ("two bones", MV.mesh_bytes(MV.QUAD, MV.QUAD_UV, [[0, 2, 1, 1, 2, 3]], joints=(-1, -1)), "renderers[0].file", None),
    ("vertices", MV.mesh_bytes(MV.QUAD[:9], MV.QUAD_UV[:6], [[0, 2, 1]]), "renderers[0].vertices", "renderers[0].vertices: does not match its file."),
    ("triangles", MV.mesh_bytes(MV.QUAD, MV.QUAD_UV, [[0, 2, 1]]), "renderers[0].triangles", None),
    ("submeshes", MV.mesh_bytes(MV.QUAD, MV.QUAD_UV, [[0, 2, 1], [1, 2, 3]]), "renderers[0].submeshes", None),
]


def broken_cases(tmp):
    """[(file, name, path, text)] each in a folder of its own with the other vectors"""
    out = []
    for name, base, change, path, text in BROKEN:
        d = os.path.join(tmp, re.sub(r"\W+", "_", name))
        shutil.copytree(VECTORS, d)
        with open(os.path.join(VECTORS, base), encoding="utf-8") as f:
            doc = json.load(f)
        change(doc)
        MV.write_json(os.path.join(d, base), doc)
        out.append((os.path.join(d, base), name, path, text))
    return out


def ok_cases(tmp):
    out = [os.path.join(VECTORS, f) for f in MV.FILES if not f.endswith(".png")]
    for name, base, change in STILL_OK:
        d = os.path.join(tmp, "ok_" + re.sub(r"\W+", "_", name))
        os.makedirs(d)
        with open(os.path.join(VECTORS, base), encoding="utf-8") as f:
            doc = json.load(f)
        change(doc)
        MV.write_json(os.path.join(d, base), doc)
        out.append(os.path.join(d, base))
    return out


def mismatch_cases(tmp):
    out = []
    for name, data, path, text in MISMATCH:
        d = os.path.join(tmp, "mm_" + re.sub(r"\W+", "_", name))
        shutil.copytree(VECTORS, d)
        with open(os.path.join(d, "SamplePistol.0.itemmesh"), "wb") as f:
            f.write(data)
        out.append((os.path.join(d, ITEM), name, path, text))
    return out


def py_check(item_json):
    r = I.read_file(item_json)
    if r["error"]:
        return [(None, r["error"], r["errorPath"])]
    return I.check_meshes(r["item"], os.path.dirname(item_json))


class Vectors(unittest.TestCase):
    def test_vectors_are_current(self):
        self.assertEqual(sorted(os.listdir(VECTORS)), MV.FILES)
        tmp = tempfile.mkdtemp(prefix="tk_itemsheet_")
        self.addCleanup(shutil.rmtree, tmp, True)
        MV.make_vectors(tmp)
        for name in MV.FILES:
            with self.subTest(name), open(os.path.join(tmp, name), "rb") as a, open(os.path.join(VECTORS, name), "rb") as c:
                self.assertEqual(a.read(), c.read(), "the vectors are not what make_vectors.py writes: run python tests\\itemsheet\\make_vectors.py")


class PythonReader(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.mkdtemp(prefix="tk_itemsheet_")
        self.addCleanup(shutil.rmtree, self.tmp, True)

    def test_vectors(self):
        r = I.read_file(os.path.join(VECTORS, ITEM))
        self.assertIsNone(r["error"])
        s = r["item"]
        self.assertEqual([o["path"] for o in s["objects"]], ["", "Frame", "Slide", "Slide/Sight", "Slide#2"])
        self.assertEqual([o["parentIndex"] for o in s["objects"]], [-1, 0, 0, 2, 0])
        self.assertEqual([r_["own"] for r_ in s["renderers"]], [True, True, False])
        self.assertEqual(I.own_materials(s), ["SamplePistol", "SampleMetal"])
        self.assertEqual(I.part_paths(s), ["", "Frame", "Slide", "Slide/Sight"])
        self.assertEqual(s["materials"][1]["size"], None)
        self.assertEqual(s["materials"][0]["size"], [2048, 2048])
        self.assertEqual(py_check(os.path.join(VECTORS, ITEM)), [(0, None, None), (1, None, None), (2, None, None)])
        run = I.read_run_file(os.path.join(VECTORS, RUN))
        self.assertIsNone(run["error"])
        self.assertEqual(run["run"]["problems"], ["Nope: the game has no item Nope"])
        self.assertEqual([i["file"] for i in run["run"]["items"]], [ITEM])

    def test_parts_leave_out_skinned_and_hash_paths(self):
        with open(os.path.join(VECTORS, ITEM), encoding="utf-8") as f:
            doc = json.load(f)
        doc["renderers"][0]["skinned"] = True
        doc["renderers"].append({"path": "Slide#2", "file": "SamplePistol.3.itemmesh", "vertices": 3, "triangles": 1,
                                 "submeshes": 1, "materials": [None]})
        s = I.read(json.dumps(doc))["item"]
        self.assertEqual(I.part_paths(s), ["", "Slide", "Slide/Sight"])

    def test_broken(self):
        for p, name, path, text in broken_cases(self.tmp):
            with self.subTest(name):
                r, _ = read_any(p)
                self.assertEqual(r["errorPath"], path, r["error"])
                if text:
                    self.assertEqual(r["error"], text)
                self.assertNotIn(";", r["error"])

    def test_still_ok(self):
        for p in ok_cases(self.tmp):
            with self.subTest(p):
                self.assertIsNone(read_any(p)[0]["error"])

    def test_mismatch(self):
        for p, name, path, text in mismatch_cases(self.tmp):
            with self.subTest(name):
                got = py_check(p)
                self.assertEqual(got[0][2], path, got)
                if text:
                    self.assertEqual(got[0][1], text)
                self.assertEqual(got[1:], [(1, None, None), (2, None, None)])

    def test_json_mistakes(self):
        for text in ('{"format": "tubekit.item",', '{"a": 1, "a": 2}', "[1]"):
            with self.subTest(text):
                r = I.read(text)
                self.assertIn(r["errorPath"], ("json", "top"))

    def test_doc_example_reads(self):
        with open(os.path.join(ROOT, "docs", "ITEM_SHEET.md"), encoding="utf-8") as f:
            page = f.read()
        block = re.search(r"```json\n(.*?)```", page, re.S).group(1)
        r = I.read(block)
        self.assertIsNone(r["error"])
        self.assertEqual(I.own_materials(r["item"]), ["SamplePistol", "SampleMetal"])
        self.assertEqual(I.part_paths(r["item"]), ["", "Frame", "Slide", "Slide/Sight"])

    def test_constants_match_the_csharp(self):
        with open(os.path.join(PACKAGE, "Editor", "Model", "ItemSheet.cs"), encoding="utf-8") as f:
            src = f.read()
        for c in (I.FORMAT_NAME, I.RUN_FORMAT, I.RUN_FILE, I.ITEM_SUFFIX, I.MESH_SUFFIX, I.PICTURE_SUFFIX, I.STANDARD_SHADER):
            self.assertIn('"' + c + '"', src)

    def test_cli(self):
        self.assertEqual(I.main([os.path.join(VECTORS, ITEM)]), 0)
        self.assertEqual(I.main([os.path.join(VECTORS, RUN)]), 0)
        self.assertEqual(I.main([os.path.join(VECTORS, "SamplePistol.1.itemmesh")]), 0)
        p, *_ = mismatch_cases(self.tmp)[0]
        self.assertEqual(I.main([p]), 1)


def retubed():
    return os.environ.get("TUBEKIT_RETUBED")


@unittest.skipUnless(retubed(), "set TUBEKIT_RETUBED to a RETUBED folder for the C# side")
class CSharp(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        import build
        r = retubed()
        dotnet = os.path.join(r, "app", "dotnet", "dotnet.exe")
        base = os.path.join(os.path.dirname(dotnet), "shared", "Microsoft.NETCore.App")
        ver = sorted(os.listdir(base), key=lambda x: [int(y) if y.isdigit() else 0 for y in x.split(".")])[-1]
        refs = [f for f in sorted(glob.glob(os.path.join(base, ver, "*.dll"))) if build.is_managed(f)]
        cls.work = tempfile.mkdtemp(prefix="tk_itemsheet_harness_")
        tool = os.path.join(cls.work, "ItemSheetHarness.dll")
        srcs = [os.path.join(HERE, "ItemSheetHarness.cs"), os.path.join(PACKAGE, "Editor", "Shared", "PackageJson.cs"),
                os.path.join(PACKAGE, "Editor", "Model", "HandSheet.cs"), os.path.join(PACKAGE, "Editor", "Model", "ItemSheet.cs"),
                os.path.join(ROOT, "src", "Items", "Backend", "Hands", "HandJoints.cs")]
        ok, errs, warns, text = build.compile_dll(refs, srcs, tool, build.find_csc(os.path.join(r, "app", "tools", "roslyn")), dotnet,
                                                  extra=["-target:exe", "-langversion:9.0", "-nullable:disable"])
        if not ok:
            raise AssertionError("the harness does not compile:\n" + ("\n".join(errs[:40]) or text))
        cls.warnings = [w for w in warns if "ItemSheet" in w]
        with open(os.path.join(cls.work, "ItemSheetHarness.runtimeconfig.json"), "w", encoding="utf-8") as f:
            json.dump({"runtimeOptions": {"tfm": "net" + ver.split(".")[0] + ".0", "framework": {"name": "Microsoft.NETCore.App", "version": ver}}}, f)
        cls.env = dict(os.environ, DOTNET_ROOT=os.path.dirname(dotnet), DOTNET_MULTILEVEL_LOOKUP="0", DOTNET_ROLL_FORWARD="Major",
                       DOTNET_CLI_TELEMETRY_OPTOUT="1", DOTNET_NOLOGO="1")
        cls.cmd = [dotnet, tool]

    @classmethod
    def tearDownClass(cls):
        shutil.rmtree(cls.work, ignore_errors=True)

    def run_tool(self, *args):
        r = subprocess.run(self.cmd + list(args), capture_output=True, encoding="utf-8", errors="replace", env=self.env)
        self.assertEqual(r.returncode, 0, r.stdout + r.stderr)
        return [json.loads(ln) for ln in r.stdout.splitlines() if ln.strip()]

    def test_no_warnings(self):
        self.assertEqual(self.warnings, [])

    def test_readers_agree(self):
        tmp = tempfile.mkdtemp(prefix="cases_", dir=self.work)
        files = ok_cases(tmp) + [p for p, *_ in broken_cases(tmp)]
        for res in self.run_tool("read", *files):
            with self.subTest(os.path.relpath(res["file"], self.work)):
                py, dg = read_any(res["file"])
                self.assertEqual(res["errorPath"], py["errorPath"], (res["error"], py["error"]))
                if py["errorPath"] != "json":
                    self.assertEqual(res["error"], py["error"])
                self.assertEqual(res["digest"], dg)

    def test_checks_agree(self):
        tmp = tempfile.mkdtemp(prefix="check_", dir=self.work)
        for p in [os.path.join(VECTORS, ITEM)] + [p for p, *_ in mismatch_cases(tmp)]:
            with self.subTest(os.path.basename(os.path.dirname(p))):
                got = [(x["renderer"], x["error"], x["errorPath"]) for x in self.run_tool("check", p)]
                self.assertEqual(got, py_check(p))


if __name__ == "__main__":
    unittest.main()
