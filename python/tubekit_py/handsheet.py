"""The reader and checker of TubeKit's hand sheet, format tubekit.hand version 1 (docs\\HAND_SHEET.md).

A hand sheet is read from the author's own game by `tubekit.py hands`. It is a folder of files:

    hand.json               the skeleton (TubeKit's 26 joints, their rest places for both hands, the mirror rule), the
                            hand models, the items, and the run's problems ("format": "tubekit.hand")
    <model>.handmesh        one hand model: the skinned meshes of both hands, binary
    <item>.handitem.json    one game item's grab points and their shapes ("format": "tubekit.handitem")

It describes the author's own game and is never shipped.

The C# reader of TubeKit for Unity (unity\\com.retubed.tubekit\\Editor\\Model\\HandSheet.cs) follows the same rules in
the same order with the same messages. tests\\hands\\test_handsheet.py runs both on the same vectors and fails when
they differ. Change a rule in both places, or neither.

    python python\\tubekit_py\\handsheet.py <hand.json | file.handitem.json | file.handmesh>
        prints what the file holds, exit 0 when it reads (from TubeKit's folder: the file runs on its own)

As a module: read(text) -> {"error", "errorPath", "sheet"}, read_item(text) -> {"error", "errorPath", "item"},
read_mesh(data) -> {"error", "errorPath", "mesh"}, and the same for files with read_file, read_item_file, and
read_mesh_file. check_model(sheet, index, mesh) checks that a model's entry in hand.json matches its file. Pure Python
3.8 or newer, standard library only.
"""
import json
import math
import struct
import sys

FORMAT_NAME = "tubekit.hand"
ITEM_FORMAT = "tubekit.handitem"
READER_VERSION = 1
MESH_VERSION = 1
RUN_FILE = "hand.json"
ITEM_SUFFIX = ".handitem.json"
MESH_SUFFIX = ".handmesh"
PAGE_SUFFIX = ".hand.md"
TEXTURE_SUFFIX = ".hand.png"
CHANNELS = ["occlusion", "roughness", "smoothness", "metal"]
MESH_MAGIC = b"TKHM"
# the first line of a hand sheet's Markdown pages: the packagers know a page by it
MD_MARKER = "<!-- tubekit.hand:"

# TubeKit's joint names in the game's joint order (src\\Items\\Backend\\Hands\\HandJoints.cs)
JOINTS = ["palm", "wrist", "thumb1", "thumb2", "thumb3", "thumb4",
          "index1", "index2", "index3", "index4", "index5", "middle1", "middle2", "middle3", "middle4", "middle5",
          "ring1", "ring2", "ring3", "ring4", "ring5", "little1", "little2", "little3", "little4", "little5"]
GAME_JOINTS = ["Palm", "Wrist", "ThumbMetacarpal", "ThumbProximal", "ThumbDistal", "ThumbTip",
               "IndexMetacarpal", "IndexProximal", "IndexIntermediate", "IndexDistal", "IndexTip",
               "MiddleMetacarpal", "MiddleProximal", "MiddleIntermediate", "MiddleDistal", "MiddleTip",
               "RingMetacarpal", "RingProximal", "RingIntermediate", "RingDistal", "RingTip",
               "LittleMetacarpal", "LittleProximal", "LittleIntermediate", "LittleDistal", "LittleTip"]
PARENTS = [1, -1, 1, 2, 3, 4, 1, 6, 7, 8, 9, 1, 11, 12, 13, 14, 1, 16, 17, 18, 19, 1, 21, 22, 23, 24]
FINGER_NAMES = ["palm", "thumb", "index", "middle", "ring", "little"]
FINGERS = [0, 0, 1, 1, 1, 1, 2, 2, 2, 2, 2, 3, 3, 3, 3, 3, 4, 4, 4, 4, 4, 5, 5, 5, 5, 5]
MIRROR_POS = [-1, 1, 1]
MIRROR_ROT = [1, -1, -1, 1]
HANDS = ["both", "left", "right", "none"]
WORN = ["left", "right", "both"]
HEADER = ["tubekit", "retubed", "game", "unity", "written"]
MAX_VERTICES, MAX_BONES, MAX_SUBMESHES = 1000000, 256, 64
FLAG_NORMALS, FLAG_UVS = 1, 2


