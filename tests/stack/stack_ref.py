"""A Python reference of a template magazine's stack rule (src\\Items\\Backend\\Templates\\MagazineStack.cs), written
apart from it in doubles: what a package changes on the template's round list, format 4's top steps, and how the game
places a round list's rounds, dummy rounds, and follower for a number of rounds loaded. tests\\stack\\make_vectors.py
pins its answers in tests\\stack\\vectors\\stack.json, and test_stack.py holds the C# rule to the same numbers.

A column is a dict with the keys of make_vectors.COLUMN. A package's magazine is a dict: capacity, visibleRounds (int or
None), and stack (None, or spacing, straight, curveRadius, straighten, perRoundPos, perRoundRot, topPos, topRot,
topAnyFit, lean, topSteps). Rotations are [x, y, z, w], places [x, y, z].
"""
import copy
import math


# ---- math --------------------------------------------------------------------------------------------------------
def qmul(a, b):
    ax, ay, az, aw = a
    bx, by, bz, bw = b
    return [aw * bx + ax * bw + ay * bz - az * by, aw * by + ay * bw + az * bx - ax * bz,
            aw * bz + az * bw + ax * by - ay * bx, aw * bw - ax * bx - ay * by - az * bz]


def conj(q):
    return [-q[0], -q[1], -q[2], q[3]]


def rotate(q, v):
    r = qmul(qmul(q, [v[0], v[1], v[2], 0.0]), conj(q))
    return r[:3]


def add(a, b):
    return [a[0] + b[0], a[1] + b[1], a[2] + b[2]]


def sub(a, b):
    return [a[0] - b[0], a[1] - b[1], a[2] - b[2]]


def scale(a, k):
    return [a[0] * k, a[1] * k, a[2] * k]


def cross(a, b):
    return [a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0]]


def norm(q):
    m = math.sqrt(sum(x * x for x in q))
    return [0.0, 0.0, 0.0, 1.0] if m < 1e-6 else [x / m for x in q]


def angle_axis(radians, axis):
    ln = math.sqrt(sum(x * x for x in axis))
    if ln < 1e-6:
        return [0.0, 0.0, 0.0, 1.0]
    s = math.sin(radians / 2) / ln
    return [axis[0] * s, axis[1] * s, axis[2] * s, math.cos(radians / 2)]


# ---- the package ------------------------------------------------------------------------------------------------
def steps_refusal(c):
    a = c["arrangement"]
    if a not in (0, 1):
        name = {2: "DoubleColumnDoubleFeed", 3: "Custom"}.get(a, str(a))
        return f"its stack is {name}, and top steps take one column or two that feed from the middle"
    if c["roundLength"]:
        return "its rounds are spaced by their length"
    if c["curvature"] != 0:
        return "its stack curves, and top steps take a straight stack"
    w = min(abs(c["perRoundRot"][3]), 1.0)
    if w <= 1 - 1e-6 and math.degrees(2 * math.acos(w)) > 0.01:
        return "its stack turns once per round, and top steps take a straight stack"
    if sum(x * x for x in c["axis"]) < 1e-8:
        return "its stack has no direction"
    return None


def move_top(c, top_pos, top_rot):
    old_pos, old_rot = c["topPos"], c["topRot"]
    new_pos = list(top_pos) if top_pos is not None else list(old_pos)
    new_rot = norm(top_rot) if top_rot is not None else list(old_rot)
    turn = qmul(new_rot, conj(old_rot))

    def P(p):
        return add(new_pos, rotate(turn, sub(p, old_pos)))
    c["topPos"] = P(old_pos)
    c["topRot"] = qmul(turn, old_rot)
    c["axis"] = rotate(turn, c["axis"])
    c["curveAxis"] = rotate(turn, c["curveAxis"])
    if c["followerRestPos"] is None:
        return
    if c["followerParentPos"] is None:
        c["followerRestPos"] = P(c["followerRestPos"])
        c["followerRestRot"] = qmul(turn, c["followerRestRot"])
        return
    pp, pr = c["followerParentPos"], c["followerParentRot"]
    root_pos = add(pp, rotate(pr, c["followerRestPos"]))
    root_rot = qmul(pr, c["followerRestRot"])
    c["followerRestPos"] = rotate(conj(pr), sub(P(root_pos), pp))
    c["followerRestRot"] = qmul(conj(pr), qmul(turn, root_rot))


