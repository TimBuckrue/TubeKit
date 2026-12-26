"""The reader and checker of TubeKit's template sheet format, tubekit.template version 1 (docs\\TEMPLATE_SHEET.md).

A sheet describes one game item that a package names as a template (a gun, a magazine, or a round), read from the
author's own game by `tubekit.py templates`: its objects with their places and boxes, the roles and points the run time
finds on it, and the values a package can change. It describes the author's own game and is never shipped.

The C# reader of TubeKit for Unity (unity\\com.retubed.tubekit\\Editor\\Model\\TemplateSheet.cs) follows the same rules
in the same order with the same messages. tests\\sheets\\test_sheets.py runs both on the same vectors and fails when they
differ. Change a rule in both places, or neither.

    python -m tubekit_py.sheet <file.template.json>   prints what the sheet holds, exit 0 when it reads

As a module: read(text) returns {"error": None or "<path>: <what>.", "errorPath": None or path, "sheet": dict or None}.
read_file(path) does the same for a file. Pure Python 3.8 or newer, standard library only.
"""
import json
import math
import sys

FORMAT_NAME = "tubekit.template"
READER_VERSION = 1
SUFFIX = ".template.json"
KINDS = ["firearm", "magazine", "round", "melee", "muzzleDevice"]
SHAPES = ["box", "sphere", "capsule", "mesh"]
# how firearm.motions moves an object
MOTION_TYPES = ["rotation", "linear", "scale"]
# the roles of firearm.parts and the points of firearm.points, as the item package format names them
ROLES = ["frame", "slide", "bolt", "barrel", "trigger", "hammer", "safety", "selector", "slideStop", "magazineCatch",
         "chargingHandle", "dustCover", "stock", "recoilSpring", "extractor",
         "boltHandle", "latch", "ejector", "breechBlock", "cylinder", "crane", "actionLock", "pump"]
# TubeKit's kinds of a gun's action that a gun can be built on (firearm.kind)
GUN_KINDS = ["selfLoading", "pump", "boltAction", "breakAction", "rollingBlock", "revolver"]
POINTS = ["muzzle", "action", "mainGrip", "foreGrip", "stock"]
RAIL = "rail:"
HEADER = ["tubekit", "retubed", "game", "unity", "written"]
# the first line of a sheet's Markdown page: the packagers know the page by it
MD_MARKER = "<!-- tubekit.template:"


class SheetError(Exception):
    def __init__(self, path, what):
        super().__init__(f"{path}: {what}.")
        self.path = path


def _fail(path, what):
    raise SheetError(path, what)


def _pairs(pairs):
    seen = set()
    for k, _ in pairs:
        if k in seen:
            raise ValueError(f'the key "{k}" appears twice in one object')
        seen.add(k)
    return dict(pairs)


def _no_constant(name):
    raise ValueError(f"{name} is not a number JSON allows")


def _finite(text):
    v = float(text)
    if not math.isfinite(v):
        raise ValueError(f"the number {text} is out of range")
    return v


def _is_num(v):
    return isinstance(v, (int, float)) and not isinstance(v, bool) and math.isfinite(v)


def _is_whole(v):
    return _is_num(v) and (isinstance(v, int) or (float(v).is_integer() and abs(v) < 9e15))


def _nums(v, n):
    return isinstance(v, list) and len(v) == n and all(_is_num(x) for x in v)


def _vec(o, key, path, n, default):
    v = o.get(key)
    if v is None and default is not None:
        return list(default)
    if not _nums(v, n):
        _fail(path, f"must be {n} numbers")
    return [float(x) for x in v]


def _rot(o, key, path):
    v = o.get(key)
    if v is None:
        return [0.0, 0.0, 0.0, 1.0]
    if not _nums(v, 4) or abs(math.sqrt(sum(x * x for x in v)) - 1.0) > 0.01:
        _fail(path, "must be 4 numbers of length 1")
    return [float(x) for x in v]


def _bool(o, key, path, default):
    v = o.get(key)
    if v is None:
        return default
    if not isinstance(v, bool):
        _fail(path, "must be true or false")
    return v


def _text_or_null(o, key, path):
    v = o.get(key)
    if v is not None and not isinstance(v, str):
        _fail(path, "must be text or null")
    return v


def _num_or_null(o, key, path):
    v = o.get(key)
    if v is not None and not _is_num(v):
        _fail(path, "must be a number or null")
    return None if v is None else float(v)