class SheetError(Exception):
    def __init__(self, path, what):
        super().__init__(f"{path}: {what}.")
        self.path = path


def _fail(path, what):
    raise SheetError(path, what)


# ---- JSON values ----------------------------------------------------------------------------------------------------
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


def _unit(v):
    return _nums(v, 4) and abs(math.sqrt(sum(x * x for x in v)) - 1.0) <= 0.01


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
    if not _unit(v):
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


def _text_required(o, key, path):
    v = o.get(key)
    if not isinstance(v, str) or not v:
        _fail(path, "must be text that is not empty")
    return v


def _num_or_null(o, key, path):
    v = o.get(key)
    if v is not None and not _is_num(v):
        _fail(path, "must be a number or null")
    return None if v is None else float(v)


def _num(o, key, path, default):
    v = o.get(key)
    if v is None:
        return float(default)
    if not _is_num(v):
        _fail(path, "must be a number")
    return float(v)


def _whole(o, key, path, least, default=None):
    v = o.get(key)
    if v is None and default is not None:
        return default
    if not _is_whole(v) or v < least:
        _fail(path, f"must be a whole number, {least} or more")
    return int(v)


def _texts(o, key, path):
    v = o.get(key)
    if v is None:
        return []
    if not isinstance(v, list) or not all(isinstance(x, str) for x in v):
        _fail(path, "must be a list of text")
    return list(v)


def _list(o, key, path):
    v = o.get(key)
    if v is None:
        return []
    if not isinstance(v, list):
        _fail(path, "must be a list")
    return v


def _file_name(v, suffix):
    return (isinstance(v, str) and v.lower().endswith(suffix) and len(v) > len(suffix) and not v.startswith(".")
            and not any(c in v for c in "/\\:"))


def _side(v, path, required):
    """one hand's 26 joints: {"pos": [[x, y, z] x 26], "rot": [[x, y, z, w] x 26]}"""
    if v is None and not required:
        return None
    if not isinstance(v, dict):
        _fail(path, "must be an object" if required else "must be an object or null")
    pos, rot = v.get("pos"), v.get("rot")
    if not isinstance(pos, list) or len(pos) != 26 or not all(_nums(p, 3) for p in pos):
        _fail(path + ".pos", "must be 26 lists of 3 numbers")
    if not isinstance(rot, list) or len(rot) != 26 or not all(_unit(q) for q in rot):
        _fail(path + ".rot", "must be 26 lists of 4 numbers of length 1")
    return {"pos": [[float(x) for x in p] for p in pos], "rot": [[float(x) for x in q] for q in rot]}


def _head(top, fmt, what, label):
    if not isinstance(top, dict):
        _fail("top", f"the {what} must be a JSON object")
    if top.get("format") != fmt:
        _fail("format", f'must be "{fmt}"')
    version = top.get("version")
    if not _is_whole(version) or version < 1:
        _fail("version", "must be a whole number, 1 or more")
    mr = top.get("minReader")
    if mr is None:
        mr = 1
    if not _is_whole(mr) or mr < 1:
        _fail("minReader", "must be a whole number, 1 or more")
    if mr > READER_VERSION:
        _fail("minReader", f"this {what} needs a newer TubeKit ({label} format {int(mr)})")
    return {"format": fmt, "version": int(version), "minReader": int(mr)}


def _header(top, s):
    for k in HEADER:
        s[k] = _text_or_null(top, k, k)


