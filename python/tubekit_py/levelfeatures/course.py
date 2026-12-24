"""The level feature "course": a dynamic shooting course, listed in the course picker of the game's Dynamic Shooting
scene and built on a stage of it when the player starts it.

It follows src\\Levels\\Features\\Course\\CourseFeature.cs rule by rule, with the same messages, and
src\\Levels\\Features\\Course\\CourseLayout.cs for the layout hash (layout_hash). A level's field "course" is an object:
pack, packPicture, medals (3 rising whole numbers), kit, start, stops (1 or 2), and areas (1 to 16). The targets are
spawns of the kind "courseTarget" (spawnkinds\\coursetarget.py). docs\\COURSES.md is the design note.
"""
import hashlib
import struct

from ..itempkg import Mistake, _obj, _need, _opt_text, _req_list, _int, _enum, _req_vec, _opt_num
from .spawnkinds import num, vec

NAME = "course"
ORDER = 700

STAGE_HALF_WIDTH, STAGE_BOTTOM, STAGE_TOP = 80.0, -4.0, 36.0
MOST_STOPS, MOST_AREAS, MOST_PACK_NAME = 2, 16, 64
MOST_SCORE = 10000000
STAGE_RULE = "must lie on the stage: x and z from -80 to 80, y from -4 to 36."
KITS = ["none", "glock", "modern1911", "modern1911Climbing", "modern1911Light", "mosinNagant", "python"]
DEFAULT_KIT = "glock"
RUN_STARTED, RUN_ENDED = "run started", "run ended"


def _f32(x):
    return struct.unpack("<f", struct.pack("<f", float(x)))[0]


def on_stage(p):
    x, y, z = (_f32(a) for a in p)
    return -STAGE_HALF_WIDTH <= x <= STAGE_HALF_WIDTH and -STAGE_HALF_WIDTH <= z <= STAGE_HALF_WIDTH and STAGE_BOTTOM <= y <= STAGE_TOP


def _pose(v, p):
    _obj(v, p)
    pose = {"pos": _req_vec(v, "pos", p + ".pos", 3), "size": None}
    if not on_stage(pose["pos"]):
        raise Mistake(p + ".pos", STAGE_RULE)
    pose["yaw"] = _opt_num(v, "yaw", p + ".yaw", -360.0, 360.0, 0.0)
    return pose


def read_level(r, v, lv):
    cv = v.get("course")
    if cv is None:
        return
    from ..levelpkg import _picture
    _obj(cv, "course")
    c = {"pack": None, "packPicture": None, "packPictureMissing": False, "medals": [0, 0, 0], "kit": DEFAULT_KIT, "stops": [], "areas": []}
    pack = _opt_text(cv, "pack", "course.pack")
    if pack is not None:
        if not pack.strip() or len(pack) > MOST_PACK_NAME:
            raise Mistake("course.pack", "must be 1 to %d characters." % MOST_PACK_NAME)
        c["pack"] = pack
    c["packPicture"] = _picture(cv, "packPicture", "course.packPicture")
    if c["packPicture"] is not None and r.checks_files and r.file_size(c["packPicture"]) < 0:
        c["packPictureMissing"] = True
        r.warn("course.packPicture", "the file " + c["packPicture"] + " is missing, so the pack shows the game's cover.")
    medals = _req_list(cv, "medals", "course.medals")
    if len(medals) != 3:
        raise Mistake("course.medals", "must be 3 whole numbers: bronze, silver, and gold.")
    for k in range(3):
        c["medals"][k] = _int(medals[k], "course.medals[%d]" % k, 1, MOST_SCORE)
    if not (c["medals"][0] < c["medals"][1] < c["medals"][2]):
        raise Mistake("course.medals", "must rise: bronze below silver below gold.")
    if cv.get("kit") is not None:
        c["kit"] = _enum(cv["kit"], "course.kit", KITS)
    c["start"] = _pose(_need(cv, "start", "course.start"), "course.start")
    stops = _req_list(cv, "stops", "course.stops")
    if len(stops) < 1 or len(stops) > MOST_STOPS:
        raise Mistake("course.stops", "must have 1 or 2 stop buttons.")
    for k, sv in enumerate(stops):
        c["stops"].append(_pose(sv, "course.stops[%d]" % k))
    areas = _req_list(cv, "areas", "course.areas")
    if len(areas) < 1 or len(areas) > MOST_AREAS:
        raise Mistake("course.areas", "must have 1 to %d areas." % MOST_AREAS)
    for k, av in enumerate(areas):
        p = "course.areas[%d]" % k
        a = _pose(av, p)
        a["size"] = _req_vec(av, "size", p + ".size", 3)
        if not all(_f32(x) > 0 for x in a["size"]):
            raise Mistake(p + ".size", "must be 3 numbers above 0.")
        c["areas"].append(a)
    lv["parts"][NAME] = c


