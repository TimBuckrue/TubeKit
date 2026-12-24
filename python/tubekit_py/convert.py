"""Running a recipe: opening its sources, turning each chosen prefab into an item of an item package, and writing the
package, the origin marker, the hand-work list, a report, and the manifest.

An item from a first-game prefab (item package format 1):
- nodes: the prefab's active objects with their names (made unique) and local transforms, the root at the origin.
  A node with an enabled mesh renderer carries the mesh (in its own space, as Unity keeps it) and one material per
  submesh. Colliders that are not triggers hang on their nodes, with the game's surface from the first game's
  physical material (tables.SURFACES) or the recipe's default.
- an attachment (a first-game attachment on a mount type the game has): a node "AttachPoint" with the role attachPoint
  at the root's origin (the first game places an attachment by its root), the attach sensor's node with the role
  mountTrigger and its box, the kind from the interface's class, the mounts from the mount type, and the rail
  footprint from the drawn length along z.
- mass, drag, and angular drag from the root's rigid body; the attach and detach sounds; a grab point at the first
  game's pose override when the recipe names a game item to copy the hold from; the VendO entry.
What does not map is listed for hand work: skinned meshes, Unity's built-in meshes, the interface's behavior, script
library components.

Rounds, magazines, and guns become the kinds of format 2 made from a game item (tubekit_py.arms): all of them are
recognized before the first is written, so a caliber or a magazine family of the mod's own is defined once, and a
magazine's fit follows its gun's template."""
import json
import os
import struct
import time

from . import PRODUCER, VERSION, arms, h3vr, items as I, modscan, origin, tables
from . import scripts as SC
from .cache import OutputFolder, check_manifest, safe_file_name, verify, write_manifest
from .materials import item_material
from .progress import joined
from .unity import audio as A
from .unity import files as UF
from .unity import math as umath
from .unity import meshes as MS
from .unity import textures as T

BUILTIN_MESHES = {10202: "Cube", 10206: "Cylinder", 10207: "Sphere", 10208: "Capsule", 10209: "Plane", 10210: "Quad"}
# Unity's built-in meshes the item package names as primitives (format 1)
PRIMITIVES = {"Cube": "cube", "Cylinder": "cylinder", "Sphere": "sphere", "Capsule": "capsule", "Quad": "quad"}


def cookie_profile(lv, light_fields):
    """a spot light cookie's brightness (RGB mean, 0 to 1) at 11 radii from its center to the cone's edge, or None.
    The first game's spots take their whole falloff from the cookie. (the original mod's lights.cookie_profile.)"""
    import math
    pp = light_fields.get("m_Cookie")
    o = lv.res(pp) if pp and pp.get("m_PathID") else None
    if o is None or o.type.name != "Texture2D":
        return None
    img = T.level0_image(o.read()).convert("RGBA")
    w, h = img.size
    px = img.load()
    out = []
    for i in range(11):
        r = i / 10.0
        acc = 0.0
        for k in range(72):
            a = 2 * math.pi * k / 72
            x = min(w - 1, max(0, int((0.5 + 0.5 * r * math.cos(a) * 0.999) * w)))
            y = min(h - 1, max(0, int((0.5 + 0.5 * r * math.sin(a) * 0.999) * h)))
            c = px[x, y]
            acc += (c[0] + c[1] + c[2]) / (3 * 255.0)
        out.append(round(acc / 72, 4))
    return out


def inner_angle(outer, profile):
    """the inner spot angle that fits a cookie profile: URP's falloff is 0.5 where the cookie is at half its center
    brightness. Without a profile, 0.6 of the outer angle. (the original mod's F45Lights.InnerAngle.)"""
    import math
    if not profile or len(profile) < 3 or profile[0] <= 0.01:
        return outer * 0.6
    half, r50 = profile[0] * 0.5, 1.0
    for i in range(1, len(profile)):
        if profile[i] > half:
            continue
        r0, r1 = (i - 1) / (len(profile) - 1), i / (len(profile) - 1)
        t = (profile[i - 1] - half) / max(1e-5, profile[i - 1] - profile[i])
        r50 = r0 + (r1 - r0) * min(1.0, max(0.0, t))
        break
    ho = math.radians(outer * 0.5)
    a50 = math.atan(r50 * math.tan(ho))
    co, c50 = math.cos(ho), math.cos(a50)
    ci = min(0.99999, co + (c50 - co) / math.sqrt(0.5))
    inner = 2 * math.degrees(math.acos(ci))
    return min(max(inner, 0.0), outer - 0.01)
OWN_OUTPUTS = ("items.json", "meshes.bin", "manifest.json", "report.json", "HANDWORK.md", "choices.json", "sounds.json",
               origin.MARKER)


class SourceNotFound(Exception):
    pass


def r5(v, n=5):
    return [round(float(x), n) for x in v]


def _pose(m):
    p, q, s = umath.decompose(m)
    return r5(p), r5(q, 6), r5(s)


def _ident(p, q, s):
    return (all(abs(x) < 1e-7 for x in p) and all(abs(a - b) < 1e-6 for a, b in zip(q, (0, 0, 0, 1)))
            and all(abs(x - 1) < 1e-6 for x in s))


class Opened:
    """the opened Unity files of one recipe source: a list of tubekit_py.unity.files.Source, and a ModScan for a mod"""

    def __init__(self, src, sources, scan=None, install=None):
        self.src, self.sources, self.scan, self.install = src, sources, scan, install