def lean(c, degrees):
    """format 9: the stack's direction and its bend's direction turned toward the top round's forward, about the top
    round; the rounds keep their turn. False, and nothing changed, when the stack runs along the round"""
    if degrees == 0:
        return True
    forward = rotate(c["topRot"], [0.0, 0.0, 1.0])
    side = cross(c["axis"], forward)
    al = math.sqrt(sum(x * x for x in c["axis"]))
    sl = math.sqrt(sum(x * x for x in side))
    if al < 1e-6 or sl < al * 0.01:
        return False
    turn = angle_axis(math.radians(degrees), side)
    c["axis"] = rotate(turn, c["axis"])
    c["curveAxis"] = rotate(turn, c["curveAxis"])
    return True


def apply(template, m, own_fit):
    """the column as the package leaves it, whether a top round of the package's was ignored, and why top steps are not used"""
    c = copy.deepcopy(template)
    old = c["capacity"]
    cap = m["capacity"] if m.get("capacity") is not None else old
    s = m.get("stack")
    if s is None:
        if cap > old and c["curvature"] != 0:
            pitch = c["spacing"] * 0.57 if c["arrangement"] in (1, 2) else c["spacing"]
            c["straight"] += (cap - old) * pitch
    else:
        if s.get("spacing") is not None:
            c["spacing"] = s["spacing"]
        if s.get("straight") is not None:
            c["straight"] = s["straight"]
        if s.get("straighten"):
            c["curvature"] = 0.0
        elif s.get("curveRadius") is not None and s["curveRadius"] > 0:
            c["curvature"] = (-1.0 if c["curvature"] < 0 else 1.0) / s["curveRadius"]
        if s.get("perRoundPos") is not None:
            c["perRoundPos"] = list(s["perRoundPos"])
        if s.get("perRoundRot") is not None:
            c["perRoundRot"] = norm(s["perRoundRot"])
    vis = m.get("visibleRounds")
    c["visibleRounds"] = vis if vis is not None else (cap if c["visibleRounds"] >= old else min(c["visibleRounds"], cap))
    c["capacity"] = cap
    top_ignored, steps_no = False, None
    if s is not None and (s.get("topPos") is not None or s.get("topRot") is not None):
        if not own_fit and not s.get("topAnyFit"):
            top_ignored = True
        else:
            move_top(c, s.get("topPos"), s.get("topRot"))
    if s is not None and s.get("lean") is not None:
        lean(c, s["lean"])
    c["topSteps"] = None
    if s is not None and s.get("topSteps") is not None:
        steps_no = steps_refusal(c)
        if steps_no is None:
            c["topSteps"] = list(s["topSteps"])
    return c, top_ignored, steps_no


# ---- top steps ----------------------------------------------------------------------------------------------------
def game_length(c, k):
    d = c["spacing"]
    if c["arrangement"] == 0:
        return k * d
    full = math.radians(c["doubleAngle"])
    s, n = c["straightRounds"], c["blendRounds"]
    total = 0.0
    for j in range(k):
        if j <= s:
            a = 0.0
        elif n + s < j:
            a = full
        else:
            a = full * (j - s) / (n + 1)
        total += d * math.cos(a)
    return total


def step_move(c, k):
    steps = c["topSteps"]
    if k <= 0:
        return 0.0
    m = min(k, len(steps))
    mine = sum(steps[:m])
    if k > len(steps):
        mine += game_length(c, k) - game_length(c, len(steps))
    return mine - game_length(c, k)


# ---- the game's placing -------------------------------------------------------------------------------------------
def bend(dist, c):
    k = c["curvature"]
    if k == 0:
        return scale(c["axis"], dist), [0.0, 0.0, 0.0, 1.0]
    r = 1.0 / k
    ang = dist / r
    pos = add(scale(c["curveAxis"], r * (math.cos(ang) - 1)), scale(c["axis"], r * math.sin(ang)))
    return pos, angle_axis(ang, cross(c["curveAxis"], c["axis"]))


