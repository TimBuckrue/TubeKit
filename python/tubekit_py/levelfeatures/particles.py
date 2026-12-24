"""The level feature "particles": Unity particle systems on a level's nodes, rebuilt in the game.

It follows src\\Levels\\Features\\Particles\\ParticlesFeature.cs rule by rule, with the same messages, and reads by the one
list of modules and fields, particles_spec.py. A node's "particles" is an object of modules. A mistake in it leaves the
particle system out with a warning, and the level is read. The level's limits (systems, particles added up, trails,
collision, sub emitters) are mistakes that leave the level out.
"""
from ..itempkg import Mistake, _obj, _vec, _num, _int, _enum, _is_num, INT_MAX
from . import particles_spec as S

NAME = "particles"
ORDER = 600
LEFT_OUT = "The particle system is left out."
# the action words of a TubeKit On Signal that play and stop the particle system of its node
# (ParticlesFeature.SignalWords): the motion feature's reader accepts them in a level's listeners
DO_PLAY_PARTICLES, DO_STOP_PARTICLES = "playParticles", "stopParticles"
SIGNAL_WORDS = [DO_PLAY_PARTICLES, DO_STOP_PARTICLES]
CURVE_KINDS = ["c", "c2", "k", "k2"]
GRADIENT_KINDS = ["color", "color2", "gradient", "gradient2", "random"]


def _n(x):
    """a number as the digest writes it: the float's value rounded to 5 places (as tests\\levels's num)"""
    import struct
    v = round(struct.unpack("<f", struct.pack("<f", float(x)))[0], 5)
    if v == 0:
        return "0"
    return ("%.5f" % v).rstrip("0").rstrip(".")


def _vs(a):
    return "(" + " ".join(_n(x) for x in a) + ")"


def _number(v, p, lo, hi):
    return _num(v, p, lo, hi, False)


# ---------------------------------------------------------------------------------------------- values
def _curve(v, p, lo, hi=None):
    """a MinMaxCurve: {"c": v}, {"c2": [min, max]}, {"k": keys, "x": multiplier}, or {"k2": [keys, keys], "x": multiplier}.
    hi: its values and its multiplier at most this, as Unity keeps them"""
    _obj(v, p)
    have = [k for k in CURVE_KINDS if v.get(k) is not None]
    if len(have) != 1:
        raise Mistake(p, "must have one of c, c2, k, and k2.")
    kind = have[0]
    if kind == "c":
        return "c(" + _n(_number(v["c"], p + ".c", lo, hi)) + ")", kind
    if kind == "c2":
        a = _vec(v["c2"], p + ".c2", 2)
        for x in a:
            if hi is not None and not lo <= x <= hi:
                raise Mistake(p + ".c2", "must be 2 numbers from %s to %s." % (_n(lo), _n(hi)))
            if lo is not None and x < lo:
                raise Mistake(p + ".c2", "must be 2 numbers, %s or more." % _n(lo))
        return "c2" + _vs(a), kind
    x = 1.0
    if v.get("x") is not None:
        x = _number(v["x"], p + ".x", 0.0 if lo is not None else None, hi)
    if kind == "k":
        return "k" + _keys(v["k"], p + ".k", lo, hi) + "x(" + _n(x) + ")", kind
    two = v["k2"]
    if not isinstance(two, list) or len(two) != 2:
        raise Mistake(p + ".k2", "must be 2 lists of keys.")
    return "k2" + _keys(two[0], p + ".k2[0]", lo, hi) + _keys(two[1], p + ".k2[1]", lo, hi) + "x(" + _n(x) + ")", kind


def _keys(v, p, lo, hi=None):
    if not isinstance(v, list) or not 1 <= len(v) <= S.MAX_KEYS:
        raise Mistake(p, "must be a list of 1 to %d keys." % S.MAX_KEYS)
    out = []
    for k, e in enumerate(v):
        kp = "%s[%d]" % (p, k)
        a = _vec(e, kp, 7)
        if hi is not None and not lo <= a[1] <= hi:
            raise Mistake(kp, "its value must be from %s to %s." % (_n(lo), _n(hi)))
        if lo is not None and a[1] < lo:
            raise Mistake(kp, "its value must be %s or more." % _n(lo))
        if a[6] not in (0, 1, 2, 3):
            raise Mistake(kp, "its weighted mode must be 0, 1, 2, or 3.")
        out.append(_vs(a))
    return "[" + " ".join(out) + "]"


