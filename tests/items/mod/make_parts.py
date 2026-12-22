"""Writes the Items test mod's second item package, tests\\items\\mod\\parts: format 6, made only of Unity's shapes and
one small reticle picture. The suite "attachments" (SelfTestAttachments.cs) builds each item and proves its working part
works in the game.

    python make_parts.py

The items, each an attachment for a Picatinny rail:
  TestLaser         a laser (green, 60 m) shining forward from its front, switched by the game's laser button; as the
                    game's lasers, its grip is no direct grab while mounted (a hand on it holds the gun)
  TestReflex        a reflex sight with the package's own reticle (a dot in a ring, 4 degrees wide), two colors, five steps
  TestHolo          a holographic sight with the game holographic sight's reticles
  TestScope         a scope with an eyepiece, an objective, and a zoom ring, 1x to 6x
  TestRiser         a riser that carries a mount of the package's own type TestDovetail on its top
  TestDovetailBlock a block that fits only TestDovetail
  TestForegrip      a vertical foregrip whose grab point copies the game's KVert foregrip
"""
import json
import os
import struct

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, "parts")
RAIL = "extref://footlong.base/1913Rail"
TURN_X = [0.70710678, 0.0, 0.0, 0.70710678]       # a cylinder (along y) turned to lie along z


def texture(w, h, pixel, linear=False):
    """an F45T texture: RGBA32 (Unity format 4), one mip"""
    px = bytearray()
    for y in range(h):
        for x in range(w):
            px += bytes(pixel(x, y))
    return b"F45T" + struct.pack("<HHIIIII", 1, 1 if linear else 0, w, h, 4, 1, len(px)) + bytes(px)


def reticle(x, y, size=64):
    """a dot of radius 6 in a ring from radius 20 to 22: white and opaque on the mark, black and clear elsewhere"""
    c = (size - 1) / 2.0
    r = ((x - c) ** 2 + (y - c) ** 2) ** 0.5
    on = r <= 6.0 or 20.0 <= r <= 22.0
    return (255, 255, 255, 255) if on else (0, 0, 0, 0)


def box(size, center=(0, 0, 0), surface="MildSteel_10mm"):
    return {"shape": "box", "center": list(center), "size": list(size), "surface": surface}


def shape(name, primitive, mat, pos, scale, rot=None, parent="Body"):
    n = {"name": name, "parent": parent, "primitive": primitive, "materials": [mat], "pos": list(pos), "scale": list(scale)}
    if rot:
        n["rot"] = list(rot)
    return n


def grip(copy="Laser_Nstar", point="_MainGrip", pos=(0, 0.03, -0.02)):
    g = {"name": "Grip", "node": "Body", "copyFrom": copy, "pos": list(pos)}
    if point:
        g["copyPoint"] = point
    return {"distance": True, "points": [g]}


def attachment(iid, name, kind, nodes, body, mounts=None, footprint=(-0.03, 0.03), grab=None, mass=0.15, direct=True):
    return {
        "id": iid, "kind": "attachment", "name": name, "mass": mass,
        "nodes": [{"name": "Body", "colliders": [body]},
                  {"name": "RailPoint", "role": "attachPoint"},
                  {"name": "Sensor", "role": "mountTrigger", "pos": [0, 0.005, 0], "colliders": [{"shape": "box", "size": [0.03, 0.02, 0.05]}]}] + nodes,
        "grab": grab or grip(),
        "attachment": {"kind": kind, "mounts": mounts or [RAIL], "railFootprint": list(footprint), "allowDirectGrab": direct,
                       "railSoundsFrom": "Laser_Nstar"},
        "vendo": {"name": name, "type": "attachment", "folders": ["path:Tools and Toys/TubeKit Tests"],
                  "description": "A made-up attachment for TubeKit's tests."},
    }


