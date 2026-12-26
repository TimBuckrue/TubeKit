"""The Items module's offline tests. Nothing here runs the game.

    python tests\\items\\test_items.py

- The reference validator (python\\tubekit_py\\itempkg.py) on every package vector in tests\\items\\vectors\\, against
  each vector's expected.json.
- With TUBEKIT_RETUBED set to a RETUBED folder: the C# reader, material rules, and WAV reader (the module's Unity-free
  files, compiled with tests\\items\\Harness.cs on RETUBED's .NET) on the same vectors, against the expectations and
  against the Python validator: the same items, the same skips with the same text, the same warnings, the same values.
- The material rules in Python (itempkg.material_plan) against tests\\items\\vectors\\materials.json.
- The JSON schemas (docs\\schemas\\tubekit.items.v1.json to v8) are valid JSON and name the same choices as the validator.
- Format 3's rule of a hand shape's change (HandChange.cs and itempkg's hand_joint and hand_wrist) on
  tests\\items\\vectors\\hands.json: the same numbers from both, and each change found again from what it drew.
- The vectors are what make_vectors.py writes (run it after changing a rule or a vector).
"""
import filecmp
import glob
import json
import math
import os
import re
import shutil
import struct
import subprocess
import sys
import tempfile
import unittest

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, "..", ".."))
VECTORS = os.path.join(HERE, "vectors")
sys.path.insert(0, os.path.join(ROOT, "python"))
sys.path.insert(0, os.path.join(ROOT, "tools"))
sys.path.insert(0, HERE)
from tubekit_py import itempkg  # noqa: E402
import make_vectors  # noqa: E402

UNITY_FREE = ["PackageJson.cs", "PackageModel.cs", "PackageReader.cs", "MaterialRules.cs", "WavReader.cs",
              os.path.join("Hands", "HandJoints.cs"), os.path.join("Hands", "HandChange.cs")]


def package_folders():
    return sorted(d for d in glob.glob(os.path.join(VECTORS, "*")) if os.path.isfile(os.path.join(d, "items.json")))


def expected(folder):
    with open(os.path.join(folder, "expected.json"), encoding="utf-8") as f:
        return json.load(f)


def f32(x):
    return struct.unpack("<f", struct.pack("<f", x))[0]


def num(x):
    v = round(f32(float(x)), 5)
    if v == 0:
        return "0"
    s = ("%.5f" % v).rstrip("0").rstrip(".")
    return s


def vec(a):
    return "(" + " ".join(num(x) for x in a) + ")"


def b(x):
    return "1" if x else "0"


def digest(it):
    """the same text as Harness.cs's Digest, from the Python reader's item"""
    parts = [it["id"], it["kind"], it["name"], num(it["mass"]), num(it["recoilMass"]) if it["recoilMass"] is not None else "null",
             num(it["drag"]), num(it["angularDrag"]), b(it["gravity"]), b(it["kinematic"]), it["contentId"] or "null"]
    for n in it["nodes"]:
        cols = ";".join("%s %s %s %s %s %d %s %s" % (c["shape"], vec(c["center"]), vec(c["size"]) if c["size"] is not None else "-", num(c["radius"]),
                                                    num(c["height"]), c["axis"], str(c["mesh"]) if c["mesh"] is not None else "-", c["surface"] or "-")
                        for c in n["colliders"])
        lt = n["light"]
        light = "-" if lt is None else "light %s %s %s %s %s %s %s" % (lt["type"], vec(lt["color"]), num(lt["intensity"]), num(lt["range"]), num(lt["spotAngle"]),
                                                                      num(lt["innerAngle"]) if lt["innerAngle"] is not None else "-", b(lt["shadows"]))
        parts.append("node %s %s %s %s %s %s [%s] %s %s %s %s %s %s" % (n["name"], n["parent"] or "-", vec(n["pos"]), vec(n["rot"]), vec(n["scale"]),
                                                                      str(n["mesh"]) if n["mesh"] is not None else "-", " ".join(n["materials"]),
                                                                      b(n["castShadows"]), n["role"] or "-", cols, n["primitive"] or "-", n["showWhen"] or "-", light))
        wp = working_part(n)
        if wp is not None:
            parts.append(wp)
        gp = n.get("gamePart")
        if gp is not None:
            parts.append("gamePart %s [%s] %s" % (gp["item"], gp["part"], b(gp["colliders"])))
        mc = n.get("mountCover")
        if mc is not None:
            parts.append("mountCover %s %s" % (mc["mount"], mc["whileMounted"]))
    for t in it["toggles"]:
        parts.append("toggle %s %s %s%s %s %s %s" % (t["name"], t["button"], b(t["on"]), b(t["whileAttached"]), num(t["maxPress"]), t["soundOn"] or "-", t["soundOff"] or "-"))
    g = it["grab"]
    if g is None:
        parts.append("grab none")
    else:
        parts.append("grab " + b(g["distance"]) + b(g["distanceWhileKinematic"]) + b(g["twoHanded"]) + b(g["volume"]) + b(g["pullToPalm"]))
        for p in g["points"]:
            parts.append("point %s %s %s %s %s %s %s %s %s%s %s %s %d %s" % (p["name"], p["node"] or "-", p["copyFrom"], p["copyPoint"] or "-", vec(p["pos"]),
                                                                            vec(p["rot"]), p["shape"], num(p["edgeLength"]), b(p["slide"]), b(p["nearOnly"]),
                                                                            p["hands"], num(p["distanceMultiplier"]), p["copiesAround"], vec(p["copiesAxis"])))
    a = it["attachment"]
    if a is not None:
        parts.append("attachment %s [%s] %s %s %s" % (a["kind"], " ".join(a["mounts"]), vec(a["railFootprint"]) if a["railFootprint"] is not None else "-",
                                                      b(a["allowDirectGrab"]), a["railSoundsFrom"] or "-"))
    for k in sorted(it["sounds"]):
        parts.append("sound %s %s" % (k, it["sounds"][k]))
    v = it["vendo"]
    if v is not None:
        parts.append("vendo %s | %s | %s | %s %s [%s] [%s]" % (v["name"], v["type"], v["description"], v["icon"] or "-", b(v["iconMissing"]),
                                                             " ".join(v["folders"]), " ".join(v["related"])))
    if it["kind"] in itempkg.TEMPLATE_KINDS:
        digest_template(it, parts)
    for h in it["handShapes"]:
        parts.append("hand %s %s %s %s" % (h["grabPoint"], h["shape"], hand(h["left"]), hand(h["right"])))
    hb = it["hub"]
    if hb is not None:
        parts.append("hub %s %s %s %s [%s] %s" % (opt(hb["meat"]), opt(hb["mustard"]), opt(hb["metal"]), opt(hb["unlockLevel"]),
                                                 " ".join(hb["chipLevels"]), num(hb["chipChance"])))
    return "\n".join(parts)


