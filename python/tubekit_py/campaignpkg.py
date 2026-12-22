"""The reference checker of TubeKit's campaign file, campaigns.json format 1 (docs\\CAMPAIGNS.md), and its seed baker.

It follows src\\Campaigns\\Backend\\CampaignFile.cs, CampaignRules.cs, and CampaignSeeds.cs rule by rule and writes the
same messages, so a creator can check a file offline exactly as TubeKit will read it. tests\\campaigns\\
test_campaigns.py runs both on the same vectors and fails when they differ. Change a rule in both places, or neither.

    python -m tubekit_py.campaignpkg <campaigns.json, or its folder> [--content <listing>] [--json]
        prints every message, exit 0 when no campaign has an error. --content names the content listing that
        tubekit.py content wrote (its folder or content.json): the names of the stages' loot and enemies blocks are
        checked against the game's, as TubeKit does in the game

    python -m tubekit_py.campaignpkg bake <campaigns.json> --campaign <id> --seed <0 to 2147483646, or random>
                                     [--only-random] [--write]
        gives the campaign's stages seeds from one campaign seed, prints them, and with --write puts them in the file
        (the campaign keeps the seed as its "seed" record, which the game never reads)

Levels are checked against the table of game builds v200596 and v200599 (the same levels). In the game, TubeKit
checks them against the game's own content, and the loadouts' items and game loadouts too, which this checker cannot
see. The names of the loot and enemies blocks are checked only with --content, and the costs and item levels of loot
items only in the game.

Pure Python 3.8 or newer, standard library only.
"""
import argparse
import json
import os
import random
import re
import sys

from .itempkg import _JsonMistake, _parse, _is_whole, _is_num

FILE_NAME = "campaigns.json"
FORMAT_NAME = "tubekit.campaigns"
READER_VERSION = 1
MAX_CAMPAIGNS = 64
TOP_KEYS = ["format", "version", "minReader", "producer", "source", "gameBuild", "campaigns"]
CAMPAIGN_KEYS = ["id", "name", "description", "banner", "minPlayerLevel", "difficulty", "seed", "loadouts", "stages"]
LOADOUT_KEYS = ["id", "game", "name", "description", "picture", "price", "items", "randomized"]
OTHER_RESOURCES = ["meat", "mustard", "metal"]
ITEM_KEYS = ["item", "count"]
STAGE_KEYS = ["level", "label", "seed", "extract", "next", "keycardDoor", "loot", "enemies"]
DOOR_KEYS = ["to", "card"]

MIN_LEVEL, MAX_LEVEL, MAX_LOADOUTS, MAX_STAGES, MAX_ITEMS, MAX_COUNT = 1, 30, 12, 99, 64, 99
MAX_LEVEL_CHOICES, MAX_LABEL, MAX_SEED = 8, 40, 2147483646
RANDOM_WORD, END_WORD = "random", "end"
EXTRACT_CONTAINER, EXTRACT_EVERYTHING, EXTRACT_NONE = "container", "everything", "none"
EXTRACT_RULES = [EXTRACT_CONTAINER, EXTRACT_EVERYTHING, EXTRACT_NONE]
DIFFICULTIES = ["easy", "normal", "hard"]
CARDS = ["L0", "L1", "L2", "L3", "L4", "L5", "L6", "L7", "WRH"]
SEED_RULE = "seed must be a whole number from 0 to 2147483646, or random."
NEXT_RULE = "next must be a later stage or end."
DOOR_TO_RULE = "keycardDoor.to must be a later stage."
CARD_RULE = "keycardDoor.card must be L0 to L7 or WRH."
PRICE_RULE = "price must be a whole number of Money from 0, such as 1500."
MONEY_ONLY_RULE = ("price is Money only, like the game's own loadouts, so Meat, Mustard, and Metal cannot be part of it. "
                   'Write the Money alone, such as "price": 1500.')
OWN_PREFIX = "own:"
GAME_MODULE = "footlong.base"
INT_MAX = 2147483647

UPPER_REACH, INFECTED_REACH = "FLevel_Bunker1_UpperReach", "FLevel_Bunker1_InfectedReach"
OFFICES, WAREHOUSES, HABS = "FLevel_Bunker2_Offices", "FLevel_Bunker3_Warehouses", "FLevel_Bunker4_Habs"
STILTS, BRIDGE = "FLevel_Bunker5_Stilts", "FLevel_Bunker6_Bridge"
CAMPAIGN_LEVELS = [UPPER_REACH, INFECTED_REACH, OFFICES, WAREHOUSES, HABS, STILTS, BRIDGE]
TEST_LEVELS = ["FLevel_AntonTest1", "FLevel_RotTest", "FLevel_HallReflectionCap", "FLevel_Nathan_Test", "FLevel_Wishlist",
               "FLevel_Bunker_BigRandom", "FLevel_Bunker3_Warehouses_NoEnemies"]
DOOR_LEVELS = [UPPER_REACH, INFECTED_REACH, OFFICES, WAREHOUSES, HABS]
SHORT = {UPPER_REACH: "Upper Reach", INFECTED_REACH: "Infected Reach", OFFICES: "Offices", WAREHOUSES: "Warehouses",
         HABS: "Habs", STILTS: "Stilts", BRIDGE: "the Bridge"}

ID_CHARS = re.compile(r"^[A-Za-z0-9_]+$")
PATH_CHARS = re.compile(r"^[A-Za-z0-9_./-]+$")
CONTENT_ID = re.compile(r"^extref://[a-z0-9._-]+/[A-Za-z0-9_./-]+$")

ERROR, WARNING, INFO = "error", "warning", "info"


class _Bad(Exception):
    pass


def short(level):
    return SHORT.get(level, level)


def join(words):
    if not words:
        return ""
    if len(words) == 1:
        return words[0]
    if len(words) == 2:
        return words[0] + " and " + words[1]
    return ", ".join(words[:-1]) + ", and " + words[-1]


def capital(s):
    return s[:1].upper() + s[1:] if s else s


def _whole(v):
    return _is_whole(v) and not isinstance(v, bool)


def _text(v):
    return isinstance(v, str)


# ---------------------------------------------------------------------------------------------- items
def item_name_problem(item):
    if item.startswith(OWN_PREFIX):
        return None if ID_CHARS.match(item[len(OWN_PREFIX):]) else \
            "must name the mod's item as own:<id>, with letters, digits, and underscores."
    if item.startswith("extref://"):
        return None if CONTENT_ID.match(item) else "is not a content ID."
    return None if PATH_CHARS.match(item) and not item.startswith("/") and not item.endswith("/") else \
        "must be a game item's content path, a content ID, or own:<id>."


def item_content_id(item):
    if item.startswith(OWN_PREFIX):
        return None
    if item.startswith("extref://"):
        return item
    return "extref://" + GAME_MODULE + "/" + item


# ---------------------------------------------------------------------------------------------- seeds
M64 = (1 << 64) - 1


def _mix(z):
    z = (z + 0x9E3779B97F4A7C15) & M64
    z = ((z ^ (z >> 30)) * 0xBF58476D1CE4E5B9) & M64
    z = ((z ^ (z >> 27)) * 0x94D049BB133111EB) & M64
    return z ^ (z >> 31)


