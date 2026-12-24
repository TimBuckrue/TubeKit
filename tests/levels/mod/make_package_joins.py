"""Writes the item package of the joins between level features for the Levels test mod (tests\\levels\\mod\\package_joins):
items.json with the ground's material, and levels.json with the level "Test Join Yard". The suite "levels-joins"
(SelfTestLevelJoins.cs) loads it, and its checks name these values.

The join of the spawns feature and the motion feature: steel plates that wait for a signal, each on a node of its own.
  Drop Spot    a TubeKit On Signal "Drop" does spawn: the suite sends Drop
  Timed Spot   a trigger sends "Timed" 2 s after the level loads, and its On Signal does spawn
  Quiet Spot   no On Signal names it, so it never starts
  Empty Spot   an On Signal "Drop" does spawn, but no spawn waits there: nothing happens

The join of the particles feature and the motion feature: a particle system that does not play on awake.
  Campfire     an On Signal "Light" does playParticles, and one "Douse" does stopParticles: the suite sends both

    python tests\\levels\\mod\\make_package_joins.py

tests\\levels\\test_levels.py reads every package folder of the test mod with both readers.
"""
import json
import os

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, "package_joins")

# the values the suite checks (SelfTestLevelJoins.cs names the same)
TARGET = "extref://footlong.base/Item/Target_PopSteelPlate20cm"
DROP_AT = [-2.0, 0.05, 5.0]
TIMED_AT = [0.0, 0.05, 5.0]
QUIET_AT = [2.0, 0.05, 5.0]
EMPTY_AT = [4.0, 0.05, 5.0]
HALF_TURN = [0.0, 1.0, 0.0, 0.0]
DROP_NODE, TIMED_NODE, QUIET_NODE, EMPTY_NODE = 1, 2, 3, 4
CAMPFIRE_AT, CAMPFIRE_NODE = [0.0, 0.2, 9.0], 5
CAMPFIRE = {
    "main": {"duration": 1.0, "loop": True, "playOnAwake": False, "maxParticles": 200, "startLifetime": {"c": 1.5},
             "startSpeed": {"c": 1.5}, "startSize": {"c": 0.2}},
    "emission": {"rateOverTime": {"c": 40}},
    "renderer": {"material": "Spark"},
}

ITEMS = {
    "format": "tubekit.items", "version": 9, "producer": "make_package_joins", "source": "TubeKit's level test",
    "materials": [{"id": "Ground", "color": [0.42, 0.45, 0.38], "roughness": 0.95},
                  {"id": "Spark", "color": [1.0, 0.6, 0.2, 1.0], "blend": "additive", "particle": {}}],
    "items": [],
}

LEVELS = {
    "format": "tubekit.levels", "version": 2, "minReader": 2, "producer": "make_package_joins",
    "levels": [{
        "id": "JoinYard",
        "name": "Test Join Yard",
        "description": "The joins between level features, for TubeKit's tests.",
        "spawn": {"pos": [0, 0, 0]},
        "vendo": {"pos": [-4.0, 0.0, -3.0]},
        "sky": {"color": [0.45, 0.62, 0.85]},
        "nodes": [
            {"name": "Floor", "primitive": "cube", "materials": ["Ground"], "pos": [0, -0.5, 0], "scale": [40, 1, 40],
             "colliders": [{"shape": "box", "size": [1, 1, 1]}]},
            {"name": "Drop Spot", "pos": DROP_AT},
            {"name": "Timed Spot", "pos": TIMED_AT},
            {"name": "Quiet Spot", "pos": QUIET_AT},
            {"name": "Empty Spot", "pos": EMPTY_AT},
            {"name": "Campfire", "pos": CAMPFIRE_AT, "particles": CAMPFIRE},
        ],
        "spawns": [
            {"kind": "item", "id": TARGET, "pos": DROP_AT, "rot": HALF_TURN, "starts": "signal", "node": DROP_NODE},
            {"kind": "item", "id": TARGET, "pos": TIMED_AT, "rot": HALF_TURN, "starts": "signal", "node": TIMED_NODE},
            {"kind": "item", "id": TARGET, "pos": QUIET_AT, "rot": HALF_TURN, "starts": "signal", "node": QUIET_NODE},
        ],
        "triggers": [{"node": 0, "when": "load", "send": "Timed", "delay": 2}],
        "listeners": [
            {"node": DROP_NODE, "signal": "Drop", "do": "spawn"},
            {"node": TIMED_NODE, "signal": "Timed", "do": "spawn"},
            {"node": EMPTY_NODE, "signal": "Drop", "do": "spawn"},
            {"node": CAMPFIRE_NODE, "signal": "Light", "do": "playParticles"},
            {"node": CAMPFIRE_NODE, "signal": "Douse", "do": "stopParticles"},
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