# ---- hand.json ------------------------------------------------------------------------------------------------------
def _skeleton(top):
    sk = top.get("skeleton")
    if not isinstance(sk, dict):
        _fail("skeleton", "must be an object")
    joints = sk.get("joints")
    if not isinstance(joints, list) or len(joints) != 26:
        _fail("skeleton.joints", "must be a list of 26 joints")
    out = []
    for i, j in enumerate(joints):
        p = f"skeleton.joints[{i}]"
        if not isinstance(j, dict):
            _fail(p, "must be an object")
        if j.get("name") != JOINTS[i]:
            _fail(p + ".name", f'must be "{JOINTS[i]}"')
        parent = JOINTS[PARENTS[i]] if PARENTS[i] >= 0 else None
        if j.get("parent") != parent:
            _fail(p + ".parent", f'must be "{parent}"' if parent else "must be null")
        finger = FINGER_NAMES[FINGERS[i]]
        if j.get("finger") != finger:
            _fail(p + ".finger", f'must be "{finger}"')
        out.append({"name": JOINTS[i], "game": _text_or_null(j, "game", p + ".game"), "parent": parent, "finger": finger})
    rest = sk.get("rest")
    if not isinstance(rest, dict):
        _fail("skeleton.rest", "must be an object")
    left = _side(rest.get("left"), "skeleton.rest.left", True)
    right = _side(rest.get("right"), "skeleton.rest.right", True)
    mirror = sk.get("mirror")
    if not isinstance(mirror, dict):
        _fail("skeleton.mirror", "must be an object")
    mp, mr = mirror.get("pos"), mirror.get("rot")
    if not _nums(mp, 3) or any(x not in (1, -1) for x in mp):
        _fail("skeleton.mirror.pos", "must be 3 numbers, each 1 or -1")
    if not _nums(mr, 4) or any(x not in (1, -1) for x in mr):
        _fail("skeleton.mirror.rot", "must be 4 numbers, each 1 or -1")
    return {"joints": out, "rest": {"left": left, "right": right},
            "mirror": {"pos": [int(x) for x in mp], "rot": [int(x) for x in mr]}}


def _material(m, path):
    if not isinstance(m, dict):
        _fail(path, "must be an object")
    name = _text_or_null(m, "name", path + ".name")
    shader = _text_or_null(m, "shader", path + ".shader")
    color = m.get("color")
    if color is not None and not _nums(color, 4):
        _fail(path + ".color", "must be 4 numbers or null")
    out = {"name": name, "shader": shader, "color": None if color is None else [float(x) for x in color],
           "metallic": _num_or_null(m, "metallic", path + ".metallic"),
           "smoothness": _num_or_null(m, "smoothness", path + ".smoothness"),
           "texture": _text_or_null(m, "texture", path + ".texture"),
           "baseMap": _texture(m, "baseMap", path), "normalMap": _texture(m, "normalMap", path),
           "normalScale": _num_or_null(m, "normalScale", path + ".normalScale"),
           "normalFrom": _text_or_null(m, "normalFrom", path + ".normalFrom"), "packedMap": _texture(m, "packedMap", path)}
    ch = m.get("packedChannels")
    if ch is not None and (not isinstance(ch, list) or len(ch) != 4 or not all(c is None or c in CHANNELS for c in ch)):
        _fail(path + ".packedChannels", "must be 4 of occlusion, roughness, smoothness, metal, or null, or null")
    out["packedChannels"] = None if ch is None else list(ch)
    ps = m.get("packedScale")
    if ps is not None and not _nums(ps, 4):
        _fail(path + ".packedScale", "must be 4 numbers or null")
    out["packedScale"] = None if ps is None else [float(x) for x in ps]
    props = m.get("properties")
    if props is not None and (not isinstance(props, dict) or not all(isinstance(x, str) for x in props.values())):
        _fail(path + ".properties", "must be an object of text or null")
    out["properties"] = {} if props is None else dict(props)
    return out


def _texture(m, key, path):
    v = m.get(key)
    if v is not None and not _file_name(v, TEXTURE_SUFFIX):
        _fail(path + "." + key, "must be a file name that ends with " + TEXTURE_SUFFIX + ", or null")
    return v


def _hand(h, path):
    if h is None:
        return None
    if not isinstance(h, dict):
        _fail(path, "must be an object or null")
    out = {"mesh": _text_or_null(h, "mesh", path + ".mesh"),
           "vertices": _whole(h, "vertices", path + ".vertices", 1),
           "triangles": _whole(h, "triangles", path + ".triangles", 0),
           "submeshes": _whole(h, "submeshes", path + ".submeshes", 1)}
    bones = h.get("bones")
    named = [b for b in bones if b is not None] if isinstance(bones, list) else []
    if (not isinstance(bones, list) or not bones or not all(b is None or (isinstance(b, str) and b in JOINTS) for b in bones)
            or len(set(named)) != len(named)):
        _fail(path + ".bones", "must be a list of joint names or nulls, each joint once")
    out["bones"] = list(bones)
    out["rootScale"] = _vec(h, "rootScale", path + ".rootScale", 3, [1, 1, 1])
    js = h.get("jointScales")
    if js is not None and (not isinstance(js, list) or len(js) != 26 or not all(_nums(x, 3) for x in js)):
        _fail(path + ".jointScales", "must be 26 lists of 3 numbers or null")
    out["jointScales"] = None if js is None else [[float(x) for x in v] for v in js]
    out["materials"] = [_material(m, f"{path}.materials[{j}]") for j, m in enumerate(_list(h, "materials", path + ".materials"))]
    out["read"] = _text_or_null(h, "read", path + ".read")
    return out