def _texts(o, key, path):
    v = o.get(key)
    if v is None:
        return []
    if not isinstance(v, list) or not all(isinstance(x, str) for x in v):
        _fail(path, "must be a list of text")
    return list(v)


def _nonneg(o, key, path):
    v = o.get(key)
    if not _is_num(v) or v < 0:
        _fail(path, "must be a number, 0 or more")
    return float(v)


def _box(v, path):
    if v is None:
        return None
    if not isinstance(v, dict):
        _fail(path, "must be an object or null")
    center = _vec(v, "center", path + ".center", 3, None)
    size = v.get("size")
    if not _nums(size, 3) or any(x < 0 for x in size):
        _fail(path + ".size", "must be 3 numbers, 0 or more")
    return {"center": center, "size": [float(x) for x in size]}


def _place(v, path):
    """a place with no object: {pos, rot}, or null"""
    if v is None:
        return None
    if not isinstance(v, dict):
        _fail(path, "must be an object or null")
    return {"pos": _vec(v, "pos", path + ".pos", 3, None), "rot": _rot(v, "rot", path + ".rot")}


def _path_or_null(o, key, path, paths):
    v = o.get(key)
    if v is not None and (not isinstance(v, str) or v not in paths):
        _fail(path, "must name an object's path or be null")
    return v


def _collider(c, path):
    if not isinstance(c, dict):
        _fail(path, "must be an object")
    shape = c.get("shape")
    if shape not in SHAPES:
        _fail(path + ".shape", "must be box, sphere, capsule, or mesh")
    out = {"shape": shape, "center": _vec(c, "center", path + ".center", 3, [0, 0, 0]), "size": None, "radius": 0.0,
           "height": 0.0, "axis": 1, "box": None, "convex": False}
    if shape == "box":
        size = c.get("size")
        if not _nums(size, 3) or any(x < 0 for x in size):
            _fail(path + ".size", "must be 3 numbers, 0 or more")
        out["size"] = [float(x) for x in size]
    elif shape == "sphere":
        out["radius"] = _nonneg(c, "radius", path + ".radius")
    elif shape == "capsule":
        out["radius"] = _nonneg(c, "radius", path + ".radius")
        out["height"] = _nonneg(c, "height", path + ".height")
        axis = c.get("axis")
        if axis is not None:
            if not _is_whole(axis) or int(axis) not in (0, 1, 2):
                _fail(path + ".axis", "must be 0, 1, or 2")
            out["axis"] = int(axis)
    else:
        out["box"] = _box(c.get("box"), path + ".box")
        out["convex"] = _bool(c, "convex", path + ".convex", False)
    out["trigger"] = _bool(c, "trigger", path + ".trigger", False)
    out["enabled"] = _bool(c, "enabled", path + ".enabled", True)
    return out


def _objects(top):
    objs = top.get("objects")
    if not isinstance(objs, list) or not objs:
        _fail("objects", "must be a list with at least one object")
    out, paths = [], set()
    for i, o in enumerate(objs):
        p = f"objects[{i}]"
        if not isinstance(o, dict):
            _fail(p, "must be an object")
        name = o.get("name")
        if not isinstance(name, str):
            _fail(p + ".name", "must be text")
        path = o.get("path")
        if not isinstance(path, str):
            _fail(p + ".path", "must be text")
        if i == 0 and path != "":
            _fail(p + ".path", 'the first object is the root, with the path ""')
        if i > 0 and path == "":
            _fail(p + ".path", "must not be empty below the root")
        if path in paths:
            _fail(p + ".path", "appears twice")
        parent = o.get("parent")
        if i == 0 and parent is not None:
            _fail(p + ".parent", "the root has no parent")
        if i > 0 and (not isinstance(parent, str) or parent not in paths):
            _fail(p + ".parent", "must name an object listed before it")
        ob = {"name": name, "path": path, "parent": parent,
              "pos": _vec(o, "pos", p + ".pos", 3, [0, 0, 0]), "rot": _rot(o, "rot", p + ".rot"),
              "scale": _vec(o, "scale", p + ".scale", 3, [1, 1, 1]),
              "active": _bool(o, "active", p + ".active", True), "drawn": _bool(o, "drawn", p + ".drawn", False),
              "byName": _bool(o, "byName", p + ".byName", True), "box": _box(o.get("box"), p + ".box")}
        cols = o.get("colliders")
        if cols is None:
            cols = []
        if not isinstance(cols, list):
            _fail(p + ".colliders", "must be a list")
        ob["colliders"] = [_collider(c, f"{p}.colliders[{j}]") for j, c in enumerate(cols)]
        paths.add(path)
        out.append(ob)
    return out, paths


