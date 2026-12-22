"""Writes the levels of TubeKit 4 Weenies' level pages as the game pictures need them: two item packages in the docs shot
mod, each with one level, Yard, as TubeKit for Unity exports the starter of TubeKit > Create > Level after the pages'
steps (docs\\weenies\\level-*.md). The shot mod's suites docs-levels-unity and docs-levels-dusk load them
(SelfTestDocsLevelsUnity.cs), one per run, so the Hub's sandbox panel never lists two levels named Yard.

    tests\\docs\\shotmod\\items\\yard\\        Yard after "Your first level": the starter renamed, with its picture
    tests\\docs\\shotmod\\items\\yard_dusk\\   Yard after "Light, sky, and fog": an orange sky and fog, dim blue ambient
                                             light, a low orange sun, and a lamp by the steel wall

    python tests\\docs\\make_docs_levels.py [--picture <PNG>]

The level's picture is drawn here as a flat sketch of the yard (sky, floor, the two walls). The real one is the picture
Take Picture makes in Unity: give it with --picture (DocShots writes it beside the docs level's scene,
Assets\\_TkDocs\\Rail Kit\\Levels\\Level Picture.png in unity\\DevProject) and it is copied instead. Nothing of the game
is in either package: Unity's built-in shapes and plain materials only.

The values follow unity\\com.retubed.tubekit\\Editor\\Levels\\LevelStarter.cs (the starter) and LevelExporter.cs (what
the export writes). When the starter changes, change them here and run this again. tests\\docs\\test_weenies_tools.py
reads both packages with TubeKit's reference validators, and fails when they are not what this writes.
"""
import argparse
import json
import math
import os
import shutil
import struct
import zlib

HERE = os.path.dirname(os.path.abspath(__file__))
ITEMS = os.path.join(HERE, "shotmod", "items")
PACKAGES = {"yard": os.path.join(ITEMS, "yard"), "yard_dusk": os.path.join(ITEMS, "yard_dusk")}


def euler(x, y, z):
    """Unity's Quaternion.Euler (z, then x, then y), in degrees"""
    cx, sx = math.cos(math.radians(x) / 2), math.sin(math.radians(x) / 2)
    cy, sy = math.cos(math.radians(y) / 2), math.sin(math.radians(y) / 2)
    cz, sz = math.cos(math.radians(z) / 2), math.sin(math.radians(z) / 2)
    return [round(v, 7) for v in (cy * sx * cz + sy * cx * sz, sy * cx * cz - cy * sx * sz, cy * cx * sz - sy * sx * cz,
                                  cy * cx * cz + sy * sx * sz)]


def look(x, z):
    """the quaternion that turns +z toward (x, 0, z), about the vertical"""
    yaw = math.atan2(x, z)
    return [0, round(math.sin(yaw / 2), 7), 0, round(math.cos(yaw / 2), 7)]


def rgb(r, g, b):
    """a color as Unity's color picker shows it, 0 to 255, as the level file writes it, 0 to 1"""
    return [round(r / 255, 4), round(g / 255, 4), round(b / 255, 4)]


# the starter's three materials, URP Lit: roughness is 1 less the smoothness (MaterialBridge.FromLit)
MATERIALS = [
    {"id": "Ground", "color": [0.42, 0.45, 0.38], "roughness": 0.9, "metal": 0},
    {"id": "Concrete", "color": [0.62, 0.62, 0.6], "roughness": 0.85, "metal": 0},
    {"id": "Steel", "color": [0.55, 0.57, 0.6], "roughness": 0.4, "metal": 1},
]
BOX = [{"shape": "box", "size": [1, 1, 1]}]


