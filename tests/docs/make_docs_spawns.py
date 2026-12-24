"""Writes the level of the spawn pages' game pictures (docs\\weenies\\level-items.md, level-enemies.md): one item package
in the docs shot mod, tests\\docs\\shotmod\\items\\spawns, with the level Range: Yard as make_docs_levels.py writes it,
with the table, the AK-74 and its magazine, and the two steel targets of level-items.md, and the Wanderers and the
Patrol of level-enemies.md. The suite docs-spawns (SelfTestDocsSpawns.cs) loads it, for its run only.

The enemies are on the Friendly team here, so they wander and patrol for the pictures instead of coming for the
camera. The page's Greydog Guard is left out for the same reason.

    python tests\\docs\\make_docs_spawns.py
"""
import json
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import make_docs_levels as yard  # noqa: E402

FOLDER = os.path.join(yard.ITEMS, "spawns")
P = "extref://footlong.base/SosigProfile/"
AK74 = "extref://footlong.base/AK74"
MAGAZINE = "extref://footlong.base/AK74Magazine_545x39_Bakelite30rd"
TARGETS = ["extref://footlong.base/Item/Target_PopSteelClassicNoReset", "extref://footlong.base/Item/Target_PopSteelPlate20cm"]
HALF_TURN = [0, 1, 0, 0]
SIDEWAYS = [0, 0, 0.7071068, 0.7071068]

MATERIALS = yard.MATERIALS + [{"id": "Wood", "color": [0.36, 0.25, 0.16], "roughness": 0.8, "metal": 0}]


def level():
    lv = yard.level(False)
    lv["id"] = "Range"
    lv["name"] = "Range"
    lv["description"] = "Yard with a shooting table, steel targets, and enemies."
    lv.pop("picture", None)
    lv["nodes"] = yard.nodes(False) + [
        {"name": "Table", "pos": [0, 0.45, 2], "scale": [1.6, 0.9, 0.8], "primitive": "cube", "materials": ["Wood"], "colliders": yard.BOX},
    ]
    lv["spawns"] = [
        {"kind": "item", "id": AK74, "pos": [-0.3, 1.0, 2.2], "rot": SIDEWAYS},
        {"kind": "item", "id": MAGAZINE, "pos": [0.4, 1.0, 1.8], "rot": SIDEWAYS},
    ] + [{"kind": "item", "id": t, "pos": [-1.5 + 4 * k, 0, 7.5 + 1.5 * k], "rot": HALF_TURN} for k, t in enumerate(TARGETS)] + [
        {"kind": "enemy", "id": P + "SProfile_Greydog_Basic_Melee", "pos": [8, 0, 10], "team": "friendly", "behavior": "wander",
         "radius": 4, "count": 3},
        {"kind": "enemy", "id": P + "SProfile_SoSecGuard_T0", "pos": [-6, 0, 9], "team": "friendly", "behavior": "patrol",
         "points": [[-6, 0, 13.5], [1, 0, 14.5], [-6, 0, 3]]},
    ]
    return lv


def write():
    os.makedirs(FOLDER, exist_ok=True)
    items = yard.items_json()
    items["producer"] = "tests\\docs\\make_docs_spawns.py"
    items["source"] = "TubeKit 4 Weenies, the spawn pages"
    items["materials"] = MATERIALS
    levels = {"format": "tubekit.levels", "version": 2, "minReader": 1, "producer": "tests\\docs\\make_docs_spawns.py", "levels": [level()]}
    for name, data in (("items.json", items), ("levels.json", levels)):
        with open(os.path.join(FOLDER, name), "w", encoding="utf-8", newline="\n") as f:
            json.dump(data, f, indent=1)
            f.write("\n")
    return FOLDER


if __name__ == "__main__":
    print("wrote " + write())