def stage_seed(campaign_seed, number):
    """stage <number>'s seed (1 for the first) from a campaign seed, as CampaignSeeds.StageSeed"""
    z = (((campaign_seed & 0xFFFFFFFF) * 0x9E3779B97F4A7C15) & M64) ^ (((number & 0xFFFFFFFF) * 0xD1B54A32D192ED03) & M64)
    return _mix(z) % (MAX_SEED + 1)


def bake(campaign_seed, count):
    return [stage_seed(campaign_seed, i + 1) for i in range(max(0, count))]


# ---------------------------------------------------------------------------------------------- reading
def _unknown(msgs, o, known, where):
    for k in o:
        if k not in known:
            msgs.append([WARNING, "%s: %s is not a field TubeKit reads, so it is left out." % (where, k)])


def _opt_text(o, key, at):
    if key not in o or o[key] is None:
        return None
    if not _text(o[key]):
        raise _Bad("%s: %s must be text." % (at, key))
    return o[key]


def _picture(msgs, f, at, what, fallback, file_exists):
    low = f.lower()
    if not (low.endswith(".png") or low.endswith(".jpg") or low.endswith(".jpeg")):
        msgs.append([WARNING, "%s: %s %s is not a PNG or JPG file. %s." % (at, what, f, fallback)])
        return
    if ".." in f or f.startswith("/") or f.startswith("\\") or ":" in f:
        msgs.append([WARNING, "%s: %s %s must be a file beside campaigns.json. %s." % (at, what, f, fallback)])
        return
    if file_exists is not None and not file_exists(f):
        msgs.append([WARNING, "%s: %s %s was not found. %s." % (at, what, f, fallback)])


def read(text, file_exists=None):
    """the file read, structure only: {"error", "version", "gameBuild", "campaigns": [spec dicts], "messages":
    [[severity, text]]}. file_exists(relative path) says whether a picture exists (None: not checked)"""
    doc = {"error": None, "version": 0, "gameBuild": None, "campaigns": [], "messages": []}
    try:
        root = _parse(text)
    except (ValueError, _JsonMistake) as e:
        doc["error"] = FILE_NAME + ": " + str(e)
        return doc
    try:
        _top(doc, root)
    except _Bad as b:
        doc["error"] = str(b)
        doc["campaigns"] = []
        doc["messages"] = []
        return doc
    ids = set()
    for i, v in enumerate(root["campaigns"]):
        c = _campaign(doc, v, i, file_exists)
        if c is None:
            continue
        if c["id"] in ids:
            doc["messages"].append([ERROR, "campaign %s: the id is used twice in this file, so this one is left out." % c["id"]])
            continue
        ids.add(c["id"])
        c["gameBuild"] = doc["gameBuild"]
        doc["campaigns"].append(c)
    return doc


def _top(doc, root):
    if not isinstance(root, dict):
        raise _Bad(FILE_NAME + ": must be an object.")
    if root.get("format") != FORMAT_NAME or not _text(root.get("format")):
        raise _Bad(FILE_NAME + ': format must be "%s".' % FORMAT_NAME)
    v = root.get("version")
    if not _whole(v) or v < 1:
        raise _Bad(FILE_NAME + ": version must be a whole number from 1.")
    doc["version"] = int(min(v, INT_MAX))
    mn = 1
    if "minReader" in root:
        m = root["minReader"]
        if not _whole(m) or m < 1:
            raise _Bad(FILE_NAME + ": minReader must be a whole number from 1.")
        mn = int(min(m, INT_MAX))
    if mn > READER_VERSION:
        raise _Bad(FILE_NAME + ": it needs TubeKit's campaign reader %d, and this TubeKit has %d. Update TubeKit." % (mn, READER_VERSION))
    g = root.get("gameBuild")
    if "gameBuild" in root and g is not None:
        if not _text(g) or g == "":
            raise _Bad(FILE_NAME + ': gameBuild must be text, such as "v200599".')
        doc["gameBuild"] = g
    for key in ("producer", "source"):
        if key in root and not _text(root[key]):
            raise _Bad(FILE_NAME + ": " + key + " must be text.")
    cs = root.get("campaigns")
    if not isinstance(cs, list):
        raise _Bad(FILE_NAME + ": campaigns must be a list.")
    if len(cs) > MAX_CAMPAIGNS:
        raise _Bad(FILE_NAME + ": campaigns must be a list of at most %d." % MAX_CAMPAIGNS)
    _unknown(doc["messages"], root, TOP_KEYS, FILE_NAME)


def _new_campaign(cid):
    return {"id": cid, "name": None, "description": "", "banner": None, "minPlayerLevel": 1, "difficulty": "normal",
            "seed": None, "loadouts": [], "stages": [], "gameBuild": None, "valid": True}


def _campaign(doc, v, index, file_exists):
    msgs = doc["messages"]
    if not isinstance(v, dict):
        msgs.append([ERROR, "campaigns[%d] must be an object, so it is left out." % index])
        return None
    idv = v.get("id")
    if not _text(idv) or not ID_CHARS.match(idv):
        msgs.append([ERROR, "campaigns[%d]: id must be letters, digits, and underscores, so it is left out." % index])
        return None
    c = _new_campaign(idv)
    at = "campaign " + c["id"]
    try:
        name = v.get("name")
        if not _text(name) or name.strip() == "":
            raise _Bad(at + ": name is missing.")
        c["name"] = name
        c["description"] = _opt_text(v, "description", at) or ""
        c["banner"] = _opt_text(v, "banner", at)
        if c["banner"] is not None:
            _picture(msgs, c["banner"], at, "banner", "TubeKit's plain banner is used", file_exists)
        if "minPlayerLevel" in v:
            ml = v["minPlayerLevel"]
            if not _whole(ml) or ml < MIN_LEVEL or ml > MAX_LEVEL:
                raise _Bad(at + ": minPlayerLevel must be a whole number from %d to %d." % (MIN_LEVEL, MAX_LEVEL))
            c["minPlayerLevel"] = int(ml)
        if "difficulty" in v:
            d = v["difficulty"]
            if not _text(d) or d not in DIFFICULTIES:
                raise _Bad(at + ": difficulty must be easy, normal, or hard.")
            c["difficulty"] = d
        if "seed" in v:
            s = v["seed"]
            if not _whole(s) or s < 0 or s > MAX_SEED:
                raise _Bad(at + ": seed must be a whole number from 0 to %d." % MAX_SEED)
            c["seed"] = int(s)
        _unknown(msgs, v, CAMPAIGN_KEYS, at)
        ls = v.get("loadouts")
        if not isinstance(ls, list) or len(ls) < 1 or len(ls) > MAX_LOADOUTS:
            raise _Bad(at + ": loadouts must be a list of 1 to %d." % MAX_LOADOUTS)
        keys = set()
        for i, lv in enumerate(ls):
            lo = _loadout(doc, lv, i, at, file_exists)
            if lo is None:
                continue
            key = lo["game"] or lo["id"]
            if key in keys:
                msgs.append([ERROR, "%s, loadout %s: it is in the list twice, so this one is left out." % (at, key)])
                continue
            keys.add(key)
            c["loadouts"].append(lo)
        if not c["loadouts"]:
            raise _Bad(at + ": no loadout is left.")
        ss = v.get("stages")
        if not isinstance(ss, list):
            raise _Bad(at + ": stages must be a list of 1 to %d." % MAX_STAGES)
        if len(ss) == 0:
            raise _Bad(at + ": stages is empty.")
        if len(ss) > MAX_STAGES:
            raise _Bad(at + ": stages must be a list of 1 to %d." % MAX_STAGES)
        for i, sv in enumerate(ss):
            c["stages"].append(_stage(doc, sv, i + 1, len(ss), at))
    except _Bad as b:
        msgs.append([ERROR, str(b)])
        c["valid"] = False
    return c


