"""The content listing: the IDs a modder names, read from the player's own game by TubeKit in the game
(src\\Testing\\Backend\\ContentList.cs writes content.json), and written here as one Markdown page per kind.

These are facts about the player's own game, written on their PC: never into a repository or a mod's zip."""
import json
import os

from .common import write_text

FORMAT = 1
FILE = "content.json"

# kind -> (title, what a modder names it for)
KINDS = {
    "items": ("Items", "VendO items' related items, grab point donors, `SelfTestRun.Spawn`, item templates, a level's item spawns"),
    "calibers": ("Calibers", "a round's caliber, and the calibers a magazine or gun takes"),
    "magazine-fits": ("Magazine fits", "which magazine wells a magazine fits, and which magazines a gun takes"),
    "vendo-folders": ("VendO folders", "where a VendO item is listed (`game:<folder ID>`)"),
    "levels": ("Levels and scenes", "`SelfTestRun.LoadLevel`, a sandbox level's base scene"),
    "mounts": ("Mount types", "an attachment's mounts, such as a Picatinny rail"),
    "surfaces": ("Surfaces", "a collider's surface (bullet impacts and sounds)"),
    "sound-classes": ("Sound classes", "a level's tail, reverb, and ambiance classes"),
    "attachment-types": ("Attachment types", "what kind of attachment an item is"),
    "attachment-features": ("Attachment features", "what an attachment does"),
    "game-modes": ("Game modes", "a level's game mode"),
    "sounds": ("Sounds", "a sound replaced in sounds.json (its \"sound\"). Music and ambience are listed but cannot be "
                         "replaced. Listed only with tubekit.py content --sounds"),
    "sound-surfaces": ("Sound surfaces", "an impact's surface in sounds.json (its \"surfaces\")"),
    "facility-levels": ("Facility levels", "a campaign stage's level, and what its loot and enemies are before a stage changes them"),
    "loot-tables": ("Loot tables", "the game's tables a campaign stage starts from: what a loot block's remove and weights match"),
    "loot-assets": ("Loot assets", "a campaign stage's loot entries (\"loot\"): patterns, loot tables, loot groups, and money"),
    "item-sources": ("Item sources", "the items a loot pattern picks from (\"items\" beside \"loot\")"),
    "enemy-encounters": ("Enemy encounters", "a campaign stage's room and hall encounters"),
    "sosig-profiles": ("Sosig profiles", "a campaign stage's Sosig type swaps (\"replace\"), a level's enemy spawns"),
    "sosig-pools": ("Sosig profile pools", "a campaign stage's alert responders (\"alert\": {\"pool\"})"),
}


class ContentError(Exception):
    pass


def read(path):
    """content.json -> its data. Raises ContentError when it is missing, cut off, or not a listing"""
    try:
        with open(path, encoding="utf-8-sig") as f:
            data = json.load(f)
    except FileNotFoundError:
        raise ContentError("no content.json")
    except (OSError, ValueError):
        raise ContentError("content.json is cut off or damaged")
    if not isinstance(data, dict) or data.get("kind") != "tubekit-content":
        raise ContentError("content.json is not a TubeKit content listing")
    if not isinstance(data.get("format"), int) or data["format"] > FORMAT:
        raise ContentError(f"content.json is format {data.get('format')}, newer than these tools read. Update TubeKit.")
    if data.get("complete") is not True:
        raise ContentError("content.json was not finished")
    return data


def _cell(s):
    return str(s or "").replace("|", "\\|").replace("\n", " ")


def _short(i):
    """an ID in a list cell: a game ID by its last part (as an item field takes a game item), a mod's in full"""
    i = str(i or "")
    return i.rsplit("/", 1)[-1] if i.startswith("extref://footlong.") else i


def _ids(ids):
    return ", ".join(f"`{_cell(_short(i))}`" for i in ids or [] if i) if isinstance(ids, list) else ""


def _num(v):
    if isinstance(v, bool) or not isinstance(v, (int, float)):
        return ""
    return str(int(v)) if float(v).is_integer() else f"{v:g}"


def _size(b):
    """an item's size from its bounds [center x, y, z, size x, y, z], as "0.3 x 0.6 x 0.2", or empty"""
    if not isinstance(b, list) or len(b) != 6:
        return ""
    return " x ".join(_num(v) for v in b[3:])


