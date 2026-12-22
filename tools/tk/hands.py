"""The hand sheet: the game's hand, read from the player's own game by TubeKit in the game
(src\\Testing\\Backend\\HandSheets.cs writes hand.json, one <model>.handmesh per hand model, and one
<item>.handitem.json per item, and each model's maps as <texture>.hand.png), and written here as Markdown pages for authors who do not use Unity: hand.md (the
joints and the hand models) and one <item>.hand.md per item (its grab points, blend IDs, and which shapes are mirrors).

A hand sheet is facts about the player's own game, written on their PC: never into a repository or a mod's zip. The
packagers refuse its files (tk.package) or leave them out (tk.kitpack). The format is docs\\HAND_SHEET.md, read by
python\\tubekit_py\\handsheet.py."""
import importlib.util
import json
import os
import re

from .common import ToolError, write_text
from .templates import TEMPLATE_KINDS

RUN_FILE = "hand.json"
FILE = RUN_FILE                 # the runner waits for this file, as for the template sheets'
PAGE = "hand.md"
ITEM_SUFFIX = ".handitem.json"
MESH_SUFFIX = ".handmesh"
PAGE_SUFFIX = ".hand.md"
TEXTURE_SUFFIX = ".hand.png"
MD_MARKER = "<!-- tubekit.hand:"     # the first line of the pages, as python\\tubekit_py\\handsheet.py names it
ID_RX = re.compile(r"^[A-Za-z0-9_.:/\-][A-Za-z0-9_.:/\- ]*$")


class RunError(Exception):
    pass


def is_hand_file(path):
    """true for a file of a hand sheet: hand.json (known by its format), a .handmesh, a .handitem.json, a map
    (.hand.png), and a page (.hand.md, or a .md whose first line is the marker). The packagers keep them out of every zip"""
    base = os.path.basename(path).lower()
    if base.endswith((ITEM_SUFFIX, MESH_SUFFIX, PAGE_SUFFIX, TEXTURE_SUFFIX)):
        return True
    if base != RUN_FILE and not base.endswith(".md"):
        return False
    try:
        with open(path, "rb") as f:
            head = f.read(256)
    except OSError:
        return False
    if base == RUN_FILE:
        return b'"tubekit.hand"' in head
    return head.lstrip(b"\xef\xbb\xbf").startswith(MD_MARKER.encode("ascii"))


def ignore_hand_files(folder, names):
    """for shutil.copytree: the hand sheet's files in a folder"""
    return {n for n in names if is_hand_file(os.path.join(folder, n))}


def _module():
    """python\\tubekit_py\\handsheet.py, loaded from its file: beside these tools in TubeKit's folder and in the repository"""
    path = os.path.join(os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__)))),
                        "python", "tubekit_py", "handsheet.py")
    if not os.path.isfile(path):
        raise ToolError(f"TubeKit's hand sheet reader is not at {path}.", 2)
    spec = importlib.util.spec_from_file_location("tubekit_handsheet", path)
    mod = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(mod)
    return mod


# ---- the command's input ------------------------------------------------------------------------------------------
def parse_ids(text, flag):
    """--items a,b -> [IDs] in order, each once. Raises ToolError for an ID that is not one"""
    out = []
    for part in (text or "").split(","):
        i = part.strip()
        if not i:
            continue
        if not ID_RX.match(i) or i.startswith("-"):
            raise ToolError(f"{flag}: {i} is not an item ID (letters, digits, spaces, and _ . : / -, such as G17Gen3).", 2)
        if i not in out:
            out.append(i)
    return out


def parse_gloves(text):
    """--gloves a,b or all -> [IDs], with "all" first when it is given"""
    ids = parse_ids(text, "--gloves")
    if any(i.lower() == "all" for i in ids):
        return ["all"] + [i for i in ids if i.lower() != "all"]
    return ids


def ids_from_package(folder):
    """the game items a package's items copy a hold from (grab.points[].copyFrom) or are made from (a template), in
    order, each once"""
    path = folder if os.path.isfile(folder) else os.path.join(folder, "items.json")
    try:
        with open(path, encoding="utf-8-sig") as f:
            data = json.load(f)
    except FileNotFoundError:
        raise ToolError(f"--for: {path} was not found. Give a package folder, the one with items.json.", 2)
    except (OSError, ValueError) as e:
        raise ToolError(f"--for: {path} cannot be read ({e}).", 2)
    items = data.get("items") if isinstance(data, dict) else None
    out = []

    def add(i):
        if isinstance(i, str) and i.strip() and i.strip() not in out:
            out.append(i.strip())
    for it in items if isinstance(items, list) else []:
        if not isinstance(it, dict):
            continue
        kind = it.get("kind")
        if kind in TEMPLATE_KINDS:
            obj = it.get(TEMPLATE_KINDS[kind])
            add(obj.get("template") if isinstance(obj, dict) else None)
            continue
        grab = it.get("grab")
        points = grab.get("points") if isinstance(grab, dict) else None
        for p in points if isinstance(points, list) else []:
            add(p.get("copyFrom") if isinstance(p, dict) else None)
    if not out:
        raise ToolError(f"--for: {path} names no game item. No grab point copies a hold, and no item has a template.", 2)
    return parse_ids(",".join(out), "--for")