def working_part(n):
    """format 6: a node's laser, sight, scope, or mount, as Harness.cs's Part writes it; None when it has none"""
    z = n.get("laser")
    if z is not None:
        return "laser %s %s %s %s" % (z["copyFrom"], vec(z["color"]) if z["color"] is not None else "-", opt(z["range"]), b(z["on"]))
    r = n.get("reflex")
    if r is not None:
        return "reflex %s %s %s %s %s %s %s" % (r["copyFrom"], opt(r["holographic"]), opt(r["distance"]), r["reticle"] or "-", num(r["reticleSize"]),
                                               "-" if r["colors"] is None else "[" + " ".join(vec(c) for c in r["colors"]) + "]",
                                               vec(r["brightness"]) if r["brightness"] is not None else "-")
    s = n.get("scope")
    if s is not None:
        return "scope %s %s %s %s %s %s %s %s" % (s["copyFrom"], s["objective"] or "-", s["ring"] or "-", vec(s["zoom"]) if s["zoom"] is not None else "-",
                                                 opt(s["fieldOfView"]), opt(s["ringTurn"]), s["reticle"] or "-", num(s["reticleSize"]))
    m = n.get("mount")
    if m is not None:
        return "mount %s %s" % (m["type"], num(m["length"]))
    return None


def hand(h):
    """format 3: one hand of a hand shape, as Harness.cs's Hand writes it"""
    if h is None:
        return "-"
    return "[%s %s %s %s]" % (h["base"], " ".join(n + vec(q) for n, q in h["joints"]), vec(h["move"]) if h["move"] is not None else "-",
                              vec(h["turn"]) if h["turn"] is not None else "-")


def opt(x):
    return "-" if x is None else b(x) if isinstance(x, bool) else str(x) if isinstance(x, int) else num(x)


def lst(a):
    return "null" if a is None else "[" + " ".join(a) + "]"


def digest_template(it, parts):
    """format 2: the kind's own object, as Harness.cs's Template writes it"""
    parts.append("hasMass " + b(it["hasMass"]))
    r = it["round"]
    if r is not None:
        p = r["projectile"]
        parts.append("round %s %s %s %s %s %s %s %s %s %s %s %s %s" % (
            r["template"], r["caliber"], lst(r["liveNodes"]), lst(r["spentNodes"]), opt(r["projectiles"]), opt(r["velocity"]),
            opt(r["velocityScale"]), opt(r["pressureScale"]), opt(r["recoilScale"]), opt(r["spread"]), opt(r["inaccuracy"]),
            "-" if p is None else "projectile " + " ".join(opt(p[k]) for k in ("mass", "diameter", "length", "damageScale", "dragScale")),
            b(r["inLoot"])))
    m = it["magazine"]
    if m is not None:
        s = m["stack"]
        stack = "-" if s is None else "stack %s %s %s %s %s %s %s %s" % (opt(s["spacing"]), opt(s["straight"]), opt(s["curveRadius"]), b(s["straighten"]),
                                                                        vec(s["perRoundPos"]) if s["perRoundPos"] is not None else "-",
                                                                        vec(s["perRoundRot"]) if s["perRoundRot"] is not None else "-",
                                                                        vec(s["topPos"]) if s["topPos"] is not None else "-",
                                                                        vec(s["topRot"]) if s["topRot"] is not None else "-")
        stack += " " + (vec(s["topSteps"]) if s["topSteps"] is not None else "-") + " " + b(s["topAnyFit"]) + " " + opt(s["lean"]) if s is not None else ""
        parts.append("magazine %s %s %s %s %s %s %s %s %s %s %s %s" % (
            m["template"], m["fit"], opt(m["capacity"]), opt(m["visibleRounds"]), m["hideTemplate"] or "-", lst(m["hideTemplateNames"]),
            m["follower"] or "-", opt(m["spring"]), stack, m["colliders"] or "-", b(m["inLoot"]), lst(m["calibers"])))
    f = it["firearm"]
    if f is not None:
        parts.append("firearm %s %s %s %s %s %s %s %s %s %s %s" % (
            f["template"], f["hideTemplate"], lst(f["hideTemplateNames"]), f["colliders"] or "-", opt(f["slideTravel"]), opt(f["recoilFactor"]),
            opt(f["inaccuracyMOA"]), f["shotSoundFrom"] or "-", b(f["keepTags"]), lst(f["calibers"]), lst(f["fits"])))
        for p in f["parts"]:
            parts.append("part %s %s %s %s" % (p["part"] or "-", p["role"] or "-", p["node"], b(p["pivot"])))
            if p["motion"] is not None:
                parts.append("motion %s %s %s" % (p["motion"]["type"], p["motion"]["axis"], " ".join(num(x) for x in p["motion"]["at"])))
        for k in sorted(f["points"]):
            parts.append("fpoint %s %s" % (k, f["points"][k]))
        for r in f["rails"]:
            parts.append("rail %s %s %s %s" % (r["name"], r["node"], opt(r["length"]), r["type"]))
        if f["muzzleMounts"] is not None or f["muzzleThreadLength"] is not None:
            parts.append("muzzleMounts %s %s" % (lst(f["muzzleMounts"]), opt(f["muzzleThreadLength"])))
        if f["hands"] is not None:
            parts.append("hands " + ",".join(k + "=" + f["hands"][k] for k in itempkg.HAND_CONTROLS if k in f["hands"]))
    m = it.get("melee")
    if m is not None:
        parts.append("melee %s %s %s %s %s" % (m["template"], m["hideTemplate"], m["colliders"] or "-", opt(m["bluntDamage"]), m["grip"] or "-"))
        for bl in m["blades"]:
            parts.append("blade %d %s %s %s %s %s" % (bl["index"], bl["node"] or "-", opt(bl["length"]), opt(bl["width"]), opt(bl["sharpness"]), bl["colliders"] or "-"))
    md = it.get("muzzleDevice")
    if md is not None:
        parts.append("muzzleDevice %s %s %s %s %s %s %s" % (md["template"], md["hideTemplate"], md["colliders"] or "-",
                                                         "-" if md["suppressed"] is None else b(md["suppressed"]), opt(md["flashSuppression"]),
                                                         opt(md["smokeSuppression"]), opt(md["inaccuracyMOA"])))
        for k in sorted(md["points"]):
            parts.append("dpoint %s %s" % (k, md["points"][k]))


def digest_definitions(doc):
    return ["%s %s %s %s %s" % (d["kind"], d["id"], d["name"], d["template"], d["contentId"] or "null") for d in doc["definitions"]]


def digest_material(m):
    """a material as Harness.cs's MaterialDigest writes it (format 9's fields included)"""
    pl = m["particle"]
    return " ".join([m["id"], m["base"] or "-", m["normal"] or "-", m["packed"] or "-", m["emissionMap"] or "-", vec(m["color"]),
                     num(m["normalScale"]), num(m["roughness"]), num(m["metal"]), vec(m["emission"]), num(m["cutout"]), b(m["twoSided"]), m["blend"],
                     vec(m["tiling"]), vec(m["offset"]), b(m["lit"]), num(m["vertexColors"]), opt(m["decal"]),
                     "-" if pl is None else "particle " + b(pl["flipbookBlending"]) + " " + (vec(pl["cameraFade"]) if pl["cameraFade"] is not None else "-")])