def _loadout(doc, v, index, campaign_at, file_exists):
    msgs = doc["messages"]
    if not isinstance(v, dict):
        msgs.append([ERROR, "%s: loadouts[%d] must be an object, so it is left out." % (campaign_at, index)])
        return None
    lo = {"id": None, "game": None, "name": None, "description": "", "picture": None, "price": None, "items": [],
          "randomized": False}
    if "game" in v:
        g = v["game"]
        if not _text(g) or not ID_CHARS.match(g):
            msgs.append([ERROR, "%s: loadouts[%d]: game must be a game loadout's asset name, so it is left out." % (campaign_at, index)])
            return None
        lo["game"] = g
        at = "%s, loadout %s" % (campaign_at, g)
    else:
        idv = v.get("id")
        if not _text(idv) or not ID_CHARS.match(idv):
            msgs.append([ERROR, "%s: loadouts[%d]: id must be letters, digits, and underscores, so it is left out." % (campaign_at, index)])
            return None
        lo["id"] = idv
        at = "%s, loadout %s" % (campaign_at, idv)
    try:
        if lo["game"] is not None:
            for key in ("id", "name", "description", "picture", "items", "randomized"):
                if key in v:
                    msgs.append([WARNING, "%s: %s is not read for a game loadout, so it is left out." % (at, key)])
        else:
            name = v.get("name")
            if not _text(name) or name.strip() == "":
                raise _Bad(at + ": name is missing.")
            lo["name"] = name
            lo["description"] = _opt_text(v, "description", at) or ""
            lo["picture"] = _opt_text(v, "picture", at)
            if lo["picture"] is not None:
                _picture(msgs, lo["picture"], at, "picture", "The game's plain loadout picture is used", file_exists)
            if "randomized" in v:
                if not isinstance(v["randomized"], bool):
                    raise _Bad(at + ": randomized must be true or false.")
                lo["randomized"] = v["randomized"]
            if "items" in v:
                items = v["items"]
                if lo["randomized"]:
                    raise _Bad(at + ": a loadout has items or randomized true, not both.")
                if not isinstance(items, list) or len(items) > MAX_ITEMS:
                    raise _Bad(at + ": items must be a list of at most %d." % MAX_ITEMS)
                for i, it in enumerate(items):
                    lo["items"].append(_item(doc, it, i, at))
        if "price" in v:
            lo["price"] = _price(v["price"], at)
        _unknown(msgs, v, LOADOUT_KEYS, at)
    except _Bad as b:
        msgs.append([ERROR, str(b) + " The loadout is left out."])
        return None
    return lo


def _price(p, at):
    """the price: a whole number of Money, as the game's loadouts cost"""
    if isinstance(p, dict) and any(r in p for r in OTHER_RESOURCES):
        raise _Bad(at + ": " + MONEY_ONLY_RULE)
    if not _whole(p) or p < 0 or p > INT_MAX:
        raise _Bad(at + ": " + PRICE_RULE)
    return int(p)


def _item(doc, v, index, at):
    where = "%s: items[%d]" % (at, index)
    if not isinstance(v, dict):
        raise _Bad(where + " must be an object.")
    it = v.get("item")
    if not _text(it) or it.strip() == "":
        raise _Bad(where + ".item is missing.")
    spec = {"item": it, "count": 1}
    bad = item_name_problem(it)
    if bad is not None:
        raise _Bad(where + ".item " + bad)
    if "count" in v:
        n = v["count"]
        if not _whole(n) or n < 1 or n > MAX_COUNT:
            raise _Bad("%s.count must be a whole number from 1 to %d." % (where, MAX_COUNT))
        spec["count"] = int(n)
    _unknown(doc["messages"], v, ITEM_KEYS, where)
    return spec


def _stage(doc, v, number, count, campaign_at):
    msgs = doc["messages"]
    at = "%s, stage %d" % (campaign_at, number)
    if not isinstance(v, dict):
        raise _Bad(at + ": must be an object.")
    s = {"levels": [], "label": None, "seed": None, "extract": EXTRACT_CONTAINER, "next": None, "doorTo": None,
         "doorCard": None, "loot": None, "enemies": None}
    if "level" not in v:
        raise _Bad(at + ": level is missing.")
    lv = v["level"]
    if _text(lv):
        s["levels"].append(lv)
    elif isinstance(lv, list) and 1 <= len(lv) <= MAX_LEVEL_CHOICES:
        for x in lv:
            if not _text(x):
                raise _Bad(at + ": level must be a level's asset name or a list of them.")
            if x in s["levels"]:
                raise _Bad(at + ": %s is in the level list twice." % x)
            s["levels"].append(x)
    else:
        raise _Bad(at + ": level must be a level's asset name or a list of 1 to %d." % MAX_LEVEL_CHOICES)
    s["label"] = _opt_text(v, "label", at)
    if s["label"] is not None and (s["label"].strip() == "" or len(s["label"]) > MAX_LABEL):
        raise _Bad(at + ": label must be 1 to %d characters." % MAX_LABEL)
    if "seed" in v and not (_text(v["seed"]) and v["seed"] == RANDOM_WORD):
        sv = v["seed"]
        if not _whole(sv) or sv < 0 or sv > MAX_SEED:
            raise _Bad(at + ": " + SEED_RULE)
        s["seed"] = int(sv)
    if "extract" in v:
        ex = v["extract"]
        if not _text(ex) or ex not in EXTRACT_RULES:
            raise _Bad(at + ": extract must be container, everything, or none.")
        s["extract"] = ex
    if "next" in v:
        nx = v["next"]
        if _text(nx) and nx == END_WORD:
            s["next"] = 0
        elif _whole(nx) and 1 <= nx <= count:
            s["next"] = int(nx)
        else:
            raise _Bad(at + ": " + NEXT_RULE)
    door = v.get("keycardDoor")
    if "keycardDoor" in v and door is not None:
        if not isinstance(door, dict):
            raise _Bad(at + ": keycardDoor must be an object with to and card.")
        to = door.get("to")
        if not _whole(to) or to < 1 or to > count:
            raise _Bad(at + ": " + DOOR_TO_RULE)
        s["doorTo"] = int(to)
        card = door.get("card")
        if not _text(card) or card not in CARDS:
            raise _Bad(at + ": " + CARD_RULE)
        s["doorCard"] = card
        _unknown(msgs, door, DOOR_KEYS, at + ", keycardDoor")
    for key in ("loot", "enemies"):
        if key not in v:
            continue
        if not isinstance(v[key], dict):
            msgs.append([WARNING, "%s: %s must be an object, so it is left out." % (at, key)])
            continue
        if key == "loot":
            s["loot"] = read_loot(v[key], at, msgs)
        else:
            s["enemies"] = read_enemies(v[key], at, msgs)
    _unknown(msgs, v, STAGE_KEYS, at)
    return s


