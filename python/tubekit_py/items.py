"""The item package: writing one (items.json with meshes.bin, tex\\, and sfx\\) and checking one. A package with a
round, a magazine, or a gun made from a template is written as format 2 (docs\\ITEM_PACKAGE.md), with the package's
own calibers and magazine fits in "definitions"; any other as format 1.

The check here follows the field table of section 12. It reports a mistake the way the C# reader does: a top-level,
material, mesh, or sound mistake makes the package unavailable, an item mistake skips that item. When the reference
validator of the Items module is present (tubekit_py.itempkg, or tests\\items\\itempkg.py in a repository), the
converter runs it too."""
import json
import math
import os
import re
import struct

from . import PRODUCER
from .cache import MeshStore, OutputFolder, TextureStore, safe_file_name
from .unity import meshes as MS

FORMAT = "tubekit.items"
VERSION = 1
KINDS = ("prop", "attachment")
RESERVED_KINDS = ("round", "magazine", "firearm_from_template")   # format 1 reserves them. Format 2 makes them
TEMPLATE_KINDS = RESERVED_KINDS
ROLES = ("attachPoint", "mountTrigger", "muzzle", "magazine", "ejection")
SHAPES = ("box", "sphere", "capsule", "convexMesh")
BLENDS = ("opaque", "transparent", "additive")
ATTACHMENT_KINDS = ("laserlight", "optic", "grip", "muzzle", "other")
VENDO_TYPES = ("firearm", "magazine", "round", "attachment", "explosive", "melee", "tool", "misc")
SOUND_EVENTS = ("attach", "detach", "impact")
PRIMITIVES = ("sphere", "cube", "cylinder", "quad", "capsule")
LIGHT_TYPES = ("spot", "point")


# ------------------------------------------------------------------------------------------------ numbers as people write them
# The bounds of a plain decimal, as JsonOut.Float in the Unity package: from 1e-7 up to 1e15 in size a number is written
# without an exponent; past them the plain form would run to 8 or more zeros, so the exponent stays.
PLAIN_FROM, PLAIN_BELOW = 1e-7, 1e15


def _f32(x):
    return struct.unpack("<f", struct.pack("<f", x))[0]


def _plain(s, value):
    """a number's digits as a plain decimal when it has an exponent and is within the bounds"""
    e = max(s.find("e"), s.find("E"))
    a = abs(value)
    if e < 0 or a < PLAIN_FROM or a >= PLAIN_BELOW:
        return s.replace("e", "E")
    mant, exp = s[:e], int(s[e + 1:])
    neg = mant.startswith("-")
    if neg:
        mant = mant[1:]
    dot = mant.find(".")
    raw = mant if dot < 0 else mant[:dot] + mant[dot + 1:]
    digits = raw.lstrip("0")
    int_len = (len(mant) if dot < 0 else dot) - (len(raw) - len(digits)) + exp
    if int_len <= 0:
        r = "0." + "0" * -int_len + digits
    elif int_len >= len(digits):
        r = digits + "0" * (int_len - len(digits))
    else:
        r = digits[:int_len] + "." + digits[int_len:]
    if "." in r:
        r = r.rstrip("0").rstrip(".")
    return ("-" if neg else "") + r


def number(x):
    """
    A float as items.json holds it, the same text the Unity package's JsonOut.Float writes: the shortest digits that the
    reader (a double parse, then a cast to float) reads back as the same float, written as people write numbers (80,
    1500, 0.025, 0.19999996, never 8E+01 or 80.0). An int is written as it is.
    """
    if isinstance(x, bool) or isinstance(x, int):
        return str(x)
    x = float(x)
    if math.isnan(x):
        return '"NaN"'
    if math.isinf(x):
        return '"Infinity"' if x > 0 else '"-Infinity"'
    if x == 0:
        return "0"
    f = _f32(x)
    if math.isinf(f):
        return _plain(repr(x), x)
    for p in range(1, 10):
        s = format(f, ".%dg" % p)
        if _f32(float(s)) == f:
            return _plain(s, f)
    return _plain(repr(f), f)


def dumps_package(doc, indent=1):
    """items.json's text: json.dumps with every float written by number()"""
    marks = []

    def walk(v):
        if isinstance(v, float):
            marks.append(number(v))
            return "\x01TKNUM%d\x01" % (len(marks) - 1)
        if isinstance(v, dict):
            return {k: walk(w) for k, w in v.items()}
        if isinstance(v, (list, tuple)):
            return [walk(w) for w in v]
        return v

    text = json.dumps(walk(doc), indent=indent, ensure_ascii=False)
    return re.sub(r'"\\u0001TKNUM(\d+)\\u0001"', lambda m: marks[int(m.group(1))], text)
