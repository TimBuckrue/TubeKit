"""The reader and checker of TubeKit's item sheet, format tubekit.item version 1 (docs\\ITEM_SHEET.md).

An item sheet is read from the author's own game by `tubekit.py items`, or by `templates` and `hands` with
--item-sheets. It is a folder of files:

    itemsheet.json          one run: the items it wrote and its problems ("format": "tubekit.itemsheet")
    <ID>.item.json          one game item's objects, renderers, and materials ("format": "tubekit.item")
    <ID>.<N>.itemmesh       one renderer's mesh, in the hand sheet's mesh format (handsheet.read_mesh reads it)
    <ID>.<texture>.item.png one base map

It describes the author's own game, holds its art, and is never shipped.

The C# reader of TubeKit for Unity (unity\\com.retubed.tubekit\\Editor\\Model\\ItemSheet.cs) follows the same rules in
the same order with the same messages. tests\\itemsheet\\test_itemsheet.py runs both on the same vectors and fails when
they differ. Change a rule in both places, or neither.

    python python\\tubekit_py\\itemsheet.py <itemsheet.json | file.item.json | file.itemmesh>
        prints what the file holds, exit 0 when it reads. An .item.json is checked with its mesh files beside it.

As a module: read_run(text) -> {"error", "errorPath", "run"}, read(text) -> {"error", "errorPath", "item"}, and
read_run_file and read_file for files. check_renderer(item, index, mesh) checks a renderer's entry against its mesh
file as handsheet.read_mesh_file reads it, and check_meshes(item, folder) does it for every renderer. own_materials(item)
and part_paths(item) give what a skin may name and what a game part may name. Pure Python 3.8 or newer, standard
library only.
"""
import importlib.util
import os
import sys

try:
    from . import handsheet as H
except ImportError:
    _spec = importlib.util.spec_from_file_location(
        "tubekit_handsheet", os.path.join(os.path.dirname(os.path.abspath(__file__)), "handsheet.py"))
    H = importlib.util.module_from_spec(_spec)
    _spec.loader.exec_module(H)

FORMAT_NAME = "tubekit.item"
RUN_FORMAT = "tubekit.itemsheet"
READER_VERSION = 1
RUN_FILE = "itemsheet.json"
ITEM_SUFFIX = ".item.json"
MESH_SUFFIX = ".itemmesh"
PICTURE_SUFFIX = ".item.png"
PAGE_SUFFIX = ".item.md"
MD_MARKER = "<!-- tubekit.item:"
STANDARD_SHADER = "Shader Graphs/Footlong Standard"
HEADER = ["tubekit", "retubed", "game", "unity", "written"]

SheetError = H.SheetError
_fail = H._fail


def _head(top, fmt):
    if not isinstance(top, dict):
        _fail("top", "the sheet must be a JSON object")
    if top.get("format") != fmt:
        _fail("format", f'must be "{fmt}"')
    version = top.get("version")
    if not H._is_whole(version) or version < 1:
        _fail("version", "must be a whole number, 1 or more")
    mr = top.get("minReader")
    if mr is None:
        mr = 1
    if not H._is_whole(mr) or mr < 1:
        _fail("minReader", "must be a whole number, 1 or more")
    if mr > READER_VERSION:
        _fail("minReader", f"this sheet needs a newer TubeKit (item sheet format {int(mr)})")
    return {"format": fmt, "version": int(version), "minReader": int(mr)}


def _header(top, s):
    for k in HEADER:
        s[k] = H._text_or_null(top, k, k)


# ---- itemsheet.json -------------------------------------------------------------------------------------------------
def _check_run(top):
    s = _head(top, RUN_FORMAT)
    if top.get("complete") is not True:
        _fail("complete", "must be true: the run that wrote the sheet did not finish")
    _header(top, s)
    items, ids = [], set()
    for i, it in enumerate(H._list(top, "items", "items")):
        p = f"items[{i}]"
        if not isinstance(it, dict):
            _fail(p, "must be an object")
        iid = H._text_required(it, "id", p + ".id")
        if iid in ids:
            _fail(p + ".id", "appears twice")
        ids.add(iid)
        e = {"id": iid, "contentId": H._text_or_null(it, "contentId", p + ".contentId"),
             "name": H._text_or_null(it, "name", p + ".name") or ""}
        if not H._file_name(it.get("file"), ITEM_SUFFIX):
            _fail(p + ".file", "must be a file name that ends with " + ITEM_SUFFIX)
        e["file"] = it["file"]
        items.append(e)
    s["items"] = items
    s["problems"] = H._texts(top, "problems", "problems")
    return s


