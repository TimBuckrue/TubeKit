"""Writes the item package of the probe "more than one VendO" for the Levels test mod (tests\\levels\\mod\\package_vendos):
levels.json with the level "Test VendO Yard", whose own VendO stands at its VendO place and which places the game's
VendO item twice more as item spawns. The suite "levels-vendos" (SelfTestLevelVendos.cs) loads it.

    python tests\\levels\\mod\\make_package_vendos.py
"""
import json
import os

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, "package_vendos")

# the values the suite checks (SelfTestLevelVendos.cs names the same)
VENDO = "extref://footlong.base/VendO"
OWN_AT = [-4.0, 0.0, 3.0]
SECOND_AT = [0.0, 0.0, 6.0]
THIRD_AT = [4.0, 0.0, 3.0]
QUARTER = [0.0, 0.7071068, 0.0, 0.7071068]
QUARTER_BACK = [0.0, -0.7071068, 0.0, 0.7071068]
HALF_TURN = [0.0, 1.0, 0.0, 0.0]

ITEMS = {
    "format": "tubekit.items", "version": 1, "producer": "make_package_vendos", "source": "TubeKit's level test",
    "materials": [{"id": "Ground", "color": [0.42, 0.45, 0.38], "roughness": 0.95}],
    "items": [{"id": "Empty", "kind": "prop", "name": "Empty", "nodes": [{"name": "Root"}]}],
}

LEVELS = {
    "format": "tubekit.levels", "version": 2, "producer": "make_package_vendos",
    "levels": [{
        "id": "VendoYard",
        "name": "Test VendO Yard",
        "description": "Three VendOs for TubeKit's probe.",
        "spawn": {"pos": [0, 0, 4.6]},
        "vendo": {"pos": OWN_AT, "rot": QUARTER},
        "sky": {"color": [0.45, 0.62, 0.85]},
        "spawns": [
            {"kind": "item", "id": VENDO, "pos": SECOND_AT, "rot": HALF_TURN},
            {"kind": "item", "id": VENDO, "pos": THIRD_AT, "rot": QUARTER_BACK},
        ],
        "nodes": [
            {"name": "Floor", "primitive": "cube", "materials": ["Ground"], "pos": [0, -0.5, 0], "scale": [40, 1, 40],
             "colliders": [{"shape": "box", "size": [1, 1, 1]}]},
        ],
    }],
}


def main():
    os.makedirs(OUT, exist_ok=True)
    for name, data in (("items.json", ITEMS), ("levels.json", LEVELS)):
        with open(os.path.join(OUT, name), "w", encoding="utf-8", newline="\n") as f:
            json.dump(data, f, indent=1)
            f.write("\n")
    print("wrote " + OUT)


if __name__ == "__main__":
    main()
