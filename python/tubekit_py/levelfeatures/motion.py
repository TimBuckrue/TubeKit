"""The level feature "motion": parts that move, turn, scale, show and hide, and lights that change.

It follows src\\Levels\\Features\\Motion\\MotionFeature.cs rule by rule, with the same messages. A level's "motions" is a
list of motions, each one clip on one node with a track for each node it moves. A node's "hidden" is true when the node
starts switched off. docs\\LEVEL_PACKAGE.md, "Moving parts", says what each field means.

The C# reader holds numbers as 32-bit floats, so the checks that compare two numbers (key times, the length) and the
digest compare and write them as 32-bit floats here too.
"""
import math
import struct

import re

from ..itempkg import (safe_path, Mistake, _obj, _need, _req_int, _req_num, _opt_num, _opt_int, _opt_bool, _enum, _req_enum, _req_list,
                       _opt_list, _vec, _req_vec, _opt_vec, _fmt, join, INT_MAX)

NAME = "motion"
ORDER = 150

MOST_MOTIONS, MOST_TRACKS, MOST_KEYS = 200, 256, 200000
SHORTEST_LENGTH, LONGEST_LENGTH = 0.01, 600.0
SLOWEST_SPEED, FASTEST_SPEED = 0.05, 20.0
ROTATION_SLACK = 1e-3
STARTS = ["load", "signal"]
PLAYS = ["once", "thereAndBack", "loop", "pingPong"]
CHANNELS = ["pos", "rot", "scale", "active", "lightOn", "lightIntensity", "lightColor"]
WIDTHS = [3, 4, 3, 1, 1, 1, 3]
POS, ROT, SCALE, ACTIVE, LIGHT_ON, LIGHT_INTENSITY, LIGHT_COLOR = range(7)


def f32(x):
    return struct.unpack("<f", struct.pack("<f", float(x)))[0]


# ---------------------------------------------------------------------------------------------- reading
def read_level(r, v, lv):
    part = {"motions": [], "keys": 0, "triggers": [], "listeners": [], "sounds": []}
    lv["parts"][NAME] = part
    items = _opt_list(v, "motions", "motions")
    if len(items) > MOST_MOTIONS:
        raise Mistake("motions", "a level has at most %d motions, and this one has %d." % (MOST_MOTIONS, len(items)))
    count = [0]
    for i, mv in enumerate(items):
        part["motions"].append(_motion(mv, "motions[%d]" % i, count))
    if count[0] > MOST_KEYS:
        raise Mistake("motions", "a level has at most 200,000 keys, and this one has {:,}.".format(count[0]))
    part["keys"] = count[0]
    _read_signals(r, v, part)
    _read_sounds(r, v, part)


def _motion(v, p, count):
    _obj(v, p)
    m = {"node": _req_int(v, "node", p + ".node", 0, INT_MAX),
         "length": f32(_req_num(v, "length", p + ".length", SHORTEST_LENGTH, LONGEST_LENGTH)),
         "tracks": [], "sweep": None}
    m["starts"] = _opt_word(v, "starts", p + ".starts", STARTS, "load")
    m["plays"] = _opt_word(v, "plays", p + ".plays", PLAYS, "once")
    m["speed"] = f32(_opt_num(v, "speed", p + ".speed", SLOWEST_SPEED, FASTEST_SPEED, 1.0))
    tracks = _req_list(v, "tracks", p + ".tracks")
    if len(tracks) < 1 or len(tracks) > MOST_TRACKS:
        raise Mistake(p + ".tracks", "must have from 1 to %d tracks." % MOST_TRACKS)
    for k, tv in enumerate(tracks):
        m["tracks"].append(_track(tv, "%s.tracks[%d]" % (p, k), m["length"], count))
    sw = v.get("sweep")
    if sw is not None:
        s = [f32(x) for x in _vec(sw, p + ".sweep", 6)]
        if not (s[0] <= s[3] and s[1] <= s[4] and s[2] <= s[5]):
            raise Mistake(p + ".sweep", "must be 6 numbers: the lowest x, y, and z, then the highest.")
        m["sweep"] = s
    return m


