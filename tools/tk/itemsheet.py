"""The item sheet: game items read from the player's own game by TubeKit in the game (src\\Testing\\Backend\\ItemSheets.cs
writes one <ID>.item.json per item, one <ID>.<N>.itemmesh per renderer, one <ID>.<texture>.item.png per base map, and
itemsheet.json last), and written here as one Markdown page per item, <ID>.item.md, for authors who do not use Unity:
its materials, its renderers, and the parts a game part may name.

An item sheet is facts about the player's own game and holds its art, written on their PC: never into a repository or a
mod's zip. The packagers refuse its files (tk.package) or leave them out (tk.kitpack). The format is
docs\\ITEM_SHEET.md, read by python\\tubekit_py\\itemsheet.py."""
import importlib.util
import json
import os

from .common import ToolError, write_text
from .hands import parse_ids as _parse_ids
from .templates import TEMPLATE_KINDS

RUN_FILE = "itemsheet.json"
FILE = RUN_FILE                 # the runner waits for this file, as for the hand sheet's
ITEM_SUFFIX = ".item.json"
MESH_SUFFIX = ".itemmesh"
PICTURE_SUFFIX = ".item.png"
PAGE_SUFFIX = ".item.md"
MD_MARKER = "<!-- tubekit.item:"     # the first line of the pages, as python\\tubekit_py\\itemsheet.py names it


class RunError(Exception):
    pass


def is_item_sheet_file(path):
    """true for a file of an item sheet: itemsheet.json and an .item.json (known by their format), an .itemmesh, a
    picture (.item.png), and a page (.item.md, or a .md whose first line is the marker). The packagers keep them out of
    every zip"""
    base = os.path.basename(path).lower()
    if base.endswith((MESH_SUFFIX, PICTURE_SUFFIX, PAGE_SUFFIX)):
        return True
    if base != RUN_FILE and not base.endswith((ITEM_SUFFIX, ".md")):
        return False
    try:
        with open(path, "rb") as f:
            head = f.read(256)
    except OSError:
        return False
    if base == RUN_FILE:
        return b'"tubekit.itemsheet"' in head
    if base.endswith(ITEM_SUFFIX):
        return b'"tubekit.item"' in head
    return head.lstrip(b"\xef\xbb\xbf").startswith(MD_MARKER.encode("ascii"))


def ignore_item_sheet_files(folder, names):
    """for shutil.copytree: the item sheet's files in a folder"""
    return {n for n in names if is_item_sheet_file(os.path.join(folder, n))}


def _module():
    """python\\tubekit_py\\itemsheet.py, loaded from its file: beside these tools in TubeKit's folder and in the repository"""
    path = os.path.join(os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__)))),
                        "python", "tubekit_py", "itemsheet.py")
    if not os.path.isfile(path):
        raise ToolError(f"TubeKit's item sheet reader is not at {path}.", 2)
    spec = importlib.util.spec_from_file_location("tubekit_itemsheet", path)
    mod = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(mod)
    return mod


# ---- the command's input ------------------------------------------------------------------------------------------
def parse_ids(text, flag="--ids"):
    """--ids a,b -> [IDs] in order, each once. Raises ToolError for an ID that is not one"""
    return _parse_ids(text, flag)


def ids_from_package(folder):
    """the game items a package names: the items of its skins, the items of its game parts, and its templates, in order,
    each once"""
    path = folder if os.path.isfile(folder) else os.path.join(folder, "items.json")
    try:
        with open(path, encoding="utf-8-sig") as f:
            data = json.load(f)
    except FileNotFoundError:
        raise ToolError(f"--for: {path} was not found. Give a package folder, the one with items.json.", 2)
    except (OSError, ValueError) as e:
        raise ToolError(f"--for: {path} cannot be read ({e}).", 2)
    out = []

    def add(i):
        if isinstance(i, str) and i.strip() and i.strip() not in out:
            out.append(i.strip())
    doc = data if isinstance(data, dict) else {}
    skins = doc.get("skins")
    for s in skins if isinstance(skins, list) else []:
        items = s.get("items") if isinstance(s, dict) else None
        for i in items if isinstance(items, list) else []:
            add(i)
    items = doc.get("items")
    for it in items if isinstance(items, list) else []:
        if not isinstance(it, dict):
            continue
        nodes = it.get("nodes")
        for n in nodes if isinstance(nodes, list) else []:
            g = n.get("gamePart") if isinstance(n, dict) else None
            add(g.get("item") if isinstance(g, dict) else None)
        kind = it.get("kind")
        if kind in TEMPLATE_KINDS:
            obj = it.get(TEMPLATE_KINDS[kind])
            add(obj.get("template") if isinstance(obj, dict) else None)
    if not out:
        raise ToolError(f"--for: {path} names no game item. It has no skin, no game part, and no item made from a template.", 2)
    return parse_ids(",".join(out), "--for")


def is_unity_project(folder):
    return os.path.isdir(os.path.join(folder, "Assets")) and os.path.isdir(os.path.join(folder, "ProjectSettings"))