# ---- <ID>.item.json -------------------------------------------------------------------------------------------------
def _objects(top):
    v = top.get("objects")
    if not isinstance(v, list) or not v:
        _fail("objects", "must be a list, the root first")
    out, index = [], {}
    for i, o in enumerate(v):
        p = f"objects[{i}]"
        if not isinstance(o, dict):
            _fail(p, "must be an object")
        name, path, parent = o.get("name"), o.get("path"), o.get("parent")
        if not isinstance(name, str):
            _fail(p + ".name", "must be text")
        if not isinstance(path, str):
            _fail(p + ".path", "must be text")
        if path in index:
            _fail(p + ".path", "appears twice")
        x = {"name": name, "path": path, "parent": None, "parentIndex": -1}
        if i == 0:
            if path:
                _fail(p + ".path", 'must be "" for the root')
            if parent is not None:
                _fail(p + ".parent", "must be null for the root")
        else:
            if not path:
                _fail(p + ".path", "must not be empty: only the root's is")
            if not isinstance(parent, str) or parent not in index:
                _fail(p + ".parent", "must be the path of an object listed before it")
            x["parent"] = parent
            x["parentIndex"] = index[parent]
        x["pos"] = H._vec(o, "pos", p + ".pos", 3, [0, 0, 0])
        x["rot"] = H._rot(o, "rot", p + ".rot")
        x["scale"] = H._vec(o, "scale", p + ".scale", 3, [1, 1, 1])
        x["active"] = H._bool(o, "active", p + ".active", True)
        x["item"] = H._bool(o, "item", p + ".item", False)
        if i == 0 and x["item"]:
            _fail(p + ".item", "must be false: the root is never an item of its own")
        index[path] = i
        out.append(x)
    return out


def _renderers(top, objects):
    out, files = [], set()
    paths = {}
    for k, o in enumerate(objects):
        paths.setdefault(o["path"], k)
    for i, o in enumerate(H._list(top, "renderers", "renderers")):
        p = f"renderers[{i}]"
        if not isinstance(o, dict):
            _fail(p, "must be an object")
        path = o.get("path")
        at = paths.get(path) if isinstance(path, str) else None
        if at is None:
            _fail(p + ".path", "must be the path of an object")
        if not H._file_name(o.get("file"), MESH_SUFFIX):
            _fail(p + ".file", "must be a file name that ends with " + MESH_SUFFIX)
        f = o["file"]
        if f.lower() in files:
            _fail(p + ".file", "appears twice")
        files.add(f.lower())
        r = {"path": path, "object": at, "file": f}
        r["mesh"] = H._text_or_null(o, "mesh", p + ".mesh")
        r["skinned"] = H._bool(o, "skinned", p + ".skinned", False)
        r["enabled"] = H._bool(o, "enabled", p + ".enabled", True)
        r["vertices"] = H._whole(o, "vertices", p + ".vertices", 1)
        r["triangles"] = H._whole(o, "triangles", p + ".triangles", 0)
        r["submeshes"] = H._whole(o, "submeshes", p + ".submeshes", 1)
        mats = o.get("materials")
        if not isinstance(mats, list) or len(mats) != r["submeshes"]:
            _fail(p + ".materials", "must have one entry per submesh")
        names = []
        for m in mats:
            if m is None:
                names.append(None)
            elif isinstance(m, str) and m:
                names.append(m)
            else:
                _fail(p + ".materials", "must be material names or null")
        r["materials"] = names
        own, k = True, at
        while k > 0:
            if objects[k]["item"]:
                own = False
                break
            k = objects[k]["parentIndex"]
        r["own"] = own
        out.append(r)
    return out


def _size_ok(v):
    return (isinstance(v, list) and len(v) == 2 and all(H._is_whole(x) and x >= 1 for x in v))


def _materials(top):
    out, names = [], set()
    for i, o in enumerate(H._list(top, "materials", "materials")):
        p = f"materials[{i}]"
        if not isinstance(o, dict):
            _fail(p, "must be an object")
        m = {"name": H._text_required(o, "name", p + ".name")}
        if m["name"] in names:
            _fail(p + ".name", "appears twice")
        names.add(m["name"])
        m["shader"] = H._text_or_null(o, "shader", p + ".shader")
        m["texture"] = H._text_or_null(o, "texture", p + ".texture")
        size = o.get("size")
        m["size"] = None
        if size is not None or m["texture"] is not None:
            if not _size_ok(size):
                _fail(p + ".size", "must be 2 whole numbers, 1 or more")
            m["size"] = [int(size[0]), int(size[1])]
        bm = o.get("baseMap")
        m["baseMap"] = None
        if bm is not None:
            if not H._file_name(bm, PICTURE_SUFFIX):
                _fail(p + ".baseMap", "must be a file name that ends with " + PICTURE_SUFFIX + ", or null")
            m["baseMap"] = bm
        c = o.get("color")
        m["color"] = None
        if c is not None:
            if not H._nums(c, 4):
                _fail(p + ".color", "must be 4 numbers or null")
            m["color"] = [float(x) for x in c]
        out.append(m)
    return out


