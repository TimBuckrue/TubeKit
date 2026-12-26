"""The reference validator of TubeKit's item package format, versions 1 to 9 (docs\\ITEM_PACKAGE.md).

It follows src\\Items\\Backend\\PackageReader.cs rule by rule and writes the same messages, so a converter can check a
package exactly as TubeKit will read it. tests\\items\\test_items.py runs both on the same vectors and fails when they
differ. Change a rule in both places, or neither. Owner: the Items module (it lives in tubekit_py so the converter can
call it on every package it writes: tubekit_py.itempkg.read_folder).

    python -m tubekit_py.itempkg <package folder>   prints what TubeKit would read, exit 0 when the package is readable

As a module: read(json_text, file_size) returns a dict:
    {"error": None or "items.json: <path>: <what>", "errorPath": None or path, "version": int,
     "items": [ids], "skipped": [[key, reason], ...], "warnings": [text, ...], "definitions": [dicts],
     "itemData": [the items read, as dicts], "skins": [the skins read, as dicts], "skippedSkins": [[key, reason], ...]}
file_size(rel_path) gives a file's size in bytes, or -1 when it is missing. None means files are not checked.

Pure Python 3.8 or newer, standard library only.
"""
import json
import math
import os
import re
import sys

FORMAT_NAME = "tubekit.items"
READER_VERSION = 10
MESH_FILE = "meshes.bin"
NOT_SUPPORTED = "This kind is not supported by this TubeKit version."
KINDS = ["prop", "attachment", "round", "magazine", "firearm_from_template", "gloves", "melee", "muzzleDevice"]
# format 2's kinds made from a game item of the same kind, and format 7's glove
TEMPLATE_KINDS = ["round", "magazine", "firearm_from_template", "gloves", "melee", "muzzleDevice"]
# format 10: a melee weapon, made from a game melee item
MELEE_KIND = "melee"
MELEE_VERSION = 10
MELEE_HIDES = ["all", "none"]
# format 10: a muzzle device, made from a game muzzle device
MUZZLE_DEVICE_KIND = "muzzleDevice"
GLOVES_KIND = "gloves"
GLOVES_VERSION = 7
GLOVE_MATERIAL_FIELDS = ["base", "normal", "packed", "color", "normalScale"]
GLOVE_MATERIAL_IGNORED = ["emissionMap", "roughness", "metal", "emission", "cutout", "twoSided", "blend", "tiling", "offset"]
# format 8: skins on the game's items
SKINS_VERSION = 8
SKIN_MODES = ["overlay", "replace"]
GAME_PARTS_VERSION = 8
GAME_PART_FIELDS = ["item", "part", "colliders"]
SKIN_MATERIAL_FIELDS = ["material", "mode", "base", "normal", "packed", "color", "normalScale"]
# format 8: a gun's muzzleMounts and muzzleThreadLength, and a node's mountCover
MUZZLE_MOUNTS_VERSION = 8
MUZZLE_MOUNT = "muzzle"
MOUNT_COVER_FIELDS = ["mount", "whileMounted"]
COVER_STATES = ["hide", "show"]
MAX_THREAD_LENGTH = 0.1
# format 8: a gun's hands, which hand may work each of its controls
CONTROL_HANDS_VERSION = 8
HAND_CONTROLS = ["magazineRelease", "slideRelease", "slideLock", "carrierRelease", "safety", "selector", "actionLock", "cylinderRelease", "ejector", "hammer"]
HAND_CHOICES = ["both", "left", "right", "none"]
# format 8: a bound part's own motion, the roles that take one, and each one's positions in this order
PART_MOTION_VERSION = 8
MOTION_TYPES = ["rotation", "linear"]
MOTION_AXES = ["x", "y", "z"]
MOTION_POSITIONS = {"trigger": ["rest", "pulled"], "hammer": ["down", "back"], "safety": ["fire", "safe"],
                    "selector": ["safe", "semi", "burst", "auto"], "slideStop": ["down", "up"], "magazineCatch": ["rest", "pressed"]}
MAX_MOTION_TURN = 360.0
MAX_MOTION_MOVE = 0.5
RESERVED_KINDS = []
DEFINITION_KINDS = ["caliber", "magazineFit", "mountType"]
PART_ROLES = ["frame", "slide", "bolt", "barrel", "trigger", "hammer", "safety", "selector", "slideStop", "magazineCatch",
              "chargingHandle", "dustCover", "stock", "recoilSpring", "extractor",
              "boltHandle", "latch", "ejector", "breechBlock", "cylinder", "crane", "actionLock", "pump"]
POINT_NAMES = ["muzzle", "action", "well", "mainGrip", "foreGrip", "stock"]
FORE_GRIP_POINT = "foreGrip"
MOST_FORE_GRIPS = 9


def extra_fore_grip(point):
    """the hold an extra fore grip point names (2 to 9), else 0: foreGrip2 is 2 (TubeKit 1.4.0)"""
    if not isinstance(point, str) or len(point) != len(FORE_GRIP_POINT) + 1 or not point.startswith(FORE_GRIP_POINT):
        return 0
    n = ord(point[-1]) - ord("0")
    return n if 2 <= n <= MOST_FORE_GRIPS else 0
RAIL_POINT = "rail:"
WELL_ENTRY_POINT = "wellEntry"
ACTION_ROLES = ["slide", "bolt", "barrel", "breechBlock", "cylinder", "crane"]
MAGAZINE_HIDES = ["body", "all", "none"]
FIREARM_HIDES = ["all", "bound"]
COLLIDER_SOURCES = ["nodes", "template"]
TEMPLATE_IGNORED = ["recoilMass", "drag", "angularDrag", "gravity", "kinematic", "toggles", "grab", "attachment"]
ROLES = ["attachPoint", "mountTrigger", "muzzle", "magazine", "ejection"]
SOUND_EVENTS = ["attach", "detach", "impact"]
BLENDS = ["opaque", "transparent", "additive"]
# format 9: a material's lit, vertexColors, decal, and particle, what each is in a warning, and the particle object's fields
MATERIALS_VERSION = 9
MATERIAL_NINE_FIELDS = ["lit", "vertexColors", "decal", "particle"]
MATERIAL_NINE_WHAT = ["a lit transparent material", "vertex colors", "a decal's draw order", "a particle material"]
MAX_DECAL_ORDER = 30
# format 9: a magazine's top round on the template's fit, and its stack's lean (degrees, at most this either way)
TOP_AND_LEAN_VERSION = 9
MAX_LEAN = 45.0
PARTICLE_LOOK_FIELDS = ["flipbookBlending", "cameraFade"]
SHAPES = ["box", "sphere", "capsule", "convexMesh"]
GRAB_SHAPES = ["point", "edge"]
HAND_SIDES = ["both", "left", "right"]
ATTACHMENT_KINDS = ["laserlight", "optic", "grip", "muzzle", "other"]
VENDO_TYPES = ["firearm", "magazine", "round", "attachment", "explosive", "melee", "tool", "misc"]
PRIMITIVES = ["sphere", "cube", "cylinder", "quad", "capsule"]
LIGHT_TYPES = ["spot", "point"]
BUTTONS = ["secondary", "primary", "trigger"]
PICATINNY = "extref://footlong.base/1913Rail"
HAND_BASES = ["game", "rest"]
HANDS_VERSION = 3
STEPS_AND_RAILS_VERSION = 4
HUB_VERSION = 5
PARTS_VERSION = 6
PART_FIELDS = ["laser", "reflex", "scope", "mount"]
MIN_UNLOCK_LEVEL, MAX_UNLOCK_LEVEL, MAX_PRICE, FACILITY_WALLET = 1, 30, 30000, 5000
ALL_LEVELS = "all"
HUB_LEFT_OUT = "The item stays out of the Hub and the Facility."
# format 5: hub.price's mistake on a prop or an attachment with no price (it has no template to take one from)
PRICE_REQUIRED = "is required for a prop or an attachment, with at least one of meat, mustard, and metal."
JOINT_NAMES_TEXT = "palm, thumb1 to thumb4, index1 to index5, middle1 to middle5, ring1 to ring5, or little1 to little5"
INT_MAX = 2147483647
FLOAT_MAX = 3.4028234663852886e38
ID_CHARS = re.compile(r"^[A-Za-z0-9_]+$")
_MISSING = object()


class Mistake(Exception):
    def __init__(self, path, what):
        super().__init__(path + ": " + what)
        self.path = path
        self.what = what


class _JsonMistake(Exception):
    pass


# ---------------------------------------------------------------------------------------------- JSON
def _pairs(pairs):
    d = {}
    for k, v in pairs:
        if k in d:
            raise _JsonMistake('the key "%s" appears twice in one object' % k)
        d[k] = v
    return d


def _const(name):
    raise _JsonMistake("a number out of range")


def _parse(text):
    if text.startswith("﻿"):
        text = text[1:]
    v = json.loads(text, object_pairs_hook=_pairs, parse_constant=_const)
    _finite(v)
    return v


def _finite(v):
    if isinstance(v, float) and (math.isinf(v) or math.isnan(v)):
        raise _JsonMistake("a number out of range")
    if isinstance(v, list):
        for x in v:
            _finite(x)
    elif isinstance(v, dict):
        for x in v.values():
            _finite(x)


def _is_num(v):
    return isinstance(v, (int, float)) and not isinstance(v, bool)


def _is_whole(v):
    if not _is_num(v):
        return False
    if isinstance(v, int):
        return True
    return v.is_integer() and abs(v) < 9e15


def _kind_name(v):
    return "null" if v is None else "true or false" if isinstance(v, bool) else "a number" if _is_num(v) else \
        "text" if isinstance(v, str) else "a list" if isinstance(v, list) else "an object"


# ---------------------------------------------------------------------------------------------- read
def read(text, file_size=None):
    doc = {"error": None, "errorPath": None, "version": 0, "minReader": 1, "producer": "", "source": "",
           "materials": [], "meshes": [], "sounds": [], "items": [], "skipped": [], "warnings": [], "itemData": [],
           "definitions": [], "skins": [], "skippedSkins": []}
    try:
        root = _parse(text)
    except _JsonMistake as e:
        return _fail(doc, "json", "not valid JSON: " + str(e) + ".")
    except ValueError as e:
        return _fail(doc, "json", "not valid JSON: " + str(e) + ".")
    try:
        _top(doc, root, file_size)
    except Mistake as m:
        return _fail(doc, m.path, m.what)
    used = set()
    for n, jv in enumerate(root["items"]):
        key = "items[%d]" % n
        iid = None
        if isinstance(jv, dict):
            idv = jv.get("id")
            if isinstance(idv, str) and ID_CHARS.match(idv):
                iid = idv
        if iid is not None:
            if iid in used:
                doc["skipped"].append([key, "id: another item already has the id " + iid + "."])
                continue
            used.add(iid)
        try:
            it = _item(doc, jv, n, file_size)
            if it is not None:
                doc["items"].append(it["id"])
                doc["itemData"].append(it)
        except Mistake as m:
            doc["skipped"].append([iid if iid is not None else key, m.path + ": " + m.what])
    _unused_definitions(doc)
    _skins(doc, root, file_size)
    return doc


def _fail(doc, path, what):
    doc["error"] = "items.json: " + (what if path == "json" else path + ": " + what)
    doc["errorPath"] = path
    doc["items"] = []
    doc["itemData"] = []
    doc["skipped"] = []
    doc["definitions"] = []
    doc["skins"] = []
    doc["skippedSkins"] = []
    return doc


def _top(doc, root, file_size):
    if not isinstance(root, dict):
        raise Mistake("json", "the file must hold one object.")
    fmt = root.get("format")
    if fmt is None:
        raise Mistake("format", "is required.")
    if not isinstance(fmt, str) or fmt != FORMAT_NAME:
        raise Mistake("format", 'must be "' + FORMAT_NAME + '".')
    doc["version"] = _req_int(root, "version", "version", 1, INT_MAX)
    doc["minReader"] = _opt_int(root, "minReader", "minReader", 1, INT_MAX, 1)
    if doc["minReader"] > READER_VERSION:
        raise Mistake("minReader", "This package needs a newer TubeKit (item package format %d)." % doc["minReader"])
    doc["producer"] = _opt_text(root, "producer", "producer") or ""
    doc["source"] = _opt_text(root, "source", "source") or ""
    items = root.get("items")
    if items is None:
        raise Mistake("items", "is required.")
    if not isinstance(items, list):
        raise Mistake("items", "must be a list.")
    bin_size = -2
    for n, m in enumerate(_opt_list(root, "materials", "materials")):
        doc["materials"].append(_material(doc, m, "materials[%d]" % n, file_size))
    meshes = _opt_list(root, "meshes", "meshes")
    if meshes and file_size is not None:
        bin_size = file_size(MESH_FILE)
    for n, m in enumerate(meshes):
        doc["meshes"].append(_mesh(doc, m, "meshes[%d]" % n, bin_size))
    for n, s in enumerate(_opt_list(root, "sounds", "sounds")):
        doc["sounds"].append(_sound(doc, s, "sounds[%d]" % n, file_size))
    defs = _opt_list(root, "definitions", "definitions")
    if defs and doc["minReader"] < 2:
        raise Mistake("minReader", "must be 2 or more in a package with definitions.")
    for n, d in enumerate(defs):
        doc["definitions"].append(_definition(doc, d, "definitions[%d]" % n))
    if any(d["kind"] == "mountType" for d in doc["definitions"]) and doc["minReader"] < PARTS_VERSION:
        raise Mistake("minReader", "must be %d or more in a package with a mountType definition." % PARTS_VERSION)
    skins = root.get("skins")
    if skins is not None and doc["version"] >= SKINS_VERSION and not isinstance(skins, list):
        raise Mistake("skins", "must be a list.")
    if doc["minReader"] < GAME_PARTS_VERSION and _has_game_part(items):
        raise Mistake("minReader", "must be %d or more in a package with a game part." % GAME_PARTS_VERSION)


def _has_game_part(items):
    """true when a node of an item of the file has a game part (the top level's minReader rule)"""
    for it in items:
        nodes = it.get("nodes") if isinstance(it, dict) else None
        if not isinstance(nodes, list):
            continue
        for n in nodes:
            if isinstance(n, dict) and n.get("gamePart") is not None:
                return True
    return False


