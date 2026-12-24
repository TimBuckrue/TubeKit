"""The Levels module's offline test: what can be proven without the game.

    python tests\\levels\\test_levels.py

It compiles src\\Levels\\Backend\\LevelRules.cs alone with tests\\levels\\LevelRulesCheck.cs on RETUBED's .NET, runs it,
and checks:
- scene IDs made from content IDs: 32 lower-case hex digits, the MD5 of the content ID in UTF-8 (checked here against
  Python's own MD5), the same on every run, so vault scene saves stay with their level
- level IDs, given scene IDs, and content IDs are checked as the design says
- the listing state machine: definition error, mod off, module unavailable, waiting for the content system, a listing
  error, listed
- one owner per content ID and scene ID
- the placeholder tile: one copy per filled panel, a new copy for a panel built later, and gone for good after Remove

The level file (levels.json, docs\\LEVEL_PACKAGE.md):
- the reference validator (python\\tubekit_py\\levelpkg.py) on every vector in tests\\levels\\vectors\\, against each
  vector's expected.json
- with TUBEKIT_RETUBED set: src\\Levels\\Backend\\LevelReader.cs with the Items module's Unity-free reader, compiled with
  tests\\levels\\LevelHarness.cs, on the same vectors, against the expectations and the Python validator: the same
  levels, the same skips and warnings with the same text, and the same values read (a digest of each level)
- the vectors are what make_vectors.py writes, and the test level of the in-game suite (tests\\levels\\mod\\package)
  reads with no skip and no warning

The level features (docs\\LEVEL_FEATURES.md):
- their vectors (tests\\levels\\vectors\\<feature>\\) go through all of the above, and each digest holds what every
  feature read
- the C# list (src\\Levels\\Backend\\LevelFeatureList.cs) and the Python list (python\\tubekit_py\\levelfeatures) hold the
  same features in the same order, and every feature folder has its line in both and its cases
- the budget's sentences, and the shared files name no Unity or game type

It needs a RETUBED folder that has been set up once, named in the environment (TUBEKIT_RETUBED), as tests\\test_api.py
does. Without it the compiled part is skipped. Nothing here runs the game.
"""
import filecmp
import glob
import hashlib
import json
import os
import shutil
import struct
import subprocess
import sys
import tempfile
import unittest

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, "..", ".."))
sys.path.insert(0, os.path.join(ROOT, "tools"))
sys.path.insert(0, os.path.join(ROOT, "python"))
sys.path.insert(0, HERE)
import build  # noqa: E402
from tubekit_py import itempkg, levelpkg  # noqa: E402
import make_vectors  # noqa: E402

VECTORS = os.path.join(HERE, "vectors")
TEST_PACKAGE = os.path.join(HERE, "mod", "package")
READER = os.path.join(ROOT, "src", "Levels", "Backend", "LevelReader.cs")
HARNESS = os.path.join(HERE, "LevelHarness.cs")
BACKEND = os.path.join(ROOT, "src", "Levels", "Backend")
FEATURE_SRC = os.path.join(ROOT, "src", "Levels", "Features")
ITEMS_FREE = ["PackageJson.cs", "PackageModel.cs", "PackageReader.cs", os.path.join("Hands", "HandJoints.cs"),
              os.path.join("Hands", "HandChange.cs")]

RULES = os.path.join(ROOT, "src", "Levels", "Backend", "LevelRules.cs")
CHECK = os.path.join(HERE, "LevelRulesCheck.cs")
# the original mod keeps its own scene IDs (MD5 of its old plugin GUID and the variant) and passes them as SceneGuid. A level
# that gives none gets the MD5 of its content ID. These two are fixed here so a change to the rule fails the test.
KNOWN = {
    "extref://yourname.mymod/Scene/Quarry": hashlib.md5(b"extref://yourname.mymod/Scene/Quarry").hexdigest(),
    "": "d41d8cd98f00b204e9800998ecf8427e",
}


def retubed():
    return os.environ.get("TUBEKIT_RETUBED")