def _color4(v, p):
    a = _vec(v, p, 4)
    if any(x < 0 for x in a) or a[3] > 1:
        raise Mistake(p, "must be 4 numbers, 0 or more, the alpha at most 1.")
    return _vs(a)


def _gradient(v, p):
    _obj(v, p)
    have = [k for k in GRADIENT_KINDS if v.get(k) is not None]
    if len(have) != 1:
        raise Mistake(p, "must have one of color, color2, gradient, gradient2, and random.")
    kind = have[0]
    if kind == "color":
        return "color" + _color4(v["color"], p + ".color")
    if kind == "color2":
        two = v["color2"]
        if not isinstance(two, list) or len(two) != 2:
            raise Mistake(p + ".color2", "must be 2 colors.")
        return "color2" + _color4(two[0], p + ".color2[0]") + _color4(two[1], p + ".color2[1]")
    if kind == "gradient2":
        two = v["gradient2"]
        if not isinstance(two, list) or len(two) != 2:
            raise Mistake(p + ".gradient2", "must be 2 gradients.")
        return "gradient2" + _g(two[0], p + ".gradient2[0]") + _g(two[1], p + ".gradient2[1]")
    return kind + _g(v[kind], p + "." + kind)


def _g(v, p):
    _obj(v, p)
    mode = v.get("mode")
    mode = "Blend" if mode is None else _enum(mode, p + ".mode", S.GRADIENT_MODES)
    out = mode
    for key, n in (("colors", 4), ("alphas", 2)):
        lst = v.get(key)
        if not isinstance(lst, list) or not 1 <= len(lst) <= S.MAX_GRADIENT_KEYS:
            raise Mistake(p + "." + key, "must be a list of 1 to %d keys." % S.MAX_GRADIENT_KEYS)
        parts = []
        for k, e in enumerate(lst):
            kp = "%s.%s[%d]" % (p, key, k)
            a = _vec(e, kp, n)
            if not 0 <= a[0] <= 1 or any(x < 0 for x in a[1:]) or (n == 2 and a[1] > 1):
                raise Mistake(kp, "must be a time from 0 to 1 and " + ("a color, 0 or more." if n == 4 else "an alpha from 0 to 1."))
            parts.append(_vs(a))
        out += "[" + " ".join(parts) + "]"
    return out


