"""The conversion recipe: a small JSON file that says what to read and what to write. One format serves both places a
conversion runs: a mod author converting their own first-game mod once, on their PC, and a mod converting the first
game's own content on each player's PC at first start.

    {
      "format": "tubekit.recipe",
      "version": 1,
      "name": "My attachments",
      "producerVersion": "1.0.0",
      "cacheFormat": 1,
      "contentModule": "yourname.mymod",
      "sources": [
        { "id": "mine", "mod": "../MyOldMod", "own": true },
        { "id": "bundles", "files": ["bundles/mybundle", "bundles/late_mybundle"], "own": true },
        { "id": "game", "h3vr": "StreamingAssets/assets_resources_objectids_weaponry_attachments", "own": false }
      ],
      "defaults": {
        "surface": "MildSteel_10mm",
        "grab": { "copyFrom": "Laser_Nstar", "copyPoint": null },
        "railSoundsFrom": "Laser_Nstar",
        "vendo": { "description": "Converted from H3VR." }
      },
      "items": [
        { "source": "game", "prefab": "CompactFlashlight1", "id": "CompactLight", "name": "Compact Light" }
      ],
      "all": [ { "source": "mine" } ]
    }

Sources, one of:
    "mod"     a first-game mod's folder, zip, or .deli file. Its bundles are found and paired whatever its layout.
    "files"   Unity files opened together (a data bundle and its "late_" bundle, or a level and its shared files).
    "h3vr"    files of the first game's install, relative to its folder. The install is found with --h3vr or Steam.
Paths of "mod" and "files" are relative to the recipe's folder. An "h3vr" path never leaves the install.

"own" is required on every source. true says the mod author made it, or has permission to share it. The first game's
files are never the author's own: "own": true on an "h3vr" source is a mistake. A folder converted from any source
that is not the author's own may not be shipped (see tubekit_py.origin).

Items, each from one source, chosen by one of:
    "prefab"  the prefab's name           "asset"  its path in the bundle      "itemId"  a first-game ItemID
and optionally: "id", "name", "kind" (prop, attachment, round, magazine, firearm, or auto), "mass", "drag",
"angularDrag", "surface", "contentId", "grab" (an object, or null for no grab points), "attachment" (fields of an
attachment to set: "kind", "mounts", "railSoundsFrom", "allowDirectGrab"), "vendo" (fields to set, or null to keep it
out of the VendO), "sounds" (true, the default, to convert an attachment's attach and detach sounds and a gun's own
sounds, as sound replacements kept to it).
A round, a magazine, or a gun (format 2, made from a game item) may also set the choices the converter makes:
"template" (a game item's ID), "parts" (the gun's bindings, firearm.parts as the package writes them), "points" (the
gun's points: a point's name to a node's name, or null to leave it out), "shotSoundFrom" (a game gun whose shot
sound is used, or null for the template's, in place of the gun's own shot), and "mainGrip" ("converted", the default:
the first game's hold point moved to where the game's hand holds, or "copied": as it is).
"all" converts every item of a source that converts, with the defaults.

"choices" names a JSON file, relative to the recipe, where the converter keeps every choice it made for rounds,
magazines, and guns: the templates, the calibers and magazine fits (a game one, or one of the package's own made from a
game one), the parts, and the points. The first run writes it. An entry the author edits there is kept by every later
run. Delete an entry to let the converter choose again. Without it, the choices are written to choices.json in the
output.

"contentModule" is the mod's content module (TubeMod.ContentModule). With it, items the first game listed beside an
item (a gun's magazines and rounds) become that item's vendo.related, by content ID. "producerVersion" and
"cacheFormat" go into the manifest, for a mod that checks its cache with CacheOptions.MinProducer and Format.
"""
import json
import os
import re

from .safety import member_ok

FORMAT = "tubekit.recipe"
VERSION = 1
ID_RE = re.compile(r"^[A-Za-z0-9_]+$")
KINDS = ("auto", "prop", "attachment", "round", "magazine", "firearm")
GRIP_MODES = ("converted", "copied")


class RecipeError(ValueError):
    pass