def is_unity_project(folder):
    return os.path.isdir(os.path.join(folder, "Assets")) and os.path.isdir(os.path.join(folder, "ProjectSettings"))


def default_out(r, cwd=None):
    """in a Unity project, UserSettings\\TubeKit\\hands beside the template sheets (Unity keeps UserSettings out of a
    repository). Anywhere else <user folder>\\TubeKit\\hands\\<RETUBED version>_<game build>: outside any repository"""
    cwd = os.path.abspath(cwd or os.getcwd())
    if is_unity_project(cwd):
        return os.path.join(cwd, "UserSettings", "TubeKit", "hands")
    rel = r.release()
    tag = f"{rel.get('version') or 'unknown'}_{rel.get('game_build') or 'unknown'}"
    return os.path.join(os.path.expanduser("~"), "TubeKit", "hands", tag)


# ---- the game's run file --------------------------------------------------------------------------------------------
def read_run(path):
    """hand.json -> the sheet. Raises RunError when it is missing, cut off, not finished, or does not read"""
    if not os.path.isfile(path):
        raise RunError("no " + RUN_FILE)
    r = _module().read_file(path)
    if r["error"] is None:
        return r["sheet"]
    where = r["errorPath"]
    if where == "complete":
        raise RunError(RUN_FILE + " was not finished")
    if where in ("json", "file"):
        raise RunError(RUN_FILE + " is cut off or damaged")
    if where in ("top", "format"):
        raise RunError(RUN_FILE + " is not a TubeKit hand sheet")
    raise RunError(RUN_FILE + " does not read: " + r["error"])


read = read_run


def summary(sheet):
    m, i, p = len(sheet["models"]), len(sheet["items"]), len(sheet["problems"])
    return (f"{m} hand model{'' if m == 1 else 's'}, {i} item{'' if i == 1 else 's'}, "
            f"{p} problem{'' if p == 1 else 's'}")


# ---- the pages ------------------------------------------------------------------------------------------------------
def _cell(s):
    return str("" if s is None else s).replace("|", "\\|").replace("\n", " ")


def _m(x):
    return "" if x is None else f"{x:.4f}"


def _v(a):
    return "" if a is None else ", ".join(_m(x) for x in a)


def _deg(rot, euler):
    return ", ".join(f"{round(x, 1) % 360.0:.1f}" for x in euler(rot))


def _num(x):
    if x is None:
        return ""
    return str(int(x)) if float(x).is_integer() and abs(x) < 1e15 else f"{x:.6g}"


def _short(i):
    i = str(i or "")
    return i.rsplit("/", 1)[-1] if i.startswith("extref://footlong.") else i


def _head(s):
    return (f"From your own game: RETUBED {s['retubed'] or '?'}, game build {s['game'] or '?'}, TubeKit "
            f"{s['tubekit'] or '?'}, written {s['written'] or '?'}. This page is for your use on your PC. Do not publish it.")


MIRROR_WORDS = {"yes": "yes", "fingers": "fingers only", "no": "no", None: "one hand"}


def _euler():
    """the template sheet reader's Euler angles: one rule for every page"""
    path = os.path.join(os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__)))),
                        "python", "tubekit_py", "sheet.py")
    spec = importlib.util.spec_from_file_location("tubekit_sheet_euler", path)
    mod = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(mod)
    return mod.euler


def _settings_shape(st):
    if not st:
        return ""
    shape = st.get("shape") or ""
    if isinstance(st.get("length"), (int, float)) and st["length"] and shape.lower() in ("edge", "cylinder"):
        shape += f" {_m(st['length'])}"
    return shape


def _mask(b):
    return "all" if b["mask"] is None else ", ".join(b["mask"]) or "none"