def shared_feature_sources():
    """the level features' Unity-free files: LevelFeature.cs, LevelFeatureList.cs, and each feature's part that every
    reader shares (src\\Levels\\Features\\<Name>\\*.cs, not the .Game.cs part)"""
    own = sorted(f for f in glob.glob(os.path.join(FEATURE_SRC, "*", "*.cs")) if not f.endswith(".Game.cs"))
    return [os.path.join(BACKEND, "LevelFeature.cs"), os.path.join(BACKEND, "LevelFeatureList.cs")] + own


def feature_folders():
    return sorted(os.path.basename(d) for d in glob.glob(os.path.join(FEATURE_SRC, "*")) if os.path.isdir(d))


def run_check(r, work):
    dotnet = os.path.join(r, "app", "dotnet", "dotnet.exe")
    roslyn = os.path.join(r, "app", "tools", "roslyn")
    base = os.path.join(os.path.dirname(dotnet), "shared", "Microsoft.NETCore.App")
    vers = sorted(os.listdir(base), key=lambda v: [int(x) if x.isdigit() else 0 for x in v.split(".")])
    rt, ver = os.path.join(base, vers[-1]), vers[-1]
    refs = [f for f in sorted(glob.glob(os.path.join(rt, "*.dll"))) if build.is_managed(f)]
    exe = os.path.join(work, "LevelRulesCheck.dll")
    ok, errs, warns, text = build.compile_dll(refs, [RULES, CHECK], exe, build.find_csc(roslyn), dotnet,
                                              extra=["-target:exe", "-langversion:latest", "-nullable:disable"])
    if not ok:
        raise AssertionError("the check does not compile:\n" + ("\n".join(errs[:40]) or text))
    major = ver.split(".")[0] + ".0"
    with open(os.path.join(work, "LevelRulesCheck.runtimeconfig.json"), "w", encoding="utf-8") as f:
        json.dump({"runtimeOptions": {"tfm": "net" + major, "framework": {"name": "Microsoft.NETCore.App", "version": ver}}}, f)
    env = dict(os.environ, DOTNET_ROOT=os.path.dirname(dotnet), DOTNET_MULTILEVEL_LOOKUP="0", DOTNET_ROLL_FORWARD="Major",
               DOTNET_CLI_TELEMETRY_OPTOUT="1", DOTNET_NOLOGO="1")
    res = subprocess.run([dotnet, exe], capture_output=True, encoding="utf-8", errors="replace", env=env)
    lines = [ln for ln in res.stdout.splitlines() if ln.startswith("{")]
    if not lines:
        raise AssertionError("the check printed nothing:\n" + res.stdout + res.stderr)
    return res.returncode, json.loads(lines[-1]), warns


class SourceTest(unittest.TestCase):
    """checks that need no compiler"""

    def test_rules_name_no_unity_or_game_type(self):
        with open(RULES, encoding="utf-8") as f:
            src = f.read()
        for bad in ("using UnityEngine", "using Footlong", "using HarmonyLib", "Footlong."):
            self.assertNotIn(bad, src, "LevelRules.cs must stay free of Unity and game types: " + bad)

    def test_shared_feature_files_name_no_unity_or_game_type(self):
        for path in shared_feature_sources():
            with open(path, encoding="utf-8") as f:
                src = f.read()
            for bad in ("using UnityEngine", "using Footlong", "using HarmonyLib", "Footlong.", "UnityEngine."):
                self.assertNotIn(bad, src, os.path.relpath(path, ROOT) + " is read by every reader, so it names no Unity or game type: " + bad)

    def test_every_feature_is_registered(self):
        """each folder of src\\Levels\\Features has its line in both lists and its cases"""
        with open(os.path.join(BACKEND, "LevelFeatureList.cs"), encoding="utf-8") as f:
            cs_list = f.read()
        from tubekit_py import levelfeatures
        for folder in feature_folders():
            name = folder[0].lower() + folder[1:]
            with self.subTest(feature=folder):
                self.assertIn("new " + folder + "Feature(),", cs_list, "LevelFeatureList.cs has no line for " + folder)
                self.assertIn(name, levelfeatures.NAMES, "python\\tubekit_py\\levelfeatures has no line for " + name)
                self.assertTrue(os.path.isfile(os.path.join(HERE, "features", name, "cases.py")), "tests\\levels\\features\\" + name + "\\cases.py")
                self.assertTrue(os.path.isfile(os.path.join(FEATURE_SRC, folder, folder + "Feature.cs")), folder + "Feature.cs")
        self.assertEqual(sorted(levelfeatures.NAMES), levelfeatures.NAMES, "the Python list is sorted by name")
        self.assertEqual(len(levelfeatures.NAMES), len(feature_folders()), "one Python module per feature folder")

    def test_public_layer_names_no_game_type(self):
        for name in ("LevelTypes.cs", "ModLevels.cs"):
            with open(os.path.join(ROOT, "src", "Levels", name), encoding="utf-8") as f:
                src = f.read()
            self.assertNotIn("using Footlong", src, name)