class Source:
    def __init__(self, d, base):
        self.id = d["id"]
        self.own = d["own"]
        self.kind = "mod" if "mod" in d else ("files" if "files" in d else "h3vr")
        self.base = base
        if self.kind == "mod":
            self.paths = [os.path.normpath(os.path.join(base, d["mod"]))]
        elif self.kind == "files":
            self.paths = [os.path.normpath(os.path.join(base, p)) for p in d["files"]]
        else:
            self.paths = [d["h3vr"]] if isinstance(d["h3vr"], str) else list(d["h3vr"])
        self.raw = d

    def what(self):
        """a description with no local path, for the origin marker and logs"""
        if self.kind == "h3vr":
            return "H3VR, " + ", ".join(p.replace("\\", "/") for p in self.paths)
        return ("a first-game mod, " if self.kind == "mod" else "Unity files, ") + ", ".join(os.path.basename(p) for p in self.paths)


class Recipe:
    def __init__(self, doc, base, name="recipe"):
        self.doc, self.base, self.file = doc, base, name
        self.name = doc.get("name") or name
        self.producer_version = str(doc.get("producerVersion") or "")
        self.cache_format = doc.get("cacheFormat", 1)
        self.content_module = doc.get("contentModule")
        self.sources = {s["id"]: Source(s, base) for s in doc["sources"]}
        self.defaults = doc.get("defaults") or {}
        self.items = doc.get("items") or []
        self.all = doc.get("all") or []

    @property
    def shippable(self):
        return all(s.own and s.kind != "h3vr" for s in self.sources.values())

    def used_sources(self):
        ids = [i["source"] for i in self.items] + [a["source"] for a in self.all]
        return [self.sources[i] for i in dict.fromkeys(ids)]


