"""The reference validator of TubeKit's level file, levels.json, format 2 (docs\\LEVEL_PACKAGE.md).

It follows src\\Levels\\Backend\\LevelReader.cs rule by rule and writes the same messages, so a tool can check a level
file exactly as TubeKit for Unity and the game read it. tests\\levels\\test_levels.py runs both on the same vectors and
fails when they differ. Change a rule in both places, or neither. The value checks are itempkg's own, so a message reads
the same in both files.

The level features (python\\tubekit_py\\levelfeatures) read their own fields as the C# reader's do: a level's after the
level's own fields and before its nodes, a node's after the node's own fields, and their checks of the whole level
after the last node, in the features' order. Their parts are in each level's and node's "parts".

    python -m tubekit_py.levelpkg <package folder>   prints what TubeKit would read, exit 0 when the levels are readable

As a module: read(json_text, items_doc, file_size) returns a dict:
    {"error": None or "levels.json: <path>: <what>", "errorPath": None or path, "version": int,
     "levels": [ids], "skipped": [[key, reason], ...], "warnings": [text, ...], "levelData": [the levels, as dicts]}
items_doc is itempkg.read's result for items.json beside it. file_size(rel_path) gives a file's size in bytes, or -1
when it is missing. None means files are not checked.

Pure Python 3.8 or newer, standard library only.
"""
import os
import re
import sys

from . import itempkg, levelfeatures
from .itempkg import (Mistake, _JsonMistake, _parse, _is_whole, _obj, _need, _req_text, _opt_text, _opt_content_id,
                      _req_int, _opt_int, _int, _req_num, _opt_num, _num, _opt_bool, _req_enum, _enum, _req_list,
                      _opt_list, _req_vec, _opt_vec, _opt_rot, _opt_color, _find, safe_path, INT_MAX)

FORMAT_NAME = "tubekit.levels"
FILE_NAME = "levels.json"
READER_VERSION = 2
DEFAULT_GRID_DESCRIPTION = "Sandbox Scene"
INDOOR_RANGE_GUID = "9970b863e61673f4cb1a96a8180fdb72"
MAX_AMBIENT_INTENSITY = 8.0
SHAPES = ["box", "sphere", "capsule", "convexMesh", "mesh"]
LIGHT_TYPES = ["point", "spot", "directional"]
PRIMITIVES = ["sphere", "cube", "cylinder", "quad", "capsule"]
ID_CHARS = re.compile(r"^[A-Za-z0-9_]+$")
HEX_GUID = re.compile(r"^[0-9A-Fa-f]{32}$")


def read(text, items_doc, file_size=None):
    doc = {"error": None, "errorPath": None, "version": 0, "minReader": 1, "producer": "",
           "levels": [], "skipped": [], "warnings": [], "levelData": []}
    try:
        root = _parse(text)
    except (_JsonMistake, ValueError) as e:
        return _fail(doc, "json", "not valid JSON: " + str(e) + ".")
    try:
        _top(doc, root, items_doc)
    except Mistake as m:
        return _fail(doc, m.path, m.what)
    used = set()
    r = _Read(doc, items_doc, file_size)
    for n, jv in enumerate(root["levels"]):
        key = "levels[%d]" % n
        lid = None
        if isinstance(jv, dict):
            idv = jv.get("id")
            if isinstance(idv, str) and ID_CHARS.match(idv):
                lid = idv
        if lid is not None:
            if lid in used:
                doc["skipped"].append([key, "id: another level already has the id " + lid + "."])
                continue
            used.add(lid)
        try:
            lv = _level(doc, r, jv, n, items_doc, file_size)
            doc["levels"].append(lv["id"])
            doc["levelData"].append(lv)
        except Mistake as m:
            doc["skipped"].append([lid if lid is not None else key, m.path + ": " + m.what])
    return doc


class _Read(object):
    """what a feature's reading works with, as LevelRead in C#"""

    def __init__(self, doc, items, file_size):
        self.doc = doc
        self.items = items
        self._file_size = file_size
        self.level = None

    @property
    def checks_files(self):
        return self._file_size is not None

    def file_size(self, rel):
        return self._file_size(rel) if self._file_size is not None else -1

    def warn(self, path, what):
        self.doc["warnings"].append(self.level["id"] + ": " + path + ": " + what)


