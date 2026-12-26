"""The template sheets: where the parts and points of a game item that a package names as a template are, read from the
player's own game by TubeKit in the game (src\\Testing\\Backend\\TemplateSheets.cs writes <ID>.template.json and
templates.json), and written here as one Markdown page per sheet for authors who do not use Unity.

Sheets are facts about the player's own game, written on their PC: never into a repository or a mod's zip. The
packagers refuse them (tk.package) or leave them out (tk.kitpack). The format is docs\\TEMPLATE_SHEET.md, read by
python\\tubekit_py\\sheet.py."""
import importlib.util
import json
import os
import re

from .common import ToolError, write_text

RUN_FILE = "templates.json"
FILE = RUN_FILE                 # the runner waits for this file, as for the content listing's
RUN_FORMAT = 1
ID_RX = re.compile(r"^[A-Za-z0-9_.:/\-]+$")
TEMPLATE_KINDS = {"round": "round", "magazine": "magazine", "firearm_from_template": "firearm", "melee": "melee",
                  "muzzleDevice": "muzzleDevice"}

# a package field -> (unit, what it is)
UNITS = {
    "mass": ("kg", "the item's mass"),
    "firearm.slideTravel": ("m", "how far the slide or carrier is drawn back"),
    "firearm.recoilFactor": ("factor", "the gun's recoil"),
    "firearm.inaccuracyMOA": ("MOA", "the gun's inaccuracy"),
    "magazine.capacity": ("rounds", "rounds it holds"),
    "magazine.visibleRounds": ("rounds", "rounds drawn, from the top"),
    "magazine.stack.spacing": ("m", "between rounds"),
    "magazine.stack.straight": ("m", "of straight stack before it curves"),
    "magazine.stack.curveRadius": ("m", "the curve's radius, empty for a straight stack"),
    "round.projectiles": ("", "projectiles a shot fires"),
    "round.velocity": ("m/s", "the base muzzle velocity"),
    "round.spread": ("MOA", "the pattern's spread"),
    "round.inaccuracy": ("MOA", "added to the gun's"),
    "round.projectile.mass": ("kg", "the projectile's mass"),
    "round.projectile.diameter": ("m", "the projectile's diameter"),
    "round.projectile.length": ("m", "the projectile's length"),
    "melee.bluntDamage": ("factor", "the blunt damage multiplier"),
    "muzzleDevice.flashSuppression": ("0 to 1", "how much of the flash it takes away"),
    "muzzleDevice.smokeSuppression": ("0 to 1", "how much of the smoke it takes away"),
    "muzzleDevice.inaccuracyMOA": ("MOA", "the inaccuracy it adds"),
}
POINT_FIELDS = {"muzzle": "firearm.points.muzzle", "action": "firearm.points.action (the chamber)",
                "mainGrip": "firearm.points.mainGrip", "foreGrip": "firearm.points.foreGrip", "stock": "firearm.points.stock",
                "grip": "melee.points.grip"}


SHEET_SUFFIX = ".template.json"
MD_MARKER = "<!-- tubekit.template:"     # the first line of a sheet's page, as python\\tubekit_py\\sheet.py writes it


class RunError(Exception):
    pass


def is_sheet_file(path):
    """true for a template sheet (<ID>.template.json) and its page (<ID>.md, known by its first line or by the sheet
    beside it): the packagers keep both out of every zip"""
    base = os.path.basename(path).lower()
    if base.endswith(SHEET_SUFFIX):
        return True
    if not base.endswith(".md"):
        return False
    if os.path.isfile(path[:-3] + ".template.json"):
        return True
    try:
        with open(path, "rb") as f:
            head = f.read(64)
    except OSError:
        return False
    return head.lstrip(b"\xef\xbb\xbf").startswith(MD_MARKER.encode("ascii"))


def ignore_sheets(folder, names):
    """for shutil.copytree: the sheets and their pages in a folder"""
    return {n for n in names if is_sheet_file(os.path.join(folder, n))}


