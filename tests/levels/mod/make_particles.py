"""Writes the item package of the level feature "particles"'s in-game test (tests\\levels\\mod\\particles): items.json of
format 9 with four particle materials and their textures, and levels.json with the level "Test Particles": a floor, a
dark wall behind, and in a row a fountain (with a splash as its death sub emitter), smoke, stretched sparks with
collision and trails, a flip-book fire, and a system with the refused Lights module, which the game leaves out. The
suite "levels-particles" (SelfTestLevelParticles.cs) loads it, and its checks name these places and values.

    python tests\\levels\\mod\\make_particles.py

It then reads the package with both Python readers: the one warning is the refused system's.
"""
import json
import math
import os
import struct
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, "particles")
ROOT = os.path.normpath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, os.path.join(ROOT, "python"))

# the places and values the suite checks (SelfTestLevelParticles.cs names the same)
FOUNTAIN, SMOKE, SPARKS, FIRE, REFUSED = [-3.0, 0.0, 5.0], [-1.0, 0.0, 5.0], [1.0, 1.0, 5.0], [3.0, 0.0, 5.0], [0.0, 0.0, 8.0]
WATER = [0.3, 0.6, 1.0, 1.0]
UP = [-0.70710678, 0, 0, 0.70710678]      # turns a cone along +z to point up


def f45t(w, h, pixel):
    px = bytearray()
    for y in range(h):
        for x in range(w):
            px += bytes(pixel(x, y))
    return b"F45T" + struct.pack("<HHIIIII", 1, 0, w, h, 4, 1, len(px)) + bytes(px)


def dot(x, y, n=32):
    c = (n - 1) / 2.0
    d = math.sqrt((x - c) ** 2 + (y - c) ** 2) / (n / 2.0)
    a = max(0.0, 1.0 - d) ** 1.5
    return [255, 255, 255, int(round(a * 255))]


def sheet(x, y):
    """a 2 x 2 flip-book of dots: red, orange, yellow, white"""
    q = (1 if x >= 32 else 0) + (2 if y >= 32 else 0)
    col = [[255, 60, 30], [255, 140, 40], [255, 220, 80], [255, 255, 255]][q]
    a = dot(x % 32, y % 32)[3]
    return col + [a]


def const(v):
    return {"c": v}


ITEMS = {
    "format": "tubekit.items", "version": 9, "producer": "make_particles", "source": "TubeKit's particle test",
    "materials": [
        {"id": "Floor", "color": [0.45, 0.45, 0.45], "roughness": 0.9},
        {"id": "Wall", "color": [0.08, 0.08, 0.09], "roughness": 0.9},
        {"id": "particle:Water", "base": "tex/dot.f45t", "blend": "transparent", "particle": {}},
        {"id": "particle:Smoke", "base": "tex/dot.f45t", "color": [0.6, 0.6, 0.6, 0.7], "blend": "transparent", "particle": {}},
        {"id": "particle:Spark", "base": "tex/dot.f45t", "color": [1, 0.55, 0.15, 1], "blend": "additive", "particle": {}},
        {"id": "particle:Fire", "base": "tex/sheet.f45t", "blend": "additive", "particle": {"flipbookBlending": True}},
    ],
    "items": [],
}

FADE = {"gradient": {"mode": "Blend", "colors": [[0, 1, 1, 1], [1, 1, 1, 1]], "alphas": [[0, 1], [0.7, 0.8], [1, 0]]}}