def default_out(r, cwd=None):
    """in a Unity project, UserSettings\\TubeKit\\items beside the template and hand sheets (Unity keeps UserSettings
    out of a repository). Anywhere else <user folder>\\TubeKit\\items\\<RETUBED version>_<game build>: outside any
    repository"""
    cwd = os.path.abspath(cwd or os.getcwd())
    if is_unity_project(cwd):
        return os.path.join(cwd, "UserSettings", "TubeKit", "items")
    rel = r.release()
    tag = f"{rel.get('version') or 'unknown'}_{rel.get('game_build') or 'unknown'}"
    return os.path.join(os.path.expanduser("~"), "TubeKit", "items", tag)


# ---- the game's run file --------------------------------------------------------------------------------------------
def read_run(path):
    """itemsheet.json -> the run. Raises RunError when it is missing, cut off, not finished, or does not read"""
    if not os.path.isfile(path):
        raise RunError("no " + RUN_FILE)
    r = _module().read_run_file(path)
    if r["error"] is None:
        return r["run"]
    where = r["errorPath"]
    if where == "complete":
        raise RunError(RUN_FILE + " was not finished")
    if where in ("json", "file"):
        raise RunError(RUN_FILE + " is cut off or damaged")
    if where in ("top", "format"):
        raise RunError(RUN_FILE + " is not a TubeKit item sheet")
    raise RunError(RUN_FILE + " does not read: " + r["error"])


read = read_run


def summary(run):
    i, p = len(run["items"]), len(run["problems"])
    return f"{i} item sheet{'' if i == 1 else 's'}, {p} problem{'' if p == 1 else 's'}"


# ---- the pages ------------------------------------------------------------------------------------------------------
def _cell(s):
    return str("" if s is None else s).replace("|", "\\|").replace("\n", " ")


def _head(s):
    return (f"From your own game: RETUBED {s['retubed'] or '?'}, game build {s['game'] or '?'}, TubeKit "
            f"{s['tubekit'] or '?'}, written {s['written'] or '?'}. This page is for your use on your PC. Do not publish it.")


def item_page(it, mod):
    """one item's page as Markdown text"""
    lines = [MD_MARKER + " a sheet of your own game. Do not publish it. -->",
             f"# {_cell(it['id'])}: {_cell(it['name']) or 'no name'} (item sheet)", "", _head(it), "",
             f"Content ID `{_cell(it['contentId'])}`.", ""]
    own = mod.own_materials(it)
    users = {}
    for r in it["renderers"]:
        for m in r["materials"]:
            if m is not None and r["path"] not in users.setdefault(m, []):
                users[m].append(r["path"])
    lines += ["## Materials", "", "A skin names a material by its name. Only the item's own materials on the standard "
              f"shader ({mod.STANDARD_SHADER}) take maps. A material with no base map takes only a color. A material of "
              "an item of its own, such as a sight that comes on the gun, is that item's.", "",
              "| Material | Shader | Base map | Size | Own | Renderers |", "| --- | --- | --- | --- | --- | --- |"]
    for m in it["materials"]:
        size = f"{m['size'][0]} x {m['size'][1]}" if m["size"] else ""
        lines.append(f"| `{_cell(m['name'])}` | {_cell(m['shader'])} | {_cell(m['texture']) or 'none'} | {size} | "
                     f"{'yes' if m['name'] in own else 'no'} | {_cell(', '.join(users.get(m['name'], [])))} |")
    lines += ["", "## Renderers", "", "| Object | Mesh | Vertices | Triangles | Materials | Own |",
              "| --- | --- | --- | --- | --- | --- |"]
    for r in it["renderers"]:
        mesh = _cell(r["mesh"]) + (" (skinned)" if r["skinned"] else "") + ("" if r["enabled"] else " (off)")
        lines.append(f"| `{_cell(r['path'])}` | {mesh} | {r['vertices']} | {r['triangles']} | "
                     f"{_cell(', '.join(m or 'none' for m in r['materials']))} | {'yes' if r['own'] else 'no'} |")
    lines += ["", "## Game parts", "", "A node's `gamePart.part` names one of these paths. It draws the object and "
              "everything below it.", ""]
    lines += [f"- `{_cell(p)}`" if p else "- `\"\"` (the whole item)" for p in mod.part_paths(it)]
    if it["problems"]:
        lines += ["", "## Problems", "", "What TubeKit could not read on this item:", ""]
        lines += [f"- {_cell(p)}" for p in it["problems"]]
    return "\n".join(lines) + "\n"


def write_pages(run, out):
    """one <ID>.item.md per item the run names -> ([pages written], [lines about files that do not read])"""
    mod = _module()
    written, bad = [], []
    for e in run["items"]:
        r = mod.read_file(os.path.join(out, e["file"]))
        if r["error"]:
            bad.append(f"{e['id']}: its file does not read: {r['error']}")
            continue
        it = r["item"]
        errs = [err for _, err, _ in mod.check_meshes(it, out) if err]
        if errs:
            bad.append(f"{e['id']}: its meshes do not read: {errs[0]}")
            continue
        missing = [m["baseMap"] for m in it["materials"] if m["baseMap"] and not os.path.isfile(os.path.join(out, m["baseMap"]))]
        if missing:
            bad.append(f"{e['id']}: its pictures are missing: {', '.join(missing)}")
        path = os.path.join(out, e["file"][:-len(ITEM_SUFFIX)] + PAGE_SUFFIX)
        write_text(path, item_page(it, mod))
        written.append(path)
    return written, bad