def _object_map(top, key):
    v = top.get(key)
    if v is None:
        return {}
    if not isinstance(v, dict):
        _fail(key, "must be an object")
    return v


def _paths(s, key, path, paths):
    v = s.get(key)
    if v is None:
        return []
    if not isinstance(v, list) or not all(isinstance(x, str) and x in paths for x in v):
        _fail(path, "must be a list of object paths")
    return list(v)


def _firearm(s, paths):
    return {"class": _text_or_null(s, "class", "firearm.class"), "action": _text_or_null(s, "action", "firearm.action"),
            "kind": _text_or_null(s, "kind", "firearm.kind"),
            "fireModes": _texts(s, "fireModes", "firearm.fireModes"), "calibers": _texts(s, "calibers", "firearm.calibers"),
            "fits": _texts(s, "fits", "firearm.fits"),
            "actionMoves": _paths(s, "actionMoves", "firearm.actionMoves", paths),
            "muzzleMoves": _paths(s, "muzzleMoves", "firearm.muzzleMoves", paths),
            "muzzleMounts": None if s.get("muzzleMounts") is None else _texts(s, "muzzleMounts", "firearm.muzzleMounts"),
            "motions": _motions(s, paths),
            "hands": _hands(s)}


def _motions(s, paths):
    """a role -> how the game moves its objects, each motion from 0 (at rest) to 1; None in a sheet of TubeKit 1.1.1 or older"""
    v = s.get("motions")
    if v is None:
        return None
    if not isinstance(v, dict):
        _fail("firearm.motions", "must be an object")
    out = {}
    for role, lst in v.items():
        p = "firearm.motions." + role
        if not isinstance(lst, list):
            _fail(p, "must be a list")
        motions = []
        for i, x in enumerate(lst):
            q = f"{p}[{i}]"
            if not isinstance(x, dict):
                _fail(q, "must be an object")
            path = x.get("path")
            if not isinstance(path, str) or path not in paths:
                _fail(q + ".path", "must name an object's path")
            if x.get("type") not in MOTION_TYPES:
                _fail(q + ".type", "must be rotation, linear, or scale")
            m = {"path": path, "type": x["type"], "end": _vec(x, "end", q + ".end", 3, None), "keys": []}
            keys = x.get("keys")
            if keys is not None:
                if not isinstance(keys, list):
                    _fail(q + ".keys", "must be a list")
                for j, k in enumerate(keys):
                    r = f"{q}.keys[{j}]"
                    if not isinstance(k, dict):
                        _fail(r, "must be an object")
                    at = k.get("at")
                    if not _is_num(at) or at < 0 or at > 1:
                        _fail(r + ".at", "must be a number from 0 to 1")
                    m["keys"].append({"at": float(at), "move": _vec(k, "move", r + ".move", 3, None)})
            m["additive"] = _bool(x, "additive", q + ".additive", False)
            m["positions"] = None
            pos = x.get("positions")
            if pos is not None:
                if not isinstance(pos, list) or len(pos) < 2:
                    _fail(q + ".positions", "must be a list of two or more names")
                for j, name in enumerate(pos):
                    if not isinstance(name, str) or not name:
                        _fail(f"{q}.positions[{j}]", "must be a name")
                m["positions"] = list(pos)
            motions.append(m)
        out[role] = motions
    return out


# which hand may work a control, as the item package's firearm.hands names it
HAND_CHOICES = ["both", "left", "right", "none"]


def _hands(s):
    """firearm.hands: each control the template has to the hand that may work it, None in a sheet of TubeKit 1.1 or older"""
    v = s.get("hands")
    if v is None:
        return None
    if not isinstance(v, dict):
        _fail("firearm.hands", "must be an object")
    for k, x in v.items():
        if x not in HAND_CHOICES:
            _fail("firearm.hands." + k, "must be both, left, right, or none")
    return dict(v)


