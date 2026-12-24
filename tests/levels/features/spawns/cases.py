"""The vectors of the level feature "spawns" (make_vectors.py writes them into tests\\levels\\vectors\\spawns).

Each kind of spawn has its cases here, under its own heading. A later kind adds its own cases file
(tests\\levels\\features\\<its feature>\\cases.py) and changes nothing here.
"""
import copy

from make_vectors import FLOOR, ITEMS, level, top

# items.json with two items of the package: Crate takes the mod's own content ID, Marked gives its own
SPAWN_ITEMS = copy.deepcopy(ITEMS)
SPAWN_ITEMS["items"] = [
    {"id": "Crate", "kind": "prop", "name": "Crate", "nodes": [{"name": "Box", "colliders": [{"shape": "box", "size": [0.5, 0.5, 0.5]}]}]},
    {"id": "Marked", "kind": "prop", "name": "Marked", "contentId": "extref://yourname.yard/Item/Marked",
     "nodes": [{"name": "Ball", "colliders": [{"shape": "sphere", "radius": 0.1}]}]},
]

STEEL = "extref://footlong.base/Item/Target_PopSteelPlate20cm"
TURN = [0, 0.7071068, 0, 0.7071068]
PLATE = {"name": "Plate Spawn", "pos": [2, 1, 3]}


def item(iid, pos=(0, 0, 0), **over):
    s = {"kind": "item", "id": iid, "pos": list(pos)}
    s.update(over)
    return s


GREYDOG = "extref://footlong.base/SosigProfile/SProfile_Greydog_Basic_Melee"


def enemy(pos=(0, 0, 5), **over):
    s = {"kind": "enemy", "id": GREYDOG, "pos": list(pos)}
    s.update(over)
    return s


def spawn_level(lid, spawns, nodes=None, **over):
    return level(lid, spawns=spawns, nodes=nodes or [FLOOR], **over)


