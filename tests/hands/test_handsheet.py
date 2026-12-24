"""The hand sheet's offline tests (docs\\HAND_SHEET.md). Nothing here runs the game or Unity.

    python tests\\hands\\test_handsheet.py

- The sample sheet in tests\\hands\\vectors is made up (a hand of a few triangles, numbers of no game) and is what
  make_vectors() writes: hand.json, two .handmesh files, and one .handitem.json.
- The Python reader (python\\tubekit_py\\handsheet.py) on the vectors and on broken copies of them, each with the path of
  its mistake. A model's entry in hand.json is checked against its file.
- TubeKit's joint names, parents, fingers, and mirror rule are the same in src\\Items\\Backend\\Hands\\HandJoints.cs and
  in the Python reader.
- The JSON schemas (docs\\schemas\\tubekit.hand.v1.json and tubekit.handitem.v1.json) are valid JSON and name the
  readers' choices, and the format page's examples read.
- With TUBEKIT_RETUBED set to a RETUBED folder: the Unity package's reader (Editor\\Model\\HandSheet.cs with the shared
  JSON reader and HandJoints) and the game side's writer (src\\Testing\\Backend\\HandSheetFile.cs), compiled with
  tests\\hands\\HandSheetHarness.cs on RETUBED's .NET:
  - both readers read every vector and broken copy alike: the same values, the same mistake with the same text,
  - both check each model against its file alike,
  - what the writer writes reads in both readers alike.
"""
import copy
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
import zlib

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, "..", ".."))
VECTORS = os.path.join(HERE, "vectors")
PACKAGE = os.path.join(ROOT, "unity", "com.retubed.tubekit")
sys.path.insert(0, os.path.join(ROOT, "python"))
sys.path.insert(0, os.path.join(ROOT, "tools"))
from tubekit_py import handsheet as H  # noqa: E402

VECTOR_FILES = ["SampleCloth_Color.hand.png", "SampleGlove.handmesh", "SamplePistol.handitem.json", "SampleSkin_Color.hand.png",
                "SampleSkin_Normal.hand.png", "SampleSkin_Pbr.hand.png", "bare.handmesh", "hand.json"]
# the made-up maps: 2 x 2 pixels each, RGBA
MAPS = {"SampleSkin_Color.hand.png": [(230, 190, 165, 255)] * 4, "SampleSkin_Normal.hand.png": [(128, 128, 255, 255)] * 4,
        "SampleSkin_Pbr.hand.png": [(255, 150, 0, 255), (255, 200, 0, 255), (200, 150, 0, 255), (255, 150, 30, 255)],
        "SampleCloth_Color.hand.png": [(60, 70, 60, 255)] * 4}


def png(pixels, w=2, h=2):
    """a small RGBA PNG from pixels, row by row"""
    def chunk(kind, data):
        return struct.pack(">I", len(data)) + kind + data + struct.pack(">I", zlib.crc32(kind + data) & 0xFFFFFFFF)
    raw = b"".join(b"\x00" + bytes(c for px in pixels[y * w:(y + 1) * w] for c in px) for y in range(h))
    return (b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, 6, 0, 0, 0)) +
            chunk(b"IDAT", zlib.compress(raw, 9)) + chunk(b"IEND", b""))


# ---- the made-up vectors --------------------------------------------------------------------------------------------
def r6(x):
    return round(x, 6) + 0.0


def made_side(step, turn):
    """a made-up hand: each joint a little ahead of its parent, turned a little about x"""
    pos, rot = [], []
    for i in range(26):
        pos.append([0.0, r6(-step), -0.06] if i == 1 else [r6(0.003 * (i % 5) - 0.006), 0.0, r6(step + 0.001 * i)])
        a = turn * (i % 3)
        rot.append([r6(math.sin(a / 2)), 0.0, 0.0, r6(math.cos(a / 2))])
    return {"pos": pos, "rot": rot}


def mirror_side(s):
    return {"pos": [[r6(-p[0]), p[1], p[2]] for p in s["pos"]], "rot": [[q[0], r6(-q[1]), r6(-q[2]), q[3]] for q in s["rot"]]}


def mesh_bytes(version, hands):
    """a .handmesh file from plain values, written as they are (broken values too)"""
    out = bytearray(b"TKHM") + struct.pack("<II", version, len(hands))
    for h in hands:
        nv = len(h["positions"]) // 3
        out += struct.pack("<5I", h["side"], h.get("nv", nv), len(h["joints"]), len(h["submeshes"]), h["flags"])
        out += struct.pack(f"<{len(h['joints'])}i", *h["joints"])
        out += struct.pack(f"<{len(h['bind'])}f", *h["bind"])
        out += struct.pack(f"<{len(h['positions'])}f", *h["positions"])
        if h["flags"] & 1:
            out += struct.pack(f"<{len(h['normals'])}f", *h["normals"])
        if h["flags"] & 2:
            out += struct.pack(f"<{len(h['uvs'])}f", *h["uvs"])
        out += struct.pack(f"<{len(h['bones'])}H", *h["bones"])
        out += struct.pack(f"<{len(h['weights'])}f", *h["weights"])
        for s in h["submeshes"]:
            out += struct.pack(f"<I{len(s)}I", len(s), *s)
    return bytes(out)


def identity_binds(n, moves=()):
    b = []
    for k in range(n):
        m = [1.0 if r == c else 0.0 for r in range(4) for c in range(4)]
        for idx, val in moves:
            if idx // 16 == k:
                m[idx % 16] = val
        b += m
    return b


def bare_hand(side, flags):
    x = -1.0 if side == 0 else 1.0
    return {"side": side, "flags": flags, "joints": [1, 0, 7, -1],
            "bind": identity_binds(4, [(16 + 11, -0.04), (32 + 3, 0.01 * x), (32 + 11, -0.07)]),
            "positions": [0.0, 0.0, 0.0, 0.02 * x, 0.0, 0.0, 0.0, 0.0, 0.05, 0.02 * x, 0.0, 0.05, 0.01 * x, 0.01, 0.08],
            "normals": [0.0, 1.0, 0.0] * 5, "uvs": [0.0, 0.0, 1.0, 0.0, 0.0, 0.5, 1.0, 0.5, 0.5, 1.0],
            "bones": [0, 0, 0, 0, 0, 1, 0, 0, 1, 2, 0, 0, 2, 0, 0, 0, 2, 3, 0, 0],
            "weights": [1.0, 0, 0, 0, 0.5, 0.5, 0, 0, 0.75, 0.25, 0, 0, 1.0, 0, 0, 0, 0.5, 0.5, 0, 0],
            "submeshes": [[0, 1, 2, 1, 3, 2, 2, 3, 4]]}


def glove_hand():
    h = bare_hand(1, 1)
    h["joints"] = [1, 0, 7]
    h["bind"] = identity_binds(3, [(16 + 11, -0.04)])
    h["bones"] = [0, 0, 0, 0, 0, 1, 0, 0, 1, 2, 0, 0, 2, 0, 0, 0, 2, 1, 0, 0]
    h["submeshes"] = [[0, 1, 2], [1, 3, 2, 2, 3, 4]]
    return h


def hand_entry(h, mesh, read, materials):
    names = [None if j < 0 else H.JOINTS[j] for j in h["joints"]]
    return {"mesh": mesh, "vertices": len(h["positions"]) // 3, "triangles": sum(len(s) for s in h["submeshes"]) // 3,
            "submeshes": len(h["submeshes"]), "bones": names, "rootScale": [1, 1, 1], "jointScales": None,
            "materials": materials, "read": read}