def _template(r):
    """an item's Template cell: yes, no with the reason, or empty when the listing does not know"""
    t = r.get("template")
    if t is True:
        return "yes"
    if t is False:
        why = r.get("templateWhy")
        return "no: " + _cell(why) if isinstance(why, str) and why else "no"
    return ""


def _arm(r):
    """an item's round, magazine, or gun columns: kind, caliber or fit, calibers, more, template"""
    k = r.get("kind")
    if k == "round":
        return ["round", _ids([r.get("caliber")]), "", "", _template(r)]
    if k == "magazine":
        more = (f"{_num(r.get('capacity'))} rounds" if _num(r.get("capacity")) else
                f"{_num(r.get('capacityLength'))} mm of rounds" if _num(r.get("capacityLength")) else "")
        if isinstance(r.get("container"), str) and r["container"]:
            more = ", ".join(x for x in (_cell(r["container"]), more) if x)
        return ["magazine", _ids([r.get("fit")]), _ids(r.get("calibers")), more, _template(r)]
    if k == "firearm":
        more = ", ".join(x for x in (r.get("class"), r.get("action")) if isinstance(x, str) and x)
        return ["gun", _ids(r.get("fits")), _ids(r.get("calibers")), more, _template(r)]
    if k == "melee":
        return ["melee", "", "", "", _template(r)]
    if k == "muzzleDevice":
        return ["muzzle device", "", "", "", _template(r)]
    return ["", "", "", "", ""]


# kind -> extra columns: (heading, row -> cell)
EXTRA = {
    "facility-levels": [("Asset", lambda r: _cell(r.get("asset"))), ("Loot table", lambda r: _cell(r.get("lootTable"))),
                        ("Room encounters", lambda r: ", ".join(_cell(x) for x in r.get("roomEncounters") or [])),
                        ("Hall encounters", lambda r: ", ".join(_cell(x) for x in r.get("hallEncounters") or [])),
                        ("Civilians", lambda r: "yes" if r.get("civilians") is True else ""), ("Boss", lambda r: _cell(r.get("boss"))),
                        ("Alert pool, first", lambda r: _cell(r.get("alertPool")) + (", %s" % r["alertFirst"] if "alertFirst" in r else "")),
                        ("Repopulates", lambda r: "yes" if r.get("repopulate") is True else "")],
    "loot-tables": [("Asset", lambda r: _cell(r.get("asset"))), ("Budget", lambda r: _num(r.get("totalBudget"))),
                    ("Per roll", lambda r: _num(r.get("perRoll"))),
                    ("Entries (class, loot, source, weight, budget)", lambda r: "<br>".join(_cell(x) for x in r.get("entries") or []))],
    "loot-assets": [("Asset", lambda r: _cell(r.get("asset"))), ("Type", lambda r: _cell(r.get("type"))),
                    ("Item levels", lambda r: ("%s to %s" % (r["minItemLevel"], r["maxItemLevel"])) if "minItemLevel" in r else "")],
    "item-sources": [("Asset", lambda r: _cell(r.get("asset"))), ("Type", lambda r: _cell(r.get("type")))],
    "enemy-encounters": [("Asset", lambda r: _cell(r.get("asset"))), ("Sosigs", lambda r: ", ".join(_cell(x) for x in r.get("sosigs") or [])),
                         ("Weenies", lambda r: _num(r.get("weenies")))],
    "sosig-profiles": [("Asset", lambda r: _cell(r.get("asset"))), ("Kill points", lambda r: _num(r.get("killPoints")))],
    "sosig-pools": [("Asset", lambda r: _cell(r.get("asset")))],
    "calibers": [("Loads", lambda r: _ids(r.get("rounds")))],
    "mounts": [("Muzzle", lambda r: ("threaded" if r.get("shape") == "threaded" else "point") if r.get("muzzle") is True else "")],
    "magazine-fits": [("Holds", lambda r: _cell(r.get("container"))), ("Magazines", lambda r: _ids(r.get("magazines"))),
                      ("Guns", lambda r: _ids(r.get("guns")))],
    "sounds": [("Seconds", lambda r: _num(r.get("seconds"))), ("Loops", lambda r: "yes" if r.get("loops") is True else ""),
               ("In the world", lambda r: "yes" if r.get("placed") is True else ""),
               ("Used by", lambda r: ", ".join(_cell(x) for x in r.get("usedBy") or [] if isinstance(x, str)))],
}