BUTTONS = ("secondary", "primary", "trigger")
ID_RE = re.compile(r"^[A-Za-z0-9_]+$")


def item_id(text):
    """letters, digits, and underscores, from any name"""
    return re.sub(r"[^A-Za-z0-9_]", "_", text or "").strip("_") or "Item"


class PackageWriter:
    """collects materials, meshes, sounds, and items, then writes the package. Material records hold TextureStore ids
    in base, normal, packed, and emissionMap until write() names their files."""

    def __init__(self, out, source="", producer=PRODUCER):
        self.out = out if isinstance(out, OutputFolder) else OutputFolder(out)
        self.source, self.producer = source, producer
        self.textures, self.meshes = TextureStore(), MeshStore()
        self.materials, self.mat_ids = [], {}
        self.sounds, self.sound_ids = [], {}
        self.items = []
        self.definitions = []

    def add_material(self, rec, key=None):
        """the material's id (made unique); key lets the same source material be added once"""
        if key is not None and key in self.mat_ids:
            return self.mat_ids[key]
        base = safe_file_name(str(rec.get("id") or "Material"), "Material")
        mid, k = base, 2
        taken = {m["id"] for m in self.materials}
        while mid in taken:
            mid, k = f"{base}_{k}", k + 1
        rec = dict(rec, id=mid)
        self.materials.append(rec)
        if key is not None:
            self.mat_ids[key] = mid
        return mid

    def add_mesh(self, md, collision=False):
        return self.meshes.add(md, collision=collision, keep_uv1=True, keep_colors=True)

    def add_sound(self, name, wav, key=None):
        if key is not None and key in self.sound_ids:
            return self.sound_ids[key]
        base = safe_file_name(name, "sound")
        sid, k = base, 2
        taken = {s["id"] for s in self.sounds}
        while sid in taken:
            sid, k = f"{base}_{k}", k + 1
        f = self.out.write_bytes(f"sfx/{sid}.wav", wav)
        self.sounds.append({"id": sid, "file": f})
        if key is not None:
            self.sound_ids[key] = sid
        return sid

    def add_item(self, item):
        self.items.append(item)

    def doc(self, tex_files):
        mats = []
        for m in self.materials:
            m = dict(m)
            for k in ("base", "normal", "packed", "emissionMap"):
                v = m.get(k)
                m[k] = tex_files.get(v) if isinstance(v, int) and v >= 0 else (v if isinstance(v, str) else None)
            mats.append(m)
        meshes = [{k: e[k] for k in ("id", "name", "off", "len", "v", "i", "flags", "sub", "bounds")} for e in self.meshes.index]
        two = bool(self.definitions) or any(it.get("kind") in TEMPLATE_KINDS for it in self.items)
        # format 4: a magazine's top steps, a gun's rails of its own, or its well entry point
        four = any(((it.get("magazine") or {}).get("stack") or {}).get("topSteps") or (it.get("firearm") or {}).get("rails")
                   or ((it.get("firearm") or {}).get("points") or {}).get("wellEntry") for it in self.items)
        # format 6: a laser, sight, scope, or mount on a node, or a mount type of the package's own (which needs reader 6)
        own_mounts = any(x.get("kind") == "mountType" for x in self.definitions)
        six = own_mounts or any(any(n.get(k) is not None for k in ("laser", "reflex", "scope", "mount")) for it in self.items
                                for n in it.get("nodes") or [])
        # format 8: a bound part's own motion
        eight = any(p.get("motion") for it in self.items for p in (it.get("firearm") or {}).get("parts") or [])
        d = {"format": FORMAT, "version": 8 if eight else 6 if six else 4 if four else 2 if two else VERSION,
             "minReader": 6 if own_mounts else 2 if self.definitions else 1,
             "producer": self.producer, "source": self.source}
        if self.definitions:
            d["definitions"] = self.definitions
        d.update(materials=mats, meshes=meshes, sounds=self.sounds, items=self.items)
        return d

    def write(self, log=None, trace=None):
        """writes textures (only those a material uses), meshes.bin, and items.json; returns the document"""
        used = [m.get(k) for m in self.materials for k in ("base", "normal", "packed", "emissionMap") if isinstance(m.get(k), int)]
        remap = self.textures.prune(used, log)
        for m in self.materials:
            for k in ("base", "normal", "packed", "emissionMap"):
                if isinstance(m.get(k), int):
                    m[k] = remap.get(m[k]) if m[k] >= 0 else None
        recs = self.textures.write_all(self.out, "tex/", named=True, log=log, trace=trace)
        tex_files = {r["id"]: r["file"] for r in recs}
        self.meshes.flush(self.out, "meshes.bin")
        d = self.doc(tex_files)
        self.out.write_bytes("items.json", dumps_package(d).encode("utf-8"))
        return d