def digest_skin(s):
    """format 8: a skin, as Harness.cs's Skin writes it"""
    parts = ["%s %s [%s]" % (s["id"], s["name"], " ".join(s["items"]))]
    for m in s["materials"]:
        parts.append("%s %s %s %s %s %s %s" % (m["material"], m["mode"], m["base"] or "-", m["normal"] or "-", m["packed"] or "-",
                                             vec(m["color"]) if m["color"] is not None else "-", opt(m["normalScale"])))
    return "\n".join(parts)


def angle(a, b):
    """the angle between two rotations in degrees"""
    na, nb = sum(x * x for x in a) ** 0.5, sum(x * x for x in b) ** 0.5
    d = abs(sum(x * y for x, y in zip(a, b))) / (na * nb)
    return 2 * math.degrees(math.acos(min(1.0, d)))


def check_against_expected(test, name, got_error_path, got_items, got_skipped, got_warnings, exp, got_skins=(), got_skipped_skins=()):
    if exp["package"] == "error":
        test.assertEqual(got_error_path, exp["errorPath"], name + ": the package error's path")
        return
    test.assertIsNone(got_error_path, name + ": the package should be read")
    test.assertEqual(got_items, exp["items"], name + ": the items read")
    skipped = dict(got_skipped)
    test.assertEqual(sorted(skipped), sorted(exp["skipped"]), name + ": the items skipped")
    for key, path in exp["skipped"].items():
        test.assertTrue(skipped[key].startswith(path + ": "), "%s: %s skipped as '%s', expected the path %s" % (name, key, skipped[key], path))
    test.assertEqual(len(got_warnings), exp.get("warnings", 0), name + ": warnings " + repr(got_warnings))
    # format 8: the skins read and skipped, when the vector names them
    test.assertEqual(list(got_skins), exp.get("skins", []), name + ": the skins read")
    sk = dict(got_skipped_skins)
    test.assertEqual(sorted(sk), sorted(exp.get("skippedSkins", {})), name + ": the skins skipped")
    for key, path in exp.get("skippedSkins", {}).items():
        test.assertTrue(sk[key].startswith(path + ": "), "%s: skin %s skipped as '%s', expected the path %s" % (name, key, sk[key], path))


