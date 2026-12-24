"""Writes the item package of the level feature "surface"'s in-game test (tests\\levels\\mod\\surface): items.json of
format 9 with a lit transparent decal material and a red disc texture, and levels.json with the level "Test Decals":
a floor, a wall, and decals as TubeKit for Unity makes them from Decal Projectors, each a quad lifted 2 mm off its
surface. The suite "levels-surface" (SelfTestLevelSurface.cs) loads it, and its checks name these places.

    python tests\\levels\\mod\\make_surface.py

It then reads the package with both Python readers and stops when either leaves something out or warns.
"""
import json
import os
import struct
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, "surface")
ROOT = os.path.normpath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, os.path.join(ROOT, "python"))

# the places the suite checks (SelfTestLevelSurface.cs names the same)
FLOOR_DECAL = [0.0, 0.002, 2.0]
WALL_DECAL = [0.0, 1.5, 5.748]
# decals whose left half is clear and right half solid red, on the bare floor: matte at x 2 to 3, glossy at x -3 to -2
HALF_DECAL = [2.5, 0.002, 2.0]
GLOSSY_DECAL = [-2.5, 0.002, 2.0]
LIFT = 0.002


def half_texture(size=64):
    """an F45T RGBA32 texture: its left half clear, its right half solid red"""
    px = bytearray()
    for y in range(size):
        for x in range(size):
            px += bytes([220, 30, 30, 255] if x >= size // 2 else [0, 0, 0, 0])
    return b"F45T" + struct.pack("<HHIIIII", 1, 0, size, size, 4, 1, len(px)) + bytes(px)


def disc_texture(size=64):
    """an F45T RGBA32 texture: a red disc on transparent black"""
    px = bytearray()
    c = (size - 1) / 2.0
    for y in range(size):
        for x in range(size):
            inside = (x - c) ** 2 + (y - c) ** 2 <= (size * 0.44) ** 2
            px += bytes([220, 30, 30, 255] if inside else [0, 0, 0, 0])
    return b"F45T" + struct.pack("<HHIIIII", 1, 0, size, size, 4, 1, len(px)) + bytes(px)


ITEMS = {
    "format": "tubekit.items", "version": 9, "producer": "make_surface", "source": "TubeKit's decal test",
    "materials": [
        {"id": "Floor", "color": [0.5, 0.5, 0.5], "roughness": 0.9},
        {"id": "Wall", "color": [0.55, 0.55, 0.55], "roughness": 0.9},
        {"id": "decal:Disc", "base": "tex/disc.f45t", "roughness": 0.5, "blend": "transparent", "lit": True, "decal": 1},
        # roughness 1: matte at every angle, as TubeKit for Unity makes a Decal Projector's material
        {"id": "decal:Half", "base": "tex/half.f45t", "roughness": 1, "blend": "transparent", "lit": True, "decal": 2},
        # roughness 0.1: a wet or glossy mark, shiny at a flat angle
        {"id": "decal:Glossy", "base": "tex/half.f45t", "roughness": 0.1, "blend": "transparent", "lit": True, "decal": 2},
    ],
    "items": [],
}

LEVELS = {
    "format": "tubekit.levels", "version": 1, "producer": "make_surface",
    "levels": [{
        "id": "Decals",
        "name": "Test Decals",
        "description": "Two decals, on a floor and on a wall, for TubeKit's decal test.",
        "spawn": {"pos": [0, 0, -2]},
        "sky": {"color": [0.45, 0.62, 0.85]},
        "ambient": {"color": [0.5, 0.5, 0.5], "intensity": 1},
        "nodes": [
            {"name": "Floor", "primitive": "cube", "materials": ["Floor"], "pos": [0, -0.5, 0], "scale": [40, 1, 40],
             "colliders": [{"shape": "box", "size": [1, 1, 1]}]},
            {"name": "Wall", "primitive": "cube", "materials": ["Wall"], "pos": [0, 1.5, 6], "scale": [6, 3, 0.5],
             "colliders": [{"shape": "box", "size": [1, 1, 1]}]},
            # a quad faces -z: turned 90 degrees about x it faces up
            {"name": "FloorDecal", "primitive": "quad", "materials": ["decal:Disc"], "pos": FLOOR_DECAL, "rot": [0.70710678, 0, 0, 0.70710678]},
            {"name": "WallDecal", "primitive": "quad", "materials": ["decal:Disc"], "pos": WALL_DECAL},
            {"name": "HalfDecal", "primitive": "quad", "materials": ["decal:Half"], "pos": HALF_DECAL, "rot": [0.70710678, 0, 0, 0.70710678]},
            {"name": "GlossyDecal", "primitive": "quad", "materials": ["decal:Glossy"], "pos": GLOSSY_DECAL, "rot": [0.70710678, 0, 0, 0.70710678]},
            {"name": "Sun", "rot": [0.4161977, 0.1573787, -0.0733869, 0.8925389], "light": {"type": "directional", "color": [1, 1, 1], "intensity": 1}},
        ],
    }],
}


def write_all():
    os.makedirs(os.path.join(OUT, "tex"), exist_ok=True)
    for name, obj in (("items.json", ITEMS), ("levels.json", LEVELS)):
        with open(os.path.join(OUT, name), "w", encoding="utf-8", newline="\n") as f:
            json.dump(obj, f, indent=2)
            f.write("\n")
    with open(os.path.join(OUT, "tex", "disc.f45t"), "wb") as f:
        f.write(disc_texture())
    with open(os.path.join(OUT, "tex", "half.f45t"), "wb") as f:
        f.write(half_texture())


def check():
    from tubekit_py import itempkg, levelpkg
    items = itempkg.read_folder(OUT)
    if items["error"] or items["warnings"] or items["skipped"]:
        raise SystemExit("items.json: %s %s %s" % (items["error"], items["warnings"], items["skipped"]))
    lv = levelpkg.read_folder(OUT, items)
    if lv["error"] or lv["warnings"] or lv["skipped"]:
        raise SystemExit("levels.json: %s %s %s" % (lv["error"], lv["warnings"], lv["skipped"]))


if __name__ == "__main__":
    write_all()
    check()
    print("wrote " + OUT)