# ---------------------------------------------------------------------------------------------- loot and enemies
# A stage's loot and enemies blocks, as src\Campaigns\Backend\CampaignStageFile.cs reads them: the same rules, the
# same messages, in the same order. A mistake in a block's own field leaves the block out, a mistake in one entry of
# remove, weights, add, or replace leaves that entry out.
BASE_GAME, BASE_NONE = "game", "none"
MAX_BUDGET, MAX_ENTRIES, MAX_PICK_ITEMS, MAX_ENCOUNTERS, MAX_SWAPS, MAX_SWAP_TO = 1000000, 256, 64, 32, 32, 16
MAX_HALL, MAX_FIRST = 20, 10
MAX_WEIGHT, MAX_TIMES, MAX_DENSITY, MAX_COUNT_TIMES = 1000, 100, 10, 10
LOOT_KEYS = ["base", "budget", "weather", "presets", "remove", "weights", "add"]
BUDGET_KEYS = ["total", "perRoll", "totalTimes", "perRollTimes"]
RULE_KEYS = ["place", "loot", "items"]
WEIGHT_KEYS = ["place", "loot", "items", "weight"]
ADD_KEYS = ["place", "weight", "budgetTimes", "item", "items", "loot"]
PICK_KEYS = ["id", "weight"]
ENEMY_KEYS = ["rooms", "halls", "countTimes", "replace", "civilians", "boss", "alert", "repopulate"]
ROOM_KEYS = ["chance", "encounters"]
HALL_KEYS = ["density", "min", "max", "encounters"]
ALERT_KEYS = ["pool", "first"]
SWAP_KEYS = ["from", "to"]
PRESETS = ["moreAmmo", "fewerGuns", "noExplosives", "noPowerups", "meleeOnly", "rich", "lean"]
BUDGET_PRESETS = ["rich", "lean"]
PRESET_RULE = "presets must be a list of words from moreAmmo, fewerGuns, noExplosives, noPowerups, meleeOnly, rich, and lean."
PLACES = ["any", "vendo", "firearm", "melee", "ammunition", "attachment", "explosive", "powerup", "tool", "resource",
          "security", "wearable", "belt", "chestRig", "backpack", "helmet", "cosmetic"]
PLACE_RULE = ("place must be any, vendo, firearm, melee, ammunition, attachment, explosive, powerup, tool, resource, "
              "security, wearable, belt, chestRig, backpack, helmet, or cosmetic, or a list of them.")
WEIGHT_RULE = "weight must be a number above 0, up to 1000."
LOOT_LEFT_OUT = " The loot block is left out, so the stage keeps the game's loot."
ENEMIES_LEFT_OUT = " The enemies block is left out, so the stage keeps the game's enemies."
ENTRY_LEFT_OUT = " The entry is left out."


class _Block(Exception):
    pass


class _Skip(Exception):
    pass


def game_name_problem(name):
    """None when the text names a game asset as TubeKit reads it, else the rest of "<field> ..." """
    if name.startswith(OWN_PREFIX):
        return "names a mod item, which only item and items take."
    if name.startswith("extref://"):
        return None if CONTENT_ID.match(name) else "is not a content ID."
    return None if PATH_CHARS.match(name) and not name.startswith("/") and not name.endswith("/") else \
        "must be a game asset's name, content path, or content ID."


def for_vendo(places):
    return "vendo" in places or "any" in places


def for_rooms(places):
    return any(p != "vendo" for p in places)


def _num(v):
    return _is_num(v)


def _whole_in(o, key, lo, hi, rule):
    if key not in o:
        return None
    v = o[key]
    if not _whole(v) or v < lo or v > hi:
        raise _Block(rule)
    return int(v)


def _times(o, key, rule):
    if key not in o:
        return None
    v = o[key]
    if not _num(v) or v <= 0 or v > MAX_TIMES:
        raise _Block(rule)
    return v


def _place(v, where):
    if _text(v) and v in PLACES:
        return [v]
    if isinstance(v, list) and 1 <= len(v) <= len(PLACES) and all(_text(x) and x in PLACES for x in v):
        out = []
        for x in v:
            if x not in out:
                out.append(x)
        return out
    raise _Skip(where + "." + PLACE_RULE)


def _name(v, where, own):
    if not _text(v):
        raise _Skip(where + " must be text.")
    if v.strip() == "":
        raise _Skip(where + " is missing.")
    bad = item_name_problem(v) if own else game_name_problem(v)
    if bad is not None:
        raise _Skip(where + " " + bad)
    return v


def _weight(v, where):
    if not _num(v) or v <= 0 or v > MAX_WEIGHT:
        raise _Skip(where + "." + WEIGHT_RULE)
    return v


def _picks(v, path, mx, own, msgs):
    if not isinstance(v, list) or len(v) < 1 or len(v) > mx:
        raise _Skip("%s must be a list of 1 to %d." % (path, mx))
    out = []
    for j, x in enumerate(v):
        where = "%s[%d]" % (path, j)
        if not isinstance(x, dict):
            raise _Skip(where + " must be an object.")
        if "id" not in x:
            raise _Skip(where + ".id is missing.")
        p = {"id": _name(x["id"], where + ".id", own), "weight": 1}
        if "weight" in x:
            p["weight"] = _weight(x["weight"], where)
        if any(y["id"] == p["id"] for y in out):
            raise _Skip("%s lists %s twice." % (path, p["id"]))
        _unknown(msgs, x, PICK_KEYS, where)
        out.append(p)
    return out