def _check_item(top):
    s = _head(top, FORMAT_NAME)
    s["id"] = H._text_required(top, "id", "id")
    s["contentId"] = H._text_required(top, "contentId", "contentId")
    s["name"] = H._text_or_null(top, "name", "name") or ""
    _header(top, s)
    s["objects"] = _objects(top)
    s["renderers"] = _renderers(top, s["objects"])
    s["materials"] = _materials(top)
    names = {m["name"] for m in s["materials"]}
    for i, r in enumerate(s["renderers"]):
        for k, m in enumerate(r["materials"]):
            if m is not None and m not in names:
                _fail(f"renderers[{i}].materials[{k}]", "must name a material of the list or be null")
    s["problems"] = H._texts(top, "problems", "problems")
    return s


# ---- reading --------------------------------------------------------------------------------------------------------
def read_run(text):
    """itemsheet.json's text -> {"error", "errorPath", "run"}"""
    return H._json(text, _check_run, "run")


def read(text):
    """an .item.json's text -> {"error", "errorPath", "item"}"""
    return H._json(text, _check_item, "item")


def read_run_file(path):
    return H._file(path, read_run, "run")


def read_file(path):
    return H._file(path, read, "item")


def read_mesh_file(path):
    return H.read_mesh_file(path)


def check_renderer(item, index, mesh):
    """None when renderers[index] matches its mesh file (handsheet's mesh dict), else {"error", "errorPath"}. The file
    holds one hand, side 0, with one bone that is no joint"""
    r = item["renderers"][index]
    p = f"renderers[{index}]"
    f = mesh["left"] if mesh else None
    if f is None or mesh["right"] is not None:
        return _mismatch(p + ".file", "must hold one mesh")
    if f["bones"] != 1 or f["joints"][0] != -1:
        return _mismatch(p + ".file", "must have one bone that is no joint")
    if r["vertices"] != f["vertices"]:
        return _mismatch(p + ".vertices", "does not match its file")
    if r["triangles"] != sum(len(s) for s in f["submeshes"]) // 3:
        return _mismatch(p + ".triangles", "does not match its file")
    if r["submeshes"] != len(f["submeshes"]):
        return _mismatch(p + ".submeshes", "does not match its file")
    return None


def _mismatch(path, what):
    return {"error": f"{path}: {what}.", "errorPath": path}


def check_meshes(item, folder):
    """[(renderer index, error or None, errorPath or None)] for every renderer, its file read from folder"""
    out = []
    for i, r in enumerate(item["renderers"]):
        m = H.read_mesh_file(os.path.join(folder, r["file"]))
        if m["error"]:
            out.append((i, f"{r['file']}: {m['error']}", m["errorPath"]))
            continue
        c = check_renderer(item, i, m["mesh"])
        out.append((i, c["error"], c["errorPath"]) if c else (i, None, None))
    return out


def own_materials(item):
    """the names of the materials the item's own renderers draw with, in the sheet's order of materials"""
    used = {m for r in item["renderers"] if r["own"] for m in r["materials"] if m is not None}
    return [m["name"] for m in item["materials"] if m["name"] in used]


def part_paths(item):
    """the paths a game part may name: "" for the whole item, then each object the game finds by its path (no #) with
    a renderer that is not skinned at it or below it"""
    objs = item["objects"]
    draws = [False] * len(objs)
    for r in item["renderers"]:
        if not r["skinned"]:
            i = r["object"]
            while i >= 0:
                draws[i] = True
                i = objs[i]["parentIndex"]
    out = [o["path"] for i, o in enumerate(objs) if draws[i] and "#" not in o["path"]]
    if not out or out[0] != "":
        out.insert(0, "")
    return out


def main(argv=None):
    argv = sys.argv[1:] if argv is None else argv
    if len(argv) != 1:
        print("usage: python python\\tubekit_py\\itemsheet.py <itemsheet.json | file.item.json | file.itemmesh>")
        return 2
    path = argv[0]
    low = path.lower()
    if low.endswith(MESH_SUFFIX):
        r = H.read_mesh_file(path)
        if r["error"]:
            print("FAIL " + r["error"])
            return 1
        h = r["mesh"]["left"] or r["mesh"]["right"]
        print(f"mesh: {h['vertices']} vertices, {sum(len(s) for s in h['submeshes']) // 3} triangles, "
              f"{len(h['submeshes'])} submeshes")
        return 0
    if low.endswith(ITEM_SUFFIX):
        r = read_file(path)
        if r["error"]:
            print("FAIL " + r["error"])
            return 1
        it = r["item"]
        bad = [e for _, e, _ in check_meshes(it, os.path.dirname(os.path.abspath(path))) if e]
        for e in bad:
            print("FAIL " + e)
        print(f"{it['id']}: {len(it['objects'])} objects, {len(it['renderers'])} renderers, {len(it['materials'])} "
              f"materials, {len(it['problems'])} problems")
        return 1 if bad else 0
    r = read_run_file(path)
    if r["error"]:
        print("FAIL " + r["error"])
        return 1
    s = r["run"]
    i, p = len(s["items"]), len(s["problems"])
    print(f"item sheet: {i} item{'' if i == 1 else 's'}, {p} problem{'' if p == 1 else 's'}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