def _fail(doc, path, what):
    doc["error"] = FILE_NAME + ": " + (what if path == "json" else path + ": " + what)
    doc["errorPath"] = path
    doc["levels"] = []
    doc["levelData"] = []
    doc["skipped"] = []
    doc["warnings"] = []
    return doc


def _top(doc, root, items_doc):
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
        raise Mistake("minReader", "This level file needs a newer TubeKit (level file format %d)." % doc["minReader"])
    doc["producer"] = _opt_text(root, "producer", "producer") or ""
    levels = root.get("levels")
    if levels is None:
        raise Mistake("levels", "is required.")
    if not isinstance(levels, list):
        raise Mistake("levels", "must be a list.")
    if items_doc is None or items_doc.get("error") is not None:
        raise Mistake("items", "the levels need items.json beside them, read without an error.")


# ---------------------------------------------------------------------------------------------- a level
def _level(doc, r, v, index, items, file_size):
    if not isinstance(v, dict):
        raise Mistake("level", "must be an object.")
    idv = v.get("id")
    if idv is None:
        raise Mistake("id", "is required.")
    if not isinstance(idv, str) or not ID_CHARS.match(idv):
        raise Mistake("id", "must be letters, digits, and underscores.")
    lv = {"index": index, "id": idv, "sceneGuid": None, "pictureMissing": False, "vendoPos": None, "vendoRot": None,
          "tail": None, "reverb": None, "ambience": None, "sky": None, "ambient": None, "ambientIntensity": 1.0,
          "fogColor": None, "fogDensity": 0.0, "nodes": [], "parts": {}}
    r.level = lv
    lv["contentId"] = _opt_content_id(v, "contentId", "contentId")
    g = _opt_text(v, "sceneGuid", "sceneGuid")
    if g is not None:
        if not HEX_GUID.match(g):
            raise Mistake("sceneGuid", "must be 32 hex digits.")
        if g.lower() == INDOOR_RANGE_GUID:
            raise Mistake("sceneGuid", "is the Indoor Range's own. Leave it out, or give the level its own.")
        lv["sceneGuid"] = g.lower()
    lv["name"] = _req_text(v, "name", "name")
    lv["description"] = _opt_text(v, "description", "description") or ""
    gd = _opt_text(v, "gridDescription", "gridDescription")
    lv["gridDescription"] = gd if gd is not None else DEFAULT_GRID_DESCRIPTION
    lv["picture"] = _picture(v, "picture", "picture")
    if lv["picture"] is not None and file_size is not None and file_size(lv["picture"]) < 0:
        lv["pictureMissing"] = True
        doc["warnings"].append(idv + ": picture: the file " + lv["picture"] + " is missing, so the Hub's panel shows the level without a picture.")

    sp = _need(v, "spawn", "spawn")
    _obj(sp, "spawn")
    lv["spawnPos"] = _req_vec(sp, "pos", "spawn.pos", 3)
    lv["spawnRot"] = _opt_rot(sp, "rot", "spawn.rot", [0.0, 0.0, 0.0, 1.0])
    vv = v.get("vendo")
    if vv is not None:
        _obj(vv, "vendo")
        lv["vendoPos"] = _req_vec(vv, "pos", "vendo.pos", 3)
        lv["vendoRot"] = _opt_rot(vv, "rot", "vendo.rot", [0.0, 0.0, 0.0, 1.0])
    lv["drawDistance"] = _opt_num(v, "drawDistance", "drawDistance", 0.0, None, 0.0)
    lv["returnToHub"] = _opt_bool(v, "returnToHub", "returnToHub", True)

    sv = v.get("sound")
    if sv is not None:
        _obj(sv, "sound")
        lv["tail"] = _opt_text(sv, "tail", "sound.tail")
        lv["reverb"] = _opt_text(sv, "reverb", "sound.reverb")
        lv["ambience"] = _opt_text(sv, "ambience", "sound.ambience")
    sky = v.get("sky")
    if sky is not None:
        _obj(sky, "sky")
        lv["sky"] = _req_color(sky, "color", "sky.color")
    amb = v.get("ambient")
    if amb is not None:
        _obj(amb, "ambient")
        lv["ambient"] = _req_color(amb, "color", "ambient.color")
        lv["ambientIntensity"] = _opt_num(amb, "intensity", "ambient.intensity", 0.0, MAX_AMBIENT_INTENSITY, 1.0)
    fog = v.get("fog")
    if fog is not None:
        _obj(fog, "fog")
        lv["fogColor"] = _req_color(fog, "color", "fog.color")
        lv["fogDensity"] = _req_num(fog, "density", "fog.density", 0.0, 1.0)
    s = _opt_text(v, "surface", "surface")
    lv["surface"] = s if s else None
    levelfeatures.call("read_level", r, v, lv)

    nodes = _req_list(v, "nodes", "nodes")
    if not nodes:
        raise Mistake("nodes", "must have at least one node.")
    directional = -1
    for n, nv in enumerate(nodes):
        node = _node(r, nv, "nodes[%d]" % n, n, lv, items)
        if node["light"] is not None and node["light"]["type"] == "directional":
            if directional >= 0:
                raise Mistake("nodes[%d].light" % n, "a level has at most one directional light, and nodes[%d] has one." % directional)
            directional = n
        lv["nodes"].append(node)
    levelfeatures.call("check_level", r, lv)
    return lv


