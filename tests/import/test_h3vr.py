"""Tests on the real first game, skipped unless TUBEKIT_H3VR is set (1, or the H3VR folder) and H3VR is installed.
They read H3VR's files and write only into a temporary folder. Nothing from the game is kept.

- find-h3vr finds it.
- inspect lists a known bundle and its flashlight prefabs.
- convert turns one flashlight attachment into an item package that passes its check, is marked not shippable, and
  matches what the original mod's own extractor makes of the same object (TUBEKIT_F45, or its checkout beside this
  repository): vertex and index counts, bounds in the prefab's space, materials and their textures, colliders, mass,
  the attach sensor, the hold point, and the sounds. The light itself is not in the item package format, so its values
  are compared only as far as the format carries them: not at all.
- A first-game mod the tester supplies (TUBEKIT_H3VR_MOD) is scanned and its portable items converted.
"""
import json
import os
import subprocess
import sys
import unittest

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import _support  # noqa: E402
from tubekit_py import cache, items as I, origin  # noqa: E402
from tubekit_py.unity import math as umath  # noqa: E402

BUNDLE = "h3vr_Data/StreamingAssets/assets_resources_objectids_weaponry_attachments"
PREFAB = "CompactFlashlight1"
PY = sys.executable


def run_cli(*args):
    env = dict(os.environ)
    r = subprocess.run([PY, "-B", "-m", "tubekit_py"] + list(args), cwd=_support.PY, capture_output=True, text=True,
                       encoding="utf-8", errors="replace", env=env)
    return r.returncode, r.stdout + r.stderr


def head(path, n=28):
    with open(path, "rb") as f:
        return f.read(n)


def f45_repo():
    d = os.environ.get("TUBEKIT_F45") or os.path.join(_support.ROOT, "..", "Friendly45Range")
    return d if os.path.isfile(os.path.join(d, "tools", "f45x", "lights.py")) else None


F45_LIGHTS = r'''
import sys, os
sys.dont_write_bytecode = True
sys.path.insert(0, os.path.join(sys.argv[1], "tools"))
from f45x import extract as X, lights as LT
ex = X.Extractor(sys.argv[2], sys.argv[3], {}, lambda *a: None)
ex.written = {}
LT.extract(ex, sys.argv[2], {}, lambda *a: None)
'''