def parse(doc, base=".", name="recipe.json"):
    """a Recipe from a parsed document; raises RecipeError with every mistake, one per line"""
    errs = []

    def bad(path, msg):
        errs.append(f"{name}: {path}: {msg}")

    if not isinstance(doc, dict):
        raise RecipeError(f"{name}: the file is not a JSON object.")
    if doc.get("format") != FORMAT:
        bad("format", f'must be "{FORMAT}".')
    v = doc.get("version")
    if not isinstance(v, int) or isinstance(v, bool) or v < 1:
        bad("version", "must be a whole number, 1 or more.")
    elif v > VERSION:
        bad("version", f"is {v}. This tool reads recipe version {VERSION}. Update TubeKit.")
    cf = doc.get("cacheFormat", 1)
    if not isinstance(cf, int) or isinstance(cf, bool) or cf < 1:
        bad("cacheFormat", "must be a whole number, 1 or more.")
    cm = doc.get("contentModule")
    if cm is not None and not (isinstance(cm, str) and re.match(r"^[a-z0-9_]+(\.[a-z0-9_]+)+$", cm)):
        bad("contentModule", "must be the mod's content module, such as yourname.mymod.")
    ch = doc.get("choices")
    if ch is not None and not (isinstance(ch, str) and ch.endswith(".json") and member_ok(ch)):
        bad("choices", "must be a .json file's path, relative to the recipe, such as mymod.choices.json.")
    pv = doc.get("producerVersion")
    if pv is not None and not (isinstance(pv, str) and re.match(r"^\d+(\.\d+)*$", pv)):
        bad("producerVersion", "must be a version such as 1.0.0.")
    srcs = doc.get("sources")
    ids = set()
    if not isinstance(srcs, list) or not srcs:
        bad("sources", "is required, a list with at least one source.")
        srcs = []
    for i, s in enumerate(srcs):
        w = f"sources[{i}]"
        if not isinstance(s, dict):
            bad(w, "must be an object.")
            continue
        if not isinstance(s.get("id"), str) or not ID_RE.match(s["id"]):
            bad(w + ".id", "is required: letters, digits, and underscores.")
        elif s["id"] in ids:
            bad(w + ".id", f"{s['id']} is used twice.")
        else:
            ids.add(s["id"])
        kinds = [k for k in ("mod", "files", "h3vr") if k in s]
        if len(kinds) != 1:
            bad(w, 'needs exactly one of "mod", "files", or "h3vr".')
        if not isinstance(s.get("own"), bool):
            bad(w + ".own", "is required: true when the mod author made this content or may share it, else false.")
        elif s["own"] and "h3vr" in s:
            bad(w + ".own", "must be false: the first game's files are never the mod author's own.")
        if "files" in s and not (isinstance(s["files"], list) and s["files"] and all(isinstance(p, str) and p for p in s["files"])):
            bad(w + ".files", "must list at least one file.")
        if "mod" in s and not (isinstance(s["mod"], str) and s["mod"]):
            bad(w + ".mod", "must be a path.")
        if "h3vr" in s:
            hp = s["h3vr"] if isinstance(s["h3vr"], list) else [s["h3vr"]]
            if not hp or not all(isinstance(p, str) and p and member_ok(p) for p in hp):
                bad(w + ".h3vr", "must be paths inside the H3VR folder, such as StreamingAssets/<bundle>.")
    d = doc.get("defaults")
    if d is not None and not isinstance(d, dict):
        bad("defaults", "must be an object.")
    items = doc.get("items") or []
    alls = doc.get("all") or []
    if not isinstance(items, list):
        bad("items", "must be a list.")
        items = []
    if not isinstance(alls, list):
        bad("all", "must be a list.")
        alls = []
    if not items and not alls:
        bad("items", 'is empty and there is no "all": the recipe converts nothing.')
    item_ids = set()
    for i, it in enumerate(items):
        w = f"items[{i}]"
        if not isinstance(it, dict):
            bad(w, "must be an object.")
            continue
        if it.get("source") not in ids:
            bad(w + ".source", "must be the id of a source.")
        sel = [k for k in ("prefab", "asset", "itemId") if k in it]
        if len(sel) != 1 or not isinstance(it.get(sel[0] if sel else ""), str):
            bad(w, 'needs exactly one of "prefab", "asset", or "itemId".')
        if "id" in it:
            if not isinstance(it["id"], str) or not ID_RE.match(it["id"]):
                bad(w + ".id", "must be letters, digits, and underscores.")
            elif it["id"] in item_ids:
                bad(w + ".id", f"{it['id']} is used twice.")
            else:
                item_ids.add(it["id"])
        if it.get("kind", "auto") not in KINDS:
            bad(w + ".kind", "must be auto, prop, attachment, round, magazine, or firearm.")
        if "template" in it and not (isinstance(it["template"], str) and re.match(r"^[A-Za-z0-9_./-]+$", it["template"])):
            bad(w + ".template", "must be a game item's ID, such as G17Gen3.")
        if it.get("shotSoundFrom") is not None and not (isinstance(it["shotSoundFrom"], str) and it["shotSoundFrom"]):
            bad(w + ".shotSoundFrom", "must be a game gun's ID, or null for the template's shot sound.")
        if "mainGrip" in it and it["mainGrip"] not in GRIP_MODES:
            bad(w + ".mainGrip", "must be converted or copied.")
        if "parts" in it and not (isinstance(it["parts"], list) and all(isinstance(p, dict) and isinstance(p.get("node"), str)
                                                                       for p in it["parts"])):
            bad(w + ".parts", "must be a list of bindings, each with a node, as firearm.parts.")
        if "points" in it and not (isinstance(it["points"], dict) and all(v is None or isinstance(v, str) for v in it["points"].values())):
            bad(w + ".points", "must map a point's name to a node's name, or to null.")
        for k in ("mass", "drag", "angularDrag"):
            if k in it and not (isinstance(it[k], (int, float)) and not isinstance(it[k], bool) and it[k] >= (0 if k != "mass" else 1e-9)):
                bad(f"{w}.{k}", "must be a number" + (" above 0." if k == "mass" else ", 0 or more."))
        if "contentId" in it and not (isinstance(it["contentId"], str) and it["contentId"].startswith("extref://")):
            bad(w + ".contentId", "must be a full content ID (extref://...).")
        for k in ("grab", "vendo", "attachment"):
            if k in it and it[k] is not None and not isinstance(it[k], dict):
                bad(f"{w}.{k}", "must be an object" + (" or null." if k != "attachment" else "."))
    for i, a in enumerate(alls):
        if not isinstance(a, dict) or a.get("source") not in ids:
            bad(f"all[{i}].source", "must be the id of a source.")
    if errs:
        raise RecipeError("\n".join(errs))
    return Recipe(doc, base, name)


def load(path):
    """a Recipe from a file; raises RecipeError"""
    try:
        with open(path, encoding="utf-8") as f:
            doc = json.load(f)
    except OSError as e:
        raise RecipeError(f"{path}: {e.strerror or e}")
    except ValueError as e:
        raise RecipeError(f"{os.path.basename(path)}: not valid JSON ({e})")
    return parse(doc, os.path.dirname(os.path.abspath(path)), os.path.basename(path))