class PythonValidator(unittest.TestCase):
    def test_vectors(self):
        folders = package_folders()
        self.assertGreater(len(folders), 30)
        for folder in folders:
            name = os.path.basename(folder)
            with self.subTest(name):
                d = itempkg.read_folder(folder)
                check_against_expected(self, name, d["errorPath"], d["items"], d["skipped"], d["warnings"], expected(folder),
                                       [s["id"] for s in d["skins"]], d["skippedSkins"])

    def test_material_rules(self):
        with open(os.path.join(VECTORS, "materials.json"), encoding="utf-8") as f:
            cases = json.load(f)["cases"]
        for c in cases:
            with self.subTest(c["name"]):
                i = c["input"]
                p = itempkg.material_plan(i.get("hasBase", False), i.get("hasNormal", False), i.get("hasPacked", False), i.get("hasEmissionMap", False),
                                          i.get("emission", [0, 0, 0]), i.get("cutout", 0.0), i.get("twoSided", False), i.get("blend", "opaque"),
                                          i.get("lit", False), i.get("vertexColors", 0.0), i.get("decal"), i.get("particle"))
                e = c["expect"]
                for k in ("shader", "keywords", "queue", "renderType", "flatNormal", "madePacked", "droppedEmission"):
                    self.assertEqual(p[k], e[k], k)
                self.assertEqual(p["roughMetalVector"], e.get("roughMetalVector", False), "roughMetalVector")
                for k, v in e["floats"].items():
                    self.assertAlmostEqual(p["floats"][k], v, 5, k)

    def test_looks_package(self):
        """format 9: the in-game looks test's package is read whole, with no skip and no warning"""
        d = itempkg.read_folder(make_vectors.LOOKS_PACKAGE)
        self.assertIsNone(d["error"])
        self.assertEqual((d["version"], d["items"], d["skipped"], d["warnings"]), (9, ["TestLooks"], [], []))
        mats = {m["id"]: m for m in d["materials"]}
        self.assertTrue(mats["Glass"]["lit"])
        self.assertEqual(mats["Tinted"]["vertexColors"], 1)
        self.assertEqual(mats["Sticker"]["decal"], 3)
        self.assertEqual(mats["Spark"]["particle"], {"flipbookBlending": True, "cameraFade": [0.2, 1.5]})

    def test_template_examples_in_the_docs(self):
        """each example of docs\\ITEM_PACKAGE.md's template section is read with no skip and no warning: an item is put in
        a package with made-up meshes and materials of the IDs it names"""
        with open(os.path.join(ROOT, "docs", "ITEM_PACKAGE.md"), encoding="utf-8") as f:
            text = f.read()
        section = text[text.index("## Items made from a template"):text.index("## Hand shapes")]
        examples = re.findall(r"```json\n(.*?)```", section, re.S)
        self.assertEqual(len(examples), 10)
        for body in examples:
            obj = json.loads(body)
            with self.subTest(obj.get("id", "definitions")):
                if "format" in obj:
                    d = itempkg.read(body)
                    self.assertIsNone(d["error"])
                    self.assertTrue(d["definitions"])
                    self.assertEqual((len(d["items"]), d["skipped"], d["warnings"]), (len(obj["items"]), [], []))
                    continue
                self.assertIn(obj["kind"], itempkg.TEMPLATE_KINDS)
                meshes, mats = {}, []
                for n in obj["nodes"]:
                    mats += [m for m in n.get("materials", []) if m not in mats]
                    if "mesh" in n:
                        k = len(n["materials"])
                        meshes[n["mesh"]] = {"id": n["mesh"], "off": 0, "len": itempkg.mesh_bytes(24, 36 * k, 5), "v": 24, "i": 36 * k,
                                             "flags": 5, "sub": [[36 * j, 36] for j in range(k)], "bounds": [0, 0, 0, 0, 0, 0]}
                f8 = obj.get("firearm", {})
                version = 8 if "muzzleMounts" in f8 or "hands" in f8 or any("motion" in p for p in f8.get("parts", [])) else 4
                pkg = {"format": "tubekit.items", "version": version, "materials": [{"id": m} for m in mats], "meshes": list(meshes.values()),
                       "items": [obj]}
                d = itempkg.read(json.dumps(pkg))
                self.assertIsNone(d["error"])
                self.assertEqual((d["items"], d["skipped"], d["warnings"]), ([obj["id"]], [], []))
                if "hands" in obj.get("firearm", {}):
                    # format 8's hands, and in version 7 ignored with one warning
                    self.assertEqual(d["itemData"][0]["firearm"]["hands"], {"magazineRelease": "right", "slideRelease": "right", "safety": "right"})
                    self.assertEqual(len(itempkg.read(json.dumps(dict(pkg, version=7)))["warnings"]), 1)
                elif any("motion" in p for p in f8.get("parts", [])):
                    # format 8's part motions, and in version 7 ignored with a warning each
                    got = {p["role"]: p["motion"] for p in d["itemData"][0]["firearm"]["parts"] if p["motion"]}
                    self.assertEqual(got, {"safety": {"type": "rotation", "axis": "x", "at": [0.0, 22.0]},
                                           "trigger": {"type": "linear", "axis": "z", "at": [0.0, -0.0096]}})
                    self.assertEqual(len(itempkg.read(json.dumps(dict(pkg, version=7)))["warnings"]), 2)
                elif version == 8:
                    # format 8's muzzle mounts and the thread protector, and in version 7 both ignored with a warning each
                    self.assertEqual(d["itemData"][0]["firearm"]["muzzleMounts"], ["MuzzleThreaded_Narrow", "MuzzleThreaded_LargePistol"])
                    self.assertEqual(d["itemData"][0]["nodes"][-1]["mountCover"], {"mount": "muzzle", "whileMounted": "hide"})
                    self.assertEqual(len(itempkg.read(json.dumps(dict(pkg, version=7)))["warnings"]), 2)

    def test_hub_example_in_the_docs(self):
        """each example of docs\\ITEM_PACKAGE.md's Hub section (a magazine and an attachment) is read with no skip and no
        warning in a package of version 5, its hub part whole, and in a package of version 4 its hub part is ignored with
        the format's warning"""
        with open(os.path.join(ROOT, "docs", "ITEM_PACKAGE.md"), encoding="utf-8") as f:
            text = f.read()
        section = text[text.index("## The Hub and the Facility"):text.index("## Mistakes\n")]
        examples = re.findall(r"```json\n(.*?)```", section, re.S)
        self.assertEqual(len(examples), 2)
        kinds = []
        for body in examples:
            obj = json.loads(body)
            kinds.append(obj["kind"])
            mats = sorted({m for n in obj["nodes"] for m in n.get("materials", [])})
            for version, warnings in ((5, []), (4, [obj["id"] + ': hub: the Hub and the Facility need "version": 5 or more, so it was ignored.'])):
                with self.subTest(obj["id"], version=version):
                    pkg = {"format": "tubekit.items", "version": version, "materials": [{"id": m} for m in mats], "items": [obj]}
                    d = itempkg.read(json.dumps(pkg))
                    self.assertIsNone(d["error"])
                    self.assertEqual((d["items"], d["skipped"], d["warnings"]), ([obj["id"]], [], warnings))
                    if version == 5:
                        self.assertIsNotNone(d["itemData"][0]["hub"])
        self.assertEqual(kinds, ["magazine", "attachment"])

    def test_glove_example_in_the_docs(self):
        """docs\\ITEM_PACKAGE.md's glove is read with no skip and no warning in a package of version 7, and is skipped
        with the format's reason in a package of version 6"""
        with open(os.path.join(ROOT, "docs", "ITEM_PACKAGE.md"), encoding="utf-8") as f:
            text = f.read()
        section = text[text.index("## Gloves"):text.index("### Mistakes in a glove")]
        examples = re.findall(r"```json\n(.*?)```", section, re.S)
        self.assertEqual(len(examples), 1)
        obj = json.loads(examples[0])
        self.assertEqual(obj["kind"], itempkg.GLOVES_KIND)
        d = itempkg.read(json.dumps({"format": "tubekit.items", "version": 7, "items": [obj]}))
        self.assertIsNone(d["error"])
        self.assertEqual((d["items"], d["skipped"], d["warnings"]), ([obj["id"]], [], []))
        d = itempkg.read(json.dumps({"format": "tubekit.items", "version": 6, "items": [obj]}))
        self.assertEqual(d["skipped"], [[obj["id"], 'kind: the kind gloves needs "version": 7 or more.']])

    def test_skin_example_in_the_docs(self):
        """docs\\ITEM_PACKAGE.md's skin package is read with its skin, no skip, and no warning, with its texture's file
        there, and in a package of version 7 its skins are ignored with the format's warning"""
        with open(os.path.join(ROOT, "docs", "ITEM_PACKAGE.md"), encoding="utf-8") as f:
            text = f.read()
        section = text[text.index("## Skins"):text.index("### Mistakes in a skin")]
        examples = re.findall(r"```json\n(.*?)```", section, re.S)
        self.assertEqual(len(examples), 1)
        obj = json.loads(examples[0])
        files = {m["base"] for s in obj["skins"] for m in s["materials"] if m.get("base")}
        d = itempkg.read(examples[0], lambda rel: 64 if rel in files else -1)
        self.assertIsNone(d["error"])
        self.assertEqual(([s["id"] for s in d["skins"]], d["skippedSkins"], d["items"], d["warnings"]), (["RedStripe"], [], [], []))
        self.assertEqual(d["skins"][0]["materials"][0]["mode"], "overlay")
        d = itempkg.read(json.dumps(dict(obj, version=7)))
        self.assertEqual((d["skins"], d["warnings"]), ([], ['skins: skins need "version": 8 or more, so they were ignored.']))

    def test_game_part_example_in_the_docs(self):
        """docs\\ITEM_PACKAGE.md's game part is read with no skip and no warning in a package of minReader 8, and the
        package is refused with a lower minReader"""
        with open(os.path.join(ROOT, "docs", "ITEM_PACKAGE.md"), encoding="utf-8") as f:
            text = f.read()
        section = text[text.index("## Game parts"):text.index("### Mistakes in a game part")]
        examples = re.findall(r"```json\n(.*?)```", section, re.S)
        self.assertEqual(len(examples), 1)
        obj = json.loads(examples[0])
        pkg = {"format": "tubekit.items", "version": 8, "minReader": 8, "materials": [{"id": "Gray"}], "items": [obj]}
        d = itempkg.read(json.dumps(pkg))
        self.assertIsNone(d["error"])
        self.assertEqual((d["items"], d["skipped"], d["warnings"]), ([obj["id"]], [], []))
        self.assertEqual(d["itemData"][0]["nodes"][1]["gamePart"], {"item": "G17Gen3", "part": "G17Gen3_Slide", "colliders": False})
        d = itempkg.read(json.dumps(dict(pkg, minReader=1)))
        self.assertEqual(d["error"], "items.json: minReader: must be 8 or more in a package with a game part.")

    def test_hand_shape_examples_in_the_docs(self):
        """each example of docs\\ITEM_PACKAGE.md's hand shapes section is read with no skip and no warning, in a package
        of version 3 with made-up meshes and materials of the IDs it names"""
        with open(os.path.join(ROOT, "docs", "ITEM_PACKAGE.md"), encoding="utf-8") as f:
            text = f.read()
        section = text[text.index("## Hand shapes"):text.index("## Mistakes")]
        examples = re.findall(r"```json\n(.*?)```", section, re.S)
        self.assertGreaterEqual(len(examples), 2)
        for body in examples:
            obj = json.loads(body)
            with self.subTest(obj["id"]):
                self.assertTrue(obj["handShapes"])
                mats = sorted({m for n in obj["nodes"] for m in n.get("materials", [])})
                pkg = {"format": "tubekit.items", "version": 3, "materials": [{"id": m} for m in mats], "items": [obj]}
                d = itempkg.read(json.dumps(pkg))
                self.assertIsNone(d["error"])
                self.assertEqual((d["items"], d["skipped"], d["warnings"]), ([obj["id"]], [], []))
                self.assertEqual(len(d["itemData"][0]["handShapes"]), len(obj["handShapes"]))

    def test_hand_change_rule(self):
        """the change applied and found again: each case's change comes back from what it drew"""
        with open(os.path.join(VECTORS, "hands.json"), encoding="utf-8") as f:
            cases = json.load(f)["cases"]
        self.assertGreaterEqual(len(cases), 3)
        for c in cases:
            with self.subTest(c["name"]):
                drawn = itempkg.hand_joint(c["baseRot"], c["change"])
                self.assertLess(angle(itempkg.hand_joint_change(c["baseRot"], drawn), c["change"]), 1e-3)
                pos, rot = itempkg.hand_wrist(c["basePos"], c["baseRot"], c["move"], c["turn"])
                move, turn = itempkg.hand_wrist_change(c["basePos"], c["baseRot"], pos, rot)
                for k in range(3):
                    self.assertAlmostEqual(move[k], c["move"][k], 6)
                self.assertLess(angle(turn, c["turn"]), 1e-3)
                # the change is the same numbers whatever the base: the same change on another base turns the joint by
                # the change's own angle
                self.assertAlmostEqual(angle(c["baseRot"], drawn), angle([0, 0, 0, 1], c["change"]), 3)

    def test_joint_names_from_the_one_list(self):
        """the Python reader takes the joints' names from HandJoints.cs: 26, the palm and the wrist first"""
        names = itempkg.joint_names()
        self.assertEqual(len(names), 26)
        self.assertEqual(names[:2], ["palm", "wrist"])

    def schema(self, version):
        with open(os.path.join(ROOT, "docs", "schemas", "tubekit.items.v%d.json" % version), encoding="utf-8") as f:
            return json.load(f)

    def test_schema_matches_validator(self):
        """format 1's schema keeps format 1's kinds, format 2's to 7's name every choice of the validator, and each later
        format's is the one before with its own fields and nothing else"""
        v1 = self.schema(1)
        self.assertEqual(v1["$defs"]["item"]["if"]["properties"]["kind"]["enum"], ["prop", "attachment"])
        self.check_format2_choices(self.schema(2))
        s3 = self.schema(3)
        self.check_format2_choices(s3)
        d3 = s3["$defs"]
        self.assertEqual([x for x in d3["hand"]["properties"]["base"]["enum"] if x], itempkg.HAND_BASES)
        self.assertEqual(list(d3["hand"]["properties"]["joints"]["properties"]), [n for n in itempkg.joint_names() if n != "wrist"])
        self.assertEqual(sorted(d3["item"]["allOf"][1]["then"]["properties"]), ["handShapes", "mass", "nodes", "sounds", "vendo"])
        self.check_format1_choices(v1)
        # format 3's schema is format 2's and the hand shapes, nothing else
        v2, v3 = self.schema(2)["$defs"], dict(d3)
        for k in ("handShape", "hand"):
            v3.pop(k)
        v3["item"] = json.loads(json.dumps(v3["item"]))
        v3["item"]["properties"].pop("handShapes")
        v3["item"]["allOf"][1]["then"]["properties"].pop("handShapes")
        self.assertEqual(v3, v2)
        # format 4's schema is format 3's with the top steps and the rails of a gun's own, nothing else
        s4 = self.schema(4)
        v4 = json.loads(json.dumps(s4["$defs"]))
        entry = v4["firearm"]["properties"]["points"]["properties"].pop(itempkg.WELL_ENTRY_POINT)
        self.assertEqual(entry["type"], ["string", "null"])
        self.check_format2_choices(dict(s4, **{"$defs": v4}))
        v4["firearm"]["properties"]["points"]["description"] = d3["firearm"]["properties"]["points"]["description"]
        self.assertEqual(sorted(v4.pop("rail")["required"]), ["length", "node"])
        self.assertIn("rail", v4["firearm"]["properties"].pop("rails")["items"]["$ref"])
        self.assertEqual(v4["magazine"]["properties"]["stack"]["anyOf"][0]["properties"].pop("topSteps")["items"]["exclusiveMinimum"], 0)
        self.assertEqual(v4, d3)
        # format 5's schema is format 4's with the hub block on every kind, nothing else
        s5 = self.schema(5)
        v5 = json.loads(json.dumps(s5["$defs"]))
        hub = v5.pop("hub")["properties"]
        price = hub["price"]["anyOf"][0]["properties"]
        self.assertEqual(sorted(price), ["meat", "metal", "mustard"])
        for k in price:
            self.assertEqual((price[k]["minimum"], price[k]["maximum"]), (0, itempkg.MAX_PRICE))
        self.assertEqual((hub["unlockLevel"]["minimum"], hub["unlockLevel"]["maximum"]), (itempkg.MIN_UNLOCK_LEVEL, itempkg.MAX_UNLOCK_LEVEL))
        chip = hub["chip"]["anyOf"][0]["properties"]
        self.assertEqual((chip["chance"]["exclusiveMinimum"], chip["chance"]["maximum"]), (0, 1))
        self.assertIn("hub", v5["item"]["allOf"][0]["then"]["properties"].pop("hub")["anyOf"][0]["$ref"])
        self.assertIn("hub", v5["item"]["allOf"][1]["then"]["properties"].pop("hub")["anyOf"][0]["$ref"])
        self.assertEqual(v5, json.loads(json.dumps(s4["$defs"])))
        # format 6's schema is format 5's with the working parts on nodes and the mountType definition, nothing else
        s6 = self.schema(6)
        c6 = json.loads(json.dumps(s6))
        c6["$defs"]["firearm"]["properties"]["points"]["properties"].pop(itempkg.WELL_ENTRY_POINT)
        self.check_format2_choices(c6, itempkg.DEFINITION_KINDS)
        v6 = json.loads(json.dumps(s6["$defs"]))
        props = v6["node"]["properties"]
        self.assertEqual([k for k in props if k in itempkg.PART_FIELDS], itempkg.PART_FIELDS)
        for k in itempkg.PART_FIELDS:
            self.assertIn(k, props.pop(k)["anyOf"][0]["$ref"])
        self.assertIn("at most one of laser, reflex, scope, and mount", v6["node"].pop("description"))
        defaults = {k: v6[k]["properties"]["copyFrom"]["default"] for k in ("laser", "reflex", "scope")}
        self.assertEqual(defaults, {"laser": "Laser_Nstar", "reflex": "Reflex_MicroT2", "scope": "Scope_VRZ_1_6x24mm"})
        self.assertEqual(v6["scope"]["properties"]["fieldOfView"]["exclusiveMaximum"], 90)
        self.assertEqual(v6["mount"]["required"], ["length"])
        for k in itempkg.PART_FIELDS + ["copyFrom"]:
            v6.pop(k)
        dp = v6["definition"]["properties"]
        dp["kind"]["enum"].remove("mountType")
        self.assertIn("mount type", dp["template"].pop("description"))
        s5d = json.loads(json.dumps(s5["$defs"]))
        s5d["definition"]["properties"]["template"].pop("description")
        self.assertEqual(v6, s5d)
        # format 7's schema is format 6's with the kind gloves, nothing else
        s7 = self.schema(7)
        c7 = json.loads(json.dumps(s7))
        c7["$defs"]["firearm"]["properties"]["points"]["properties"].pop(itempkg.WELL_ENTRY_POINT)
        self.check_format2_choices(c7, itempkg.DEFINITION_KINDS, gloves=True)
        v7 = json.loads(json.dumps(s7["$defs"]))
        self.assertEqual(v7["gloves"]["required"], ["template", "material"])
        self.assertEqual(list(v7.pop("gloveMaterial")["properties"]), itempkg.GLOVE_MATERIAL_FIELDS)
        v7.pop("gloves")
        cond = v7["item"]["allOf"].pop()
        self.assertEqual(cond["then"]["required"], ["gloves"])
        self.assertNotIn("minItems", cond["then"]["properties"]["nodes"])
        self.assertIn("gloves", v7["item"]["properties"]["kind"].pop("description"))
        s6d = json.loads(json.dumps(s6["$defs"]))
        s6d["item"]["properties"]["kind"].pop("description")
        self.assertEqual(v7, s6d)
        # format 8's schema is format 7's with the top-level skins list and a node's game part, nothing else
        s8 = json.loads(json.dumps(self.schema(8)))
        self.assertEqual(s8["properties"].pop("skins")["items"]["$ref"], "#/$defs/skin")
        self.assertIn("gamePart", s8["$defs"]["node"]["properties"].pop("gamePart")["anyOf"][0]["$ref"])
        gp = s8["$defs"].pop("gamePart")
        self.assertEqual((list(gp["properties"]), gp["required"]), (itempkg.GAME_PART_FIELDS, ["item"]))
        # and a gun's muzzle mounts and a node's mount cover
        self.assertIn("mountCover", s8["$defs"]["node"]["properties"].pop("mountCover")["anyOf"][0]["$ref"])
        mc = s8["$defs"].pop("mountCover")
        self.assertEqual(list(mc["properties"]), itempkg.MOUNT_COVER_FIELDS)
        self.assertEqual([x for x in mc["properties"]["whileMounted"]["enum"] if x], itempkg.COVER_STATES)
        fp = s8["$defs"]["firearm"]["properties"]
        self.assertEqual(fp.pop("muzzleThreadLength")["maximum"], itempkg.MAX_THREAD_LENGTH)
        self.assertIn("template", fp.pop("muzzleMounts")["items"]["pattern"])
        # and which hand may work each control
        self.assertEqual(list(fp.pop("hands")["properties"]), itempkg.HAND_CONTROLS)
        self.assertEqual([x for x in s8["$defs"].pop("controlHand")["enum"] if x], itempkg.HAND_CHOICES)
        # and a bound part's own motion
        self.assertEqual(s8["$defs"]["part"]["properties"].pop("motion")["$ref"], "#/$defs/partMotion")
        pm = s8["$defs"].pop("partMotion")
        self.assertEqual(([x for x in pm["properties"]["type"]["enum"]], pm["properties"]["axis"]["enum"]), (itempkg.MOTION_TYPES, itempkg.MOTION_AXES))
        names = []
        for role, positions in itempkg.MOTION_POSITIONS.items():
            self.assertIn(role + ": " + ", ".join(positions) + ".", pm["properties"]["at"]["description"])
            names += [n for n in positions if n not in names]
        self.assertEqual(list(pm["properties"]["at"]["properties"]), names)
        skin = s8["$defs"].pop("skin")
        self.assertEqual(skin["required"], ["id", "name", "items", "materials"])
        sm = s8["$defs"].pop("skinMaterial")
        self.assertEqual(list(sm["properties"]), itempkg.SKIN_MATERIAL_FIELDS)
        self.assertEqual([x for x in sm["properties"]["mode"]["enum"] if x], itempkg.SKIN_MODES)
        s7c = json.loads(json.dumps(s7))
        for s in (s7c, s8):
            for k in ("$id", "title", "description"):
                s.pop(k)
        self.assertEqual(s8, s7c)
        # format 9's schema is format 8's with the material's lit, vertexColors, decal, and particle, and the magazine
        # stack's lean and top round on any fit, nothing else
        s9 = json.loads(json.dumps(self.schema(9)))
        sp = s9["$defs"]["magazine"]["properties"]["stack"]["anyOf"][0]["properties"]
        lean = sp.pop("lean")
        self.assertEqual((lean["minimum"], lean["maximum"]), (-itempkg.MAX_LEAN, itempkg.MAX_LEAN))
        sp["top"]["anyOf"][0].pop("description")
        mp = s9["$defs"]["material"]["properties"]
        self.assertEqual([k for k in mp if k in itempkg.MATERIAL_NINE_FIELDS], itempkg.MATERIAL_NINE_FIELDS)
        self.assertEqual((mp["decal"]["minimum"], mp["decal"]["maximum"]), (0, itempkg.MAX_DECAL_ORDER))
        self.assertEqual((mp["vertexColors"]["minimum"], mp["vertexColors"]["maximum"]), (0, 1))
        self.assertIn("particleLook", mp["particle"]["anyOf"][0]["$ref"])
        for k in itempkg.MATERIAL_NINE_FIELDS:
            mp.pop(k)
        self.assertEqual(list(s9["$defs"].pop("particleLook")["properties"]), itempkg.PARTICLE_LOOK_FIELDS)
        s8c = json.loads(json.dumps(self.schema(8)))
        s8c["$defs"]["magazine"]["properties"]["stack"]["anyOf"][0]["properties"]["top"]["anyOf"][0].pop("description")
        for s in (s8c, s9):
            for k in ("$id", "title", "description"):
                s.pop(k)
        self.assertEqual(s9, s8c)
        # format 10's schema is format 9's with the kind melee, nothing else
        s10 = json.loads(json.dumps(self.schema(10)))
        c10 = json.loads(json.dumps(s10))
        c10["$defs"]["firearm"]["properties"]["points"]["properties"].pop(itempkg.WELL_ENTRY_POINT)
        self.check_format2_choices(c10, itempkg.DEFINITION_KINDS, gloves=True, melee=True, muzzle=True)
        dev = s10["$defs"].pop("muzzleDevice")
        self.assertEqual(dev["required"], ["template"])
        self.assertEqual(list(dev["properties"]), ["template", "hideTemplate", "colliders", "points", "suppressed", "flashSuppression", "smokeSuppression", "inaccuracyMOA"])
        self.assertEqual(s10["$defs"]["item"]["allOf"].pop()["then"]["required"], ["nodes", "muzzleDevice"])
        mel = s10["$defs"].pop("melee")
        self.assertEqual(mel["required"], ["template"])
        self.assertEqual(mel["properties"]["hideTemplate"]["anyOf"][0]["enum"], itempkg.MELEE_HIDES)
        self.assertEqual([x for x in mel["properties"]["colliders"]["enum"] if x], itempkg.COLLIDER_SOURCES)
        self.assertEqual(list(mel["properties"]["points"]["properties"]), ["grip"])
        blade = s10["$defs"].pop("blade")
        self.assertEqual((blade["required"], list(blade["properties"])), (["index"], ["index", "node", "length", "width", "sharpness", "colliders"]))
        cond = s10["$defs"]["item"]["allOf"].pop()
        self.assertEqual(cond["then"]["required"], ["nodes", "melee"])
        kd = s10["$defs"]["item"]["properties"]["kind"].pop("description")
        self.assertIn("melee", kd)
        self.assertIn("muzzleDevice", kd)
        s9c = json.loads(json.dumps(self.schema(9)))
        s9c["$defs"]["item"]["properties"]["kind"].pop("description")
        # TubeKit 1.4.0's extra fore grips are named points of version 10's points, told in its description
        self.assertIn("foreGrip2", s10["$defs"]["firearm"]["properties"]["points"].pop("description"))
        s9c["$defs"]["firearm"]["properties"]["points"].pop("description")
        for s in (s9c, s10):
            for k in ("$id", "title", "description"):
                s.pop(k)
        self.assertEqual(s10, s9c)

    def check_format2_choices(self, s, definition_kinds=("caliber", "magazineFit"), gloves=False, melee=False, muzzle=False):
        """format 2's kinds made from a template share one condition. Format 7's glove has its own (its nodes are optional),
        and so has format 10's melee weapon"""
        d = s["$defs"]
        self.check_format1_choices(s)
        conds = d["item"]["allOf"]
        format2 = [k for k in itempkg.TEMPLATE_KINDS if k not in (itempkg.GLOVES_KIND, itempkg.MELEE_KIND, itempkg.MUZZLE_DEVICE_KIND)]
        self.assertEqual(conds[0]["if"]["properties"]["kind"]["enum"], [k for k in itempkg.KINDS if k not in itempkg.TEMPLATE_KINDS])
        self.assertEqual(conds[1]["if"]["properties"]["kind"]["enum"], format2)
        self.assertEqual([c["if"]["properties"]["kind"]["const"] for c in conds[2:]],
                         format2 + ([itempkg.GLOVES_KIND] if gloves else []) + ([itempkg.MELEE_KIND] if melee else [])
                         + ([itempkg.MUZZLE_DEVICE_KIND] if muzzle else []))
        self.assertEqual(d["definition"]["properties"]["kind"]["enum"], list(definition_kinds))
        self.assertEqual(d["part"]["properties"]["role"]["examples"], itempkg.PART_ROLES)
        self.assertEqual(list(d["firearm"]["properties"]["points"]["properties"]), itempkg.POINT_NAMES)
        self.assertEqual(d["magazine"]["properties"]["hideTemplate"]["anyOf"][0]["enum"], itempkg.MAGAZINE_HIDES)
        self.assertEqual(d["firearm"]["properties"]["hideTemplate"]["anyOf"][0]["enum"], itempkg.FIREARM_HIDES)
        for k in ("magazine", "firearm"):
            self.assertEqual([x for x in d[k]["properties"]["colliders"]["enum"] if x], itempkg.COLLIDER_SOURCES)

    def check_format1_choices(self, s):
        d = s["$defs"]
        self.assertEqual(s["properties"]["format"]["const"], itempkg.FORMAT_NAME)
        self.assertEqual([x for x in d["collider"]["properties"]["shape"]["enum"]], itempkg.SHAPES)
        self.assertEqual([x for x in d["material"]["properties"]["blend"]["enum"] if x], itempkg.BLENDS)
        self.assertEqual([x for x in d["grabPoint"]["properties"]["shape"]["enum"] if x], itempkg.GRAB_SHAPES)
        self.assertEqual([x for x in d["grabPoint"]["properties"]["hands"]["enum"] if x], itempkg.HAND_SIDES)
        self.assertEqual([x for x in d["attachment"]["properties"]["kind"]["enum"] if x], itempkg.ATTACHMENT_KINDS)
        self.assertEqual([x for x in d["vendo"]["properties"]["type"]["enum"] if x], itempkg.VENDO_TYPES)
        self.assertEqual([x for x in d["node"]["properties"]["primitive"]["enum"] if x], itempkg.PRIMITIVES)
        self.assertEqual(d["light"]["properties"]["type"]["enum"], itempkg.LIGHT_TYPES)
        self.assertEqual([x for x in d["toggle"]["properties"]["button"]["enum"] if x], itempkg.BUTTONS)

    def test_vectors_are_current(self):
        """make_vectors.py writes exactly the checked-in vectors and the test mod's package"""
        tmp = tempfile.mkdtemp(prefix="tk_items_vectors_")
        try:
            old = (make_vectors.VECTORS, make_vectors.MOD_PACKAGE, make_vectors.LOOKS_PACKAGE)
            make_vectors.VECTORS, make_vectors.MOD_PACKAGE = os.path.join(tmp, "vectors"), os.path.join(tmp, "items")
            make_vectors.LOOKS_PACKAGE = os.path.join(tmp, "looks")
            try:
                make_vectors.make_vectors()
                make_vectors.make_material_vectors()
                make_vectors.make_wav_vectors()
                make_vectors.make_mod_package()
                make_vectors.make_looks_package()
            finally:
                make_vectors.VECTORS, make_vectors.MOD_PACKAGE, make_vectors.LOOKS_PACKAGE = old
            for mine, theirs in ((os.path.join(tmp, "vectors"), VECTORS), (os.path.join(tmp, "items"), make_vectors.MOD_PACKAGE),
                                 (os.path.join(tmp, "looks"), make_vectors.LOOKS_PACKAGE)):
                diff = filecmp.dircmp(mine, theirs)
                bad = []

                def walk(dc, rel=""):
                    bad.extend(os.path.join(rel, x) for x in dc.left_only + dc.right_only + dc.diff_files)
                    for k, sub in dc.subdirs.items():
                        walk(sub, os.path.join(rel, k))
                walk(diff)
                self.assertEqual(bad, [], "run python tests\\items\\make_vectors.py: these differ in " + theirs)
        finally:
            shutil.rmtree(tmp, ignore_errors=True)