def _game_part(v, p):
    """a node's game part: a game item by ID, the path of an object in its prefab ("" the whole item), and its colliders"""
    _obj(v, p)
    g = {"item": _req_text(v, "item", p + ".item")}
    if not g["item"].strip() or " " in g["item"]:
        raise Mistake(p + ".item", "must be a game item's ID, such as G17Gen3, or its full content ID.")
    g["part"] = _opt_text(v, "part", p + ".part") or ""
    if g["part"].startswith("/") or g["part"].endswith("/") or "//" in g["part"]:
        raise Mistake(p + ".part", "must be the path of an object in the item, such as Slide/Barrel, or empty for the whole item.")
    g["colliders"] = _opt_bool(v, "colliders", p + ".colliders", False)
    return g


def _definition(doc, v, p):
    _obj(v, p)
    d = {"kind": _req_enum(v, "kind", p + ".kind", DEFINITION_KINDS)}
    idv = v.get("id")
    if idv is None:
        raise Mistake(p + ".id", "is required.")
    if not isinstance(idv, str) or not ID_CHARS.match(idv):
        raise Mistake(p + ".id", "must be letters, digits, and underscores.")
    d["id"] = idv
    if _find(doc["definitions"], "id", idv) is not None:
        raise Mistake(p + ".id", "another definition already has the id " + idv + ".")
    d["name"] = _req_text(v, "name", p + ".name")
    d["template"] = _req_text(v, "template", p + ".template")
    d["contentId"] = _opt_content_id(v, "contentId", p + ".contentId")
    return d


def _opt_content_id(o, key, p):
    cid = o.get(key)
    if cid is None:
        return None
    if not isinstance(cid, str) or not cid.startswith("extref://") or len(cid) <= 9 or " " in cid:
        raise Mistake(p, "must be a full content ID that starts with extref://.")
    return cid


def _find(lst, key, value):
    for x in lst:
        if x[key] == value:
            return x
    return None


def _material(doc, v, p, file_size):
    _obj(v, p)
    m = {"id": _req_text(v, "id", p + ".id"), "broken": None}
    if _find(doc["materials"], "id", m["id"]) is not None:
        raise Mistake(p + ".id", "another material already has the id " + m["id"] + ".")
    m["base"] = _opt_path(v, "base", p + ".base", ".f45t")
    m["normal"] = _opt_path(v, "normal", p + ".normal", ".f45t")
    m["packed"] = _opt_path(v, "packed", p + ".packed", ".f45t")
    m["emissionMap"] = _opt_path(v, "emissionMap", p + ".emissionMap", ".f45t")
    m["color"] = _opt_color(v, "color", p + ".color", [1.0, 1.0, 1.0, 1.0], 1.0)
    m["normalScale"] = _opt_num(v, "normalScale", p + ".normalScale", None, None, 1.0)
    m["roughness"] = _opt_num(v, "roughness", p + ".roughness", 0.0, 1.0, 0.6)
    m["metal"] = _opt_num(v, "metal", p + ".metal", 0.0, 1.0, 0.0)
    m["emission"] = _opt_color(v, "emission", p + ".emission", [0.0, 0.0, 0.0, 1.0], None)
    m["cutout"] = _opt_num(v, "cutout", p + ".cutout", 0.0, 1.0, 0.0)
    m["twoSided"] = _opt_bool(v, "twoSided", p + ".twoSided", False)
    m["blend"] = _opt_enum(v, "blend", p + ".blend", BLENDS, "opaque")
    m["tiling"] = _opt_vec(v, "tiling", p + ".tiling", 2, [1.0, 1.0])
    m["offset"] = _opt_vec(v, "offset", p + ".offset", 2, [0.0, 0.0])
    _material_nine(doc, v, p, m)
    if file_size is not None:
        for f in (m["base"], m["normal"], m["packed"], m["emissionMap"]):
            if f is not None and file_size(f) < 0 and m["broken"] is None:
                m["broken"] = "material " + m["id"] + ": the file " + f + " is missing."
    return m


def _material_nine(doc, v, p, m):
    """format 9: a material's lit, vertexColors, decal, and particle. Below version 9 each is ignored with a warning. A
    field that does not apply to the material's kind is ignored with a warning"""
    m["lit"], m["vertexColors"], m["decal"], m["particle"] = False, 0.0, None, None
    if doc["version"] < MATERIALS_VERSION:
        for k, what in zip(MATERIAL_NINE_FIELDS, MATERIAL_NINE_WHAT):
            if v.get(k) is not None:
                doc["warnings"].append(p + "." + k + ": " + what + ' needs "version": %d or more, so it was ignored.' % MATERIALS_VERSION)
        return
    m["lit"] = _opt_bool(v, "lit", p + ".lit", False)
    m["vertexColors"] = _opt_num(v, "vertexColors", p + ".vertexColors", 0.0, 1.0, 0.0)
    m["decal"] = _opt_int_n(v, "decal", p + ".decal", 0, MAX_DECAL_ORDER)
    pv = v.get("particle")
    if pv is not None:
        _obj(pv, p + ".particle")
        look = {"flipbookBlending": _opt_bool(pv, "flipbookBlending", p + ".particle.flipbookBlending", False), "cameraFade": None}
        if pv.get("cameraFade") is not None:
            f = _vec(pv["cameraFade"], p + ".particle.cameraFade", 2)
            if f[0] < 0 or f[1] <= f[0]:
                raise Mistake(p + ".particle.cameraFade", "must be [near, far] in meters, 0 or more, with far beyond near.")
            look["cameraFade"] = f
        m["particle"] = look
    w = doc["warnings"]
    if m["particle"] is not None:
        if m["lit"]:
            w.append(p + ".lit: a particle material is never lit, so it was ignored.")
            m["lit"] = False
        if m["decal"] is not None:
            w.append(p + ".decal: a particle material has no decal draw order, so it was ignored.")
            m["decal"] = None
        if m["vertexColors"] > 0:
            w.append(p + ".vertexColors: a particle material always takes the particles' colors, so it was ignored.")
            m["vertexColors"] = 0.0
        return
    if m["lit"] and m["blend"] != "transparent":
        w.append(p + ".lit: only a material of blend transparent is drawn lit transparent, so it was ignored.")
        m["lit"] = False
    if m["decal"] is not None and m["blend"] == "opaque":
        w.append(p + ".decal: only a transparent or additive material has a decal draw order, so it was ignored.")
        m["decal"] = None
    if m["vertexColors"] > 0 and m["blend"] != "opaque" and not m["lit"]:
        w.append(p + ".vertexColors: a glow takes the mesh's vertex colors as they are, so it was ignored.")
        m["vertexColors"] = 0.0


def mesh_bytes(v, i, flags):
    """the bytes a mesh's sections take"""
    n = 12 * v
    if flags & 1:
        n += 4 * v
    if flags & 2:
        n += 4 * v
    if flags & 4:
        n += 8 * v
    if flags & 8:
        n += 8 * v
    if flags & 32:
        n += 4 * v
    n += i * (4 if flags & 16 else 2)
    return n


def _mesh(doc, v, p, bin_size):
    _obj(v, p)
    m = {"id": _req_int(v, "id", p + ".id", 0, INT_MAX), "broken": None}
    if _find(doc["meshes"], "id", m["id"]) is not None:
        raise Mistake(p + ".id", "another mesh already has the id %d." % m["id"])
    m["name"] = _opt_text(v, "name", p + ".name") or "Mesh"
    m["off"] = _req_int(v, "off", p + ".off", 0, INT_MAX)
    if m["off"] % 16 != 0:
        raise Mistake(p + ".off", "must be a multiple of 16.")
    m["len"] = _req_int(v, "len", p + ".len", 1, INT_MAX)
    m["v"] = _req_int(v, "v", p + ".v", 1, INT_MAX)
    m["i"] = _req_int(v, "i", p + ".i", 1, INT_MAX)
    m["flags"] = _req_int(v, "flags", p + ".flags", 0, INT_MAX)
    if m["flags"] & 128:
        raise Mistake(p + ".flags", "128 marks a skinned mesh, which format 1 does not have.")
    if m["flags"] > 127:
        raise Mistake(p + ".flags", "has flags format 1 does not know.")
    if not (m["flags"] & 16) and m["v"] > 65536:
        raise Mistake(p + ".v", "more than 65,536 vertices need 32-bit indices (flag 16).")
    sub = _req_list(v, "sub", p + ".sub")
    if not sub:
        raise Mistake(p + ".sub", "must have at least one submesh.")
    m["sub"] = []
    for s, e in enumerate(sub):
        sp = "%s.sub[%d]" % (p, s)
        if not isinstance(e, list) or len(e) != 2 or not _is_whole(e[0]) or not _is_whole(e[1]) or e[0] < 0 or e[1] < 0:
            raise Mistake(sp, "must be [first index, index count], 2 whole numbers, 0 or more.")
        first, count = int(e[0]), int(e[1])
        if count == 0 or count % 3 != 0:
            raise Mistake(sp, "the index count must be a multiple of 3.")
        if first + count > m["i"]:
            raise Mistake(sp, "reaches past the mesh's %d indices." % m["i"])
        m["sub"].append([first, count])
    b = _req_vec(v, "bounds", p + ".bounds", 6)
    for k in range(3):
        if b[k + 3] < b[k]:
            raise Mistake(p + ".bounds", "each max must be at least its min.")
    m["bounds"] = b
    need = mesh_bytes(m["v"], m["i"], m["flags"])
    if m["len"] < need:
        raise Mistake(p + ".len", "is %d bytes, and the layout needs %d." % (m["len"], need))
    if bin_size == -1:
        m["broken"] = "mesh %d: the file %s is missing." % (m["id"], MESH_FILE)
    elif bin_size >= 0 and m["off"] + m["len"] > bin_size:
        raise Mistake(p + ".len", "off and len reach past the end of %s (%d bytes)." % (MESH_FILE, bin_size))
    return m


def _sound(doc, v, p, file_size):
    _obj(v, p)
    s = {"id": _req_text(v, "id", p + ".id"), "broken": None}
    if _find(doc["sounds"], "id", s["id"]) is not None:
        raise Mistake(p + ".id", "another sound already has the id " + s["id"] + ".")
    s["file"] = _opt_path(v, "file", p + ".file", ".wav")
    if s["file"] is None:
        raise Mistake(p + ".file", "is required.")
    if file_size is not None and file_size(s["file"]) < 0:
        s["broken"] = "sound " + s["id"] + ": the file " + s["file"] + " is missing."
    return s