def _value(r, kind, v, p):
    """one field's value by its kind: its digest text. Mesh and material are checked against items.json"""
    t = kind[0]
    if t == "bool":
        if not isinstance(v, bool):
            raise Mistake(p, "must be true or false.")
        return "1" if v else "0"
    if t == "num":
        return _n(_number(v, p, kind[1], kind[2]))
    if t == "int":
        return str(_int(v, p, kind[1], kind[2]))
    if t == "enum":
        return _enum(v, p, kind[2])
    if t == "vec2":
        return _vs(_vec(v, p, 2))
    if t == "vec3":
        return _vs(_vec(v, p, 3))
    if t == "curve":
        return _curve(v, p, kind[1], kind[2] if len(kind) > 2 else None)[0]
    if t == "gradient":
        return _gradient(v, p)
    if t == "mesh":
        mid = _int(v, p, 0, INT_MAX)
        m = next((x for x in r.items["meshes"] if x["id"] == mid), None)
        if m is None:
            raise Mistake(p, "items.json has no mesh %d." % mid)
        if m["broken"] is not None:
            raise Mistake(p, m["broken"])
        return str(mid)
    if t == "material":
        if not isinstance(v, str) or not v:
            raise Mistake(p, "must be text.")
        m = next((x for x in r.items["materials"] if x["id"] == v), None)
        if m is None:
            raise Mistake(p, "items.json has no material " + v + ".")
        if m["broken"] is not None:
            raise Mistake(p, m["broken"])
        if m.get("particle") is None:
            raise Mistake(p, "the material " + v + " is not a particle material.")
        return v
    if t == "streams":
        if not isinstance(v, list) or not v:
            raise Mistake(p, "must be a list of vertex streams.")
        seen = []
        for k, e in enumerate(v):
            s = _enum(e, "%s[%d]" % (p, k), S.STREAMS)
            if s in seen:
                raise Mistake("%s[%d]" % (p, k), "names the stream " + s + " twice.")
            seen.append(s)
        return "[" + " ".join(seen) + "]"
    if t == "bursts":
        if not isinstance(v, list) or len(v) > S.MAX_BURSTS:
            raise Mistake(p, "must be a list of at most %d bursts." % S.MAX_BURSTS)
        out = []
        for k, e in enumerate(v):
            bp = "%s[%d]" % (p, k)
            _obj(e, bp)
            if e.get("time") is None:
                raise Mistake(bp + ".time", "is required.")
            if e.get("count") is None:
                raise Mistake(bp + ".count", "is required.")
            time = _number(e["time"], bp + ".time", 0.0, None)
            count = _curve(e["count"], bp + ".count", 0.0)[0]
            cycles = 1 if e.get("cycles") is None else _int(e["cycles"], bp + ".cycles", 0, INT_MAX)
            interval = 0.01 if e.get("interval") is None else _number(e["interval"], bp + ".interval", 0.0, None)
            prob = 1.0 if e.get("probability") is None else _number(e["probability"], bp + ".probability", 0.0, 1.0)
            out.append("(" + _n(time) + " " + count + " " + str(cycles) + " " + _n(interval) + " " + _n(prob) + ")")
        return "[" + " ".join(out) + "]"
    raise ValueError("unknown kind " + t)


def _sub_emitters(v, p, subs):
    if not isinstance(v, list) or not v:
        raise Mistake(p, "must be a list of sub emitters.")
    out = []
    for k, e in enumerate(v):
        sp = "%s[%d]" % (p, k)
        _obj(e, sp)
        if e.get("node") is None:
            raise Mistake(sp + ".node", "is required.")
        node = _int(e["node"], sp + ".node", 0, INT_MAX)
        if e.get("type") is None:
            raise Mistake(sp + ".type", "is required.")
        typ = _enum(e["type"], sp + ".type", S.SUB_TYPES)
        inherit = []
        lst = e.get("inherit")
        if lst is not None:
            if not isinstance(lst, list):
                raise Mistake(sp + ".inherit", "must be a list.")
            for j, x in enumerate(lst):
                s = _enum(x, "%s.inherit[%d]" % (sp, j), S.SUB_INHERIT)
                if s in inherit:
                    raise Mistake("%s.inherit[%d]" % (sp, j), "names " + s + " twice.")
                inherit.append(s)
        prob = 1.0 if e.get("probability") is None else _number(e["probability"], sp + ".probability", 0.0, 1.0)
        subs.append((node, sp + ".node"))
        out.append("(" + str(node) + " " + typ + " [" + " ".join(inherit) + "] " + _n(prob) + ")")
    return "[" + " ".join(out) + "]"


