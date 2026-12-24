"""Writes the levels of TubeKit 4 Weenies' pages level-decals.md and level-particles.md as the game pictures need them:
two item packages in the docs shot mod, each with Yard as make_docs_levels.py writes it, plus what the page adds:

    tests\\docs\\shotmod\\items\\yard_decals\\      the arrow on the floor and the caution sign on the concrete wall, as TubeKit
                                                for Unity exports their Decal Projectors: lit transparent quads lifted 2 mm
    tests\\docs\\shotmod\\items\\yard_particles\\   the campfire by the pillar, as TubeKit for Unity exports its Particle System

    python tests\\docs\\make_docs_stuff.py

The pictures and the places are those of unity\\DevProject\\Assets\\TubeKitTests\\Editor\\PageStuff.cs (the Unity
pictures of the same pages). The shot mod's suites docs-levels-decals and docs-levels-particles load them
(SelfTestDocsStuff.cs), one per run.
"""
import copy
import json
import math
import os
import struct
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import make_docs_levels as Y  # noqa: E402

PACKAGES = {"yard_decals": os.path.join(Y.ITEMS, "yard_decals"), "yard_particles": os.path.join(Y.ITEMS, "yard_particles")}
LIFT = 0.002


def arrow(x, y):
    def inside(inset):
        if 100 + inset <= x <= 156 - inset and 20 + inset <= y <= 150:
            return True
        if y < 150 + inset or y > 236 - inset * 2:
            return False
        return abs(x - 128) <= (236.0 - y) * (88.0 / 86.0) - inset * 1.4
    if inside(7):
        return [255, 200, 40, 255]
    if inside(0):
        return [20, 20, 20, 255]
    return [0, 0, 0, 0]


def sign(x, y):
    if x < 6 or x > 249 or y < 6 or y > 121:
        return [0, 0, 0, 0]
    if x < 16 or x > 239 or y < 16 or y > 111:
        return [20, 20, 20, 255]
    return [255, 200, 40, 255] if ((x + y) // 24) % 2 == 0 else [20, 20, 20, 255]


def dot(x, y):
    c = 31.5
    d = math.sqrt((x - c) ** 2 + (y - c) ** 2) / 32.0
    return [255, 255, 255, int(round(max(0.0, 1.0 - d) ** 1.5 * 255))]


def f45t(w, h, pixel):
    px = bytearray()
    for y in range(h):
        for x in range(w):
            px += bytes(pixel(x, y))
    return b"F45T" + struct.pack("<HHIIIII", 1, 0, w, h, 4, 1, len(px)) + bytes(px)


def items(extra):
    d = Y.items_json()
    d["version"] = 9
    d["producer"] = "tests\\docs\\make_docs_stuff.py"
    d["materials"] = copy.deepcopy(Y.MATERIALS) + extra
    return d


def decals():
    mats = [{"id": "decal:Arrow Decal", "base": "tex/Arrow.f45t", "roughness": 0.5, "blend": "transparent", "lit": True, "decal": 0},
            {"id": "decal:Caution Decal", "base": "tex/Caution.f45t", "roughness": 0.5, "blend": "transparent", "lit": True, "decal": 0}]
    lv = Y.level(False)
    # a quad faces -z: turned 90 degrees about x it lies face up on the floor, its top toward +z
    lv["nodes"] += [{"name": "Arrow Decal", "pos": [0, LIFT, 4], "rot": [0.7071068, 0, 0, 0.7071068], "scale": [1.6, 1.6, 1],
                     "primitive": "quad", "materials": ["decal:Arrow Decal"]},
                    {"name": "Caution Decal", "pos": [-3, 2, 11.75 - LIFT], "scale": [2, 1, 1], "primitive": "quad", "materials": ["decal:Caution Decal"]}]
    return items(mats), lv, {"tex/Arrow.f45t": f45t(256, 256, arrow), "tex/Caution.f45t": f45t(256, 128, sign)}


def particles():
    mats = [{"id": "particle:Campfire", "base": "tex/Flame.f45t", "color": [1, 0.55, 0.2, 1], "blend": "additive", "particle": {}}]
    fade = {"gradient": {"mode": "Blend", "colors": [[0, 1, 0.85, 0.5], [1, 1, 0.3, 0.1]], "alphas": [[0, 1], [0.6, 0.8], [1, 0]]}}
    fire = {
        "main": {"startLifetime": {"c": 1.2}, "startSpeed": {"c": 1.2}, "startSize": {"c2": [0.3, 0.6]}, "maxParticles": 150,
                 "simulationSpace": "World", "playOnAwake": True, "loop": True},
        "emission": {"rateOverTime": {"c": 35}},
        "shape": {"shapeType": "Cone", "angle": 15, "radius": 0.25},
        "colorOverLifetime": {"color": fade},
        "sizeOverLifetime": {"size": {"k": [[0, 1, -0.7, -0.7, 0, 0, 0], [1, 0.3, -0.7, -0.7, 0, 0, 0]], "x": 1}},
        "renderer": {"renderMode": "Billboard", "material": "particle:Campfire"},
    }
    lv = Y.level(False)
    lv["nodes"].append({"name": "Campfire", "pos": [-5, 0, 7], "rot": [-0.7071068, 0, 0, 0.7071068], "particles": fire})
    return items(mats), lv, {"tex/Flame.f45t": f45t(64, 64, dot)}


def write_all():
    for key, make in (("yard_decals", decals), ("yard_particles", particles)):
        folder = PACKAGES[key]
        it, lv, files = make()
        os.makedirs(os.path.join(folder, "levels"), exist_ok=True)
        levels = {"format": "tubekit.levels", "version": 2, "minReader": 1, "producer": "tests\\docs\\make_docs_stuff.py", "levels": [lv]}
        for name, data in (("items.json", it), ("levels.json", levels)):
            with open(os.path.join(folder, name), "w", encoding="utf-8", newline="\n") as f:
                json.dump(data, f, indent=1)
                f.write("\n")
        for rel, data in files.items():
            p = os.path.join(folder, *rel.split("/"))
            os.makedirs(os.path.dirname(p), exist_ok=True)
            with open(p, "wb") as f:
                f.write(data)
        with open(os.path.join(folder, "levels", "Yard.png"), "wb") as f:
            f.write(Y.sketch(False))
    return list(PACKAGES.values())


def check():
    sys.path.insert(0, os.path.join(HERE, "..", "..", "python"))
    from tubekit_py import itempkg, levelpkg
    for folder in PACKAGES.values():
        it = itempkg.read_folder(folder)
        lv = levelpkg.read_folder(folder, it)
        for what, d in (("items.json", it), ("levels.json", lv)):
            if d["error"] or d["warnings"] or d["skipped"]:
                raise SystemExit("%s of %s: %s %s %s" % (what, folder, d["error"], d["warnings"], d["skipped"]))


if __name__ == "__main__":
    for f in write_all():
        print("wrote " + f)
    check()