def nodes(dusk):
    """the starter's parts in the scene's order (the export walks the scene's root objects in order)"""
    out = [
        {"name": "Floor", "pos": [0, -0.5, 0], "scale": [30, 1, 30], "primitive": "cube", "materials": ["Ground"], "colliders": BOX},
        {"name": "Concrete Wall", "pos": [-3, 2, 12], "scale": [5, 4, 0.5], "primitive": "cube", "materials": ["Concrete"], "colliders": BOX},
        {"name": "Steel Wall", "pos": [3, 2, 12], "scale": [5, 4, 0.5], "primitive": "cube", "materials": ["Steel"], "colliders": BOX,
         "surface": "MildSteel_10mm"},
        {"name": "Pillar", "pos": [-8, 1.5, 6], "scale": [1, 1.5, 1], "primitive": "cylinder", "materials": ["Concrete"],
         "colliders": [{"shape": "capsule", "radius": 0.5, "height": 2}]},
        {"name": "Sun", "rot": euler(50, -30, 0),
         "light": {"type": "directional", "color": rgb(255, 160, 90) if dusk else [1, 0.96, 0.9], "intensity": 0.4 if dusk else 1.1}},
    ]
    if dusk:
        # GameObject > Light > Point Light, set as level-light-sky-fog.md steps 8 and 9 say
        out.append({"name": "Point Light", "pos": [3, 3, 10], "light": {"type": "point", "color": [1, 1, 1], "intensity": 3, "range": 8}})
    return out


def level(dusk):
    sky = rgb(230, 140, 80)
    return {
        "id": "Yard",
        "name": "Yard",
        "description": "A yard with a concrete wall and a steel wall.",
        "picture": "levels/Yard.png",
        "spawn": {"pos": [0, 0, 0], "rot": [0, 0, 0, 1]},
        "vendo": {"pos": [-2.5, 0, 2.5], "rot": look(2.5, -2.5)},
        "drawDistance": 1000,
        "sky": {"color": sky if dusk else [0.45, 0.62, 0.85]},
        "ambient": {"color": rgb(70, 80, 120) if dusk else [0.5, 0.5, 0.55], "intensity": 1},
        "fog": {"color": sky, "density": 0.02} if dusk else {"color": [0.75, 0.8, 0.85], "density": 0},
        "surface": "Concrete_Solid",
        "nodes": nodes(dusk),
    }


def items_json():
    return {"format": "tubekit.items", "version": 1, "producer": "tests\\docs\\make_docs_levels.py",
            "source": "TubeKit 4 Weenies, the level pages", "materials": MATERIALS, "items": []}


def levels_json(dusk):
    return {"format": "tubekit.levels", "version": 1, "minReader": 1, "producer": "tests\\docs\\make_docs_levels.py",
            "levels": [level(dusk)]}


def png(width, height, pixel):
    rows = b"".join(b"\0" + bytes(c for x in range(width) for c in pixel(x, y)) for y in range(height))

    def chunk(kind, data):
        return struct.pack(">I", len(data)) + kind + data + struct.pack(">I", zlib.crc32(kind + data) & 0xFFFFFFFF)
    return (b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", width, height, 8, 2, 0, 0, 0))
            + chunk(b"IDAT", zlib.compress(rows, 9)) + chunk(b"IEND", b""))


def sketch(dusk):
    """the yard as a flat drawing, 512 x 256: the sky, the floor, the concrete wall at the left, the steel at the right"""
    sky = level(dusk)["sky"]["color"]

    def pixel(x, y):
        c = sky if y < 120 else MATERIALS[0]["color"]
        if 70 <= y < 140 and 150 <= x < 250:
            c = MATERIALS[1]["color"]
        elif 70 <= y < 140 and 262 <= x < 362:
            c = MATERIALS[2]["color"]
        return tuple(int(round(v * 255)) for v in c)
    return png(512, 256, pixel)


def write_all(picture=None):
    for key, folder in PACKAGES.items():
        dusk = key == "yard_dusk"
        os.makedirs(os.path.join(folder, "levels"), exist_ok=True)
        for name, data in (("items.json", items_json()), ("levels.json", levels_json(dusk))):
            with open(os.path.join(folder, name), "w", encoding="utf-8", newline="\n") as f:
                json.dump(data, f, indent=1)
                f.write("\n")
        target = os.path.join(folder, "levels", "Yard.png")
        if picture and not dusk:
            shutil.copyfile(picture, target)
        else:
            with open(target, "wb") as f:
                f.write(sketch(dusk))
    return list(PACKAGES.values())


def main(argv=None):
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--picture", help="the level's picture from Unity's Take Picture, for Yard")
    a = ap.parse_args(argv)
    for f in write_all(a.picture):
        print("wrote " + f)
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