def items():
    laser = attachment("TestLaser", "Test Laser", "laserlight", [
        shape("Shape", "cube", "Dark", (0, 0.0125, 0), (0.03, 0.025, 0.07)),
        shape("Aperture", "cylinder", "Glass", (0, 0.0125, 0.0352), (0.012, 0.0005, 0.012), TURN_X),
        {"name": "Emitter", "parent": "Body", "pos": [0, 0.0125, 0.036], "laser": {"color": [0, 1, 0], "range": 60}},
    ], box((0.03, 0.025, 0.07), (0, 0.0125, 0)), footprint=(-0.035, 0.035), direct=False)

    def sight(iid, name, part):
        return attachment(iid, name, "optic", [
            shape("Base", "cube", "Dark", (0, 0.006, 0), (0.03, 0.012, 0.05)),
            shape("PostLeft", "cube", "Dark", (-0.0135, 0.028, 0), (0.003, 0.032, 0.008)),
            shape("PostRight", "cube", "Dark", (0.0135, 0.028, 0), (0.003, 0.032, 0.008)),
            shape("Top", "cube", "Dark", (0, 0.0455, 0), (0.03, 0.003, 0.008)),
            dict(shape("Lens", "quad", "Glass", (0, 0.028, 0), (0.024, 0.024, 1)), reflex=part),
        ], box((0.03, 0.047, 0.05), (0, 0.0235, 0)), grab=grip(pos=(0, 0.05, -0.02)))

    reflex = sight("TestReflex", "Test Reflex Sight", {"reticle": "tex/reticle.f45t", "reticleSize": 4,
                                                        "colors": [[0, 1, 0], [1, 0.1, 0.1]], "brightness": [0.25, 0.5, 1, 2, 4]})
    holo = sight("TestHolo", "Test Holographic Sight", {"copyFrom": "Reflex_ClassicHolosight", "holographic": True})

    scope = attachment("TestScope", "Test Scope", "optic", [
        # a high mount: the line of the scope is 75 mm over the rail, clear of a carbine's front sight
        shape("Base", "cube", "Dark", (0, 0.03, 0), (0.025, 0.06, 0.05)),
        shape("Tube", "cylinder", "Dark", (0, 0.075, 0), (0.03, 0.09, 0.03), TURN_X),
        shape("Ring", "cylinder", "Dark", (0, 0.075, -0.06), (0.036, 0.008, 0.036), TURN_X),
        dict(shape("Eyepiece", "quad", "Glass", (0, 0.075, -0.0905), (0.026, 0.026, 1)),
             scope={"objective": "Objective", "ring": "Ring", "zoom": [1, 6]}),
        shape("Objective", "quad", "Glass", (0, 0.075, 0.0905), (0.028, 0.028, 1)),
    ], box((0.036, 0.092, 0.18), (0, 0.046, 0)), footprint=(-0.025, 0.025), grab=grip(pos=(0, 0.1, 0.02)), mass=0.45)

    riser = attachment("TestRiser", "Test Riser", "other", [
        shape("Shape", "cube", "Dark", (0, 0.01, 0), (0.025, 0.02, 0.06)),
        {"name": "Top", "parent": "Body", "pos": [0, 0.02, 0], "mount": {"type": "own:TestDovetail", "length": 0.04}},
    ], box((0.025, 0.02, 0.06), (0, 0.01, 0)), grab=grip(pos=(0, 0.025, -0.02)))

    dovetail = attachment("TestDovetailBlock", "Test Dovetail Block", "other", [
        shape("Shape", "cube", "Gray", (0, 0.01, 0), (0.02, 0.02, 0.03)),
    ], box((0.02, 0.02, 0.03), (0, 0.01, 0)), mounts=["own:TestDovetail"], footprint=(-0.015, 0.015),
        grab=grip(pos=(0, 0.025, 0)))

    # on a rail under a gun +y points down, out of the rail: the grip hangs along +y
    fore = attachment("TestForegrip", "Test Foregrip", "grip", [
        shape("Shape", "cylinder", "Dark", (0, 0.05, 0), (0.028, 0.04, 0.028)),
    ], box((0.03, 0.09, 0.03), (0, 0.045, 0)), footprint=(-0.02, 0.02),
        grab={"distance": True, "points": [{"name": "Grip", "node": "Body", "copyFrom": "Foregrip_KVertForegrip", "pos": [0, 0.05, 0]}]})
    return [laser, reflex, holo, scope, riser, dovetail, fore]


def main():
    doc = {
        "format": "tubekit.items", "version": 6, "minReader": 6,
        "producer": "make_parts.py", "source": "made up for TubeKit's tests",
        "definitions": [{"kind": "mountType", "id": "TestDovetail", "name": "Test Dovetail", "template": "1913Rail"}],
        "materials": [{"id": "Dark", "color": [0.12, 0.12, 0.13], "roughness": 0.5, "metal": 0.6},
                      {"id": "Gray", "color": [0.5, 0.5, 0.5], "roughness": 0.6},
                      {"id": "Glass", "color": [0.3, 0.45, 0.5, 0.35], "roughness": 0.1, "blend": "transparent"}],
        "meshes": [],
        "sounds": [],
        "items": items(),
    }
    if os.path.isdir(OUT):
        for root, dirs, files in os.walk(OUT, topdown=False):
            for f in files:
                os.remove(os.path.join(root, f))
            for d in dirs:
                os.rmdir(os.path.join(root, d))
    os.makedirs(os.path.join(OUT, "tex"), exist_ok=True)
    with open(os.path.join(OUT, "tex", "reticle.f45t"), "wb") as f:
        f.write(texture(64, 64, reticle))
    with open(os.path.join(OUT, "items.json"), "w", encoding="utf-8", newline="\n") as f:
        f.write(json.dumps(doc, indent=2) + "\n")
    print(f"{OUT}: {len(doc['items'])} items")


if __name__ == "__main__":
    main()
