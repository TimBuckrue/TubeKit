"""The level feature "lighting": baked lighting and the sky of a level, made with Unity's own tools.

It follows src\\Levels\\Features\\Lighting\\LightingFeature.cs rule by rule, with the same messages. A level's field
"lighting" is an object. Its "reflections" is a list of reflection probes: where each stands and what it covers. The
game renders each once while the level loads. A probe with a mistake is left out with a warning, and the level reads.
"""
import struct

from ..itempkg import (Mistake, _obj, _need, _req_int, _req_list, _enum, _req_vec, _opt_rot, _opt_vec, _opt_bool, _opt_num, _opt_int, _opt_color,
                       _color_value, safe_path, INT_MAX)

NAME = "lighting"
ORDER = 300

MOST_REFLECTIONS = 64
RESOLUTIONS = [16, 32, 64, 128, 256, 512, 1024]
MOST_IMPORTANCE = 1000
PROBE_LEFT_OUT = " The level loads without this reflection probe."
ENVIRONMENT_RESOLUTION = 128
SKY_LEFT_OUT = " The level shows its sky color instead."
AMBIENT_LEFT_OUT = " The level takes its ambient color instead."
MOST_EXPOSURE = 8.0
MOST_LIGHTMAPS = 32
LIGHTMAP_MODES = ["nonDirectional", "directional"]
MOST_PROBES = 4604
PROBE_HEADER_BYTES = 12
PROBE_BYTES_EACH = 30 * 4
PROBES_LEFT_OUT = " Moving things take the ambient light instead."


def read_level(r, v, lv):
    part = _empty()
    lv["parts"][NAME] = part
    lt = v.get("lighting")
    if lt is None:
        return
    _obj(lt, "lighting")
    _read_reflections(r, lt, part)
    _read_sky(r, lt, part)
    _read_ambient(r, lt, part)
    _read_lightmaps(r, lt, part)
    _read_probes(r, lt, part)


def _empty():
    return {"reflections": [], "sky": None, "ambientProbe": None, "lightmaps": [], "directional": False, "lightmapBytes": 0,
            "probes": None}


def probes_file_bytes(count):
    return PROBE_HEADER_BYTES + count * PROBE_BYTES_EACH


def _read_probes(r, lighting, part):
    v = lighting.get("probes")
    if v is None:
        return
    try:
        _obj(v, "lighting.probes")
        f = _need(v, "file", "lighting.probes.file")
        if not isinstance(f, str):
            raise Mistake("lighting.probes.file", "must be a path in the package.")
        if not safe_path(f):
            raise Mistake("lighting.probes.file", "must be a path inside the package, with forward slashes.")
        if not f.lower().endswith(".bin"):
            raise Mistake("lighting.probes.file", "must be a .bin file.")
        count = _req_int(v, "count", "lighting.probes.count", 1, MOST_PROBES)
        if r.checks_files:
            size = r.file_size(f)
            if size < 0:
                raise Mistake("lighting.probes.file", "the file " + f + " is missing.")
            if size != probes_file_bytes(count):
                raise Mistake("lighting.probes.file", "is %d bytes, and %d probes take %d." % (size, count, probes_file_bytes(count)))
        part["probes"] = {"file": f, "count": count}
    except Mistake as m:
        r.warn(m.path, m.what + PROBES_LEFT_OUT)


def _read_lightmaps(r, lighting, part):
    v = lighting.get("lightmaps")
    if v is None:
        return
    _obj(v, "lighting.lightmaps")
    mv = v.get("mode")
    part["directional"] = mv is not None and _enum(mv, "lighting.lightmaps.mode", LIGHTMAP_MODES) == "directional"
    maps = _req_list(v, "maps", "lighting.lightmaps.maps")
    if len(maps) > MOST_LIGHTMAPS:
        raise Mistake("lighting.lightmaps.maps", "a level has at most %d lightmaps." % MOST_LIGHTMAPS)
    for k, mp in enumerate(maps):
        p = "lighting.lightmaps.maps[%d]" % k
        _obj(mp, p)
        m = {"color": _texture_path(r, mp, "color", p + ".color", True, part)}
        m["dir"] = _texture_path(r, mp, "dir", p + ".dir", part["directional"], part)
        if m["dir"] is not None and not part["directional"]:
            raise Mistake(p + ".dir", "a non-directional lightmap has no direction map.")
        part["lightmaps"].append(m)