# ---------------------------------------------------------------------------------------------- items
def _item(doc, v, index, file_size):
    if not isinstance(v, dict):
        raise Mistake("item", "must be an object.")
    idv = v.get("id")
    if idv is None:
        raise Mistake("id", "is required.")
    if not isinstance(idv, str) or not ID_CHARS.match(idv):
        raise Mistake("id", "must be letters, digits, and underscores.")
    it = {"index": index, "id": idv, "contentId": None}
    kv = v.get("kind")
    if kv is None:
        raise Mistake("kind", "is required.")
    if not isinstance(kv, str):
        raise Mistake("kind", "must be text.")
    it["kind"] = kv
    if kv not in KINDS:
        if kv in RESERVED_KINDS:
            why = "Kind " + kv + " is reserved. " + NOT_SUPPORTED
        else:
            why = "Kind '" + kv + "' is unknown. " + NOT_SUPPORTED
        doc["skipped"].append([idv, "kind: " + why])
        return None
    attachment = kv == "attachment"
    template = kv in TEMPLATE_KINDS
    gloves = kv == GLOVES_KIND
    if gloves and doc["version"] < GLOVES_VERSION:
        raise Mistake("kind", 'the kind gloves needs "version": %d or more.' % GLOVES_VERSION)
    if kv == MELEE_KIND and doc["version"] < MELEE_VERSION:
        raise Mistake("kind", 'the kind melee needs "version": %d or more.' % MELEE_VERSION)
    if kv == MUZZLE_DEVICE_KIND and doc["version"] < MELEE_VERSION:
        raise Mistake("kind", 'the kind muzzleDevice needs "version": %d or more.' % MELEE_VERSION)
    if template and doc["version"] < 2:
        raise Mistake("kind", 'the kind ' + kv + ' needs "version": 2 or more.')
    it["contentId"] = _opt_content_id(v, "contentId", "contentId")
    it["name"] = _req_text(v, "name", "name")
    it["hasMass"] = v.get("mass") is not None
    it["mass"] = _opt_num(v, "mass", "mass", 0.0, None, 1.0, True)
    it["recoilMass"] = None
    it["drag"], it["angularDrag"], it["gravity"], it["kinematic"] = 0.0, 0.05, True, False
    it["round"] = it["magazine"] = it["firearm"] = it["gloves"] = it["melee"] = it["muzzleDevice"] = None
    if template:
        # the template supplies these: each one given is ignored with a warning
        for key in TEMPLATE_IGNORED:
            if v.get(key) is not None:
                doc["warnings"].append(idv + ": " + key + ": " + _unused(kv))
    else:
        if v.get("recoilMass") is not None:
            it["recoilMass"] = _opt_num(v, "recoilMass", "recoilMass", 0.0, None, 1.0, True)
        it["drag"] = _opt_num(v, "drag", "drag", 0.0, None, 0.0)
        it["angularDrag"] = _opt_num(v, "angularDrag", "angularDrag", 0.0, None, 0.05)
        it["gravity"] = _opt_bool(v, "gravity", "gravity", True)
        it["kinematic"] = _opt_bool(v, "kinematic", "kinematic", False)

    # toggles (before the nodes, which name them)
    it["toggles"] = []
    tnames = set()
    for k, tv in enumerate([] if template else _opt_list(v, "toggles", "toggles")):
        p = "toggles[%d]" % k
        _obj(tv, p)
        t = {"name": _req_text(tv, "name", p + ".name")}
        if t["name"] in tnames:
            raise Mistake(p + ".name", "another toggle already has the name " + t["name"] + ".")
        tnames.add(t["name"])
        t["button"] = _opt_enum(tv, "button", p + ".button", BUTTONS, "secondary")
        t["on"] = _opt_bool(tv, "on", p + ".on", False)
        t["whileAttached"] = _opt_bool(tv, "whileAttached", p + ".whileAttached", True)
        t["maxPress"] = _opt_num(tv, "maxPress", p + ".maxPress", 0.0, None, 0.6, True)
        t["soundOn"] = _toggle_sound(doc, tv, "soundOn", p + ".soundOn")
        t["soundOff"] = _toggle_sound(doc, tv, "soundOff", p + ".soundOff")
        it["toggles"].append(t)

    # nodes: a glove may have none (the template's pickup object as it is)
    nodes = _opt_list(v, "nodes", "nodes") if gloves else _req_list(v, "nodes", "nodes")
    if not nodes and not gloves:
        raise Mistake("nodes", "must have at least one node.")
    names = set()
    it["nodes"] = []
    for n, jn in enumerate(nodes):
        node = _node(jn, "nodes[%d]" % n, file_size)
        if node["name"] in names:
            raise Mistake("nodes[%d].name" % n, "another node already has the name " + node["name"] + ".")
        names.add(node["name"])
        it["nodes"].append(node)
    role_seen = {}
    for n, node in enumerate(it["nodes"]):
        p = "nodes[%d]" % n
        if node["parent"] is not None and node["parent"] not in names:
            raise Mistake(p + ".parent", "no node of the item is named " + node["parent"] + ".")
        cur, step = node, 0
        while cur is not None and cur["parent"] is not None:
            if step > len(it["nodes"]):
                raise Mistake(p + ".parent", "the parents make a loop.")
            cur = _find(it["nodes"], "name", cur["parent"])
            step += 1
        if node["role"] is not None:
            if node["role"] not in ROLES:
                doc["warnings"].append(it["id"] + ": " + p + ".role: the role " + node["role"] + " is unknown and was ignored.")
                node["role"] = None
            else:
                if node["role"] in role_seen:
                    raise Mistake(p + ".role", "another node already has the role " + node["role"] + ".")
                role_seen[node["role"]] = n
                if node["role"] in ("attachPoint", "mountTrigger") and not attachment:
                    raise Mistake(p + ".role", "the role " + node["role"] + " is only for an attachment.")
                if node["role"] == "mountTrigger" and not any(c["shape"] == "box" for c in node["colliders"]):
                    raise Mistake(p + ".colliders", "a mountTrigger node needs a box collider.")
        if node["showWhen"] is not None and template:
            doc["warnings"].append(it["id"] + ": " + p + ".showWhen: " + _unused(kv))
            node["showWhen"] = None
        if node["showWhen"] is not None and node["showWhen"] not in tnames:
            raise Mistake(p + ".showWhen", "no toggle of the item is named " + node["showWhen"] + ".")
        if node["mountCover"] is not None and doc["version"] < MUZZLE_MOUNTS_VERSION:
            doc["warnings"].append(it["id"] + ": " + p + '.mountCover: a mount cover needs "version": %d or more, so it was ignored.' % MUZZLE_MOUNTS_VERSION)
            node["mountCover"] = None
        elif node["mountCover"] is not None and kv != "firearm_from_template":
            doc["warnings"].append(it["id"] + ": " + p + ".mountCover: a mount cover is only for a gun on a template, so it was ignored.")
            node["mountCover"] = None
        if node["mesh"] is not None:
            mesh = _find(doc["meshes"], "id", node["mesh"])
            if mesh is None:
                raise Mistake(p + ".mesh", "no mesh has the id %d." % node["mesh"])
            if mesh["broken"] is not None:
                raise Mistake(p + ".mesh", mesh["broken"])
            if len(node["materials"]) != len(mesh["sub"]):
                raise Mistake(p + ".materials", "must name one material per submesh (%d)." % len(mesh["sub"]))
        elif node["primitive"] is not None:
            if len(node["materials"]) != 1:
                raise Mistake(p + ".materials", "must name one material per submesh (1).")
        elif node["gamePart"] is not None:
            if node["materials"]:
                doc["warnings"].append(it["id"] + ": " + p + ".materials: a game part draws with the game's own materials, so they were ignored.")
                node["materials"] = []
        elif node["materials"]:
            doc["warnings"].append(it["id"] + ": " + p + ".materials: a node with no mesh draws nothing, so its materials were ignored.")
        for k, mid in enumerate(node["materials"]):
            mat = _find(doc["materials"], "id", mid)
            if mat is None:
                raise Mistake("%s.materials[%d]" % (p, k), "no material has the id " + mid + ".")
            if mat["broken"] is not None:
                raise Mistake("%s.materials[%d]" % (p, k), mat["broken"])
        for k, c in enumerate(node["colliders"]):
            if c["mesh"] is not None:
                mesh = _find(doc["meshes"], "id", c["mesh"])
                if mesh is None:
                    raise Mistake("%s.colliders[%d].mesh" % (p, k), "no mesh has the id %d." % c["mesh"])
                if mesh["broken"] is not None:
                    raise Mistake("%s.colliders[%d].mesh" % (p, k), mesh["broken"])

    it["grab"] = None
    it["attachment"] = None
    if not template:
        gv = v.get("grab", _MISSING)
        if gv is _MISSING:
            it["grab"] = _default_grab()
        elif gv is not None:
            it["grab"] = _grab(gv, "grab", names)

        av = v.get("attachment")
        if attachment:
            if av is None:
                raise Mistake("attachment", "is required for an attachment.")
            it["attachment"] = _attachment(av, "attachment")
            for k, m in enumerate(it["attachment"]["mounts"]):
                _own_mount_type(doc, m, "attachment.mounts[%d]" % k)
        elif av is not None:
            doc["warnings"].append(it["id"] + ": attachment: a prop has no attachment part, so it was ignored.")

    # lasers, sights, scopes, and mounts on nodes (format 6), after grabbing, which a laser and a ring need
    _parts(doc, it, names, template and kv != MUZZLE_DEVICE_KIND, kv == MUZZLE_DEVICE_KIND)

    # the kind's own object
    if kv == "round":
        it["round"] = _round(doc, v, it)
    elif kv == "magazine":
        it["magazine"] = _magazine(doc, v, it, names)
    elif kv == "firearm_from_template":
        it["firearm"] = _firearm(doc, v, it, names)
    elif gloves:
        it["gloves"] = _gloves(doc, v, it, file_size)
    elif kv == MELEE_KIND:
        it["melee"] = _melee(doc, v, it, names)
    elif kv == MUZZLE_DEVICE_KIND:
        it["muzzleDevice"] = _muzzle_device(doc, v, it, names)

    # hand shapes (format 3)
    it["handShapes"] = []
    hv = v.get("handShapes")
    if hv is not None:
        if doc["version"] < HANDS_VERSION:
            doc["warnings"].append(it["id"] + ': handShapes: hand shapes need "version": 3 or more, so they were ignored.')
        else:
            _hand_shapes(doc, hv, it, template)

    it["sounds"] = {}
    sv = v.get("sounds")
    if sv is not None:
        _obj(sv, "sounds")
        for key, val in sv.items():
            p = "sounds." + key
            if key not in SOUND_EVENTS:
                doc["warnings"].append(it["id"] + ": " + p + ": format 1 knows attach, detach, and impact, so it was ignored.")
                continue
            if val is None:
                continue
            if not isinstance(val, str):
                raise Mistake(p, "must be a sound's id.")
            snd = _find(doc["sounds"], "id", val)
            if snd is None:
                raise Mistake(p, "no sound has the id " + val + ".")
            if snd["broken"] is not None:
                raise Mistake(p, snd["broken"])
            it["sounds"][key] = val

    it["vendo"] = None
    vv = v.get("vendo")
    if vv is not None:
        _obj(vv, "vendo")
        name = _opt_text(vv, "name", "vendo.name")
        vd = {"name": name if name is not None else it["name"],
              "type": _opt_enum(vv, "type", "vendo.type", VENDO_TYPES, _default_vendo_type(kv)),
              "description": _opt_text(vv, "description", "vendo.description") or "",
              "icon": _opt_path(vv, "icon", "vendo.icon", ".png"), "folders": [], "iconMissing": False}
        if len(vd["name"]) == 0:
            raise Mistake("vendo.name", "must not be empty.")
        for k, f in enumerate(_opt_list(vv, "folders", "vendo.folders")):
            fp = "vendo.folders[%d]" % k
            if not isinstance(f, str):
                raise Mistake(fp, "must be text.")
            if not (_prefixed(f, "game:") or _prefixed(f, "item:") or _prefixed(f, "own:") or _prefixed(f, "path:")) or "|" in f:
                raise Mistake(fp, "must be game:<id>, item:<game item id>, own:<mod folder id>, or path:<names>.")
            vd["folders"].append(f)
        vd["related"] = []
        for k, r in enumerate(_opt_list(vv, "related", "vendo.related")):
            if not isinstance(r, str) or len(r) == 0 or " " in r:
                raise Mistake("vendo.related[%d]" % k, "must be an item ID or a full content ID.")
            vd["related"].append(r)
        if vd["icon"] is not None and file_size is not None and file_size(vd["icon"]) < 0:
            vd["iconMissing"] = True
            doc["warnings"].append(it["id"] + ": vendo.icon: the file " + vd["icon"] + " is missing, so a picture is drawn from the item.")
        it["vendo"] = vd

    # the Hub and the Facility (format 5): a mistake here leaves only this block out, never the item
    it["hub"] = None
    hv = v.get("hub")
    if hv is not None:
        it["hub"] = _hub(doc, hv, it, template)
    return it


# ---------------------------------------------------------------------------------------------- format 5: the Hub
def _hub(doc, hv, it, template):
    """the hub block, or None when it is left out: a package below version 5, an item with no VendO part, or a mistake
    in the block, a prop or an attachment with no price among them (each a warning, the item read as it is)"""
    if doc["version"] < HUB_VERSION:
        doc["warnings"].append(it["id"] + ': hub: the Hub and the Facility need "version": 5 or more, so it was ignored.')
        return None
    if it["vendo"] is None:
        doc["warnings"].append(it["id"] + ": hub: an item with no vendo part is in no VendO, so it was ignored.")
        return None
    h = {"meat": None, "mustard": None, "metal": None, "unlockLevel": None, "chipLevels": [], "chipChance": 0.25}
    try:
        _obj(hv, "hub")
        pv = hv.get("price")
        if pv is not None:
            _obj(pv, "hub.price")
            for key in ("meat", "mustard", "metal"):
                h[key] = _resource(pv, key)
        # a prop or an attachment has no template to take a price from
        if not template and h["meat"] is None and h["mustard"] is None and h["metal"] is None:
            raise Mistake("hub.price", PRICE_REQUIRED)
        uv = hv.get("unlockLevel")
        if uv is not None:
            if not _is_whole(uv) or uv < MIN_UNLOCK_LEVEL or uv > MAX_UNLOCK_LEVEL:
                raise Mistake("hub.unlockLevel", "must be a whole number from %d to %d." % (MIN_UNLOCK_LEVEL, MAX_UNLOCK_LEVEL))
            h["unlockLevel"] = int(uv)
        cv = hv.get("chip")
        if cv is not None:
            _obj(cv, "hub.chip")
            lv = cv.get("levels")
            if lv is not None:
                if not isinstance(lv, list):
                    raise Mistake("hub.chip.levels", "must be a list.")
                for k, s in enumerate(lv):
                    ok = isinstance(s, str) and (s == ALL_LEVELS or bool(ID_CHARS.match(s)) or
                                                 (s.startswith("extref://") and len(s) > 9 and " " not in s))
                    if not ok:
                        raise Mistake("hub.chip.levels[%d]" % k, "must be a Facility level's asset name, its full content ID, or all.")
                    if s not in h["chipLevels"]:
                        h["chipLevels"].append(s)
            chv = cv.get("chance")
            if chv is not None:
                if not _is_num(chv) or not chv > 0 or chv > 1:
                    raise Mistake("hub.chip.chance", "must be above 0 and at most 1.")
                h["chipChance"] = float(chv)
    except Mistake as m:
        doc["warnings"].append(it["id"] + ": " + m.path + ": " + m.what + " " + HUB_LEFT_OUT)
        return None
    for key in ("meat", "mustard", "metal"):
        if h[key] is not None and h[key] > FACILITY_WALLET:
            doc["warnings"].append("%s: hub.price.%s: is above %d, more than a Facility VendO holds, so the item can be bought only in the Hub."
                                   % (it["id"], key, FACILITY_WALLET))
    if h["unlockLevel"] is None and not h["chipLevels"]:
        doc["warnings"].append(it["id"] + ": hub: it has no unlockLevel and no chip.levels, so the item can never be bought.")
    return h


def _resource(pv, key):
    """hub.price.(meat, mustard, metal): a whole number from 0 to the player's largest capacity, or None"""
    p = "hub.price." + key
    v = pv.get(key)
    if v is None:
        return None
    if not _is_whole(v) or v < 0:
        raise Mistake(p, "must be a whole number, 0 or more.")
    if v > MAX_PRICE:
        raise Mistake(p, "is above %d, more than a player can ever hold, so the item could never be bought." % MAX_PRICE)
    return int(v)


# ---------------------------------------------------------------------------------------------- format 3: hand shapes
_JOINTS = None


def joint_names():
    """TubeKit's joint names in the game's joint order, read from the one list, src\\Items\\Backend\\Hands\\HandJoints.cs
    (in a TubeKit plugin folder, its copy in tubekit_py\\data)"""
    global _JOINTS
    if _JOINTS is None:
        here = os.path.dirname(os.path.abspath(__file__))
        for p in (os.path.join(here, "data", "HandJoints.cs"),
                  os.path.join(here, "..", "..", "src", "Items", "Backend", "Hands", "HandJoints.cs")):
            if os.path.isfile(p):
                with open(p, encoding="utf-8") as f:
                    m = re.search(r"\bNames\s*=\s*\{(.*?)\};", f.read(), re.S)
                if m:
                    _JOINTS = re.findall(r'"([^"]+)"', m.group(1))
                    break
        if not _JOINTS:
            raise RuntimeError("HandJoints.cs, the list of the hand's joints, is missing beside tubekit_py.")
    return _JOINTS


WRIST = 1


def _hand_shapes(doc, v, it, template):
    if not isinstance(v, list):
        raise Mistake("handShapes", "must be a list.")
    seen = set()
    for k, e in enumerate(v):
        p = "handShapes[%d]" % k
        _obj(e, p)
        s = {"grabPoint": _req_text(e, "grabPoint", p + ".grabPoint"), "shape": "main"}
        shape = _opt_text(e, "shape", p + ".shape")
        if shape is not None:
            if shape != "main" and not GAME_ID_CHARS.match(shape):
                raise Mistake(p + ".shape", "must be main or a blend ID, such as TRIGGER_PRESS.")
            s["shape"] = shape
        key = (s["grabPoint"], s["shape"])
        if key in seen:
            raise Mistake(p, "another hand shape already shapes " + s["shape"] + " of the grab point " + s["grabPoint"] + ".")
        seen.add(key)
        s["left"] = _hand(e, "left", p + ".left")
        s["right"] = _hand(e, "right", p + ".right")
        if s["left"] is None and s["right"] is None:
            raise Mistake(p, "needs left, right, or both.")
        # a grab point of the item's own is known here; a template's is found in the game
        if not template and (it["grab"] is None or not any(g["name"] == s["grabPoint"] for g in it["grab"]["points"])):
            doc["warnings"].append(it["id"] + ": " + p + ".grabPoint: no grab point of the item is named " + s["grabPoint"] + ", so the shape was ignored.")
            continue
        it["handShapes"].append(s)