def _track(v, p, length, count):
    _obj(v, p)
    t = {"node": _req_int(v, "node", p + ".node", 0, INT_MAX), "keys": [None] * len(CHANNELS)}
    for c, name in enumerate(CHANNELS):
        cv = v.get(name)
        if cv is None:
            continue
        t["keys"][c] = _keys(cv, p + "." + name, c, length)
        count[0] += len(t["keys"][c])
    if all(k is None for k in t["keys"]):
        raise Mistake(p, "must have at least one channel: " + join(CHANNELS) + ".")
    return t


def _keys(v, p, channel, length):
    """the keys of a channel as [[time, value, ...], ...], each number a 32-bit float"""
    if not isinstance(v, list):
        raise Mistake(p, "must be a list of keys.")
    if not v:
        raise Mistake(p, "must have at least one key.")
    w = WIDTHS[channel]
    out = []
    last = 0.0
    for i, kv in enumerate(v):
        kp = "%s[%d]" % (p, i)
        a = [f32(x) for x in _vec(kv, kp, w + 1)]
        t = a[0]
        if not (0.0 <= t <= length):
            raise Mistake(kp, "its time must be from 0 to the motion's length, " + _fmt(length) + ".")
        if i > 0 and not t > last:
            raise Mistake(kp, "its time must come after the key before it.")
        last = t
        if channel == ROT:
            ln = math.sqrt(a[1] * a[1] + a[2] * a[2] + a[3] * a[3] + a[4] * a[4])
            if abs(ln - 1.0) > ROTATION_SLACK:
                raise Mistake(kp, "must be a time and a rotation: 4 numbers of length 1.")
            a = [t] + [f32(x / ln) for x in a[1:]]
        elif channel in (ACTIVE, LIGHT_ON):
            if a[1] not in (0.0, 1.0):
                raise Mistake(kp, "its value must be 0 or 1.")
        elif channel in (LIGHT_INTENSITY, LIGHT_COLOR):
            if any(x < 0.0 for x in a[1:]):
                raise Mistake(kp, "its values must be 0 or more.")
        elif channel == SCALE:
            if any(x == 0.0 for x in a[1:]):
                raise Mistake(kp, "its scale must have no 0.")
        out.append(a)
    return out


def _opt_word(o, key, p, words, dflt):
    v = o.get(key)
    if v is None:
        return dflt
    return _enum(v, p, words)


def read_node(r, v, p, index, lv, n):
    n["parts"][NAME] = {"hidden": _opt_bool(v, "hidden", p + ".hidden", False)}


def check_level(r, lv):
    part = lv["parts"].get(NAME)
    if not part:
        return
    count = len(lv["nodes"])
    motion_of, track_of = {}, {}
    for i, m in enumerate(part["motions"]):
        p = "motions[%d]" % i
        if m["node"] >= count:
            raise Mistake(p + ".node", "must be the index of a node.")
        if m["node"] in motion_of:
            raise Mistake(p + ".node", "nodes[%d] has a motion already, motions[%d]." % (m["node"], motion_of[m["node"]]))
        motion_of[m["node"]] = i
        for k, t in enumerate(m["tracks"]):
            tp = "%s.tracks[%d]" % (p, k)
            if t["node"] >= count:
                raise Mistake(tp + ".node", "must be the index of a node.")
            if not under(lv, t["node"], m["node"]):
                raise Mistake(tp + ".node", "must be the motion's node or a node under it.")
            if t["node"] in track_of:
                raise Mistake(tp + ".node", "nodes[%d] is moved by another track already, %s." % (t["node"], track_of[t["node"]]))
            track_of[t["node"]] = tp
            if lv["nodes"][t["node"]]["light"] is None:
                for c in (LIGHT_ON, LIGHT_INTENSITY, LIGHT_COLOR):
                    if t["keys"][c] is not None:
                        raise Mistake(tp + "." + CHANNELS[c], "nodes[%d] has no light." % t["node"])
    _check_sounds(lv, part)
    _check_signals(lv, part)


def under(lv, node, top):
    """True when node is top or a node under it"""
    n = node
    while True:
        if n == top:
            return True
        parent = lv["nodes"][n]["parent"]
        if parent is None:
            return False
        n = parent