def made_sheet():
    right = made_side(0.02, 0.1)
    skin = {"name": "SampleSkin", "shader": "Made/Up Lit", "color": [0.9, 0.75, 0.65, 1], "metallic": None, "smoothness": None,
            "texture": "sample_skin", "baseMap": "SampleSkin_Color.hand.png", "normalMap": "SampleSkin_Normal.hand.png",
            "normalScale": 1, "normalFrom": "made up, x from alpha, y from green", "packedMap": "SampleSkin_Pbr.hand.png",
            "packedChannels": ["occlusion", "roughness", "metal", None], "packedScale": [1, 1, 1, 1],
            "properties": {"color": "_BaseColor", "baseMap": "_BaseMap", "normalMap": "_BumpMap", "normalScale": "_BumpScale",
                           "packedMap": "_PbrMap", "packedScale": "_OccRoughMetal"}}
    cloth = {"name": "SampleCloth", "shader": "Made/Up Lit", "color": [0.2, 0.25, 0.2, 1], "metallic": 0,
             "smoothness": 0.1, "texture": "sample_cloth", "baseMap": "SampleCloth_Color.hand.png", "normalMap": None,
             "normalScale": None, "normalFrom": None, "packedMap": None, "packedChannels": None, "packedScale": None,
             "properties": {"color": "_Color", "metallic": "_Metallic", "smoothness": "_Glossiness", "baseMap": "_MainTex"}}
    bl, br, gr = bare_hand(0, 3), bare_hand(1, 2), glove_hand()
    left_entry = hand_entry(bl, "SampleHand", "made up", [skin])
    left_entry["rootScale"] = [1, 1, -1]
    left_entry["jointScales"] = [[1, 1, 1]] * 7 + [[1, 1, 1.25]] + [[1, 1, 1]] * 18
    return {
        "format": "tubekit.hand", "version": 1, "tubekit": "1.0.0", "retubed": "0.2.15", "game": "v000000",
        "unity": "6000.3.3f1", "written": "2026-12-16T00:00:00Z", "asked": {"gloves": ["SampleGlove"], "items": ["SamplePistol", "Nope"]},
        "skeleton": {
            "joints": [{"name": H.JOINTS[i], "game": H.GAME_JOINTS[i], "parent": H.JOINTS[H.PARENTS[i]] if H.PARENTS[i] >= 0 else None,
                        "finger": H.FINGER_NAMES[H.FINGERS[i]]} for i in range(26)],
            "rest": {"left": mirror_side(right), "right": right},
            "mirror": {"pos": [-1, 1, 1], "rot": [1, -1, -1, 1]}},
        "models": [
            {"id": "bare", "name": "the bare hand", "item": None, "bare": True, "worn": "left", "file": "bare.handmesh",
             "left": left_entry, "right": hand_entry(br, "SampleHand", "made up", [skin])},
            {"id": "SampleGlove", "name": "Sample Glove", "item": "extref://footlong.base/Item/SampleGlove", "bare": False,
             "worn": "right", "file": "SampleGlove.handmesh", "left": None,
             "right": hand_entry(gr, "SampleGloveRight", "made up", [cloth, skin])}],
        "items": [{"id": "SamplePistol", "contentId": "extref://footlong.base/SamplePistol", "name": "Sample Pistol",
                   "file": "SamplePistol.handitem.json", "grabPoints": 2, "alternates": 3}],
        "problems": ["Nope: the game has no item Nope"],
        "complete": True}, {"bare.handmesh": mesh_bytes(1, [bl, br]), "SampleGlove.handmesh": mesh_bytes(1, [gr])}


def made_item():
    main_r = made_side(0.025, 0.2)
    press_r = made_side(0.025, 0.3)
    press_l = mirror_side(press_r)
    press_l["rot"][8] = [r6(math.sin(0.4)), 0.0, 0.0, r6(math.cos(0.4))]      # the left index bends more: not a mirror
    reach_r = made_side(0.025, 0.25)
    reach_l = mirror_side(reach_r)
    reach_l["pos"][1] = [-0.004, -0.025, -0.06]                               # the left wrist sits elsewhere: fingers only
    settings = {"shape": "Point", "length": 0, "allowFlip": False, "flipAxis": "Y", "allowSliding": False, "rotationRounding": 0,
                "boxSize": [0, 0, 0], "boxMargin": 0, "hands": "both", "poseMatching": "Wrist", "holdPoseInfluence": 1,
                "controllerReference": "Center", "controllerOffsetLeft": {"pos": [0, 0, 0], "rot": [0, 0, 0, 1]},
                "controllerOffsetRight": None, "twoHanded": False, "advancedEaseIn": False, "rotationWeighting": True,
                "grabDistanceMul": 1, "useGrabVolume": False, "grabVolumeFilter": "Contextual", "isolateInteraction": False}
    blend = {"enabled": True, "hands": "both", "type": "Custom", "inputKey": "Primary", "value": 0, "influence": 1,
             "smoothing": 0, "holdPoseInfluence": 0, "holdPoseSmoothing": 0}
    return {
        "format": "tubekit.handitem", "version": 1, "id": "SamplePistol", "contentId": "extref://footlong.base/SamplePistol",
        "name": "Sample Pistol", "tubekit": "1.0.0", "retubed": "0.2.15", "game": "v000000", "unity": "6000.3.3f1",
        "written": "2026-12-16T00:00:00Z",
        "grabPoints": [
            {"name": "_MainGrip", "path": "_MainGrip", "pos": [0, -0.02, -0.03], "rot": [0.130526, 0, 0, 0.991445],
             "scale": [1, 1, 1], "active": True, "enabled": True, "mainGrip": True, "settings": settings,
             "main": {"asset": "Sample_MainGrip", "left": mirror_side(main_r), "right": main_r},
             "alternates": [
                 {"blend": dict(blend, id="TRIGGER_TOUCH", mask=["index"]), "subpose": False, "subposes": [],
                  "shape": {"asset": "Sample_TriggerTouch", "left": reach_l, "right": reach_r}},
                 {"blend": dict(blend, id="TRIGGER_PRESS", smoothing=0.02, mask=["index"]), "subpose": False, "subposes": [0],
                  "shape": {"asset": "Sample_TriggerPress", "left": press_l, "right": press_r}},
                 {"blend": dict(blend, id="MAGRELEASE_TOUCH", hands="right", holdPoseInfluence=1, holdPoseSmoothing=0.03, mask=None),
                  "subpose": True, "subposes": [], "shape": None}],
             # its place from an attachment's attach point, made up (the second grab point has none: a sheet before it)
             "attach": {"pos": [0, -0.01, 0.02], "rot": [0, 0.173648, 0.984808, 0]}},
            {"name": "_SlideGrip", "path": "Slide/_SlideGrip", "pos": [0, 0.03, -0.05], "active": False, "mainGrip": False,
             "settings": None, "main": {"asset": "Sample_Slide", "left": None, "right": made_side(0.02, 0.15)}, "alternates": [],
             # a magazine's palming on this grab point, made up: where a second magazine goes when the hand holds it
             "palm": {"frame": {"pos": [0, -0.05, 0], "rot": [0, 0, 0, 1]},
                      "reference": {"left": {"pos": [0.03, -0.02, 0.01], "rot": [0, 0, 0.130526, 0.991445]},
                                    "right": {"pos": [-0.03, -0.02, 0.01], "rot": [0, 0, -0.130526, 0.991445]}},
                      "secondary": {"left": {"pos": [0, 0.01, 0], "rot": [0, 0, 0, 1]},
                                    "right": {"pos": [0, 0.01, 0], "rot": [0, 0.087156, 0, 0.996195]}}}}],
        "problems": []}


