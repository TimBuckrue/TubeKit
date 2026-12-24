"""The level feature "spawns": what the game places in a level when it loads, or when a signal starts it.

It follows src\\Levels\\Features\\Spawns\\SpawnsFeature.cs rule by rule, with the same messages. A level's "spawns" is a
list of at most 256. Each has "kind" (a kind of python\\tubekit_py\\levelfeatures\\spawnkinds), "pos", "rot",
"starts" ("load" or "signal"), "node" (required with "signal"), and its kind's own fields. A kind this validator does
not know is left out with a warning.
"""
from ..itempkg import Mistake, _obj, _req_text, _req_vec, _opt_rot, _enum, _int, _opt_list, INT_MAX
from . import spawnkinds
from .spawnkinds import vec

NAME = "spawns"
ORDER = 400
MOST_SPAWNS = 256
STARTS_ON_LOAD, STARTS_ON_SIGNAL = "load", "signal"
START_WORDS = [STARTS_ON_LOAD, STARTS_ON_SIGNAL]
# the action word of a TubeKit On Signal that starts the spawns waiting on its node (SpawnsFeature.SignalWords): the
# motion feature's reader accepts it in a level's listeners
DO_SPAWN = "spawn"
SIGNAL_WORDS = [DO_SPAWN]


def read_level(r, v, lv):
    part = {"list": []}
    lv["parts"][NAME] = part
    items = _opt_list(v, "spawns", "spawns")
    if len(items) > MOST_SPAWNS:
        raise Mistake("spawns", "a level has at most %d spawns." % MOST_SPAWNS)
    for k, sv in enumerate(items):
        s = _spawn(r, sv, k)
        if s is not None:
            part["list"].append(s)


def _spawn(r, v, index):
    p = "spawns[%d]" % index
    _obj(v, p)
    word = _req_text(v, "kind", p + ".kind")
    kind = spawnkinds.of(word)
    if kind is None:
        r.warn(p + ".kind", "\"" + word + "\" is not a kind of spawn this TubeKit knows, so the spawn is left out.")
        return None
    s = {"index": index, "kind": kind.WORD, "node": None, "starts": STARTS_ON_LOAD, "parts": {}}
    s["pos"] = _req_vec(v, "pos", p + ".pos", 3)
    s["rot"] = _opt_rot(v, "rot", p + ".rot", [0.0, 0.0, 0.0, 1.0])
    if v.get("starts") is not None:
        s["starts"] = _enum(v["starts"], p + ".starts", START_WORDS)
    if v.get("node") is not None:
        s["node"] = _int(v["node"], p + ".node", 0, INT_MAX)
    elif s["starts"] == STARTS_ON_SIGNAL:
        raise Mistake(p + ".node", "is required when starts is signal.")
    return s if kind.read(r, v, p, s) else None


def check_level(r, lv):
    spawns = lv["parts"][NAME]["list"]
    for s in spawns:
        if s["node"] is not None and s["node"] >= len(lv["nodes"]):
            raise Mistake("spawns[%d].node" % s["index"], "the level has no node %d." % s["node"])
    for kind in spawnkinds.ALL:
        check = getattr(kind, "check", None)
        if check is not None:
            check(r, lv, [s for s in spawns if s["kind"] == kind.WORD])


def digest(lv):
    spawns = lv["parts"][NAME]["list"]
    if not spawns:
        return None
    out = [str(len(spawns))]
    for s in spawns:
        kind = spawnkinds.of(s["kind"])
        out.append("%d %s %s %s %s %s %s" % (s["index"], s["kind"], str(s["node"]) if s["node"] is not None else "-", s["starts"],
                                           vec(s["pos"]), vec(s["rot"]), kind.digest(s)))
    return "; ".join(out)