# ----------------------------------------------------------------------------- the check
class _Bad(Exception):
    pass


def _num(v):
    return isinstance(v, (int, float)) and not isinstance(v, bool) and math.isfinite(v)


def _vec(v, n):
    return isinstance(v, list) and len(v) == n and all(_num(x) for x in v)


def _path_ok(p, ext):
    return (isinstance(p, str) and p.lower().endswith(ext) and "\\" not in p and not p.startswith("/")
            and ":" not in p and ".." not in p.split("/"))


def _no_duplicate_keys(pairs):
    d = {}
    for k, v in pairs:
        if k in d:
            raise ValueError(f"the key {k} is in one object twice")
        d[k] = v
    return d


def load(path):
    """items.json as a dict; raises ValueError for JSON that is not valid or has a key twice"""
    with open(path, encoding="utf-8") as f:
        return json.load(f, object_pairs_hook=_no_duplicate_keys)


def check_doc(doc, folder=None):
    """(package problems, {item id or items[N]: reason}) by the rules of format 1. folder, when given, also checks
    files: their presence, meshes.bin ranges, and each blob against its layout."""
    P, skipped = [], {}

    def bad(path, msg):
        P.append(f"items.json: {path}: {msg}")

    if not isinstance(doc, dict):
        return ["items.json: the file is not an object."], {}
    if isinstance(doc.get("version"), int) and not isinstance(doc.get("version"), bool) and doc["version"] >= 2:
        return _check_v2(doc, folder)
    if doc.get("format") != FORMAT:
        bad("format", f'must be "{FORMAT}".')
    v = doc.get("version")
    if not isinstance(v, int) or isinstance(v, bool) or v < 1:
        bad("version", "must be a whole number, 1 or more.")
    mr = doc.get("minReader", 1)
    if mr is None:
        mr = 1
    if not isinstance(mr, int) or isinstance(mr, bool) or mr < 1:
        bad("minReader", "must be a whole number, 1 or more.")
    elif mr > VERSION:
        P.append(f"This package needs a newer TubeKit (item package format {mr}).")
    for k in ("materials", "meshes", "sounds"):
        if doc.get(k) is not None and not isinstance(doc.get(k), list):
            bad(k, "must be a list.")
    if not isinstance(doc.get("items"), list):
        bad("items", "is required and must be a list.")
    if P:
        return P, skipped
    mats, meshes, sounds = doc.get("materials") or [], doc.get("meshes") or [], doc.get("sounds") or []
    bin_size = None
    if folder is not None:
        mb = os.path.join(folder, "meshes.bin")
        bin_size = os.path.getsize(mb) if os.path.isfile(mb) else 0
    mat_ids, mesh_by_id, sound_ids = set(), {}, set()
    for i, m in enumerate(mats):
        w = f"materials[{i}]"
        if not isinstance(m, dict):
            bad(w, "must be an object.")
            continue
        if not isinstance(m.get("id"), str) or not m["id"]:
            bad(w + ".id", "is required text.")
        elif m["id"] in mat_ids:
            bad(w + ".id", f"{m['id']} is used twice.")
        else:
            mat_ids.add(m["id"])
        for k in ("base", "normal", "packed", "emissionMap"):
            p = m.get(k)
            if p is not None and not _path_ok(p, ".f45t"):
                bad(f"{w}.{k}", "must be a path to a .f45t file inside the package, or null.")
            elif p is not None and folder is not None and not os.path.isfile(os.path.join(folder, p)):
                bad(f"{w}.{k}", f"the file {p} is missing.")
        c = m.get("color")
        if c is not None and not ((_vec(c, 3) or _vec(c, 4)) and all(0 <= x <= 1 for x in c)):
            bad(w + ".color", "must be 3 or 4 numbers from 0 to 1.")
        e = m.get("emission")
        if e is not None and not ((_vec(e, 3) or _vec(e, 4)) and all(x >= 0 for x in e)):
            bad(w + ".emission", "must be 3 or 4 numbers, 0 or more.")
        for k in ("roughness", "metal", "cutout"):
            x = m.get(k)
            if x is not None and not (_num(x) and 0 <= x <= 1):
                bad(f"{w}.{k}", "must be a number from 0 to 1.")
        if m.get("normalScale") is not None and not _num(m["normalScale"]):
            bad(w + ".normalScale", "must be a number.")
        if m.get("twoSided") is not None and not isinstance(m["twoSided"], bool):
            bad(w + ".twoSided", "must be true or false.")
        if m.get("blend") is not None and m["blend"] not in BLENDS:
            bad(w + ".blend", "must be opaque, transparent, or additive.")
        for k in ("tiling", "offset"):
            if m.get(k) is not None and not _vec(m[k], 2):
                bad(f"{w}.{k}", "must be 2 numbers.")
    for i, m in enumerate(meshes):
        w = f"meshes[{i}]"
        if not isinstance(m, dict):
            bad(w, "must be an object.")
            continue
        mid = m.get("id")
        if not isinstance(mid, int) or isinstance(mid, bool) or mid < 0:
            bad(w + ".id", "is required, a whole number, 0 or more.")
            continue
        if mid in mesh_by_id:
            bad(w + ".id", f"{mid} is used twice.")
            continue
        ok = True
        for k in ("off", "len", "v", "i", "flags"):
            if not isinstance(m.get(k), int) or isinstance(m.get(k), bool):
                bad(f"{w}.{k}", "is required, a whole number.")
                ok = False
        if not ok:
            continue
        if m["off"] < 0 or m["off"] % 16:
            bad(w + ".off", "must be a multiple of 16.")
        if m["v"] < 1 or m["i"] < 1:
            bad(w + (".v" if m["v"] < 1 else ".i"), "must be 1 or more.")
        if m["flags"] & ~MS.KNOWN_FLAGS:
            bad(w + ".flags", "has a flag format 1 does not know (128 is reserved for skinned meshes).")
        if m["v"] > 65536 and not m["flags"] & MS.F_IDX32:
            bad(w + ".v", "is above 65,536 without 32-bit indices (flag 16).")
        _, need = MS.section_offsets(m["v"], m["flags"], m["i"])
        if m["len"] < need - 2:
            bad(w + ".len", f"is {m['len']}, the layout needs {need}.")
        subs = m.get("sub")
        if not isinstance(subs, list) or not subs:
            bad(w + ".sub", "is required, a list of [first index, index count].")
        else:
            for j, s in enumerate(subs):
                if not (isinstance(s, list) and len(s) == 2 and all(isinstance(x, int) for x in s)):
                    bad(f"{w}.sub[{j}]", "must be [first index, index count].")
                elif s[1] % 3:
                    bad(f"{w}.sub[{j}]", "the index count must be a multiple of 3.")
                elif s[0] < 0 or s[1] < 0 or s[0] + s[1] > m["i"]:
                    bad(f"{w}.sub[{j}]", "is outside the mesh's indices.")
        b = m.get("bounds")
        if not _vec(b, 6) or any(b[k + 3] < b[k] for k in range(3)):
            bad(w + ".bounds", "must be 6 numbers, each max at least its min.")
        if bin_size is not None and m["off"] + m["len"] > bin_size:
            bad(w, "reaches past the end of meshes.bin.")
        elif folder is not None and isinstance(subs, list) and _vec(b, 6):
            with open(os.path.join(folder, "meshes.bin"), "rb") as f:
                f.seek(m["off"])
                blob = f.read(m["len"])
            for msg in MS.check_blob(blob, m["v"], m["flags"], m["i"], [s for s in subs if isinstance(s, list) and len(s) == 2], b):
                bad(w, msg)
        mesh_by_id[mid] = m
    for i, s in enumerate(sounds):
        w = f"sounds[{i}]"
        if not isinstance(s, dict) or not isinstance(s.get("id"), str) or not s["id"]:
            bad(w + ".id", "is required text.")
            continue
        if s["id"] in sound_ids:
            bad(w + ".id", f"{s['id']} is used twice.")
        sound_ids.add(s["id"])
        if not _path_ok(s.get("file"), ".wav"):
            bad(w + ".file", "is required, a path to a .wav file inside the package.")
        elif folder is not None and not os.path.isfile(os.path.join(folder, s["file"])):
            bad(w + ".file", f"the file {s['file']} is missing.")
    if P:
        return P, skipped
    ids = set()
    for n, it in enumerate(doc["items"]):
        key = it.get("id") if isinstance(it, dict) and isinstance(it.get("id"), str) and ID_RE.match(it.get("id")) else f"items[{n}]"
        if key in ids:
            skipped[f"items[{n}]"] = f"id: {key} is used twice."
            continue
        ids.add(key)
        try:
            _check_item(it, mat_ids, mesh_by_id, sound_ids)
        except _Bad as e:
            skipped[key] = str(e)
    return P, skipped