def _hand(o, key, p):
    """one hand of a hand shape, or None when it is missing"""
    v = o.get(key)
    if v is None:
        return None
    _obj(v, p)
    h = {"base": _opt_enum(v, "base", p + ".base", HAND_BASES, "game"), "joints": [], "move": None, "turn": None}
    jv = v.get("joints")
    if jv is not None:
        _obj(jv, p + ".joints")
        names = joint_names()
        found = {}
        for name, val in jv.items():
            q = p + ".joints." + name
            i = names.index(name) if name in names else -1
            if i == WRIST:
                raise Mistake(q, "the wrist's change goes in wrist, as a move and a turn.")
            if i < 0:
                raise Mistake(q, "is not a joint's name: " + JOINT_NAMES_TEXT + ".")
            found[i] = _rot(val, q)
        h["joints"] = [[names[i], found[i]] for i in sorted(found)]
    wv = v.get("wrist")
    if wv is not None:
        _obj(wv, p + ".wrist")
        if wv.get("move") is not None:
            h["move"] = _vec(wv["move"], p + ".wrist.move", 3)
        if wv.get("turn") is not None:
            h["turn"] = _rot(wv["turn"], p + ".wrist.turn")
    return h


def _qmul(a, b):
    """a * b, as Unity's Quaternion operator (src\\Items\\Backend\\Hands\\HandChange.cs)"""
    ax, ay, az, aw = a
    bx, by, bz, bw = b
    return [aw * bx + ax * bw + ay * bz - az * by, aw * by + ay * bw + az * bx - ax * bz,
            aw * bz + az * bw + ax * by - ay * bx, aw * bw - ax * bx - ay * by - az * bz]


def _qinv(q):
    n = sum(x * x for x in q)
    if n < 1e-12:
        return [0.0, 0.0, 0.0, 1.0]
    return [-q[0] / n, -q[1] / n, -q[2] / n, q[3] / n]


def _qnorm(q):
    n = math.sqrt(sum(x * x for x in q))
    if n < 1e-9:
        return [0.0, 0.0, 0.0, 1.0]
    s = (-1.0 if q[3] < 0 else 1.0) / n
    return [x * s for x in q]


def hand_joint(base_rot, change):
    """a joint's drawn rotation: the base rotation, then the change in the joint's own frame (HandChange.Joint)"""
    return _qnorm(_qmul(base_rot, change))


def hand_joint_change(base_rot, drawn):
    """the change that turns base_rot into drawn (HandChange.JointChange)"""
    return _qnorm(_qmul(_qinv(base_rot), drawn))


def hand_wrist(base_pos, base_rot, move=None, turn=None):
    """the wrist's drawn (place, rotation) in the grab point's frame (HandChange.Wrist)"""
    move = move or [0.0, 0.0, 0.0]
    turn = turn or [0.0, 0.0, 0.0, 1.0]
    return [base_pos[k] + move[k] for k in range(3)], _qnorm(_qmul(turn, base_rot))


def hand_wrist_change(base_pos, base_rot, pos, rot):
    """the (move, turn) that take the base wrist to the drawn wrist (HandChange.WristChange)"""
    return [pos[k] - base_pos[k] for k in range(3)], _qnorm(_qmul(rot, _qinv(base_rot)))


def _prefixed(s, prefix):
    return s.startswith(prefix) and len(s) > len(prefix)


def _default_vendo_type(kind):
    return {"attachment": "attachment", "round": "round", "magazine": "magazine", "firearm_from_template": "firearm",
            "melee": "melee", "muzzleDevice": "attachment"}.get(kind, "misc")


def _unused(kind):
    """the warning's text for a field a template kind does not use"""
    if kind == GLOVES_KIND:
        return "a glove does not use it, so it was ignored."
    if kind == MELEE_KIND:
        return "a melee weapon does not use it, so it was ignored."
    if kind == MUZZLE_DEVICE_KIND:
        return "a muzzle device does not use it, so it was ignored."
    return "format 2 does not use it on a " + kind + ", so it was ignored."


# ---------------------------------------------------------------------------------------------- format 10: melee
def _melee(doc, v, it, names):
    """a melee weapon: the template, the template's blades by index with their frames, sizes, and colliders, the blunt
    damage, and the grip. A value left out is the template's (None)"""
    mv = v.get("melee")
    if mv is None:
        raise Mistake("melee", "is required for a melee weapon.")
    _obj(mv, "melee")
    m = {"template": _req_text(mv, "template", "melee.template")}
    draws = any(_draws(n) for n in it["nodes"])
    m["hideTemplate"] = _opt_enum(mv, "hideTemplate", "melee.hideTemplate", MELEE_HIDES, "all" if draws else "none")
    m["colliders"] = _opt_enum(mv, "colliders", "melee.colliders", COLLIDER_SOURCES, None)
    node_colliders = m["colliders"] == "nodes" or (m["colliders"] is None and any(n["colliders"] for n in it["nodes"]))
    m["bluntDamage"] = _opt_num_n(mv, "bluntDamage", "melee.bluntDamage", 0.0, None, False)
    m["grip"] = None
    pv = mv.get("points")
    if pv is not None:
        _obj(pv, "melee.points")
        for key, val in pv.items():
            q = "melee.points." + key
            if key != "grip":
                doc["warnings"].append(it["id"] + ": " + q + ": the point " + key + " is unknown, so it was ignored.")
                continue
            if val is None:
                continue
            if not isinstance(val, str):
                raise Mistake(q, "must be a node's name.")
            if val not in names:
                raise Mistake(q, "no node of the item is named " + val + ".")
            m["grip"] = val
    m["blades"] = []
    seen = set()
    for k, e in enumerate(_opt_list(mv, "blades", "melee.blades")):
        q = "melee.blades[%d]" % k
        _obj(e, q)
        b = {"index": _req_int(e, "index", q + ".index", 0, INT_MAX)}
        if b["index"] in seen:
            raise Mistake(q + ".index", "another blade already has the index %d." % b["index"])
        seen.add(b["index"])
        b["node"] = _opt_text(e, "node", q + ".node")
        if b["node"] is not None and b["node"] not in names:
            raise Mistake(q + ".node", "no node of the item is named " + b["node"] + ".")
        b["length"] = _opt_num_n(e, "length", q + ".length", 0.0, None, True)
        b["width"] = _opt_num_n(e, "width", q + ".width", 0.0, None, True)
        b["sharpness"] = _opt_num_n(e, "sharpness", q + ".sharpness", 0.0, None, False)
        b["colliders"] = _opt_text(e, "colliders", q + ".colliders")
        if b["colliders"] is not None:
            cn = _find(it["nodes"], "name", b["colliders"])
            if cn is None:
                raise Mistake(q + ".colliders", "no node of the item is named " + b["colliders"] + ".")
            if not node_colliders:
                doc["warnings"].append(it["id"] + ": " + q + ".colliders: the item takes its template's colliders, so it was ignored.")
                b["colliders"] = None
            elif not _has_colliders(it["nodes"], cn):
                raise Mistake(q + ".colliders", "the node " + b["colliders"] + " and the nodes under it have no colliders.")
        elif node_colliders:
            raise Mistake(q + ".colliders", "is required while the item takes its colliders from its nodes: name the node with the blade's colliders.")
        m["blades"].append(b)
    return m


def _muzzle_device(doc, v, it, names):
    """a muzzle device: the template, its muzzle and rails moved to nodes, and its suppression values. A value left out
    is the template's (None)"""
    mv = v.get("muzzleDevice")
    if mv is None:
        raise Mistake("muzzleDevice", "is required for a muzzle device.")
    _obj(mv, "muzzleDevice")
    m = {"template": _req_text(mv, "template", "muzzleDevice.template")}
    draws = any(_draws(n) for n in it["nodes"])
    m["hideTemplate"] = _opt_enum(mv, "hideTemplate", "muzzleDevice.hideTemplate", MELEE_HIDES, "all" if draws else "none")
    m["colliders"] = _opt_enum(mv, "colliders", "muzzleDevice.colliders", COLLIDER_SOURCES, None)
    m["suppressed"] = _opt_bool_n(mv, "suppressed", "muzzleDevice.suppressed")
    m["flashSuppression"] = _opt_num_n(mv, "flashSuppression", "muzzleDevice.flashSuppression", 0.0, 1.0, False)
    m["smokeSuppression"] = _opt_num_n(mv, "smokeSuppression", "muzzleDevice.smokeSuppression", 0.0, 1.0, False)
    m["inaccuracyMOA"] = _opt_num_n(mv, "inaccuracyMOA", "muzzleDevice.inaccuracyMOA", 0.0, None, False)
    m["points"] = {}
    pv = mv.get("points")
    if pv is not None:
        _obj(pv, "muzzleDevice.points")
        for key, val in pv.items():
            q = "muzzleDevice.points." + key
            if key != "muzzle" and not _prefixed(key, RAIL_POINT):
                doc["warnings"].append(it["id"] + ": " + q + ": the point " + key + " is unknown, so it was ignored.")
                continue
            if val is None:
                continue
            if not isinstance(val, str):
                raise Mistake(q, "must be a node's name.")
            if val not in names:
                raise Mistake(q, "no node of the item is named " + val + ".")
            m["points"][key] = val
    return m


def _has_colliders(nodes, node):
    """true when the node or a node under it has a collider"""
    for n in nodes:
        if not n["colliders"]:
            continue
        cur = n
        while cur is not None:
            if cur is node:
                return True
            cur = _find(nodes, "name", cur["parent"]) if cur["parent"] is not None else None
    return False


# ---------------------------------------------------------------------------------------------- format 7: gloves
def _gloves(doc, v, it, file_size):
    """a glove skin: the template, a game glove by its ID, and the material's maps and values that replace the
    template's. A value left out is the template's (None). A map's file that is missing skips the item"""
    gv = v.get("gloves")
    if gv is None:
        raise Mistake("gloves", "is required for a glove.")
    _obj(gv, "gloves")
    g = {"template": _req_text(gv, "template", "gloves.template")}
    mv = _need(gv, "material", "gloves.material")
    _obj(mv, "gloves.material")
    g["base"] = _opt_path(mv, "base", "gloves.material.base", ".f45t")
    if g["base"] is None:
        raise Mistake("gloves.material.base", "is required.")
    g["normal"] = _opt_path(mv, "normal", "gloves.material.normal", ".f45t")
    g["packed"] = _opt_path(mv, "packed", "gloves.material.packed", ".f45t")
    g["color"] = _color_value(mv["color"], "gloves.material.color", 1.0) if mv.get("color") is not None else None
    g["normalScale"] = _opt_num_n(mv, "normalScale", "gloves.material.normalScale", None, None, False)
    if file_size is not None:
        for key in ("base", "normal", "packed"):
            if g[key] is not None and file_size(g[key]) < 0:
                raise Mistake("gloves.material." + key, "the file " + g[key] + " is missing.")
    for key in GLOVE_MATERIAL_IGNORED:
        if mv.get(key) is not None:
            doc["warnings"].append(it["id"] + ": gloves.material." + key + ": a glove keeps its template's, so it was ignored.")
    return g


# ---------------------------------------------------------------------------------------------- format 8: skins
def _skins(doc, root, file_size):
    """the skins on the game's items, each read on its own: a mistake skips only that skin. A package below version 8
    has them ignored with one warning"""
    sv = root.get("skins")
    if not isinstance(sv, list):
        return
    if doc["version"] < SKINS_VERSION:
        if sv:
            doc["warnings"].append('skins: skins need "version": %d or more, so they were ignored.' % SKINS_VERSION)
        return
    used = set()
    for n, jv in enumerate(sv):
        key = "skins[%d]" % n
        sid = None
        if isinstance(jv, dict):
            idv = jv.get("id")
            if isinstance(idv, str) and ID_CHARS.match(idv):
                sid = idv
        if sid is not None:
            if sid in used:
                doc["skippedSkins"].append([key, "id: another skin already has the id " + sid + "."])
                continue
            used.add(sid)
        try:
            doc["skins"].append(_skin(doc, jv, n, file_size))
        except Mistake as m:
            doc["skippedSkins"].append([sid if sid is not None else key, m.path + ": " + m.what])


def _skin(doc, v, index, file_size):
    if not isinstance(v, dict):
        raise Mistake("skin", "must be an object.")
    idv = v.get("id")
    if idv is None:
        raise Mistake("id", "is required.")
    if not isinstance(idv, str) or not ID_CHARS.match(idv):
        raise Mistake("id", "must be letters, digits, and underscores.")
    s = {"index": index, "id": idv, "name": _req_text(v, "name", "name"), "items": [], "materials": []}
    items = _req_list(v, "items", "items")
    if not items:
        raise Mistake("items", "must name at least one game item.")
    for k, e in enumerate(items):
        p = "items[%d]" % k
        if not isinstance(e, str) or not e.strip() or " " in e:
            raise Mistake(p, "must be a game item's ID, such as G17Gen3, or its full content ID.")
        if e in s["items"]:
            raise Mistake(p, "the item " + e + " is named twice.")
        s["items"].append(e)
    mats = _req_list(v, "materials", "materials")
    if not mats:
        raise Mistake("materials", "must have at least one entry.")
    for k, mv in enumerate(mats):
        p = "materials[%d]" % k
        _obj(mv, p)
        m = {"material": _req_text(mv, "material", p + ".material")}
        if any(h["material"] == m["material"] for h in s["materials"]):
            raise Mistake(p + ".material", "another entry already names the material " + m["material"] + ".")
        m["mode"] = _opt_enum(mv, "mode", p + ".mode", SKIN_MODES, "overlay")
        m["base"] = _opt_path(mv, "base", p + ".base", ".f45t")
        m["normal"] = _opt_path(mv, "normal", p + ".normal", ".f45t")
        m["packed"] = _opt_path(mv, "packed", p + ".packed", ".f45t")
        m["color"] = _color_value(mv["color"], p + ".color", 1.0) if mv.get("color") is not None else None
        m["normalScale"] = _opt_num_n(mv, "normalScale", p + ".normalScale", None, None, False)
        if m["base"] is None and m["normal"] is None and m["packed"] is None and m["color"] is None and m["normalScale"] is None:
            raise Mistake(p, "must give at least one of base, normal, packed, color, and normalScale.")
        if file_size is not None:
            for key in ("base", "normal", "packed"):
                if m[key] is not None and file_size(m[key]) < 0:
                    raise Mistake(p + "." + key, "the file " + m[key] + " is missing.")
        if m["packed"] is not None and m["mode"] == "overlay":
            doc["warnings"].append("skin " + s["id"] + ": " + p + ".packed: a packed map is used only in replace mode, so it was ignored.")
            m["packed"] = None
        s["materials"].append(m)
    return s