def _euler(x, y, z):
    """Unity's Quaternion.Euler: z, then x, then y, in degrees"""
    def ax(a, i):
        h = math.radians(a) / 2
        q = [0.0, 0.0, 0.0, math.cos(h)]
        q[i] = math.sin(h)
        return q
    return H._qmul(ax(y, 1), H._qmul(ax(x, 0), ax(z, 2)))


def make_vectors(folder):
    """writes the made-up vectors into the folder"""
    os.makedirs(folder, exist_ok=True)
    sheet, meshes = made_sheet()
    with open(os.path.join(folder, "hand.json"), "w", encoding="utf-8", newline="\n") as f:
        json.dump(sheet, f, indent=1)
        f.write("\n")
    with open(os.path.join(folder, "SamplePistol.handitem.json"), "w", encoding="utf-8", newline="\n") as f:
        json.dump(made_item(), f, indent=1)
        f.write("\n")
    for name, data in meshes.items():
        with open(os.path.join(folder, name), "wb") as f:
            f.write(data)
    for name, pixels in MAPS.items():
        with open(os.path.join(folder, name), "wb") as f:
            f.write(png(pixels))


def load(name):
    with open(os.path.join(VECTORS, name), encoding="utf-8") as f:
        return json.load(f)


def mesh_spec(name):
    """the plain values of a vector's mesh hands, for broken copies"""
    if name == "bare.handmesh":
        return [bare_hand(0, 3), bare_hand(1, 2)]
    return [glove_hand()]


# ---- the digests: the same text as HandSheetHarness.cs's ----------------------------------------------------------
def f32(x):
    return struct.unpack("<f", struct.pack("<f", x))[0]


def d(x):
    if x is None:
        return "null"
    v = round(x, 5)
    return "0" if v == 0 else ("%.5f" % v).rstrip("0").rstrip(".")


def n(x):
    return d(f32(x))


def v(a):
    return "(" + " ".join(n(x) for x in a) + ")"


def t(s):
    return "-" if s is None else s


def b(x):
    return "1" if x else "0"


def side(s):
    return "-" if s is None else " ".join(v(s["pos"][i]) + v(s["rot"][i]) for i in range(26))


def shape(s):
    return "-" if s is None else t(s["asset"]) + " " + side(s["left"]) + " / " + side(s["right"])


def canon(x):
    if x is None:
        return "null"
    if isinstance(x, bool):
        return b(x)
    if isinstance(x, (int, float)):
        return d(float(x))
    if isinstance(x, str):
        return x
    if isinstance(x, list):
        return "[" + " ".join(canon(y) for y in x) + "]"
    return "{" + " ".join(f"{k}={canon(y)}" for k, y in x.items()) + "}"


def digest_sheet(s):
    out = [f"sheet {s['version']} {s['minReader']} {t(s['tubekit'])} {t(s['retubed'])} {t(s['game'])} {t(s['unity'])} {t(s['written'])}"]
    out += [f"joint {j['name']} {t(j['game'])} {t(j['parent'])} {j['finger']}" for j in s["skeleton"]["joints"]]
    out.append("rest left " + side(s["skeleton"]["rest"]["left"]))
    out.append("rest right " + side(s["skeleton"]["rest"]["right"]))
    m = s["skeleton"]["mirror"]
    out.append("mirror " + " ".join(str(x) for x in m["pos"]) + " " + " ".join(str(x) for x in m["rot"]))
    for mo in s["models"]:
        out.append(f"model {mo['id']} {t(mo['name'])} {t(mo['item'])} {b(mo['bare'])} {t(mo['worn'])} {mo['file']}")
        for h in (mo["left"], mo["right"]):
            if h is None:
                out.append("hand -")
                continue
            out.append(f"hand {t(h['mesh'])} {h['vertices']} {h['triangles']} {h['submeshes']} [{' '.join(t(x) for x in h['bones'])}] "
                       f"{v(h['rootScale'])} " + ("-" if h["jointScales"] is None else " ".join(v(x) for x in h["jointScales"])) +
                       " " + t(h["read"]))
            out += [f"material {t(x['name'])} {t(x['shader'])} {'-' if x['color'] is None else v(x['color'])} {d(x['metallic'])} "
                    f"{d(x['smoothness'])} {t(x['texture'])} {t(x['baseMap'])} {t(x['normalMap'])} {d(x['normalScale'])} "
                    f"{t(x['normalFrom'])} {t(x['packedMap'])} "
                    + ("-" if x["packedChannels"] is None else "[" + " ".join(t(c) for c in x["packedChannels"]) + "]") + " "
                    + ("-" if x["packedScale"] is None else v(x["packedScale"])) + " {"
                    + " ".join(f"{k}={y}" for k, y in x["properties"].items()) + "}" for x in h["materials"]]
    out += [f"item {i['id']} {t(i['contentId'])} {i['name']} {i['file']} {i['grabPoints']} {i['alternates']}" for i in s["items"]]
    out += ["problem " + p for p in s["problems"]]
    return out


def digest_item(s):
    out = [f"item {s['version']} {s['minReader']} {s['id']} {s['contentId']} {s['name']} {t(s['tubekit'])} {t(s['retubed'])} "
           f"{t(s['game'])} {t(s['unity'])} {t(s['written'])}"]
    for g in s["grabPoints"]:
        out.append(f"grab {g['path']}|{g['name']} {v(g['pos'])} {v(g['rot'])} {v(g['scale'])} {b(g['active'])}{b(g['enabled'])}{b(g['mainGrip'])}")
        out.append("settings " + ("-" if g["settings"] is None else canon(g["settings"])))
        out.append("main " + shape(g["main"]))
        for a in g["alternates"]:
            bl = a["blend"]
            out.append("blend " + ("-" if bl is None else
                                   f"{bl['id']}|{b(bl['enabled'])} {bl['hands']} {t(bl['type'])} {t(bl['inputKey'])} {d(bl['value'])} "
                                   f"{d(bl['influence'])} {d(bl['smoothing'])} {d(bl['holdPoseInfluence'])} {d(bl['holdPoseSmoothing'])} "
                                   + ("-" if bl["mask"] is None else "[" + " ".join(bl["mask"]) + "]")))
            out.append(f"alternate {b(a['subpose'])} [{' '.join(str(k) for k in a['subposes'])}] " + shape(a["shape"]))
        pm = g["palm"]
        out.append("palm " + ("-" if pm is None else " ".join(
            v(x["pos"]) + " " + v(x["rot"]) for x in (pm["frame"], pm["reference"]["left"], pm["reference"]["right"],
                                                      pm["secondary"]["left"], pm["secondary"]["right"]))))
        at = g["attach"]
        out.append("attach " + ("?" if not g["attachKnown"] else "-" if at is None else v(at["pos"]) + " " + v(at["rot"])))
    out += ["problem " + p for p in s["problems"]]
    return out


def digest_mesh(m):
    out = ["mesh " + str(m["version"])]
    for h in (m["left"], m["right"]):
        if h is None:
            out.append("hand -")
            continue
        out.append(f"hand {h['side']} {h['vertices']} {h['bones']} {h['flags']} [{' '.join(str(j) for j in h['joints'])}]")
        out.append("bind " + " ".join(n(x) for x in h["bindPoses"]))
        out.append("positions " + " ".join(n(x) for x in h["positions"]))
        out.append("normals " + ("-" if h["normals"] is None else " ".join(n(x) for x in h["normals"])))
        out.append("uvs " + ("-" if h["uvs"] is None else " ".join(n(x) for x in h["uvs"])))
        out.append("bones " + " ".join(str(x) for x in h["boneIndices"]))
        out.append("weights " + " ".join(n(x) for x in h["weights"]))
        out += ["submesh " + " ".join(str(i) for i in s) for s in h["submeshes"]]
    return out


