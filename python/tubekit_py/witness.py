"""A converted magazine's witness holes: found in the model, counted, and read against the stack the game draws.

The game draws a magazine's rounds from its top round down the stack (Magazine.CalcRoundPoses). Its first steps are
longer than the ones below in a stack of two columns that feeds from the middle: a whole spacing after the top round,
then a blend into the columns. A first-game model's holes were cut for the model's own stack, which starts closer under
its top round, so through them the game's stack reads high. Item package format 4's magazine.stack.topSteps draws the
rounds just below the top at steps of the package's own (docs\\ITEM_PACKAGE.md). This module finds the holes and works
out the steps and the spacing that make them read right, and reads them as the game would draw them, to check.

Every place is in the magazine's own frame, in meters. "Along the stack" is the distance from the top round's case head
down the stack's direction. A round shows through a hole when the line through the hole's middle, along the hole, passes
within the round's radius of its axis, between its case head and its tip.

Pure Python, no other package: it runs on RETUBED's own Python."""
import math

CELL = 0.00025          # the raster's cell: 0.25 mm
MIN_AREA = 0.5e-6       # a hole's area: 0.5 mm2 to 60 mm2, as round as a circle within the limits below
MAX_AREA = 60e-6
SIDES = ("+x", "-x", "+z", "-z")


def _sub(a, b):
    return [a[i] - b[i] for i in range(3)]


def _dot(a, b):
    return sum(a[i] * b[i] for i in range(3))


def _cross(a, b):
    return [a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0]]


def _norm(a):
    n = math.sqrt(_dot(a, a)) or 1.0
    return [x / n for x in a]


# ---------------------------------------------------------------------------------------------- finding the holes
def find_holes(tris):
    """the small round holes through a magazine body's walls: tris are the body's triangles, three points each, in the
    magazine's frame. Each wall (the side of each axis x and z) is drawn flat as seen along that axis, from the
    triangles on that side of the body's middle, and a hole is a small round patch no triangle covers, closed in on every
    side. Returns [{"side": "+x", "pos": [x, y, z], "radius": r, "inward": [dx, dy, dz]}], with pos on the wall's outside"""
    pts = [p for t in tris for p in t]
    if not pts:
        return []
    lo = [min(p[i] for p in pts) for i in range(3)]
    hi = [max(p[i] for p in pts) for i in range(3)]
    mid = [(lo[i] + hi[i]) / 2 for i in range(3)]
    out = []
    for side in SIDES:
        axis = 0 if side[1] == "x" else 2
        sign = 1.0 if side[0] == "+" else -1.0
        # the two axes the wall is drawn in: (y, z) for an x side, (x, y) for a z side
        a, b = (1, 2) if axis == 0 else (0, 1)
        margin = 0.001
        wall = [t for t in tris if all(sign * (p[axis] - mid[axis]) > margin for p in t)]
        if not wall:
            continue
        for (ca, cb), r in _raster_holes([[(p[a], p[b]) for p in t] for t in wall]):
            near = [p[axis] for t in wall for p in t if (p[a] - ca) ** 2 + (p[b] - cb) ** 2 < (r + 0.003) ** 2]
            outer = max(near, key=lambda v: sign * v) if near else hi[axis] if sign > 0 else lo[axis]
            pos = [0.0, 0.0, 0.0]
            pos[a], pos[b], pos[axis] = ca, cb, outer
            inward = [0.0, 0.0, 0.0]
            inward[axis] = -sign
            out.append({"side": side, "pos": pos, "radius": r, "inward": inward})
    return out