# ---------------------------------------------------------------------------------------------- format 2: rounds
def _round(doc, v, it):
    rv = v.get("round")
    if rv is None:
        raise Mistake("round", "is required for a round.")
    _obj(rv, "round")
    r = {"template": _req_text(rv, "template", "round.template")}
    r["caliber"] = _own_ref(doc, rv, "caliber", "round.caliber", "caliber")
    r["liveNodes"] = _drawn_nodes(rv, "liveNodes", "round.liveNodes", it)
    r["spentNodes"] = _drawn_nodes(rv, "spentNodes", "round.spentNodes", it)
    if r["liveNodes"] is not None and r["spentNodes"] is not None:
        for k, name in enumerate(r["spentNodes"]):
            if name in r["liveNodes"]:
                raise Mistake("round.spentNodes[%d]" % k, "the node " + name + " is also in liveNodes.")
    r["projectiles"] = _opt_int_n(rv, "projectiles", "round.projectiles", 0, INT_MAX)
    r["velocity"] = _opt_num_n(rv, "velocity", "round.velocity", 0.0, None, True)
    r["velocityScale"] = _opt_num_n(rv, "velocityScale", "round.velocityScale", 0.0, None, True)
    if r["velocity"] is not None and r["velocityScale"] is not None:
        raise Mistake("round.velocityScale", "give velocity or velocityScale, not both.")
    r["pressureScale"] = _opt_num_n(rv, "pressureScale", "round.pressureScale", 0.0, None, True)
    r["recoilScale"] = _opt_num_n(rv, "recoilScale", "round.recoilScale", 0.0, None, True)
    r["spread"] = _opt_num_n(rv, "spread", "round.spread", 0.0, None, False)
    # MOA added to the gun's: it may be negative
    r["inaccuracy"] = _opt_num_n(rv, "inaccuracy", "round.inaccuracy", None, None, False)
    r["projectile"] = None
    pv = rv.get("projectile")
    if pv is not None:
        _obj(pv, "round.projectile")
        r["projectile"] = {k: _opt_num_n(pv, k, "round.projectile." + k, 0.0, None, True)
                           for k in ("mass", "diameter", "length", "damageScale", "dragScale")}
    r["inLoot"] = _opt_bool(rv, "inLoot", "round.inLoot", False)

    # each drawn part is one mesh and one material (TubeKit bakes the node's transform into a copy of its mesh)
    for n, node in enumerate(it["nodes"]):
        p = "nodes[%d]" % n
        if node["mesh"] is not None and len(_find(doc["meshes"], "id", node["mesh"])["sub"]) != 1:
            raise Mistake(p + ".mesh", "a round's node draws a mesh of one submesh, with one material.")
    return r


def _drawn_nodes(o, key, p, it):
    """a list of node names, each a node of the item that draws, none twice; None when missing"""
    v = o.get(key)
    if v is None:
        return None
    if not isinstance(v, list):
        raise Mistake(p, "must be a list.")
    out = []
    for k, e in enumerate(v):
        q = "%s[%d]" % (p, k)
        if not isinstance(e, str):
            raise Mistake(q, "must be a node's name.")
        node = _find(it["nodes"], "name", e)
        if node is None:
            raise Mistake(q, "no node of the item is named " + e + ".")
        if e in out:
            raise Mistake(q, "names the node " + e + " twice.")
        if node["mesh"] is None and node["primitive"] is None:
            raise Mistake(q, "the node " + e + " draws nothing.")
        out.append(e)
    return out


def _own_ref(doc, o, key, p, def_kind):
    """"template" (the default), or "own:<id>" for a definition of the package of that kind"""
    s = _opt_text(o, key, p)
    if s is None or s == "template":
        return "template"
    if not s.startswith("own:") or not ID_CHARS.match(s[4:]):
        raise Mistake(p, "must be template or own:<id>.")
    d = _find(doc["definitions"], "id", s[4:])
    if d is None or d["kind"] != def_kind:
        raise Mistake(p, "no " + ("caliber" if def_kind == "caliber" else "magazine fit") +
                      " of the package's definitions has the id " + s[4:] + ".")
    return s


GAME_ID_CHARS = re.compile(r"^[A-Za-z0-9_.-]+$")


def _ref_list(doc, o, key, p, def_kind):
    """a list of "template", "own:<id>" (a definition of the package of that kind), or a game ID (short, or a full
    content ID); None when missing. An empty list is a mistake"""
    v = o.get(key)
    if v is None:
        return None
    if not isinstance(v, list):
        raise Mistake(p, "must be a list.")
    what = "caliber" if def_kind == "caliber" else "magazine fit"
    if not v:
        raise Mistake(p, "must name at least one " + what + ", or be left out for the template's.")
    out = []
    for k, s in enumerate(v):
        q = "%s[%d]" % (p, k)
        bad = "must be template, own:<id>, or a game " + what + "'s ID."
        ok = isinstance(s, str) and (s == "template" or s.startswith("own:") or
                                     (s.startswith("extref://") and len(s) > 9 and " " not in s) or bool(GAME_ID_CHARS.match(s)))
        if not ok:
            raise Mistake(q, bad)
        if s.startswith("own:"):
            if not ID_CHARS.match(s[4:]):
                raise Mistake(q, bad)
            d = _find(doc["definitions"], "id", s[4:])
            if d is None or d["kind"] != def_kind:
                raise Mistake(q, "no " + what + " of the package's definitions has the id " + s[4:] + ".")
        out.append(s)
    return out


def _unused_definitions(doc):
    """after the items: a definition nothing of the package uses is named in a warning"""
    items = doc["itemData"]
    for n, d in enumerate(doc["definitions"]):
        own, p = "own:" + d["id"], "definitions[%d]: " % n
        if d["kind"] == "caliber":
            if not any(i["round"] is not None and i["round"]["caliber"] == own for i in items):
                doc["warnings"].append(p + "no round of the package has the caliber " + d["id"] + ", so nothing in the game could use it.")
            if not any(i["firearm"] is not None and i["firearm"]["calibers"] is not None and own in i["firearm"]["calibers"] for i in items):
                doc["warnings"].append(p + "no firearm_from_template of the package lists the caliber " + d["id"] +
                                       " in firearm.calibers, so nothing in the game could use it.")
        elif d["kind"] == "mountType":
            if not any((i["attachment"] is not None and own in i["attachment"]["mounts"]) or
                       any(x["mount"] is not None and x["mount"]["type"] == own for x in i["nodes"]) or
                       (i["firearm"] is not None and any(r["type"] == own for r in i["firearm"]["rails"])) for i in items):
                doc["warnings"].append(p + "no attachment, mount, or rail of the package has the mount type " + d["id"] +
                                       ", so nothing in the game could use it.")
        elif not any(i["magazine"] is not None and i["magazine"]["fit"] == own for i in items) or \
                not any(i["firearm"] is not None and i["firearm"]["fits"] is not None and own in i["firearm"]["fits"] for i in items):
            doc["warnings"].append(p + "the magazine fit " + d["id"] + " needs a magazine of that fit and a firearm_from_template that lists it "
                                   "in firearm.fits, or nothing in the game could use it.")


# ---------------------------------------------------------------------------------------------- format 2: magazines
def _magazine(doc, v, it, names):
    mv = v.get("magazine")
    if mv is None:
        raise Mistake("magazine", "is required for a magazine.")
    _obj(mv, "magazine")
    m = {"template": _req_text(mv, "template", "magazine.template")}
    m["fit"] = _own_ref(doc, mv, "fit", "magazine.fit", "magazineFit")
    m["capacity"] = _opt_int_n(mv, "capacity", "magazine.capacity", 1, INT_MAX)
    m["visibleRounds"] = _opt_int_n(mv, "visibleRounds", "magazine.visibleRounds", 0, m["capacity"] if m["capacity"] is not None else INT_MAX)
    m["hideTemplateNames"] = []
    m["hideTemplate"] = _hide(mv, "hideTemplate", "magazine.hideTemplate", MAGAZINE_HIDES, m["hideTemplateNames"], None)
    m["follower"] = _opt_text(mv, "follower", "magazine.follower")
    if m["follower"] is not None and m["follower"] not in names:
        raise Mistake("magazine.follower", "no node of the item is named " + m["follower"] + ".")
    m["spring"] = _opt_bool_n(mv, "spring", "magazine.spring")
    m["stack"] = None
    sv = mv.get("stack")
    if sv is not None:
        _obj(sv, "magazine.stack")
        st = {"spacing": _opt_num_n(sv, "spacing", "magazine.stack.spacing", 0.0, None, True),
              "straight": _opt_num_n(sv, "straight", "magazine.stack.straight", 0.0, None, False),
              "curveRadius": None, "straighten": False, "perRoundPos": None, "perRoundRot": None,
              "topPos": None, "topRot": None, "topAnyFit": False, "lean": None}
        if "curveRadius" in sv and sv["curveRadius"] is None:
            st["straighten"] = True
        else:
            st["curveRadius"] = _opt_num_n(sv, "curveRadius", "magazine.stack.curveRadius", 0.0, None, True)
        pr = sv.get("perRound")
        if pr is not None:
            _obj(pr, "magazine.stack.perRound")
            if pr.get("pos") is not None:
                st["perRoundPos"] = _vec(pr["pos"], "magazine.stack.perRound.pos", 3)
            if pr.get("rot") is not None:
                st["perRoundRot"] = _opt_rot(pr, "rot", "magazine.stack.perRound.rot", [0.0, 0.0, 0.0, 1.0])
        tv = sv.get("top")
        if tv is not None:
            _obj(tv, "magazine.stack.top")
            if tv.get("pos") is not None:
                st["topPos"] = _vec(tv["pos"], "magazine.stack.top.pos", 3)
            if tv.get("rot") is not None:
                st["topRot"] = _opt_rot(tv, "rot", "magazine.stack.top.rot", [0.0, 0.0, 0.0, 1.0])
            # format 9: the top round on any fit. Before it, the template's fit kept the template's top round
            if doc["version"] >= TOP_AND_LEAN_VERSION:
                st["topAnyFit"] = True
            elif m["fit"] == "template":
                doc["warnings"].append(it["id"] + ": magazine.stack.top: the template's fit keeps the template's top round, so it was ignored.")
        lv = sv.get("lean")
        if lv is not None:
            lean = _num(lv, "magazine.stack.lean", -MAX_LEAN, MAX_LEAN, False)
            if doc["version"] < TOP_AND_LEAN_VERSION:
                doc["warnings"].append(it["id"] + ': magazine.stack.lean: a lean needs "version": 9 or more, so it was ignored.')
            else:
                st["lean"] = lean
        st["topSteps"] = None
        ts = sv.get("topSteps")
        if ts is not None:
            if not isinstance(ts, list) or len(ts) == 0:
                raise Mistake("magazine.stack.topSteps", "must be a list of 1 or more numbers above 0.")
            steps = [_num(x, "magazine.stack.topSteps[%d]" % k, 0.0, None, True) for k, x in enumerate(ts)]
            if m["capacity"] is not None and len(steps) > m["capacity"] - 1:
                raise Mistake("magazine.stack.topSteps", "has %d %s, and a magazine of %d has %d %s below the top one."
                              % (len(steps), "step" if len(steps) == 1 else "steps", m["capacity"], m["capacity"] - 1,
                                 "round" if m["capacity"] == 2 else "rounds"))
            if doc["version"] < STEPS_AND_RAILS_VERSION:
                doc["warnings"].append(it["id"] + ': magazine.stack.topSteps: top steps need "version": 4 or more, so they were ignored.')
            else:
                st["topSteps"] = steps
        m["stack"] = st
    m["colliders"] = _opt_enum(mv, "colliders", "magazine.colliders", COLLIDER_SOURCES, None)
    m["inLoot"] = _opt_bool(mv, "inLoot", "magazine.inLoot", False)
    m["calibers"] = _ref_list(doc, mv, "calibers", "magazine.calibers", "caliber")
    return m


def _hide(o, key, p, words, names, dflt):
    """one of the words, or "list" with the names added; dflt when missing"""
    v = o.get(key)
    if v is None:
        return dflt
    what = "must be " + ", ".join(words) + ", or a list of the template's object names."
    if isinstance(v, str):
        if v not in words:
            raise Mistake(p, what)
        return v
    if not isinstance(v, list):
        raise Mistake(p, what)
    for k, e in enumerate(v):
        if not isinstance(e, str) or len(e) == 0:
            raise Mistake("%s[%d]" % (p, k), "must be an object's name.")
        names.append(e)
    return "list"


