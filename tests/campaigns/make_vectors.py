"""Writes the shared test vectors of the campaign file (tests\\campaigns\\vectors\\) and the in-game test mod's pictures
(tests\\campaigns\\mod\\items\\). Everything is made up here.

    python make_vectors.py           writes the vectors' inputs, and expected.json from the Python checker
    python make_vectors.py --check   exit 1 when a vector's input differs from what this writes

Each vector is <name>.campaigns.json and <name>.expected.json:
    {"error": null or "campaigns.json: ...", "messages": [[severity, text], ...], "valid": [ids], "invalid": [ids],
     "stages": [[{"levels", "seed", "extract", "next", "doorTo", "doorCard", "loot", "enemies"}, ...] for each valid campaign]}
"loot" and "enemies" are the blocks as read (None when a stage has none or a mistake left it out).
A vector whose file is not JSON keeps only "error": true (the two readers' JSON errors are worded apart).
Both readers (C# and tubekit_py.campaignpkg) must give exactly the expected results. Review a changed expected.json
before keeping it: it is the record of the rules.
"""
import json
import os
import struct
import sys
import zlib

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, "..", ".."))
VECTORS = os.path.join(HERE, "vectors")
MOD_ITEMS = os.path.join(HERE, "mod", "items")
sys.path.insert(0, os.path.join(ROOT, "python"))
from tubekit_py import campaignpkg as cp  # noqa: E402

UR, IR, OF, WH, HB, ST, BR = cp.CAMPAIGN_LEVELS
HEAD = {"format": "tubekit.campaigns", "version": 1, "minReader": 1, "producer": "written by hand"}


def doc(*campaigns, **top):
    d = dict(HEAD)
    d.update(top)
    d["campaigns"] = list(campaigns)
    return d


def camp(cid, stages, loadouts=None, **more):
    c = {"id": cid, "name": cid + " name"}
    c.update(more)
    c["loadouts"] = loadouts if loadouts is not None else [{"id": "Kit", "name": "Kit"}]
    c["stages"] = stages
    return c


def st(level, **more):
    s = {"level": level}
    s.update(more)
    return s