FOUNTAIN_SYS = {
    "main": {"duration": 5, "loop": True, "startLifetime": const(2), "startSpeed": const(5), "startSize": const(0.15), "gravityModifier": const(1),
             "startColor": {"color": WATER}, "simulationSpace": "World", "playOnAwake": True, "maxParticles": 400},
    "emission": {"rateOverTime": const(80)},
    "shape": {"shapeType": "Cone", "angle": 12, "radius": 0.05},
    "subEmitters": [{"node": 4, "type": "Death", "inherit": ["Color"]}],
    "renderer": {"renderMode": "Billboard", "material": "particle:Water"},
}
SPLASH_SYS = {
    "main": {"startLifetime": const(0.4), "startSpeed": const(1), "startSize": const(0.05), "simulationSpace": "World", "playOnAwake": False, "maxParticles": 200},
    "emission": {"rateOverTime": const(0), "bursts": [{"time": 0, "count": const(3)}]},
    "shape": {"shapeType": "Hemisphere", "radius": 0.05},
    "renderer": {"material": "particle:Water"},
}
SMOKE_SYS = {
    "main": {"loop": True, "startLifetime": const(4), "startSpeed": const(0.3), "startSize": {"c2": [0.6, 1.0]}, "simulationSpace": "World",
             "playOnAwake": True, "maxParticles": 200, "startColor": {"color": [1, 1, 1, 1]}},
    "emission": {"rateOverTime": const(20)},
    "shape": {"shapeType": "Sphere", "radius": 0.3},
    "velocityOverLifetime": {"x": const(0), "y": const(0.8), "z": const(0), "space": "World"},
    "colorOverLifetime": {"color": FADE},
    "sizeOverLifetime": {"size": {"k": [[0, 0.5, 0, 0.5, 0.333, 0.333, 0], [1, 1, 0.5, 0, 0.333, 0.333, 0]], "x": 1}},
    "rotationOverLifetime": {"z": {"c2": [-0.5, 0.5]}},
    "noise": {"strength": const(0.3), "frequency": 0.5, "quality": "Medium", "octaveCount": 1},
    "renderer": {"material": "particle:Smoke", "sortMode": "Distance"},
}
SPARKS_SYS = {
    "main": {"loop": True, "startLifetime": const(0.6), "startSpeed": {"c2": [3, 6]}, "startSize": const(0.03), "gravityModifier": const(1),
             "simulationSpace": "World", "playOnAwake": True, "maxParticles": 300},
    "emission": {"rateOverTime": const(0), "bursts": [{"time": 0, "count": const(30), "cycles": 0, "interval": 0.5}]},
    "shape": {"shapeType": "Sphere", "radius": 0.05},
    "collision": {"bounce": const(0.4), "dampen": const(0.2), "quality": "Medium"},
    "trails": {"ratio": 0.3, "lifetime": const(0.15), "widthOverTrail": const(0.5)},
    "renderer": {"renderMode": "Stretch", "velocityScale": 0.05, "lengthScale": 1, "material": "particle:Spark", "trailMaterial": "particle:Spark"},
}
FIRE_SYS = {
    "main": {"loop": True, "startLifetime": const(1), "startSpeed": const(1), "startSize": const(0.5), "simulationSpace": "World",
             "playOnAwake": True, "maxParticles": 100, "startColor": {"color": [1, 1, 1, 1]}},
    "emission": {"rateOverTime": const(40)},
    "shape": {"shapeType": "Cone", "angle": 10, "radius": 0.2},
    "colorOverLifetime": {"color": FADE},
    "textureSheetAnimation": {"numTilesX": 2, "numTilesY": 2, "frameOverTime": {"k": [[0, 0, 1, 1, 0.333, 0.333, 0], [1, 1, 1, 1, 0.333, 0.333, 0]], "x": 1}},
    "renderer": {"material": "particle:Fire", "activeVertexStreams": ["Position", "Normal", "Color", "UV", "UV2", "AnimBlend"]},
}
REFUSED_SYS = {"main": {"maxParticles": 50}, "lights": {"ratio": 1}, "renderer": {"material": "particle:Spark"}}

LEVELS = {
    "format": "tubekit.levels", "version": 2, "producer": "make_particles",
    "levels": [{
        "id": "Particles",
        "name": "Test Particles",
        "description": "A fountain, smoke, sparks, and a fire for TubeKit's particle test.",
        "spawn": {"pos": [0, 0, 0]},
        "sky": {"color": [0.45, 0.62, 0.85]},
        "ambient": {"color": [0.5, 0.5, 0.5], "intensity": 1},
        "nodes": [
            {"name": "Floor", "primitive": "cube", "materials": ["Floor"], "pos": [0, -0.5, 0], "scale": [40, 1, 40],
             "colliders": [{"shape": "box", "size": [1, 1, 1]}]},
            {"name": "Wall", "primitive": "cube", "materials": ["Wall"], "pos": [0, 2, 7], "scale": [12, 4, 0.5],
             "colliders": [{"shape": "box", "size": [1, 1, 1]}]},
            {"name": "Sun", "rot": [0.4161977, 0.1573787, -0.0733869, 0.8925389], "light": {"type": "directional", "color": [1, 1, 1], "intensity": 1}},
            {"name": "Fountain", "pos": FOUNTAIN, "rot": UP, "particles": FOUNTAIN_SYS},
            {"name": "Splash", "parent": 3, "particles": SPLASH_SYS},
            {"name": "Smoke", "pos": SMOKE, "particles": SMOKE_SYS},
            {"name": "Sparks", "pos": SPARKS, "particles": SPARKS_SYS},
            {"name": "Fire", "pos": FIRE, "rot": UP, "particles": FIRE_SYS},
            {"name": "Refused", "pos": REFUSED, "particles": REFUSED_SYS},
        ],
    }],
}


def write_all():
    os.makedirs(os.path.join(OUT, "tex"), exist_ok=True)
    for name, obj in (("items.json", ITEMS), ("levels.json", LEVELS)):
        with open(os.path.join(OUT, name), "w", encoding="utf-8", newline="\n") as f:
            json.dump(obj, f, indent=1)
            f.write("\n")
    with open(os.path.join(OUT, "tex", "dot.f45t"), "wb") as f:
        f.write(f45t(32, 32, dot))
    with open(os.path.join(OUT, "tex", "sheet.f45t"), "wb") as f:
        f.write(f45t(64, 64, sheet))


def check():
    from tubekit_py import itempkg, levelpkg
    items = itempkg.read_folder(OUT)
    if items["error"] or items["warnings"] or items["skipped"]:
        raise SystemExit("items.json: %s %s %s" % (items["error"], items["warnings"], items["skipped"]))
    lv = levelpkg.read_folder(OUT, items)
    want = ["Particles: nodes[8].particles.lights: the game does not draw particle lights: each would be a real light. The particle system is left out."]
    if lv["error"] or lv["skipped"] or lv["warnings"] != want:
        raise SystemExit("levels.json: %s %s %s" % (lv["error"], lv["warnings"], lv["skipped"]))


if __name__ == "__main__":
    write_all()
    check()
    print("wrote " + OUT)