# ---------------------------------------------------------------------------------------------- a system
def _system(r, v, p):
    _obj(v, p)
    for name, why in S.REFUSED.items():
        if v.get(name) is not None:
            raise Mistake(p + "." + name, why + ".")
    sysd = {"modules": [], "maxParticles": 1000, "trails": False, "collision": False, "subs": []}
    kinds = {}
    values = {}
    for m in S.MODULES:
        mv = v.get(m)
        mp = p + "." + m
        if mv is None:
            if m in S.REQUIRED:
                raise Mistake(mp, "is required.")
            continue
        if m == "subEmitters":
            sysd["modules"].append((m, [("list", _sub_emitters(mv, mp, sysd["subs"]))]))
            continue
        _obj(mv, mp)
        got = []
        for name, kind in S.FIELDS[m]:
            fv = mv.get(name)
            if fv is None:
                continue
            fp = mp + "." + name
            text = _value(r, kind, fv, fp)
            if kind[0] == "curve":
                kinds[(m, name)] = _curve(fv, fp, kind[1], kind[2] if len(kind) > 2 else None)[1]
            values[(m, name)] = fv
            got.append((name, text))
        for name, kind in S.FIELDS[m]:
            if kind[0] == "mesh" and (m, name) not in values:
                field, value = kind[1]
                if values.get((m, field)) == value:
                    raise Mistake(mp + "." + name, "is required when " + field + " is " + value + ".")
            if kind[0] == "material" and kind[1] and (m, name) not in values:
                raise Mistake(mp + "." + name, "is required.")
        sysd["modules"].append((m, got))
    for m, names in S.SAME_MODE:
        have = [kinds[(m, n)] for n in names if (m, n) in kinds]
        if len(set(have)) > 1:
            raise Mistake(p + "." + m, ", ".join(names[:-1]) + ", and " + names[-1] + " must be curves of one kind.")
    if v.get("trails") is not None:
        sysd["trails"] = True
        if ("renderer", "trailMaterial") not in values:
            raise Mistake(p + ".renderer.trailMaterial", "is required when the system has trails.")
    sysd["collision"] = v.get("collision") is not None
    if ("main", "maxParticles") in values:
        sysd["maxParticles"] = int(values[("main", "maxParticles")])
    return sysd


def read_node(r, v, p, index, lv, n):
    n["parts"][NAME] = None
    pv = v.get("particles")
    if pv is None:
        return
    # Unity has one renderer on a GameObject: a mesh's, or the particles'
    if n["mesh"] is not None or n["primitive"] is not None:
        r.warn(p + ".particles", "a node with a mesh or a primitive cannot have a particle system. " + LEFT_OUT)
        return
    try:
        sysd = _system(r, pv, p + ".particles")
    except Mistake as m:
        r.warn(m.path, m.what + " " + LEFT_OUT)
        return
    sysd["path"] = p + ".particles"
    n["parts"][NAME] = sysd


def check_level(r, lv):
    nodes = lv["nodes"]
    # a sub emitter names another node of the level with a particle system: else its system is left out
    for i, n in enumerate(nodes):
        s = n["parts"].get(NAME)
        if s is None:
            continue
        for node, path in s["subs"]:
            if node == i or node >= len(nodes) or nodes[node]["parts"].get(NAME) is None:
                r.warn(path, "names no other node with a particle system. " + LEFT_OUT)
                n["parts"][NAME] = None
                break
    systems = particles = trails = collision = subs = 0
    for n in nodes:
        s = n["parts"].get(NAME)
        if s is None:
            continue
        systems += 1
        particles += s["maxParticles"]
        trails += 1 if s["trails"] else 0
        collision += 1 if s["collision"] else 0
        subs += len(s["subs"])
        if systems > S.MAX_SYSTEMS:
            raise Mistake(s["path"], "the level has more than %d particle systems." % S.MAX_SYSTEMS)
        if particles > S.MAX_LEVEL_PARTICLES:
            raise Mistake(s["path"], "the level's particle systems have more than %d particles in all (their maxParticles added up)." % S.MAX_LEVEL_PARTICLES)
        if trails > S.MAX_TRAILS:
            raise Mistake(s["path"], "more than %d particle systems of the level have trails." % S.MAX_TRAILS)
        if collision > S.MAX_COLLISION:
            raise Mistake(s["path"], "more than %d particle systems of the level have collision." % S.MAX_COLLISION)
        if subs > S.MAX_SUB_EMITTERS:
            raise Mistake(s["path"], "the level has more than %d sub emitters." % S.MAX_SUB_EMITTERS)


def digest_node(n):
    s = n["parts"].get(NAME)
    if s is None:
        return None
    return "particles " + ";".join(m + "{" + ",".join(f + "=" + t for f, t in got) + "}" for m, got in s["modules"])
