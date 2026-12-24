"""The spawn kind "courseTarget": one element of a shooting course, the game's own, placed on the course's stage.

It follows src\\Levels\\Features\\Course\\CourseTargetKind.cs rule by rule, with the same messages. Only a level with a
course block has them: elsewhere each is left out with a warning.
"""
from ...itempkg import Mistake, _req_text, _enum, _int, INT_MAX

WORD = "courseTarget"
LABEL = "Course Target"
ORDER = 300

MOST_SIGNAL = 40
SIGNAL_RULE = "must be a signal's name: 1 to 40 letters, digits, spaces, hyphens, or underscores."
TYPES = ["paper", "noShoot", "animated", "steel", "spinner", "plateRack", "plinth", "climb"]
VARIANTS = {
    "paper": ["full", "diagonalLeft", "diagonalRight", "halfLeft", "halfRight", "halfUp", "tuxedo"],
    "noShoot": ["full"],
    "animated": ["full"],
    "steel": ["popper", "popperMini", "plate20", "plate30", "pepper", "pepperMini"],
    "spinner": ["texasStar4", "texasStar3", "texasStar5", "texasStar6", "plateRack4", "plateRack6", "plateRack8"],
    "plateRack": ["stand"],
    "plinth": ["left", "right"],
    "climb": ["long", "short"],
}
MOTIONS = ["slideUp", "slideLeft", "slideRight", "swingLeft", "swingRight"]


def _field(r, v, path, key, used, types):
    if v.get(key) is None:
        return False
    if used:
        return True
    r.warn(path + "." + key, "is only for the type " + types + ", so it is ignored.")
    return False


def _signal(v, key, path):
    from ..motion import is_signal_name
    s = _req_text(v, key, path + "." + key)
    if not is_signal_name(s):
        raise Mistake(path + "." + key, SIGNAL_RULE)
    return s


def read(r, v, p, s):
    t = {"type": _enum(_need_type(v, p), p + ".type", TYPES), "on": None, "send": None, "sendOff": None}
    if s["starts"] == "signal":
        r.warn(p + ".starts", "a course target is placed when the course is built, so it does not wait for a signal.")
        s["starts"] = "load"
    variants = VARIANTS[t["type"]]
    t["variant"] = _enum(v["variant"], p + ".variant", variants) if v.get("variant") is not None else variants[0]
    animated, steel, plinth = t["type"] == "animated", t["type"] == "steel", t["type"] == "plinth"
    t["motion"] = _enum(v["motion"], p + ".motion", MOTIONS) if _field(r, v, p, "motion", animated, "animated") else MOTIONS[0]
    if _field(r, v, p, "on", animated, "animated"):
        t["on"] = _signal(v, "on", p)
    if _field(r, v, p, "send", steel or plinth, "steel and plinth"):
        t["send"] = _signal(v, "send", p)
    if _field(r, v, p, "sendOff", plinth, "plinth"):
        t["sendOff"] = _signal(v, "sendOff", p)
    t["rides"] = None
    if _field(r, v, p, "rides", t["type"] in ("paper", "noShoot") or animated, "paper, noShoot, and animated"):
        t["rides"] = _int(v["rides"], p + ".rides", 0, INT_MAX)
    s["parts"][WORD] = t
    return True


def _need_type(v, p):
    from ...itempkg import _need
    return _need(v, "type", p + ".type")


def check(r, lv, mine):
    if not mine:
        return
    if lv["parts"].get("course") is not None:
        for s in mine:
            t = s["parts"].get(WORD)
            if t is not None and t["rides"] is not None and t["rides"] >= len(lv["nodes"]):
                raise Mistake("spawns[%d].rides" % s["index"], "the level has no node %d." % t["rides"])
        return
    spawns = lv["parts"]["spawns"]["list"]
    for s in mine:
        r.warn("spawns[%d]" % s["index"], "a course target belongs in a course, and this level has none, so it is left out.")
        spawns.remove(s)


def digest(s):
    t = s["parts"].get(WORD)
    if t is None:
        return "-"
    return "%s %s %s %s %s %s %s" % (t["type"], t["variant"], t["motion"] if t["type"] == "animated" else "-",
                                     t["on"] or "-", t["send"] or "-", t["sendOff"] or "-", str(t["rides"]) if t["rides"] is not None else "-")
