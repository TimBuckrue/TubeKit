"""Writes the Levels test mod's item package with one level in it (tests\\levels\\mod\\package): items.json with four
plain materials and no item, levels.json with the level "Test Shape Yard" made of Unity's shapes, and its picture.
This is the level file TubeKit for Unity writes for a scene of cubes, a cylinder, a sphere, a sun, and a lamp. The
suite "levels-package" (SelfTestLevelsPackage.cs) loads it, and its checks name these values.

    python tests\\levels\\mod\\make_package.py

tests\\levels\\test_levels.py checks that both readers read it with no skip and no warning.
"""
import json
import math
import os
import struct
import zlib

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, "package")

# the values the suite checks (SelfTestLevelsPackage.cs names the same)
SKY = [0.45, 0.62, 0.85]
AMBIENT = [0.55, 0.55, 0.6]
FOG = [0.75, 0.8, 0.85]
FOG_DENSITY = 0.004
VENDO = [-4.0, 0.0, 3.0]
# the start faces 30 degrees to the right of +z, so the suite can tell its turn from no turn


def look_rotation(x, z):
    """the quaternion that turns +z toward (x, 0, z), about the vertical"""
    yaw = math.atan2(x, z)
    return [0.0, round(math.sin(yaw / 2), 7), 0.0, round(math.cos(yaw / 2), 7)]


def euler(x, y, z):
    """Unity's Quaternion.Euler (z, then x, then y), in degrees"""
    cx, sx = math.cos(math.radians(x) / 2), math.sin(math.radians(x) / 2)
    cy, sy = math.cos(math.radians(y) / 2), math.sin(math.radians(y) / 2)
    cz, sz = math.cos(math.radians(z) / 2), math.sin(math.radians(z) / 2)
    return [round(v, 7) for v in (cy * sx * cz + sy * cx * sz, sy * cx * cz - cy * sx * sz, cy * cx * sz - sy * sx * cz, cy * cx * cz + sy * sx * sz)]


ITEMS = {
    "format": "tubekit.items", "version": 1, "producer": "make_package", "source": "TubeKit's level test",
    "materials": [
        {"id": "Ground", "color": [0.42, 0.45, 0.38], "roughness": 0.95},
        {"id": "Concrete", "color": [0.62, 0.62, 0.6], "roughness": 0.9},
        {"id": "Steel", "color": [0.55, 0.57, 0.6], "roughness": 0.35, "metal": 1.0},
        {"id": "Marker", "color": [0.9, 0.5, 0.1], "roughness": 0.5},
    ],
    "items": [],
}

LEVELS = {
    "format": "tubekit.levels", "version": 1, "producer": "make_package",
    "levels": [{
        "id": "ShapeYard",
        "name": "Test Shape Yard",
        "description": "A yard of Unity's shapes for TubeKit's level test.",
        "picture": "levels/ShapeYard.png",
        "spawn": {"pos": [0, 0, 0], "rot": look_rotation(0.5, 0.8660254)},
        "vendo": {"pos": VENDO, "rot": look_rotation(-VENDO[0], -VENDO[2])},
        "drawDistance": 600,
        "sky": {"color": SKY},
        "ambient": {"color": AMBIENT, "intensity": 1},
        "fog": {"color": FOG, "density": FOG_DENSITY},
        "surface": "Concrete_Solid",
        "nodes": [
            {"name": "Floor", "primitive": "cube", "materials": ["Ground"], "pos": [0, -0.5, 0], "scale": [40, 1, 40],
             "colliders": [{"shape": "box", "size": [1, 1, 1]}]},
            {"name": "Concrete Wall", "primitive": "cube", "materials": ["Concrete"], "pos": [-3, 2, 12], "scale": [5, 4, 0.5],
             "colliders": [{"shape": "box", "size": [1, 1, 1]}]},
            {"name": "Steel Wall", "primitive": "cube", "materials": ["Steel"], "pos": [3, 2, 12], "scale": [5, 4, 0.5],
             "surface": "MildSteel_10mm", "colliders": [{"shape": "box", "size": [1, 1, 1]}]},
            {"name": "Pillar", "primitive": "cylinder", "materials": ["Concrete"], "pos": [-8, 1.5, 6], "scale": [1, 1.5, 1],
             "colliders": [{"shape": "capsule", "radius": 0.5, "height": 2}]},
            {"name": "Marker", "primitive": "sphere", "materials": ["Marker"], "pos": [0, 0.3, 3], "scale": [0.6, 0.6, 0.6],
             "colliders": [{"shape": "sphere", "radius": 0.5}]},
            {"name": "Sun", "rot": euler(50, -30, 0), "light": {"type": "directional", "color": [1, 0.96, 0.9], "intensity": 1.1}},
            {"name": "Lamp", "pos": [0, 3, 8], "light": {"type": "point", "color": [1, 0.8, 0.6], "intensity": 2, "range": 10}},
        ],
    }],
}


def png(width, height, pixel):
    rows = b"".join(b"\0" + bytes(c for x in range(width) for c in pixel(x, y)) for y in range(height))

    def chunk(kind, data):
        return struct.pack(">I", len(data)) + kind + data + struct.pack(">I", zlib.crc32(kind + data) & 0xFFFFFFFF)
    return (b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", width, height, 8, 2, 0, 0, 0))
            + chunk(b"IDAT", zlib.compress(rows, 9)) + chunk(b"IEND", b""))


def picture(x, y):
    """the yard as a flat drawing: sky above, ground below, two walls and the orange marker"""
    w, h = 512, 256
    if y < h * 0.55:
        c = SKY
    else:
        c = ITEMS["materials"][0]["color"]
    if 0.5 * h < y < 0.75 * h:
        if 0.25 * w < x < 0.45 * w:
            c = ITEMS["materials"][1]["color"]
        elif 0.55 * w < x < 0.75 * w:
            c = ITEMS["materials"][2]["color"]
    if (x - 0.5 * w) ** 2 + (y - 0.85 * h) ** 2 < 18 ** 2:
        c = ITEMS["materials"][3]["color"]
    return tuple(int(round(v * 255)) for v in c)


def write_all():
    os.makedirs(os.path.join(OUT, "levels"), exist_ok=True)
    for name, data in (("items.json", ITEMS), ("levels.json", LEVELS)):
        with open(os.path.join(OUT, name), "w", encoding="utf-8", newline="\n") as f:
            json.dump(data, f, indent=1)
            f.write("\n")
    with open(os.path.join(OUT, "levels", "ShapeYard.png"), "wb") as f:
        f.write(png(512, 256, picture))


if __name__ == "__main__":
    write_all()
    print("wrote " + OUT)