def _raster_holes(tris2):
    """((u, v), radius) of each round patch of a flat drawing of triangles that no triangle covers and that does not
    reach the drawing's edge"""
    us = [p[0] for t in tris2 for p in t]
    vs = [p[1] for t in tris2 for p in t]
    u0, v0 = min(us) - 2 * CELL, min(vs) - 2 * CELL
    nu = int((max(us) - u0) / CELL) + 3
    nv = int((max(vs) - v0) / CELL) + 3
    if nu * nv > 4_000_000:
        return []
    cover = bytearray(nu * nv)
    for t in tris2:
        (x1, y1), (x2, y2), (x3, y3) = t
        area = (x2 - x1) * (y3 - y1) - (x3 - x1) * (y2 - y1)
        if abs(area) < 1e-12:
            continue                    # a triangle seen edge on: a hole's own wall
        i0 = max(0, int((min(x1, x2, x3) - u0) / CELL))
        i1 = min(nu - 1, int((max(x1, x2, x3) - u0) / CELL) + 1)
        j0 = max(0, int((min(y1, y2, y3) - v0) / CELL))
        j1 = min(nv - 1, int((max(y1, y2, y3) - v0) / CELL) + 1)
        s = 1.0 if area > 0 else -1.0
        for j in range(j0, j1 + 1):
            y = v0 + (j + 0.5) * CELL
            row = j * nu
            for i in range(i0, i1 + 1):
                x = u0 + (i + 0.5) * CELL
                if (s * ((x2 - x1) * (y - y1) - (y2 - y1) * (x - x1)) >= 0 and s * ((x3 - x2) * (y - y2) - (y3 - y2) * (x - x2)) >= 0
                        and s * ((x1 - x3) * (y - y3) - (y1 - y3) * (x - x3)) >= 0):
                    cover[row + i] = 1
    # what no triangle covers, in patches; a patch that reaches the edge is outside the wall
    seen = bytearray(nu * nv)
    found = []
    for start in range(nu * nv):
        if cover[start] or seen[start]:
            continue
        stack, cells, edge = [start], [], False
        seen[start] = 1
        while stack:
            c = stack.pop()
            cells.append(c)
            i, j = c % nu, c // nu
            if i == 0 or j == 0 or i == nu - 1 or j == nv - 1:
                edge = True
            for d in (c - 1, c + 1, c - nu, c + nu):
                if 0 <= d < nu * nv and not cover[d] and not seen[d] and abs(d % nu - i) <= 1:
                    seen[d] = 1
                    stack.append(d)
        if edge:
            continue
        area = len(cells) * CELL * CELL
        if not MIN_AREA <= area <= MAX_AREA:
            continue
        ii = [c % nu for c in cells]
        jj = [c // nu for c in cells]
        w, h = (max(ii) - min(ii) + 1) * CELL, (max(jj) - min(jj) + 1) * CELL
        if max(w, h) > 2.0 * min(w, h) or area < 0.55 * w * h:
            continue                    # long or ragged: a slot or a seam, not a hole
        found.append(((u0 + (sum(ii) / len(ii) + 0.5) * CELL, v0 + (sum(jj) / len(jj) + 0.5) * CELL), math.sqrt(area / math.pi)))
    return found


# ---------------------------------------------------------------------------------------------- counting them
def along(holes, top, down):
    """each hole's distance along the stack from the top round's case head, in a new list of (distance, hole),
    top first"""
    return sorted(((_dot(_sub(h["pos"], top), down), h) for h in holes), key=lambda x: x[0])


def counts(dists, capacity):
    """the round count each hole stands for, top first, and the length one more round adds along the stack: the
    bottom hole is the full magazine's, and each gap is a whole number of rounds. The pitch is the one that fits the
    gaps best and makes the full stack about as long as the top round's distance to the bottom hole. None when the
    holes do not fit one pitch"""
    if len(dists) < 2 or not capacity:
        return None
    gaps = [dists[i + 1] - dists[i] for i in range(len(dists) - 1)]
    if min(gaps) <= 0.0005:
        return None
    best = None
    for m in (1, 2, 3):
        p = min(gaps) / m
        k = [max(1, int(round(g / p))) for g in gaps]
        p = sum(gaps) / sum(k)
        if max(abs(g - n * p) for g, n in zip(gaps, k)) > 0.2 * p:
            continue
        labels = [capacity]
        for n in reversed(k):
            labels.insert(0, labels[0] - n)
        if labels[0] < 1:
            continue
        # the bottom hole's distance against the stack of the full magazine at this pitch
        miss = abs(dists[-1] - (capacity - 1) * p)
        if best is None or miss < best[0]:
            best = (miss, labels, p)
    return None if best is None else (best[1], best[2])


# ---------------------------------------------------------------------------------------------- the game's stack
def template_stack(rows, spacing):
    """from a magazine sheet's first round list (top first) and its spacing: (down, across, factors) where down is
    the stack's direction, across the direction its columns step to, and factors[k] = (cos, sin) of round k's column
    angle, the last repeating. None without four rounds"""
    if not rows or len(rows) < 4 or not spacing:
        return None
    p = [r["pos"] for r in rows]
    n = len(p)
    down = _norm(_sub(p[n - 1], p[n - 3]))
    across_v = _sub(_sub(p[n - 1], p[n - 2]), [down[i] * _dot(_sub(p[n - 1], p[n - 2]), down) for i in range(3)])
    across = _norm(across_v) if _dot(across_v, across_v) > 1e-12 else [1.0, 0.0, 0.0]
    if across[0] < 0:
        across = [-x for x in across]
    factors = []
    for k in range(n - 1):
        step = _sub(p[k + 1], p[k])
        c = max(-1.0, min(1.0, _dot(step, down) / spacing))
        factors.append((c, math.sqrt(max(0.0, 1.0 - c * c))))
    # the across offset of the bottom round of this list: its side for any count (the game keeps the bottom round's side)
    bottom = 1.0 if _dot(_sub(p[n - 1], p[0]), across) >= 0 else -1.0
    return {"down": down, "across": across, "factors": factors, "bottom": bottom, "regular": factors[-1]}


def game_lengths(st, spacing, n):
    """the game's distance along the stack from the top round to each of n rounds"""
    out, total = [], 0.0
    for k in range(n):
        out.append(total)
        f = st["factors"][k] if k < len(st["factors"]) else st["regular"]
        total += spacing * f[0]
    return out


def drawn_lengths(st, spacing, n, steps=None):
    """the distance along the stack of each of n rounds as TubeKit draws them: the game's, or with top steps the steps
    added up for the first rounds, then the game's steps from there"""
    g = game_lengths(st, spacing, max(n, len(steps or []) + 1))
    if not steps:
        return g[:n]
    out = []
    for k in range(n):
        if k <= len(steps):
            out.append(sum(steps[:k]))
        else:
            out.append(sum(steps) + g[k] - g[len(steps)])
    return out


def rounds(st, top, down, spacing, count, steps=None):
    """the case heads of a magazine holding count rounds, top first, as the game places them across"""
    ls = drawn_lengths(st, spacing, count, steps)
    out = []
    for k in range(count):
        f = st["factors"][k] if k < len(st["factors"]) else st["regular"]
        side = st["bottom"] * (1 if (count - 1 - k) % 2 == 0 else -1)
        off = side * spacing * f[1] / 2
        out.append([top[i] + down[i] * ls[k] + st["across"][i] * off for i in range(3)])
    return out


def shows(hole, heads, axis, radius, length):
    """true when a round shows through the hole: the line along the hole through its middle passes within the round's
    radius of the axis of a round, between its case head and its tip"""
    o, d = hole["pos"], hole["inward"]
    for h in heads:
        # closest points of the hole's line and the round's axis
        w = _sub(o, h)
        a, b, c = _dot(d, d), _dot(d, axis), _dot(axis, axis)
        e, f = _dot(d, w), _dot(axis, w)
        den = a * c - b * b
        if abs(den) < 1e-12:
            continue
        s = (b * f - c * e) / den
        t = (a * f - b * e) / den
        if not 0.0 <= t <= length:
            continue
        p1 = [o[i] + d[i] * s for i in range(3)]
        p2 = [h[i] + axis[i] * t for i in range(3)]
        if _dot(_sub(p1, p2), _sub(p1, p2)) < radius * radius:
            return True
    return False


def reading(holes, labels, st, top, down, axis, spacing, capacity, radius, length, steps=None):
    """for each fill from empty to full: (the fill, the labels of the holes that show a round, the labels that should)"""
    out = []
    for n in range(capacity + 1):
        heads = rounds(st, top, down, spacing, n, steps)
        got = sorted(lb for h, lb in zip(holes, labels) if shows(h, heads, axis, radius, length))
        want = sorted(lb for lb in labels if lb <= n)
        out.append((n, got, want))
    return out


def plan(holes, capacity, st, top, down, axis, spacing, radius, length):
    """the spacing and the top steps that make the holes read right, or None when the holes cannot be counted or
    already read right. Returns {"labels", "pitch", "spacing", "steps", "right", "before", "of"}: right and before are
    the fills that read right with and without the steps, of the fills from empty to full.

    With the holes' count from counts(), the bottom round of a magazine holding n rounds sits where its edge falls
    halfway between hole n and the next round's place (its middle radius - pitch / 2 above hole n), so hole n shows it
    and the next does not. A hole on the side the bottom round is not on sees the round above it, one pitch higher.
    The game's regular step becomes the holes' pitch, by the spacing. The top steps place the rounds from the top down
    to the bottom round of the fill one short of the first hole's count: evenly, but never more than a quarter pitch
    under the line, and the last step down to it takes the rest"""
    dl = along(holes, top, down)
    got = counts([x[0] for x in dl], capacity)
    if got is None:
        return None
    labels, pitch = got
    hs = [x[1] for x in dl]
    reg_cos = st["regular"][0]
    if reg_cos <= 0.05:
        return None
    before = sum(1 for n, g, w in reading(hs, labels, st, top, down, axis, spacing, capacity, radius, length) if g == w)
    # the line of the holes: distance = a + (n - 1) * pitch, fitted
    ds = [x[0] for x in dl]
    a = sum(d - (lb - 1) * pitch for d, lb in zip(ds, labels)) / len(ds)
    side_x = [h["side"] for h in hs if h["side"][1] == "x"]
    other = bool(side_x) and all((s[0] == "+") != (st["bottom"] > 0) for s in side_x)
    lift = radius - pitch / 2.0
    offset = a - lift + (pitch if other else 0.0)          # where round k sits: offset + k * pitch
    trans = next((k for k in range(len(st["factors"])) if abs(st["factors"][k][0] - reg_cos) < 0.02), len(st["factors"]))
    # the first fill the holes tell apart is one short of the first hole's count: its bottom round, and every one
    # below, sits on the line (on the side the holes do not see, the round above it does)
    first = min(labels) - (3 if other else 2)
    m = max(1, trans, first + 1)
    if m > capacity - 1:
        return None
    end = offset + m * pitch
    if end <= 0.0005 * m:
        return None
    new_spacing = pitch / reg_cos
    if m == 1:
        steps = [round(end, 6)]
    else:
        # the rounds above the last step evenly, but never lower than a quarter pitch under the line, so the round one
        # short of the first hole's count keeps clear of it; the last step takes the rest
        c = min(end * (m - 1) / m, offset + (m - 1) * pitch + pitch / 4.0)
        if c <= 0.0005 * (m - 1):
            c = end * (m - 1) / m
        steps = [round(c / (m - 1), 6)] * (m - 1) + [round(end - c, 6)]
    right = sum(1 for n, g, w in reading(hs, labels, st, top, down, axis, new_spacing, capacity, radius, length, steps) if g == w)
    return {"labels": labels, "pitch": pitch, "spacing": round(new_spacing, 6), "steps": steps, "right": right,
            "before": before, "of": capacity + 1, "holes": hs}