def read_any(path):
    """(result, digest or []) of a file by its kind"""
    low = path.lower()
    if low.endswith(H.MESH_SUFFIX):
        r = H.read_mesh_file(path)
        return r, digest_mesh(r["mesh"]) if r["mesh"] else []
    if low.endswith(H.ITEM_SUFFIX):
        r = H.read_item_file(path)
        return r, digest_item(r["item"]) if r["item"] else []
    r = H.read_file(path)
    return r, digest_sheet(r["sheet"]) if r["sheet"] else []


# ---- broken copies: (name, base file, change, the mistake's path) ---------------------------------------------------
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


SK, MO, IT, GP = ["skeleton"], ["models"], ["items"], ["grabPoints"]
SHEET_BROKEN = [
    ("not_object", lambda doc: doc.clear() or doc.update({"x": 1}), "format"),
    ("format", _set(["format"], "tubekit.template"), "format"),
    ("version_zero", _set(["version"], 0), "version"),
    ("min_reader", _set(["minReader"], 2), "minReader"),
    ("not_complete", _set(["complete"], False), "complete"),
    ("no_complete", _drop(["complete"]), "complete"),
    ("game_number", _set(["game"], 5), "game"),
    ("no_skeleton", _drop(["skeleton"]), "skeleton"),
    ("joints_25", lambda doc: doc["skeleton"]["joints"].pop(), "skeleton.joints"),
    ("joint_list", _set(SK + ["joints", 3], []), "skeleton.joints[3]"),
    ("joint_name", _set(SK + ["joints", 2, "name"], "Thumb1"), "skeleton.joints[2].name"),
    ("joint_parent", _set(SK + ["joints", 7, "parent"], "wrist"), "skeleton.joints[7].parent"),
    ("wrist_parent", _set(SK + ["joints", 1, "parent"], "palm"), "skeleton.joints[1].parent"),
    ("joint_finger", _set(SK + ["joints", 21, "finger"], "pinky"), "skeleton.joints[21].finger"),
    ("joint_game", _set(SK + ["joints", 0, "game"], 1), "skeleton.joints[0].game"),
    ("rest", _set(SK + ["rest"], []), "skeleton.rest"),
    ("rest_left", _drop(SK + ["rest", "left"]), "skeleton.rest.left"),
    ("rest_pos", lambda doc: doc["skeleton"]["rest"]["right"]["pos"].pop(), "skeleton.rest.right.pos"),
    ("rest_rot", _set(SK + ["rest", "left", "rot", 4], [0, 0, 0, 2]), "skeleton.rest.left.rot"),
    ("mirror", _drop(SK + ["mirror"]), "skeleton.mirror"),
    ("mirror_pos", _set(SK + ["mirror", "pos"], [-1, 1, 0]), "skeleton.mirror.pos"),
    ("mirror_rot", _set(SK + ["mirror", "rot"], [1, 1, 1]), "skeleton.mirror.rot"),
    ("models", _set(MO, {}), "models"),
    ("model_list", _set(MO + [0], 1), "models[0]"),
    ("model_id", _set(MO + [1, "id"], ""), "models[1].id"),
    ("model_id_twice", _set(MO + [1, "id"], "bare"), "models[1].id"),
    ("model_bare", _set(MO + [0, "bare"], "yes"), "models[0].bare"),
    ("model_worn", _set(MO + [0, "worn"], "neither"), "models[0].worn"),
    ("model_file", _set(MO + [0, "file"], "bare.json"), "models[0].file"),
    ("model_file_path", _set(MO + [0, "file"], "sub/bare.handmesh"), "models[0].file"),
    ("model_no_hands", _set(MO + [1, "right"], None), "models[1]"),
    ("hand_list", _set(MO + [0, "left"], []), "models[0].left"),
    ("hand_vertices", _set(MO + [0, "left", "vertices"], 0), "models[0].left.vertices"),
    ("hand_triangles", _set(MO + [0, "right", "triangles"], -1), "models[0].right.triangles"),
    ("hand_submeshes", _drop(MO + [0, "right", "submeshes"]), "models[0].right.submeshes"),
    ("hand_bones_unknown", _set(MO + [0, "left", "bones", 0], "pinky1"), "models[0].left.bones"),
    ("hand_bones_twice", _set(MO + [0, "left", "bones"], ["wrist", "wrist"]), "models[0].left.bones"),
    ("hand_bones_empty", _set(MO + [1, "right", "bones"], []), "models[1].right.bones"),
    ("hand_root_scale", _set(MO + [0, "left", "rootScale"], [1, 1]), "models[0].left.rootScale"),
    ("hand_joint_scales", _set(MO + [0, "left", "jointScales"], [[1, 1, 1]]), "models[0].left.jointScales"),
    ("materials", _set(MO + [0, "left", "materials"], {}), "models[0].left.materials"),
    ("material_list", _set(MO + [1, "right", "materials", 1], "x"), "models[1].right.materials[1]"),
    ("material_color", _set(MO + [0, "left", "materials", 0, "color"], [1, 1, 1]), "models[0].left.materials[0].color"),
    ("material_metallic", _set(MO + [0, "left", "materials", 0, "metallic"], "high"), "models[0].left.materials[0].metallic"),
    ("material_base_map", _set(MO + [0, "left", "materials", 0, "baseMap"], "skin.png"), "models[0].left.materials[0].baseMap"),
    ("material_normal_map", _set(MO + [0, "left", "materials", 0, "normalMap"], "sub/x.hand.png"), "models[0].left.materials[0].normalMap"),
    ("material_normal_scale", _set(MO + [0, "left", "materials", 0, "normalScale"], "1"), "models[0].left.materials[0].normalScale"),
    ("material_normal_from", _set(MO + [0, "left", "materials", 0, "normalFrom"], 2), "models[0].left.materials[0].normalFrom"),
    ("material_packed_map", _set(MO + [1, "right", "materials", 0, "packedMap"], 3), "models[1].right.materials[0].packedMap"),
    ("material_channels", _set(MO + [0, "left", "materials", 0, "packedChannels"], ["gloss", None, None, None]), "models[0].left.materials[0].packedChannels"),
    ("material_channels_3", _set(MO + [0, "left", "materials", 0, "packedChannels"], ["metal", None, None]), "models[0].left.materials[0].packedChannels"),
    ("material_packed_scale", _set(MO + [0, "left", "materials", 0, "packedScale"], [1]), "models[0].left.materials[0].packedScale"),
    ("material_properties", _set(MO + [0, "left", "materials", 0, "properties"], {"color": 1}), "models[0].left.materials[0].properties"),
    ("material_properties_list", _set(MO + [0, "left", "materials", 0, "properties"], []), "models[0].left.materials[0].properties"),
    ("hand_read", _set(MO + [0, "left", "read"], 1), "models[0].left.read"),
    ("items", _set(IT, "x"), "items"),
    ("item_id", _set(IT + [0, "id"], 3), "items[0].id"),
    ("item_file", _set(IT + [0, "file"], "SamplePistol.json"), "items[0].file"),
    ("item_grab_points", _set(IT + [0, "grabPoints"], 1.5), "items[0].grabPoints"),
    ("problems", _set(["problems"], [1]), "problems"),
]