# ---------------------------------------------------------------------------------------------- format 2: guns
def _firearm(doc, v, it, names):
    fv = v.get("firearm")
    if fv is None:
        raise Mistake("firearm", "is required for a firearm_from_template.")
    _obj(fv, "firearm")
    f = {"template": _req_text(fv, "template", "firearm.template"), "parts": [], "hideTemplateNames": [], "points": {}}
    bound = set()
    for k, e in enumerate(_opt_list(fv, "parts", "firearm.parts")):
        q = "firearm.parts[%d]" % k
        _obj(e, q)
        part = {"part": _opt_text(e, "part", q + ".part"), "role": _opt_text(e, "role", q + ".role"), "node": None}
        if part["part"] is not None and part["role"] is not None:
            raise Mistake(q, "has part and role: give one of the two.")
        if part["part"] is None and part["role"] is None:
            raise Mistake(q, "needs part or role.")
        if part["part"] is not None and len(part["part"]) == 0:
            raise Mistake(q + ".part", "must not be empty.")
        if part["role"] is not None and part["role"] not in PART_ROLES:
            doc["warnings"].append(it["id"] + ": " + q + ".role: the role " + part["role"] + " is unknown, so the binding was ignored.")
            continue
        part["node"] = _req_text(e, "node", q + ".node")
        if part["node"] not in names:
            raise Mistake(q + ".node", "no node of the item is named " + part["node"] + ".")
        if part["node"] in bound:
            raise Mistake(q + ".node", "another binding already names the node " + part["node"] + ".")
        bound.add(part["node"])
        part["pivot"] = _opt_bool(e, "pivot", q + ".pivot", False)
        if part["pivot"] and part["role"] in ACTION_ROLES:
            doc["warnings"].append(it["id"] + ": " + q + ".pivot: the action point places the " + part["role"] + ", so it was ignored.")
        part["motion"] = _part_motion(doc, e, it, part, q)
        f["parts"].append(part)
    f["hideTemplate"] = _hide(fv, "hideTemplate", "firearm.hideTemplate", FIREARM_HIDES, f["hideTemplateNames"], "all")
    f["colliders"] = _opt_enum(fv, "colliders", "firearm.colliders", COLLIDER_SOURCES, None)
    pv = fv.get("points")
    if pv is not None:
        _obj(pv, "firearm.points")
        for key, val in pv.items():
            q = "firearm.points." + key
            entry = key == WELL_ENTRY_POINT
            if key not in POINT_NAMES and not _prefixed(key, RAIL_POINT) and not entry and not extra_fore_grip(key):
                doc["warnings"].append(it["id"] + ": " + q + ": the point " + key + " is unknown, so it was ignored.")
                continue
            if val is None:
                continue
            if entry and doc["version"] < STEPS_AND_RAILS_VERSION:
                doc["warnings"].append(it["id"] + ": " + q + ': the point wellEntry needs "version": 4 or more, so it was ignored.')
                continue
            if not isinstance(val, str):
                raise Mistake(q, "must be a node's name.")
            if val not in names:
                raise Mistake(q, "no node of the item is named " + val + ".")
            f["points"][key] = val
    # an extra hold copies the template's fore grip: without a foreGrip point there is no first to copy
    if FORE_GRIP_POINT not in f["points"]:
        for key in list(f["points"]):
            if extra_fore_grip(key):
                doc["warnings"].append(it["id"] + ": firearm.points." + key + ": an extra fore grip needs firearm.points.foreGrip, so it was ignored.")
                del f["points"][key]
    f["rails"] = _rails(doc, fv, it, names)
    f["muzzleMounts"], f["muzzleThreadLength"] = _muzzle_mounts(doc, fv, it)
    f["hands"] = _hands(doc, fv, it)
    f["slideTravel"] = _opt_num_n(fv, "slideTravel", "firearm.slideTravel", 0.0, None, False)
    f["recoilFactor"] = _opt_num_n(fv, "recoilFactor", "firearm.recoilFactor", 0.0, None, True)
    f["inaccuracyMOA"] = _opt_num_n(fv, "inaccuracyMOA", "firearm.inaccuracyMOA", 0.0, None, False)
    f["shotSoundFrom"] = _opt_text(fv, "shotSoundFrom", "firearm.shotSoundFrom")
    if f["shotSoundFrom"] is not None and len(f["shotSoundFrom"]) == 0:
        raise Mistake("firearm.shotSoundFrom", "must not be empty.")
    f["keepTags"] = _opt_bool(fv, "keepTags", "firearm.keepTags", False)
    f["calibers"] = _ref_list(doc, fv, "calibers", "firearm.calibers", "caliber")
    f["fits"] = _ref_list(doc, fv, "fits", "firearm.fits", "magazineFit")
    return f


# ---------------------------------------------------------------------------------------------- format 4: rails
def _rails(doc, fv, it, names):
    """firearm.rails: rails of the gun's own, each on a node with a length and a mount type"""
    rv = fv.get("rails")
    if rv is None:
        return []
    if not isinstance(rv, list):
        raise Mistake("firearm.rails", "must be a list.")
    nodes, named, rails = set(), set(), []
    for k, e in enumerate(rv):
        q = "firearm.rails[%d]" % k
        _obj(e, q)
        r = {"node": _req_text(e, "node", q + ".node")}
        if r["node"] not in names:
            raise Mistake(q + ".node", "no node of the item is named " + r["node"] + ".")
        if r["node"] in nodes:
            raise Mistake(q + ".node", "another rail already sits on the node " + r["node"] + ".")
        nodes.add(r["node"])
        name = _opt_text(e, "name", q + ".name")
        if name is not None and len(name) == 0:
            raise Mistake(q + ".name", "must not be empty.")
        r["name"] = name if name is not None else r["node"]
        if r["name"] in named:
            raise Mistake(q + ".name", "another rail already has the name " + r["name"] + ".")
        named.add(r["name"])
        r["length"] = _req_num(e, "length", q + ".length", 0.0, None, False)
        t = _opt_text(e, "type", q + ".type")
        r["type"] = t if t is not None else PICATINNY
        ext = r["type"].startswith("extref://") and len(r["type"]) > 9 and " " not in r["type"]
        own = r["type"].startswith("own:") and bool(ID_CHARS.match(r["type"][4:]))
        if not ext and not own:
            raise Mistake(q + ".type", "must be a full content ID (extref://...) or own:<id>.")
        _own_mount_type(doc, r["type"], q + ".type")
        rails.append(r)
    if not rails:
        return []
    if doc["version"] < STEPS_AND_RAILS_VERSION:
        doc["warnings"].append(it["id"] + ': firearm.rails: rails of a gun\'s own need "version": 4 or more, so they were ignored.')
        return []
    return rails


# ---------------------------------------------------------------------------------------------- format 8: muzzle mounts
def _muzzle_mounts(doc, fv, it):
    """firearm.muzzleMounts (None: the template's, empty: none) and firearm.muzzleThreadLength, as (list, length)"""
    mv = fv.get("muzzleMounts")
    lst = None
    if mv is not None:
        if not isinstance(mv, list):
            raise Mistake("firearm.muzzleMounts", "must be a list.")
        lst = []
        for k, e in enumerate(mv):
            q = "firearm.muzzleMounts[%d]" % k
            if not isinstance(e, str) or not _mount_type_name(e):
                raise Mistake(q, "must be template, a game mount type's ID, such as MuzzleThreaded_Narrow, or its full content ID.")
            if e in lst:
                raise Mistake(q, "the mount type " + e + " is named twice.")
            lst.append(e)
    length = _opt_num_n(fv, "muzzleThreadLength", "firearm.muzzleThreadLength", 0.0, MAX_THREAD_LENGTH, True)
    if lst is None and length is None:
        return None, None
    if doc["version"] < MUZZLE_MOUNTS_VERSION:
        doc["warnings"].append(it["id"] + ": firearm." + ("muzzleMounts" if lst is not None else "muzzleThreadLength")
                               + ': muzzle mounts need "version": %d or more, so they were ignored.' % MUZZLE_MOUNTS_VERSION)
        return None, None
    return lst, length


# ---------------------------------------------------------------------------------------------- format 8: own motion
def _part_motion(doc, e, it, part, q):
    """firearm.parts[].motion: {"type", "axis", "at": one value for each of the role's positions, in MOTION_POSITIONS order},
    or None. A position left out is 0, one the role does not have is ignored with a warning. A motion on a role that takes
    none, on a part bound by name, or in a package below version 8 is ignored with a warning"""
    mv = e.get("motion")
    if mv is None:
        return None
    p = q + ".motion"
    _obj(mv, p)
    m = {"type": _req_enum(mv, "type", p + ".type", MOTION_TYPES), "axis": _req_enum(mv, "axis", p + ".axis", MOTION_AXES)}
    av = _need(mv, "at", p + ".at")
    _obj(av, p + ".at")
    names = MOTION_POSITIONS.get(part["role"]) if part["role"] is not None else None
    hi = MAX_MOTION_TURN if m["type"] == "rotation" else MAX_MOTION_MOVE
    at = [0.0] * (len(names) if names else 0)
    unknown = []
    for key, val in av.items():
        x = _num(val, p + ".at." + key, -hi, hi, False)
        if names and key in names:
            at[names.index(key)] = x
        else:
            unknown.append(key)
    if names is None:
        why = ("the role " + part["role"] + " takes no motion of its own") if part["role"] is not None else "only a part bound by role takes a motion of its own"
        doc["warnings"].append(it["id"] + ": " + p + ": " + why + ", so it was ignored.")
        return None
    for u in unknown:
        doc["warnings"].append(it["id"] + ": " + p + ".at." + u + ": the " + part["role"] + " has no position " + u + ", so it was ignored.")
    if doc["version"] < PART_MOTION_VERSION:
        doc["warnings"].append(it["id"] + ": " + p + ': a part\'s own motion needs "version": %d or more, so it was ignored.' % PART_MOTION_VERSION)
        return None
    m["at"] = at
    return m


# ---------------------------------------------------------------------------------------------- format 8: hands
def _hands(doc, fv, it):
    """firearm.hands: a control's name to the hand that may work it (both, left, right, or none), or None for every
    control the template's. A control left out or null keeps the template's, one TubeKit does not know is ignored with a
    warning, and below version 8 the whole object is ignored with one warning"""
    hv = fv.get("hands")
    if hv is None:
        return None
    _obj(hv, "firearm.hands")
    hands = {}
    for key, val in hv.items():
        q = "firearm.hands." + key
        if key not in HAND_CONTROLS:
            doc["warnings"].append(it["id"] + ": " + q + ": TubeKit knows no control " + key + ", so it was ignored.")
            continue
        if val is None:
            continue
        if not isinstance(val, str) or val not in HAND_CHOICES:
            raise Mistake(q, "must be both, left, right, or none.")
        hands[key] = val
    if not hands:
        return None
    if doc["version"] < CONTROL_HANDS_VERSION:
        doc["warnings"].append(it["id"] + ': firearm.hands: the hands of a gun\'s controls need "version": %d or more, so they were ignored.' % CONTROL_HANDS_VERSION)
        return None
    return hands


def _mount_type_name(s):
    """template, a game ID of letters, digits, and underscores, or a full content ID"""
    return s == "template" or bool(ID_CHARS.match(s)) or (s.startswith("extref://") and len(s) > 9 and " " not in s)


def _mount_cover(v, p):
    """a node's mount cover: the mount it follows, and whether the node hides or shows while something is on it"""
    _obj(v, p)
    m = _opt_text(v, "mount", p + ".mount")
    mc = {"mount": m if m is not None else MUZZLE_MOUNT}
    if mc["mount"] != MUZZLE_MOUNT and not _prefixed(mc["mount"], RAIL_POINT):
        raise Mistake(p + ".mount", "must be muzzle or rail:<name>.")
    mc["whileMounted"] = _opt_enum(v, "whileMounted", p + ".whileMounted", COVER_STATES, "hide")
    return mc


def _node(v, p, file_size=None):
    _obj(v, p)
    n = {"name": _req_text(v, "name", p + ".name")}
    n["parent"] = _opt_text(v, "parent", p + ".parent")
    if n["parent"] == n["name"]:
        raise Mistake(p + ".parent", "a node cannot be its own parent.")
    n["pos"] = _opt_vec(v, "pos", p + ".pos", 3, [0.0, 0.0, 0.0])
    n["rot"] = _opt_rot(v, "rot", p + ".rot", [0.0, 0.0, 0.0, 1.0])
    n["scale"] = _opt_vec(v, "scale", p + ".scale", 3, [1.0, 1.0, 1.0])
    for k in range(3):
        if n["scale"][k] == 0:
            raise Mistake(p + ".scale", "must have no 0.")
    n["mesh"] = None
    if v.get("mesh") is not None:
        n["mesh"] = _opt_int(v, "mesh", p + ".mesh", 0, INT_MAX, 0)
    n["materials"] = []
    for k, mid in enumerate(_opt_list(v, "materials", p + ".materials")):
        if not isinstance(mid, str):
            raise Mistake("%s.materials[%d]" % (p, k), "must be a material's id.")
        n["materials"].append(mid)
    n["primitive"] = None
    if v.get("primitive") is not None:
        n["primitive"] = _enum(v["primitive"], p + ".primitive", PRIMITIVES)
        if n["mesh"] is not None:
            raise Mistake(p + ".primitive", "a node has a mesh or a primitive, not both.")
    n["gamePart"] = None
    if v.get("gamePart") is not None:
        if n["mesh"] is not None or n["primitive"] is not None:
            raise Mistake(p + ".gamePart", "a node draws a mesh of its own, a primitive, or a game part, only one.")
        n["gamePart"] = _game_part(v["gamePart"], p + ".gamePart")
    if (n["mesh"] is not None or n["primitive"] is not None) and not n["materials"] and v.get("materials") is None:
        raise Mistake(p + ".materials", "is required with a mesh or a primitive.")
    n["castShadows"] = _opt_bool(v, "castShadows", p + ".castShadows", False)
    n["colliders"] = [_collider(c, "%s.colliders[%d]" % (p, k)) for k, c in enumerate(_opt_list(v, "colliders", p + ".colliders"))]
    n["role"] = _opt_text(v, "role", p + ".role")
    n["showWhen"] = _opt_text(v, "showWhen", p + ".showWhen")
    n["light"] = None
    if v.get("light") is not None:
        n["light"] = _light(v["light"], p + ".light")
    n["laser"] = n["reflex"] = n["scope"] = n["mount"] = None
    if v.get("laser") is not None:
        n["laser"] = _laser(v["laser"], p + ".laser")
    if v.get("reflex") is not None:
        n["reflex"] = _reflex(v["reflex"], p + ".reflex", file_size)
    if v.get("scope") is not None:
        n["scope"] = _scope(v["scope"], p + ".scope", file_size)
    if v.get("mount") is not None:
        n["mount"] = _mount(v["mount"], p + ".mount")
    n["mountCover"] = None
    if v.get("mountCover") is not None:
        n["mountCover"] = _mount_cover(v["mountCover"], p + ".mountCover")
    return n


# ---------------------------------------------------------------------------------------------- format 6: working parts
def _copy_from(o, p, dflt):
    """a game item's ID to copy from: text that is not empty, or the default"""
    s = _opt_text(o, "copyFrom", p + ".copyFrom")
    if s is None:
        return dflt
    if len(s) == 0 or " " in s:
        raise Mistake(p + ".copyFrom", "must be a game item's ID, such as " + dflt + ".")
    return s


def _reticle(o, p, file_size):
    r = _opt_path(o, "reticle", p + ".reticle", ".f45t")
    if r is not None and file_size is not None and file_size(r) < 0:
        raise Mistake(p + ".reticle", "the file " + r + " is missing.")
    return r