class Converter:
    def __init__(self, recipe, out, log, h3vr_override=None, use_steam=True, registry=None, sheets=None, choices=None,
                 content=None):
        self.recipe = recipe
        self.sheets = sheets          # a folder of template sheets (tubekit.template), or None
        self.choices_path = choices   # a choices file anywhere, in place of the recipe's "choices", or None
        self.catalog = tables.Catalog()
        listing_note = None
        if content:                   # the author's content listing (tubekit.py content): its folder or content.json
            data, why = tables.Catalog.load(content)
            self.catalog = tables.Catalog(data) if data else self.catalog
            listing_note = why
        self.out = out if isinstance(out, OutputFolder) else OutputFolder(out)
        self.log = log
        self.h3vr_override, self.use_steam, self.registry = h3vr_override, use_steam, registry
        self.install = None
        self.opened = {}
        self.writer = I.PackageWriter(self.out, source=recipe.name)
        self.mcache = MS.MeshCache()
        self.handwork = []            # (item id or "", text)
        self.spawner = {}             # first-game ItemID -> its spawner entry (category, subcategory, or path)
        self.first_id = {}            # package item id -> its first-game ItemID
        self.related = {}             # package item id -> the first-game ItemIDs its spawner entry lists beside it
        self.report = {"recipe": recipe.name, "producer": PRODUCER, "items": [], "skipped": {}, "warnings": []}
        self.arms = arms.Plan(self)   # rounds, magazines, and guns
        for t in ([listing_note] if listing_note else []) + self.catalog.notes:
            self.warn(t)

    # ------------------------------------------------------------------ sources
    def find_install(self):
        if self.install:
            return self.install
        kw = {"log": self.log, "use_steam": self.use_steam}
        if self.registry is not None:
            kw["registry"] = self.registry
        inst, why = h3vr.find_h3vr(self.h3vr_override, **kw)
        if not inst:
            raise SourceNotFound(h3vr.not_found_message(why))
        self.install = inst
        T.add_stream_dir(h3vr.data_dir(inst))
        self.report["h3vr"] = h3vr.describe(inst)
        return inst

    def open(self, src):
        if src.id in self.opened:
            return self.opened[src.id]
        if src.kind == "h3vr":
            inst = self.find_install()
            paths = [os.path.join(inst, p.replace("/", os.sep)) for p in src.paths]
            for p in paths:
                if not os.path.isfile(p):
                    raise SourceNotFound(f"H3VR has no file {os.path.relpath(p, inst)}. This H3VR build may differ. "
                                         "Let Steam verify H3VR's files.")
            data = h3vr.data_dir(inst)
            if all(os.path.dirname(os.path.abspath(p)) == os.path.abspath(data) for p in paths):
                _, files = h3vr.open_files(inst, [os.path.basename(p) for p in paths])
                sources = [UF.Source(None, {k.lower(): v for k, v in files.items()}, os.path.basename(paths[0]).lower(), [])]
            else:
                sources = [UF.open_paths(paths, root=inst)]
            op = Opened(src, sources, install=inst)
        elif src.kind == "files":
            for p in src.paths:
                if not os.path.isfile(p):
                    raise SourceNotFound(f"The file {os.path.basename(p)} of source {src.id} is not there.")
            op = Opened(src, [UF.open_paths(src.paths)])
        else:
            p = src.paths[0]
            if not os.path.exists(p):
                raise SourceNotFound(f"The mod {os.path.basename(p)} of source {src.id} is not there.")
            ms = modscan.scan(p)
            sources = []
            for d, l in ms.pairs:
                b = ms.bundles[d]
                try:
                    sources.append(b.open_with([ms.bundles.get(l) if l else None]))
                except Exception as e:
                    self.warn(f"source {src.id}: the bundle {b.name} could not be read ({e.__class__.__name__}: {e})")
            op = Opened(src, sources, scan=ms)
            self.log(f"source {src.id}: layout {', '.join(dict.fromkeys(ms.layouts)) or 'unknown'}, {len(ms.bundles)} bundles")
        if src.kind != "mod":
            self.log(f"source {src.id}: {src.what()}, Unity {op.sources[0].unity_version or 'unknown'}")
        for s in op.sources:
            try:
                self.spawner.update(modscan._spawner_entries(s))
            except Exception as e:
                self.warn(f"source {src.id}: its spawner entries could not be read ({e.__class__.__name__}: {e})")
        for s in op.sources:
            if s.unity_version and not s.unity_version.startswith("5."):
                self.warn(f"source {src.id} was built with Unity {s.unity_version}. This converter reads the first game's Unity 5.6 files.")
        self.opened[src.id] = op
        return op

    def warn(self, msg):
        self.report["warnings"].append(msg)
        if hasattr(self.log, "warn"):
            self.log.warn(msg)
        else:
            self.log("WARNING: " + msg)

    def select(self, op, spec):
        """(level, root) of an item spec in an opened source, or (None, None)"""
        for s in op.sources:
            if "asset" in spec:
                lv, g = modscan.find_prefab(s, spec["asset"])
                if g is not None:
                    return lv, g
            elif "itemId" in spec:
                for lv, o, f in modscan._fvrobjects(s):
                    if f.get("ItemID") == spec["itemId"]:
                        a = (f.get("m_anvilPrefab") or {}).get("AssetName")
                        lv2, g = modscan.find_prefab(s, a) if a else (None, None)
                        if g is not None:
                            return lv2, g
            else:
                for name in s.files:
                    lv = s.level(name)
                    g = lv.prefabs().get(spec["prefab"])
                    if g is not None:
                        return lv, g
        return None, None

    # ------------------------------------------------------------------ run
    def run(self):
        t0 = time.time()
        rc = self.recipe
        specs = []
        for spec in rc.items:
            specs.append(dict(spec))
        for a in rc.all:
            op = self.open(rc.sources[a["source"]])
            for s in op.sources:
                found = []
                for lv, o, f in modscan._fvrobjects(s):
                    found.append(dict(source=a["source"], itemId=f.get("ItemID"), **({"kind": a["kind"]} if "kind" in a else {})))
                if not found:
                    for name in s.files:
                        lv = s.level(name)
                        for pname in lv.prefabs():
                            found.append(dict(source=a["source"], prefab=pname, _quiet=True))
                specs += found
        self.log(f"recipe {rc.name}: {len(specs)} item(s) to convert")
        for t in self.arms.choices.problems:
            self.warn(t)
        # rounds, magazines, and guns are recognized together first: their calibers, fits, and templates depend on
        # each other
        for spec in specs:
            try:
                op = self.open(rc.sources[spec["source"]])
                if "itemId" in spec and "_wrapper" not in spec:
                    spec["_wrapper"] = self.fvrobject(op, spec["itemId"])
                lv, root = self.select(op, spec)
                if root is not None and self.arms_kind(lv, root, spec):
                    self.arms.add(spec, lv, root, self.wrapper_for(lv, root, spec))
            except Exception as e:
                self.warn(f"item {spec.get('id') or spec.get('prefab') or spec.get('itemId')}: it could not be read "
                          f"({e.__class__.__name__}: {e})")
        self.arms.resolve()
        ids, renamed = set(), {}
        for n, spec in enumerate(specs):
            src = rc.sources[spec["source"]]
            op = self.open(src)
            label = spec.get("id") or spec.get("prefab") or spec.get("itemId") or spec.get("asset")
            lv, root = self.select(op, spec)
            if root is None:
                msg = f"item {label}: not found in source {src.id}"
                self.report["skipped"][label] = "not found"
                self.warn(msg)
                continue
            self.log(f"item {n + 1}/{len(specs)}: {label}")
            try:
                item, why = self.item(lv, root, spec)
            except Exception as e:
                item, why = None, f"{e.__class__.__name__}: {e}"
                self.log.trace(f"item {label} failed") if hasattr(self.log, "trace") else None
            if item is None:
                if not spec.get("_quiet"):
                    self.warn(f"item {label}: not converted ({why})")
                self.report["skipped"][label] = why
                if spec.get("_quiet") is not True:
                    self.handwork.append((label, "not converted: " + why))
                continue
            base, k = item["id"], 2
            while item["id"] in ids:
                item["id"], k = f"{base}_{k}", k + 1
            if item["id"] != base:
                renamed.setdefault(base, item["id"])
            first, related, notes = item.pop("_first", None), item.pop("_related", None), item.pop("_notes", [])
            scripts = item.pop("_scripts", None)
            ak = item.pop("_armsKey", None)
            if ak in self.arms.entries:
                self.arms.entries[ak]["id"] = item["id"]      # after a duplicate was renamed
            self.first_id[item["id"]] = first
            if related:
                self.related[item["id"]] = related
            self.handwork += [(item["id"], t) for t in notes]
            ids.add(item["id"])
            self.writer.add_item(item)
            rec = dict(id=item["id"], kind=item["kind"], name=item["name"], source=src.id, nodes=len(item["nodes"]))
            for k in ("round", "magazine", "firearm"):
                if isinstance(item.get(k), dict):
                    rec["template"] = item[k].get("template")
            if scripts:
                rec["scriptsNotConverted"] = scripts
            self.report["items"].append(rec)
        if not self.writer.items:
            raise RuntimeError("no item could be converted")
        if self.arms.entries:
            used = {x[k].get(f) for x in self.writer.items for k, f in (("round", "caliber"), ("magazine", "fit"))
                    if isinstance(x.get(k), dict)}
            used |= {r for x in self.writer.items if isinstance(x.get("firearm"), dict)
                     for f in ("calibers", "fits") for r in (x["firearm"].get(f) or [])}
            used |= {r for x in self.writer.items if isinstance(x.get("magazine"), dict) for r in (x["magazine"].get("calibers") or [])}
            # a definition only items that were not converted would use is left out
            self.writer.definitions = [d for d in self.arms.definitions if "own:" + d["id"] in used]
            for d in self.writer.definitions:
                self.handwork.append(("", f"the package's own {'caliber' if d['kind'] == 'caliber' else 'magazine fit'} "
                                          f"{d['id']} \"{d['name']}\" is made from {d['template']}"))
            self.report["arms"] = self.arms.report()
            if self.arms.wanted:
                ids = ",".join(self.arms.wanted)
                self.report["arms"]["sheetsWanted"] = list(self.arms.wanted)
                self.handwork.append(("", f"for a closer fit, make the template sheets of {ids} (tubekit.py templates "
                                          f"--ids {ids}) and convert again with --sheets <their folder>"))
            where = self.arms.choices.write()
            if where:
                self.log(f"the choices are in {os.path.basename(where)}: edit one there, and the next run keeps it")
            else:
                self.out.write_json("choices.json", self.arms.choices.made)
                self.handwork.append(("", "the choices this run made are in choices.json. To change one and keep it, "
                                          "name a choices file in the recipe (\"choices\": \"<file>.json\"), copy them "
                                          "there, and edit it"))
        # the converted guns' own sounds: sound replacements kept to each gun, read by TubeKit by itself
        sdoc = self.arms.sounds_doc(renamed)
        if sdoc:
            sdoc["producer"] = PRODUCER
            self.out.write_json("sounds.json", sdoc)
        self.link_related()
        self.scripts_summary()
        self.log("textures and meshes")
        doc = self.writer.write(log=self.log, trace=getattr(self.log, "trace", None))
        marker = origin.write(self.out, [dict(id=s.id, kind=s.kind, own=s.own, what=s.what()) for s in rc.used_sources()])
        self.report["shippable"] = marker["shippable"]
        self.report["shippableReason"] = marker["reason"]
        self.write_handwork()
        self.report["seconds"] = round(time.time() - t0, 1)
        self.report["counts"] = dict(items=len(doc["items"]), materials=len(doc["materials"]), meshes=len(doc["meshes"]),
                                     sounds=len(doc["sounds"]), textures=len([f for f in self.out.written if f.startswith("tex/")]),
                                     soundReplacements=len((sdoc or {}).get("replace") or []),
                                     replacementClips=len([f for f in self.out.written if f.startswith("sounds/")]))
        self.out.write_json("report.json", self.report)
        note = None if marker["shippable"] else marker["reason"]
        src_desc = {s.id: {"kind": s.kind, "own": s.own, "what": s.what()} for s in rc.used_sources()}
        if self.install:
            src_desc["h3vr"] = self.report.get("h3vr")
        write_manifest(self.out.root, rc.cache_format, rc.producer_version or VERSION, source=src_desc, note=note,
                       extra={"recipe": rc.name, "shippable": marker["shippable"]})
        return doc

    def link_related(self):
        """vendo.related from the first game's secondaries: items of this package by content ID (the recipe's
        contentModule, or the item's own contentId), anything else listed for hand work"""
        by_first = {f: pid for pid, f in self.first_id.items() if f}
        cm = self.recipe.content_module
        for it in self.writer.items:
            want = self.related.get(it["id"]) or []
            if not want or not it.get("vendo"):
                continue
            rel = []
            for f in want:
                pid = by_first.get(f)
                other = next((x for x in self.writer.items if x["id"] == pid), None) if pid else None
                if other is not None and (other.get("contentId") or cm):
                    rel.append(other.get("contentId") or f"extref://{cm}/Item/{other['id']}")
                elif other is not None:
                    self.handwork.append((it["id"], f"related item {other['id']}: set contentModule in the recipe to link it"))
                else:
                    self.handwork.append((it["id"], f"related item {f} of the first game is not in this package"))
            if rel:
                it["vendo"]["related"] = rel

    def scripts_summary(self):
        """one package line, at the top of the hand-work list, when items carry scripts that do not convert"""
        by_class = {}
        for rec in self.report["items"]:
            for s in rec.get("scriptsNotConverted") or []:
                by_class.setdefault((s["class"], s["assembly"]), []).append(rec["id"])
        if not by_class:
            return
        n = len({i for ids in by_class.values() for i in ids})
        names = ", ".join(f"{c} ({a})" for c, a in by_class)
        text = (f"{n} item{'s' if n != 1 else ''} carry scripts of the mod's own or of a script library: {names}. Their "
                "behavior does not convert. The items exist with their look, colliders, and mass, and each item's list "
                "below says what its scripts referenced. See docs\\PORTING_H3VR.md, Porting code")
        self.handwork.insert(0, ("", text))
        self.warn(text)

    def write_handwork(self):
        lines = ["# Hand work", "", f"What the conversion of {self.recipe.name} could not carry over. Check each item in "
                 "the game.", ""]
        if not self.handwork:
            lines.append("Nothing.")
        cur = None
        for who, text in self.handwork:
            if who != cur:
                lines += ["", f"## {who or 'The package'}", ""]
                cur = who
            lines.append("- " + text)
        self.out.write_bytes("HANDWORK.md", ("\n".join(lines) + "\n").encode("utf-8"))

    # ------------------------------------------------------------------ one item
    @staticmethod
    def wrapper_of(lv, root):
        """the fields of the first-game item definition (FVRObject) the prefab's root names, or None"""
        phys = lv.script_with(root, "ObjectWrapper")
        if phys is None:
            return None
        wo = lv.res(phys[2].get("ObjectWrapper"), phys[1].assets_file)
        return lv.fields(wo) if wo is not None else None

    @staticmethod
    def fvrobject(op, item_id):
        """the fields of the item definition (FVRObject) with this ItemID in an opened source, or None"""
        for s in op.sources:
            for _, _, f in modscan._fvrobjects(s):
                if f.get("ItemID") == item_id:
                    return f
        return None

    def wrapper_for(self, lv, root, spec):
        """the item definition an item is converted as: the one the recipe chose it by (its spawner's, as the first
        game's loader registers it), else the one its prefab names as itself"""
        return spec.get("_wrapper") or self.wrapper_of(lv, root)

    @staticmethod
    def arms_kind(lv, root, spec):
        """round, magazine, or gun when the prefab converts as one (its tier, and the recipe's kind allows it), else None"""
        tier, _ = modscan.classify_prefab(lv, root)
        want = spec.get("kind", "auto")
        if tier in modscan.ARMS and want in ("auto", "firearm" if tier == "gun" else tier):
            return tier
        return None

    def arms_item(self, lv, root, spec):
        """(item dict, None) or (None, why) for a round, magazine, or gun, with its report lines as hand-work notes"""
        notes = []
        it, why = self.arms.item(spec, lv, root, self.wrapper_for(lv, root, spec), notes)
        e = self.arms.last
        if it is None or e is None:
            return it, why
        s, ch = e.get("summary") or {}, e["choice"]
        lines = [f"template {ch.get('template')}: {ch.get('why')}"]
        for k in ("caliber", "fit", "sound", "stack", "size", "placed"):
            if s.get(k):
                lines.append(f"{k}: {s[k]}")
        lines += ["bound " + b for b in s.get("bound", [])]
        lines += ["motion: " + b for b in s.get("motion", [])]
        lines += ["not bound: " + b for b in s.get("unbound", [])]
        lines += ["dropped: " + b for b in s.get("dropped", [])]
        lines += ["sounds: " + b for b in s.get("sounds", [])]
        lines += notes
        lines += ["check in the game: " + b for b in s.get("check", [])]
        it["_notes"] = lines
        return it, None

    def item(self, lv, root, spec):
        """(item dict, None) or (None, why)"""
        d = self.recipe.defaults
        notes = []

        def note(t):
            notes.append(t)

        if self.arms_kind(lv, root, spec):
            return self.arms_item(lv, root, spec)
        tier, info = modscan.classify_prefab(lv, root)
        if tier in modscan.ARMS and spec.get("kind", "auto") not in ("prop", "attachment"):
            return None, f"it is a {tier}, and the recipe asks for a {spec.get('kind')}"
        if tier == "none" and spec.get("kind", "auto") == "auto":
            if spec.get("_quiet"):
                return None, "not an item"
            tier = "prop"
            note("its prefab has no first-game item component: it is converted as a plain prop")
        att = lv.script_with(root, "Sensor", "AttachmentInterface", "Type")
        phys = lv.script_with(root, "ObjectWrapper") or att
        wrapper = None
        if phys is not None:
            wo = lv.res(phys[2].get("ObjectWrapper"), phys[1].assets_file)
            wrapper = lv.fields(wo) if wo is not None else None
        chosen = spec.get("_wrapper")
        if chosen and chosen.get("ItemID") != (wrapper or {}).get("ItemID"):
            if wrapper and wrapper.get("ItemID"):
                note(f"its prefab names the item {wrapper.get('ItemID')} as itself (ObjectWrapper). "
                     f"It is converted as {chosen.get('ItemID')}, the item the first game's spawner listed it as")
            wrapper = chosen
        prefab = lv.gos[root]["m_Name"]
        want = spec.get("kind", "auto")
        kind = "attachment" if (att is not None and want in ("auto", "attachment")) else ("prop" if want != "attachment" else "attachment")
        mount_name, mount_id = (None, None)
        if att is not None:
            mount_name, mount_id = tables.mount_for(att[2].get("Type"))
        mounts = (spec.get("attachment") or {}).get("mounts") or d.get("mounts")
        if kind == "attachment" and not mounts and not mount_id:
            if want == "attachment":
                return None, f"its mount type {mount_name} has no counterpart in the game. Give attachment.mounts in the recipe"
            kind = "prop"
            note(f"its first-game mount type {mount_name} has no counterpart in the game: it is converted as a prop")
        if kind == "attachment" and att is None:
            return None, "it is not a first-game attachment"
        # ---- nodes
        iface = lv.go_of(att[2]["AttachmentInterface"]) if att is not None else None
        sensor = lv.go_of(att[2]["Sensor"]) if att is not None else None
        names, nodes, node_of = set(), [], {}

        def unique(n):
            base = safe_file_name(n, "Node") if not n else n
            u, k = base, 2
            while u in names:
                u, k = f"{base}_{k}", k + 1
            names.add(u)
            return u

        # a first-game light attachment (LaserLightAttachment and its kin): its Light and the LightParts object the
        # light switches (beam cone, lens glow) are switched off in the prefab. They come with a toggle "Light".
        lamp = self.lamp(lv, iface)
        parts_set = set(lv.walk(lamp["parts"])) if lamp and lamp.get("parts") is not None else set()

        def live(g):
            for a in lv.ancestors(g):
                if not lv.gos[a].get("m_IsActive", 1) and a not in parts_set:
                    return False
                if a == root:
                    break
            return True

        render_bounds = []
        toggles = []
        for g in lv.walk(root):
            if not live(g):
                continue
            nm = unique(lv.gos[g]["m_Name"])
            node_of[g] = nm
            if g == root:
                nd = {"name": nm, "parent": None}
            else:
                parent = lv.go_of_tr(lv.parent_tr(lv.go2tr[g]))
                p, q, s = _pose(lv.local(lv.go2tr[g]))
                nd = {"name": nm, "parent": node_of.get(parent)}
                if not _ident(p, q, s):
                    nd.update(pos=p, rot=q, scale=s)
                if any(abs(x) < 1e-9 for x in s):
                    nd["scale"] = [x if abs(x) >= 1e-9 else 1e-6 for x in s]
                    note(f"node {nm}: a scale of 0 is drawn at a tiny scale")
            self.node_mesh(lv, g, nd, note, render_bounds if g not in parts_set else None, root)
            if "mesh" not in nd and "primitive" not in nd:
                self.node_sprite(lv, g, nd, note)
            lc = lv.component(g, "Light")
            if lc is not None:
                lt = self.light(lv, lc, lamp if lamp and g == lamp.get("light") else None, note, nm)
                if lt:
                    nd["light"] = lt
            if lamp and (g == lamp.get("parts") or (g == lamp.get("light") and lamp.get("light") not in parts_set)):
                nd["showWhen"] = "Light"
                if not toggles:
                    toggles.append({"name": "Light", "button": "secondary", "on": False, "whileAttached": True,
                                    "soundOn": None, "soundOff": None})
            cols = [] if g in parts_set else self.node_colliders(lv, g, nd["name"], spec, note, mount_trigger=(g == sensor))
            if cols:
                nd["colliders"] = cols
            if g == sensor and kind == "attachment" and any(c["shape"] == "box" for c in cols):
                nd["role"] = "mountTrigger"
            nodes.append(nd)
        if kind == "attachment" and sensor is not None and sensor not in node_of:
            note("its attach sensor is switched off in the prefab: the game makes a mount trigger around its colliders")
        dlls = []
        op = next((x for x in self.opened.values() if any(lv.sf in s.files.values() for s in x.sources)), None)
        if op is not None and op.scan is not None:
            dlls = op.scan.dlls
        script_lines, script_recs = SC.notes_for(lv, root, node_of, dlls)
        for t in script_lines:
            note(t)
        for t in SC.scene_notes(lv, root, node_of):
            note(t)
        for g in lv.walk(root):
            if g not in node_of:
                continue
            for c, mb in lv.scripts(g):
                asm = lv.script_info(mb)[0]
                if asm not in modscan.GAME_ASSEMBLIES:
                    continue
                elif c.endswith("AttachmentMount"):
                    note(f"node {node_of[g]}: its mount for other attachments is not converted: add a TubeKit Mount to it")
            if lv.component(g, "SkinnedMeshRenderer") is not None:
                note(f"node {node_of[g]}: its skinned mesh is not in format 1")
            if lv.component(g, "ParticleSystem") is not None:
                note(f"node {node_of[g]}: its particle effect is not converted")
        if iface is not None:
            ic = [c for c, _ in lv.scripts(iface)]
            if lamp:
                note(f"its light switches with the secondary button (B or Y). The first game's light settings, focus "
                     f"bezel, and switch clicks are not converted: the light uses its first setting that is on")
            elif self.has_laser(lv, iface):
                note("its laser is not converted: add a TubeKit Laser to the part it shines from")
            elif ic and ic[0] not in ("FVRFireArmAttachmentInterface",):
                note(f"its attachment interface {ic[0]} is not converted: for a sight, add a TubeKit Reflex Sight or a TubeKit Scope "
                     f"to its lens, and for a laser, a TubeKit Laser to the part it shines from")
        rb = lv.component(root, "Rigidbody")
        rbt = lv.tt(rb) if rb is not None else {}
        ident = spec.get("id") or I.item_id((wrapper or {}).get("ItemID") or prefab)
        sp_entry = self.spawner.get((wrapper or {}).get("ItemID")) or {}
        # the name the first game's spawner showed, else the item definition's
        name = spec.get("name") or sp_entry.get("name") or (wrapper or {}).get("DisplayName") or prefab
        if sp_entry and sp_entry.get("listed") is False:
            beside = [k for k, v in self.spawner.items() if (wrapper or {}).get("ItemID") in (v.get("secondaries") or [])]
            note("the first game's spawner listed it only beside " + (", ".join(beside) if beside else "another item")
                 + ". The VendO lists it in its folder too")
        it = {"id": I.item_id(ident), "kind": kind, "name": name,
              "mass": round(float(spec.get("mass", rbt.get("m_Mass", 1.0) or 1.0)), 5),
              "recoilMass": None,
              "drag": round(float(spec.get("drag", rbt.get("m_Drag", 0.0))), 5),
              "angularDrag": round(float(spec.get("angularDrag", rbt.get("m_AngularDrag", 0.05))), 5),
              "gravity": bool(rbt.get("m_UseGravity", 1)) if rbt else True,
              "kinematic": False, "nodes": nodes}
        if toggles:
            it["toggles"] = toggles
        if it["mass"] <= 0:
            it["mass"] = 1.0
            note("its rigid body has no mass: 1 kg is used")
        if spec.get("contentId"):
            it["contentId"] = spec["contentId"]
        it["_first"] = (wrapper or {}).get("ItemID")
        # ---- attachment
        if kind == "attachment":
            ap = unique("AttachPoint")
            nodes.append({"name": ap, "parent": node_of[root], "role": "attachPoint"})
            a = dict(spec.get("attachment") or {})
            ic = [c for c, _ in lv.scripts(iface)] if iface is not None else []
            akind = a.get("kind") or tables.attachment_kind(ic[0] if ic else None)
            fp = None
            if render_bounds:
                fp = [round(min(b[2] for b in render_bounds), 5), round(max(b[5] for b in render_bounds), 5)]
            it["attachment"] = {"kind": akind, "mounts": mounts or [mount_id],
                                "railFootprint": fp, "allowDirectGrab": a.get("allowDirectGrab", True),
                                "railSoundsFrom": a.get("railSoundsFrom", d.get("railSoundsFrom"))}
            if not it["attachment"]["railSoundsFrom"]:
                note("no game item is named for rail clicks (attachment.railSoundsFrom): it clicks silently")
            if att[2].get("IsBiDirectional"):
                note("the first game let it mount both ways round: the game mounts it one way")
        # ---- grab
        g = spec.get("grab", d.get("grab", {}))
        grab = {"distance": True, "twoHanded": False, "points": []}
        if g is not None:
            for k in ("distance", "twoHanded", "distanceWhileKinematic", "volume", "pullToPalm"):
                if k in g:
                    grab[k] = g[k]
            copy = g.get("copyFrom")
            po = lv.go_of((att or phys)[2].get("PoseOverride")) if (att or phys) else None
            if copy:
                pt = {"name": "Grip", "node": node_of[root], "copyFrom": copy, "copyPoint": g.get("copyPoint")}
                if po is not None:
                    p, q, _ = _pose(lv.relative(po, root))
                    pt.update(pos=p, rot=q)
                    note("its grab point sits at the first game's hold (PoseOverride). Check the hand in the game")
                else:
                    note("it has no first-game hold point: the grab point sits at the item's origin")
                grab["points"].append(pt)
            else:
                note("no game item is named to copy the hold from (grab.copyFrom): the hand holds it where it takes it")
        it["grab"] = grab
        # ---- sounds
        if spec.get("sounds", True) is not False:
            snd = {}
            src_fields = (att or phys)[2] if (att or phys) else {}
            for event, field in (("attach", "AudClipAttach"), ("detach", "AudClipDettach")):
                sid = self.sound(lv, (att or phys)[1] if (att or phys) else None, src_fields.get(field), note)
                if sid:
                    snd[event] = sid
            if snd:
                it["sounds"] = snd
        # ---- VendO
        v = spec.get("vendo", d.get("vendo", {}))
        if v is not None:
            vt, folders = tables.vendo_for((wrapper or {}).get("Category", 5 if kind == "attachment" else 31),
                                           it.get("attachment", {}).get("kind"))
            sp = self.spawner.get((wrapper or {}).get("ItemID"))
            from_table = tables.folders_for_spawner(sp)
            if from_table:
                folders = from_table
            if sp and sp.get("secondaries"):
                it["_related"] = list(sp["secondaries"])
            dv = dict(d.get("vendo") or {})
            dv.update(v)
            it["vendo"] = {"name": dv.get("name", name), "type": dv.get("type", "attachment" if kind == "attachment" else vt),
                           "folders": dv.get("folders", folders), "description": dv.get("description", ""),
                           "icon": dv.get("icon")}
        else:
            it["vendo"] = None
        it["_notes"] = notes
        if script_recs:
            it["_scripts"] = script_recs
        return it, None

    def node_mesh(self, lv, g, nd, note, render_bounds, root, md=None):
        """the node's mesh and materials from the object's renderer. md: a mesh drawn in place of the object's own,
        with as many submeshes"""
        mr, mf = lv.component(g, "MeshRenderer"), lv.component(g, "MeshFilter")
        if mr is None or mf is None:
            return
        t = lv.tt(mr)
        if not t.get("m_Enabled", 1):
            return
        mpp = lv.tt(mf)["m_Mesh"]
        mo = lv.res(mpp)
        if mo is None:
            prim = BUILTIN_MESHES.get(mpp.get("m_PathID")) if mpp.get("m_FileID") else None
            if prim in PRIMITIVES:
                mlist = t.get("m_Materials") or []
                m = lv.res(mlist[0]) if mlist else None
                nd["primitive"] = PRIMITIVES[prim]
                nd["materials"] = [self.material(lv, m, note)]
                nd["castShadows"] = bool(t.get("m_CastShadows", 1)) and self.is_opaque(nd["materials"][0])
                if len(mlist) > 1:
                    note(f"node {nd['name']}: Unity's built-in {prim} takes one material. The others are left out")
            elif prim:
                note(f"node {nd['name']}: Unity's built-in {prim} mesh has no counterpart in format 1")
            elif mpp.get("m_PathID"):
                note(f"node {nd['name']}: its mesh is in a file that was not opened")
            return
        if md is None:
            md = MS.extract(self.mcache, mo, want_colors=True, want_uv1=True)
        if not md.vcount:
            return
        if not md.nrm:
            MS.fix_normals(md)
        mid = self.writer.add_mesh(md)
        nsub = len(md.subs)
        mats = []
        for k in range(nsub):
            mlist = t.get("m_Materials") or []
            mpp2 = mlist[min(k, len(mlist) - 1)] if mlist else None
            m = lv.res(mpp2) if mpp2 else None
            mats.append(self.material(lv, m, note))
        if len(t.get("m_Materials") or []) > nsub:
            note(f"node {nd['name']}: more materials than submeshes. The extra ones are left out")
        nd["mesh"] = mid
        nd["materials"] = mats
        nd["castShadows"] = bool(t.get("m_CastShadows", 1)) and all(self.is_opaque(mm) for mm in mats)
        if render_bounds is None:
            return
        e = self.writer.meshes.index[mid]
        b = e["bounds"]
        m = lv.relative(g, root)
        pts = [umath.point(m, (x, y, z)) for x in (b[0], b[3]) for y in (b[1], b[4]) for z in (b[2], b[5])]
        blends = {x["id"]: x.get("blend", "opaque") for x in self.writer.materials}
        if all(blends.get(mm, "opaque") == "opaque" for mm in mats):
            render_bounds.append(MS.bounds(pts))

    def node_sprite(self, lv, g, nd, note):
        """a sprite (Unity's SpriteRenderer: a picture such as a manual's page or a sign) as a flat, two-sided quad of
        the sprite's size, with the sprite's picture on an opaque material, or a transparent one when it has alpha"""
        sr = lv.component(g, "SpriteRenderer")
        if sr is None:
            return
        t = lv.tt(sr)
        if not t.get("m_Enabled", 1):
            return
        sp = lv.res(t.get("m_Sprite"), sr.assets_file)
        if sp is None:
            note(f"node {nd['name']}: its sprite is in a file that was not opened")
            return
        s = lv.tt(sp)
        rd = s.get("m_RD") or {}
        tex = lv.res(rd.get("texture"), sp.assets_file)
        if tex is None:
            note(f"node {nd['name']}: its sprite's picture is in a file that was not opened")
            return
        if (rd.get("settingsRaw", 0) >> 2) & 0xF:
            note(f"node {nd['name']}: its sprite is turned or flipped inside a sprite atlas, which is not converted")
            return
        tt = lv.tt(tex)
        tw, th = float(tt.get("m_Width") or 0), float(tt.get("m_Height") or 0)
        r = rd.get("textureRect") or s.get("m_Rect") or {}
        ppu = float(s.get("m_PixelsToUnits") or 100.0)
        w, h = float(r.get("width") or 0), float(r.get("height") or 0)
        if tw <= 0 or th <= 0 or w <= 0 or h <= 0 or ppu <= 0:
            note(f"node {nd['name']}: its sprite has no size and is left out")
            return
        piv = s.get("m_Pivot") or {"x": 0.5, "y": 0.5}
        x0, y0 = -piv["x"] * w / ppu, -piv["y"] * h / ppu
        x1, y1 = x0 + w / ppu, y0 + h / ppu
        u0, v0 = float(r.get("x") or 0) / tw, float(r.get("y") or 0) / th
        u1, v1 = u0 + w / tw, v0 + h / th
        if t.get("m_FlipX"):
            u0, u1 = u1, u0
        if t.get("m_FlipY"):
            v0, v1 = v1, v0
        md = MS.MeshData()
        md.name = s.get("m_Name") or "Sprite"
        md.pos = [(x0, y0, 0.0), (x1, y0, 0.0), (x1, y1, 0.0), (x0, y1, 0.0)]
        md.nrm = [(0.0, 0.0, -1.0)] * 4            # Unity draws a sprite facing -z, toward a camera that looks down +z
        md.uv0 = [(u0, v0), (u1, v0), (u1, v1), (u0, v1)]
        md.subs = [[0, 2, 1, 0, 3, 2]]
        tid = self.writer.textures.add(tex, False)
        c = t.get("m_Color") or {}
        color = [round(float(c.get(k, 1.0)), 5) for k in ("r", "g", "b", "a")]
        alpha = False
        if tt.get("m_TextureFormat") not in (T.DXT1, T.RGB24):
            try:
                alpha = T.level0_image(tex.read()).convert("RGBA").getextrema()[3][0] < 250
            except Exception:  # noqa: BLE001  (a picture it cannot decode stays opaque)
                alpha = False
        key = ("sprite",) + lv.key(sp) + tuple(color)
        mid = self.writer.add_material({"id": s.get("m_Name") or "Sprite", "base": tid, "normal": None, "packed": None,
                                        "emissionMap": None, "color": color, "normalScale": 1.0, "roughness": 1.0,
                                        "metal": 0.0, "emission": [0, 0, 0], "cutout": 0.0, "twoSided": True,
                                        "blend": "transparent" if alpha or color[3] < 1 else "opaque",
                                        "tiling": [1.0, 1.0], "offset": [0.0, 0.0]}, key=key)
        nd["mesh"] = self.writer.add_mesh(md)
        nd["materials"] = [mid]
        nd["castShadows"] = False
        note(f"node {nd['name']}: its sprite {md.name} is drawn as a flat picture on both sides, lit like the item. "
             "Check that it reads well in the game")

    def is_opaque(self, mat_id):
        return next((x.get("blend", "opaque") for x in self.writer.materials if x["id"] == mat_id), "opaque") == "opaque"

    @staticmethod
    def lamp(lv, iface):
        """{light, parts, setting} of a first-game light attachment's interface, or None"""
        if iface is None:
            return None
        for c, mb in lv.scripts(iface):
            f = lv.fields(mb)
            if not f or "Light" not in f or "LightParts" not in f:
                continue
            lg, pg = lv.go_of(f["Light"]), lv.go_of(f["LightParts"])
            if lg is None or lv.component(lg, "Light") is None:
                return None
            if f.get("LL", {}).get("m_PathID"):
                return None                       # a laser: not a plain light
            on = [x for x in f.get("Settings") or [] if x.get("LightMode") == 1]
            return {"light": lg, "parts": pg, "setting": on[0] if on else None, "class": c}
        return None

    @staticmethod
    def has_laser(lv, iface):
        """a first-game light attachment's interface that names a laser (its LL field). The laser's own fields are not
        read, so it is named in a note and not converted"""
        for _, mb in lv.scripts(iface):
            f = lv.fields(mb)
            if f and (f.get("LL") or {}).get("m_PathID"):
                return True
        return False

    def light(self, lv, lc, lamp, note, name):
        """a node's light record from Unity's Light (and the first game's first setting that is on, for a lamp)"""
        t = lv.tt(lc)
        if not t.get("m_Enabled", 1):
            return None
        ty = {0: "spot", 2: "point"}.get(t.get("m_Type"))
        if ty is None:
            note(f"node {name}: its {['spot', 'directional', 'point', 'area'][min(3, t.get('m_Type', 3))]} light has no counterpart and is left out")
            return None
        c = t["m_Color"]
        rec = {"type": ty, "color": [round(c["r"], 4), round(c["g"], 4), round(c["b"], 4)],
               "intensity": round(t["m_Intensity"], 4), "range": round(max(1e-3, t["m_Range"]), 4)}
        st = (lamp or {}).get("setting")
        if st:
            rec["intensity"] = round(st["LightIntensityRange"]["x"], 4)
            rec["range"] = round(max(1e-3, st.get("LightRange", rec["range"])), 4)
        if ty == "spot":
            angle = st["LightAngleRange"]["x"] if st else t["m_SpotAngle"]
            rec["spotAngle"] = round(min(179.0, max(0.01, angle)), 4)
            prof = cookie_profile(lv, t)
            if prof:
                rec["innerAngle"] = round(inner_angle(rec["spotAngle"], prof), 4)
                note(f"node {name}: the first game shaped this light with a cookie. Its inner angle is fitted to it")
        rec["shadows"] = False
        if t.get("m_Shadows", {}).get("m_Type"):
            note(f"node {name}: the first game's light cast shadows. The game's lights from items do not")
        return rec

    def material(self, lv, m, note):
        if m is None:
            return self.writer.add_material({"id": "Missing", "color": [0.6, 0.6, 0.6, 1]}, key="__missing__")
        key = lv.key(m)
        if key in self.writer.mat_ids:
            return self.writer.mat_ids[key]
        rec, notes = item_material(lv, m, self.writer.textures, lv.tt(m)["m_Name"])
        for t in notes:
            note(t)
        if rec is None:
            rec = {"id": lv.tt(m)["m_Name"], "color": [0.6, 0.6, 0.6, 1]}
        return self.writer.add_material(rec, key=key)

    def node_colliders(self, lv, g, name, spec, note, mount_trigger=False):
        out = []
        surface = self.surface(lv, g, spec)
        for c in lv.components(g):
            tn = c.type.name
            if tn not in ("BoxCollider", "SphereCollider", "CapsuleCollider", "MeshCollider"):
                continue
            ct = lv.tt(c)
            if not ct.get("m_Enabled", 1):
                continue
            if ct.get("m_IsTrigger") and not (mount_trigger and tn == "BoxCollider"):
                continue
            center = r5([ct["m_Center"][k] for k in "xyz"]) if "m_Center" in ct else [0, 0, 0]
            if tn == "BoxCollider":
                size = [abs(round(ct["m_Size"][k], 5)) for k in "xyz"]
                if any(s <= 0 for s in size):
                    note(f"node {name}: a box collider with no size is left out")
                    continue
                e = {"shape": "box", "center": center, "size": size}
            elif tn == "SphereCollider":
                e = {"shape": "sphere", "center": center, "radius": round(max(1e-5, ct["m_Radius"]), 5)}
            elif tn == "CapsuleCollider":
                e = {"shape": "capsule", "center": center, "radius": round(max(1e-5, ct["m_Radius"]), 5),
                     "height": round(max(0.0, ct["m_Height"]), 5), "axis": int(ct.get("m_Direction", 1))}
            else:
                mo = lv.res(ct.get("m_Mesh"))
                if mo is None:
                    note(f"node {name}: its mesh collider's mesh is not in the opened files and is left out")
                    continue
                md = MS.extract(self.mcache, mo)
                if not md.vcount:
                    continue
                if not ct.get("m_Convex"):
                    note(f"node {name}: its mesh collider was not convex. It is made convex, as a moving item needs")
                e = {"shape": "convexMesh", "mesh": self.writer.add_mesh(md, collision=True)}
            if not mount_trigger:
                e["surface"] = surface
            out.append(e)
        return out

    def surface(self, lv, g, spec):
        s = spec.get("surface") or None
        if s:
            return s
        for a in lv.ancestors(g):
            pm = self.pmat(lv, a)
            if pm:
                found = tables.surface_for(pm)
                if found:
                    return found
        return self.recipe.defaults.get("surface", tables.DEFAULT_SURFACE)

    @staticmethod
    def pmat(lv, g):
        """the first game's PMat on an object: (definition name, mat def name) or None"""
        mb = lv.script(g, "PMat")
        if mb is None:
            return None
        rest = lv.mb_fields(mb)
        names = []
        for off in (0, 12):
            if off + 12 > len(rest):
                names.append(None)
                continue
            fid, pid = struct.unpack_from("<iq", rest, off)
            o = None
            if pid:
                f = lv.file_of(mb.assets_file, fid)
                o = f.objects.get(pid) if f else None
            names.append(lv.mb_name(o) if o is not None and o.type.name == "MonoBehaviour" else None)
        return tuple(names)

    def sound(self, lv, mb, ev, note):
        """the first clip of an AudioEvent written as a WAV: its sound id, or None"""
        if mb is None or not ev or not ev.get("Clips"):
            return None
        pp = ev["Clips"][0]
        o = lv.res(pp, mb.assets_file)
        if o is None or o.type.name != "AudioClip":
            return None
        key = lv.key(o)
        if key in self.writer.sound_ids:
            return self.writer.sound_ids[key]
        try:
            clip = o.read()
            wav, info = A.clip_to_wav(clip)
        except Exception as e:
            note(f"the sound {getattr(o.read(), 'm_Name', '?')} could not be decoded ({e}). It stays silent")
            return None
        if len(wav) > A.LONG_WAV_BYTES:
            note(f"the sound {info['name']} is {info['seconds']:.0f} s long: {len(wav) >> 20} MB as a WAV file, held whole "
                 "in memory while the item is in a scene. Shorten it if you can")
        return self.writer.add_sound(A.safe_name(info["name"]), wav, key=key)


def prepare_out(out, force=False):
    """makes out ready to write: an empty or earlier output of this tool is cleared of the tool's own files. Returns
    None, or the reason it cannot be used."""
    if os.path.isfile(out):
        return f"{out} is a file, not a folder"
    if not os.path.isdir(out):
        os.makedirs(out, exist_ok=True)
        return None
    names = os.listdir(out)
    if not names:
        return None
    ours = any(n in names for n in (origin.MARKER, "items.json", "manifest.json"))
    if not ours and not force:
        return (f"{out} holds other files. Give an empty folder, or an earlier output of this tool, or add --force to "
                "write into it anyway")
    for n in OWN_OUTPUTS + ("convert_log.txt",):
        p = os.path.join(out, n)
        if os.path.isfile(p) and n != "convert_log.txt":
            os.remove(p)
    for d, ext in (("tex", ".f45t"), ("sfx", ".wav"), ("sounds", ".wav")):
        dd = os.path.join(out, d)
        if os.path.isdir(dd):
            for f in os.listdir(dd):
                if f.endswith((ext, ".tmp")):
                    os.remove(os.path.join(dd, f))
    return None
