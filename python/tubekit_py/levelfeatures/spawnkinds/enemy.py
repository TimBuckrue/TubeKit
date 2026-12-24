"""The spawn kind "enemy": the game's enemies (Sosigs) of a profile, with a team, an idle behavior, a count, and a respawn.

It follows src\\Levels\\Features\\Spawns\\EnemySpawnKind.cs rule by rule, with the same messages.
"""
from ...itempkg import Mistake, _req_text, _enum, _opt_int, _opt_num, _opt_list, _opt_bool, _vec
from . import num, vec, is_content_id

WORD = "enemy"
LABEL = "Enemy"
ORDER = 200

TEAMS = ["auto", "hostile", "friendly", "infected"]
BEHAVIORS = ["guard", "wander", "patrol"]
LOOPS = ["loop", "pingpong"]
MOST_COUNT, MOST_ENEMIES, MOST_POINTS = 8, 64, 32
LEAST_RADIUS, MOST_RADIUS, DEFAULT_RADIUS = 1.0, 50.0, 5.0
LEAST_RESPAWN, MOST_RESPAWN = 5.0, 3600.0


def _word(v, key, p, words, dflt):
    w = v.get(key)
    return dflt if w is None else _enum(w, p + "." + key, words)


def read(r, v, p, s):
    iid = _req_text(v, "id", p + ".id")
    if not is_content_id(iid):
        raise Mistake(p + ".id", "must be a Sosig profile's full content ID that starts with extref://.")
    e = {"id": iid}
    e["team"] = _word(v, "team", p, TEAMS, "auto")
    e["behavior"] = _word(v, "behavior", p, BEHAVIORS, "guard")
    e["count"] = _opt_int(v, "count", p + ".count", 1, MOST_COUNT, 1)
    e["radius"] = _opt_num(v, "radius", p + ".radius", LEAST_RADIUS, MOST_RADIUS, DEFAULT_RADIUS)
    e["loop"] = _word(v, "loop", p, LOOPS, "loop")
    pts = _opt_list(v, "points", p + ".points")
    if len(pts) > MOST_POINTS:
        raise Mistake(p + ".points", "a patrol has at most %d points." % MOST_POINTS)
    e["points"] = [_vec(pt, "%s.points[%d]" % (p, k), 3) for k, pt in enumerate(pts)]
    if e["behavior"] == "patrol" and len(e["points"]) < 2:
        raise Mistake(p + ".points", "a patrol needs at least 2 points.")
    e["respawn"] = _opt_num(v, "respawn", p + ".respawn", 0.0, None, 0.0)
    if e["respawn"] != 0 and (e["respawn"] < LEAST_RESPAWN or e["respawn"] > MOST_RESPAWN):
        raise Mistake(p + ".respawn", "must be 0, or from 5 to 3600.")
    e["neutral"] = _opt_bool(v, "neutral", p + ".neutral", False)
    e["noLoot"] = _opt_bool(v, "noLoot", p + ".noLoot", False)
    s["parts"][WORD] = e
    return True


def check(r, lv, mine):
    n = sum(s["parts"][WORD]["count"] for s in mine)
    if n > MOST_ENEMIES:
        raise Mistake("spawns", "a level has at most %d enemies, counted with count." % MOST_ENEMIES)


def digest(s):
    e = s["parts"].get(WORD)
    if e is None:
        return "-"
    return "%s %s %s %d %s %s [%s] %s %s %s" % (e["id"], e["team"], e["behavior"], e["count"], num(e["radius"]), e["loop"],
                                              " ".join(vec(pt) for pt in e["points"]), num(e["respawn"]),
                                              "1" if e["neutral"] else "0", "1" if e["noLoot"] else "0")