def retubed():
    return os.environ.get("TUBEKIT_RETUBED")


@unittest.skipUnless(retubed(), "set TUBEKIT_RETUBED to a RETUBED folder for the C# side")
class CSharpReader(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        import build
        r = retubed()
        dotnet = os.path.join(r, "app", "dotnet", "dotnet.exe")
        base = os.path.join(os.path.dirname(dotnet), "shared", "Microsoft.NETCore.App")
        ver = sorted(os.listdir(base), key=lambda v: [int(x) if x.isdigit() else 0 for x in v.split(".")])[-1]
        refs = [f for f in sorted(glob.glob(os.path.join(base, ver, "*.dll"))) if build.is_managed(f)]
        cls.work = tempfile.mkdtemp(prefix="tk_items_harness_")
        tool = os.path.join(cls.work, "Harness.dll")
        srcs = [os.path.join(HERE, "Harness.cs")] + [os.path.join(ROOT, "src", "Items", "Backend", f) for f in UNITY_FREE]
        ok, errs, warns, text = build.compile_dll(refs, srcs, tool, build.find_csc(os.path.join(r, "app", "tools", "roslyn")), dotnet,
                                                  extra=["-target:exe", "-langversion:9.0", "-nullable:disable"])
        if not ok:
            raise AssertionError("the harness does not compile:\n" + ("\n".join(errs[:40]) or text))
        cls.warnings = [w for w in warns if "\\Items\\Backend\\" in w]
        with open(os.path.join(cls.work, "Harness.runtimeconfig.json"), "w", encoding="utf-8") as f:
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

    def test_no_warnings_in_module_files(self):
        self.assertEqual(self.warnings, [])

    def test_packages_match_expected_and_python(self):
        folders = package_folders()
        results = self.run_tool("packages", *folders)
        self.assertEqual(len(results), len(folders))
        for folder, cs in zip(folders, results):
            name = os.path.basename(folder)
            with self.subTest(name):
                check_against_expected(self, name, cs["errorPath"], cs["items"], cs["skipped"], cs["warnings"], expected(folder),
                                       [s.split(" ", 1)[0] for s in cs["skins"]], cs["skippedSkins"])
                py = itempkg.read_folder(folder)
                if cs["errorPath"] != "json":
                    self.assertEqual(cs["error"], py["error"], name + ": the package error's text")
                else:
                    self.assertEqual(py["errorPath"], "json")
                self.assertEqual(cs["items"], py["items"], name + ": the items")
                self.assertEqual(cs["skipped"], py["skipped"], name + ": the skips' text")
                self.assertEqual(cs["warnings"], py["warnings"], name + ": the warnings' text")
                self.assertEqual(cs["digest"], [digest(it) for it in py["itemData"]], name + ": the values read")
                self.assertEqual(cs["materials"], [digest_material(m) for m in py["materials"]], name + ": the materials read")
                self.assertEqual(cs["definitions"], digest_definitions(py), name + ": the definitions read")
                self.assertEqual(cs["skins"], [digest_skin(s) for s in py["skins"]], name + ": the skins read")
                self.assertEqual(cs["skippedSkins"], py["skippedSkins"], name + ": the skins' skips' text")

    def test_material_rules(self):
        path = os.path.join(VECTORS, "materials.json")
        with open(path, encoding="utf-8") as f:
            cases = json.load(f)["cases"]
        results = self.run_tool("materials", path)
        for c, cs in zip(cases, results):
            with self.subTest(c["name"]):
                e = c["expect"]
                for k in ("shader", "keywords", "queue", "renderType", "flatNormal", "madePacked", "droppedEmission"):
                    self.assertEqual(cs[k], e[k], k)
                self.assertEqual(cs["roughMetalVector"], e.get("roughMetalVector", False), "roughMetalVector")
                for k, v in e["floats"].items():
                    self.assertAlmostEqual(cs["floats"][k], v, 5, k)
                i = c["input"]
                py = itempkg.material_plan(i.get("hasBase", False), i.get("hasNormal", False), i.get("hasPacked", False), i.get("hasEmissionMap", False),
                                           i.get("emission", [0, 0, 0]), i.get("cutout", 0.0), i.get("twoSided", False), i.get("blend", "opaque"),
                                           i.get("lit", False), i.get("vertexColors", 0.0), i.get("decal"), i.get("particle"))
                for k in ("shader", "keywords", "queue", "renderType", "flatNormal", "madePacked", "droppedEmission", "roughMetalVector"):
                    self.assertEqual(cs[k], py[k], "the Python rules' " + k)
                for k, v in py["floats"].items():
                    self.assertAlmostEqual(cs["floats"][k], v, 5, "the Python rules' " + k)

    def test_hand_change_rule(self):
        """HandChange.cs gives the same numbers as itempkg's hand_joint and hand_wrist, and finds each change again"""
        path = os.path.join(VECTORS, "hands.json")
        with open(path, encoding="utf-8") as f:
            cases = json.load(f)["cases"]
        results = self.run_tool("hands", path)
        self.assertEqual(len(results), len(cases))
        for c, cs in zip(cases, results):
            with self.subTest(c["name"]):
                self.assertLess(angle(cs["joint"], itempkg.hand_joint(c["baseRot"], c["change"])), 1e-3)
                self.assertLess(angle(cs["jointChange"], c["change"]), 1e-3)
                pos, rot = itempkg.hand_wrist(c["basePos"], c["baseRot"], c["move"], c["turn"])
                for k in range(3):
                    self.assertAlmostEqual(cs["wristPos"][k], pos[k], 6)
                    self.assertAlmostEqual(cs["move"][k], c["move"][k], 6)
                self.assertLess(angle(cs["wristRot"], rot), 1e-3)
                self.assertLess(angle(cs["turn"], c["turn"]), 1e-3)

    def test_wav(self):
        path = os.path.join(VECTORS, "wav.json")
        with open(path, encoding="utf-8") as f:
            cases = json.load(f)["cases"]
        results = self.run_tool("wav", VECTORS, path)
        for c, cs in zip(cases, results):
            with self.subTest(c["name"]):
                if c.get("error"):
                    self.assertIn("error", cs)
                    continue
                self.assertNotIn("error", cs, cs.get("error"))
                self.assertEqual((cs["channels"], cs["rate"], cs["frames"]), (c["channels"], c["rate"], c["frames"]))
                tol = 1.0 / 100 if "pcm8" in c["name"] else 1e-4
                for got, want in zip(cs["samples"], c["samples"]):
                    self.assertAlmostEqual(got, want, delta=tol)


if __name__ == "__main__":
    unittest.main()