def _models(top):
    out, ids = [], set()
    for i, m in enumerate(_list(top, "models", "models")):
        p = f"models[{i}]"
        if not isinstance(m, dict):
            _fail(p, "must be an object")
        mid = _text_required(m, "id", p + ".id")
        if mid in ids:
            _fail(p + ".id", "appears twice")
        ids.add(mid)
        worn = m.get("worn")
        o = {"id": mid, "name": _text_or_null(m, "name", p + ".name"), "item": _text_or_null(m, "item", p + ".item"),
             "bare": _bool(m, "bare", p + ".bare", False)}
        if worn is not None and worn not in WORN:
            _fail(p + ".worn", "must be left, right, both, or null")
        o["worn"] = worn
        if not _file_name(m.get("file"), MESH_SUFFIX):
            _fail(p + ".file", "must be a file name that ends with " + MESH_SUFFIX)
        o["file"] = m["file"]
        o["left"] = _hand(m.get("left"), p + ".left")
        o["right"] = _hand(m.get("right"), p + ".right")
        if o["left"] is None and o["right"] is None:
            _fail(p, "must have a left or a right hand")
        out.append(o)
    return out


def _items(top):
    out, ids = [], set()
    for i, it in enumerate(_list(top, "items", "items")):
        p = f"items[{i}]"
        if not isinstance(it, dict):
            _fail(p, "must be an object")
        iid = _text_required(it, "id", p + ".id")
        if iid in ids:
            _fail(p + ".id", "appears twice")
        ids.add(iid)
        o = {"id": iid, "contentId": _text_or_null(it, "contentId", p + ".contentId"),
             "name": _text_or_null(it, "name", p + ".name") or ""}
        if not _file_name(it.get("file"), ITEM_SUFFIX):
            _fail(p + ".file", "must be a file name that ends with " + ITEM_SUFFIX)
        o["file"] = it["file"]
        o["grabPoints"] = _whole(it, "grabPoints", p + ".grabPoints", 0, 0)
        o["alternates"] = _whole(it, "alternates", p + ".alternates", 0, 0)
        out.append(o)
    return out


def _check_sheet(top):
    s = _head(top, FORMAT_NAME, "sheet", "hand sheet")
    if top.get("complete") is not True:
        _fail("complete", "must be true: the run that wrote the sheet did not finish")
    _header(top, s)
    s["skeleton"] = _skeleton(top)
    s["models"] = _models(top)
    s["items"] = _items(top)
    s["problems"] = _texts(top, "problems", "problems")
    return s


# ---- <item>.handitem.json -------------------------------------------------------------------------------------------
def _shape(v, path):
    if v is None:
        return None
    if not isinstance(v, dict):
        _fail(path, "must be an object or null")
    return {"asset": _text_or_null(v, "asset", path + ".asset"), "left": _side(v.get("left"), path + ".left", False),
            "right": _side(v.get("right"), path + ".right", False)}


def _blend(v, path):
    if v is None:
        return None
    if not isinstance(v, dict):
        _fail(path, "must be an object or null")
    bid = v.get("id")
    if not isinstance(bid, str):
        _fail(path + ".id", "must be text")
    out = {"id": bid, "enabled": _bool(v, "enabled", path + ".enabled", True)}
    hands = v.get("hands")
    if hands is None:
        hands = "both"
    if hands not in HANDS:
        _fail(path + ".hands", "must be both, left, right, or none")
    out["hands"] = hands
    out["type"] = _text_or_null(v, "type", path + ".type")
    out["inputKey"] = _text_or_null(v, "inputKey", path + ".inputKey")
    for k, d in (("value", 0), ("influence", 1), ("smoothing", 0), ("holdPoseInfluence", 0), ("holdPoseSmoothing", 0)):
        out[k] = _num(v, k, path + "." + k, d)
    mask = v.get("mask")
    if mask is not None and (not isinstance(mask, list) or not all(isinstance(x, str) and x in FINGER_NAMES for x in mask)
                             or len(set(mask)) != len(mask)):
        _fail(path + ".mask", "must be a list of finger names, each once, or null")
    out["mask"] = None if mask is None else list(mask)
    return out