def _magazine(s, paths):
    out = {"fit": _text_or_null(s, "fit", "magazine.fit"), "calibers": _texts(s, "calibers", "magazine.calibers"),
           "container": _text_or_null(s, "container", "magazine.container"),
           "arrangement": _text_or_null(s, "arrangement", "magazine.arrangement")}
    n = s.get("containers")
    if n is None:
        n = 1
    if not _is_whole(n) or n < 0:
        _fail("magazine.containers", "must be a whole number, 0 or more")
    out["containers"] = int(n)
    out["topRound"] = _place(s.get("topRound"), "magazine.topRound")
    out["perRound"] = _place(s.get("perRound"), "magazine.perRound")
    out["follower"] = _path_or_null(s, "follower", "magazine.follower", paths)
    out["spring"] = _path_or_null(s, "spring", "magazine.spring", paths)
    out["shownRounds"] = _paths(s, "shownRounds", "magazine.shownRounds", paths)
    stacks = s.get("stacks")
    if stacks is None:
        stacks = []
    if not isinstance(stacks, list):
        _fail("magazine.stacks", "must be a list of lists of places")
    out["stacks"] = []
    for i, st in enumerate(stacks):
        p = f"magazine.stacks[{i}]"
        if not isinstance(st, list):
            _fail(p, "must be a list of places")
        places = []
        for j, x in enumerate(st):
            if not isinstance(x, dict):
                _fail(f"{p}[{j}]", "must be an object")
            places.append(_place(x, f"{p}[{j}]"))
        out["stacks"].append(places)
    out["column"] = _column(s.get("column"))
    return out


def _num(o, key, path, default):
    v = o.get(key)
    if v is None:
        return default
    if not _is_num(v):
        _fail(path, "must be a number")
    return float(v)


def _count(o, key, path, default):
    v = o.get(key)
    if v is None:
        return default
    if not _is_whole(v) or v < 0:
        _fail(path, "must be a whole number, 0 or more")
    return int(v)


def _column(v):
    """the first round list's numbers that place its rounds and its follower, or null (a sheet of TubeKit 1.1 or older)"""
    if v is None:
        return None
    p = "magazine.column"
    if not isinstance(v, dict):
        _fail(p, "must be an object or null")
    out = {"spacing": _num(v, "spacing", p + ".spacing", 0.0),
           "axis": _vec(v, "axis", p + ".axis", 3, [0, -1, 0]),
           "curveAxis": _vec(v, "curveAxis", p + ".curveAxis", 3, [0, 0, 1]),
           "curvature": _num(v, "curvature", p + ".curvature", 0.0),
           "straight": _num(v, "straight", p + ".straight", 0.0),
           "roundLength": _bool(v, "roundLength", p + ".roundLength", False),
           "doubleAngle": _num(v, "doubleAngle", p + ".doubleAngle", 0.0),
           "startSide": _bool(v, "startSide", p + ".startSide", False),
           "straightRounds": _count(v, "straightRounds", p + ".straightRounds", 0),
           "blendRounds": _count(v, "blendRounds", p + ".blendRounds", 1),
           "capacity": _count(v, "capacity", p + ".capacity", 0),
           "visibleRounds": _count(v, "visibleRounds", p + ".visibleRounds", 0),
           "followerMoves": _bool(v, "followerMoves", p + ".followerMoves", False),
           "followerRest": _place(v.get("followerRest"), p + ".followerRest"),
           "followerParent": _place(v.get("followerParent"), p + ".followerParent"),
           "followerOffset": _num(v, "followerOffset", p + ".followerOffset", 0.0),
           "followerPose": _place(v.get("followerPose"), p + ".followerPose") or {"pos": [0.0, 0.0, 0.0], "rot": [0.0, 0.0, 0.0, 1.0]},
           "followerByLastRound": _bool(v, "followerByLastRound", p + ".followerByLastRound", False),
           "dummies": _count(v, "dummies", p + ".dummies", 0),
           "dummyStart": _count(v, "dummyStart", p + ".dummyStart", 0)}
    return out


def _round(s, paths):
    out = {"caliber": _text_or_null(s, "caliber", "round.caliber"),
           "projectile": _text_or_null(s, "projectile", "round.projectile")}
    for k in ("live", "spent"):
        v = s.get(k)
        if v is None:
            v = []
        if not isinstance(v, list) or not all(isinstance(x, str) and x in paths for x in v):
            _fail("round." + k, "must be a list of object paths")
        out[k] = list(v)
    out["liveBox"] = _box(s.get("liveBox"), "round.liveBox")
    out["spentBox"] = _box(s.get("spentBox"), "round.spentBox")
    for k in ("pressurePSI", "recoilMultiplier", "damageMultiplier", "dragMultiplier"):
        out[k] = _num_or_null(s, k, "round." + k)
    return out