def problems(data):
    """the listing's notes on what the game names but could not be read or found (none in an old listing)"""
    p = data.get("problems")
    return [x for x in p if isinstance(x, str) and x] if isinstance(p, list) else []


def write_pages(data, out):
    """one Markdown page per kind, index.md, and other-types.md -> the pages written"""
    os.makedirs(out, exist_ok=True)
    head = (f"From your own game: RETUBED {data.get('retubed') or '?'}, game build {data.get('game') or '?'}, "
            f"TubeKit {data.get('tubekit') or '?'}, written {data.get('written') or '?'}. These lists are for your use "
            "on your PC. Do not publish them.")
    pages = []
    index = ["# Content IDs", "", head, "", "| Kind | IDs | From the game | From mods | What you name it for |",
             "| --- | --- | --- | --- | --- |"]
    kinds = data.get("kinds") or {}
    for kind in list(KINDS) + sorted(k for k in kinds if k not in KINDS):
        rows = kinds.get(kind) or []
        if not rows and kind not in kinds:
            continue
        title, use = KINDS.get(kind, (kind, ""))
        game = sum(1 for r in rows if r.get("source") == "game")
        name = kind + ".md"
        index.append(f"| [{title}]({name}) | {len(rows)} | {game} | {len(rows) - game} | {use} |")
        cols = []
        if any("parent" in r for r in rows):
            cols.append(("Parent", lambda r: _cell(r.get("parent"))))
        cols += EXTRA.get(kind, [])
        if kind == "items" and any(r.get("kind") for r in rows):
            cols += [(h, (lambda i: lambda r: _arm(r)[i])(n))
                     for n, h in enumerate(("Is a", "Caliber or fit", "Calibers", "Container, capacity, class, action",
                                            "Template"))]
        # TubeKit 1.2.0: each item's size, and each Sosig profile's shown name, family, role, and flag, when the listing has them
        if kind == "items" and any("bounds" in r for r in rows):
            cols.append(("Size (m)", lambda r: _size(r.get("bounds"))))
        if kind == "sosig-profiles" and any("family" in r for r in rows):
            cols += [("Shown name", lambda r: _cell(r.get("displayName"))),
                     ("Family, role", lambda r: ", ".join(_cell(r[k]) for k in ("family", "role") if r.get(k) and r.get(k) != "None")),
                     ("Spawner list", lambda r: "yes" if r.get("spawnable") is True else "")]
        lines = [f"# {title}", "", head, "", use[:1].upper() + use[1:] + "." if use else "", "",
                 "| ID | Name | From |" + "".join(f" {h} |" for h, _ in cols),
                 "| --- | --- | --- |" + " --- |" * len(cols)]
        for r in rows:
            lines.append(f"| `{_cell(r.get('id'))}` | {_cell(r.get('name'))} | {_cell(r.get('source'))} |" +
                         "".join(f" {f(r)} |" for _, f in cols))
        path = os.path.join(out, name)
        write_text(path, "\n".join(lines) + "\n")
        pages.append(path)
    types = data.get("types") or []
    lines = ["# Every content type", "", head, "", "How many assets of each type the content tables hold. The kinds above "
             "list the IDs of the ones a mod names.", "", "| Type | Count |", "| --- | --- |"]
    lines += [f"| `{_cell(t.get('type'))}` | {t.get('count')} |" for t in types]
    write_text(os.path.join(out, "other-types.md"), "\n".join(lines) + "\n")
    pages.append(os.path.join(out, "other-types.md"))
    index += ["", "[Every content type](other-types.md)", ""]
    if problems(data):
        index += ["## Problems", "", "What the game names but the listing could not read or find:", ""]
        index += [f"- {_cell(p)}" for p in problems(data)] + [""]
    write_text(os.path.join(out, "index.md"), "\n".join(index))
    pages.insert(0, os.path.join(out, "index.md"))
    return pages


def default_out(r):
    """<user folder>\\TubeKit\\content\\<RETUBED version>_<game build>: outside any repository"""
    rel = r.release()
    tag = f"{rel.get('version') or 'unknown'}_{rel.get('game_build') or 'unknown'}"
    return os.path.join(os.path.expanduser("~"), "TubeKit", "content", tag)