# ---------------------------------------------------------------------------------------------- digest
def _num(x):
    v = round(f32(x), 5)
    if v == 0:
        return "0"
    return ("%.5f" % v).rstrip("0").rstrip(".")


def _vec_text(a):
    return "(" + " ".join(_num(x) for x in a) + ")"


def digest(lv):
    part = lv["parts"][NAME]
    if not part["motions"] and not part["triggers"] and not part["listeners"] and not part["sounds"]:
        return None
    out = ["%d motions, %d keys" % (len(part["motions"]), part["keys"])]
    for m in part["motions"]:
        out.append(" motion %d %s %s %s %s %s" % (m["node"], _num(m["length"]), m["starts"], m["plays"], _num(m["speed"]),
                                                 _vec_text(m["sweep"]) if m["sweep"] is not None else "-"))
        for t in m["tracks"]:
            line = "  track %d" % t["node"]
            for c, name in enumerate(CHANNELS):
                k = t["keys"][c]
                if k is None:
                    continue
                line += " " + name + "[" + ";".join(_num(key[0]) + " " + _vec_text(key[1:]) for key in k) + "]"
            out.append(line)
    _digest_signals(out, part)
    _digest_sounds(out, part)
    return "\n".join(out)


def digest_node(n):
    return "hidden" if n["parts"][NAME]["hidden"] else None


# ---------------------------------------------------------------------------------------------- signals
# (MotionSignals.cs, rule by rule)
MOST_TRIGGERS, MOST_LISTENERS = 256, 512
LONGEST_DELAY, SHORTEST_REPEAT = 3600.0, 0.1
WHEN = ["enter", "leave", "touch", "shot", "load", "signal", "end", "start"]
ZONE_SHAPES = ["box", "sphere", "capsule"]
OWN_WORDS = ["play", "reverse", "toggle", "stop", "show", "hide", "toggleShown", "teleport", "playSound", "stopSound"]
MOTION_WORDS = ["play", "reverse", "toggle", "stop"]
# the action words this feature carries out (LevelFeature.SignalWords): another feature's module lists its own
SIGNAL_WORDS = OWN_WORDS
_SIGNAL_NAME = re.compile(r"^[A-Za-z0-9_-]([A-Za-z0-9 _-]{0,38}[A-Za-z0-9_-])?$")
_WORD = re.compile(r"^[A-Za-z][A-Za-z0-9]{0,39}$")


def is_signal_name(s):
    return isinstance(s, str) and _SIGNAL_NAME.match(s) is not None


def known_words():
    """every action word the level features carry out, in the features' order"""
    from . import ALL
    out = []
    for m in ALL:
        for w in getattr(m, "SIGNAL_WORDS", None) or []:
            if w not in out:
                out.append(w)
    return out


def _name(o, key, p):
    v = _need(o, key, p)
    if not is_signal_name(v):
        raise Mistake(p, "must be a signal's name: 1 to 40 letters, digits, spaces, hyphens, or underscores.")
    return v


def _read_signals(r, v, part):
    items = _opt_list(v, "triggers", "triggers")
    if len(items) > MOST_TRIGGERS:
        raise Mistake("triggers", "a level has at most %d triggers, and this one has %d." % (MOST_TRIGGERS, len(items)))
    for i, tv in enumerate(items):
        part["triggers"].append(_trigger(tv, "triggers[%d]" % i))
    ls = _opt_list(v, "listeners", "listeners")
    if len(ls) > MOST_LISTENERS:
        raise Mistake("listeners", "a level has at most %d listeners, and this one has %d." % (MOST_LISTENERS, len(ls)))
    known = known_words()
    for i, lv in enumerate(ls):
        p = "listeners[%d]" % i
        _obj(lv, p)
        li = {"index": i, "node": _req_int(lv, "node", p + ".node", 0, INT_MAX), "signal": _name(lv, "signal", p + ".signal")}
        dv = _need(lv, "do", p + ".do")
        if not isinstance(dv, str) or not _WORD.match(dv):
            raise Mistake(p + ".do", "must be an action's word, such as play or show.")
        li["do"] = dv
        if dv not in known:
            r.warn(p + ".do", "the action " + dv + " is not known to this TubeKit, so this listener is left out.")
            continue
        part["listeners"].append(li)