def _mesh_of(items, mid):
    return _find(items["meshes"], "id", mid)


def _node(r, v, p, index, level, items):
    _obj(v, p)
    n = {"name": _opt_text(v, "name", p + ".name") or "Node", "parent": None, "mesh": None, "primitive": None,
         "materials": [], "colliders": [], "light": None, "parts": {}}
    pv = v.get("parent")
    if pv is not None:
        if not _is_whole(pv) or pv < 0 or pv >= index:
            raise Mistake(p + ".parent", "must be the index of an earlier node.")
        n["parent"] = int(pv)
    n["pos"] = _opt_vec(v, "pos", p + ".pos", 3, [0.0, 0.0, 0.0])
    n["rot"] = _opt_rot(v, "rot", p + ".rot", [0.0, 0.0, 0.0, 1.0])
    n["scale"] = _opt_vec(v, "scale", p + ".scale", 3, [1.0, 1.0, 1.0])
    if 0.0 in n["scale"]:
        raise Mistake(p + ".scale", "must have no 0.")

    mv, prim = v.get("mesh"), v.get("primitive")
    if mv is not None and prim is not None:
        raise Mistake(p + ".primitive", "a node has a mesh or a primitive, not both.")
    if mv is not None:
        n["mesh"] = _int(mv, p + ".mesh", 0, INT_MAX)
        m = _mesh_of(items, n["mesh"])
        if m is None:
            raise Mistake(p + ".mesh", "items.json has no mesh %d." % n["mesh"])
        if m["broken"] is not None:
            raise Mistake(p + ".mesh", m["broken"])
    if prim is not None:
        n["primitive"] = _enum(prim, p + ".primitive", PRIMITIVES)
    for k, mat in enumerate(_opt_list(v, "materials", p + ".materials")):
        mp = "%s.materials[%d]" % (p, k)
        if not isinstance(mat, str):
            raise Mistake(mp, "must be text.")
        md = _find(items["materials"], "id", mat)
        if md is None:
            raise Mistake(mp, "items.json has no material " + mat + ".")
        if md["broken"] is not None:
            raise Mistake(mp, md["broken"])
        n["materials"].append(mat)
    if mv is not None:
        need = len(_mesh_of(items, n["mesh"])["sub"])
        if len(n["materials"]) != need:
            raise Mistake(p + ".materials", "must name %d %s, one per submesh of mesh %d." % (need, "material" if need == 1 else "materials", n["mesh"]))
    elif prim is not None:
        if len(n["materials"]) != 1:
            raise Mistake(p + ".materials", "must name exactly 1 material for a primitive.")
    elif n["materials"]:
        raise Mistake(p + ".materials", "a node without a mesh or a primitive has no materials.")
    n["castShadows"] = _opt_bool(v, "castShadows", p + ".castShadows", False)

    for k, c in enumerate(_opt_list(v, "colliders", p + ".colliders")):
        n["colliders"].append(_collider(c, "%s.colliders[%d]" % (p, k), items))
    s = _opt_text(v, "surface", p + ".surface")
    n["surface"] = s if s else level["surface"]

    lt = v.get("light")
    if lt is not None:
        n["light"] = _light(lt, p + ".light")
    levelfeatures.call("read_node", r, v, p, index, level, n)
    return n