@unittest.skipUnless(retubed(), "set TUBEKIT_RETUBED to a RETUBED folder")
class RulesTest(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.work = tempfile.mkdtemp(prefix="tubekit_levels_")
        cls.code, cls.result, cls.warns = run_check(retubed(), cls.work)

    def test_no_failed_assertion(self):
        self.assertEqual(self.result["failures"], [], "\n".join(self.result["failures"]))
        self.assertEqual(self.code, 0)
        self.assertGreater(self.result["checks"], 50)

    def test_scene_ids_are_md5_of_the_content_id(self):
        for cid, guid in self.result["guids"].items():
            self.assertEqual(guid, hashlib.md5(cid.encode("utf-8")).hexdigest(), cid)

    def test_scene_ids_are_fixed(self):
        for cid, guid in KNOWN.items():
            self.assertEqual(self.result["guids"][cid], guid, cid)

    def test_rules_compile_without_warnings(self):
        mine = [w for w in self.warns if "LevelRules" in w]
        self.assertEqual(mine, [], "\n".join(mine))


# ---------------------------------------------------------------------------------------------- the level file
def vector_folders():
    """the core vectors (vectors\\<case>) and every feature's (vectors\\<feature>\\<case>)"""
    found = glob.glob(os.path.join(VECTORS, "*")) + glob.glob(os.path.join(VECTORS, "*", "*"))
    return sorted(d for d in found if os.path.isfile(os.path.join(d, "levels.json")))


def f32(x):
    return struct.unpack("<f", struct.pack("<f", x))[0]


def num(x):
    v = round(f32(float(x)), 5)
    if v == 0:
        return "0"
    return ("%.5f" % v).rstrip("0").rstrip(".")


def vec(a):
    return "(" + " ".join(num(x) for x in a) + ")"


def b(x):
    return "1" if x else "0"


def digest(lv):
    """the same text as LevelHarness.cs's Digest, from the Python reader's level, with what each feature read"""
    from tubekit_py import levelfeatures
    parts = [lv["id"], lv["name"], lv["description"], lv["gridDescription"], lv["contentId"] or "-", lv["sceneGuid"] or "-",
             lv["picture"] or "-", b(lv["pictureMissing"]), vec(lv["spawnPos"]), vec(lv["spawnRot"]),
             vec(lv["vendoPos"]) + " " + vec(lv["vendoRot"]) if lv["vendoPos"] is not None else "-", num(lv["drawDistance"]), b(lv["returnToHub"]),
             "%s %s %s" % (lv["tail"] or "-", lv["reverb"] or "-", lv["ambience"] or "-"),
             vec(lv["sky"]) if lv["sky"] is not None else "-",
             vec(lv["ambient"]) + " " + num(lv["ambientIntensity"]) if lv["ambient"] is not None else "-",
             vec(lv["fogColor"]) + " " + num(lv["fogDensity"]) if lv["fogColor"] is not None else "-", lv["surface"] or "-"]
    for n in lv["nodes"]:
        cols = ";".join("%s %s %s %s %s %d %s" % (c["shape"], vec(c["center"]), vec(c["size"]) if c["size"] is not None else "-", num(c["radius"]),
                                                  num(c["height"]), c["axis"], str(c["mesh"]) if c["mesh"] is not None else "-") for c in n["colliders"])
        lt = n["light"]
        light = "-" if lt is None else "%s %s %s %s %s %s" % (lt["type"], vec(lt["color"]), num(lt["intensity"]), num(lt["range"]), num(lt["spotAngle"]),
                                                             num(lt["innerAngle"]) if lt["innerAngle"] is not None else "-")
        parts.append("node %s %s %s %s %s %s %s [%s] %s %s {%s} %s" % (
            n["name"], str(n["parent"]) if n["parent"] is not None else "-", vec(n["pos"]), vec(n["rot"]), vec(n["scale"]),
            str(n["mesh"]) if n["mesh"] is not None else "-", n["primitive"] or "-", " ".join(n["materials"]), b(n["castShadows"]),
            n["surface"] or "-", cols, light))
        for m in levelfeatures.ALL:
            d = m.digest_node(n) if hasattr(m, "digest_node") else None
            if d is not None:
                parts.append("  " + m.NAME + " " + d)
    for m in levelfeatures.ALL:
        d = m.digest(lv) if hasattr(m, "digest") else None
        if d is not None:
            parts.append(m.NAME + " " + d)
    return "\n".join(parts)


def py_read(folder):
    return levelpkg.read_folder(folder)


class VectorsTest(unittest.TestCase):
    """the Python reference validator against the vectors' expectations"""

    def test_vectors_are_current(self):
        work = tempfile.mkdtemp(prefix="tubekit_levelvec_")
        try:
            old = make_vectors.VECTORS
            make_vectors.VECTORS = os.path.join(work, "vectors")
            try:
                make_vectors.write_all()
            finally:
                make_vectors.VECTORS = old
            cmp = filecmp.dircmp(VECTORS, os.path.join(work, "vectors"))
            diffs = []

            def walk(c, rel):
                diffs.extend(os.path.join(rel, x) for x in c.left_only + c.right_only + c.diff_files)
                for name, sub in c.subdirs.items():
                    walk(sub, os.path.join(rel, name))
            walk(cmp, "")
            self.assertEqual(diffs, [], "run python tests\\levels\\make_vectors.py")
        finally:
            shutil.rmtree(work, ignore_errors=True)

    def test_python_matches_expected(self):
        folders = vector_folders()
        self.assertGreater(len(folders), 8)
        for folder in folders:
            with self.subTest(folder=os.path.basename(folder)):
                with open(os.path.join(folder, "expected.json"), encoding="utf-8") as f:
                    exp = json.load(f)
                got = py_read(folder)
                if exp.get("errorPath") is not None:
                    self.assertEqual(got["errorPath"], exp["errorPath"], got["error"])
                    if "error" in exp:
                        self.assertEqual(got["error"], exp["error"])
                    continue
                self.assertIsNone(got["error"], got["error"])
                self.assertEqual(got["levels"], exp["levels"])
                self.assertEqual(got["skipped"], exp["skipped"])
                self.assertEqual(got["warnings"], exp["warnings"])

    def test_full_level_values(self):
        got = py_read(os.path.join(VECTORS, "ok_full"))
        lv = got["levelData"][0]
        self.assertEqual(lv["sceneGuid"], "00112233445566778899aabbccddeeff")
        self.assertEqual(lv["gridDescription"], "")
        self.assertEqual(lv["surface"], "Concrete_Solid")
        self.assertEqual(lv["nodes"][0]["surface"], "Concrete_Solid", "a node without a surface takes the level's")
        self.assertEqual(lv["nodes"][1]["surface"], "MildSteel_10mm")
        self.assertEqual(lv["nodes"][2]["light"]["range"], 10.0, "a directional light has no range")
        self.assertEqual(lv["vendoRot"], [0.0, 0.0, 0.0, 1.0])
        self.assertEqual(lv["sky"], [0.4, 0.6, 0.9, 1.0])

    def test_doc_example_reads_clean(self):
        """the complete example of docs\\LEVEL_PACKAGE.md reads with no skip, beside items with its two materials"""
        with open(os.path.join(ROOT, "docs", "LEVEL_PACKAGE.md"), encoding="utf-8") as f:
            text = f.read()
        start = text.index("```json\n") + len("```json\n")
        example = text[start:text.index("```", start)]
        items = itempkg.read(json.dumps({"format": "tubekit.items", "version": 1, "items": [],
                                         "materials": [{"id": "Ground"}, {"id": "Steel"}]}))
        got = levelpkg.read(example, items)
        self.assertIsNone(got["error"], got["error"])
        self.assertEqual(got["skipped"], [])
        self.assertEqual(got["levels"], ["Yard"])

    def test_converter_check_reads_the_levels(self):
        """the converter's package check (tubekit_py.items.check_folder) runs the level file's validator too"""
        from tubekit_py import items as converter_items
        self.assertEqual(converter_items.check_folder(TEST_PACKAGE), [])
        problems = converter_items.check_folder(os.path.join(VECTORS, "skips"))
        self.assertIn("levels.json: level NoName would be left out: name: is required.", problems)
        self.assertIn('levels.json: format: must be "tubekit.levels".', converter_items.check_folder(os.path.join(VECTORS, "err_format")))

    def test_test_level_reads_clean(self):
        items = itempkg.read_folder(TEST_PACKAGE)
        self.assertIsNone(items["error"], items["error"])
        got = levelpkg.read_folder(TEST_PACKAGE, items)
        self.assertIsNone(got["error"], got["error"])
        self.assertEqual(got["skipped"], [])
        self.assertEqual(got["warnings"], [])
        self.assertEqual(len(got["levels"]), 1)


@unittest.skipUnless(retubed(), "set TUBEKIT_RETUBED to a RETUBED folder")
class ReaderTest(unittest.TestCase):
    """LevelReader.cs on .NET against the expectations and the Python validator"""

    @classmethod
    def setUpClass(cls):
        r = retubed()
        cls.work = tempfile.mkdtemp(prefix="tubekit_levelreader_")
        dotnet = os.path.join(r, "app", "dotnet", "dotnet.exe")
        base = os.path.join(os.path.dirname(dotnet), "shared", "Microsoft.NETCore.App")
        vers = sorted(os.listdir(base), key=lambda v: [int(x) if x.isdigit() else 0 for x in v.split(".")])
        rt, ver = os.path.join(base, vers[-1]), vers[-1]
        refs = [f for f in sorted(glob.glob(os.path.join(rt, "*.dll"))) if build.is_managed(f)]
        tool = os.path.join(cls.work, "LevelHarness.dll")
        srcs = [HARNESS, READER] + shared_feature_sources() + [os.path.join(ROOT, "src", "Items", "Backend", f) for f in ITEMS_FREE]
        ok, errs, warns, text = build.compile_dll(refs, srcs, tool, build.find_csc(os.path.join(r, "app", "tools", "roslyn")), dotnet,
                                                  extra=["-target:exe", "-langversion:9.0", "-nullable:disable"])
        if not ok:
            raise AssertionError("the harness does not compile:\n" + ("\n".join(errs[:40]) or text))
        cls.warnings = [w for w in warns if "LevelReader" in w or "\\Levels\\" in w or "LevelHarness" in w]
        with open(os.path.join(cls.work, "LevelHarness.runtimeconfig.json"), "w", encoding="utf-8") as f:
            json.dump({"runtimeOptions": {"tfm": "net" + ver.split(".")[0] + ".0", "framework": {"name": "Microsoft.NETCore.App", "version": ver}}}, f)
        env = dict(os.environ, DOTNET_ROOT=os.path.dirname(dotnet), DOTNET_MULTILEVEL_LOOKUP="0", DOTNET_ROLL_FORWARD="Major",
                   DOTNET_CLI_TELEMETRY_OPTOUT="1", DOTNET_NOLOGO="1")
        folders = vector_folders() + [TEST_PACKAGE]
        res = subprocess.run([dotnet, tool] + folders, capture_output=True, encoding="utf-8", errors="replace", env=env)
        if res.returncode != 0:
            raise AssertionError(res.stdout + res.stderr)
        cls.results = {}
        for ln, folder in zip([x for x in res.stdout.splitlines() if x.strip()], folders):
            cls.results[folder] = json.loads(ln)
        res = subprocess.run([dotnet, tool, "--features"], capture_output=True, encoding="utf-8", errors="replace", env=env)
        if res.returncode != 0:
            raise AssertionError(res.stdout + res.stderr)
        cls.features = json.loads(res.stdout.strip().splitlines()[-1])
        cls.dotnet, cls.tool, cls.env = dotnet, tool, env

    @classmethod
    def tearDownClass(cls):
        shutil.rmtree(cls.work, ignore_errors=True)

    def test_reader_compiles_without_warnings(self):
        self.assertEqual(self.warnings, [])

    def test_features_match_python(self):
        """the same features in the same order on both sides"""
        from tubekit_py import levelfeatures
        self.assertEqual([[n, o] for n, o in self.features["features"]], [[m.NAME, m.ORDER] for m in levelfeatures.ALL])
        self.assertEqual(self.features["minReaderNone"], 1, "no level needs no newer reader")

    def test_feature_files_refuse_paths_outside_the_package(self):
        """LevelFiles (LevelContext.ReadFiles): only safe paths inside the package are read, a level built in code reads nothing"""
        work = tempfile.mkdtemp(prefix="tubekit_levelfiles_")
        try:
            pkg = os.path.join(work, "pkg")
            os.makedirs(os.path.join(pkg, "light"))
            with open(os.path.join(pkg, "light", "good.bin"), "wb") as f:
                f.write(b"good")
            with open(os.path.join(work, "outside.bin"), "wb") as f:
                f.write(b"secret")
            res = subprocess.run([self.dotnet, self.tool, "--files", pkg], capture_output=True, encoding="utf-8", errors="replace", env=self.env)
            self.assertEqual(res.returncode, 0, res.stdout + res.stderr)
            got = json.loads(res.stdout.strip().splitlines()[-1])
            self.assertEqual(got["read"], ["light/good.bin"])
            self.assertEqual(got["codeLevel"], 0)
            self.assertIn("The file missing.bin is missing, so it is left out.", got["problems"])
            refused = [p for p in got["problems"] if "must be a path inside the package" in p]
            self.assertEqual(len(refused), 8, got["problems"])
            self.assertIn("The file ../outside.bin: must be a path inside the package, with forward slashes. It is left out.", got["problems"])
            self.assertIn("The file C:/Windows/win.ini: must be a path inside the package, with forward slashes. It is left out.", got["problems"])
        finally:
            shutil.rmtree(work, ignore_errors=True)

    def test_budget_sentences(self):
        self.assertEqual(self.features["memory"], 1100 * 1024 * 1024)
        self.assertEqual(self.features["budget"], [
            "The level's data takes 1100 MB in all, above 1024 MB. The most: lightmaps 700 MB, meshes 400 MB.",
            "The level's build takes about 12.5 s while the view is black, above 10 s. The most: reflection probes 12.5 s.",
        ])

    def test_reader_matches_expected_and_python(self):
        self.assertEqual(len(self.results), len(vector_folders()) + 1)
        for folder, got in self.results.items():
            with self.subTest(folder=os.path.basename(folder)):
                py = py_read(folder)
                self.assertEqual(got["errorPath"], py["errorPath"], (got["error"], py["error"]))
                if got["errorPath"] != "json":
                    self.assertEqual(got["error"], py["error"])
                self.assertEqual(got["levels"], py["levels"])
                self.assertEqual([list(x) for x in got["skipped"]], py["skipped"])
                self.assertEqual(got["warnings"], py["warnings"])
                self.assertEqual(got["digest"], [digest(lv) for lv in py["levelData"]])
                exp_file = os.path.join(folder, "expected.json")
                if os.path.isfile(exp_file):
                    with open(exp_file, encoding="utf-8") as f:
                        exp = json.load(f)
                    if exp.get("errorPath") is not None:
                        self.assertEqual(got["errorPath"], exp["errorPath"])
                    else:
                        self.assertEqual(got["levels"], exp["levels"])


if __name__ == "__main__":
    unittest.main(verbosity=2)