def vectors():
    v = {}
    # a full campaign, as in the campaign docs, with a key card door, a skip, repeats, both seeds, and pictures
    v["ok_full"] = doc(camp("HabsGauntlet", [
        st(UR, seed=1804289383, extract="container", keycardDoor={"to": 3, "card": "L2"}, label="The Chasm"),
        st([UR, IR], seed="random", extract="none", next=4),
        st(HB, extract="everything"),
        st(HB, seed=1804289383),
    ], loadouts=[
        {"id": "Breacher", "name": "Breacher", "description": "A shotgun and a pocket full of slugs.", "picture": "breacher.png",
         "price": 1500,
         "items": [{"item": "Item/Belt_Civ_Machinist"}, {"item": "LootTable/FLoadout_1_ShotgunTable"},
                   {"item": "Round_12GA_2_75_LeadRoundSlug", "count": 16}, {"item": "own:Hot9Mag", "count": 2},
                   {"item": "extref://footlong.base/G17Gen3"}]},
        {"game": "FLoadout_0_Scavenger"},
        {"game": "FLoadout_1_Maintenance", "price": 0},
        {"id": "Rolled", "name": "Rolled", "randomized": True},
    ], description="Three trips through the Habs.", banner="habs_gauntlet.png", difficulty="hard", minPlayerLevel=5, seed=42),
        gameBuild="v200599")
    v["err_format"] = dict(doc(camp("A", [st(UR)])), format="tubekit.items")
    v["err_min_reader"] = dict(doc(camp("A", [st(UR)])), minReader=2)
    v["err_campaigns_not_list"] = dict(HEAD, campaigns={"id": "A"})
    v["err_version"] = dict(doc(camp("A", [st(UR)])), version=0)
    v["err_game_build"] = dict(doc(camp("A", [st(UR)])), gameBuild=200599)
    # campaign-level mistakes, each in its own campaign
    v["campaigns"] = doc(
        "not an object",
        {"id": "bad id", "name": "x", "loadouts": [], "stages": []},
        camp("NoName", [st(UR)], name=""),
        camp("Level0", [st(UR)], minPlayerLevel=0),
        camp("Level31", [st(UR)], minPlayerLevel=31),
        camp("Diff", [st(UR)], difficulty="brutal"),
        camp("Seed", [st(UR)], seed=2147483647),
        camp("Empty", []),
        camp("NoLoadouts", [st(UR)], loadouts=[]),
        camp("Fine", [st(UR)], color="red"),
        camp("Fine", [st(OF)]),
        camp("Thirteen", [st(UR)], loadouts=[{"id": "K%d" % i, "name": "K"} for i in range(13)]),
    )
    # loadout mistakes: each loadout left out, the campaign keeps the rest
    v["loadouts"] = doc(
        camp("Lo", [st(UR)], loadouts=[
            {"id": "Rich", "name": "Rich", "price": {"money": 1500, "metal": 70}},
            {"id": "Both", "name": "Both", "randomized": True, "items": [{"item": "G17Gen3"}]},
            {"id": "BadItem", "name": "BadItem", "items": [{"item": "own:Hot 9"}]},
            {"id": "BadPath", "name": "BadPath", "items": [{"item": "Item\\Belt"}]},
            {"id": "BadId", "name": "BadId", "items": [{"item": "extref://Footlong/Item"}]},
            {"id": "Zero", "name": "Zero", "items": [{"item": "G17Gen3", "count": 0}]},
            {"id": "Hundred", "name": "Hundred", "items": [{"item": "G17Gen3", "count": 100}]},
            {"id": "NoName", "name": "  "},
            {"id": "Neg", "name": "Neg", "price": -1},
            {"id": "Frac", "name": "Frac", "price": 1.5},
            {"id": "PriceList", "name": "PriceList", "price": [1]},
            {"id": "MoneyObj", "name": "MoneyObj", "price": {"money": 100}},
        ]),
        camp("Lo2", [st(UR)], loadouts=[
            {"game": "FLoadout_0_Scavenger", "name": "Renamed", "items": []},
            {"game": "FLoadout_0_Scavenger"},
            {"game": "Not a name"},
            {"name": "NoId"},
            {"id": "Keep", "name": "Keep", "price": 100, "items": [{"item": "G17Gen3", "count": 99, "slot": 1}],
             "picture": "missing_pic.png"},
            {"id": "Gif", "name": "Gif", "picture": "kit.gif"},
            7,
            {"id": "Meat", "name": "Meat", "price": {"meat": 10}},
            {"game": "FLoadout_1_Maintenance", "price": {"mustard": 5}},
            {"id": "Text", "name": "Text", "price": "1500"},
            {"id": "Big", "name": "Big", "price": 2147483648},
            {"id": "FreeZero", "name": "FreeZero", "price": 0},
        ]),
        camp("NoneLeft", [st(UR)], loadouts=[{"id": "X", "name": "X", "price": {"mustard": 99999}}]),
    )
    # stage mistakes and route rules
    v["stages"] = doc(
        camp("NegSeed", [st(UR, seed=-1)]),
        camp("WordSeed", [st(UR, seed="Random")]),
        camp("BigSeed", [st(UR, seed=2147483647)]),
        camp("TopSeed", [st(UR, seed=2147483646), st(UR, seed=0)]),
        camp("Back", [st(UR), st(UR, next=1)]),
        camp("NextSelf", [st(UR, next=1), st(UR)]),
        camp("NextFar", [st(UR, next=3), st(UR)]),
        camp("NextWord", [st(UR, next="last"), st(UR)]),
        camp("DoorBack", [st(UR), st(OF, keycardDoor={"to": 1, "card": "L1"})]),
        camp("Card", [st(UR, keycardDoor={"to": 2, "card": "L8"}), st(OF)]),
        camp("DoorShape", [st(UR, keycardDoor=[2, "L1"]), st(OF)]),
        camp("Extract", [st(UR, extract="all")]),
        camp("BridgeMid", [st(BR), st(UR)]),
        camp("BridgeLast", [st(UR), st(BR)]),
        camp("NoneLast", [st(UR), st(UR, extract="none")]),
        camp("NoneEnd", [st(UR, extract="none", next="end"), st(UR)]),
        camp("Unknown", [st("FLevel_Bunker9")]),
        camp("TestLevel", [st("FLevel_RotTest")]),
        camp("StiltsDoor", [st(ST, keycardDoor={"to": 2, "card": "L1"}), st(UR)]),
        camp("MixedDoor", [st([UR, ST, BR], keycardDoor={"to": 3, "card": "WRH"}), st(UR), st(UR)]),
        camp("SameDoor", [st(UR, keycardDoor={"to": 2, "card": "L0"}), st(UR)]),
        camp("Unreached", [st(UR, next=3), st(OF), st(HB, next="end"), st(HB)]),
        camp("SameFloor", [st(HB, seed=5), st(HB, seed=5), st([HB, OF], seed=5)]),
        camp("Blocks", [st(UR, loot={"base": "game"}, enemies={"countTimes": 1.25}), st(UR, loot=3)]),
        camp("Keys", [st(UR, music="loud", keycardDoor={"to": 2, "card": "L1", "lock": "x"}), st(OF)]),
        camp("Label", [st(UR, label="x" * 41)]),
        camp("LevelList", [st([UR, UR])]),
        camp("LevelNine", [st([UR] * 9)]),
        camp("LevelEmpty", [st([])]),
        camp("NoLevel", [{"seed": 3}]),
    )
    v["pictures"] = doc(
        camp("Pics", [st(UR)], banner="missing_banner.png"),
        camp("Bmp", [st(UR)], banner="banner.bmp"),
        camp("Up", [st(UR)], banner="../banner.png"),
        camp("Ok", [st(UR)], banner="banner.jpg"),
    )
    v["top_keys"] = dict(doc(camp("A", [st(UR)])), extra=1, producer="me", source="here")
    # a stage's loot block: entries left out one by one, blocks left out whole
    gun = {"place": "vendo", "weight": 1.5, "loot": "LP_FIrearmBase_2-6_Sparse",
           "items": [{"id": "own:Hot9", "weight": 2}, {"id": "G17Gen3"}]}
    v["loot"] = doc(camp("Loot", [
        st(OF, loot={
            "base": "game", "budget": {"totalTimes": 1.2, "perRoll": 3000}, "presets": ["moreAmmo", "rich", "moreAmmo"],
            "remove": [{"place": "firearm", "loot": "LP_FIrearmBase_2-6_Sparse", "items": "LF_Revolvers"},
                       {"loot": "own:Hot9"}, {"place": "kitchen", "loot": "LT_Squlb"}, 5, {"items": "LF_Revolvers"},
                       {"loot": 7}, {"loot": "LT_Squlb", "items": ["LF_Revolvers"]}, {"loot": "LT_Squlb", "weight": 2}],
            "weights": [{"place": ["vendo"], "loot": "LP_SoloItem", "items": "LF_GrenadeOffensiveStandard", "weight": 0.5},
                        {"loot": "LT_Squlb"}, {"loot": "LT_Squlb", "weight": 0}, {"loot": "LT_Squlb", "weight": 1001},
                        {"place": ["vendo", "any", "vendo"], "loot": "Item/PowerupCapsule_Health", "weight": 2}],
            "add": [gun,
                    {"place": ["ammunition", "vendo"], "budgetTimes": 2, "item": "own:Hot9Mag"},
                    {"place": "resource", "loot": "LT_Squlb"},
                    {"place": "any", "items": [{"id": "PowerupCapsule_Health", "weight": 3}, {"id": "extref://other.mod/Item/Thing"}]},
                    {"place": "vendo", "item": "G17Gen3", "loot": "LP_SoloItem"},
                    {"place": "vendo", "item": "G17Gen3", "items": [{"id": "G17Gen3"}]},
                    {"place": "vendo"},
                    {"item": "G17Gen3"},
                    {"place": "vendo", "items": "LF_Revolvers"},
                    {"place": "vendo", "items": []},
                    {"place": "vendo", "items": [{"id": "G17Gen3"}, {"id": "G17Gen3", "weight": 2}]},
                    {"place": "vendo", "item": "G17Gen3", "weight": 1001},
                    {"place": "vendo", "item": "G17Gen3", "budgetTimes": 0},
                    {"place": "vendo", "item": "own:Hot 9"},
                    {"place": "vendo", "item": "G17Gen3", "count": 2},
                    {"place": "vendo", "items": [{"id": "G17Gen3", "slot": 1}, {"id": "own:Hot9"}]},
                    {"place": "vendo", "items": [{"name": "G17Gen3"}]},
                    {"place": "vendo", "items": [{"id": "G17Gen3", "weight": "heavy"}]},
                    {"place": "vendo", "loot": "LP_SoloItem", "items": {"list": []}},
                    {"place": [], "item": "G17Gen3"},
                    "item"],
            "color": "red"}),
        st(UR, loot={"base": "none", "presets": ["noPowerups", "lean"], "remove": [{"loot": "LT_Squlb"}],
                     "add": [{"place": "vendo", "item": "G17Gen3"}]}),
        st(UR, loot={"base": "none", "weather": False}),
        st(UR, loot={"base": "none", "budget": {"total": 0, "perRoll": 1}, "add": [{"place": "any", "item": "G17Gen3"}]}),
        st(UR, loot={"base": "all"}),
        st(UR, loot={"budget": {"total": 5, "totalTimes": 2}}),
        st(UR, loot={"budget": {"perRoll": 5, "perRollTimes": 2}}),
        st(UR, loot={"budget": 5}),
        st(UR, loot={"budget": {"total": -1}}),
        st(UR, loot={"budget": {"total": 1000001}}),
        st(UR, loot={"budget": {"perRoll": 0}}),
        st(UR, loot={"budget": {"totalTimes": 0}}),
        st(UR, loot={"budget": {"perRollTimes": 101}}),
        st(UR, loot={"budget": {"total": 100, "perRoll": 10, "extra": 1}}),
        st(UR, loot={"weather": "yes"}),
        st(UR, loot={"presets": ["moreAmmo", "allGuns"]}),
        st(UR, loot={"presets": "rich"}),
        st(UR, loot={"remove": {}}),
        st(UR, loot={"add": list(range(257))}),
        st(UR, loot={"presets": ["lean", "lean"], "base": "plenty"}),
        st(BR, loot={}),
    ]))
    # a stage's enemies block
    v["enemies"] = doc(camp("Foes", [
        st(WH, enemies={
            "rooms": {"chance": 0.5, "encounters": [{"id": "EE_Bunker_SoSecHighLevelA", "weight": 2}, {"id": "EE_Bunker_SoSecMidLevelA"}]},
            "halls": {"density": 0.2, "min": 1, "max": 3, "encounters": [{"id": "EE_Bunker_OperatorGuardT0"}]},
            "countTimes": 1.5,
            "replace": [{"from": "SProfile_SoSecGuard_T0", "to": [{"id": "SProfile_OperatorGuard_T0"}, {"id": "SProfile_SoSecGuard_T0", "weight": 3}]},
                        {"from": "SProfile_SoSecGuard_T0", "to": [{"id": "SProfile_SoSecGuard_T1"}]},
                        {"to": [{"id": "SProfile_SoSecGuard_T1"}]},
                        {"from": "SProfile_SoSecGuard_T1", "to": []},
                        {"from": "SProfile_SoSecGuard_T2"},
                        {"from": "SProfile_SoSecGuard_T3", "to": [{"id": "own:Guard"}]},
                        {"from": "own:Guard", "to": [{"id": "SProfile_SoSecGuard_T1"}]},
                        {"from": "SProfile_SoSecGuard_T4", "to": [{"id": "SProfile_SoSecGuard_T1"}], "chance": 1},
                        3],
            "civilians": False, "boss": False, "alert": {"pool": "SPP_AlertResponseCQB", "first": 2, "max": 4},
            "repopulate": False, "waves": 3}),
        st(UR, enemies={"boss": True, "civilians": True}),
        st(UR, enemies={"rooms": []}),
        st(UR, enemies={"rooms": {"chance": 1.5}}),
        st(UR, enemies={"rooms": {"chance": "high"}}),
        st(UR, enemies={"rooms": {"encounters": []}}),
        st(UR, enemies={"rooms": {"encounters": [{"id": "EE_A"}, {"id": "EE_A"}]}}),
        st(UR, enemies={"rooms": {"encounters": [{"id": "EE_A", "weight": 0}]}}),
        st(UR, enemies={"rooms": {"encounters": [{"id": "own:A"}]}}),
        st(UR, enemies={"halls": 2}),
        st(UR, enemies={"halls": {"min": 3, "max": 2}}),
        st(UR, enemies={"halls": {"density": -1}}),
        st(UR, enemies={"halls": {"max": 21}}),
        st(UR, enemies={"halls": {"min": 1.5}}),
        st(UR, enemies={"halls": {"density": 0, "min": 0, "max": 0}, "rooms": {"chance": 0, "size": 2}}),
        st(UR, enemies={"countTimes": 11}),
        st(UR, enemies={"civilians": "no"}),
        st(UR, enemies={"repopulate": 0}),
        st(UR, enemies={"alert": 3}),
        st(UR, enemies={"alert": {"pool": "own:P"}}),
        st(UR, enemies={"alert": {"pool": 5}}),
        st(UR, enemies={"alert": {"first": 11}}),
        st(UR, enemies={"replace": {}}),
        st(UR, enemies={"replace": [{"from": "A", "to": [{"id": "B"}]}] * 33}),
        st(BR, enemies={}),
    ]))
    return v