def read_loot(v, at, msgs):
    """a stage's loot block as a dict, or None when a mistake leaves it out"""
    lat = at + ", loot"
    lo = {"base": BASE_GAME, "total": None, "perRoll": None, "totalTimes": None, "perRollTimes": None, "weather": True,
          "presets": [], "remove": [], "weights": [], "add": []}
    try:
        if "base" in v:
            b = v["base"]
            if not _text(b) or b not in (BASE_GAME, BASE_NONE):
                raise _Block(lat + ": base must be game or none.")
            lo["base"] = b
        if "budget" in v:
            bu = v["budget"]
            if not isinstance(bu, dict):
                raise _Block(lat + ": budget must be an object of total or totalTimes, and perRoll or perRollTimes.")
            lo["total"] = _whole_in(bu, "total", 0, MAX_BUDGET, lat + ": budget.total must be a whole number from 0 to %d." % MAX_BUDGET)
            lo["perRoll"] = _whole_in(bu, "perRoll", 1, MAX_BUDGET, lat + ": budget.perRoll must be a whole number from 1 to %d." % MAX_BUDGET)
            lo["totalTimes"] = _times(bu, "totalTimes", lat + ": budget.totalTimes must be a number above 0, up to 100.")
            lo["perRollTimes"] = _times(bu, "perRollTimes", lat + ": budget.perRollTimes must be a number above 0, up to 100.")
            if lo["total"] is not None and lo["totalTimes"] is not None:
                raise _Block(lat + ": budget has total and totalTimes. Write one of them.")
            if lo["perRoll"] is not None and lo["perRollTimes"] is not None:
                raise _Block(lat + ": budget has perRoll and perRollTimes. Write one of them.")
            _unknown(msgs, bu, BUDGET_KEYS, lat + ", budget")
        if "weather" in v:
            if not isinstance(v["weather"], bool):
                raise _Block(lat + ": weather must be true or false.")
            lo["weather"] = v["weather"]
        if "presets" in v:
            ps = v["presets"]
            if not isinstance(ps, list) or any(not _text(x) or x not in PRESETS for x in ps):
                raise _Block(lat + ": " + PRESET_RULE)
            for x in ps:
                if x in lo["presets"]:
                    msgs.append([WARNING, lat + ": preset %s is in the list twice, so it counts once." % x])
                else:
                    lo["presets"].append(x)
        lists = {}
        for key in ("remove", "weights", "add"):
            if key not in v:
                continue
            x = v[key]
            if not isinstance(x, list) or len(x) > MAX_ENTRIES:
                raise _Block(lat + ": %s must be a list of at most %d." % (key, MAX_ENTRIES))
            lists[key] = x
        for i, x in enumerate(lists.get("remove", [])):
            r = _rule(x, i, "remove", lat, msgs, False)
            if r is not None:
                lo["remove"].append(r)
        for i, x in enumerate(lists.get("weights", [])):
            r = _rule(x, i, "weights", lat, msgs, True)
            if r is not None:
                lo["weights"].append(r)
        for i, x in enumerate(lists.get("add", [])):
            a = _add(x, i, lat, msgs)
            if a is not None:
                lo["add"].append(a)
    except _Block as b:
        msgs.append([ERROR, str(b) + LOOT_LEFT_OUT])
        return None
    if lo["base"] == BASE_NONE:
        if lo["remove"] or lo["weights"]:
            msgs.append([WARNING, lat + ": remove and weights change the game's loot table, and base none has none, so they are left out."])
            lo["remove"], lo["weights"] = [], []
        for p in lo["presets"]:
            if p not in BUDGET_PRESETS:
                msgs.append([WARNING, lat + ": preset %s changes the game's loot table, and base none has none, so it does nothing." % p])
        if not any(for_vendo(a["place"]) for a in lo["add"]):
            msgs.append([WARNING, lat + ": base none and no vendo entry, so the stage's VendOs stand empty."])
        if not any(for_rooms(a["place"]) for a in lo["add"]):
            msgs.append([WARNING, lat + ": base none and no entry for the rooms, so they hold no loot but junk."])
    _unknown(msgs, v, LOOT_KEYS, lat)
    return lo


def _rule(v, i, lst, lat, msgs, weighted):
    where = "%s: %s[%d]" % (lat, lst, i)
    try:
        if not isinstance(v, dict):
            raise _Skip(where + " must be an object.")
        r = {"index": i, "place": [], "loot": None, "items": None, "weight": None}
        if "place" in v:
            r["place"] = _place(v["place"], where)
        if "loot" not in v:
            raise _Skip(where + ".loot is missing.")
        r["loot"] = _name(v["loot"], where + ".loot", False)
        if "items" in v:
            r["items"] = _name(v["items"], where + ".items", False)
        if weighted:
            if "weight" not in v:
                raise _Skip(where + ".weight is missing.")
            r["weight"] = _weight(v["weight"], where)
        _unknown(msgs, v, WEIGHT_KEYS if weighted else RULE_KEYS, where)
        return r
    except _Skip as s:
        msgs.append([ERROR, str(s) + ENTRY_LEFT_OUT])
        return None


def _add(v, i, lat, msgs):
    where = "%s: add[%d]" % (lat, i)
    try:
        if not isinstance(v, dict):
            raise _Skip(where + " must be an object.")
        a = {"index": i, "place": [], "weight": 1, "budgetTimes": 1, "item": None, "loot": None, "source": None, "items": None}
        if "place" not in v:
            raise _Skip(where + ".place is missing.")
        a["place"] = _place(v["place"], where)
        if "weight" in v:
            a["weight"] = _weight(v["weight"], where)
        if "budgetTimes" in v:
            bt = v["budgetTimes"]
            if not _num(bt) or bt <= 0 or bt > MAX_TIMES:
                raise _Skip(where + ".budgetTimes must be a number above 0, up to 100.")
            a["budgetTimes"] = bt
        has_item, has_items, has_loot = "item" in v, "items" in v, "loot" in v
        if has_item and has_loot:
            raise _Skip(where + " has item and loot. Write one of them.")
        if has_item and has_items:
            raise _Skip(where + " has item and items. Write one of them.")
        if not (has_item or has_items or has_loot):
            raise _Skip(where + " needs item, items, or loot.")
        if has_item:
            a["item"] = _name(v["item"], where + ".item", True)
        if has_loot:
            a["loot"] = _name(v["loot"], where + ".loot", False)
        if has_items:
            it = v["items"]
            if _text(it) and has_loot:
                a["source"] = _name(it, where + ".items", False)
            elif isinstance(it, list):
                a["items"] = _picks(it, where + ".items", MAX_PICK_ITEMS, True, msgs)
            else:
                raise _Skip(where + ".items must be a list of items, or beside loot, the name of a game item source.")
        _unknown(msgs, v, ADD_KEYS, where)
        return a
    except _Skip as s:
        msgs.append([ERROR, str(s) + ENTRY_LEFT_OUT])
        return None


def read_enemies(v, at, msgs):
    """a stage's enemies block as a dict, or None when a mistake leaves it out"""
    eat = at + ", enemies"
    e = {"roomChance": None, "rooms": None, "hallDensity": None, "hallMin": None, "hallMax": None, "halls": None,
         "countTimes": None, "replace": [], "civilians": None, "boss": None, "repopulate": None, "alertPool": None,
         "alertFirst": None}
    try:
        rooms = halls = swaps = None
        if "rooms" in v:
            r = v["rooms"]
            if not isinstance(r, dict):
                raise _Block(eat + ": rooms must be an object of chance and encounters.")
            if "chance" in r:
                c = r["chance"]
                if not _num(c) or c < 0 or c > 1:
                    raise _Block(eat + ": rooms.chance must be a number from 0 to 1.")
                e["roomChance"] = c
            if "encounters" in r:
                rooms = r["encounters"]
                if not isinstance(rooms, list) or len(rooms) < 1 or len(rooms) > MAX_ENCOUNTERS:
                    raise _Block(eat + ": rooms.encounters must be a list of 1 to %d." % MAX_ENCOUNTERS)
            _unknown(msgs, r, ROOM_KEYS, eat + ", rooms")
        if "halls" in v:
            h = v["halls"]
            if not isinstance(h, dict):
                raise _Block(eat + ": halls must be an object of density, min, max, and encounters.")
            if "density" in h:
                d = h["density"]
                if not _num(d) or d < 0 or d > MAX_DENSITY:
                    raise _Block(eat + ": halls.density must be a number from 0 to 10.")
                e["hallDensity"] = d
            e["hallMin"] = _whole_in(h, "min", 0, MAX_HALL, eat + ": halls.min must be a whole number from 0 to %d." % MAX_HALL)
            e["hallMax"] = _whole_in(h, "max", 0, MAX_HALL, eat + ": halls.max must be a whole number from 0 to %d." % MAX_HALL)
            if e["hallMin"] is not None and e["hallMax"] is not None and e["hallMax"] < e["hallMin"]:
                raise _Block(eat + ": halls.max must be at least halls.min.")
            if "encounters" in h:
                halls = h["encounters"]
                if not isinstance(halls, list) or len(halls) < 1 or len(halls) > MAX_ENCOUNTERS:
                    raise _Block(eat + ": halls.encounters must be a list of 1 to %d." % MAX_ENCOUNTERS)
            _unknown(msgs, h, HALL_KEYS, eat + ", halls")
        if "countTimes" in v:
            ct = v["countTimes"]
            if not _num(ct) or ct < 0 or ct > MAX_COUNT_TIMES:
                raise _Block(eat + ": countTimes must be a number from 0 to 10.")
            e["countTimes"] = ct
        for key in ("civilians", "boss", "repopulate"):
            if key not in v:
                continue
            if not isinstance(v[key], bool):
                raise _Block(eat + ": %s must be true or false." % key)
            e[key] = v[key]
        if "alert" in v:
            al = v["alert"]
            if not isinstance(al, dict):
                raise _Block(eat + ": alert must be an object of pool and first.")
            if "pool" in al:
                try:
                    e["alertPool"] = _name(al["pool"], eat + ": alert.pool", False)
                except _Skip as s:
                    raise _Block(str(s))
            e["alertFirst"] = _whole_in(al, "first", 0, MAX_FIRST, eat + ": alert.first must be a whole number from 0 to %d." % MAX_FIRST)
            _unknown(msgs, al, ALERT_KEYS, eat + ", alert")
        if "replace" in v:
            swaps = v["replace"]
            if not isinstance(swaps, list) or len(swaps) > MAX_SWAPS:
                raise _Block(eat + ": replace must be a list of at most %d." % MAX_SWAPS)
        try:
            if rooms is not None:
                e["rooms"] = _picks(rooms, eat + ": rooms.encounters", MAX_ENCOUNTERS, False, msgs)
            if halls is not None:
                e["halls"] = _picks(halls, eat + ": halls.encounters", MAX_ENCOUNTERS, False, msgs)
        except _Skip as s:
            raise _Block(str(s))
        for i, x in enumerate(swaps or []):
            s = _swap(x, i, eat, e["replace"], msgs)
            if s is not None:
                e["replace"].append(s)
    except _Block as b:
        msgs.append([ERROR, str(b) + ENEMIES_LEFT_OUT])
        return None
    _unknown(msgs, v, ENEMY_KEYS, eat)
    return e