def _place(v, path):
    """a place: {"pos": [x, y, z], "rot": [x, y, z, w]}, both required"""
    if not isinstance(v, dict):
        _fail(path, "must be an object")
    if not _nums(v.get("pos"), 3):
        _fail(path + ".pos", "must be 3 numbers")
    if not _unit(v.get("rot")):
        _fail(path + ".rot", "must be 4 numbers of length 1")
    return {"pos": [float(x) for x in v["pos"]], "rot": [float(x) for x in v["rot"]]}


def _palm(v, path):
    """a magazine's palming on this grab point: the component's frame, and its reference and secondary points per hand"""
    if v is None:
        return None
    if not isinstance(v, dict):
        _fail(path, "must be an object or null")
    out = {"frame": _place(v.get("frame"), path + ".frame")}
    for k in ("reference", "secondary"):
        pair = v.get(k)
        if not isinstance(pair, dict):
            _fail(path + "." + k, "must be an object")
        out[k] = {h: _place(pair.get(h), f"{path}.{k}.{h}") for h in ("left", "right")}
    return out


def _grab_points(top):
    out, paths = [], set()
    for i, g in enumerate(_list(top, "grabPoints", "grabPoints")):
        p = f"grabPoints[{i}]"
        if not isinstance(g, dict):
            _fail(p, "must be an object")
        name = g.get("name")
        if not isinstance(name, str):
            _fail(p + ".name", "must be text")
        path = g.get("path")
        if not isinstance(path, str):
            _fail(p + ".path", "must be text")
        if path in paths:
            _fail(p + ".path", "appears twice")
        paths.add(path)
        o = {"name": name, "path": path, "pos": _vec(g, "pos", p + ".pos", 3, [0, 0, 0]), "rot": _rot(g, "rot", p + ".rot"),
             "scale": _vec(g, "scale", p + ".scale", 3, [1, 1, 1]), "active": _bool(g, "active", p + ".active", True),
             "enabled": _bool(g, "enabled", p + ".enabled", True), "mainGrip": _bool(g, "mainGrip", p + ".mainGrip", False)}
        settings = g.get("settings")
        if settings is not None and not isinstance(settings, dict):
            _fail(p + ".settings", "must be an object or null")
        o["settings"] = settings
        o["main"] = _shape(g.get("main"), p + ".main")
        alts = _list(g, "alternates", p + ".alternates")
        o["alternates"] = []
        for j, a in enumerate(alts):
            pa = f"{p}.alternates[{j}]"
            if not isinstance(a, dict):
                _fail(pa, "must be an object")
            blend = _blend(a.get("blend"), pa + ".blend")
            sub = _bool(a, "subpose", pa + ".subpose", False)
            subs = a.get("subposes")
            if subs is None:
                subs = []
            if not isinstance(subs, list) or not all(_is_whole(k) and 0 <= k < len(alts) and k != j for k in subs):
                _fail(pa + ".subposes", "must be a list of the indices of other alternates")
            o["alternates"].append({"blend": blend, "subpose": sub, "subposes": [int(k) for k in subs],
                                    "shape": _shape(a.get("shape"), pa + ".shape")})
        o["palm"] = _palm(g.get("palm"), p + ".palm")
        # on an attachment, its place from the attach point; missing in a sheet written before it
        o["attachKnown"] = "attach" in g
        o["attach"] = None if g.get("attach") is None else _place(g["attach"], p + ".attach")
        out.append(o)
    return out


def _check_item(top):
    s = _head(top, ITEM_FORMAT, "file", "hand item")
    s["id"] = _text_required(top, "id", "id")
    s["contentId"] = _text_required(top, "contentId", "contentId")
    name = top.get("name")
    if name is not None and not isinstance(name, str):
        _fail("name", "must be text")
    s["name"] = name or ""
    _header(top, s)
    s["grabPoints"] = _grab_points(top)
    s["problems"] = _texts(top, "problems", "problems")
    return s