G0 = GP + [0]
A0 = G0 + ["alternates", 0]
ITEM_BROKEN = [
    ("format", _set(["format"], "tubekit.hand"), "format"),
    ("version_text", _set(["version"], "1"), "version"),
    ("min_reader", _set(["minReader"], 3), "minReader"),
    ("no_id", _drop(["id"]), "id"),
    ("content_id", _set(["contentId"], ""), "contentId"),
    ("name", _set(["name"], 5), "name"),
    ("grab_points", _set(GP, {}), "grabPoints"),
    ("grab_list", _set(GP + [1], 1), "grabPoints[1]"),
    ("grab_name", _drop(G0 + ["name"]), "grabPoints[0].name"),
    ("grab_path", _set(G0 + ["path"], 3), "grabPoints[0].path"),
    ("grab_path_twice", _set(GP + [1, "path"], "_MainGrip"), "grabPoints[1].path"),
    ("grab_pos", _set(G0 + ["pos"], [0, 0]), "grabPoints[0].pos"),
    ("grab_rot", _set(G0 + ["rot"], [0, 0, 1, 1]), "grabPoints[0].rot"),
    ("grab_scale", _set(G0 + ["scale"], [1, True, 1]), "grabPoints[0].scale"),
    ("grab_main_grip", _set(G0 + ["mainGrip"], "yes"), "grabPoints[0].mainGrip"),
    ("settings", _set(G0 + ["settings"], []), "grabPoints[0].settings"),
    ("main", _set(G0 + ["main"], []), "grabPoints[0].main"),
    ("main_asset", _set(G0 + ["main", "asset"], 1), "grabPoints[0].main.asset"),
    ("main_left", _set(G0 + ["main", "left"], {}), "grabPoints[0].main.left.pos"),
    ("main_right_rot", _set(G0 + ["main", "right", "rot", 25], [1, 1, 1, 1]), "grabPoints[0].main.right.rot"),
    ("main_side_list", _set(GP + [1, "main", "right"], []), "grabPoints[1].main.right"),
    ("alternates", _set(G0 + ["alternates"], {}), "grabPoints[0].alternates"),
    ("alternate_list", _set(A0[:-1] + [1], 1), "grabPoints[0].alternates[1]"),
    ("blend", _set(A0 + ["blend"], []), "grabPoints[0].alternates[0].blend"),
    ("blend_id", _drop(A0 + ["blend", "id"]), "grabPoints[0].alternates[0].blend.id"),
    ("blend_enabled", _set(A0 + ["blend", "enabled"], 1), "grabPoints[0].alternates[0].blend.enabled"),
    ("blend_hands", _set(A0 + ["blend", "hands"], "all"), "grabPoints[0].alternates[0].blend.hands"),
    ("blend_type", _set(A0 + ["blend", "type"], 2), "grabPoints[0].alternates[0].blend.type"),
    ("blend_value", _set(A0 + ["blend", "value"], "1"), "grabPoints[0].alternates[0].blend.value"),
    ("blend_smoothing", _set(A0 + ["blend", "holdPoseSmoothing"], False), "grabPoints[0].alternates[0].blend.holdPoseSmoothing"),
    ("blend_mask", _set(A0 + ["blend", "mask"], ["pinky"]), "grabPoints[0].alternates[0].blend.mask"),
    ("blend_mask_twice", _set(A0 + ["blend", "mask"], ["index", "index"]), "grabPoints[0].alternates[0].blend.mask"),
    ("subpose", _set(A0 + ["subpose"], "no"), "grabPoints[0].alternates[0].subpose"),
    ("subposes_range", _set(A0 + ["subposes"], [5]), "grabPoints[0].alternates[0].subposes"),
    ("subposes_self", _set(G0 + ["alternates", 1, "subposes"], [1]), "grabPoints[0].alternates[1].subposes"),
    ("subposes_list", _set(A0 + ["subposes"], 1), "grabPoints[0].alternates[0].subposes"),
    ("shape", _set(A0 + ["shape"], "x"), "grabPoints[0].alternates[0].shape"),
    ("palm", _set(GP + [1, "palm"], []), "grabPoints[1].palm"),
    ("palm_frame", _drop(GP + [1, "palm", "frame"]), "grabPoints[1].palm.frame"),
    ("palm_frame_rot", _set(GP + [1, "palm", "frame", "rot"], [0, 0, 0, 2]), "grabPoints[1].palm.frame.rot"),
    ("palm_reference", _set(GP + [1, "palm", "reference"], None), "grabPoints[1].palm.reference"),
    ("palm_secondary_left", _drop(GP + [1, "palm", "secondary", "left"]), "grabPoints[1].palm.secondary.left"),
    ("palm_secondary_pos", _set(GP + [1, "palm", "secondary", "right", "pos"], [0, 0]), "grabPoints[1].palm.secondary.right.pos"),
    ("attach", _set(GP + [0, "attach"], []), "grabPoints[0].attach"),
    ("attach_rot", _set(GP + [0, "attach", "rot"], [0, 0, 0, 2]), "grabPoints[0].attach.rot"),
    ("attach_pos", _drop(GP + [0, "attach", "pos"]), "grabPoints[0].attach.pos"),
    ("problems", _set(["problems"], "x"), "problems"),
]

# text as it is: what a strict reader refuses as JSON (both readers say "json"), and JSON that is not an object
RAW = [
    ("dup_key", '{"format": "tubekit.hand", "format": "tubekit.hand"}', "json"),
    ("trailing_comma", '{"format": "tubekit.hand",}', "json"),
    ("nan", '{"version": NaN}', "json"),
    ("cut", '{"format": "tubekit.ha', "json"),
    ("top_list", '[1]', "top"),
]

# changes that still read: fields a reader does not know, and every default
SHEET_OK = [
    ("unknown_fields", lambda doc: doc.update({"later": {"x": 1}, "asked": "anything"})),
    ("whole_float", _set(["version"], 1.0)),
    ("no_header", lambda doc: [doc.pop(k, None) for k in ("tubekit", "retubed", "game", "unity", "written", "asked")]),
    ("bare_lists", lambda doc: doc.update({"models": None, "items": None, "problems": None})),
    ("wrist_parent_missing", _drop(SK + ["joints", 1, "parent"])),
    ("hand_defaults", lambda doc: [doc["models"][0]["left"].pop(k) for k in ("mesh", "rootScale", "jointScales", "materials", "read")]),
    ("material_defaults", lambda doc: [doc["models"][0]["right"]["materials"][0].pop(k) for k in
                                       ("baseMap", "normalMap", "normalScale", "normalFrom", "packedMap", "packedChannels",
                                        "packedScale", "properties")]),
]
ITEM_OK = [
    ("unknown_fields", lambda doc: doc["grabPoints"][0]["settings"].update({"later": [1, "a", None]})),
    ("defaults", lambda doc: [doc["grabPoints"][1].pop(k) for k in ("pos", "active", "mainGrip", "settings", "main", "alternates")]),
    ("blend_defaults", lambda doc: [doc["grabPoints"][0]["alternates"][0]["blend"].pop(k)
                                    for k in ("enabled", "hands", "type", "inputKey", "value", "influence", "mask")]),
    ("empty_blend_id", _set(A0 + ["blend", "id"], "")),
    ("palm_null", _set(GP + [1, "palm"], None)),
    ("attach_null", _set(GP + [0, "attach"], None)),
]