def _swap(v, i, eat, before, msgs):
    where = "%s: replace[%d]" % (eat, i)
    try:
        if not isinstance(v, dict):
            raise _Skip(where + " must be an object.")
        if "from" not in v:
            raise _Skip(where + ".from is missing.")
        s = {"index": i, "from": _name(v["from"], where + ".from", False), "to": []}
        if any(x["from"] == s["from"] for x in before):
            raise _Skip("%s: replace lists %s twice." % (eat, s["from"]))
        if "to" not in v:
            raise _Skip(where + ".to is missing.")
        s["to"] = _picks(v["to"], where + ".to", MAX_SWAP_TO, False, msgs)
        _unknown(msgs, v, SWAP_KEYS, where)
        return s
    except _Skip as s:
        msgs.append([ERROR, str(s) + ENTRY_LEFT_OUT])
        return None


def check_stage_blocks(s, sat, add):
    """the checks of a stage's blocks against its levels (CampaignStageFile.Check)"""
    bridge_only = len(s["levels"]) > 0 and all(x == BRIDGE for x in s["levels"])
    if s["loot"] is not None and bridge_only:
        add(INFO, sat + ", loot: the Bridge has no VendO and no room loot, so loot does nothing there.")
    e = s["enemies"]
    if e is None:
        return
    if bridge_only:
        add(INFO, sat + ", enemies: the Bridge has no room or hall enemies, so enemies does nothing there.")
    if e["boss"] is False and WAREHOUSES in s["levels"]:
        add(WARNING, sat + ", enemies: boss false takes out the Warehouses boss and the WRH key card it carries. "
                           "Give the card another way, or the Warehouses end room stays locked.")
    elif e["boss"] is not None and WAREHOUSES not in s["levels"]:
        add(INFO, sat + ", enemies: only Warehouses has a boss, so boss does nothing here.")


# ---------------------------------------------------------------------------------------------- the route
def next_of(c, number):
    s = c["stages"][number - 1]
    if s["next"] is not None:
        return s["next"]
    return number + 1 if number < len(c["stages"]) else 0


def check(c, msgs, level_known=None):
    """the route rules of a campaign whose shape is right, as CampaignRules.Check. A key card door on a level without
    one is taken off the stage. Returns False on an error"""
    if not c["valid"]:
        return False
    at = "campaign " + c["id"]
    count = len(c["stages"])
    ok = [True]

    def add(sev, t):
        msgs.append([sev, t])
        if sev == ERROR:
            ok[0] = False

    for n in range(1, count + 1):
        s = c["stages"][n - 1]
        sat = "%s, stage %d" % (at, n)
        for lv in s["levels"]:
            known = level_known(lv) if level_known is not None else (lv in CAMPAIGN_LEVELS or lv in TEST_LEVELS)
            if not known:
                add(ERROR, "%s: %s is not a Facility level of this game." % (sat, lv))
            elif lv in TEST_LEVELS:
                add(WARNING, "%s: %s is a test level. Use one of the seven campaign levels." % (sat, lv))
        if BRIDGE in s["levels"] and n != count:
            add(ERROR, "%s: the Bridge ends the run, so it must be the last stage." % sat)
        if s["next"] is not None and s["next"] != 0 and s["next"] <= n:
            add(ERROR, "%s: %s" % (sat, NEXT_RULE))
        if s["doorTo"] is not None and s["doorTo"] <= n:
            add(ERROR, "%s: %s" % (sat, DOOR_TO_RULE))
        nxt = next_of(c, n)
        if s["extract"] == EXTRACT_NONE and nxt == 0:
            add(ERROR, "%s: extract none with next end leaves no way home." % sat if s["next"] == 0
                else "%s: extract none on the last stage leaves no way home." % sat)
        if s["doorTo"] is not None and s["doorTo"] > n:
            without = [x for x in s["levels"] if x not in DOOR_LEVELS]
            verb = "has" if len(without) == 1 else "have"
            if len(without) == len(s["levels"]):
                add(WARNING, "%s: %s %s no key card door, so keycardDoor is left out." % (sat, capital(join([short(x) for x in without])), verb))
                s["doorTo"] = None
                s["doorCard"] = None
            elif without:
                add(WARNING, "%s: %s %s no key card door, so the door is there only when another level is picked." % (sat, capital(join([short(x) for x in without])), verb))
            if s["doorTo"] is not None and s["doorTo"] == nxt:
                add(WARNING, "%s: keycardDoor.to and next lead to the same stage." % sat)
        check_stage_blocks(s, sat, add)
    if not ok[0]:
        return False
    seen = {1}
    todo = [1]
    while todo:
        n = todo.pop()
        s = c["stages"][n - 1]
        for to in (next_of(c, n), s["doorTo"] or 0):
            if to > 0 and to not in seen:
                seen.add(to)
                todo.append(to)
    for n in range(1, count + 1):
        if n not in seen:
            add(WARNING, "%s: stage %d can never be reached." % (at, n))
    for a in range(count):
        for b in range(a + 1, count):
            x, y = c["stages"][a], c["stages"][b]
            if x["seed"] is not None and y["seed"] == x["seed"] and len(x["levels"]) == 1 and len(y["levels"]) == 1 \
                    and x["levels"][0] == y["levels"][0]:
                add(INFO, "%s: stages %d and %d are the same floor (%s, seed %d)." % (at, a + 1, b + 1, short(x["levels"][0]), x["seed"]))
    return ok[0]