# ---- <model>.handmesh -----------------------------------------------------------------------------------------------
class _Cursor:
    def __init__(self, data):
        self.d, self.at = data, 0

    def take(self, fmt, n, path):
        size = struct.calcsize("<" + fmt) * n
        if n < 0 or self.at + size > len(self.d):
            _fail(path, "the file ends early")
        v = struct.unpack_from(f"<{n}{fmt}", self.d, self.at)
        self.at += size
        return list(v)


def _all_finite(a):
    return all(math.isfinite(x) for x in a)


def _check_mesh(data):
    if len(data) < 12:
        _fail("header", "the file is too short")
    if data[:4] != MESH_MAGIC:
        _fail("header", "not a hand mesh file")
    c = _Cursor(data)
    c.at = 4
    version, count = c.take("I", 2, "header")
    if version < 1:
        _fail("header", "the version must be 1 or more")
    if version > MESH_VERSION:
        _fail("header", f"this file needs a newer TubeKit (hand mesh format {version})")
    if count not in (1, 2):
        _fail("header", "must hold 1 or 2 hands")
    mesh = {"version": version, "left": None, "right": None}
    for h in range(count):
        p = f"hands[{h}]"
        side, nv, nb, ns, flags = c.take("I", 5, p)
        if side not in (0, 1):
            _fail(p + ".side", "must be 0 for the left hand or 1 for the right")
        key = "left" if side == 0 else "right"
        if mesh[key] is not None:
            _fail(p + ".side", "the same hand twice")
        if not 1 <= nv <= MAX_VERTICES:
            _fail(p + ".vertices", f"must be from 1 to {MAX_VERTICES}")
        if not 1 <= nb <= MAX_BONES:
            _fail(p + ".bones", f"must be from 1 to {MAX_BONES}")
        if not 1 <= ns <= MAX_SUBMESHES:
            _fail(p + ".submeshes", f"must be from 1 to {MAX_SUBMESHES}")
        if flags & ~(FLAG_NORMALS | FLAG_UVS):
            _fail(p + ".flags", "has bits this reader does not know")
        joints = c.take("i", nb, p + ".joints")
        named = [j for j in joints if j >= 0]
        if any(j < -1 or j > 25 for j in joints) or len(set(named)) != len(named):
            _fail(p + ".joints", "must be joint indices from 0 to 25, or -1, each joint once")
        bind = c.take("f", nb * 16, p + ".bindPoses")
        if not _all_finite(bind):
            _fail(p + ".bindPoses", "must be finite numbers")
        pos = c.take("f", nv * 3, p + ".positions")
        if not _all_finite(pos):
            _fail(p + ".positions", "must be finite numbers")
        nor = uv = None
        if flags & FLAG_NORMALS:
            nor = c.take("f", nv * 3, p + ".normals")
            if not _all_finite(nor):
                _fail(p + ".normals", "must be finite numbers")
        if flags & FLAG_UVS:
            uv = c.take("f", nv * 2, p + ".uvs")
            if not _all_finite(uv):
                _fail(p + ".uvs", "must be finite numbers")
        bi = c.take("H", nv * 4, p + ".boneIndices")
        if any(b >= nb for b in bi):
            _fail(p + ".boneIndices", "must be below the bone count")
        w = c.take("f", nv * 4, p + ".weights")
        if not all(math.isfinite(x) and -1e-4 <= x <= 1 + 1e-4 for x in w):
            _fail(p + ".weights", "must be numbers from 0 to 1")
        subs = []
        for s in range(ns):
            ps = f"{p}.submeshes[{s}]"
            (n,) = c.take("I", 1, ps)
            if n % 3:
                _fail(ps, "the index count must be a multiple of 3")
            idx = c.take("I", n, ps)
            if any(i >= nv for i in idx):
                _fail(ps, "an index is not below the vertex count")
            subs.append(idx)
        mesh[key] = {"side": side, "vertices": nv, "bones": nb, "flags": flags, "joints": joints, "bindPoses": bind,
                     "positions": pos, "normals": nor, "uvs": uv, "boneIndices": bi, "weights": w, "submeshes": subs}
    if c.at != len(data):
        _fail("file", "there are bytes after the last hand")
    return mesh


