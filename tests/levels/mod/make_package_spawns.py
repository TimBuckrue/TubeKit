"""Writes the item package of the level feature "spawns" for the Levels test mod (tests\\levels\\mod\\package_spawns):
items.json with one prop of the package, "Crate", listed in the VendO, and levels.json with the level "Test Spawn Yard"
and its spawns. The suite "levels-spawns" (SelfTestLevelSpawns.cs) loads it, and its checks name these values.

    python tests\\levels\\mod\\make_package_spawns.py

tests\\levels\\test_levels.py reads every package folder of the test mod with both readers.
"""
import json
import os

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, "package_spawns")

# the values the suite checks (SelfTestLevelSpawns.cs names the same)
TARGET = "extref://footlong.base/Item/Target_PopSteelPlate20cm"
UNKNOWN = "extref://footlong.base/TubeKitTestNoSuchItem"
TARGET_AT = [0.0, 0.05, 5.0]
CRATE_AT = [2.0, 0.26, 4.0]
UNKNOWN_AT = [-2.0, 0.1, 4.0]
SIGNAL_AT = [3.0, 0.26, 6.0]
# the target faces the start: turned half round about the vertical
HALF_TURN = [0.0, 1.0, 0.0, 0.0]

ITEMS = {
    "format": "tubekit.items", "version": 1, "producer": "make_package_spawns", "source": "TubeKit's level test",
    "materials": [
        {"id": "Ground", "color": [0.42, 0.45, 0.38], "roughness": 0.95},
        {"id": "Wood", "color": [0.62, 0.45, 0.25], "roughness": 0.8},
    ],
    "items": [{
        "id": "Crate", "kind": "prop", "name": "Spawn Test Crate", "mass": 2.0,
        "nodes": [{"name": "Box", "primitive": "cube", "materials": ["Wood"], "scale": [0.5, 0.5, 0.5],
                   "colliders": [{"shape": "box", "size": [1, 1, 1]}]}],
        "vendo": {"name": "Spawn Test Crate", "type": "misc", "folders": ["game:ToolsAndToys"],
                  "description": "A crate for TubeKit's spawn test."},
    }],
}

LEVELS = {
    "format": "tubekit.levels", "version": 2, "producer": "make_package_spawns",
    "levels": [{
        "id": "SpawnYard",
        "name": "Test Spawn Yard",
        "description": "Placed items for TubeKit's spawn test.",
        "spawn": {"pos": [0, 0, 0]},
        "vendo": {"pos": [-4.0, 0.0, 3.0], "rot": [0.0, 0.7071068, 0.0, 0.7071068]},
        "sky": {"color": [0.45, 0.62, 0.85]},
        "spawns": [
            {"kind": "item", "id": TARGET, "pos": TARGET_AT, "rot": HALF_TURN},
            {"kind": "item", "id": "Crate", "pos": CRATE_AT},
            {"kind": "item", "id": UNKNOWN, "pos": UNKNOWN_AT},
            {"kind": "item", "id": "Crate", "pos": SIGNAL_AT, "starts": "signal", "node": 1},
        ],
        "nodes": [
            {"name": "Floor", "primitive": "cube", "materials": ["Ground"], "pos": [0, -0.5, 0], "scale": [40, 1, 40],
             "colliders": [{"shape": "box", "size": [1, 1, 1]}]},
            {"name": "Signal Crate", "pos": SIGNAL_AT},
        ],
    }],
}


# the enemy arena (suite levels-enemies): a 40 m square with walls, the start in the middle facing +z
P = "extref://footlong.base/SosigProfile/"
WANDER_AT, WANDER_RADIUS = [12.0, 0.0, 0.0], 4.0
PATROL_POINTS = [[-12.0, 0.0, 4.0], [-12.0, 0.0, 12.0], [-6.0, 0.0, 12.0]]
RESPAWN_AT, RESPAWN_SECONDS = [4.0, 0.0, 6.0], 5.0
GUARD_AT = [0.0, 0.0, 14.0]
FALLBACK_AT = [8.0, 0.0, 12.0]


def wall(name, pos, scale):
    return {"name": name, "primitive": "cube", "materials": ["Wood"], "pos": pos, "scale": scale, "colliders": [{"shape": "box", "size": [1, 1, 1]}]}


ARENA = {
    "id": "EnemyArena",
    "name": "Test Enemy Arena",
    "description": "Enemies for TubeKit's spawn test.",
    "spawn": {"pos": [0, 0, 0]},
    "vendo": {"pos": [-4.0, 0.0, -3.0]},
    "sky": {"color": [0.5, 0.55, 0.65]},
    "spawns": [
        # friendly ones first: they do not fight each other or the player
        {"kind": "enemy", "id": P + "SProfile_Worker_Scientist", "pos": WANDER_AT, "team": "friendly", "behavior": "wander", "radius": WANDER_RADIUS},
        {"kind": "enemy", "id": P + "SProfile_SoSecGuard_T0", "pos": [-12.0, 0.0, 2.0], "team": "friendly", "behavior": "patrol",
         "points": PATROL_POINTS},
        {"kind": "enemy", "id": P + "SProfile_Worker_Office", "pos": RESPAWN_AT, "team": "friendly", "respawn": RESPAWN_SECONDS},
        # started by the suite: a Wander whose behavior asset is made missing, then a hostile Guard facing the start
        {"kind": "enemy", "id": P + "SProfile_Worker_Engineer", "pos": FALLBACK_AT, "team": "friendly", "behavior": "wander", "starts": "signal", "node": 5},
        {"kind": "enemy", "id": P + "SProfile_Greydog_Basic_Melee", "pos": GUARD_AT, "rot": HALF_TURN, "team": "hostile", "starts": "signal", "node": 6},
    ],
    "nodes": [
        {"name": "Floor", "primitive": "cube", "materials": ["Ground"], "pos": [0, -0.5, 0], "scale": [40, 1, 40],
         "colliders": [{"shape": "box", "size": [1, 1, 1]}]},
        wall("Wall North", [0, 1.5, 20], [40, 3, 0.5]),
        wall("Wall South", [0, 1.5, -20], [40, 3, 0.5]),
        wall("Wall East", [20, 1.5, 0], [0.5, 3, 40]),
        wall("Wall West", [-20, 1.5, 0], [0.5, 3, 40]),
        {"name": "Fallback Spawn", "pos": FALLBACK_AT},
        {"name": "Guard Spawn", "pos": GUARD_AT},
    ],
}
LEVELS["levels"].append(ARENA)


def main():
    os.makedirs(OUT, exist_ok=True)
    for name, data in (("items.json", ITEMS), ("levels.json", LEVELS)):
        with open(os.path.join(OUT, name), "w", encoding="utf-8", newline="\n") as f:
            json.dump(data, f, indent=1)
            f.write("\n")
    print("wrote " + OUT)


if __name__ == "__main__":
    main()