def mesh_broken():
    """(name, bytes, the mistake's path) of broken mesh files"""
    good = mesh_bytes(1, mesh_spec("bare.handmesh"))
    out = [("too_short", b"TKHM\x01\x00", "header"), ("magic", b"XXXX" + good[4:], "header"),
           ("version_zero", good[:4] + struct.pack("<I", 0) + good[8:], "header"),
           ("version_two", good[:4] + struct.pack("<I", 2) + good[8:], "header"),
           ("three_hands", good[:8] + struct.pack("<I", 3) + good[12:], "header"),
           ("cut_head", good[:30], "hands[0]"), ("cut_positions", good[:12 + 20 + 16 + 256 + 8], "hands[0].positions"),
           ("trailing", good + b"\x00", "file")]

    def changed(name, path, **kw):
        spec = mesh_spec("bare.handmesh")
        which = kw.pop("hand", 0)
        spec[which].update(kw)
        out.append((name, mesh_bytes(1, spec), path))

    changed("side", "hands[0].side", side=2)
    changed("same_side", "hands[1].side", hand=1, side=0)
    changed("vertices", "hands[0].vertices", nv=0, positions=[])
    spec = mesh_spec("bare.handmesh")
    many = list(range(300))
    changed("bones", "hands[0].bones", joints=many)
    changed("submeshes", "hands[0].submeshes", submeshes=[])
    changed("flags", "hands[0].flags", flags=7)
    changed("joint_range", "hands[0].joints", joints=[1, 0, 26, -1])
    changed("joint_twice", "hands[1].joints", hand=1, joints=[1, 0, 1, -1])
    bind = identity_binds(4)
    bind[5] = float("nan")
    changed("bind", "hands[0].bindPoses", bind=bind)
    pos = list(spec[0]["positions"])
    pos[4] = float("inf")
    changed("positions", "hands[0].positions", positions=pos)
    nor = [0.0, 1.0, 0.0] * 5
    nor[0] = float("nan")
    changed("normals", "hands[0].normals", normals=nor)
    bones = list(spec[1]["bones"])
    bones[3] = 4
    changed("bone_index", "hands[1].boneIndices", hand=1, bones=bones)
    w = list(spec[0]["weights"])
    w[0] = 1.5
    changed("weight", "hands[0].weights", weights=w)
    changed("index_count", "hands[0].submeshes[0]", submeshes=[[0, 1]])
    changed("index_range", "hands[1].submeshes[0]", hand=1, submeshes=[[0, 1, 5]])
    del spec
    # a submesh that claims more indices than the file holds
    bad = bytearray(good)
    last = len(bad) - 4 * 9 - 4
    bad[last:last + 4] = struct.pack("<I", 999)
    out.append(("index_cut", bytes(bad), "hands[1].submeshes[0]"))
    return out


def broken_cases(tmp):
    """the broken copies written into tmp -> [(file, the mistake's path)]"""
    out = []
    for cases, base in ((SHEET_BROKEN, "hand.json"), (ITEM_BROKEN, "SamplePistol.handitem.json")):
        for name, change, path in cases:
            doc = copy.deepcopy(load(base))
            change(doc)
            p = os.path.join(tmp, ("broken_" + name + "_" + base) if base != "hand.json" else os.path.join("sheet_" + name, "hand.json"))
            os.makedirs(os.path.dirname(p), exist_ok=True)
            with open(p, "w", encoding="utf-8") as f:
                json.dump(doc, f)
            out.append((p, path))
    for name, text, path in RAW:
        for kind in ("hand.json", "raw.handitem.json"):
            p = os.path.join(tmp, "raw_" + name, kind)
            os.makedirs(os.path.dirname(p), exist_ok=True)
            with open(p, "w", encoding="utf-8") as f:
                f.write(text)
            out.append((p, path))
    for name, data, path in mesh_broken():
        p = os.path.join(tmp, "mesh_" + name + H.MESH_SUFFIX)
        with open(p, "wb") as f:
            f.write(data)
        out.append((p, path))
    return out


def ok_cases(tmp):
    out = [os.path.join(VECTORS, f) for f in VECTOR_FILES if not f.endswith(".png")]
    for cases, base in ((SHEET_OK, "hand.json"), (ITEM_OK, "SamplePistol.handitem.json")):
        for name, change in cases:
            doc = copy.deepcopy(load(base))
            change(doc)
            p = os.path.join(tmp, "ok_" + name, base)
            os.makedirs(os.path.dirname(p), exist_ok=True)
            with open(p, "w", encoding="utf-8") as f:
                json.dump(doc, f)
            out.append(p)
    return out


# changes to hand.json that still read but no longer match the mesh files: (name, change, the mistake's path)
MISMATCH = [
    ("vertices", _set(MO + [0, "left", "vertices"], 4), "models[0].left.vertices"),
    ("triangles", _set(MO + [0, "right", "triangles"], 2), "models[0].right.triangles"),
    ("submeshes", _set(MO + [1, "right", "submeshes"], 1), "models[1].right.submeshes"),
    ("bones", _set(MO + [1, "right", "bones"], ["wrist", "palm", "index3"]), "models[1].right.bones"),
    ("bone_null", _set(MO + [0, "right", "bones", 3], "ring1"), "models[0].right.bones"),
    ("no_left", lambda doc: doc["models"][1].update({"left": copy.deepcopy(doc["models"][0]["left"])}), "models[1].left"),
]


def mismatch_cases(tmp):
    out = []
    for name, change, path in MISMATCH:
        doc = copy.deepcopy(load("hand.json"))
        change(doc)
        folder = os.path.join(tmp, "mismatch_" + name)
        os.makedirs(folder, exist_ok=True)
        with open(os.path.join(folder, "hand.json"), "w", encoding="utf-8") as f:
            json.dump(doc, f)
        for m in ("bare.handmesh", "SampleGlove.handmesh"):
            shutil.copy(os.path.join(VECTORS, m), folder)
        out.append((os.path.join(folder, "hand.json"), path))
    return out


def py_check(hand_json):
    """[(model id, error, errorPath)] as HandSheetHarness check prints them"""
    r = H.read_file(hand_json)
    if r["error"]:
        return [(None, r["error"], r["errorPath"])]
    out = []
    for i, m in enumerate(r["sheet"]["models"]):
        mr = H.read_mesh_file(os.path.join(os.path.dirname(hand_json), m["file"]))
        if mr["error"]:
            out.append((m["id"], mr["error"], mr["errorPath"]))
            continue
        c = H.check_model(r["sheet"], i, mr["mesh"])
        out.append((m["id"], c["error"] if c else None, c["errorPath"] if c else None))
    return out