# ---- reading --------------------------------------------------------------------------------------------------------
def _json(text, check, key):
    if isinstance(text, bytes):
        text = text.decode("utf-8")
    if text.startswith("﻿"):
        text = text[1:]
    try:
        top = json.loads(text, object_pairs_hook=_pairs, parse_constant=_no_constant, parse_float=_finite)
    except ValueError as e:
        return {"error": f"not valid JSON: {e}.", "errorPath": "json", key: None}
    try:
        return {"error": None, "errorPath": None, key: check(top)}
    except SheetError as e:
        return {"error": str(e), "errorPath": e.path, key: None}


def _file(path, reader, key):
    try:
        with open(path, "rb") as f:
            data = f.read()
    except OSError as e:
        return {"error": f"file: cannot be read ({e.strerror or e}).", "errorPath": "file", key: None}
    try:
        return reader(data)
    except UnicodeDecodeError:
        return {"error": "not valid JSON: the file is not UTF-8.", "errorPath": "json", key: None}


def read(text):
    """hand.json's text -> {"error", "errorPath", "sheet"}"""
    return _json(text, _check_sheet, "sheet")


def read_item(text):
    """a .handitem.json's text -> {"error", "errorPath", "item"}"""
    return _json(text, _check_item, "item")


def read_mesh(data):
    """a .handmesh file's bytes -> {"error", "errorPath", "mesh"}"""
    try:
        return {"error": None, "errorPath": None, "mesh": _check_mesh(bytes(data))}
    except SheetError as e:
        return {"error": str(e), "errorPath": e.path, "mesh": None}


def read_file(path):
    return _file(path, read, "sheet")


def read_item_file(path):
    return _file(path, read_item, "item")


def read_mesh_file(path):
    return _file(path, read_mesh, "mesh")


def check_model(sheet, index, mesh):
    """None when models[index] of hand.json matches its mesh file, else {"error", "errorPath"}"""
    m = sheet["models"][index]
    for key in ("left", "right"):
        h = m[key]
        if h is None:
            continue
        p = f"models[{index}].{key}"
        f = mesh[key]
        if f is None:
            return _mismatch(p, f"its file has no {key} hand")
        if h["vertices"] != f["vertices"]:
            return _mismatch(p + ".vertices", "does not match its file")
        if h["triangles"] != sum(len(s) for s in f["submeshes"]) // 3:
            return _mismatch(p + ".triangles", "does not match its file")
        if h["submeshes"] != len(f["submeshes"]):
            return _mismatch(p + ".submeshes", "does not match its file")
        if [-1 if b is None else JOINTS.index(b) for b in h["bones"]] != f["joints"]:
            return _mismatch(p + ".bones", "does not match its file")
    return None


def _mismatch(path, what):
    return {"error": f"{path}: {what}.", "errorPath": path}


# ---- helpers for readers --------------------------------------------------------------------------------------------
def mirror_place(pos, rot):
    """a joint's place on the other hand, by the game's mirror rule"""
    return [pos[i] * MIRROR_POS[i] for i in range(3)], [rot[i] * MIRROR_ROT[i] for i in range(4)]


def angle(a, b):
    """degrees between two rotations [x, y, z, w]"""
    d = abs(sum(x * y for x, y in zip(a, b)))
    na, nb = math.sqrt(sum(x * x for x in a)), math.sqrt(sum(x * x for x in b))
    if na < 1e-9 or nb < 1e-9:
        return 180.0
    return math.degrees(2.0 * math.acos(min(1.0, d / (na * nb))))


def mirror_gap(left, right, joints=None):
    """the left hand against the mirrored right hand: (largest offset in meters, largest angle in degrees) over the
    joints (default all 26)"""
    gp = ga = 0.0
    for i in joints if joints is not None else range(26):
        mp, mr = mirror_place(right["pos"][i], right["rot"][i])
        gp = max(gp, math.sqrt(sum((a - b) ** 2 for a, b in zip(left["pos"][i], mp))))
        ga = max(ga, angle(left["rot"][i], mr))
    return gp, ga