def _collider(v, p, items):
    _obj(v, p)
    c = {"shape": _req_enum(v, "shape", p + ".shape", SHAPES), "size": None, "radius": 0.0, "height": 0.0, "axis": 1, "mesh": None}
    c["center"] = _opt_vec(v, "center", p + ".center", 3, [0.0, 0.0, 0.0])
    if c["shape"] == "box":
        c["size"] = _req_vec(v, "size", p + ".size", 3)
        if not all(x > 0 for x in c["size"]):
            raise Mistake(p + ".size", "must be 3 numbers above 0.")
    elif c["shape"] == "sphere":
        c["radius"] = _req_num(v, "radius", p + ".radius", 0.0, None, True)
    elif c["shape"] == "capsule":
        c["radius"] = _req_num(v, "radius", p + ".radius", 0.0, None, True)
        c["height"] = _req_num(v, "height", p + ".height", 0.0, None)
        c["axis"] = _opt_int(v, "axis", p + ".axis", 0, 2, 1)
    else:
        c["mesh"] = _req_int(v, "mesh", p + ".mesh", 0, INT_MAX)
        m = _mesh_of(items, c["mesh"])
        if m is None:
            raise Mistake(p + ".mesh", "items.json has no mesh %d." % c["mesh"])
        if m["broken"] is not None:
            raise Mistake(p + ".mesh", m["broken"])
    return c


def _light(v, p):
    _obj(v, p)
    lt = {"type": _req_enum(v, "type", p + ".type", LIGHT_TYPES), "range": 10.0, "spotAngle": 30.0, "innerAngle": None}
    lt["color"] = _opt_color(v, "color", p + ".color", [1.0, 1.0, 1.0, 1.0], None)
    lt["intensity"] = _opt_num(v, "intensity", p + ".intensity", 0.0, None, 1.0)
    if lt["type"] == "directional":
        return lt
    lt["range"] = _opt_num(v, "range", p + ".range", 0.0, None, 10.0, True)
    if lt["type"] != "spot":
        return lt
    lt["spotAngle"] = _opt_num(v, "spotAngle", p + ".spotAngle", 0.0, 179.0, 30.0, True)
    iv = v.get("innerAngle")
    if iv is not None:
        lt["innerAngle"] = _num(iv, p + ".innerAngle", 0.0, lt["spotAngle"], False)
    return lt


def _picture(o, key, p):
    v = o.get(key)
    if v is None:
        return None
    if not isinstance(v, str):
        raise Mistake(p, "must be a path in the package.")
    if not safe_path(v):
        raise Mistake(p, "must be a path inside the package, with forward slashes.")
    low = v.lower()
    if not (low.endswith(".png") or low.endswith(".jpg")):
        raise Mistake(p, "must be a .png or .jpg file.")
    return v


def _req_color(o, key, p):
    _need(o, key, p)
    return _opt_color(o, key, p, [1.0, 1.0, 1.0, 1.0], 1.0)


# ---------------------------------------------------------------------------------------------- folders
def read_folder(folder, items_doc=None):
    """reads <folder>\\levels.json with the folder's files checked, after items.json (read here when not given)"""
    if items_doc is None:
        items_doc = itempkg.read_folder(folder)
    with open(os.path.join(folder, FILE_NAME), "rb") as f:
        raw = f.read()
    try:
        text = raw.decode("utf-8")
    except UnicodeDecodeError as e:
        return _fail(read('{"format": "tubekit.levels", "version": 1, "levels": []}', items_doc), "json",
                     "not valid JSON: the file is not UTF-8 (" + str(e) + ").")

    def size(rel):
        p = os.path.join(folder, *rel.split("/"))
        return os.path.getsize(p) if os.path.isfile(p) else -1
    return read(text, items_doc, size)


def main(argv):
    if len(argv) != 2:
        print(__doc__)
        return 2
    d = read_folder(argv[1])
    if d["error"]:
        print(d["error"])
        return 1
    print("level file format %d: %d level(s) read, %d skipped" % (d["version"], len(d["levels"]), len(d["skipped"])))
    for key, why in d["skipped"]:
        print("  skipped %s: %s" % (key, why))
    for w in d["warnings"]:
        print("  warning: " + w)
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv))