def _trigger(v, p):
    _obj(v, p)
    t = {"node": _req_int(v, "node", p + ".node", 0, INT_MAX), "when": _req_enum(v, "when", p + ".when", WHEN), "in": None, "zone": None}
    if t["when"] == "signal":
        t["in"] = _name(v, "in", p + ".in")
    t["send"] = _name(v, "send", p + ".send")
    t["delay"] = f32(_opt_num(v, "delay", p + ".delay", 0.0, LONGEST_DELAY, 0.0))
    t["repeat"] = f32(_opt_num(v, "repeat", p + ".repeat", 0.0, LONGEST_DELAY, 0.0))
    if 0.0 < t["repeat"] < f32(SHORTEST_REPEAT):
        raise Mistake(p + ".repeat", "must be 0, or from 0.1 to 3600.")
    if t["repeat"] > 0.0 and t["when"] not in ("load", "signal"):
        raise Mistake(p + ".repeat", "repeats only for load and signal.")
    t["once"] = _opt_bool(v, "once", p + ".once", False)
    if t["when"] in ("enter", "leave"):
        t["zone"] = _zone(_need(v, "zone", p + ".zone"), p + ".zone")
    return t


def _zone(v, p):
    _obj(v, p)
    z = {"shape": _req_enum(v, "shape", p + ".shape", ZONE_SHAPES), "size": None, "radius": 0.0, "height": 0.0, "axis": 1}
    z["center"] = _opt_vec(v, "center", p + ".center", 3, [0.0, 0.0, 0.0])
    if z["shape"] == "box":
        z["size"] = _req_vec(v, "size", p + ".size", 3)
        if not all(x > 0 for x in z["size"]):
            raise Mistake(p + ".size", "must be 3 numbers above 0.")
    elif z["shape"] == "sphere":
        z["radius"] = _req_num(v, "radius", p + ".radius", 0.0, None, True)
    else:
        z["radius"] = _req_num(v, "radius", p + ".radius", 0.0, None, True)
        z["height"] = _req_num(v, "height", p + ".height", 0.0, None)
        z["axis"] = _opt_int(v, "axis", p + ".axis", 0, 2, 1)
    return z


def _motion_on(part, node):
    for m in part["motions"]:
        if m["node"] == node:
            return m
    return None


def _has_collider(lv, node):
    return any(lv["nodes"][i]["colliders"] and under(lv, i, node) for i in range(node, len(lv["nodes"])))


def _check_signals(lv, part):
    count = len(lv["nodes"])
    for i, t in enumerate(part["triggers"]):
        p = "triggers[%d]" % i
        if t["node"] >= count:
            raise Mistake(p + ".node", "must be the index of a node.")
        if t["when"] in ("touch", "shot") and not _has_collider(lv, t["node"]):
            raise Mistake(p + ".when", "nodes[%d] has no collider to %s" % (t["node"], "touch." if t["when"] == "touch" else "shoot."))
        if t["when"] in ("end", "start") and _motion_on(part, t["node"]) is None:
            raise Mistake(p + ".when", "nodes[%d] has no motion." % t["node"])
    for li in part["listeners"]:
        p = "listeners[%d]" % li["index"]
        if li["node"] >= count:
            raise Mistake(p + ".node", "must be the index of a node.")
        if li["do"] in MOTION_WORDS and _motion_on(part, li["node"]) is None:
            raise Mistake(p + ".do", "nodes[%d] has no motion to play." % li["node"])
        if li["do"] in SOUND_WORDS and _sound_on(part, li["node"]) is None:
            raise Mistake(p + ".do", "nodes[%d] has no sound to play." % li["node"])


def _digest_signals(out, part):
    for t in part["triggers"]:
        line = " trigger %d %s %s > %s %s %s %s" % (t["node"], t["when"], t["in"] or "-", t["send"], _num(t["delay"]), _num(t["repeat"]),
                                                   "once" if t["once"] else "again")
        z = t["zone"]
        if z is not None:
            line += " zone %s %s %s %s %s %d" % (z["shape"], _vec_text(z["center"]), _vec_text(z["size"]) if z["size"] is not None else "-",
                                                 _num(z["radius"]), _num(z["height"]), z["axis"])
        out.append(line)
    for li in part["listeners"]:
        out.append(" listener %d %s > %s" % (li["node"], li["signal"], li["do"]))