def mirrored(shape, mm=1.0, deg=1.0):
    """'yes' when a shape's left hand is its mirrored right hand (within mm and degrees), 'fingers' when only the
    fingers are, 'no' when not, None when a hand is missing"""
    if shape is None or shape["left"] is None or shape["right"] is None:
        return None
    p, a = mirror_gap(shape["left"], shape["right"])
    if p * 1000.0 <= mm and a <= deg:
        return "yes"
    p, a = mirror_gap(shape["left"], shape["right"], range(2, 26))
    return "fingers" if p * 1000.0 <= mm and a <= deg else "no"


def _qmul(a, b):
    """a * b, as Unity's Quaternion operator: b first, then a"""
    return [a[3] * b[0] + a[0] * b[3] + a[1] * b[2] - a[2] * b[1],
            a[3] * b[1] + a[1] * b[3] + a[2] * b[0] - a[0] * b[2],
            a[3] * b[2] + a[2] * b[3] + a[0] * b[1] - a[1] * b[0],
            a[3] * b[3] - a[0] * b[0] - a[1] * b[1] - a[2] * b[2]]


def _qnorm(q):
    """length 1, w at 0 or more; no rotation for a quaternion of almost no length"""
    m = math.sqrt(sum(x * x for x in q))
    if m < 1e-6:
        return [0.0, 0.0, 0.0, 1.0]
    s = (-1.0 if q[3] < 0 else 1.0) / m
    return [x * s for x in q]


def _qrot(q, v):
    r = _qmul(_qmul(q, [v[0], v[1], v[2], 0.0]), [-q[0], -q[1], -q[2], q[3]])
    return r[:3]


def game_turn(grab, own_attach=None):
    """Turn as the Game's (src\\Items\\Backend\\Hands\\HandGrabTurn.cs, InOwnFrame): a mod item's grab point that puts
    the hand where it lands on the game item's grab point. grab: a grab point of a hand item sheet. own_attach: the mod
    item's attach point {"pos", "rot"} in its root's frame for an attachment, else None. The game's place from its attach
    point is used when the sheet has it and own_attach is given, else its place in the root's frame. -> (pos, rot)"""
    if own_attach is not None and grab.get("attach") is not None:
        a = _qnorm(own_attach["rot"])
        p = _qrot(a, grab["attach"]["pos"])
        return [own_attach["pos"][i] + p[i] for i in range(3)], _qnorm(_qmul(a, grab["attach"]["rot"]))
    return list(grab["pos"]), _qnorm(grab["rot"])


def is_hand_name(name):
    """true for a file name of a hand sheet's: hand.json is told by its content, so only the suffixes here"""
    low = name.lower()
    return low.endswith(ITEM_SUFFIX) or low.endswith(MESH_SUFFIX) or low.endswith(PAGE_SUFFIX) or low.endswith(TEXTURE_SUFFIX)


def main(argv=None):
    argv = sys.argv[1:] if argv is None else argv
    if len(argv) != 1:
        print("usage: python python\\tubekit_py\\handsheet.py <hand.json | file.handitem.json | file.handmesh>")
        return 2
    path = argv[0]
    low = path.lower()
    if low.endswith(MESH_SUFFIX):
        r = read_mesh_file(path)
        if r["error"]:
            print("FAIL " + r["error"])
            return 1
        m = r["mesh"]
        for k in ("left", "right"):
            if m[k]:
                h = m[k]
                print(f"{k}: {h['vertices']} vertices, {sum(len(s) for s in h['submeshes']) // 3} triangles, {h['bones']} bones")
        return 0
    if low.endswith(ITEM_SUFFIX):
        r = read_item_file(path)
        if r["error"]:
            print("FAIL " + r["error"])
            return 1
        it = r["item"]
        print(f"{it['id']}: {len(it['grabPoints'])} grab points, {sum(len(g['alternates']) for g in it['grabPoints'])} "
              f"alternates, {len(it['problems'])} problems")
        return 0
    r = read_file(path)
    if r["error"]:
        print("FAIL " + r["error"])
        return 1
    s = r["sheet"]
    m, i, p = len(s["models"]), len(s["items"]), len(s["problems"])
    print(f"hand sheet: {m} hand model{'' if m == 1 else 's'}, {i} item{'' if i == 1 else 's'}, {p} problem{'' if p == 1 else 's'}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