def _laser(v, p):
    _obj(v, p)
    lz = {"copyFrom": _copy_from(v, p, "Laser_Nstar"), "color": None}
    if v.get("color") is not None:
        lz["color"] = _color_value(v["color"], p + ".color", None)
    lz["range"] = _opt_num_n(v, "range", p + ".range", 0.0, None, True)
    lz["on"] = _opt_bool(v, "on", p + ".on", False)
    return lz


def _reflex(v, p, file_size):
    _obj(v, p)
    r = {"copyFrom": _copy_from(v, p, "Reflex_MicroT2")}
    r["holographic"] = _opt_bool_n(v, "holographic", p + ".holographic")
    r["distance"] = _opt_num_n(v, "distance", p + ".distance", 0.0, None, True)
    r["reticle"] = _reticle(v, p, file_size)
    r["reticleSize"] = _opt_num(v, "reticleSize", p + ".reticleSize", 0.0, None, 1.0, True)
    r["colors"] = None
    cl = v.get("colors")
    if cl is not None:
        if not isinstance(cl, list):
            raise Mistake(p + ".colors", "must be a list.")
        if not cl:
            raise Mistake(p + ".colors", "must have at least one color, or be left out for the game sight's.")
        r["colors"] = [_color_value(c, "%s.colors[%d]" % (p, k), 1.0) for k, c in enumerate(cl)]
    r["brightness"] = None
    bl = v.get("brightness")
    if bl is not None:
        if not isinstance(bl, list):
            raise Mistake(p + ".brightness", "must be a list.")
        if not bl:
            raise Mistake(p + ".brightness", "must have at least one step, or be left out for the game sight's.")
        r["brightness"] = [_num(b, "%s.brightness[%d]" % (p, k), 0.0, None, True) for k, b in enumerate(bl)]
    return r


def _scope(v, p, file_size):
    _obj(v, p)
    s = {"copyFrom": _copy_from(v, p, "Scope_VRZ_1_6x24mm")}
    s["objective"] = _opt_text(v, "objective", p + ".objective")
    s["ring"] = _opt_text(v, "ring", p + ".ring")
    s["zoom"] = None
    if v.get("zoom") is not None:
        s["zoom"] = _vec(v["zoom"], p + ".zoom", 2)
        if not s["zoom"][0] > 0:
            raise Mistake(p + ".zoom", "the lowest zoom must be above 0.")
        if s["zoom"][1] < s["zoom"][0]:
            raise Mistake(p + ".zoom", "the highest zoom must be at least the lowest.")
    s["fieldOfView"] = _opt_num_n(v, "fieldOfView", p + ".fieldOfView", None, None, False)
    if s["fieldOfView"] is not None and not (0 < s["fieldOfView"] < 90):
        raise Mistake(p + ".fieldOfView", "must be above 0 and below 90.")
    s["ringTurn"] = _opt_num_n(v, "ringTurn", p + ".ringTurn", None, None, False)
    if s["ringTurn"] is not None and s["ringTurn"] == 0:
        raise Mistake(p + ".ringTurn", "must not be 0.")
    s["reticle"] = _reticle(v, p, file_size)
    s["reticleSize"] = _opt_num(v, "reticleSize", p + ".reticleSize", 0.0, None, 1.0, True)
    return s


def _mount(v, p):
    _obj(v, p)
    t = _opt_text(v, "type", p + ".type")
    m = {"type": t if t is not None else PICATINNY}
    ext = m["type"].startswith("extref://") and len(m["type"]) > 9 and " " not in m["type"]
    own = m["type"].startswith("own:") and bool(ID_CHARS.match(m["type"][4:]))
    if not ext and not own:
        raise Mistake(p + ".type", "must be a full content ID (extref://...) or own:<id>.")
    m["length"] = _req_num(v, "length", p + ".length", 0.0, None, False)
    return m


def _own_mount_type(doc, s, p):
    """format 6: own:<id> names a mountType definition of the package (older formats keep it, and it fits nothing)"""
    if doc["version"] < PARTS_VERSION or s is None or not s.startswith("own:"):
        return
    d = _find(doc["definitions"], "id", s[4:])
    if d is None or d["kind"] != "mountType":
        raise Mistake(p, "no mount type of the package's definitions has the id " + s[4:] + ".")


def _part_count(n):
    return sum(1 for f in PART_FIELDS if n[f] is not None)


def _first_part(n):
    for f in PART_FIELDS:
        if n[f] is not None:
            return f
    return "mount"


def _draws(n):
    return n["mesh"] is not None or n["primitive"] is not None


def _parts(doc, it, names, template, mounts_only=False):
    """the working parts' rules, which need the whole item: one part per node, one sight per item, a lens that draws,
    nodes that exist, a laser on an item with a grab point, a ring on an item a hand can take, and mount types the
    package declares. A template kind, or a package below version 6, has them ignored with a warning"""
    sights = 0
    for n, node in enumerate(it["nodes"]):
        p = "nodes[%d]" % n
        if _part_count(node) == 0:
            continue
        if template:
            doc["warnings"].append(it["id"] + ": " + p + "." + _first_part(node) +
                                   ": lasers, sights, scopes, and mounts are for props and attachments, so it was ignored.")
            for f in PART_FIELDS:
                node[f] = None
            continue
        if mounts_only and node["mount"] is None:
            doc["warnings"].append(it["id"] + ": " + p + "." + _first_part(node) + ": a muzzle device takes only a mount of its own, so it was ignored.")
            for f in PART_FIELDS:
                node[f] = None
            continue
        if doc["version"] < PARTS_VERSION:
            doc["warnings"].append(it["id"] + ": " + p + "." + _first_part(node) +
                                   ': lasers, sights, scopes, and mounts need "version": %d or more, so it was ignored.' % PARTS_VERSION)
            for f in PART_FIELDS:
                node[f] = None
            continue
        if _part_count(node) > 1:
            raise Mistake(p, "a node has at most one of laser, reflex, scope, and mount.")
        part = _first_part(node)
        if node["reflex"] is not None or node["scope"] is not None:
            sights += 1
            if sights > 1:
                raise Mistake(p + "." + part, "another node already has a sight, and an item has one.")
            if not _draws(node):
                raise Mistake(p + "." + part, "the node draws the lens: give it a mesh or a primitive.")
        s = node["scope"]
        if s is not None:
            if s["objective"] is not None:
                if s["objective"] == node["name"]:
                    raise Mistake(p + ".scope.objective", "must be another node than the eyepiece.")
                o = _find(it["nodes"], "name", s["objective"])
                if o is None:
                    raise Mistake(p + ".scope.objective", "no node of the item is named " + s["objective"] + ".")
                if not _draws(o):
                    raise Mistake(p + ".scope.objective", "the node " + s["objective"] + " draws no lens: give it a mesh or a primitive.")
            if s["ring"] is not None:
                if s["ring"] == node["name"]:
                    raise Mistake(p + ".scope.ring", "must be another node than the eyepiece.")
                if s["ring"] not in names:
                    raise Mistake(p + ".scope.ring", "no node of the item is named " + s["ring"] + ".")
                if it["grab"] is None:
                    doc["warnings"].append(it["id"] + ": " + p + ".scope.ring: no hand can take the item, so there is no ring to twist, and it was ignored.")
                    s["ring"] = None
        if node["laser"] is not None and (it["grab"] is None or not it["grab"]["points"]):
            doc["warnings"].append(it["id"] + ": " + p + ".laser: the item has no grab point, and the game's laser switch reads the hand on one, "
                                   "so the laser was ignored.")
            node["laser"] = None
        if node["mount"] is not None:
            _own_mount_type(doc, node["mount"]["type"], p + ".mount.type")


def _light(v, p):
    _obj(v, p)
    lt = {"type": _req_enum(v, "type", p + ".type", LIGHT_TYPES)}
    lt["color"] = _opt_color(v, "color", p + ".color", [1.0, 1.0, 1.0, 1.0], None)
    lt["intensity"] = _opt_num(v, "intensity", p + ".intensity", 0.0, None, 1.0)
    lt["range"] = _opt_num(v, "range", p + ".range", 0.0, None, 10.0, True)
    lt["spotAngle"] = _opt_num(v, "spotAngle", p + ".spotAngle", 0.0, 179.0, 30.0, True)
    lt["innerAngle"] = None
    if v.get("innerAngle") is not None:
        lt["innerAngle"] = _opt_num(v, "innerAngle", p + ".innerAngle", 0.0, 179.0, 0.0)
        if lt["innerAngle"] > lt["spotAngle"]:
            raise Mistake(p + ".innerAngle", "must be at most the spot angle.")
    lt["shadows"] = _opt_bool(v, "shadows", p + ".shadows", False)
    return lt


def _toggle_sound(doc, o, key, p):
    s = _opt_text(o, key, p)
    if s is None:
        return None
    snd = _find(doc["sounds"], "id", s)
    if snd is None:
        raise Mistake(p, "no sound has the id " + s + ".")
    if snd["broken"] is not None:
        raise Mistake(p, snd["broken"])
    return s


def _collider(v, p):
    _obj(v, p)
    c = {"shape": _req_enum(v, "shape", p + ".shape", SHAPES), "mesh": None, "size": None, "radius": 0.0, "height": 0.0, "axis": 1}
    c["center"] = _opt_vec(v, "center", p + ".center", 3, [0.0, 0.0, 0.0])
    c["surface"] = _opt_text(v, "surface", p + ".surface")
    if c["surface"] is not None and len(c["surface"]) == 0:
        raise Mistake(p + ".surface", "must not be empty.")
    if c["shape"] == "box":
        c["size"] = _req_vec(v, "size", p + ".size", 3)
        for k in range(3):
            if not c["size"][k] > 0:
                raise Mistake(p + ".size", "must be 3 numbers above 0.")
    elif c["shape"] == "sphere":
        c["radius"] = _req_num(v, "radius", p + ".radius", 0.0, None, True)
    elif c["shape"] == "capsule":
        c["radius"] = _req_num(v, "radius", p + ".radius", 0.0, None, True)
        c["height"] = _req_num(v, "height", p + ".height", 0.0, None)
        c["axis"] = _opt_int(v, "axis", p + ".axis", 0, 2, 1)
    else:
        if v.get("mesh") is None:
            raise Mistake(p + ".mesh", "is required for a convexMesh collider.")
        c["mesh"] = _opt_int(v, "mesh", p + ".mesh", 0, INT_MAX, 0)
    return c


def _default_grab():
    return {"distance": True, "distanceWhileKinematic": False, "twoHanded": False, "volume": True, "pullToPalm": True, "points": []}


def _grab(v, p, nodes):
    _obj(v, p)
    g = {"distance": _opt_bool(v, "distance", p + ".distance", True),
         "distanceWhileKinematic": _opt_bool(v, "distanceWhileKinematic", p + ".distanceWhileKinematic", False),
         "twoHanded": _opt_bool(v, "twoHanded", p + ".twoHanded", False),
         "volume": _opt_bool(v, "volume", p + ".volume", True),
         "pullToPalm": _opt_bool(v, "pullToPalm", p + ".pullToPalm", True), "points": []}
    used = set()
    for k, e in enumerate(_opt_list(v, "points", p + ".points")):
        q = "%s.points[%d]" % (p, k)
        _obj(e, q)
        gp = {"name": _opt_text(e, "name", q + ".name")}
        if gp["name"] is None:
            gp["name"] = "Grip"
            c = 2
            while gp["name"] in used:
                gp["name"] = "Grip%d" % c
                c += 1
        if len(gp["name"]) == 0:
            raise Mistake(q + ".name", "must not be empty.")
        if gp["name"] in used:
            raise Mistake(q + ".name", "another grab point already has the name " + gp["name"] + ".")
        used.add(gp["name"])
        gp["node"] = _opt_text(e, "node", q + ".node")
        if gp["node"] is not None and gp["node"] not in nodes:
            raise Mistake(q + ".node", "no node of the item is named " + gp["node"] + ".")
        gp["copyFrom"] = _req_text(e, "copyFrom", q + ".copyFrom")
        gp["copyPoint"] = _opt_text(e, "copyPoint", q + ".copyPoint")
        gp["pos"] = _opt_vec(e, "pos", q + ".pos", 3, [0.0, 0.0, 0.0])
        gp["rot"] = _opt_rot(e, "rot", q + ".rot", [0.0, 0.0, 0.0, 1.0])
        gp["shape"] = _opt_enum(e, "shape", q + ".shape", GRAB_SHAPES, "point")
        gp["edgeLength"] = _opt_num(e, "edgeLength", q + ".edgeLength", 0.0, None, 0.0)
        if gp["shape"] == "edge" and not gp["edgeLength"] > 0:
            raise Mistake(q + ".edgeLength", "must be above 0 for an edge.")
        gp["slide"] = _opt_bool(e, "slide", q + ".slide", False)
        gp["nearOnly"] = _opt_bool(e, "nearOnly", q + ".nearOnly", False)
        gp["hands"] = _opt_enum(e, "hands", q + ".hands", HAND_SIDES, "both")
        gp["distanceMultiplier"] = _opt_num(e, "distanceMultiplier", q + ".distanceMultiplier", 0.0, None, 1.0, True)
        gp["copiesAround"] = _opt_int(e, "copiesAround", q + ".copiesAround", 0, 64, 0)
        gp["copiesAxis"] = _opt_vec(e, "copiesAxis", q + ".copiesAxis", 3, [0.0, 1.0, 0.0])
        if gp["copiesAxis"] == [0.0, 0.0, 0.0] or all(x == 0 for x in gp["copiesAxis"]):
            raise Mistake(q + ".copiesAxis", "must not be all 0.")
        g["points"].append(gp)
    return g