def _check_v2(doc, folder):
    """format 2 is checked by the format's reference validator (tubekit_py.itempkg), which reads it as TubeKit does"""
    try:
        from . import itempkg
    except ImportError:
        return ["items.json: format 2 needs the reference validator (tubekit_py.itempkg), which is missing."], {}
    text = json.dumps(doc)

    def size(rel):
        p = os.path.join(folder, rel.replace("/", os.sep))
        return os.path.getsize(p) if os.path.isfile(p) else -1

    r = itempkg.read(text, size if folder is not None else None)
    return ([r["error"]] if r.get("error") else []), {k: v for k, v in (r.get("skipped") or [])}


def _check_item(it, mat_ids, meshes, sounds):
    def fail(path, msg):
        raise _Bad(f"{path}: {msg}")

    if not isinstance(it, dict):
        fail("item", "must be an object.")
    if not isinstance(it.get("id"), str) or not ID_RE.match(it["id"]):
        fail("id", "is required: letters, digits, and underscores.")
    kind = it.get("kind")
    if kind in RESERVED_KINDS:
        raise _Bad(f"Kind {kind} is reserved. This kind is not supported by this TubeKit version.")
    if kind not in KINDS:
        raise _Bad(f"Kind '{kind}' is unknown. This kind is not supported by this TubeKit version.")
    if not isinstance(it.get("name"), str) or not it["name"].strip():
        fail("name", "is required text that is not empty.")
    cid = it.get("contentId")
    if cid is not None and not (isinstance(cid, str) and cid.startswith("extref://")):
        fail("contentId", "must be a full content ID (extref://...).")
    if it.get("mass") is not None and not (_num(it["mass"]) and it["mass"] > 0):
        fail("mass", "must be a number above 0.")
    if it.get("recoilMass") is not None and not (_num(it["recoilMass"]) and it["recoilMass"] > 0):
        fail("recoilMass", "must be a number above 0, or null.")
    for k in ("drag", "angularDrag"):
        if it.get(k) is not None and not (_num(it[k]) and it[k] >= 0):
            fail(k, "must be a number, 0 or more.")
    for k in ("gravity", "kinematic"):
        if it.get(k) is not None and not isinstance(it[k], bool):
            fail(k, "must be true or false.")
    tnames = set()
    for j, tg in enumerate(it.get("toggles") or []):
        w = f"toggles[{j}]"
        if not isinstance(tg, dict) or not isinstance(tg.get("name"), str) or not tg["name"]:
            fail(w + ".name", "is required text.")
        if tg["name"] in tnames:
            fail(w + ".name", f"{tg['name']} is used twice.")
        tnames.add(tg["name"])
        if tg.get("button") is not None and tg["button"] not in BUTTONS:
            fail(w + ".button", "must be secondary, primary, or trigger.")
        for k in ("on", "whileAttached"):
            if tg.get(k) is not None and not isinstance(tg[k], bool):
                fail(f"{w}.{k}", "must be true or false.")
        if tg.get("maxPress") is not None and not (_num(tg["maxPress"]) and tg["maxPress"] > 0):
            fail(w + ".maxPress", "must be a number above 0.")
        for k in ("soundOn", "soundOff"):
            if tg.get(k) is not None and tg[k] not in sounds:
                fail(f"{w}.{k}", f"{tg[k]} is not a sound of the package.")
    nodes = it.get("nodes")
    if not isinstance(nodes, list) or not nodes:
        fail("nodes", "is required, a list with at least one node.")
    names, roles = {}, set()
    for j, nd in enumerate(nodes):
        w = f"nodes[{j}]"
        if not isinstance(nd, dict) or not isinstance(nd.get("name"), str) or not nd["name"]:
            fail(w + ".name", "is required text.")
        if nd["name"] in names:
            fail(w + ".name", f"{nd['name']} is used twice in the item.")
        names[nd["name"]] = nd
    for j, nd in enumerate(nodes):
        w = f"nodes[{j}]"
        p = nd.get("parent")
        if p is not None and p not in names:
            fail(w + ".parent", f"{p} is not a node of the item.")
        seen, cur = set(), nd
        while cur.get("parent") is not None:
            if cur["name"] in seen:
                fail(w + ".parent", "makes a loop.")
            seen.add(cur["name"])
            cur = names[cur["parent"]]
        if nd.get("pos") is not None and not _vec(nd["pos"], 3):
            fail(w + ".pos", "must be 3 numbers.")
        r = nd.get("rot")
        if r is not None and not (_vec(r, 4) and abs(math.sqrt(sum(x * x for x in r)) - 1) <= 0.01):
            fail(w + ".rot", "must be a quaternion of length 1.")
        s = nd.get("scale")
        if s is not None and not (_vec(s, 3) and all(x != 0 for x in s)):
            fail(w + ".scale", "must be 3 numbers, none 0.")
        mesh = nd.get("mesh")
        prim = nd.get("primitive")
        if prim is not None:
            if prim not in PRIMITIVES:
                fail(w + ".primitive", "must be sphere, cube, cylinder, quad, or capsule.")
            if mesh is not None:
                fail(w + ".primitive", "a node has a mesh or a primitive, not both.")
            mats = nd.get("materials")
            if not isinstance(mats, list) or len(mats) != 1 or mats[0] not in mat_ids:
                fail(w + ".materials", "a primitive needs exactly one material of the package.")
        if nd.get("showWhen") is not None and nd["showWhen"] not in tnames:
            fail(w + ".showWhen", f"no toggle of the item is named {nd['showWhen']}.")
        lt = nd.get("light")
        if lt is not None:
            if not isinstance(lt, dict) or lt.get("type") not in LIGHT_TYPES:
                fail(w + ".light.type", "is required: spot or point.")
            c = lt.get("color")
            if c is not None and not ((_vec(c, 3) or _vec(c, 4)) and all(x >= 0 for x in c)):
                fail(w + ".light.color", "must be 3 or 4 numbers, 0 or more.")
            if lt.get("intensity") is not None and not (_num(lt["intensity"]) and lt["intensity"] >= 0):
                fail(w + ".light.intensity", "must be a number, 0 or more.")
            if lt.get("range") is not None and not (_num(lt["range"]) and lt["range"] > 0):
                fail(w + ".light.range", "must be a number above 0.")
            sa = lt.get("spotAngle", 30)
            if not (_num(sa) and 0 < sa <= 179):
                fail(w + ".light.spotAngle", "must be above 0 and at most 179.")
            ia = lt.get("innerAngle")
            if ia is not None and not (_num(ia) and 0 <= ia <= sa):
                fail(w + ".light.innerAngle", "must be from 0 to the spot angle.")
        if mesh is not None:
            if mesh not in meshes:
                fail(w + ".mesh", f"{mesh} is not a mesh of the package.")
            mats = nd.get("materials")
            if not isinstance(mats, list) or len(mats) != len(meshes[mesh]["sub"]):
                fail(w + ".materials", "needs one material per submesh of its mesh.")
            for k, m in enumerate(mats):
                if m not in mat_ids:
                    fail(f"{w}.materials[{k}]", f"{m} is not a material of the package.")
        if nd.get("castShadows") is not None and not isinstance(nd["castShadows"], bool):
            fail(w + ".castShadows", "must be true or false.")
        cols = nd.get("colliders") or []
        if not isinstance(cols, list):
            fail(w + ".colliders", "must be a list.")
        for k, c in enumerate(cols):
            cw = f"{w}.colliders[{k}]"
            sh = c.get("shape") if isinstance(c, dict) else None
            if sh not in SHAPES:
                fail(cw + ".shape", "must be box, sphere, capsule, or convexMesh.")
            if c.get("center") is not None and not _vec(c["center"], 3):
                fail(cw + ".center", "must be 3 numbers.")
            if sh == "box" and not (_vec(c.get("size"), 3) and all(x > 0 for x in c["size"])):
                fail(cw + ".size", "must be 3 numbers above 0.")
            if sh in ("sphere", "capsule") and not (_num(c.get("radius")) and c["radius"] > 0):
                fail(cw + ".radius", "must be a number above 0.")
            if sh == "capsule":
                if not (_num(c.get("height")) and c["height"] >= 0):
                    fail(cw + ".height", "must be a number, 0 or more.")
                if c.get("axis") is not None and c["axis"] not in (0, 1, 2):
                    fail(cw + ".axis", "must be 0, 1, or 2.")
            if sh == "convexMesh" and c.get("mesh") not in meshes:
                fail(cw + ".mesh", "must be a mesh of the package.")
            if c.get("surface") is not None and not isinstance(c["surface"], str):
                fail(cw + ".surface", "must be text or null.")
        role = nd.get("role")
        if role is not None and role in ROLES:
            if role in roles:
                fail(w + ".role", f"{role} is on two nodes.")
            roles.add(role)
            if role in ("attachPoint", "mountTrigger") and kind != "attachment":
                fail(w + ".role", f"{role} is only for an attachment.")
            if role == "mountTrigger" and not any(isinstance(c, dict) and c.get("shape") == "box" for c in cols):
                fail(w + ".colliders", "a mountTrigger node needs a box collider.")
    g = it.get("grab", {})
    if g is not None:
        if not isinstance(g, dict):
            fail("grab", "must be an object or null.")
        for k in ("distance", "distanceWhileKinematic", "twoHanded", "volume", "pullToPalm"):
            if g.get(k) is not None and not isinstance(g[k], bool):
                fail("grab." + k, "must be true or false.")
        gn = set()
        for j, gp in enumerate(g.get("points") or []):
            w = f"grab.points[{j}]"
            if not isinstance(gp, dict):
                fail(w, "must be an object.")
            n = gp.get("name") or ("Grip" if j == 0 else f"Grip{j + 1}")
            if n in gn:
                fail(w + ".name", f"{n} is used twice.")
            gn.add(n)
            if gp.get("node") is not None and gp["node"] not in names:
                fail(w + ".node", f"{gp['node']} is not a node of the item.")
            if not isinstance(gp.get("copyFrom"), str) or not gp["copyFrom"]:
                fail(w + ".copyFrom", "is required, a game item's ID.")
            if gp.get("pos") is not None and not _vec(gp["pos"], 3):
                fail(w + ".pos", "must be 3 numbers.")
            r = gp.get("rot")
            if r is not None and not (_vec(r, 4) and abs(math.sqrt(sum(x * x for x in r)) - 1) <= 0.01):
                fail(w + ".rot", "must be a quaternion of length 1.")
            if gp.get("shape") is not None and gp["shape"] not in ("point", "edge"):
                fail(w + ".shape", "must be point or edge.")
            if gp.get("shape") == "edge" and not (_num(gp.get("edgeLength")) and gp["edgeLength"] > 0):
                fail(w + ".edgeLength", "must be above 0 for an edge.")
            if gp.get("hands") is not None and gp["hands"] not in ("both", "left", "right"):
                fail(w + ".hands", "must be both, left, or right.")
            if gp.get("distanceMultiplier") is not None and not (_num(gp["distanceMultiplier"]) and gp["distanceMultiplier"] > 0):
                fail(w + ".distanceMultiplier", "must be a number above 0.")
            ca = gp.get("copiesAround")
            if ca is not None and not (isinstance(ca, int) and 0 <= ca <= 64):
                fail(w + ".copiesAround", "must be a whole number from 0 to 64.")
            ax = gp.get("copiesAxis")
            if ax is not None and not (_vec(ax, 3) and any(x != 0 for x in ax)):
                fail(w + ".copiesAxis", "must be 3 numbers, not all 0.")
    if kind == "attachment":
        a = it.get("attachment")
        if not isinstance(a, dict):
            fail("attachment", "is required for an attachment.")
        if a.get("kind") is not None and a["kind"] not in ATTACHMENT_KINDS:
            fail("attachment.kind", "must be laserlight, optic, grip, muzzle, or other.")
        mounts = a.get("mounts")
        if mounts is not None and not (isinstance(mounts, list) and mounts and
                                       all(isinstance(x, str) and (x.startswith("extref://") or x.startswith("own:")) for x in mounts)):
            fail("attachment.mounts", "must list at least one mount type ID (extref://... or own:<id>).")
        rf = a.get("railFootprint")
        if rf is not None and not (_vec(rf, 2) and rf[0] <= rf[1]):
            fail("attachment.railFootprint", "must be [from, to] with from at most to, or null.")
        if a.get("allowDirectGrab") is not None and not isinstance(a["allowDirectGrab"], bool):
            fail("attachment.allowDirectGrab", "must be true or false.")
    snd = it.get("sounds")
    if snd is not None:
        if not isinstance(snd, dict):
            fail("sounds", "must be an object.")
        for k, sid in snd.items():
            if sid not in sounds:
                fail("sounds." + k, f"{sid} is not a sound of the package.")
    vd = it.get("vendo")
    if vd is not None:
        if not isinstance(vd, dict):
            fail("vendo", "must be an object or null.")
        if vd.get("type") is not None and vd["type"] not in VENDO_TYPES:
            fail("vendo.type", "is not a VendO item type.")
        for k, f in enumerate(vd.get("folders") or []):
            if not (isinstance(f, str) and all(re.match(r"^(game|item|own|path):.+", p) for p in f.split("|"))):
                fail(f"vendo.folders[{k}]", "must be game:<id>, item:<game item id>, own:<mod folder id>, or path:<names>.")
        rel = vd.get("related")
        if rel is not None and not (isinstance(rel, list) and all(isinstance(x, str) and x for x in rel)):
            fail("vendo.related", "must be a list of item IDs or content IDs.")
        if vd.get("icon") is not None and not _path_ok(vd["icon"], ".png"):
            fail("vendo.icon", "must be a path to a .png file inside the package, or null.")