def check_level(r, lv):
    if lv["parts"].get(NAME) is None:
        return
    spawns = lv["parts"].get("spawns", {"list": []})["list"]
    for k in range(len(spawns) - 1, -1, -1):
        if spawns[k]["kind"] != "enemy":
            continue
        r.warn("spawns[%d]" % spawns[k]["index"], "a course has no enemies, so the spawn is left out.")
        del spawns[k]
    lv["parts"][NAME]["layout"] = layout_hash(lv, r.items)


def min_reader(lv):
    return 2 if lv["parts"].get(NAME) is not None else 1


def _pose_text(p):
    return vec(p["pos"]) + " " + num(p["yaw"])


def digest(lv):
    c = lv["parts"].get(NAME)
    if c is None:
        return None
    out = "pack %s; picture %s; medals %d %d %d; kit %s; start %s" % (
        c["pack"] if c["pack"] is not None else "-", c["packPicture"] if c["packPicture"] is not None else "-",
        c["medals"][0], c["medals"][1], c["medals"][2], c["kit"], _pose_text(c["start"]))
    for s in c["stops"]:
        out += "; stop " + _pose_text(s)
    for a in c["areas"]:
        out += "; area " + _pose_text(a) + " " + vec(a["size"])
    return out + "; layout " + (c.get("layout") or "-")


# ---------------------------------------------------------------------------------------------- the layout hash

def layout_number(x):
    """a number as the layout hash writes it: the 32-bit float rounded to 3 places, no trailing zeros, no -0"""
    v = round(_f32(x), 3)
    if v == 0:
        return "0"
    s = ("%.3f" % v).rstrip("0").rstrip(".")
    return "0" if s in ("-0", "") else s


def _lv(a):
    return " ".join(layout_number(x) for x in a)


def _mesh(items, mid):
    if items is None or mid is None:
        return None
    for m in items.get("meshes", []):
        if m.get("id") == mid:
            return m
    return None


def layout_text(lv, items=None):
    """the text the layout hash is made of, as CourseLayout.Text writes it"""
    c = lv["parts"].get(NAME)
    lines = ["course 1"]
    if c is not None:
        lines.append("kit " + c["kit"])
        lines.append("start " + _lv(c["start"]["pos"]) + " " + layout_number(c["start"]["yaw"]))
        for s in c["stops"]:
            lines.append("stop " + _lv(s["pos"]) + " " + layout_number(s["yaw"]))
        for a in c["areas"]:
            lines.append("area " + _lv(a["pos"]) + " " + layout_number(a["yaw"]) + " " + _lv(a["size"]))
    for s in lv["parts"].get("spawns", {"list": []})["list"]:
        t = s["parts"].get("courseTarget")
        if t is not None:
            lines.append("target %s %s %s %s %s %s" % (t["type"], t["variant"], t["motion"] if t["type"] == "animated" else "-", _lv(s["pos"]), _lv(s["rot"]),
                                                    str(t["rides"]) if t["rides"] is not None else "-"))
            continue
        i = s["parts"].get("item")
        if i is not None:
            lines.append("item %s %s %s" % (i["id"], _lv(s["pos"]), _lv(s["rot"])))
    for n in lv["nodes"]:
        lines.append("node %s %s %s %s" % (str(n["parent"]) if n["parent"] is not None else "-", _lv(n["pos"]), _lv(n["rot"]), _lv(n["scale"])))
        for k in n["colliders"]:
            shape = k["shape"]
            if shape == "box":
                rest = _lv(k["size"])
            elif shape == "sphere":
                rest = layout_number(k["radius"])
            elif shape == "capsule":
                rest = layout_number(k["radius"]) + " " + layout_number(k["height"]) + " " + str(k["axis"])
            else:
                m = _mesh(items, k.get("mesh"))
                rest = "0 0" if m is None else "%d %d%s" % (m["v"], m["i"], (" " + _lv(m["bounds"])) if m.get("bounds") is not None else "")
            lines.append("collider " + shape + " " + _lv(k["center"]) + " " + rest)
    return "\n".join(lines)


def layout_hash(lv, items=None):
    """the course's layout hash: the first 12 hex digits of the SHA-256 of layout_text in UTF-8"""
    return hashlib.sha256(layout_text(lv, items).encode("utf-8")).hexdigest()[:12]