# ---------------------------------------------------------------------------------------------- sounds
# (MotionSounds.cs, rule by rule)
MOST_SOUNDS = 64
LOWEST_PITCH, HIGHEST_PITCH = 0.1, 3.0
ROLLOFFS = ["logarithmic", "linear"]
SOUND_WORDS = ["playSound", "stopSound"]
MOST_FILE_BYTES = 160 * 1024 * 1024


def _read_sounds(r, v, part):
    items = _opt_list(v, "sounds", "sounds")
    if len(items) > MOST_SOUNDS:
        raise Mistake("sounds", "a level has at most %d sounds, and this one has %d." % (MOST_SOUNDS, len(items)))
    for i, o in enumerate(items):
        p = "sounds[%d]" % i
        _obj(o, p)
        snd = {"index": i, "node": _req_int(o, "node", p + ".node", 0, INT_MAX), "bytes": 0}
        fv = _need(o, "file", p + ".file")
        if not isinstance(fv, str) or not safe_path(fv) or not fv.lower().endswith((".wav", ".ogg")):
            raise Mistake(p + ".file", "must be a .wav or .ogg file inside the package, with forward slashes.")
        snd["file"] = fv
        snd["playOnLoad"] = _opt_bool(o, "playOnLoad", p + ".playOnLoad", False)
        snd["loop"] = _opt_bool(o, "loop", p + ".loop", False)
        snd["volume"] = f32(_opt_num(o, "volume", p + ".volume", 0.0, 1.0, 1.0))
        snd["pitch"] = f32(_opt_num(o, "pitch", p + ".pitch", LOWEST_PITCH, HIGHEST_PITCH, 1.0))
        snd["spatial"] = f32(_opt_num(o, "spatial", p + ".spatial", 0.0, 1.0, 1.0))
        snd["minDistance"] = f32(_opt_num(o, "minDistance", p + ".minDistance", 0.0, None, 1.0, True))
        snd["maxDistance"] = f32(_opt_num(o, "maxDistance", p + ".maxDistance", 0.0, None, 500.0, True))
        if not snd["maxDistance"] > snd["minDistance"]:
            raise Mistake(p + ".maxDistance", "must be above minDistance, " + _fmt(snd["minDistance"]) + ".")
        rv = o.get("rolloff")
        snd["rolloff"] = ROLLOFFS[0] if rv is None else _enum(rv, p + ".rolloff", ROLLOFFS)
        snd["spread"] = f32(_opt_num(o, "spread", p + ".spread", 0.0, 360.0, 0.0))
        if r.checks_files:
            size = r.file_size(snd["file"])
            if size < 0:
                r.warn(p + ".file", "the file " + snd["file"] + " is missing, so this sound is left out.")
                continue
            if size > MOST_FILE_BYTES:
                r.warn(p + ".file", "the file " + snd["file"] + " is larger than 160 MB, so this sound is left out.")
                continue
            snd["bytes"] = size
        part["sounds"].append(snd)


def _check_sounds(lv, part):
    on = {}
    for snd in part["sounds"]:
        p = "sounds[%d]" % snd["index"]
        if snd["node"] >= len(lv["nodes"]):
            raise Mistake(p + ".node", "must be the index of a node.")
        if snd["node"] in on:
            raise Mistake(p + ".node", "nodes[%d] has a sound already, sounds[%d]." % (snd["node"], on[snd["node"]]))
        on[snd["node"]] = snd["index"]


def _sound_on(part, node):
    for snd in part["sounds"]:
        if snd["node"] == node:
            return snd
    return None


def _digest_sounds(out, part):
    for s in part["sounds"]:
        out.append(" sound %d %s %s %s %s %s %s %s %s %s %s" % (
            s["node"], s["file"], "onload" if s["playOnLoad"] else "-", "loop" if s["loop"] else "-", _num(s["volume"]), _num(s["pitch"]),
            _num(s["spatial"]), _num(s["minDistance"]), _num(s["maxDistance"]), s["rolloff"], _num(s["spread"])))