class Vectors(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.mkdtemp(prefix="tk_hands_")
        self.addCleanup(shutil.rmtree, self.tmp, True)

    def test_vectors_are_current(self):
        self.assertEqual(sorted(os.listdir(VECTORS)), VECTOR_FILES)
        make_vectors(self.tmp)
        for name in VECTOR_FILES:
            with self.subTest(name), open(os.path.join(self.tmp, name), "rb") as a, open(os.path.join(VECTORS, name), "rb") as b_:
                self.assertEqual(a.read(), b_.read(), "the vectors are not what make_vectors() writes: run "
                                 "python tests\\hands\\test_handsheet.py --write-vectors")

    def test_joints_match_the_csharp_names(self):
        with open(os.path.join(ROOT, "src", "Items", "Backend", "Hands", "HandJoints.cs"), encoding="utf-8") as f:
            src = f.read()

        def strings(name):
            body = re.search(name + r"\s*=\s*\{(.*?)\};", src, re.S).group(1)
            return re.findall(r'"([^"]*)"', body)

        def ints(name):
            body = re.search(name + r"\s*=\s*\{(.*?)\};", src, re.S).group(1)
            return [int(x) for x in re.findall(r"-?\d+(?=f?\b)", body)]
        self.assertEqual(strings(r"Names"), H.JOINTS)
        self.assertEqual(strings(r"GameNames"), H.GAME_JOINTS)
        self.assertEqual(strings(r"FingerNames"), H.FINGER_NAMES)
        self.assertEqual(ints(r"int\[\] Parents"), H.PARENTS)
        self.assertEqual(ints(r"int\[\] Fingers"), H.FINGERS)
        self.assertEqual(ints(r"MirrorPosition"), H.MIRROR_POS)
        self.assertEqual(ints(r"MirrorRotation"), H.MIRROR_ROT)


class PythonReader(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.mkdtemp(prefix="tk_hands_")
        self.addCleanup(shutil.rmtree, self.tmp, True)

    def test_vectors(self):
        r = H.read_file(os.path.join(VECTORS, "hand.json"))
        self.assertIsNone(r["error"], r["error"])
        s = r["sheet"]
        self.assertEqual([j["name"] for j in s["skeleton"]["joints"]][:6], ["palm", "wrist", "thumb1", "thumb2", "thumb3", "thumb4"])
        self.assertEqual(s["skeleton"]["joints"][1]["parent"], None)
        self.assertEqual(s["skeleton"]["joints"][25], {"name": "little5", "game": "LittleTip", "parent": "little4", "finger": "little"})
        gap = H.mirror_gap(s["skeleton"]["rest"]["left"], s["skeleton"]["rest"]["right"])
        self.assertTrue(gap[0] < 1e-9 and gap[1] < 0.01, gap)
        self.assertEqual([m["id"] for m in s["models"]], ["bare", "SampleGlove"])
        self.assertEqual(s["models"][0]["left"]["bones"], ["wrist", "palm", "index2", None])
        self.assertEqual(s["models"][1]["left"], None)
        self.assertEqual(s["models"][0]["right"]["jointScales"], None)
        for i in range(len(s["models"])):
            with self.subTest(s["models"][i]["id"]):
                m = H.read_mesh_file(os.path.join(VECTORS, s["models"][i]["file"]))
                self.assertIsNone(m["error"], m["error"])
                self.assertIsNone(H.check_model(s, i, m["mesh"]))
        bare = H.read_mesh_file(os.path.join(VECTORS, "bare.handmesh"))["mesh"]
        self.assertEqual((bare["left"]["flags"], bare["right"]["flags"], bare["right"]["normals"]), (3, 2, None))
        self.assertEqual(bare["left"]["bindPoses"][16 + 11], f32(-0.04))
        glove = H.read_mesh_file(os.path.join(VECTORS, "SampleGlove.handmesh"))["mesh"]
        self.assertEqual((glove["left"], glove["right"]["submeshes"]), (None, [[0, 1, 2], [1, 3, 2, 2, 3, 4]]))

        it = H.read_item_file(os.path.join(VECTORS, "SamplePistol.handitem.json"))
        self.assertIsNone(it["error"], it["error"])
        g = it["item"]["grabPoints"]
        self.assertEqual([x["path"] for x in g], ["_MainGrip", "Slide/_SlideGrip"])
        self.assertEqual([H.mirrored(g[0]["main"])] + [H.mirrored(a["shape"]) for a in g[0]["alternates"]], ["yes", "fingers", "no", None])
        self.assertEqual(H.mirrored(g[1]["main"]), None)
        self.assertEqual(g[0]["alternates"][1]["subposes"], [0])
        self.assertEqual(g[0]["alternates"][2]["blend"]["mask"], None)
        self.assertEqual(g[1]["scale"], [1, 1, 1])
        self.assertEqual((g[1]["active"], g[1]["enabled"]), (False, True))

    def test_broken(self):
        for p, path in broken_cases(self.tmp):
            with self.subTest(os.path.relpath(p, self.tmp)):
                r, _ = read_any(p)
                self.assertEqual(r["errorPath"], path, r["error"])
                head = "not valid JSON" if path == "json" else path + ": "
                self.assertTrue(r["error"].startswith(head) and r["error"].endswith("."), r["error"])

    def test_still_ok(self):
        for p in ok_cases(self.tmp):
            with self.subTest(os.path.relpath(p, self.tmp)):
                self.assertIsNone(read_any(p)[0]["error"])

    def test_mismatch(self):
        for p, path in mismatch_cases(self.tmp):
            with self.subTest(path):
                got = [x for x in py_check(p) if x[1]]
                self.assertEqual([x[2] for x in got], [path], got)

    def test_mirror(self):
        pos, rot = H.mirror_place([0.01, 0.02, 0.03], [0.1, 0.2, 0.3, 0.927])
        self.assertEqual((pos, rot), ([-0.01, 0.02, 0.03], [0.1, -0.2, -0.3, 0.927]))
        self.assertAlmostEqual(H.angle([0, 0, 0, 1], [0, 0.7071068, 0, 0.7071068]), 90.0, places=4)
        self.assertTrue(H.is_hand_name("G17Gen3.HANDITEM.json") and H.is_hand_name("bare.handmesh") and H.is_hand_name("x.hand.md"))
        self.assertFalse(H.is_hand_name("hand.json") or H.is_hand_name("G17Gen3.md"))


class Schema(unittest.TestCase):
    def load(self, name):
        with open(os.path.join(ROOT, "docs", "schemas", name), encoding="utf-8") as f:
            return json.load(f)

    def test_sheet_schema_names_the_choices(self):
        s = self.load("tubekit.hand.v1.json")
        self.assertEqual(s["properties"]["format"]["const"], H.FORMAT_NAME)
        d = s["$defs"]
        self.assertEqual(d["joint"]["properties"]["name"]["enum"], H.JOINTS)
        self.assertEqual(d["joint"]["properties"]["finger"]["enum"], H.FINGER_NAMES)
        self.assertEqual(d["model"]["properties"]["worn"]["enum"], H.WORN + [None])
        self.assertEqual(d["material"]["properties"]["packedChannels"]["oneOf"][0]["items"]["enum"], H.CHANNELS + [None])
        self.assertTrue(d["map"]["oneOf"][0]["pattern"].endswith(r"\.[hH][aA][nN][dD]\.[pP][nN][gG]$"))
        self.assertEqual(sorted(s["required"]), sorted(["format", "version", "skeleton", "complete"]))

    def test_item_schema_names_the_choices(self):
        s = self.load("tubekit.handitem.v1.json")
        self.assertEqual(s["properties"]["format"]["const"], H.ITEM_FORMAT)
        d = s["$defs"]
        self.assertEqual(d["blend"]["properties"]["hands"]["enum"], H.HANDS)
        self.assertEqual(d["blend"]["properties"]["mask"]["oneOf"][0]["items"]["enum"], H.FINGER_NAMES)
        self.assertEqual(sorted(s["required"]), sorted(["format", "version", "id", "contentId"]))

    def test_doc_examples_read(self):
        with open(os.path.join(ROOT, "docs", "HAND_SHEET.md"), encoding="utf-8") as f:
            text = f.read()
        blocks = re.findall(r"```json\n(.*?)```", text, re.S)
        self.assertEqual(len(blocks), 1)
        r = H.read_item(blocks[0])
        self.assertIsNone(r["error"], r["error"])
        self.assertEqual(r["item"]["grabPoints"][0]["alternates"][0]["blend"]["id"], "TRIGGER_PRESS")
        for name in H.JOINTS:
            self.assertIn(f"`{name}`", text)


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
        cls.work = tempfile.mkdtemp(prefix="tk_hands_harness_")
        tool = os.path.join(cls.work, "HandSheetHarness.dll")
        srcs = [os.path.join(HERE, "HandSheetHarness.cs"), os.path.join(PACKAGE, "Editor", "Shared", "PackageJson.cs"),
                os.path.join(PACKAGE, "Editor", "Model", "HandSheet.cs"),
                os.path.join(ROOT, "src", "Items", "Backend", "Hands", "HandJoints.cs"),
                os.path.join(ROOT, "src", "Testing", "Backend", "HandSheetFile.cs"),
                os.path.join(ROOT, "src", "Testing", "Backend", "TemplateSheetFile.cs"),
                os.path.join(ROOT, "src", "Items", "Backend", "Hands", "HandGrabTurn.cs")]
        ok, errs, warns, text = build.compile_dll(refs, srcs, tool, build.find_csc(os.path.join(r, "app", "tools", "roslyn")), dotnet,
                                                  extra=["-target:exe", "-langversion:9.0", "-nullable:disable"])
        if not ok:
            raise AssertionError("the harness does not compile:\n" + ("\n".join(errs[:40]) or text))
        cls.warnings = [w for w in warns if "HandSheet" in w]
        with open(os.path.join(cls.work, "HandSheetHarness.runtimeconfig.json"), "w", encoding="utf-8") as f:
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

    def same(self, files):
        for res in self.run_tool("read", *files):
            name = os.path.relpath(res["file"], self.work)
            with self.subTest(name):
                py, dg = read_any(res["file"])
                self.assertEqual(res["errorPath"], py["errorPath"], (res["error"], py["error"]))
                if py["errorPath"] != "json":
                    self.assertEqual(res["error"], py["error"])
                self.assertEqual(res["digest"], dg)

    def test_readers_agree(self):
        tmp = tempfile.mkdtemp(prefix="tk_hands_cases_", dir=self.work)
        broken = broken_cases(tmp)
        self.same(ok_cases(tmp) + [p for p, _ in broken])
        for res in self.run_tool("read", *[p for p, _ in broken]):
            self.assertIsNotNone(res["error"], res["file"])

    def test_checks_agree(self):
        tmp = tempfile.mkdtemp(prefix="tk_hands_check_", dir=self.work)
        for p in [os.path.join(VECTORS, "hand.json")] + [p for p, _ in mismatch_cases(tmp)]:
            with self.subTest(os.path.basename(os.path.dirname(p))):
                got = [(x["model"], x["error"], x["errorPath"]) for x in self.run_tool("check", p)]
                self.assertEqual(got, py_check(p))

    def test_turn_as_the_games(self):
        """HandGrabTurn (the hand sheet's attach and Turn as the Game's) gives what the Python reference gives"""
        e = lambda x, y, z: H._qnorm(_euler(x, y, z))
        cases = [  # attach pos, rot; grab pos, rot; own attach pos, rot
            ([0, 0, 0], e(0, 0, 0), [0, -0.0111, 0.0219], e(340, 0, 180), [0, 0, 0], e(0, 0, 0)),
            ([0, 0.01, 0.02], e(0, 90, 0), [0.01, -0.02, 0.03], e(20, 10, 180), [0, 0.003, -0.01], e(0, 0, 180)),
            ([0.005, 0, 0], e(10, 0, 0), [0, 0, 0], e(0, 0, 0), [0.02, 0, 0], e(0, 45, 0)),
        ]
        path = os.path.join(self.work, "turns.txt")
        with open(path, "w", encoding="utf-8") as f:
            for c in cases:
                f.write(" ".join(repr(float(x)) for part in c for x in part) + "\n")
        got = self.run_tool("turn", path)
        for c, g in zip(cases, got):
            ap, ar, gp, gr, op, orr = c
            inv = [-ar[0], -ar[1], -ar[2], ar[3]]
            rp = H._qrot(inv, [gp[i] - ap[i] for i in range(3)])
            rr = H._qnorm(H._qmul(inv, gr))
            pos, rot = H.game_turn({"pos": gp, "rot": gr, "attach": {"pos": rp, "rot": rr}}, {"pos": op, "rot": orr})
            for a, b in zip(rp + rr + pos + rot, g):
                self.assertAlmostEqual(a, b, places=5)
        # a prop, or a sheet with no attach: the game's place in the root's frame
        self.assertEqual(H.game_turn({"pos": [1, 2, 3], "rot": [0, 0, 0, -1], "attach": None}, {"pos": [0, 0, 0], "rot": [0, 0, 0, 1]}),
                         ([1, 2, 3], [0, 0, 0, 1]))

    def test_writer(self):
        out = os.path.join(self.work, "written")
        res = self.run_tool("write", out)[0]
        self.assertEqual([os.path.basename(f) for f in res["files"]],
                         ["bare.handmesh", "WrittenGlove.handmesh", "WrittenGun.handitem.json", "hand.json"])
        self.assertEqual(res["stems"], ["Shooting_Gloves", "Gloves_Camo_1"])
        self.assertEqual(res["problem"], "a bone index is out of range")
        self.assertFalse(res["tmpLeft"])
        self.same(res["files"])
        self.assertEqual(py_check(os.path.join(out, "hand.json")), [("bare", None, None), ("WrittenGlove", None, None)])
        s = H.read_file(os.path.join(out, "hand.json"))["sheet"]
        self.assertEqual(s["problems"], ["Nope: the game has no item Nope"])
        self.assertEqual(s["models"][0]["left"]["bones"], ["wrist", "palm", None])
        self.assertEqual(s["models"][0]["left"]["rootScale"], [-1, 1, 1])
        self.assertEqual(s["models"][0]["left"]["jointScales"][7], [1, 1, 1.5])
        self.assertEqual(s["models"][0]["right"]["materials"][0]["name"], 'Skin "pale"')
        self.assertEqual(s["models"][0]["left"]["materials"][0], {
            "name": None, "shader": None, "color": None, "metallic": None, "smoothness": None, "texture": None, "baseMap": None,
            "normalMap": None, "normalScale": None, "normalFrom": None, "packedMap": None, "packedChannels": None,
            "packedScale": None, "properties": {}})
        skin = s["models"][0]["right"]["materials"][0]
        self.assertEqual((skin["baseMap"], skin["packedChannels"], skin["packedScale"], skin["normalScale"]),
                         ("skin_albedo.hand.png", ["occlusion", "roughness", "metal", None], [1, 0.5, 1, 1], 0.5))
        self.assertEqual(skin["properties"], {"color": "_BaseColor", "packedMap": "_PbrMap"})
        gap = H.mirror_gap(s["skeleton"]["rest"]["left"], s["skeleton"]["rest"]["right"])
        self.assertTrue(gap[0] < 1e-9 and gap[1] < 0.01, gap)
        it = H.read_item_file(os.path.join(out, "WrittenGun.handitem.json"))["item"]
        self.assertEqual(it["name"], "A gun\twith a tab")
        self.assertEqual(it["problems"], ["a made-up note: \\ and \u2028"])
        g = it["grabPoints"]
        self.assertEqual(g[0]["settings"]["boxMargin"], None)
        self.assertEqual(g[0]["settings"]["controllerOffsetRight"], None)
        self.assertEqual(g[0]["settings"]["twoHanded"], None)
        self.assertEqual([a["blend"]["id"] if a["blend"] else None for a in g[0]["alternates"]], ["TRIGGER_PRESS", "TRIGGER_TOUCH", None])
        self.assertEqual(g[0]["alternates"][1]["blend"]["hands"], "right")
        self.assertEqual(g[0]["alternates"][1]["subposes"], [0])
        self.assertEqual(H.mirrored(g[0]["main"]), "yes")
        self.assertEqual(H.mirrored(g[0]["alternates"][1]["shape"]), None)
        self.assertEqual((g[1]["path"], g[1]["active"], g[1]["scale"], g[1]["main"]), ("Slide/_MainGrip#2", False, [1, 2, 1], None))
        with open(os.path.join(out, "WrittenGun.handitem.json"), encoding="utf-8") as f:
            text = f.read()
        self.assertIn("\\u2028", text)


if __name__ == "__main__":
    if "--write-vectors" in sys.argv:
        make_vectors(VECTORS)
        print("wrote " + VECTORS)
        sys.exit(0)
    unittest.main()
