"""Writes the level of the game pictures of TubeKit 4 Weenies' moving parts page (docs\\weenies\\level-moving-parts.md):
an item package in the docs shot mod, tests\\docs\\shotmod\\items\\motion, with one level, Doors. A doorway in a
concrete wall with a door that slides aside on a signal, and a paper target that runs to and fro on a rail behind it.
The shot mod's suite docs-motion (SelfTestDocsMotion.cs) loads it, stops the door half open and the target partway, and
pictures both. Unity's built-in shapes and plain materials only, nothing of the game.

    python tests\\docs\\make_docs_motion.py
"""
import json
import math
import os

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, "shotmod", "items", "motion")


def euler(x, y, z):
    """Unity's Quaternion.Euler (z, then x, then y), in degrees"""
    cx, sx = math.cos(math.radians(x) / 2), math.sin(math.radians(x) / 2)
    cy, sy = math.cos(math.radians(y) / 2), math.sin(math.radians(y) / 2)
    cz, sz = math.cos(math.radians(z) / 2), math.sin(math.radians(z) / 2)
    return [round(v, 7) for v in (cy * sx * cz + sy * cx * sz, sy * cx * cz - cy * sx * sz, cy * cx * sz - sy * sx * cz,
                                  cy * cx * cz + sy * sx * sz)]


MATERIALS = [
    {"id": "Ground", "color": [0.42, 0.45, 0.38], "roughness": 0.9, "metal": 0},
    {"id": "Concrete", "color": [0.62, 0.62, 0.6], "roughness": 0.85, "metal": 0},
    {"id": "Door", "color": [0.36, 0.45, 0.55], "roughness": 0.5, "metal": 0},
    {"id": "Rail", "color": [0.3, 0.3, 0.32], "roughness": 0.5, "metal": 0},
    {"id": "Paper", "color": [0.86, 0.8, 0.66], "roughness": 0.9, "metal": 0},
]
BOX = [{"shape": "box", "size": [1, 1, 1]}]


def cube(name, pos, scale, mat, solid=True):
    n = {"name": name, "pos": pos, "scale": scale, "primitive": "cube", "materials": [mat]}
    if solid:
        n["colliders"] = BOX
    return n


# the node indexes SelfTestDocsMotion.cs names
DOOR, TARGET = 4, 6

LEVEL = {
    "id": "Doors", "name": "Doors", "description": "A sliding door and a target on a rail.",
    "spawn": {"pos": [0, 0, 0]}, "vendo": {"pos": [-4, 0, -3], "rot": [0, 0.3826834, 0, 0.9238795]},
    "surface": "Concrete_Solid",
    "nodes": [
        cube("Floor", [0, -0.5, 6], [30, 1, 30], "Ground"),
        cube("Wall Left", [-2.25, 1.5, 8], [2.5, 3, 0.3], "Concrete"),
        cube("Wall Right", [2.25, 1.5, 8], [2.5, 3, 0.3], "Concrete"),
        cube("Lintel", [0, 2.75, 8], [2, 0.5, 0.3], "Concrete"),
        cube("Door", [0, 1.25, 8.2], [2, 2.5, 0.1], "Door"),
        cube("Rail", [0, 1, 14], [8, 0.08, 0.08], "Rail", solid=False),
        cube("Target", [-3, 1.45, 14], [0.6, 0.8, 0.04], "Paper"),
        {"name": "Sun", "rot": euler(50, -30, 0), "light": {"type": "directional", "color": [1, 0.96, 0.9], "intensity": 1.1}},
    ],
    "motions": [
        {"node": DOOR, "length": 0.6, "starts": "signal", "tracks": [{"node": DOOR, "pos": [[0, 0, 1.25, 8.2], [0.6, 1.9, 1.25, 8.2]]}]},
        {"node": TARGET, "length": 4, "plays": "pingPong", "tracks": [{"node": TARGET, "pos": [[0, -3, 1.45, 14], [4, 3, 1.45, 14]]}]},
    ],
    # the door's TubeKit On Signal of level-signals.md: without a listener its motion waits for ever
    "listeners": [{"node": DOOR, "signal": "door open", "do": "play"}],
}


def write():
    os.makedirs(OUT, exist_ok=True)
    items = {"format": "tubekit.items", "version": 1, "producer": "make_docs_motion", "source": "TubeKit 4 Weenies", "materials": MATERIALS, "items": []}
    levels = {"format": "tubekit.levels", "version": 2, "minReader": 2, "producer": "make_docs_motion", "levels": [LEVEL]}
    for name, data in (("items.json", items), ("levels.json", levels)):
        with open(os.path.join(OUT, name), "w", encoding="utf-8", newline="\n") as f:
            json.dump(data, f, indent=1)
            f.write("\n")


if __name__ == "__main__":
    write()
    print("wrote " + OUT)