def item_page(it, hs, euler):
    """one item's page as Markdown text"""
    lines = [MD_MARKER + " a sheet of your own game. Do not publish it. -->",
             f"# {_cell(it['id'])}: {_cell(it['name']) or 'no name'} (hand shapes)", "", _head(it), "",
             f"Content ID `{_cell(it['contentId'])}`. Meters and degrees. A grab point's place is in the item's root frame "
             "(x right, y up, z forward), its rotation as Euler angles (z, then x, then y). A shape gives each joint's "
             "place relative to its parent joint, and the wrist's relative to the grab point, for each hand. "
             "**Mirror** says whether the shape's left hand is its right hand mirrored by the game's rule: yes, fingers "
             "only (the wrist sits elsewhere), or no. Shapes that are not mirrors are shaped for each hand on its own.", ""]
    gps = it["grabPoints"]
    lines += ["## Grab points", "", "Copy a grab point's hold with `grab.points[].copyFrom` and `copyPoint`, the grab "
              "point's name.", "",
              "| Grab point | Path | Main grip | Position | Rotation | Shape | Hands | Alternates |",
              "| --- | --- | --- | --- | --- | --- | --- | --- |"]
    for g in gps:
        st = g["settings"] or {}
        lines.append(f"| {_cell(g['name'])} | `{_cell(g['path'])}` | {'yes' if g['mainGrip'] else ''} | {_v(g['pos'])} | "
                     f"{_deg(g['rot'], euler)} | {_cell(_settings_shape(st))} | {_cell(st.get('hands') or '')} | "
                     f"{len(g['alternates'])} |")
    ids = {}
    for g in gps:
        for a in g["alternates"]:
            if a["blend"] is not None and a["blend"]["id"]:
                ids.setdefault(a["blend"]["id"], []).append(g["path"])
    if ids:
        lines += ["", "## Blend IDs", "", "The item's own scripts set each of these from 0 to 1, and the game mixes its "
                  "alternate shape into the hand. An author shapes these states, and TubeKit adds none.", "",
                  "| Blend ID | Grab points |", "| --- | --- |"]
        for k, paths in ids.items():
            lines.append(f"| `{_cell(k)}` | {', '.join('`' + _cell(p) + '`' for p in dict.fromkeys(paths))} |")
    for g in gps:
        lines += ["", f"## `{_cell(g['path'])}`", ""]
        st = g["settings"]
        if st:
            bits = [f"{k} {_cell(json.dumps(v) if isinstance(v, (dict, list, bool)) or v is None else v)}"
                    for k, v in st.items() if k not in ("controllerOffsetLeft", "controllerOffsetRight")]
            lines += ["Settings: " + ", ".join(bits) + ".", ""]
        lines += ["| Shape | Blend ID | Kind | Hands | Fingers | Subposes | Asset | Mirror |",
                  "| --- | --- | --- | --- | --- | --- | --- | --- |"]
        m = g["main"]
        lines.append(f"| main | | | | | | {_cell(m['asset']) if m else 'none'} | {MIRROR_WORDS[hs.mirrored(m)] if m else ''} |")
        for j, a in enumerate(g["alternates"]):
            b = a["blend"]
            subs = ", ".join(str(k + 1) for k in a["subposes"])
            kind = "subpose" if a["subpose"] else (b["type"] or "") if b else ""
            sh = a["shape"]
            if b is None:
                lines.append(f"| {j + 1} | none | {_cell(kind)} | | | {subs} | {_cell(sh['asset']) if sh else 'none'} | "
                             f"{MIRROR_WORDS[hs.mirrored(sh)] if sh else ''} |")
                continue
            off = "" if b["enabled"] else " (off)"
            lines.append(f"| {j + 1} | `{_cell(b['id'])}`{off} | {_cell(kind)} | {b['hands']} | {_cell(_mask(b))} | {subs} | "
                         f"{_cell(sh['asset']) if sh else 'none'} | {MIRROR_WORDS[hs.mirrored(sh)] if sh else ''} |")
    if it["problems"]:
        lines += ["", "## Problems", "", "What TubeKit could not read on this item:", ""]
        lines += [f"- {_cell(p)}" for p in it["problems"]]
    return "\n".join(lines) + "\n"