def check_folder(folder):
    """every problem of a package folder as lines: package mistakes, then each skipped item"""
    p = os.path.join(folder, "items.json")
    try:
        doc = load(p)
    except (OSError, ValueError) as e:
        return [f"items.json: {e}"]
    problems, skipped = check_doc(doc, folder)
    out = list(problems) + [f"items.json: item {k} would be skipped: {v}" for k, v in skipped.items()]
    for it in doc.get("items") or []:
        icon = ((it or {}).get("vendo") or {}).get("icon") if isinstance(it, dict) else None
        if isinstance(icon, str) and not os.path.isfile(os.path.join(folder, icon)):
            out.append(f"items.json: item {it.get('id')}: the picture {icon} is missing.")
    out += reference_check(folder)
    out += levels_check(folder)
    return list(dict.fromkeys(out))


def levels_check(folder):
    """levels.json beside items.json, when there is one, by the level file's reference validator (tubekit_py.levelpkg,
    the rules of TubeKit's LevelReader): its problems and the levels it would leave out, else []"""
    if not os.path.isfile(os.path.join(folder, "levels.json")):
        return []
    from . import levelpkg
    try:
        r = levelpkg.read_folder(folder)
    except Exception as e:
        return [f"the level file's validator failed ({e.__class__.__name__}: {e})"]
    out = [r["error"]] if r.get("error") else []
    out += [f"levels.json: level {k} would be left out: {v}" for k, v in (r.get("skipped") or [])]
    return out