def as_text(d):
    return json.dumps(d, indent=2, ensure_ascii=False) + "\n"


def exists(rel):
    return "missing" not in rel


def expect(text):
    d = cp.read_and_check(text, exists)
    if d["error"] is not None:
        return {"error": d["error"], "messages": [], "valid": [], "invalid": [], "stages": []}
    valid = [c for c in d["campaigns"] if c["valid"]]
    return {"error": None, "messages": d["messages"], "valid": [c["id"] for c in valid],
            "invalid": [c["id"] for c in d["campaigns"] if not c["valid"]],
            "stages": [[{"levels": s["levels"], "seed": s["seed"], "extract": s["extract"], "next": cp.next_of(c, i + 1),
                         "doorTo": s["doorTo"], "doorCard": s["doorCard"], "loot": s["loot"], "enemies": s["enemies"]}
                        for i, s in enumerate(c["stages"])] for c in valid]}


NOT_JSON = '{"format": "tubekit.campaigns", "version": 1, "campaigns": [,]}\n'
DUP_KEY = '{"format": "tubekit.campaigns", "version": 1, "version": 1, "campaigns": []}\n'


# ---------------------------------------------------------------------------------------------- pictures for the mod
def png(w, h, pixel):
    """a PNG of RGB pixels from pixel(x, y)"""
    raw = bytearray()
    for y in range(h):
        raw.append(0)
        for x in range(w):
            raw.extend(pixel(x, y))

    def chunk(kind, data):
        c = struct.pack(">I", len(data)) + kind + data
        return c + struct.pack(">I", zlib.crc32(kind + data) & 0xFFFFFFFF)
    return (b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, 2, 0, 0, 0))
            + chunk(b"IDAT", zlib.compress(bytes(raw), 9)) + chunk(b"IEND", b""))