def overview_page(s, pages, euler):
    """hand.md: the joints, the hand models, and the items"""
    lines = [MD_MARKER + " a sheet of your own game. Do not publish it. -->", "# The hand sheet", "", _head(s), "",
             "## Joints", "", "TubeKit's names of the game's 26 hand joints. Each joint's place is relative to its parent, "
             "and the wrist's to the grab point. The rest places are each hand's shape when nothing bends it, in meters "
             "and degrees.", "",
             "| Joint | Game's name | Parent | Finger | Rest, right hand | Rest rotation, right hand |",
             "| --- | --- | --- | --- | --- | --- |"]
    rest = s["skeleton"]["rest"]["right"]
    for i, j in enumerate(s["skeleton"]["joints"]):
        lines.append(f"| `{j['name']}` | {_cell(j['game'])} | {('`' + j['parent'] + '`') if j['parent'] else 'the grab point'} | "
                     f"{j['finger']} | {_v(rest['pos'][i])} | {_deg(rest['rot'][i], euler)} |")
    mp, mr = s["skeleton"]["mirror"]["pos"], s["skeleton"]["mirror"]["rot"]
    lines += ["", f"The game's mirror rule: a joint of the other hand has the same parent, its position's x, y, and z "
              f"times {', '.join(str(x) for x in mp)}, and its rotation's x, y, z, and w times {', '.join(str(x) for x in mr)}.",
              "", "## Hand models", "", "Each model draws the hand: the bare hand, the gloves worn, and the gloves you asked "
              "for. TubeKit for Unity draws them on a grip with their maps.", "",
              "| Model | Name | Glove item | Worn | Left hand | Right hand | Materials |", "| --- | --- | --- | --- | --- | --- | --- |"]
    mats_seen = {}
    for m in s["models"]:
        def hand(h):
            return "none" if h is None else f"{h['vertices']} vertices, {h['triangles']} triangles"
        mats = []
        for h in (m["left"], m["right"]):
            for x in (h["materials"] if h else []):
                name = x["name"] or "unnamed"
                if name not in mats:
                    mats.append(name)
                mats_seen.setdefault(name, x)
        lines.append(f"| `{_cell(m['id'])}` | {_cell(m['name'])} | {_cell(_short(m['item'])) if m['item'] else 'none, the bare hand'} | "
                     f"{m['worn'] or ''} | {hand(m['left'])} | {hand(m['right'])} | {_cell(', '.join(mats))} |")
    if mats_seen:
        lines += ["", "## Materials", "", "Each material's values and maps, and the shader property each was read from. A "
                  "packed map's channels are red, green, blue, and alpha.", "",
                  "| Material | Shader | Color | Color map | Normal map | Packed map | Read from |", "| --- | --- | --- | --- | --- | --- | --- |"]
        for name, x in mats_seen.items():
            packed = x["packedMap"] or ""
            if packed and x["packedChannels"]:
                packed += " (" + ", ".join(c or "unused" for c in x["packedChannels"]) + ")"
            lines.append(f"| {_cell(name)} | {_cell(x['shader'])} | {_v(x['color'])} | {_cell(x['baseMap'] or '')} | "
                         f"{_cell(x['normalMap'] or '')} | {_cell(packed)} | "
                         f"{_cell(', '.join(k + ' ' + p for k, p in x['properties'].items()))} |")
    if s["items"]:
        lines += ["", "## Items", "", "| Item | Name | Grab points | Alternates | Page |", "| --- | --- | --- | --- | --- |"]
        for it in s["items"]:
            page = pages.get(it["id"])
            lines.append(f"| `{_cell(it['id'])}` | {_cell(it['name'])} | {it['grabPoints']} | {it['alternates']} | "
                         f"{('[' + os.path.basename(page) + '](' + os.path.basename(page).replace(' ', '%20') + ')') if page else 'none'} |")
    if s["problems"]:
        lines += ["", "## Problems", "", "What TubeKit could not read:", ""]
        lines += [f"- {_cell(p)}" for p in s["problems"]]
    return "\n".join(lines) + "\n"


def write_pages(sheet, out):
    """hand.md and one <item>.hand.md per item the sheet names -> ([pages written], [lines about files that do not read])"""
    hs = _module()
    euler = _euler()
    written, bad, pages = [], [], {}
    for i, m in enumerate(sheet["models"]):
        r = hs.read_mesh_file(os.path.join(out, m["file"]))
        if r["error"]:
            bad.append(f"{m['id']}: its hand model does not read: {r['error']}")
            continue
        c = hs.check_model(sheet, i, r["mesh"])
        if c:
            bad.append(f"{m['id']}: its hand model does not match hand.json: {c['error']}")
        missing = []
        for h in (m["left"], m["right"]):
            for x in (h["materials"] if h else []):
                for k in ("baseMap", "normalMap", "packedMap"):
                    if x[k] and x[k] not in missing and not os.path.isfile(os.path.join(out, x[k])):
                        missing.append(x[k])
        if missing:
            bad.append(f"{m['id']}: its maps are missing: {', '.join(missing)}")
    for it in sheet["items"]:
        r = hs.read_item_file(os.path.join(out, it["file"]))
        if r["error"]:
            bad.append(f"{it['id']}: its file does not read: {r['error']}")
            continue
        name = it["file"][:-len(ITEM_SUFFIX)] + PAGE_SUFFIX
        path = os.path.join(out, name)
        write_text(path, item_page(r["item"], hs, euler))
        pages[it["id"]] = path
        written.append(path)
    first = os.path.join(out, PAGE)
    write_text(first, overview_page(sheet, pages, euler))
    return [first] + written, bad