def read_and_check(text, file_exists=None):
    """the file read and every campaign's route checked with the table of levels (CampaignRules.ReadAndCheck)"""
    doc = read(text, file_exists)
    if doc["error"] is not None:
        return doc
    for c in doc["campaigns"]:
        if c["valid"] and not check(c, doc["messages"]):
            c["valid"] = False
    return doc


def own_items(text):
    """the item IDs of an items.json, for checking own:<id>"""
    try:
        data = _parse(text)
        return {it.get("id") for it in data.get("items", []) if isinstance(it, dict) and _text(it.get("id"))}
    except (ValueError, _JsonMistake, AttributeError):
        return set()


def check_own_items(doc, ids):
    """own:<id> items that are not items of the package: the warning TubeKit gives in the game"""
    for c in doc["campaigns"]:
        for lo in c["loadouts"]:
            for it in lo["items"]:
                if it["item"].startswith(OWN_PREFIX) and it["item"][len(OWN_PREFIX):] not in ids:
                    doc["messages"].append([WARNING, "campaign %s, loadout %s: %s is not an item of this mod, so it is left out."
                                            % (c["id"], lo["game"] or lo["id"], it["item"])])
        for n, s in enumerate(c["stages"], 1):
            if s["loot"] is None:
                continue
            for a in s["loot"]["add"]:
                for name in [a["item"]] + [p["id"] for p in a["items"] or []]:
                    if name and name.startswith(OWN_PREFIX) and name[len(OWN_PREFIX):] not in ids:
                        doc["messages"].append([WARNING, "campaign %s, stage %d, loot: %s is not an item of this mod, so it is left out."
                                                % (c["id"], n, name)])


# ---------------------------------------------------------------------------------------------- the content listing
# the game's LootClass flags by name, as a listing's loot table entries write a class ("Weapon, Firearm")
CLASS_FLAGS = {"Any": 0, "Weapon": 0x1, "Attachment": 0x2, "Powerups": 0x4, "Tool": 0x8, "Junk": 0x10, "Security": 0x20,
               "HighValue": 0x40, "Firearm": 0x80, "MeleeWeapon": 0x100, "ExplosiveConsumeable": 0x200, "Resource": 0x400,
               "Ammunition": 0x800, "Wearable": 0x1000, "ChestRig": 0x2000, "Backpack": 0x4000, "BeltPouch": 0x8000,
               "Helmet": 0x10000, "WearableTool": 0x20000, "Cosmetic": 0x40000, "VendO": 0x40000000}
KEY_FLAGS = {"vendo": 0x40000000, "firearm": 0x80, "melee": 0x100, "ammunition": 0x800, "attachment": 0x2, "explosive": 0x200,
             "powerup": 0x4, "tool": 0x8, "resource": 0x400, "security": 0x20, "wearable": 0x1000, "belt": 0x8000,
             "chestRig": 0x2000, "backpack": 0x4000, "helmet": 0x10000, "cosmetic": 0x40000, "any": 0}


def place_matches(places, entry_class):
    """a game entry of this class is matched by a rule of these places (CampaignStageFile.Matches)"""
    if not places or "any" in places:
        return True
    return any(entry_class & KEY_FLAGS[p] for p in places)


class Listing:
    """the names of a content listing (tubekit.py content), by kind: content IDs, asset names, and IDs' last parts"""

    def __init__(self, data):
        self.kinds = data.get("kinds") or {}
        self.ids, self.names = {}, {}
        for kind, rows in self.kinds.items():
            ids, names = set(), set()
            for r in rows if isinstance(rows, list) else []:
                if not isinstance(r, dict) or not _text(r.get("id")):
                    continue
                ids.add(r["id"])
                names.add(r["id"].rsplit("/", 1)[-1])
                if _text(r.get("asset")):
                    names.add(r["asset"])
            self.ids[kind], self.names[kind] = ids, names

    def has(self, kind):
        return kind in self.kinds

    def knows(self, kind, name):
        ids = self.ids.get(kind, set())
        if name.startswith("extref://"):
            return name in ids
        if "/" in name:
            return "extref://" + GAME_MODULE + "/" + name in ids
        return "extref://" + GAME_MODULE + "/" + name in ids or name in self.names.get(kind, set())

    def asset(self, kind, name):
        """the listing's row of a name, or None"""
        for r in self.kinds.get(kind) or []:
            if isinstance(r, dict) and (r.get("asset") == name or r.get("id") == name or r.get("id") == "extref://" + GAME_MODULE + "/" + name):
                return r
        return None


def check_names(doc, listing):
    """the names of the stages' loot and enemies blocks against a content listing, as TubeKit checks them in the game.
    Kinds the listing does not hold (an older TubeKit wrote it) are not checked"""
    msgs = doc["messages"]
    if not listing.has("loot-assets"):
        msgs.append([INFO, "The content listing names no loot or enemies: an older TubeKit wrote it. "
                           "Run tubekit.py content again with this TubeKit to check those names."])
        return
    for c in doc["campaigns"]:
        if not c["valid"]:
            continue
        for n, s in enumerate(c["stages"], 1):
            at = "campaign %s, stage %d" % (c["id"], n)
            if s["loot"] is not None:
                _names_loot(s, at + ", loot", listing, msgs)
            if s["enemies"] is not None:
                _names_enemies(s["enemies"], at + ", enemies", listing, msgs)


def _parse_entry(text):
    parts = [p.strip() for p in text.split("|")]
    flags = 0
    for w in parts[0].split(","):
        flags |= CLASS_FLAGS.get(w.strip(), 0)
    return flags, parts[1] if len(parts) > 1 else "", parts[2] if len(parts) > 2 else ""


def _names_loot(s, lat, listing, msgs):
    lo = s["loot"]
    tables = []
    for lv in s["levels"]:
        row = listing.asset("facility-levels", lv)
        t = listing.asset("loot-tables", row.get("lootTable")) if row and _text(row.get("lootTable")) else None
        if t:
            tables.append((lv, [_parse_entry(e) for e in t.get("entries") or [] if _text(e)]))
    for key in ("remove", "weights"):
        for r in lo[key]:
            if not listing.knows("loot-assets", r["loot"]) and not listing.knows("items", r["loot"]):
                msgs.append([WARNING, "%s: %s[%d].loot %s is not a loot asset of this game, so the entry is left out." % (lat, key, r["index"], r["loot"])])
                continue
            if r["items"] is not None and not listing.knows("item-sources", r["items"]):
                msgs.append([WARNING, "%s: %s[%d].items %s is not an item source of this game, so the entry is left out." % (lat, key, r["index"], r["items"])])
                continue
            want_loot = r["loot"].rsplit("/", 1)[-1]
            want_src = r["items"].rsplit("/", 1)[-1] if r["items"] else None
            for lv, entries in tables:
                if not any(place_matches(r["place"], f) and l == want_loot and (want_src is None or src == want_src) for f, l, src in entries):
                    msgs.append([WARNING, "%s: %s[%d] matches no entry of the loot table of %s, so it does nothing." % (lat, key, r["index"], short(lv))])
    for a in lo["add"]:
        if a["loot"] is not None and not listing.knows("loot-assets", a["loot"]) and not listing.knows("items", a["loot"]):
            msgs.append([WARNING, "%s: add[%d].loot %s is not a loot asset of this game, so the entry is left out." % (lat, a["index"], a["loot"])])
            continue
        if a["source"] is not None and not listing.knows("item-sources", a["source"]):
            msgs.append([WARNING, "%s: add[%d].items %s is not an item source of this game, so the entry is left out." % (lat, a["index"], a["source"])])
            continue
        names = [a["item"]] if a["item"] else [p["id"] for p in a["items"] or []]
        left = 0
        for name in names:
            if name.startswith(OWN_PREFIX) or listing.knows("items", name):
                left += 1
                continue
            msgs.append([WARNING, "%s: %s is not an item of this game or an installed mod, so it is left out." % (lat, name)])
        if a["items"] and left == 0:
            msgs.append([WARNING, "%s: add[%d] has no item left, so the entry is left out." % (lat, a["index"])])