CASES = {
    # ------------------------------------------------------------------ the list and the fields every spawn has
    "ok_none": {
        "levels": top([level("Empty", spawns=[])], version=2),
        "expected": {"error": None, "levels": ["Empty"], "skipped": [], "warnings": []},
    },
    "ok_starts": {
        "items": SPAWN_ITEMS,
        "levels": top([spawn_level("Starts", [
            item(STEEL, (1, 0, 2), rot=TURN),
            item(STEEL, (2, 1, 3), starts="signal", node=1),
            item("Crate", (0, 0.25, 1), starts="load", node=0),
        ], nodes=[FLOOR, PLATE])], version=2),
        "expected": {"error": None, "levels": ["Starts"], "skipped": [], "warnings": []},
    },
    # the join with the motion feature: a listener's action word "spawn" (SpawnsFeature.SignalWords) is read by the
    # motion feature's readers, and kept, on the node of a spawn that waits and on a node with none
    "ok_signal_spawn": {
        "items": SPAWN_ITEMS,
        "levels": top([spawn_level("OnSignal", [
            item(STEEL, (2, 1, 3), starts="signal", node=1),
        ], nodes=[FLOOR, PLATE, {"name": "Empty Spot", "pos": [4, 0, 3]}],
            triggers=[{"node": 0, "when": "load", "send": "Drop", "delay": 2}],
            listeners=[{"node": 1, "signal": "Drop", "do": "spawn"}, {"node": 2, "signal": "Drop", "do": "spawn"}])], version=2),
        "expected": {"error": None, "levels": ["OnSignal"], "skipped": [], "warnings": []},
    },
    "warn_unknown_kind": {
        "items": SPAWN_ITEMS,
        "levels": top([spawn_level("Future", [
            {"kind": "hologram", "whatever": 1},
            item(STEEL, (1, 0, 2)),
        ])], version=9),
        "expected": {"error": None, "levels": ["Future"], "skipped": [], "warnings": [
            "Future: spawns[0].kind: \"hologram\" is not a kind of spawn this TubeKit knows, so the spawn is left out.",
        ]},
    },
    "skips": {
        "items": SPAWN_ITEMS,
        "levels": top([
            spawn_level("Good", [item(STEEL)]),
            spawn_level("NotList", {"kind": "item"}),
            spawn_level("NotObject", ["item"]),
            spawn_level("NoKind", [{"id": STEEL, "pos": [0, 0, 0]}]),
            spawn_level("KindNumber", [{"kind": 3, "id": STEEL, "pos": [0, 0, 0]}]),
            spawn_level("NoPos", [{"kind": "item", "id": STEEL}]),
            spawn_level("PosShort", [item(STEEL, (0, 0))]),
            spawn_level("RotBad", [item(STEEL, rot=[0, 0, 0, 2])]),
            spawn_level("StartsBad", [item(STEEL, starts="shot")]),
            spawn_level("SignalNoNode", [item(STEEL, starts="signal")]),
            spawn_level("NodeNegative", [item(STEEL, node=-1)]),
            spawn_level("NodeText", [item(STEEL, node="Floor")]),
            spawn_level("NodeMissing", [item(STEEL, starts="signal", node=5)]),
            spawn_level("TooMany", [item(STEEL)] * 257),
        ], version=2),
        "expected": {"error": None, "levels": ["Good"], "skipped": [
            ["NotList", "spawns: must be a list."],
            ["NotObject", "spawns[0]: must be an object."],
            ["NoKind", "spawns[0].kind: is required."],
            ["KindNumber", "spawns[0].kind: must be text."],
            ["NoPos", "spawns[0].pos: is required."],
            ["PosShort", "spawns[0].pos: must be 3 numbers."],
            ["RotBad", "spawns[0].rot: must be a rotation: 4 numbers of length 1."],
            ["StartsBad", "spawns[0].starts: must be one of load or signal."],
            ["SignalNoNode", "spawns[0].node: is required when starts is signal."],
            ["NodeNegative", "spawns[0].node: must be 0 or more."],
            ["NodeText", "spawns[0].node: must be a whole number."],
            ["NodeMissing", "spawns[0].node: the level has no node 5."],
            ["TooMany", "spawns: a level has at most 256 spawns."],
        ], "warnings": []},
    },

    # ------------------------------------------------------------------ the kind "item"
    "ok_items": {
        "items": SPAWN_ITEMS,
        "levels": top([spawn_level("Range", [
            item(STEEL, (1, 0, 5)),
            item("extref://yourname.othermod/Item/Barrel", (-1, 0, 5)),
            item("Crate", (0, 0.25, 2), rot=TURN),
            item("Marked", (0.5, 1, 2)),
            # the game's own IDs may hold spaces
            item("extref://footlong.base/Sosig Spawn Gun", (1, 1, 2)),
        ])], version=2),
        "expected": {"error": None, "levels": ["Range"], "skipped": [], "warnings": []},
    },
    "warn_item_not_in_package": {
        "items": SPAWN_ITEMS,
        "levels": top([spawn_level("Missing", [item("Crate"), item("Barrel", (1, 0, 0)), item("Marked", (2, 0, 0))])], version=2),
        "expected": {"error": None, "levels": ["Missing"], "skipped": [], "warnings": [
            "Missing: spawns[1].id: items.json has no item Barrel, so the spawn is left out.",
        ]},
    },
    "skips_item": {
        "items": SPAWN_ITEMS,
        "levels": top([
            spawn_level("Good", [item("Crate")]),
            spawn_level("NoId", [{"kind": "item", "pos": [0, 0, 0]}]),
            spawn_level("EmptyId", [item("")]),
            spawn_level("IdNumber", [item(7)]),
            spawn_level("IdSpace", [item("extref://footlong.base/PopSteel ")]),
            spawn_level("IdBare", [item("extref://")]),
            spawn_level("IdDash", [item("Pop-Steel")]),
        ], version=2),
        "expected": {"error": None, "levels": ["Good"], "skipped": [
            ["NoId", "spawns[0].id: is required."],
            ["EmptyId", "spawns[0].id: must not be empty."],
            ["IdNumber", "spawns[0].id: must be text."],
            ["IdSpace", "spawns[0].id: must be a full content ID that starts with extref://, or the ID of an item in items.json."],
            ["IdBare", "spawns[0].id: must be a full content ID that starts with extref://, or the ID of an item in items.json."],
            ["IdDash", "spawns[0].id: must be a full content ID that starts with extref://, or the ID of an item in items.json."],
        ], "warnings": []},
    },

    # ------------------------------------------------------------------ the kind "enemy"
    "ok_enemies": {
        "levels": top([spawn_level("Arena", [
            enemy(),
            enemy((3, 0, 8), rot=TURN, team="hostile", behavior="wander", radius=12, count=3, respawn=30, noLoot=True),
            enemy((-3, 0, 8), team="infected", behavior="patrol", points=[[-3, 0, 8], [-3, 0, 14], [3, 0, 14]], loop="pingpong", neutral=True),
            enemy((0, 0, 10), team="friendly", starts="signal", node=0, count=8, respawn=5),
            enemy((1, 0, 10), behavior="guard", points=[[1, 0, 10], [2, 0, 10]], respawn=3600, radius=1),
            enemy((2, 0, 10), id="extref://footlong.base/SosigProfile/Melee Test"),
        ])], version=2),
        "expected": {"error": None, "levels": ["Arena"], "skipped": [], "warnings": []},
    },
    "skips_enemy": {
        "levels": top([
            spawn_level("Good", [enemy()]),
            spawn_level("NoId", [{"kind": "enemy", "pos": [0, 0, 0]}]),
            spawn_level("ShortId", [enemy(id="SProfile_Greydog_Basic_Melee")]),
            spawn_level("TeamBad", [enemy(team="neutral")]),
            spawn_level("BehaviorBad", [enemy(behavior="assault")]),
            spawn_level("CountZero", [enemy(count=0)]),
            spawn_level("CountNine", [enemy(count=9)]),
            spawn_level("CountHalf", [enemy(count=1.5)]),
            spawn_level("RadiusSmall", [enemy(radius=0.5)]),
            spawn_level("RadiusBig", [enemy(radius=51)]),
            spawn_level("LoopBad", [enemy(loop="circle")]),
            spawn_level("PatrolNoPoints", [enemy(behavior="patrol")]),
            spawn_level("PatrolOnePoint", [enemy(behavior="patrol", points=[[0, 0, 0]])]),
            spawn_level("PointBad", [enemy(behavior="patrol", points=[[0, 0, 0], [1, 0]])]),
            spawn_level("PointsMany", [enemy(behavior="patrol", points=[[0, 0, k] for k in range(33)])]),
            spawn_level("RespawnSmall", [enemy(respawn=2)]),
            spawn_level("RespawnBig", [enemy(respawn=4000)]),
            spawn_level("RespawnNegative", [enemy(respawn=-1)]),
            spawn_level("NeutralText", [enemy(neutral="yes")]),
            spawn_level("NoLootNumber", [enemy(noLoot=1)]),
            spawn_level("TooManyEnemies", [enemy(count=8)] * 8 + [enemy()]),
        ], version=2),
        "expected": {"error": None, "levels": ["Good"], "skipped": [
            ["NoId", "spawns[0].id: is required."],
            ["ShortId", "spawns[0].id: must be a Sosig profile's full content ID that starts with extref://."],
            ["TeamBad", "spawns[0].team: must be one of auto, hostile, friendly, or infected."],
            ["BehaviorBad", "spawns[0].behavior: must be one of guard, wander, or patrol."],
            ["CountZero", "spawns[0].count: must be from 1 to 8."],
            ["CountNine", "spawns[0].count: must be from 1 to 8."],
            ["CountHalf", "spawns[0].count: must be a whole number."],
            ["RadiusSmall", "spawns[0].radius: must be from 1 to 50."],
            ["RadiusBig", "spawns[0].radius: must be from 1 to 50."],
            ["LoopBad", "spawns[0].loop: must be one of loop or pingpong."],
            ["PatrolNoPoints", "spawns[0].points: a patrol needs at least 2 points."],
            ["PatrolOnePoint", "spawns[0].points: a patrol needs at least 2 points."],
            ["PointBad", "spawns[0].points[1]: must be 3 numbers."],
            ["PointsMany", "spawns[0].points: a patrol has at most 32 points."],
            ["RespawnSmall", "spawns[0].respawn: must be 0, or from 5 to 3600."],
            ["RespawnBig", "spawns[0].respawn: must be 0, or from 5 to 3600."],
            ["RespawnNegative", "spawns[0].respawn: must be 0 or more."],
            ["NeutralText", "spawns[0].neutral: must be true or false."],
            ["NoLootNumber", "spawns[0].noLoot: must be true or false."],
            ["TooManyEnemies", "spawns: a level has at most 64 enemies, counted with count."],
        ], "warnings": []},
    },
}