def _attachment(v, p):
    _obj(v, p)
    a = {"kind": _opt_enum(v, "kind", p + ".kind", ATTACHMENT_KINDS, "other"), "mounts": [], "railFootprint": None}
    mv = v.get("mounts")
    if mv is None:
        a["mounts"].append(PICATINNY)
    else:
        if not isinstance(mv, list):
            raise Mistake(p + ".mounts", "must be a list.")
        if not mv:
            raise Mistake(p + ".mounts", "must name at least one mount type.")
        for k, m in enumerate(mv):
            q = "%s.mounts[%d]" % (p, k)
            if not isinstance(m, str):
                raise Mistake(q, "must be text.")
            ext = m.startswith("extref://") and len(m) > 9 and " " not in m
            own = m.startswith("own:") and bool(ID_CHARS.match(m[4:]))
            if not ext and not own:
                raise Mistake(q, "must be a full content ID (extref://...) or own:<id>.")
            a["mounts"].append(m)
    if v.get("railFootprint") is not None:
        a["railFootprint"] = _req_vec(v, "railFootprint", p + ".railFootprint", 2)
        if a["railFootprint"][1] < a["railFootprint"][0]:
            raise Mistake(p + ".railFootprint", "from must be at most to.")
    a["allowDirectGrab"] = _opt_bool(v, "allowDirectGrab", p + ".allowDirectGrab", True)
    a["railSoundsFrom"] = _opt_text(v, "railSoundsFrom", p + ".railSoundsFrom")
    if a["railSoundsFrom"] is not None and len(a["railSoundsFrom"]) == 0:
        raise Mistake(p + ".railSoundsFrom", "must not be empty.")
    return a


# ---------------------------------------------------------------------------------------------- value checks
def _obj(v, p):
    if not isinstance(v, dict):
        raise Mistake(p, "must be an object.")


def _need(o, key, p):
    v = o.get(key)
    if v is None:
        raise Mistake(p, "is required.")
    return v


def _req_text(o, key, p):
    v = _need(o, key, p)
    if not isinstance(v, str):
        raise Mistake(p, "must be text.")
    if len(v) == 0:
        raise Mistake(p, "must not be empty.")
    return v


def _opt_text(o, key, p):
    v = o.get(key)
    if v is None:
        return None
    if not isinstance(v, str):
        raise Mistake(p, "must be text.")
    return v


def _req_int(o, key, p, lo, hi):
    return _int(_need(o, key, p), p, lo, hi)


def _opt_int(o, key, p, lo, hi, dflt):
    v = o.get(key)
    if v is None:
        return dflt
    return _int(v, p, lo, hi)


def _int(v, p, lo, hi):
    if not _is_whole(v):
        raise Mistake(p, "must be a whole number.")
    if v < lo or v > hi:
        raise Mistake(p, ("must be %d or more." % lo) if hi == INT_MAX else ("must be from %d to %d." % (lo, hi)))
    return int(v)


def _opt_int_n(o, key, p, lo, hi):
    """None when missing or null: the template's value"""
    v = o.get(key)
    if v is None:
        return None
    return _int(v, p, lo, hi)


def _opt_num_n(o, key, p, lo, hi, above):
    """None when missing or null: the template's value"""
    v = o.get(key)
    if v is None:
        return None
    return _num(v, p, lo, hi, above)


def _opt_bool_n(o, key, p):
    v = o.get(key)
    if v is None:
        return None
    if not isinstance(v, bool):
        raise Mistake(p, "must be true or false.")
    return v


def _fmt(f):
    s = ("%.3f" % f).rstrip("0").rstrip(".")
    return "0" if s in ("-0", "") else s


def _req_num(o, key, p, lo, hi, above=False):
    return _num(_need(o, key, p), p, lo, hi, above)


def _opt_num(o, key, p, lo, hi, dflt, above=False):
    v = o.get(key)
    if v is None:
        return dflt
    return _num(v, p, lo, hi, above)


def _num(v, p, lo, hi, above):
    """lo None: no lower limit; hi None: no upper limit"""
    if not _is_num(v):
        raise Mistake(p, "must be a number.")
    d = float(v)
    if d > FLOAT_MAX or d < -FLOAT_MAX:
        raise Mistake(p, "is out of range.")
    if above and not d > lo:
        raise Mistake(p, "must be above " + _fmt(lo) + ".")
    if not above and lo is not None and d < lo:
        raise Mistake(p, ("must be " + _fmt(lo) + " or more.") if hi is None else ("must be from " + _fmt(lo) + " to " + _fmt(hi) + "."))
    if hi is not None and d > hi:
        raise Mistake(p, "must be from " + _fmt(lo) + " to " + _fmt(hi) + ".")
    return d


def _opt_bool(o, key, p, dflt):
    v = o.get(key)
    if v is None:
        return dflt
    if not isinstance(v, bool):
        raise Mistake(p, "must be true or false.")
    return v


def join(a):
    if len(a) == 1:
        return a[0]
    if len(a) == 2:
        return a[0] + " or " + a[1]
    return ", ".join(a[:-1]) + ", or " + a[-1]


def _req_enum(o, key, p, choices):
    return _enum(_need(o, key, p), p, choices)


def _opt_enum(o, key, p, choices, dflt):
    v = o.get(key)
    if v is None:
        return dflt
    return _enum(v, p, choices)


def _enum(v, p, choices):
    if not isinstance(v, str) or v not in choices:
        raise Mistake(p, "must be one of " + join(choices) + ".")
    return v


def _req_list(o, key, p):
    v = _need(o, key, p)
    if not isinstance(v, list):
        raise Mistake(p, "must be a list.")
    return v


def _opt_list(o, key, p):
    v = o.get(key)
    if v is None:
        return []
    if not isinstance(v, list):
        raise Mistake(p, "must be a list.")
    return v


def _vec(v, p, n):
    if not isinstance(v, list) or len(v) != n:
        raise Mistake(p, "must be %d numbers." % n)
    out = []
    for e in v:
        if not _is_num(e) or float(e) > FLOAT_MAX or float(e) < -FLOAT_MAX:
            raise Mistake(p, "must be %d numbers." % n)
        out.append(float(e))
    return out


def _req_vec(o, key, p, n):
    return _vec(_need(o, key, p), p, n)


def _opt_vec(o, key, p, n, dflt):
    v = o.get(key)
    if v is None:
        return list(dflt)
    return _vec(v, p, n)


def _opt_rot(o, key, p, dflt):
    v = o.get(key)
    if v is None:
        return list(dflt)
    return _rot(v, p)


def _rot(v, p):
    """a rotation: 4 numbers of length 1 within 0.01, made length 1"""
    q = _vec(v, p, 4)
    ln = math.sqrt(sum(x * x for x in q))
    if abs(ln - 1.0) > 0.01:
        raise Mistake(p, "must be a rotation: 4 numbers of length 1.")
    return [x / ln for x in q]


def _opt_color(o, key, p, dflt, hi):
    """3 or 4 numbers from 0 to hi (None: no upper limit); a missing alpha is 1"""
    v = o.get(key)
    if v is None:
        return list(dflt)
    return _color_value(v, p, hi)


def _color_value(v, p, hi):
    """a color value: 3 or 4 numbers from 0 to hi (None: no upper limit); a missing alpha is 1"""
    if not isinstance(v, list) or len(v) not in (3, 4):
        raise Mistake(p, "must be 3 or 4 numbers.")
    c = _vec(v, p, len(v))
    for k, x in enumerate(c):
        if x < 0 or (hi is not None and x > hi) or (k == 3 and x > 1):
            raise Mistake(p, "must be numbers, 0 or more." if hi is None else "must be numbers from 0 to 1.")
    return c if len(c) == 4 else c + [1.0]


def _opt_path(o, key, p, ext):
    v = o.get(key)
    if v is None:
        return None
    if not isinstance(v, str):
        raise Mistake(p, "must be a path in the package.")
    if not safe_path(v):
        raise Mistake(p, "must be a path inside the package, with forward slashes.")
    if not v.lower().endswith(ext):
        raise Mistake(p, "must be a " + ext + " file.")
    return v


def safe_path(s):
    if not s or "\\" in s or ":" in s or s.startswith("/"):
        return False
    for part in s.split("/"):
        if part in ("", ".", ".."):
            return False
    return not any(ord(c) < 0x20 for c in s)


# ---------------------------------------------------------------------------------------------- material rules
def material_plan(has_base=False, has_normal=False, has_packed=False, has_emission_map=False, emission=(0, 0, 0),
                  cutout=0.0, two_sided=False, blend="opaque", lit=False, vertex_colors=0.0, decal=None, particle=None):
    """what ModItems.GameMaterial makes of a material record (src\\Items\\Backend\\MaterialRules.cs, the same rules):
    {"shader", "keywords", "queue", "renderType", "flatNormal", "madePacked", "droppedEmission", "roughMetalVector", "floats"}. The floats
    are the ones the rules decide; the opaque ones are set from the game's own materials first. Format 9: lit (with blend
    transparent), vertex_colors, decal (a draw order or None), and particle (None or {"flipbookBlending", "cameraFade"}).
    roughMetalVector: a lit decal reads no packed map, so _OccRoughMetal is (1, roughness, metal) of its own values."""
    emits = any(e > 0 for e in list(emission)[:3])
    cull = 0 if two_sided else 2
    if particle is not None:
        add, see, cut = blend == "additive", blend != "opaque", cutout > 0
        fade = particle.get("cameraFade")
        flip = bool(particle.get("flipbookBlending"))
        kw = (["_ALPHATEST_ON"] if cut else []) + (["_EMISSION"] if emits else []) + (["_FADING_ON"] if fade else []) \
            + (["_FLIPBOOKBLENDING_ON"] if flip else []) + (["_SURFACE_TYPE_TRANSPARENT"] if see else [])
        floats = {"_Surface": 1 if see else 0, "_Blend": 2 if add else 0, "_SrcBlend": 5 if see else 1,
                  "_DstBlend": 0 if not see else 1 if add else 10, "_SrcBlendAlpha": 1, "_DstBlendAlpha": 0 if not see else 1 if add else 10,
                  "_ZWrite": 0 if see else 1, "_AlphaClip": 1 if cut else 0, "_Cutoff": cutout if cut else 0.5, "_Cull": cull,
                  "_ColorMode": 0, "_CameraFadingEnabled": 1 if fade else 0, "_SoftParticlesEnabled": 0, "_DistortionEnabled": 0,
                  "_FlipbookBlending": 1 if flip else 0}
        if fade:
            floats["_CameraNearFadeDistance"], floats["_CameraFarFadeDistance"] = fade[0], fade[1]
        return {"shader": "particle", "keywords": kw, "queue": 3000 if see else 2450 if cut else 2000,
                "renderType": "Transparent" if see else "TransparentCutout" if cut else "Opaque",
                "flatNormal": False, "madePacked": False, "droppedEmission": False, "roughMetalVector": False, "floats": floats}
    if blend == "transparent" and lit:
        # glass keeps its shine where it is clear (premultiplied), a decal adds nothing there (plain alpha blending)
        kw = ["_BASEALPHAMODE_ALPHAROUGH", "_SURFACE_TYPE_TRANSPARENT"] if decal is not None else \
            ["_ALPHAPREMULTIPLY_ON", "_BASEALPHAMODE_PBRMAP", "_NORMALMAP", "_SURFACE_TYPE_TRANSPARENT"]
        return {"shader": "standard", "keywords": kw,
                "queue": 2460 + decal if decal is not None else 3000, "renderType": "Transparent",
                "flatNormal": not has_normal, "madePacked": not has_packed, "droppedEmission": emits, "roughMetalVector": decal is not None,
                "floats": {"_BASEALPHAMODE": 2, "_Surface": 1, "_SrcBlend": 5 if decal is not None else 1, "_DstBlend": 10, "_SrcBlendAlpha": 1, "_DstBlendAlpha": 10,
                           "_ZWrite": 0, "_Cull": cull, "_EMISSION": 0, "_AlphaClip": 0, "_VertexColorStrength": vertex_colors}}
    if blend in ("transparent", "additive"):
        add = blend == "additive"
        return {"shader": "glow", "keywords": ["_SURFACE_TYPE_TRANSPARENT"], "queue": 2460 + decal if decal is not None else 3000,
                "renderType": "Transparent", "flatNormal": False, "madePacked": False, "droppedEmission": False, "roughMetalVector": False,
                "floats": {"_Surface": 1, "_Blend": 2 if add else 0, "_SrcBlend": 5, "_DstBlend": 1 if add else 10, "_SrcBlendAlpha": 1,
                           "_DstBlendAlpha": 1 if add else 10, "_ZWrite": 0, "_AlphaClip": 0, "_Cull": cull,
                           "_ColorMode": 0, "_CameraFadingEnabled": 0, "_SoftParticlesEnabled": 0, "_DistortionEnabled": 0, "_FlipbookBlending": 0}}
    emissive = emits
    cut = cutout > 0
    dropped = cut and emissive
    if dropped:
        emissive = False
    kw = (["_ALPHATEST_ON"] if cut else []) + ["_BASEALPHAMODE_PBRMAP"] + (["_EMISSION"] if emissive else []) + ["_NORMALMAP"]
    floats = {"_BASEALPHAMODE": 2, "_Cull": cull, "_EMISSION": 1 if emissive else 0, "_EmissionIntensity": 1 if emissive else 0,
              "_AlphaClip": 1 if cut else 0, "_AlphaToMask": 1 if cut else 0, "_QueueControl": 1 if cut else -1,
              "_Cutoff": cutout if cut else 0.5, "_ZWrite": 1, "_VertexColorStrength": vertex_colors}
    return {"shader": "standard", "keywords": kw, "queue": 2450 if cut else 2000, "renderType": "TransparentCutout" if cut else "Opaque",
            "flatNormal": not has_normal, "madePacked": not has_packed, "droppedEmission": dropped, "roughMetalVector": False, "floats": floats}


# ---------------------------------------------------------------------------------------------- folders
def read_folder(folder):
    """reads <folder>\\items.json with the folder's files checked, as TubeKit's LoadPackage does"""
    path = os.path.join(folder, "items.json")
    with open(path, "rb") as f:
        raw = f.read()
    try:
        text = raw.decode("utf-8")
    except UnicodeDecodeError as e:
        return _fail(read("{}"), "json", "not valid JSON: the file is not UTF-8 (" + str(e) + ").")

    def size(rel):
        p = os.path.join(folder, *rel.split("/"))
        return os.path.getsize(p) if os.path.isfile(p) else -1
    return read(text, size)


def main(argv):
    if len(argv) != 2:
        print(__doc__)
        return 2
    d = read_folder(argv[1])
    if d["error"]:
        print(d["error"])
        return 1
    print("format %d: %d item(s) read, %d skipped" % (d["version"], len(d["items"]), len(d["skipped"])))
    for key, why in d["skipped"]:
        print("  skipped %s: %s" % (key, why))
    if d["skins"] or d["skippedSkins"]:
        print("%d skin(s) read, %d skipped" % (len(d["skins"]), len(d["skippedSkins"])))
    for key, why in d["skippedSkins"]:
        print("  skipped skin %s: %s" % (key, why))
    for w in d["warnings"]:
        print("  warning: " + w)
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv))