def _sheet_module():
    """python\\tubekit_py\\sheet.py, loaded from its file: beside these tools in TubeKit's folder and in the repository"""
    path = os.path.join(os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__)))),
                        "python", "tubekit_py", "sheet.py")
    if not os.path.isfile(path):
        raise ToolError(f"TubeKit's sheet reader is not at {path}.", 2)
    spec = importlib.util.spec_from_file_location("tubekit_sheet", path)
    mod = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(mod)
    return mod


# ---- the command's input ------------------------------------------------------------------------------------------
def parse_ids(text):
    """--ids a,b -> [IDs] in order, each once. Raises ToolError for an ID that is not one"""
    out = []
    for part in (text or "").split(","):
        i = part.strip()
        if not i:
            continue
        if not ID_RX.match(i) or i.startswith("-"):
            raise ToolError(f"--ids: {i} is not an item ID (letters, digits, and _ . : / -, such as G17Gen3).", 2)
        if i not in out:
            out.append(i)
    return out


def ids_from_package(folder):
    """the templates a package's items.json names, in order, each once"""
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
    for it in items if isinstance(items, list) else []:
        if not isinstance(it, dict) or it.get("kind") not in TEMPLATE_KINDS:
            continue
        obj = it.get(TEMPLATE_KINDS[it["kind"]])
        tpl = obj.get("template") if isinstance(obj, dict) else None
        if isinstance(tpl, str) and tpl.strip() and tpl.strip() not in out:
            out.append(tpl.strip())
    if not out:
        raise ToolError(f"--for: {path} names no template. It has no round, magazine, or firearm_from_template item.", 2)
    return parse_ids(",".join(out))


def is_unity_project(folder):
    return os.path.isdir(os.path.join(folder, "Assets")) and os.path.isdir(os.path.join(folder, "ProjectSettings"))


def default_out(r, cwd=None):
    """in a Unity project, UserSettings\\TubeKit\\templates beside its content listing (Unity keeps UserSettings out of
    a repository). Anywhere else <user folder>\\TubeKit\\templates\\<RETUBED version>_<game build>, as the content
    listing: outside any repository"""
    cwd = os.path.abspath(cwd or os.getcwd())
    if is_unity_project(cwd):
        return os.path.join(cwd, "UserSettings", "TubeKit", "templates")
    rel = r.release()
    tag = f"{rel.get('version') or 'unknown'}_{rel.get('game_build') or 'unknown'}"
    return os.path.join(os.path.expanduser("~"), "TubeKit", "templates", tag)


# ---- the game's run file --------------------------------------------------------------------------------------------
def read_run(path):
    """templates.json -> its data. Raises RunError when it is missing, cut off, or not a run file"""
    try:
        with open(path, encoding="utf-8-sig") as f:
            data = json.load(f)
    except FileNotFoundError:
        raise RunError("no " + RUN_FILE)
    except (OSError, ValueError):
        raise RunError(RUN_FILE + " is cut off or damaged")
    if not isinstance(data, dict) or data.get("kind") != "tubekit-template-sheets":
        raise RunError(RUN_FILE + " is not a TubeKit template sheets file")
    if not isinstance(data.get("format"), int) or data["format"] > RUN_FORMAT:
        raise RunError(f"{RUN_FILE} is format {data.get('format')}, newer than these tools read. Update TubeKit.")
    if data.get("complete") is not True:
        raise RunError(RUN_FILE + " was not finished")
    for k in ("sheets", "problems", "asked"):
        if not isinstance(data.get(k), list):
            data[k] = []
    data["sheets"] = [s for s in data["sheets"] if isinstance(s, dict) and isinstance(s.get("file"), str)]
    data["problems"] = [p for p in data["problems"] if isinstance(p, str) and p]
    return data


read = read_run


def summary(data):
    n, p = len(data["sheets"]), len(data["problems"])
    return f"{n} sheet{'' if n == 1 else 's'}, {p} ID{'' if p == 1 else 's'} without one"


# ---- the pages ------------------------------------------------------------------------------------------------------
def _cell(s):
    return str("" if s is None else s).replace("|", "\\|").replace("\n", " ")


def _m(x):
    return "" if x is None else f"{x:.4f}"