def per_round(i, c, pos, rot):
    if i < 1:
        return pos, rot
    sp, sr = c["perRoundPos"], c["perRoundRot"]
    if sum(x * x for x in sp) < 1e-10 and sr[3] > 1 - 1e-6:
        return pos, rot
    if sr[3] > 0.999999:
        return add(pos, rotate(rot, scale(sp, i))), rot
    for _ in range(i):
        pos = add(pos, rotate(rot, sp))
        rot = qmul(rot, sr)
    return pos, rot


def places(c, loaded):
    """{"rounds": [[pos, rot]], "dummies": [[pos, rot]], "follower": [pos, rot] or None}, or None for places of its own"""
    if c["arrangement"] not in (0, 1, 2):
        return None
    n = max(0, loaded)
    dummies = max(0, c["dummies"])
    first = max(n, c["dummyStart"]) if dummies > 0 else n
    total = first + dummies
    vis = max(0, c["visibleRounds"])
    shown = min(n, vis)
    rounds = [None] * shown
    dum = [[[0.0, 0.0, 0.0], [0.0, 0.0, 0.0, 1.0]] for _ in range(dummies)]
    moves = c["followerMoves"] and c["followerRestPos"] is not None
    follower = [list(c["followerRestPos"]), list(c["followerRestRot"])] if moves else None
    if total < 1:
        return {"rounds": rounds, "dummies": dum, "follower": follower}
    d = c["spacing"]
    full = math.radians(c["doubleAngle"])
    across = cross(c["curveAxis"], c["axis"])
    bpos, brot = [0.0, 0.0, 0.0], [0.0, 0.0, 0.0, 1.0]
    s = 0.0
    for i in range(total):
        if c["arrangement"] == 1:
            st, bl = c["straightRounds"], c["blendRounds"]
            a = 0.0 if i <= st else (full if bl + st < i else full * (i - st) / (bl + 1))
        elif c["arrangement"] == 2:
            a = full
        else:
            a = 0.0
        if i < vis or i == total - 1 or i >= first:
            if c["straight"] < s:
                bpos, brot = bend(s - c["straight"], c)
            along = min(s, c["straight"])
            pos = add(add(c["topPos"], bpos), scale(c["axis"], along))
            rot = qmul(brot, c["topRot"])
            if c["arrangement"] != 0:
                half = d * math.sin(a) / 2
                plus = ((total % 2) != (1 if c["startSide"] else 0)) != (i % 2 == 1)
                pos = add(pos, scale(across, half if plus else -half))
            pos, rot = per_round(i, c, pos, rot)
            if i < first:
                if i < shown:
                    rounds[i] = [pos, rot]
            else:
                dum[i - first] = [pos, rot]
        step = d if c["arrangement"] == 0 else d * math.cos(a)
        after = s + step
        if i < total - 1:
            s = after
    if moves:
        rest_pos, rest_rot = c["followerRestPos"], c["followerRestRot"]
        fp = add(rest_pos, c["followerPosePos"])
        fr = qmul(c["followerPoseRot"], rest_rot)
        ln = s
        if c["followerByLastRound"] or c["followerOffset"] != 0:
            ln = (after if c["followerByLastRound"] else s) + c["followerOffset"]
            if c["straight"] < ln:
                bpos, brot = bend(ln - c["straight"], c)
        along = min(ln, c["straight"])
        to_top = sub(c["topPos"], rest_pos)
        turned = rotate(brot, to_top)
        follower = [sub(add(add(fp, bpos), scale(c["axis"], along)), sub(turned, to_top)), qmul(brot, fr)]
    if c.get("topSteps") is not None and steps_refusal(c) is None:
        for k in range(1, shown):
            rounds[k][0] = add(rounds[k][0], scale(c["axis"], step_move(c, k)))
        for j in range(dummies):
            dum[j][0] = add(dum[j][0], scale(c["axis"], step_move(c, first + j)))
        last = first + dummies - 1
        if moves and last >= 1:
            follower[0] = add(follower[0], scale(c["axis"], step_move(c, last)))
    return {"rounds": rounds, "dummies": dum, "follower": follower}