@unittest.skipUnless(_support.h3vr_install(), "set TUBEKIT_H3VR=1 (or its folder) to test with the installed first game")
class H3VRTest(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.install = _support.h3vr_install()

    def test_find_h3vr(self):
        code, out = run_cli("find-h3vr", "--json")
        self.assertEqual(code, 0, out)
        d = json.loads(out.strip().splitlines()[-1])
        self.assertTrue(d["found"])
        self.assertTrue(d["unity"].startswith("5.6"))

    def test_find_h3vr_not_installed(self):
        code, out = run_cli("find-h3vr", "--no-steam", "--h3vr", _support.tmpdir(self))
        self.assertEqual(code, 2)
        self.assertIn("H3VR was not found.", out)

    def test_inspect_a_known_bundle(self):
        code, out = run_cli("inspect", os.path.join(self.install, BUNDLE.replace("/", os.sep)), "--prefab", PREFAB)
        self.assertEqual(code, 0, out)
        for want in ("Unity 5.6", "prefab " + PREFAB + ":", "script FistVR.FVRFireArmAttachment", "_Sensor"):
            self.assertIn(want, out)

    def convert(self):
        d = _support.tmpdir(self)
        rp = os.path.join(d, "recipe.json")
        with open(rp, "w") as f:
            json.dump({"format": "tubekit.recipe", "version": 1, "name": "flashlight",
                       "sources": [{"id": "game", "h3vr": BUNDLE, "own": False}],
                       "defaults": {"grab": {"copyFrom": "Laser_Nstar"}, "railSoundsFrom": "Laser_Nstar"},
                       "items": [{"source": "game", "prefab": PREFAB, "id": PREFAB}]}, f)
        out = os.path.join(d, "out")
        code, text = run_cli("convert", rp, "--out", out, "--h3vr", self.install, "--quiet", "--progress")
        self.assertEqual(code, 0, text)
        return d, out, text

    def test_convert_one_flashlight(self):
        d, out, text = self.convert()
        self.assertIn("@@TK done", text)
        self.assertEqual(cache.verify(out, log=lambda *_: None), [])
        self.assertFalse(origin.may_ship(out)[0])
        doc = I.load(os.path.join(out, "items.json"))
        self.assertEqual(I.check_doc(doc, out), ([], {}))
        it = doc["items"][0]
        self.assertEqual((it["kind"], it["attachment"]["mounts"]), ("attachment", ["extref://footlong.base/1913Rail"]))
        if not f45_repo():
            self.skipTest("the original mod's repository is not beside this one: set TUBEKIT_F45 to compare with its extractor")
        f45 = os.path.join(d, "f45")
        r = subprocess.run([PY, "-B", "-c", F45_LIGHTS, f45_repo(), self.install, f45], capture_output=True, text=True)
        self.assertEqual(r.returncode, 0, r.stderr)
        with open(os.path.join(f45, "lights", "lights.json"), encoding="utf-8") as f:
            ref = json.load(f)
        self.compare(doc, it, ref, out, f45)

    def compare(self, doc, it, ref, out, f45):
        L = next(x for x in ref["lights"] if x["prefab"] == PREFAB)
        nodes = {n["name"]: n for n in it["nodes"]}

        def world(name):
            m = list(umath.IDENT)
            chain = []
            n = nodes[name]
            while n is not None:
                chain.append(n)
                n = nodes.get(n.get("parent")) if n.get("parent") else None
            for n in reversed(chain[:-1]):      # the root node sits at the origin
                m = umath.mul(m, umath.trs(n.get("pos", [0, 0, 0]), n.get("rot", [0, 0, 0, 1]), n.get("scale", [1, 1, 1])))
            return m

        # every mesh, the light's own parts included: counts and bounds in the prefab's space
        body = [r for r in L["renderers"] if r["mesh"] >= 0]
        mine = [n for n in it["nodes"] if n.get("mesh") is not None]
        self.assertEqual(len(body), len(mine))
        tex = {t["id"]: t for t in ref["textures"]}
        for r, n in zip(body, mine):
            a, b = ref["meshes"][r["mesh"]], doc["meshes"][n["mesh"]]
            self.assertEqual((a["v"], a["i"], a["flags"], a["sub"]), (b["v"], b["i"], b["flags"], b["sub"]))
            m = world(n["name"])
            bb = b["bounds"]
            pts = [umath.point(m, (x, y, z)) for x in (bb[0], bb[3]) for y in (bb[1], bb[4]) for z in (bb[2], bb[5])]
            lo = [min(p[k] for p in pts) for k in range(3)]
            hi = [max(p[k] for p in pts) for k in range(3)]
            for k in range(3):
                self.assertAlmostEqual(lo[k], a["bounds"][k], places=4)
                self.assertAlmostEqual(hi[k], a["bounds"][3 + k], places=4)
            if r.get("glow"):                    # a glow: an unlit blended material with the same texture
                tm = next(x for x in doc["materials"] if x["id"] == n["materials"][0])
                self.assertEqual(tm["blend"], r["glow"]["blend"])
                self.assertIn(tex[r["glow"]["texture"]]["name"], tm["base"])
                continue
            # materials: the same textures, the same conversions, the same values
            for mi, mid in zip(r["mats"], n["materials"]):
                fm = ref["materials"][mi]
                tm = next(x for x in doc["materials"] if x["id"] == mid)
                def name_of(i):
                    return tex[i]["name"] if i >= 0 else None
                for k, mk in (("base", "base"), ("normal", "normal"), ("pbr", "packed")):
                    want = name_of(fm[k])
                    got = tm[mk]
                    self.assertEqual(want is None, got is None, k)
                    if want:
                        self.assertIn(want, got)
                        mine_h = head(os.path.join(out, got))
                        ref_h = head(os.path.join(f45, tex[fm[k]]["file"]))
                        self.assertEqual(mine_h, ref_h, f"{k} texture header")
                self.assertEqual(fm["color"], tm["color"])
                self.assertEqual(fm["kind"] == "cutout", tm["cutout"] > 0)
                self.assertEqual(fm["cull"] == 0, tm["twoSided"])
                if fm["pbr"] < 0:
                    self.assertEqual([fm["orm"][1], fm["orm"][2]], [tm["roughness"], tm["metal"]])
        # colliders: each box of the reference at the same place and size
        boxes = []
        for n in it["nodes"]:
            for c in n.get("colliders", []):
                if n.get("role") == "mountTrigger":
                    continue
                p, q, s = umath.decompose(world(n["name"]))
                boxes.append((n["name"], [round(x, 4) for x in p], [round(x, 4) for x in s], c))
        self.assertEqual(len(boxes), len(L["colliders"]))
        for (name, p, s, c), rc in zip(boxes, L["colliders"]):
            self.assertEqual(rc["name"], name)
            for k in range(3):
                self.assertAlmostEqual(p[k], rc["pos"][k], places=3)
                self.assertAlmostEqual(s[k], rc["scale"][k], places=3)
            self.assertEqual(c["size"], rc["size"])
        # Unity's built-in meshes as primitives (the lens glow), placed as the reference places them
        prims = [r for r in L["renderers"] if r.get("primitive")]
        mine_p = [n for n in it["nodes"] if n.get("primitive")]
        self.assertEqual([r["primitive"].lower() for r in prims], [n["primitive"] for n in mine_p])
        for r, n in zip(prims, mine_p):
            p, q, sc = umath.decompose(world(n["name"]))
            for k in range(3):
                self.assertAlmostEqual(p[k], r["pos"][k], places=4)
                self.assertAlmostEqual(abs(sc[k]), abs(r["scale"][k]), places=4)
            tm = next(x for x in doc["materials"] if x["id"] == n["materials"][0])
            self.assertEqual(tm["blend"], r["glow"]["blend"])
            want = [c * r["glow"]["tintScale"] for c in r["glow"]["tint"][:3]]
            top = max(1.0, max(want))
            for a, b in zip(tm["color"][:3], [c / top for c in want]):
                self.assertAlmostEqual(a, b, places=3)
        # the light: where the original mod puts it and what it shows when first switched on (its saved setting)
        lit = [n for n in it["nodes"] if n.get("light")]
        self.assertEqual(len(lit), 1)
        ln, rl = lit[0], L["light"]
        p, q, _ = umath.decompose(world(ln["name"]))
        for k in range(3):
            self.assertAlmostEqual(p[k], rl["pos"][k], places=4)
        on = L["settings"][L["savedSetting"]]
        lt = ln["light"]
        self.assertEqual(lt["type"], "spot")
        self.assertEqual(lt["color"], rl["color"])
        self.assertEqual(lt["range"], on["range"])
        self.assertEqual(lt["intensity"], on["intensity"][0])
        self.assertEqual(lt["spotAngle"], on["angle"][0])
        from tubekit_py.convert import inner_angle
        self.assertAlmostEqual(lt["innerAngle"], inner_angle(on["angle"][0], rl["cookieProfile"]), places=3)
        self.assertFalse(lt["shadows"])
        # the toggle the light and its parts follow: off when built, as the original mod spawns its lights
        self.assertEqual(it["toggles"], [{"name": "Light", "button": "secondary", "on": False, "whileAttached": True,
                                          "soundOn": None, "soundOff": None}])
        shown = [n["name"] for n in it["nodes"] if n.get("showWhen") == "Light"]
        self.assertEqual(shown, [L["partsNode"].split("/")[-1]])
        # mass, sensor, hold point, sounds
        self.assertEqual((it["mass"], it["drag"], it["angularDrag"]), (L["mass"], L["drag"], L["angularDrag"]))
        sensor = next(n for n in it["nodes"] if n.get("role") == "mountTrigger")
        self.assertEqual(sensor["pos"], [round(x, 5) for x in L["sensor"]["pos"]])
        self.assertEqual(sensor["scale"], L["sensor"]["scale"])
        gp = it["grab"]["points"][0]
        self.assertEqual(gp["pos"], L["poseOverride"]["pos"])
        self.assertEqual([round(x, 5) for x in gp["rot"]], [round(x, 5) for x in L["poseOverride"]["rot"]])
        names = [ref["sfx"][L["attach"]["clips"][0]]["name"], ref["sfx"][L["detach"]["clips"][0]]["name"]]
        self.assertEqual([it["sounds"]["attach"], it["sounds"]["detach"]], names)
        self.assertEqual(os.path.getsize(os.path.join(out, "sfx", names[0] + ".wav")),
                         ref["sfx"][L["attach"]["clips"][0]]["bytes"])


@unittest.skipUnless(os.environ.get("TUBEKIT_H3VR_MOD"), "set TUBEKIT_H3VR_MOD to a first-game mod (folder or zip) you may read")
class ModTest(unittest.TestCase):
    def test_scan_and_convert_a_mod(self):
        mod = os.environ["TUBEKIT_H3VR_MOD"]
        code, text = run_cli("inspect", mod)
        self.assertEqual(code, 0, text)
        self.assertIn("Layout:", text)
        d = _support.tmpdir(self)
        rp = os.path.join(d, "recipe.json")
        with open(rp, "w") as f:
            json.dump({"format": "tubekit.recipe", "version": 1, "name": "mod",
                       "sources": [{"id": "mod", "mod": os.path.abspath(mod), "own": True}],
                       "defaults": {"grab": {"copyFrom": "Laser_Nstar"}, "railSoundsFrom": "Laser_Nstar"},
                       "all": [{"source": "mod"}]}, f)
        out = os.path.join(d, "out")
        code, text = run_cli("convert", rp, "--out", out, "--quiet")
        if "no item could be converted" in text:
            self.skipTest("the mod has no item that converts now")
        self.assertEqual(code, 0, text)
        self.assertEqual(cache.verify(out, log=lambda *_: None), [])
        self.assertTrue(origin.may_ship(out)[0])


if __name__ == "__main__":
    unittest.main()