def _v(a):
    return "" if a is None else ", ".join(_m(x) for x in a)


def _deg(rot, euler):
    """a rotation as Euler angles in degrees from -180 to 180, to a tenth, as TubeKit for Unity's fields show them"""
    def signed(x):
        a = round(x, 1) % 360.0
        a = a - 360.0 if a > 180.0 else a
        return 0.0 if abs(a) < 0.05 else a
    return ", ".join(f"{signed(x):.1f}" for x in euler(rot))


def _num(x):
    if x is None:
        return ""
    return str(int(x)) if float(x).is_integer() and abs(x) < 1e15 else f"{x:.6g}"


def _short(i):
    i = str(i or "")
    return i.rsplit("/", 1)[-1] if i.startswith("extref://footlong.") else i


def _ids(a):
    return ", ".join(f"`{_cell(_short(x))}`" for x in a or []) or "none"


def _collider(c):
    side = "trigger" if c["trigger"] else "solid"
    if not c["enabled"]:
        side += ", off"
    if c["shape"] == "box":
        what = "box " + " x ".join(_m(x) for x in c["size"])
    elif c["shape"] == "sphere":
        what = f"sphere r {_m(c['radius'])}"
    elif c["shape"] == "capsule":
        what = f"capsule r {_m(c['radius'])} h {_m(c['height'])} along {'xyz'[c['axis']]}"
    else:
        what = ("convex mesh" if c["convex"] else "mesh") + (" " + " x ".join(_m(x) for x in c["box"]["size"]) if c["box"] else "")
    return f"{what} at {_v(c['center'])} ({side})"