def _texture_path(r, o, key, p, required, part):
    v = o.get(key)
    if v is None:
        if required:
            raise Mistake(p, "is required.")
        return None
    if not isinstance(v, str):
        raise Mistake(p, "must be a path in the package.")
    if not safe_path(v):
        raise Mistake(p, "must be a path inside the package, with forward slashes.")
    if not v.lower().endswith(".f45t"):
        raise Mistake(p, "must be a .f45t file.")
    if r.checks_files:
        size = r.file_size(v)
        if size < 0:
            raise Mistake(p, "the file " + v + " is missing.")
        part["lightmapBytes"] += size
    return v


def read_node(r, v, path, index, lv, n):
    lmv = v.get("lightmap")
    if lmv is None:
        return
    p = path + ".lightmap"
    _obj(lmv, p)
    lm = {"index": _req_int(lmv, "index", p + ".index", 0, MOST_LIGHTMAPS - 1),
          "scaleOffset": _req_vec(lmv, "scaleOffset", p + ".scaleOffset", 4)}
    if n["mesh"] is None:
        raise Mistake(p, "a lightmapped node needs a mesh with its second UVs (uv1).")
    mesh = next((m for m in r.items["meshes"] if m["id"] == n["mesh"]), None)
    if mesh is not None and (mesh["flags"] & 8) == 0:
        raise Mistake(p, "mesh %d has no second UVs (uv1), which a lightmap needs." % n["mesh"])
    n["parts"][NAME] = lm


def check_level(r, lv):
    count = len(part_of(lv)["lightmaps"])
    for i, n in enumerate(lv["nodes"]):
        lm = n["parts"].get(NAME)
        if lm is not None and lm["index"] >= count:
            raise Mistake("nodes[%d].lightmap.index" % i, "the level has %d %s" % (count, "lightmap." if count == 1 else "lightmaps."))


def min_reader(lv):
    return 2 if part_of(lv)["lightmaps"] else 1


def _read_sky(r, lighting, part):
    v = lighting.get("sky")
    if v is None:
        return
    try:
        _obj(v, "lighting.sky")
        sky = {"cubemap": _cubemap_path(v, "cubemap", "lighting.sky.cubemap")}
        sky["exposure"] = _opt_num(v, "exposure", "lighting.sky.exposure", 0.0, MOST_EXPOSURE, 1.0)
        sky["rotation"] = _opt_num(v, "rotation", "lighting.sky.rotation", 0.0, 360.0, 0.0)
        sky["tint"] = _opt_color(v, "tint", "lighting.sky.tint", [0.5, 0.5, 0.5, 1.0], 1.0)
        if r.checks_files and r.file_size(sky["cubemap"]) < 0:
            r.warn("lighting.sky.cubemap", "the file " + sky["cubemap"] + " is missing." + SKY_LEFT_OUT)
            return
        part["sky"] = sky
    except Mistake as m:
        r.warn(m.path, m.what + SKY_LEFT_OUT)


def _cubemap_path(o, key, p):
    v = _need(o, key, p)
    if not isinstance(v, str):
        raise Mistake(p, "must be a path in the package.")
    if not safe_path(v):
        raise Mistake(p, "must be a path inside the package, with forward slashes.")
    if not v.lower().endswith(".f45c"):
        raise Mistake(p, "must be a .f45c file.")
    return v


def _read_ambient(r, lighting, part):
    v = lighting.get("ambient")
    if v is None:
        return
    try:
        _obj(v, "lighting.ambient")
        part["ambientProbe"] = _req_vec(v, "probe", "lighting.ambient.probe", 27)
    except Mistake as m:
        r.warn(m.path, m.what + AMBIENT_LEFT_OUT)