def reference_check(folder):
    """the Items module's reference validator, when it is present: its problems, else []"""
    mod = None
    try:
        from . import itempkg as mod          # where the validator lives once it ships with the converter
    except ImportError:
        here = os.path.dirname(os.path.abspath(__file__))
        repo = os.path.normpath(os.path.join(here, "..", "..", "tests", "items", "itempkg.py"))
        if os.path.isfile(repo):
            import importlib.util
            spec = importlib.util.spec_from_file_location("tubekit_itempkg_reference", repo)
            mod = importlib.util.module_from_spec(spec)
            try:
                spec.loader.exec_module(mod)
            except Exception as e:
                return [f"the reference validator could not be loaded ({e.__class__.__name__}: {e})"]
    if mod is None:
        return []
    if callable(getattr(mod, "read_folder", None)):
        try:
            r = mod.read_folder(folder)
        except Exception as e:
            return [f"the reference validator failed ({e.__class__.__name__}: {e})"]
        out = [r["error"]] if r.get("error") else []
        out += [f"items.json: item {k} would be skipped: {v}" for k, v in (r.get("skipped") or [])]
        return out
    for name in ("check_folder", "validate_folder", "check_package", "validate_package"):
        fn = getattr(mod, name, None)
        if callable(fn):
            try:
                r = fn(folder)
            except Exception as e:
                return [f"the reference validator failed ({e.__class__.__name__}: {e})"]
            return _problems_of(r)
    return []


def _problems_of(r):
    """problems from whatever the reference validator returns"""
    if r is None or r is True:
        return []
    if isinstance(r, (list, tuple)) and len(r) == 2 and isinstance(r[1], dict):
        a, b = r
        return [str(x) for x in (a if isinstance(a, (list, tuple)) else ([] if not a or a is True else [a]))] + \
            [f"item {k} would be skipped: {v}" for k, v in b.items()]
    if isinstance(r, dict):
        out = [str(x) for x in r.get("problems", r.get("errors", []))]
        out += [f"item {k} would be skipped: {v}" for k, v in (r.get("skipped") or {}).items()]
        return out
    if isinstance(r, (list, tuple)):
        return [str(x) for x in r]
    return [str(r)]