def banner(x, y):
    """the test banner: magenta, with a green band in the middle third, so a picture of the row tells it from the panel"""
    return (40, 200, 60) if 341 <= x < 683 else (210, 30, 190)


def loadout_picture(x, y):
    return (230, 200, 20) if (x // 64 + y // 64) % 2 == 0 else (20, 120, 230)


def files():
    out = {}
    for name, d in vectors().items():
        out[os.path.join(VECTORS, name + ".campaigns.json")] = as_text(d)
    out[os.path.join(VECTORS, "err_not_json.campaigns.json")] = NOT_JSON
    out[os.path.join(VECTORS, "err_duplicate_key.campaigns.json")] = DUP_KEY
    return out


def main(argv):
    check = "--check" in argv
    bad = []
    os.makedirs(VECTORS, exist_ok=True)
    for path, text in sorted(files().items()):
        if check:
            with open(path, encoding="utf-8") as f:
                if f.read() != text:
                    bad.append(path)
            continue
        with open(path, "w", encoding="utf-8", newline="\n") as f:
            f.write(text)
        exp = expect(text)
        if os.path.basename(path).startswith("err_not_json") or os.path.basename(path).startswith("err_duplicate_key"):
            exp = {"error": True}
        with open(path.replace(".campaigns.json", ".expected.json"), "w", encoding="utf-8", newline="\n") as f:
            f.write(json.dumps(exp, indent=1, ensure_ascii=False) + "\n")
    if not check:
        os.makedirs(MOD_ITEMS, exist_ok=True)
        with open(os.path.join(MOD_ITEMS, "gauntlet_banner.png"), "wb") as f:
            f.write(png(1024, 228, banner))
        with open(os.path.join(MOD_ITEMS, "breacher.png"), "wb") as f:
            f.write(png(512, 512, loadout_picture))
        print("written: %d vectors, and the test mod's pictures" % len(files()))
        return 0
    print("vectors as written" if not bad else "differ: " + ", ".join(bad))
    return 1 if bad else 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