def _read_reflections(r, lighting, part):
    lst = lighting.get("reflections")
    if lst is None:
        return
    if not isinstance(lst, list):
        r.warn("lighting.reflections", "must be a list. The level loads without its reflection probes.")
        return
    for k, e in enumerate(lst):
        if len(part["reflections"]) == MOST_REFLECTIONS:
            r.warn("lighting.reflections", "a level has at most %d reflection probes, so the ones after the first %d are left out."
                   % (MOST_REFLECTIONS, MOST_REFLECTIONS))
            break
        p = "lighting.reflections[%d]" % k
        try:
            part["reflections"].append(_reflection(e, p))
        except Mistake as m:
            r.warn(m.path, m.what + PROBE_LEFT_OUT)


def _reflection(v, p):
    _obj(v, p)
    e = {}
    e["pos"] = _req_vec(v, "pos", p + ".pos", 3)
    e["rot"] = _opt_rot(v, "rot", p + ".rot", [0.0, 0.0, 0.0, 1.0])
    e["size"] = _req_vec(v, "size", p + ".size", 3)
    if not all(_f32(x) > 0 for x in e["size"]):
        raise Mistake(p + ".size", "must be 3 numbers above 0.")
    e["center"] = _opt_vec(v, "center", p + ".center", 3, [0.0, 0.0, 0.0])
    e["boxProjection"] = _opt_bool(v, "boxProjection", p + ".boxProjection", False)
    e["blendDistance"] = _opt_num(v, "blendDistance", p + ".blendDistance", 0.0, None, 1.0)
    e["importance"] = _opt_int(v, "importance", p + ".importance", 0, MOST_IMPORTANCE, 1)
    e["intensity"] = _opt_num(v, "intensity", p + ".intensity", 0.0, None, 1.0)
    e["resolution"] = _opt_int(v, "resolution", p + ".resolution", 1, INT_MAX, 128)
    if e["resolution"] not in RESOLUTIONS:
        raise Mistake(p + ".resolution", "must be 16, 32, 64, 128, 256, 512, or 1024.")
    e["near"] = _opt_num(v, "near", p + ".near", 0.0, None, 0.3, True)
    e["far"] = _opt_num(v, "far", p + ".far", 0.0, None, 1000.0, True)
    if not _f32(e["far"]) > _f32(e["near"]):
        raise Mistake(p + ".far", "must be above near.")
    bg = v.get("background")
    e["background"] = _color_value(bg, p + ".background", 1.0) if bg is not None else None
    return e


def part_of(lv):
    """what the feature read of a level"""
    return lv["parts"].get(NAME) or _empty()


def probe_bytes(resolution):
    return resolution * resolution * 6 * 8 * 4 // 3


def digest(lv):
    part = part_of(lv)
    out = "reflections %d" % len(part["reflections"])
    for e in part["reflections"]:
        out += "; %s %s %s %s %s %s %d %s %d %s %s %s" % (
            _vec(e["pos"]), _vec(e["rot"]), _vec(e["size"]), _vec(e["center"]), "box" if e["boxProjection"] else "nobox",
            _num(e["blendDistance"]), e["importance"], _num(e["intensity"]), e["resolution"], _num(e["near"]), _num(e["far"]),
            _vec(e["background"]) if e["background"] is not None else "sky")
    sky = part["sky"]
    if sky is not None:
        out += "; sky %s %s %s %s" % (sky["cubemap"], _num(sky["exposure"]), _num(sky["rotation"]), _vec(sky["tint"]))
    if part["ambientProbe"] is not None:
        out += "; ambient " + _vec(part["ambientProbe"])
    if part["probes"] is not None:
        out += "; probes %s %d" % (part["probes"]["file"], part["probes"]["count"])
    if part["lightmaps"]:
        out += "; lightmaps " + ("directional" if part["directional"] else "nonDirectional")
        for m in part["lightmaps"]:
            out += " %s+%s" % (m["color"], m["dir"] or "-")
    return out


def digest_node(n):
    lm = n["parts"].get(NAME)
    return None if lm is None else "lightmap %d %s" % (lm["index"], _vec(lm["scaleOffset"]))


# the digest's numbers, as the C# reader's: single precision, rounded to 5 places
def _f32(x):
    return struct.unpack("<f", struct.pack("<f", float(x)))[0]


def _num(x):
    v = round(_f32(x), 5)
    if v == 0:
        return "0"
    return ("%.5f" % v).rstrip("0").rstrip(".")


def _vec(a):
    return "(" + " ".join(_num(x) for x in a) + ")"