def _melee(s, paths):
    """a melee weapon: its blades by index with their objects, frames, sizes, and colliders, its grab points, whether
    its grab point is its root, and its blunt parts' colliders"""
    blades = s.get("blades")
    if blades is None:
        blades = []
    if not isinstance(blades, list):
        _fail("melee.blades", "must be a list of blades")
    out = {"blades": []}
    for i, b in enumerate(blades):
        p = f"melee.blades[{i}]"
        if not isinstance(b, dict):
            _fail(p, "must be an object")
        n = b.get("index")
        if not _is_whole(n) or n < 0:
            _fail(p + ".index", "must be a whole number, 0 or more")
        out["blades"].append({"index": int(n), "path": _path_or_null(b, "path", p + ".path", paths),
                              "pos": _vec(b, "pos", p + ".pos", 3, None), "rot": _rot(b, "rot", p + ".rot"),
                              "length": _num_or_null(b, "length", p + ".length"), "width": _num_or_null(b, "width", p + ".width"),
                              "sharpness": _num_or_null(b, "sharpness", p + ".sharpness"), "point": _bool(b, "point", p + ".point", False),
                              "colliders": _paths(b, "colliders", p + ".colliders", paths)})
    out["grabPoints"] = _paths(s, "grabPoints", "melee.grabPoints", paths)
    out["gripOnRoot"] = _bool(s, "gripOnRoot", "melee.gripOnRoot", False)
    blunts = s.get("blunts")
    if blunts is None:
        blunts = []
    if not isinstance(blunts, list):
        _fail("melee.blunts", "must be a list of lists of object paths")
    out["blunts"] = [_paths({"x": x}, "x", f"melee.blunts[{i}]", paths) for i, x in enumerate(blunts)]
    return out


def _muzzle_device(s, paths):
    """a muzzle device: the mount types its thread fits, its bore in millimeters, its mounts' object names, and whether
    it suppresses"""
    return {"mountTypes": _texts(s, "mountTypes", "muzzleDevice.mountTypes"), "bore": _num_or_null(s, "bore", "muzzleDevice.bore"),
            "mounts": _texts(s, "mounts", "muzzleDevice.mounts"), "suppressed": _bool(s, "suppressed", "muzzleDevice.suppressed", False)}


def _sounds(top, paths):
    """a gun's or magazine's sound sets: each where its object names it, its class and name, and its sounds by field"""
    v = top.get("sounds")
    if v is None:
        return []
    if not isinstance(v, list):
        _fail("sounds", "must be a list")
    out = []
    for i, x in enumerate(v):
        p = f"sounds[{i}]"
        if not isinstance(x, dict):
            _fail(p, "must be an object")
        path = x.get("path")
        if not isinstance(path, str) or path not in paths:
            _fail(p + ".path", "must name an object's path")
        snd = {"path": path}
        for k in ("component", "field", "kind", "profile"):
            if not isinstance(x.get(k), str):
                _fail(p + "." + k, "must be text")
            snd[k] = x[k]
        ev = x.get("events")
        if not isinstance(ev, dict):
            _fail(p + ".events", "must be an object")
        for k, e in ev.items():
            if not isinstance(e, str) or not e:
                _fail(p + ".events." + k, "must be text that is not empty")
        snd["events"] = dict(ev)
        out.append(snd)
    return out


def _check(top):
    if not isinstance(top, dict):
        _fail("top", "the sheet must be a JSON object")
    if top.get("format") != FORMAT_NAME:
        _fail("format", f'must be "{FORMAT_NAME}"')
    version = top.get("version")
    if not _is_whole(version) or version < 1:
        _fail("version", "must be a whole number, 1 or more")
    mr = top.get("minReader")
    if mr is None:
        mr = 1
    if not _is_whole(mr) or mr < 1:
        _fail("minReader", "must be a whole number, 1 or more")
    if mr > READER_VERSION:
        _fail("minReader", f"this sheet needs a newer TubeKit (template sheet format {int(mr)})")
    s = {"format": FORMAT_NAME, "version": int(version), "minReader": int(mr)}
    for k in ("id", "contentId"):
        v = top.get(k)
        if not isinstance(v, str) or not v:
            _fail(k, "must be text that is not empty")
        s[k] = v
    kind = top.get("kind")
    if kind not in KINDS:
        _fail("kind", "must be firearm, magazine, round, melee, or muzzleDevice")
    s["kind"] = kind
    name = top.get("name")
    if name is not None and not isinstance(name, str):
        _fail("name", "must be text")
    s["name"] = name or ""
    for k in HEADER:
        s[k] = _text_or_null(top, k, k)
    s["objects"], paths = _objects(top)
    roles = _object_map(top, "roles")
    for k, v in roles.items():
        if not isinstance(v, str) or v not in paths:
            _fail("roles." + k, "must name an object's path")
    s["roles"] = dict(roles)
    points = {}
    for k, v in _object_map(top, "points").items():
        p = "points." + k
        if not isinstance(v, dict):
            _fail(p, "must be an object")
        points[k] = {"path": _path_or_null(v, "path", p + ".path", paths), "pos": _vec(v, "pos", p + ".pos", 3, None),
                     "rot": _rot(v, "rot", p + ".rot"), "bindable": _bool(v, "bindable", p + ".bindable", False)}
    s["points"] = points
    values = {}
    for k, v in _object_map(top, "values").items():
        if v is not None and not _is_num(v):
            _fail("values." + k, "must be a number or null")
        values[k] = None if v is None else float(v)
    s["values"] = values
    for k in KINDS:
        s[k] = None
    sec = top.get(kind)
    if not isinstance(sec, dict):
        _fail(kind, f"must be an object for a {kind} sheet")
    s[kind] = {"firearm": _firearm, "magazine": _magazine, "round": _round, "melee": _melee, "muzzleDevice": _muzzle_device}[kind](sec, paths)
    s["sounds"] = _sounds(top, paths)
    s["problems"] = _texts(top, "problems", "problems")
    return s