def page(s, sm):
    """one sheet as Markdown text"""
    e = sm.euler
    head = (f"From your own game: RETUBED {s['retubed'] or '?'}, game build {s['game'] or '?'}, TubeKit "
            f"{s['tubekit'] or '?'}, written {s['written'] or '?'}. This sheet is for your use on your PC. Do not publish it.")
    kind = {"firearm": "gun", "magazine": "magazine", "round": "round", "melee": "melee weapon", "muzzleDevice": "muzzle device"}[s["kind"]]
    lines = [MD_MARKER + " a sheet of your own game. Do not publish it. -->",
             f"# {_cell(s['id'])}: {_cell(s['name']) or 'no name'} ({kind})", "", head, "",
             f"Content ID `{_cell(s['contentId'])}`. Meters, kilograms, and degrees. Places are in the template's root frame "
             "(x right, y up, z forward), rotations as Euler angles from -180 to 180 (z, then x, then y), as Unity shows them. A box is the drawn mesh's bounds in "
             "the object's own frame: place it with the object's position, rotation, and scale.", ""]
    roles = {}
    for k, p in s["roles"].items():
        roles.setdefault(p, []).append(k)
    if s["kind"] == "firearm":
        lines += ["Bind a node to a part with `firearm.parts`: by `role`, or by `part` and the object's name. A name "
                  "marked *repeats* finds another object first, so bind that part by its role.", ""]
    lines += ["## Parts", "", "| Object | Path | Role | Drawn | Position | Rotation | Scale | Box center | Box size | Colliders |",
              "| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |"]
    for o in s["objects"]:
        name = _cell(o["name"]) + ("" if o["byName"] else " *repeats*")
        drawn = "yes" if o["drawn"] else ("off" if not o["active"] else "")
        box = o["box"]
        scale = "" if o["scale"] == [1, 1, 1] else _v(o["scale"])
        cols = "<br>".join(_cell(_collider(c)) for c in o["colliders"])
        lines.append(f"| {name} | `{_cell(o['path'])}` | {', '.join(roles.get(o['path'], []))} | {drawn} | {_v(o['pos'])} | "
                     f"{_deg(o['rot'], e)} | {scale} | {_v(box['center']) if box else ''} | {_v(box['size']) if box else ''} | {cols} |")
    if s["points"] or s["kind"] == "magazine":
        lines += ["", "## Points", "", "| Point | Object | Position | Rotation | Package field |", "| --- | --- | --- | --- | --- |"]
        for k, p in s["points"].items():
            if s["kind"] == "muzzleDevice":
                field = (f'muzzleDevice.points["{k}"]' if k.startswith("rail:") else "muzzleDevice.points." + k) if p["bindable"] else "read only"
            else:
                field = (POINT_FIELDS.get(k) or (f'firearm.points["{k}"]' if k.startswith("rail:") else "")) if p["bindable"] else "read only"
            lines.append(f"| {_cell(k)} | {'`' + _cell(p['path']) + '`' if p['path'] is not None else ''} | {_v(p['pos'])} | "
                         f"{_deg(p['rot'], e)} | {_cell(field)} |")
        m = s["magazine"]
        if m is not None and m["topRound"] is not None:
            lines.append(f"| top round | | {_v(m['topRound']['pos'])} | {_deg(m['topRound']['rot'], e)} | magazine.stack.top moves it |")
    lines += ["", "## Values", "", "The template's present value of each number a package can change.", "",
              "| Field | Value | Unit | What it is |", "| --- | --- | --- | --- |"]
    for k, x in s["values"].items():
        unit, what = UNITS.get(k, ("", ""))
        val = _num(x) if x is not None else ("straight" if k == "magazine.stack.curveRadius" else "none")
        lines.append(f"| `{_cell(k)}` | {val} | {unit} | {what} |")
    f, m, r = s["firearm"], s["magazine"], s["round"]
    if f is not None:
        lines += ["", "## The gun", "", f"- Class: {_cell(f['class']) or 'unknown'}", f"- Action: {_cell(f['action']) or 'unknown'}",
                  f"- Fire modes: {', '.join(_cell(x) for x in f['fireModes']) or 'none listed'}",
                  f"- Calibers: {_ids(f['calibers'])}", f"- Magazine fits: {_ids(f['fits'])}",
                  f"- The action point moves: {', '.join('`' + _cell(x) + '`' for x in f['actionMoves']) or 'nothing listed'} "
                  "(the muzzle and its mount go to the muzzle point instead when there is one)",
                  f"- The muzzle point moves: {', '.join('`' + _cell(x) + '`' for x in f['muzzleMoves']) or 'nothing listed'}"]
        if f.get("muzzleMounts") is not None:
            lines.append(f"- Muzzle mounts: {_ids(f['muzzleMounts']) if f['muzzleMounts'] else 'none, so it takes no muzzle device'}")
        if f.get("hands") is not None:
            lines.append(f"- Hands: {', '.join('`' + k + '` ' + x for k, x in f['hands'].items()) or 'no control a hand works by a button'}")
    if m is not None:
        per = m["perRound"]
        lines += ["", "## The magazine", "", f"- Fit: {_ids([m['fit']] if m['fit'] else [])}", f"- Calibers: {_ids(m['calibers'])}",
                  f"- Kind: {_cell(m['container']) or 'unknown'}, stack {_cell(m['arrangement']) or 'unknown'}, "
                  f"{m['containers']} round list{'' if m['containers'] == 1 else 's'}",
                  f"- Follower: {'`' + _cell(m['follower']) + '`' if m['follower'] is not None else 'none'}",
                  f"- Spring: {'`' + _cell(m['spring']) + '`' if m['spring'] is not None else 'none'}"]
        if per is not None:
            lines.append(f"- Added per round below the top (`magazine.stack.perRound`): position {_v(per['pos'])}, rotation {_deg(per['rot'], e)}")
        if m["shownRounds"]:
            lines.append(f"- Rounds the template draws in itself: {', '.join('`' + _cell(x) + '`' for x in m['shownRounds'])}")
        if any(m["stacks"]):
            lines += ["", "### The stack", "", "Where the game places the first rounds, top first, in a magazine that holds that many.", "",
                      "| Round list | Round | Position | Rotation |", "| --- | --- | --- | --- |"]
            for i, st in enumerate(m["stacks"]):
                lines += [f"| {i + 1} | {j + 1} | {_v(p['pos'])} | {_deg(p['rot'], e)} |" for j, p in enumerate(st)]
    if r is not None:
        lines += ["", "## The round", "", f"- Caliber: {_ids([r['caliber']] if r['caliber'] else [])}",
                  f"- Projectile: {_ids([r['projectile']] if r['projectile'] else [])}",
                  f"- Live round: {', '.join('`' + _cell(x) + '`' for x in r['live']) or 'none'}" +
                  (f", box {_v(r['liveBox']['size'])} at {_v(r['liveBox']['center'])}" if r["liveBox"] else ""),
                  f"- Spent case: {', '.join('`' + _cell(x) + '`' for x in r['spent']) or 'none'}" +
                  (f", box {_v(r['spentBox']['size'])} at {_v(r['spentBox']['center'])}" if r["spentBox"] else ""),
                  f"- Peak pressure (`round.pressureScale` multiplies it): {_num(r['pressurePSI']) or 'none'} psi",
                  f"- Recoil multiplier (`round.recoilScale` multiplies it): {_num(r['recoilMultiplier']) or 'none'}",
                  f"- Damage and drag multipliers (`round.projectile.damageScale` and `.dragScale` multiply them): "
                  f"{_num(r['damageMultiplier']) or 'none'} and {_num(r['dragMultiplier']) or 'none'}"]
    me = s.get("melee")
    if me is not None:
        lines += ["", "## The melee weapon", "",
                  f"- Grab points: {', '.join('`' + _cell(x) + '`' for x in me['grabPoints']) or 'none'}"
                  + (" (on its root: hand shapes say how it is held, and `melee.points.grip` does not apply)" if me["gripOnRoot"] else ""),
                  f"- Blunt parts' colliders: {'; '.join(', '.join('`' + _cell(x) + '`' for x in bl) or 'none' for bl in me['blunts']) or 'none'}"]
        if me["blades"]:
            lines += ["", "### The blades", "", "Bind a node to a blade with `melee.blades`: its `index`, and the node that is the blade's frame. "
                      "The cut runs from the frame's origin.", "",
                      "| Index | Object | Position | Rotation | Length | Width | Sharpness | Point | Colliders |",
                      "| --- | --- | --- | --- | --- | --- | --- | --- | --- |"]
            for bl in me["blades"]:
                lines.append(f"| {bl['index']} | {'`' + _cell(bl['path']) + '`' if bl['path'] else ''} | {_v(bl['pos'])} | {_deg(bl['rot'], e)} | "
                             f"{_num(bl['length']) or ''} | {_num(bl['width']) or ''} | {_num(bl['sharpness']) or ''} | {'yes' if bl['point'] else ''} | "
                             f"{', '.join('`' + _cell(x) + '`' for x in bl['colliders'])} |")
    dv = s.get("muzzleDevice")
    if dv is not None:
        lines += ["", "## The muzzle device", "", f"- Fits the mount types: {_ids(dv['mountTypes'])}",
                  f"- Bore: {_num(dv['bore']) + ' mm' if dv['bore'] is not None else 'not read'}",
                  f"- Its mounts: {', '.join('`' + _cell(x) + '`' for x in dv['mounts']) or 'none'}",
                  f"- A suppressor: {'yes' if dv['suppressed'] else 'no'}",
                  "", "It threads on where its root is: build your model on this layout."]
    if s["problems"]:
        lines += ["", "## Problems", "", "What TubeKit could not read on this template:", ""]
        lines += [f"- {_cell(p)}" for p in s["problems"]]
    return "\n".join(lines) + "\n"


def write_pages(data, out):
    """one <ID>.md per sheet the run names -> ([pages written], [lines about sheets that do not read])"""
    sm = _sheet_module()
    pages, bad = [], []
    for entry in data["sheets"]:
        name = os.path.basename(entry["file"])
        path = os.path.join(out, name)
        res = sm.read_file(path)
        if res["error"]:
            bad.append(f"{entry.get('id') or name}: the sheet does not read: {res['error']}")
            continue
        md = os.path.join(out, name[:-len(sm.SUFFIX)] + ".md") if name.lower().endswith(sm.SUFFIX) else path + ".md"
        write_text(md, page(res["sheet"], sm))
        pages.append(md)
    return pages, bad