def _names_enemies(e, eat, listing, msgs):
    for key in ("rooms", "halls"):
        if e[key] is None:
            continue
        left = 0
        for p in e[key]:
            if listing.knows("enemy-encounters", p["id"]):
                left += 1
            else:
                msgs.append([WARNING, "%s: %s.encounters %s is not an enemy encounter of this game, so it is left out." % (eat, key, p["id"])])
        if left == 0:
            msgs.append([WARNING, "%s: %s.encounters has no encounter left, so the level's own are kept." % (eat, key)])
    for s in e["replace"]:
        if not listing.knows("sosig-profiles", s["from"]):
            msgs.append([WARNING, "%s: replace[%d].from %s is not a Sosig profile of this game, so the entry is left out." % (eat, s["index"], s["from"])])
            continue
        left = 0
        for p in s["to"]:
            if listing.knows("sosig-profiles", p["id"]):
                left += 1
            else:
                msgs.append([WARNING, "%s: replace[%d].to %s is not a Sosig profile of this game, so it is left out." % (eat, s["index"], p["id"])])
        if left == 0:
            msgs.append([WARNING, "%s: replace[%d] has no profile left, so the entry is left out." % (eat, s["index"])])
    if e["alertPool"] is not None and not listing.knows("sosig-pools", e["alertPool"]):
        msgs.append([WARNING, "%s: alert.pool %s is not a Sosig profile pool of this game, so the level's own is kept." % (eat, e["alertPool"])])


def load_listing(path):
    """a content listing's data from its folder or content.json, or raises OSError or ValueError"""
    p = os.path.join(path, "content.json") if os.path.isdir(path) else path
    with open(p, encoding="utf-8-sig") as f:
        data = json.load(f)
    if not isinstance(data, dict) or data.get("kind") != "tubekit-content":
        raise ValueError("%s is not a TubeKit content listing" % p)
    return data


# ---------------------------------------------------------------------------------------------- the command
def _file_of(path):
    return os.path.join(path, FILE_NAME) if os.path.isdir(path) else path


def cmd_check(a):
    path = _file_of(a.path)
    try:
        with open(path, encoding="utf-8") as f:
            text = f.read()
    except OSError as e:
        print("Cannot read %s: %s" % (path, e))
        return 2
    folder = os.path.dirname(os.path.abspath(path))
    doc = read_and_check(text, lambda rel: os.path.isfile(os.path.join(folder, rel)))
    items = os.path.join(folder, "items.json")
    if doc["error"] is None and os.path.isfile(items):
        with open(items, encoding="utf-8") as f:
            check_own_items(doc, own_items(f.read()))
    if doc["error"] is None and a.content:
        try:
            check_names(doc, Listing(load_listing(a.content)))
        except (OSError, ValueError) as e:
            print("Cannot read the content listing %s: %s" % (a.content, e))
            return 2
    if a.json:
        print(json.dumps({"error": doc["error"], "messages": doc["messages"],
                          "campaigns": [{"id": c["id"], "valid": c["valid"]} for c in doc["campaigns"]]}, indent=1))
    else:
        if doc["error"] is not None:
            print(doc["error"])
        for sev, t in doc["messages"]:
            print("%s: %s" % (sev, t))
        good = [c["id"] for c in doc["campaigns"] if c["valid"]]
        bad = [c["id"] for c in doc["campaigns"] if not c["valid"]]
        if doc["error"] is None:
            print("%d campaign(s) read: %s" % (len(good), ", ".join(good) or "none")
                  + (". Left out: " + ", ".join(bad) if bad else ""))
    return 0 if doc["error"] is None and all(c["valid"] for c in doc["campaigns"]) else 1


def cmd_bake(a):
    path = _file_of(a.path)
    with open(path, encoding="utf-8") as f:
        text = f.read()
    try:
        data = _parse(text)
    except (ValueError, _JsonMistake) as e:
        print("%s: %s" % (FILE_NAME, e))
        return 2
    camp = next((c for c in data.get("campaigns", []) if isinstance(c, dict) and c.get("id") == a.campaign), None)
    if camp is None or not isinstance(camp.get("stages"), list):
        print("No campaign %s with stages in %s." % (a.campaign, path))
        return 2
    if a.seed == RANDOM_WORD:
        seed = random.SystemRandom().randint(0, MAX_SEED)
    else:
        try:
            seed = int(a.seed)
        except ValueError:
            seed = -1
        if seed < 0 or seed > MAX_SEED:
            print("The seed must be a whole number from 0 to %d, or random." % MAX_SEED)
            return 2
    camp["seed"] = seed
    for i, s in enumerate(camp["stages"]):
        if not isinstance(s, dict):
            continue
        if a.only_random and "seed" in s and s["seed"] != RANDOM_WORD:
            continue
        s["seed"] = stage_seed(seed, i + 1)
    print("campaign %s, seed %d:" % (a.campaign, seed))
    for i, s in enumerate(camp["stages"]):
        print("  stage %d: %s" % (i + 1, s.get("seed", RANDOM_WORD) if isinstance(s, dict) else "?"))
    if a.write:
        with open(path, "w", encoding="utf-8", newline="\n") as f:
            json.dump(data, f, indent=2, ensure_ascii=False)
            f.write("\n")
        print("Written to %s." % path)
    return 0


def main(argv=None):
    argv = list(sys.argv[1:] if argv is None else argv)
    if argv and argv[0] == "bake":
        ap = argparse.ArgumentParser(prog="python -m tubekit_py.campaignpkg bake", description="stage seeds from a campaign seed")
        ap.add_argument("path")
        ap.add_argument("--campaign", required=True)
        ap.add_argument("--seed", required=True, help="0 to 2147483646, or random")
        ap.add_argument("--only-random", action="store_true", help="only the stages left random get a seed")
        ap.add_argument("--write", action="store_true", help="write the seeds into the file")
        return cmd_bake(ap.parse_args(argv[1:]))
    ap = argparse.ArgumentParser(prog="python -m tubekit_py.campaignpkg", description="check a campaigns.json file")
    ap.add_argument("path", help="campaigns.json, or the folder it is in")
    ap.add_argument("--content", help="your content listing (tubekit.py content): its folder or content.json. The names of "
                                      "the stages' loot and enemies are checked against it")
    ap.add_argument("--json", action="store_true")
    return cmd_check(ap.parse_args(argv))


if __name__ == "__main__":
    sys.exit(main())