def read(text):
    """a sheet's text -> {"error", "errorPath", "sheet"}"""
    if isinstance(text, bytes):
        text = text.decode("utf-8")
    if text.startswith("﻿"):
        text = text[1:]
    try:
        top = json.loads(text, object_pairs_hook=_pairs, parse_constant=_no_constant, parse_float=_finite)
    except ValueError as e:
        return {"error": f"not valid JSON: {e}.", "errorPath": "json", "sheet": None}
    try:
        return {"error": None, "errorPath": None, "sheet": _check(top)}
    except SheetError as e:
        return {"error": str(e), "errorPath": e.path, "sheet": None}


def read_file(path):
    try:
        with open(path, "rb") as f:
            data = f.read()
    except OSError as e:
        return {"error": f"file: cannot be read ({e.strerror or e}).", "errorPath": "file", "sheet": None}
    try:
        return read(data)
    except UnicodeDecodeError:
        return {"error": "not valid JSON: the file is not UTF-8.", "errorPath": "json", "sheet": None}


# ---- helpers for readers -----------------------------------------------------------------------------------------
def role_of(sheet, path):
    """the roles whose object is at the path, in the sheet's order"""
    return [k for k, v in sheet["roles"].items() if v == path]


def euler(rot):
    """a rotation [x, y, z, w] as Unity's Euler angles in degrees (z, then x, then y), each from 0 to 360"""
    x, y, z, w = rot
    sx = max(-1.0, min(1.0, 2.0 * (w * x - y * z)))
    ax = math.degrees(math.asin(sx))
    if abs(sx) > 0.99999:
        # gimbal lock: y and z share one turn, given to y
        ay = math.degrees(math.atan2(2.0 * (w * y - x * z), 1.0 - 2.0 * (y * y + z * z)))
        az = 0.0
    else:
        ay = math.degrees(math.atan2(2.0 * (w * y + x * z), 1.0 - 2.0 * (x * x + y * y)))
        az = math.degrees(math.atan2(2.0 * (w * z + x * y), 1.0 - 2.0 * (x * x + z * z)))
    return [round(a % 360.0, 3) % 360.0 for a in (ax, ay, az)]


def is_sheet_name(name):
    return name.lower().endswith(SUFFIX)


def is_sheet_page(path):
    """true when the file is a sheet's Markdown page (its first line is the marker)"""
    try:
        with open(path, "rb") as f:
            head = f.read(200)
    except OSError:
        return False
    return head.lstrip(b"\xef\xbb\xbf").startswith(MD_MARKER.encode("ascii"))


def main(argv=None):
    argv = sys.argv[1:] if argv is None else argv
    if len(argv) != 1:
        print("usage: python -m tubekit_py.sheet <file.template.json>")
        return 2
    r = read_file(argv[0])
    if r["error"]:
        print("FAIL " + r["error"])
        return 1
    s = r["sheet"]
    print(f"{s['id']} ({s['kind']}): {len(s['objects'])} objects, {len(s['roles'])} roles, {len(s['points'])} points, "
          f"{len(s['values'])} values, {len(s['problems'])} problems")
    return 0


if __name__ == "__main__":
    sys.exit(main())
