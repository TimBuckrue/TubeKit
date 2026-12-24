"""Rounds, magazines, and guns of a first-game mod, written as the kinds of item package format 2 that are made from a
game item, the template (docs\\ITEM_PACKAGE.md).

Three steps, all on data read from the mod's bundles:
- recognize: what each round, magazine, and gun is, from its first-game component on the prefab's root:
    round     FVRFireArmRound: the caliber (RoundType), the load (RoundClass), the live and spent renderers, and the
              projectile (BallisticProjectile: mass, dimensions, base muzzle velocity)
    magazine  FVRFireArmMagazine: the family (MagazineType), the caliber, the capacity, the display rounds, the follower
    gun       a subclass of FVRFireArm: its class (the action), the size and fire modes, the caliber and family, and the
              part split the class's own references give (see PARTS)
- choose: a template and a caliber and magazine fit for each, from tubekit_py.tables. Each choice is recorded. A
  recipe item or the recipe's choices file overrides it, and a second run keeps what the author wrote there.
- write: the item. The look as for a prop, the parts bound by role, the points, the numbers the format has. The
  first game's hold point gives the place and turn of the gun's main grip, and nothing else. A hold point that puts
  the hand ahead of a handgun's magazine gives the turn only: the hand then sits on the magazine's line."""
import json
import math
import os
import re

from . import items as I, sheet as SH, tables, witness as WH
from .unity import audio as AU
from .unity import math as umath
from .unity import meshes as MS

ARMS = ("round", "magazine", "gun")
KIND = {"round": "round", "magazine": "magazine", "gun": "firearm_from_template"}
CHOICES_FORMAT = "tubekit.choices"
GRIP_MODES = ("converted", "copied")

# a gun class's references -> roles of firearm.parts. Each entry: (field on the gun, role, the field that says it is
# used, or None). A field that names a component (the slide, the bolt) is followed to that component's object.
PARTS = {
    "Handgun": [("Slide", "slide", None), ("Trigger", "trigger", "HasTrigger"), ("Hammer", "hammer", "HasHammer"),
                ("Safety", "safety", "HasSafety"), ("FireSelector", "selector", None),
                ("SlideRelease", "slideStop", "HasSlideRelease"), ("MagazineReleaseButton", "magazineCatch", "HasMagReleaseButton")],
    "ClosedBoltWeapon": [("Bolt", "slide", None), ("Handle", "chargingHandle", "HasHandle"), ("Trigger", "trigger", None),
                         ("FireSelectorSwitch", "selector", None), ("BoltCatch", "slideStop", None),
                         ("MagazineReleaseButton", "magazineCatch", "HasMagReleaseButton")],
    "OpenBoltReceiver": [("Bolt", "slide", None), ("Trigger", "trigger", None), ("FireSelectorSwitch", "selector", None),
                         ("MagReleaseButton", "magazineCatch", "HasMagReleaseButton")],
}
# the roles the action point places: they never take "pivot"
ACTION_ROLES = ("slide", "bolt", "barrel")
# the axis of its own (0 x, 1 y, 2 z) a first-game part turns about: a field of the gun that names it, or a number for
# a class that turns the part about one axis always (a handgun turns its trigger, hammer, safety, and catch about x)
AXIS_FIELDS = {
    "Handgun": {"trigger": 0, "hammer": 0, "safety": 0, "slideStop": 0},
    "ClosedBoltWeapon": {"trigger": "TriggerAxis", "selector": "FireSelector_Axis"},
    "OpenBoltReceiver": {"selector": "FireSelector_Axis"},
}

# how the first game moves each part a class binds (Unity's own frames, read from the first game's guns): (the field of
# its interp style, 0 a move along an axis of the part's parent and 1 a turn about it, the field of its axis, 0 x, 1 y,
# 2 z, or the axis itself for a class that always uses one, then each position of the role, as the item package names
# them, to the field of its value). The first game sets the part's local place or turn to the value itself, not an
# offset, and its own guns are modeled at the value of their rest. A selector's values are its modes' SelectorPosition
MOTION_FIELDS = {
    "Handgun": {"trigger": ("TriggerInterp", "TriggerAxis", {"rest": "TriggerUnheld", "pulled": "TriggerHeld"}),
                "hammer": ("Hammer_Interp", "HammerAxis", {"down": "HammerForward", "back": "HammerRearward"}),
                "safety": ("Safety_Interp", "SafetyAxis", {"fire": "SafetyOff", "safe": "SafetyOn"}),
                "slideStop": ("SlideReleaseInterp", "SlideReleaseAxis", {"down": "SlideReleaseDown", "up": "SlideReleaseUp"}),
                "magazineCatch": ("MagReleaseInterp", "MagReleaseAxis", {"rest": "MagReleaseUnpressed", "pressed": "MagReleasePressed"}),
                "selector": ("FireSelectorInterpStyle", "FireSelectorAxis", "FireSelectorModes")},
    "ClosedBoltWeapon": {"trigger": ("TriggerInterpStyle", "TriggerAxis", {"rest": "Trigger_ForwardValue", "pulled": "Trigger_RearwardValue"}),
                         "selector": ("FireSelector_InterpStyle", "FireSelector_Axis", "FireSelector_Modes")},
    "OpenBoltReceiver": {"trigger": ("TriggerInterpStyle", 0, {"rest": "Trigger_ForwardValue", "pulled": "Trigger_RearwardValue"}),
                         "selector": ("FireSelector_InterpStyle", "FireSelector_Axis", "FireSelector_Modes")},
}
# the item package's limits of a part's own motion (itempkg.MAX_MOTION_TURN and MAX_MOTION_MOVE)
MOTION_LIMITS = {"rotation": 360.0, "linear": 0.5}

# where a class keeps the forward and rear stops of its slide or bolt
TRAVEL = {"Handgun": ("Point_Slide_Forward", "Point_Slide_Rear"), "ClosedBoltWeapon": ("Point_Bolt_Forward", "Point_Bolt_Rear"),
          "OpenBoltReceiver": ("Point_Bolt_Forward", "Point_Bolt_Rear")}
# the first game's mount types that never carry a rail point (the muzzle point moves the template's muzzle mount)
PLACES = {"top": "on top", "under": "underneath", "left": "on the left", "right": "on the right"}
NO_RAIL_MOUNTS = {2: "a muzzle mount", 30: "a stock mount", 40: "a bayonet mount", 41: "a bayonet mount",
                  42: "a bayonet mount", 43: "a bayonet mount", 44: "a bayonet mount", 45: "a bayonet mount",
                  46: "a bayonet mount", 47: "a bayonet mount"}


def r5(v, n=5):
    return [round(float(x), n) for x in v]


def _place(m):
    p, q, s = umath.decompose(m)
    return r5(p), r5(q, 6), r5(s)


def _script(lv, root, *keys):
    """(class, behaviour, fields) of the first script on root with all keys, or (None, None, None)"""
    for c, mb in lv.scripts(root):
        f = lv.fields(mb)
        if f and all(k in f for k in keys):
            return c, mb, f
    return None, None, None


def _ref(lv, f, key):
    """the game object a field's reference names, or None"""
    v = f.get(key) if f else None
    return lv.go_of(v) if isinstance(v, dict) else None


def _fields_at(lv, pptr):
    o = lv.res(pptr) if isinstance(pptr, dict) and pptr.get("m_PathID") else None
    return lv.fields(o) if o is not None else None


def _mesh_bounds(lv, cache, g, root):
    """the bounds of an object's mesh in root's space, or None"""
    mf = lv.component(g, "MeshFilter")
    if mf is None:
        return None
    mo = lv.res(lv.tt(mf).get("m_Mesh"))
    if mo is None:
        return None
    try:
        md = MS.extract(cache, mo)
    except Exception:
        return None
    if not md.vcount:
        return None
    m = lv.relative(g, root)
    return MS.bounds([umath.point(m, v) for v in md.pos])


def _qmul(a, b):
    ax, ay, az, aw = a
    bx, by, bz, bw = b
    return (aw * bx + ax * bw + ay * bz - az * by, aw * by - ax * bz + ay * bw + az * bx,
            aw * bz + ax * by - ay * bx + az * bw, aw * bw - ax * bx - ay * by - az * bz)


def _qinv(q):
    return (-q[0], -q[1], -q[2], q[3])


def _add(a, b, k=1.0):
    return [a[i] + k * b[i] for i in range(3)]


def _dist_mm(a, b):
    return 1000.0 * sum((a[i] - b[i]) ** 2 for i in range(3)) ** 0.5


def _fmt_mm(p):
    return "(" + ", ".join(f"{x * 1000:.1f}" for x in p) + ") mm"


# a stack's curve: the radii a magazine can have, and how far the rounds must bow before a curve counts
CURVE_RADII = (0.03, 3.0)
CURVE_MIN_BOW = 0.001


def _line_fit(pts):
    """(middle, unit direction, residuals) of the straight line that fits points of a plane best: each residual is a
    point's signed distance from the line"""
    n = len(pts)
    mx, my = sum(p[0] for p in pts) / n, sum(p[1] for p in pts) / n
    sxx = sum((p[0] - mx) ** 2 for p in pts)
    syy = sum((p[1] - my) ** 2 for p in pts)
    sxy = sum((p[0] - mx) * (p[1] - my) for p in pts)
    a = 0.5 * math.atan2(2 * sxy, sxx - syy)
    d = (math.cos(a), math.sin(a))
    return (mx, my), d, [-(p[0] - mx) * d[1] + (p[1] - my) * d[0] for p in pts]


def _circle_fit(pts):
    """(center, radius, residuals) of the circle that fits points of a plane best (least squares on the circle's
    equation), or None when they give no circle"""
    n = len(pts)
    mx, my = sum(p[0] for p in pts) / n, sum(p[1] for p in pts) / n
    u = [(p[0] - mx, p[1] - my) for p in pts]
    suu = sum(a * a for a, _ in u)
    svv = sum(b * b for _, b in u)
    suv = sum(a * b for a, b in u)
    r1 = sum(a * (a * a + b * b) for a, b in u) / 2
    r2 = sum(b * (a * a + b * b) for a, b in u) / 2
    det = suu * svv - suv * suv
    if abs(det) < 1e-18:
        return None
    uc, vc = (r1 * svv - r2 * suv) / det, (r2 * suu - r1 * suv) / det
    r = math.sqrt(uc * uc + vc * vc + (suu + svv) / n)
    c = (uc + mx, vc + my)
    return c, r, [math.hypot(p[0] - c[0], p[1] - c[1]) - r for p in pts]


def _rms(v):
    return math.sqrt(sum(x * x for x in v) / len(v)) if v else 0.0


def _stack_curve(pts):
    """the radius of a curved stack from all its display rounds' case heads (y, z in the magazine's frame), or None for
    a straight one. A curve counts only with four rounds or more, when the rounds bow to one side by at least 1 mm and
    by three times their scatter about the circle, the circle fits them at least twice as well as a line, and its
    radius is one a magazine can have. Three points cannot tell a curve from a hand-placed wobble"""
    if len(pts) < 4:
        return None
    _, _, lres = _line_fit(pts)
    got = _circle_fit(pts)
    if got is None:
        return None
    _, r, cres = got
    chord = math.dist(pts[0], pts[-1])
    if not (CURVE_RADII[0] <= r <= CURVE_RADII[1]) or chord >= 2 * r:
        return None
    bow = r - math.sqrt(r * r - chord * chord / 4)
    scatter = _rms(cres)
    if bow < max(CURVE_MIN_BOW, 3 * scatter) or scatter > 0.5 * _rms(lres):
        return None
    return r


def _from_to(a, b):
    """the shortest turn that takes direction a to direction b, a quaternion"""
    a, b = umath.normalize(a), umath.normalize(b)
    c = (a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0])
    w = 1.0 + sum(a[i] * b[i] for i in range(3))
    if w < 1e-9:
        return (1.0, 0.0, 0.0, 0.0)
    n = (c[0] ** 2 + c[1] ** 2 + c[2] ** 2 + w * w) ** 0.5
    return (c[0] / n, c[1] / n, c[2] / n, w / n)


def _loose_parts(pos, subs):
    """a mesh's loose parts, largest first: each a list of its triangles as (submesh, first index). Triangles join
    where they share a vertex or a vertex's place (a seam of the texture splits one vertex in two)"""
    place = {}
    canon = [place.setdefault(tuple(round(c, 6) for c in p), len(place)) for p in pos]
    up = list(range(len(place)))

    def find(a):
        while up[a] != a:
            up[a] = up[up[a]]
            a = up[a]
        return a
    for lst in subs:
        for i in range(0, len(lst) - 2, 3):
            a = find(canon[lst[i]])
            for k in (1, 2):
                b = find(canon[lst[i + k]])
                if b != a:
                    up[b] = a
    parts = {}
    for s, lst in enumerate(subs):
        for i in range(0, len(lst) - 2, 3):
            parts.setdefault(find(canon[lst[i]]), []).append((s, i))
    return sorted(parts.values(), key=len, reverse=True)


def _subset(md, tris):
    """(MeshData, submeshes kept): the triangles given as (submesh, first index) with only the vertices they use.
    A submesh left with no triangle is dropped, so the second value is the source submesh of each one kept"""
    out = MS.MeshData()
    out.name = md.name
    remap, kept, subs = {}, [], {}
    for s, i in tris:
        subs.setdefault(s, []).append(i)
    for s in sorted(subs):
        lst = []
        for i in subs[s]:
            for k in range(3):
                v = md.subs[s][i + k]
                if v not in remap:
                    remap[v] = len(remap)
                lst.append(remap[v])
        kept.append(s)
        out.subs.append(lst)
    order = sorted(remap, key=remap.get)
    out.pos = [md.pos[v] for v in order]
    for attr in ("nrm", "tan", "uv0", "uv1", "col"):
        src = getattr(md, attr)
        if src:
            setattr(out, attr, [src[v] for v in order])
    return out, kept


def _follower_pick(body, parts, top):
    """which loose part of a model is its follower, or None: of the parts (bounds, triangle count) in the magazine's
    frame, the largest that lies inside the body's bounds (1 mm), spans at least half its width across, and has its
    top under the top display round's middle (top) by less than two rounds (20 mm)"""
    best = None
    for k, (b, n) in enumerate(parts):
        inside = all(b[i] >= body[i] - 0.001 and b[i + 3] <= body[i + 3] + 0.001 for i in range(3))
        wide = b[3] - b[0] >= 0.5 * (body[3] - body[0])
        if inside and wide and top - 0.02 <= b[4] <= top and (best is None or n > parts[best][1]):
            best = k
    return best


def _rake(tris):
    """how far a magazine body leans about x, in degrees (its top toward +z is more than 0): the body's triangles (in
    the magazine's frame) cut at heights across the middle of the body, the middle of each cut's front and back
    fitted by a line. None when fewer than three cuts meet it"""
    ys = [p[1] for t in tris for p in t]
    if not ys:
        return None
    y0, y1 = min(ys), max(ys)
    pts = []
    for k in range(11):
        c = y0 + (y1 - y0) * (0.2 + 0.06 * k)
        zs = []
        for t in tris:
            for i in range(3):
                a, b = t[i], t[(i + 1) % 3]
                if (a[1] - c) * (b[1] - c) < 0:
                    zs.append(a[2] + (c - a[1]) / (b[1] - a[1]) * (b[2] - a[2]))
        if zs:
            pts.append((c, (min(zs) + max(zs)) / 2))
    if len(pts) < 3:
        return None
    my, mz = sum(p[0] for p in pts) / len(pts), sum(p[1] for p in pts) / len(pts)
    den = sum((p[0] - my) ** 2 for p in pts)
    if den < 1e-12:
        return None
    return math.degrees(math.atan(sum((p[0] - my) * (p[1] - mz) for p in pts) / den))


def _template_column(rows):
    """(the stack's direction downward, the angle between its two columns' steps in degrees, the step) from a magazine
    sheet's first round list, top first: measured on the last rounds, past the single feed's narrowing, or None"""
    if not rows or len(rows) < 4:
        return None
    p = [r["pos"] for r in rows]
    k = len(p) - 3
    down = [p[k + 2][i] - p[k][i] for i in range(3)]
    if sum(x * x for x in down) < 1e-12:
        return None
    down = umath.normalize(down)
    step = [p[k + 1][i] - p[k][i] for i in range(3)]
    along = sum(step[i] * down[i] for i in range(3))
    across = sum((step[i] - along * down[i]) ** 2 for i in range(3)) ** 0.5
    return down, math.degrees(math.atan2(across, along)), sum(x * x for x in step) ** 0.5


def _where(rel):
    """top, under, left, or right: where a mount sits against the chamber (x right, y up)"""
    if abs(rel[0]) > 0.012 and abs(rel[0]) > abs(rel[1]):
        return "left" if rel[0] < 0 else "right"
    return "top" if rel[1] > 0.005 else "under"


def _round_head(lv, cache, g, frame, length=0.0):
    """the case head of a first-game display round, in frame's space: the rear end of its mesh along its own z, at the
    mesh's middle. A display round with no mesh of its own (the first game gives it its round's mesh when it shows it)
    is a round centered on its origin: its head is half the round's length behind it. The game puts a round's origin
    at its case head"""
    local = [0.0, 0.0, -length / 2.0]
    mf = lv.component(g, "MeshFilter")
    mo = lv.res(lv.tt(mf).get("m_Mesh")) if mf is not None else None
    if mo is not None:
        try:
            md = MS.extract(cache, mo)
            if md.vcount:
                b = MS.bounds(md.pos)
                local = [(b[0] + b[3]) / 2, (b[1] + b[4]) / 2, b[2]]
        except Exception:
            pass
    return list(umath.point(lv.relative(g, frame), local))


def _case_head(lv, chamber, frame, length):
    """the case head of a round in a first-game chamber, in frame's space: the first game centers a chambered round on
    the chamber's origin, and the game puts a chamber (and a round) at the case head, so half the round's length back
    along the chamber's +z (the bore)"""
    m = lv.relative(chamber, frame)
    fwd = umath.normalize(umath.vector(m, (0.0, 0.0, 1.0)))
    return [m[3] - fwd[0] * length / 2.0, m[7] - fwd[1] * length / 2.0, m[11] - fwd[2] * length / 2.0]


def _subtree_bounds(lv, cache, g, root):
    out = None
    for x in lv.walk(g):
        b = _mesh_bounds(lv, cache, x, root)
        if b is None:
            continue
        out = b if out is None else [min(out[k], b[k]) for k in range(3)] + [max(out[k + 3], b[k + 3]) for k in range(3)]
    return out


def _words_prefix(names):
    """the words every name starts with, or ''"""
    split = [n.split() for n in names if n]
    if not split:
        return ""
    out = []
    for words in zip(*split):
        if all(w == words[0] for w in words):
            out.append(words[0])
        else:
            break
    return " ".join(out)


# how far a seated magazine's cross-section is grown, each way, when the gun's geometry around it is measured
WELL_GROW = 0.004
# a triangle is split until its longest edge is this short, so a large face counts only where it is around the magazine
WELL_STEP = 0.004
# the well's path is measured only when it runs within this many degrees of the seated magazine's own up: a magazine
# that goes in sideways, from above, or rocks in (a first-game eject point close to the mount) keeps the first game's
WELL_LEAN = 15.0


def _well_reach(tris, d, cross):
    """how far the gun's geometry reaches below the seat along the well's path, in meters, taken over what surrounds the
    magazine: tris are triangles in the well's frame (the seated magazine's), d the path's direction there (from the
    path's start to the seat), cross the seated magazine's cross-section (x from, x to, z from, z to), grown. A face is
    split until it is small, and only its corners inside the cross-section count. 0 when nothing is below the seat"""
    best = 0.0
    x0, x1, z0, z1 = cross

    def inside(p):
        return x0 <= p[0] <= x1 and z0 <= p[2] <= z1

    def walk(a, b, c, depth):
        nonlocal best
        if max(a[0], b[0], c[0]) < x0 or min(a[0], b[0], c[0]) > x1 or max(a[2], b[2], c[2]) < z0 or min(a[2], b[2], c[2]) > z1:
            return
        if min(sum(p[i] * d[i] for i in range(3)) for p in (a, b, c)) > -best:
            return                                  # nowhere on it is deeper than what was found
        edge = max(math.dist(a, b), math.dist(b, c), math.dist(c, a))
        if edge <= WELL_STEP or depth >= 8:
            for p in (a, b, c):
                if inside(p):
                    best = max(best, -sum(p[i] * d[i] for i in range(3)))
            return
        ab, bc, ca = [[(u[i] + v[i]) / 2 for i in range(3)] for u, v in ((a, b), (b, c), (c, a))]
        for tri in ((a, ab, ca), (ab, b, bc), (ca, bc, c), (ab, bc, ca)):
            walk(*tri, depth + 1)
    for tri in tris:
        walk(*tri, 0)
    return best


def _box_tris(lo, hi, m):
    """the 12 triangles of a box from lo to hi in an object's frame, placed by the matrix m"""
    c = [umath.point(m, (x, y, z)) for x in (lo[0], hi[0]) for y in (lo[1], hi[1]) for z in (lo[2], hi[2])]
    faces = [(0, 1, 3, 2), (4, 6, 7, 5), (0, 4, 5, 1), (2, 3, 7, 6), (0, 2, 6, 4), (1, 5, 7, 3)]
    out = []
    for a, b, cc, dd in faces:
        out += [(c[a], c[b], c[cc]), (c[a], c[cc], c[dd])]
    return out


def _gun_tris(lv, cache, root, frame):
    """the triangles of a gun's solid geometry in another frame (frame: root's space -> that frame): its drawn meshes,
    its mesh colliders, and its box, sphere, and capsule colliders as boxes. Trigger colliders are no geometry"""
    out = []
    for g in lv.walk(root):
        if not lv.active(g, upto=root):
            continue
        m = umath.mul(frame, lv.relative(g, root))
        meshes = []
        mr, mf = lv.component(g, "MeshRenderer"), lv.component(g, "MeshFilter")
        if mr is not None and mf is not None and lv.tt(mr).get("m_Enabled", 1):
            meshes.append(lv.tt(mf).get("m_Mesh"))
        for o in lv.components(g):
            name = o.type.name
            if name not in ("BoxCollider", "SphereCollider", "CapsuleCollider", "MeshCollider"):
                continue
            f = lv.tt(o)
            if f.get("m_IsTrigger") or not f.get("m_Enabled", 1):
                continue
            if name == "MeshCollider":
                meshes.append(f.get("m_Mesh"))
                continue
            cen = f.get("m_Center") or {"x": 0, "y": 0, "z": 0}
            cen = (cen["x"], cen["y"], cen["z"])
            if name == "BoxCollider":
                s = f.get("m_Size") or {"x": 0, "y": 0, "z": 0}
                half = (s["x"] / 2, s["y"] / 2, s["z"] / 2)
            else:
                r = float(f.get("m_Radius") or 0)
                half = [r, r, r]
                if name == "CapsuleCollider":
                    half[int(f.get("m_Direction", 1)) % 3] = max(r, float(f.get("m_Height") or 0) / 2)
            out += _box_tris([cen[i] - half[i] for i in range(3)], [cen[i] + half[i] for i in range(3)], m)
        for pp in meshes:
            mo = lv.res(pp) if isinstance(pp, dict) else None
            if mo is None:
                continue
            try:
                md = MS.extract(cache, mo)
            except Exception:
                continue
            pts = [umath.point(m, v) for v in md.pos]
            for lst in md.subs:
                for i in range(0, len(lst) - 2, 3):
                    out.append((pts[lst[i]], pts[lst[i + 1]], pts[lst[i + 2]]))
    return out


def _down_deg(q):
    """how far a turn points its forward (+z) down from the bore, in degrees"""
    f = umath.quat_rotate(umath.normalize(q), (0.0, 0.0, 1.0))
    return math.degrees(math.atan2(-f[1], f[2]))


def _box_corners(lo, hi):
    return [(x, y, z) for x in (lo[0], hi[0]) for y in (lo[1], hi[1]) for z in (lo[2], hi[2])]


# ----------------------------------------------------------------------------------------------------- recognize
def recognize(lv, root, cache, wrapper=None):
    """what a first-game round, magazine, or gun is: a dict with "kind" (round, magazine, or gun), or None"""
    c, mb, f = _script(lv, root, "RoundType", "RoundClass")
    if f is not None:
        return _round_info(lv, root, cache, c, f)
    c, mb, f = _script(lv, root, "MagazineType", "m_capacity")
    if f is None:
        c, mb, f = _script(lv, root, "MagazineType", "m_numRounds")
    if f is not None:
        return _magazine_info(lv, root, c, f)
    c, mb, f = _script(lv, root, "AudioClipSet")
    if f is None:
        c, mb, f = _script(lv, root, "RecoilProfile")
    if f is not None:
        return _gun_info(lv, root, c, f, wrapper, mb)
    return None


def _round_info(lv, root, cache, cls, f):
    n = f.get("RoundType")
    info = dict(kind="round", cls=cls, caliberNumber=n, caliberName=tables.first_caliber(n)[0],
                loadClass=f.get("RoundClass"), live=_ref(lv, f, "UnfiredRenderer"), spent=_ref(lv, f, "FiredRenderer"),
                projectiles=f.get("NumProjectiles"), spread=f.get("ProjectileSpread"), projectile=None)
    pg = _ref(lv, f, "BallisticProjectilePrefab") or _ref(lv, f, "ProjectilePrefab")
    if pg is not None:
        bp = lv.script_with(pg, "MuzzleVelocityBase")
        if bp is not None:
            pf = bp[2]
            dims = pf.get("Dimensions") or {}
            info["projectile"] = dict(mass=pf.get("Mass"), diameter=dims.get("x"), length=dims.get("z"),
                                      velocity=pf.get("MuzzleVelocityBase"))
    # the case: the spent renderer's extent along z, else the live one's
    case = _subtree_bounds(lv, cache, info["spent"], root) if info["spent"] is not None else None
    live = _subtree_bounds(lv, cache, info["live"], root) if info["live"] is not None else None
    info["caseBounds"], info["liveBounds"] = case, live
    info["caseLength"] = (case[5] - case[2]) if case else None
    info["caseHead"] = max(case[3] - case[0], case[4] - case[1]) if case else None
    return info


def _magazine_info(lv, root, cls, f):
    disp = []
    for p in f.get("DisplayBullets") or []:
        g = lv.go_of(p) if isinstance(p, dict) else None
        if g is not None:
            disp.append(g)
    follower = _ref(lv, f, "Follower") if f.get("UsesFollower", 1) else None
    cap = f.get("m_capacity")
    return dict(kind="magazine", cls=cls, family=f.get("MagazineType"),
                familyName=tables.FIRST_MAGAZINES.get(f.get("MagazineType"), (None, None))[0],
                caliberNumber=f.get("RoundType"), caliberName=tables.first_caliber(f.get("RoundType"))[0],
                capacity=cap if isinstance(cap, int) and cap > 0 else None, display=disp, follower=follower)


def _gun_info(lv, root, cls, f, wrapper, mb=None):
    w = wrapper or {}
    fam = tables.FIRST_GUN_CLASSES.get(cls)
    info = dict(kind="gun", cls=cls, family=fam[0] if fam else None, action=fam[1] if fam else
                tables.ACTIONS_NOT_CONVERTED.get(cls, "its action"),
                caliberNumber=f.get("RoundType"), caliberName=tables.first_caliber(f.get("RoundType"))[0],
                familyNumber=f.get("MagazineType"),
                familyName=tables.FIRST_MAGAZINES.get(f.get("MagazineType"), (None, None))[0],
                size=tables.FIRST_SIZES.get(w.get("TagFirearmSize")), modes=[], parts=[], points={}, travel=None,
                mounts=[], notConverted=None, audio=None)
    # its audio set (FVRFirearmAudioSet): the object and its fields, its clips resolved from its own file. "missing"
    # when it names one in a file the mod does not hold, such as the first game's own
    pp = f.get("AudioClipSet")
    if isinstance(pp, dict) and pp.get("m_PathID"):
        ao = lv.res(pp, mb.assets_file if mb is not None else None)
        af = lv.fields(ao) if ao is not None else None
        info["audio"] = dict(obj=ao, fields=af) if af else "missing"
    if fam is None:
        info["notConverted"] = (f"It is {info['action']} ({cls}), and the game has no gun of that action that TubeKit "
                                "builds on.")
        return info
    # fire modes: the class's selector, else the item's tags
    modes = []
    names = tables.FIRE_MODES.get(cls, {})
    for m in f.get("FireSelectorModes") or f.get("FireSelector_Modes") or []:
        mode = names.get(m.get("ModeType")) if isinstance(m, dict) else None
        if mode and mode != "safe" and mode not in modes:
            modes.append(mode)
    if not modes:
        for t in w.get("TagFirearmFiringModes") or []:
            mode = {1: "semi", 2: "burst", 3: "auto", 4: "semi"}.get(t)
            if mode and mode not in modes:
                modes.append(mode)
    info["modes"] = modes or ["semi"]
    if info["size"] is None:
        info["size"] = "pistol" if fam[0] == "handgun" else "carbine"
    # parts, from the class's own references
    seen = set()
    for field, role, flag in PARTS.get(cls, []):
        if flag and not f.get(flag, 1):
            continue
        g = _ref(lv, f, field)
        if g is None or g == root or g in seen:
            continue
        seen.add(g)
        info["parts"].append((role, g, field))
        ax = AXIS_FIELDS.get(cls, {}).get(role)
        if ax is not None:
            n = f.get(ax) if isinstance(ax, str) else ax
            if isinstance(n, int) and 0 <= n <= 2:
                info.setdefault("axes", {})[g] = n
    if cls == "OpenBoltReceiver":
        for g in lv.walk(root):
            hit = lv.script_with(g, "Point_Fore", "Point_Rear", "Bolt")
            if hit is not None and g not in seen:
                info["parts"].append(("chargingHandle", g, hit[0]))
                break
    # the slide's or bolt's drawn travel
    moving = _fields_at(lv, f.get("Slide") or f.get("Bolt"))
    fwd, rear = TRAVEL.get(cls, (None, None))
    if moving and fwd:
        a, b = _ref(lv, moving, fwd), _ref(lv, moving, rear)
        if a is not None and b is not None:
            pa, pb = lv.relative(a, root), lv.relative(b, root)
            d = [pa[i] - pb[i] for i in (3, 7, 11)]
            info["travel"] = round(sum(x * x for x in d) ** 0.5, 5)
    # points
    pts = info["points"]
    for key, field in (("muzzle", "MuzzlePos"), ("magazine", "MagazineMountPos"), ("magazineEject", "MagazineEjectPos"),
                       ("reloadWell", "ReloadTriggerWell"), ("stock", "StockPos"), ("hold", "PoseOverride")):
        g = _ref(lv, f, field)
        if g is not None:
            pts[key] = g
    ch = _ref(lv, f, "Chamber")
    if ch is not None:
        pts["chamber"] = ch
    fg = _ref(lv, f, "Foregrip")
    if fg is not None:
        alt = lv.script_with(fg, "PoseOverride", "PrimaryObject")
        pg = lv.go_of(alt[2]["PoseOverride"]) if alt is not None and isinstance(alt[2].get("PoseOverride"), dict) else None
        pts["foregrip"] = pg if pg is not None else fg
    # mounts
    for p in f.get("AttachmentMounts") or []:
        mf = _fields_at(lv, p)
        g = lv.go_of(p) if isinstance(p, dict) else None
        if not mf or g is None:
            continue
        info["mounts"].append(dict(go=g, type=mf.get("Type"), front=_ref(lv, mf, "Point_Front"), rear=_ref(lv, mf, "Point_Rear")))
    return info


# ----------------------------------------------------------------------------------------------------- part motions
def first_motion(f, spec, cls):
    """(interp, axis, {position: value}) of a first-game part from its gun's fields, or why there is none, as text"""
    interp_field, axis_field, vals = spec
    interp = f.get(interp_field)
    axis = axis_field if isinstance(axis_field, int) else f.get(axis_field)
    if interp not in (0, 1) or axis not in (0, 1, 2):
        return f"the first game's {cls} does not say how it moves it"
    if isinstance(vals, str):
        names = tables.FIRE_MODES.get(cls, {})
        values = {}
        for mode in f.get(vals) or []:
            n = names.get(mode.get("ModeType")) if isinstance(mode, dict) else None
            v = mode.get("SelectorPosition") if isinstance(mode, dict) else None
            if n and isinstance(v, (int, float)) and n not in values:
                values[n] = float(v)
    else:
        values = {k: float(f[v]) for k, v in vals.items() if isinstance(f.get(v), (int, float))}
    if len(values) < 2 or max(values.values()) - min(values.values()) < (1e-5 if interp == 0 else 0.01):
        return f"the first game gives it no motion"
    return interp, axis, values


def _qrot(q, v):
    """a vector turned by a quaternion [x, y, z, w]"""
    x, y, z, w = q
    tx, ty, tz = 2 * (y * v[2] - z * v[1]), 2 * (z * v[0] - x * v[2]), 2 * (x * v[1] - y * v[0])
    return [v[0] + w * tx + (y * tz - z * ty), v[1] + w * ty + (z * tx - x * tz), v[2] + w * tz + (x * ty - y * tx)]


def motion_in_own_frame(interp, axis, values, pos, rot):
    """the item package's part motion ({"type", "axis", "at"}) for a first-game part modeled at pos and rot (its local
    place and turn), or why it cannot be one, as text. The first game sets the part's local place along its parent's
    axis, or its local turn about it, to each value. The package's motion turns or moves the node about or along an axis
    of its own, by values from its modeled pose. So the parent's axis must be one of the node's own axes, and each value
    is measured from the modeled pose: its turn about the axis when it is modeled turned about that axis alone, else the
    first game's rest (its own guns are modeled at their rest)"""
    rot = umath.normalize(rot)
    e = [0.0, 0.0, 0.0]
    e[axis] = 1.0
    inv = [-rot[0], -rot[1], -rot[2], rot[3]]
    own = _qrot(inv, e)                       # the parent's axis in the node's own frame
    k = max(range(3), key=lambda i: abs(own[i]))
    if abs(own[k]) < math.cos(math.radians(1.0)):
        return (f"the first game {'turns it about' if interp else 'moves it along'} its parent's {'xyz'[axis]} axis, which is "
                "none of its own axes")
    sign = 1.0 if own[k] > 0 else -1.0
    if interp == 0:
        base = pos[axis]
    else:
        # the modeled turn about the parent's axis, when the node is turned about that axis alone
        ang = 2 * math.degrees(math.atan2(rot[axis], rot[3]))
        alone = all(abs(rot[i]) < 0.005 for i in range(3) if i != axis)
        rest = values.get("rest", values.get("down", values.get("fire", values.get("safe", next(iter(values.values()))))))
        base = ang if alone else rest
    typ = "rotation" if interp else "linear"
    at = {}
    for n, v in values.items():
        d = v - base
        if interp:
            d = (d + 180.0) % 360.0 - 180.0 if abs(d) > 180.0 else d
        x = round(sign * d, 5 if interp == 0 else 3)
        if abs(x) > MOTION_LIMITS[typ]:
            return f"the first game {'turns' if interp else 'moves'} it further than a part's motion may"
        at[n] = 0.0 if x == 0 else x
    return {"type": typ, "axis": "xyz"[k], "at": at}


def motion_words(m):
    """a part motion in words, such as: turns about its own x, fire 0 and safe 22 degrees"""
    unit = "degrees" if m["type"] == "rotation" else "mm"
    vals = [(n, v if m["type"] == "rotation" else v * 1000.0) for n, v in m["at"].items()]
    parts = [f"{n} {v:g}" for n, v in vals]
    said = parts[0] if len(parts) == 1 else ", ".join(parts[:-1]) + (", and " if len(parts) > 2 else " and ") + parts[-1]
    return f"{'turns about' if m['type'] == 'rotation' else 'moves along'} its own {m['axis']}, {said} {unit}"


# ----------------------------------------------------------------------------------------------------- choices
class Choices:
    """the author's choices: the recipe's own (per item, and its defaults) and the choices file of a recipe that names
    one. Everything the converter chose is recorded in made, written back to the file, and shown in the report."""

    def __init__(self, recipe, path=None):
        """path: a choices file anywhere (the command line's --choices), used in place of the recipe's own entry"""
        self.recipe = recipe
        self.path = None
        self.file = {"format": CHOICES_FORMAT, "version": 1, "calibers": {}, "fits": {}, "items": {}}
        self.problems = []
        name = (getattr(recipe, "doc", None) or {}).get("choices")
        if path:
            self.path = os.path.abspath(path)
        elif isinstance(name, str) and name:
            self.path = os.path.normpath(os.path.join(recipe.base, name))
            if os.path.isfile(self.path):
                try:
                    with open(self.path, encoding="utf-8") as fh:
                        d = json.load(fh)
                    if isinstance(d, dict) and d.get("format") == CHOICES_FORMAT:
                        for k in ("calibers", "fits", "items"):
                            if isinstance(d.get(k), dict):
                                self.file[k] = d[k]
                    else:
                        self.problems.append(f"{os.path.basename(self.path)} is not a choices file. It was not read")
                except (OSError, ValueError) as e:
                    self.problems.append(f"{os.path.basename(self.path)} could not be read ({e}). It was not used")
        self.made = {"format": CHOICES_FORMAT, "version": 1, "calibers": {}, "fits": {}, "items": {}}

    def item(self, key, spec):
        """the author's choices for an item: the choices file's, then the recipe item's own fields on top"""
        out = dict(self.file["items"].get(key) or {})
        for k in ("template", "parts", "points", "mainGrip", "shotSoundFrom"):
            if k in spec:
                out[k] = spec[k]
        return out

    def write(self):
        """the choices file, when the recipe names one: what the author wrote, kept, and what was chosen, added"""
        if not self.path:
            return None
        out = {"format": CHOICES_FORMAT, "version": 1}
        for k in ("calibers", "fits", "items"):
            merged = dict(self.made[k])
            merged.update(self.file[k])
            out[k] = dict(sorted(merged.items()))
        os.makedirs(os.path.dirname(self.path) or ".", exist_ok=True)
        with open(self.path + ".tmp", "w", encoding="utf-8", newline="\n") as fh:
            json.dump(out, fh, indent=2)
            fh.write("\n")
        os.replace(self.path + ".tmp", self.path)
        return self.path


# ----------------------------------------------------------------------------------------------------- the plan
class Plan:
    """the rounds, magazines, and guns of one conversion: recognized first, then the calibers, fits, and templates
    chosen for all of them together, then each written on its turn"""

    def __init__(self, cv):
        self.cv = cv
        self.choices = Choices(cv.recipe, getattr(cv, "choices_path", None))
        self.cat = getattr(cv, "catalog", None) or tables.Catalog()
        self.entries = {}          # key -> entry dict
        self.calibers = {}         # first-game caliber number -> resolution
        self.fits = {}             # first-game family number -> resolution
        self.definitions = []      # the package's own calibers and fits, in order
        self.resolved = False
        self.last = None           # the entry item() wrote last
        self.sheet_dir = getattr(cv, "sheets", None)
        self.sheets = {}           # template ID -> its sheet, or None
        self.wanted = []           # templates whose sheet would line a model up better
        self.geo = {}              # first-game family number -> how its magazines sit in its gun's template
        self.replacements = []     # sound replacements of converted guns' own sounds, for sounds.json
        self.sound_files = {}      # a clip's key -> its file in the package's sounds folder

    def peek(self, tid):
        """the sheet of a game item when the sheets folder has it, without asking for it when it does not"""
        if not tid or not self.sheet_dir:
            return None
        if tid not in self.sheets and not os.path.isfile(os.path.join(self.sheet_dir, tid + SH.SUFFIX)):
            return None
        got = self.sheet(tid)
        return got

    def sheet(self, tid):
        """the template sheet of a game item from the sheets folder, or None (the ID is then named in wanted)"""
        if not tid:
            return None
        if tid not in self.sheets:
            got = None
            p = os.path.join(self.sheet_dir, tid + SH.SUFFIX) if self.sheet_dir else None
            if p and os.path.isfile(p):
                r = SH.read_file(p)
                if r["error"]:
                    self.cv.warn(f"the sheet of {tid} could not be read: {r['error']} It is not used")
                elif r["sheet"]["id"] != tid:
                    self.cv.warn(f"the sheet {os.path.basename(p)} is of {r['sheet']['id']}, not {tid}. It is not used")
                else:
                    got = r["sheet"]
            self.sheets[tid] = got
        if self.sheets[tid] is None and tid not in self.wanted:
            self.wanted.append(tid)
        return self.sheets[tid]

    def top_round(self, e):
        """the case head of a first-game magazine's top display round in its own frame, centered across, or None"""
        lv, root, info = e["lv"], e["root"], e["info"]
        if not info["display"]:
            return None
        heads = [_round_head(lv, self.cv.mcache, g, root, self.round_length(info["caliberNumber"])) for g in info["display"]]
        top = max(heads, key=lambda h: h[1])
        return [0.0, top[1], top[2]]

    def geometry(self):
        """with the sheet of a gun's template: how far the model's grip, chamber, muzzle, and magazine mount are from
        the template's, for the report. Nothing is placed by it: the points carry the model's own places"""
        for e in self.entries.values():
            info = e["info"]
            if info["kind"] != "gun" or info["notConverted"] or not e["choice"].get("template"):
                continue
            tid = e["choice"]["template"]
            gs = self.sheet(tid)
            if gs is None:
                continue
            lv, root = e["lv"], e["root"]
            dist = {}
            for k, pk, tk in (("chamber", "chamber", "action"), ("muzzle", "muzzle", "muzzle"), ("well", "magazine", "well")):
                if pk in info["points"] and tk in gs["points"]:
                    here = (_case_head(lv, info["points"][pk], root, self.round_length(info["caliberNumber"])) if pk == "chamber"
                            else umath.decompose(lv.relative(info["points"][pk], root))[0])
                    dist[k] = _dist_mm(here, gs["points"][tk]["pos"])
            e["align"] = {"sheet": tid, "distances": dist}

    def roles_of(self, tid):
        """the roles a template has a part for that is drawn and moves as the first game's part does, or None when
        unknown. From its sheet when given: a role counts when its object, or one under it, is drawn, and neither a
        hammer inside the slide (a striker) nor a safety on the trigger (the trigger's blade) counts. Else from
        tables.GUN_ROLES, else every role but the ones the table says it lacks"""
        gs = self.peek(tid)
        if gs:
            objs = gs.get("objects") or []

            def drawn(path):
                return any(o.get("drawn") and (path == "" or o["path"] == path or o["path"].startswith(path + "/"))
                           for o in objs)
            roles = dict(gs.get("roles") or {})
            slide, trigger = roles.get("slide"), roles.get("trigger")
            out = {"frame"}
            for r, path in roles.items():
                if not drawn(path):
                    continue
                if r == "hammer" and slide and path.startswith(slide + "/"):
                    continue
                if r == "safety" and trigger and path.startswith(trigger + "/"):
                    continue
                out.add(r)
            return out
        if tid in tables.GUN_ROLES:
            return set(tables.GUN_ROLES[tid]) | {"frame"}
        row = self.cat.gun(tid)
        if row is None:
            return None
        return set(tables.ROLES_ALL) - set(row.get("lacks") or [])

    @staticmethod
    def key(spec, wrapper, lv, root):
        who = (wrapper or {}).get("ItemID") or spec.get("itemId") or spec.get("prefab") or lv.gos[root]["m_Name"]
        return f"{spec['source']}:{who}"

    def add(self, spec, lv, root, wrapper):
        k = self.key(spec, wrapper, lv, root)
        if k in self.entries:
            return self.entries[k]
        info = recognize(lv, root, self.cv.mcache, wrapper)
        if info is None:
            return None
        e = dict(key=k, spec=spec, lv=lv, root=root, wrapper=wrapper or {}, info=info,
                 name=spec.get("name") or (wrapper or {}).get("DisplayName") or lv.gos[root]["m_Name"],
                 author=self.choices.item(k, spec), choice={}, notes=[])
        self.entries[k] = e
        self.resolved = False
        return e

    # ------------------------------------------------------------------ calibers and fits
    def caliber(self, n, measured=None):
        """the resolution of a first-game caliber number: {game, own, round, why}"""
        if n in self.calibers:
            return self.calibers[n]
        name, game = tables.first_caliber(n)
        said = self.choices.file["calibers"].get(str(n))
        res = {"number": n, "firstName": name, "game": None, "own": None, "round": None, "why": ""}
        if isinstance(said, dict) and (said.get("game") or said.get("own")):
            own = said.get("own") if isinstance(said.get("own"), dict) else None
            rnd = said.get("round") or self.cat.round_for(said.get("game") or (own or {}).get("template") or "")
            res.update(game=None if own else said.get("game"), own=own, round=rnd or "Round_9x19mm_FMJ_115gr",
                       why="the choices file")
        elif game and self.cat.round_for(game):
            res.update(game=game, round=self.cat.round_for(game),
                       why=f"the first game's {name} is the game's {game}")
        else:
            if game:
                base, why = game, f"the first game's {name} is the game's {game}, which has no round to copy"
                size = tables.CALIBER_SIZES.get(game)
            else:
                d, case, head = measured or (None, None, None)
                base, dist = self.cat.nearest(d, case, head)
                size = (d, case, head)
                why = (f"caliber {n} is not one of the first game's own. It is a caliber of the mod's own"
                       + (f", nearest the game's {base} by its bullet ({d:.1f} mm), case ({case:.1f} mm long), and "
                          f"case head ({head:.1f} mm)" if base and d and case and head else ""))
            if base is None:
                base = "RoundType_9x19mmParabellum"
                why += ". No round of the package measured it, so it is made from 9x19"
            if not (size and size[0] and size[1]):
                size = tables.CALIBER_SIZES.get(base)
            rcal = self.cat.nearest(*size, with_rounds=True)[0] if size else None
            res.update(own={"id": f"Caliber{n}", "name": "", "template": base},
                       round=self.cat.round_for(rcal) or self.cat.round_for(base) or "Round_9x19mm_FMJ_115gr",
                       why=why)
        self.calibers[n] = res
        return res

    def fit(self, n, gun_fit=None, caliber=None, capacity=None):
        """the resolution of a first-game magazine family number: {game, own, why}"""
        if n in self.fits:
            return self.fits[n]
        has_mags = any(m["info"]["kind"] == "magazine" and m["info"]["family"] == n for m in self.entries.values())
        name, game = tables.FIRST_MAGAZINES.get(n, (None, None))
        said = self.choices.file["fits"].get(str(n))
        res = {"number": n, "firstName": name, "game": None, "own": None, "why": ""}
        if isinstance(said, dict) and (said.get("game") or said.get("own")):
            res.update(game=said.get("game"), own=said.get("own"), why="the choices file")
        elif game and not has_mags:
            res.update(game=game, why=f"the first game's {name} is the game's {game}")
        elif game:
            res.update(own={"id": f"MagazineFit{n}", "name": "", "template": game},
                       why=f"the first game's {name} is the game's {game}. Its magazines get a fit of their own, made "
                           "from it, so their rounds sit where the model holds them (a game fit keeps the template's top "
                           "round). Choose the game's fit in the choices file to share it")
        else:
            base = gun_fit
            why = f"family {n} is a magazine family of the mod's own"
            if base:
                why += f", made from {base}, the fit of its gun's template"
            else:
                cal = (caliber or {}).get("game") or ((caliber or {}).get("own") or {}).get("template")
                rows = [g for g in self.cat.rows if cal in g["calibers"] and g["fit"] and g["family"] in tables.AUTO_FAMILIES]
                base = rows[0]["fit"] if rows else "RC_Magazine_GPistol_9mm_FullSize"
                why += f", made from {base}, a fit of its caliber" if rows else f", made from {base}"
            res.update(own={"id": f"MagazineFit{n}", "name": "", "template": base}, why=why)
        self.fits[n] = res
        return res

    # ------------------------------------------------------------------ templates
    def gun_template(self, e):
        info, said = e["info"], e["author"]
        if said.get("template"):
            return said["template"], "your choice"
        fam = info["family"]
        cal = self.caliber(info["caliberNumber"]) if info["caliberNumber"] is not None else {}
        want_cal = cal.get("game") or (cal.get("own") or {}).get("template")
        want_fit = tables.FIRST_MAGAZINES.get(info["familyNumber"], (None, None))[1]
        fams = {"handgun": ["handgun"], "closedbolt": ["smg", "rifle"] if info["size"] in ("pocket", "pistol", "compact")
                else ["rifle", "smg"], "openbolt": ["openbolt", "smg"]}.get(fam, [fam] if fam in tables.MANUAL_FAMILIES else [])
        need = {r for r, _, _ in info["parts"] if r not in ACTION_ROLES}
        best, why = None, None
        for rank, fname in enumerate(fams):
            for order, g in enumerate(t for t in self.cat.rows if t["family"] == fname):
                has = self.roles_of(g["id"]) or set()
                # first a template with a part for every part of the gun, then the most parts, then the caliber
                score = (20 if need <= has else 0) + 3 * len(need & has) \
                    + (4 if want_cal in g["calibers"] else 0) + (2 if want_fit and want_fit == g["fit"] else 0) \
                    + sum(1 for m in info["modes"] if m in g["modes"]) + (1 if info["size"] == g["size"] else 0) - 30 * rank
                if best is None or score > best[0]:
                    best = (score, g, need & has)
        if best is None:
            return None, None
        g = best[1]
        bits = []
        if need:
            missing = sorted(need - best[2])
            bits.append(("a part for each of its parts (" + ", ".join(sorted(need)) + ")") if not missing else
                        ("the most of its parts (it has none for " + ", ".join(missing) + ")"))
        if want_cal in g["calibers"]:
            bits.append("its caliber")
        if want_fit and want_fit == g["fit"]:
            bits.append("its magazine fit")
        bits.append(info["action"])
        return g["id"], "chosen by " + ", ".join(bits)

    def magazine_template(self, e, fitres):
        said = e["author"]
        if said.get("template"):
            return said["template"], "your choice"
        fit = fitres.get("game") or (fitres.get("own") or {}).get("template")
        mid = self.cat.magazine_for_fit(fit, e["info"]["capacity"])
        why = f"a magazine of {fit} with the capacity nearest {e['info']['capacity']}"
        # a magazine of a fit of its own draws its rounds in its template's arrangement: with sheets, one that stacks
        # them as the model does (one column or two) is preferred to the fit's own
        cols = self.columns(e)
        have = self.arrangement(mid, quiet=True) or next(
            (a for f2, m2, _ in self.cat.mags if f2 == fit for a in [self.arrangement(m2, quiet=True)] if a), None)
        if fitres.get("own") and cols and have and have != cols:
            cal = (self.calibers.get(e["info"]["caliberNumber"]) or {}).get("game")
            best = None
            for f2, m2, cap in self.cat.mags:
                arr = self.arrangement(m2, quiet=True)
                if arr != cols:
                    continue
                cals = {c for g in self.cat.rows if g["fit"] == f2 for c in g["calibers"]}
                key = (0 if cal in cals else 1, abs(cap - (e["info"]["capacity"] or cap)))
                if best is None or key < best[0]:
                    best = (key, m2)
            if best:
                return best[1], (f"a magazine that stacks its rounds in {cols} like the model (the fit's own, {mid}, "
                                 f"stacks them in {have})")
        if mid is None:
            return None, None
        return mid, why

    def round_length(self, n):
        """a round's whole length in meters for a first-game caliber: a round of the package of that caliber, else
        the sheet of the caliber's template round, else 1.55 times its case (a pistol round's share), else 0"""
        for e in self.entries.values():
            i = e["info"]
            if i["kind"] == "round" and i["caliberNumber"] == n and i.get("liveBounds"):
                return i["liveBounds"][5] - i["liveBounds"][2]
        res = self.calibers.get(n) or {}
        rs = self.sheet(res.get("round")) if res.get("round") else None
        box = ((rs or {}).get("round") or {}).get("liveBox")
        if box:
            return box["size"][2]
        cal = res.get("game") or (res.get("own") or {}).get("template")
        size = tables.CALIBER_SIZES.get(cal)
        return size[1] * 1.55 / 1000.0 if size else 0.0

    def columns(self, e):
        """"one column" or "two columns": how the first-game magazine's display rounds stack, or None"""
        lv, root, disp = e["lv"], e["root"], e["info"]["display"]
        if len(disp) < 2:
            return None
        xs = [_round_head(lv, self.cv.mcache, g, root)[0] for g in disp]
        return "two columns" if any(x > 0.001 for x in xs) and any(x < -0.001 for x in xs) else "one column"

    def arrangement(self, mid, quiet=False):
        """"one column" or "two columns" from a magazine's sheet, or None. quiet: a missing sheet is not asked for"""
        if not mid:
            return None
        sh = self.peek(mid) if quiet else self.sheet(mid)
        arr = ((sh or {}).get("magazine") or {}).get("arrangement") or ""
        return None if not arr else ("two columns" if arr.startswith("Double") else "one column")

    def resolve(self):
        """chooses every template, caliber, and fit, guns first (a family of the mod's own takes its gun's fit)"""
        if self.resolved:
            return
        order = sorted(self.entries.values(), key=lambda e: {"round": 0, "gun": 1, "magazine": 2}[e["info"]["kind"]])
        for e in order:
            info, ch = e["info"], e["choice"]
            if info["kind"] == "round":
                # rounds first: a caliber of the mod's own is measured on its rounds
                d = (info["projectile"] or {}).get("diameter")
                self.caliber(info["caliberNumber"], ((d or 0) * 1000.0, (info.get("caseLength") or 0) * 1000.0,
                                                     (info.get("caseHead") or 0) * 1000.0))
            elif info["kind"] == "gun" and not info["notConverted"]:
                cal = self.caliber(info["caliberNumber"]) if info["caliberNumber"] is not None else None
                tid, why = self.gun_template(e)
                ch.update(template=tid, why=why)
                row = self.cat.gun(tid) if tid else None
                # a template that takes no magazine (a pump gun's tube, a break action, a revolver): no fit to resolve
                if info["familyNumber"] is not None and (row is None or row["fit"] or info["family"] not in tables.MANUAL_FAMILIES):
                    self.fit(info["familyNumber"], gun_fit=row["fit"] if row else None, caliber=cal)
        for e in order:
            info, ch = e["info"], e["choice"]
            if info["kind"] == "magazine":
                cal = self.caliber(info["caliberNumber"]) if info["caliberNumber"] is not None else None
                fr = self.fit(info["family"], caliber=cal, capacity=info["capacity"])
                tid, why = self.magazine_template(e, fr)
                ch.update(template=tid, why=why)
            elif info["kind"] == "round":
                cal = self.calibers[info["caliberNumber"]]
                tid = e["author"].get("template") or cal["round"]
                ch.update(template=tid, why="your choice" if e["author"].get("template") else
                          (f"a round of {cal['game']}" if cal["game"] else f"the game's round nearest in size, {tid}"))
        # names of the package's own calibers and fits, from the items that have them
        for n, res in self.calibers.items():
            own = res.get("own")
            if own and not own.get("name"):
                names = [e["name"] for e in self.entries.values() if e["info"]["kind"] == "round" and e["info"]["caliberNumber"] == n]
                own["name"] = _words_prefix(names) or (names[0] if names else f"Caliber {n}")
        for n, res in self.fits.items():
            own = res.get("own")
            if own and not own.get("name"):
                guns = [e["name"] for e in self.entries.values() if e["info"]["kind"] == "gun" and e["info"]["familyNumber"] == n]
                mags = [e["name"] for e in self.entries.values() if e["info"]["kind"] == "magazine" and e["info"]["family"] == n]
                own["name"] = (guns[0] + " magazine") if guns else (mags[0] if mags else f"Magazine family {n}")
        self.definitions = []
        for n, res in sorted(self.calibers.items(), key=lambda kv: str(kv[0])):
            if res.get("own"):
                o = res["own"]
                self.definitions.append({"kind": "caliber", "id": I.item_id(o["id"]), "name": o["name"], "template": o["template"]})
            self.choices.made["calibers"][str(n)] = {k: res[k] for k in ("game", "own", "round")}
        for n, res in sorted(self.fits.items(), key=lambda kv: str(kv[0])):
            if res.get("own"):
                o = res["own"]
                self.definitions.append({"kind": "magazineFit", "id": I.item_id(o["id"]), "name": o["name"], "template": o["template"]})
            self.choices.made["fits"][str(n)] = {k: res[k] for k in ("game", "own")}
        self.geometry()
        self.resolved = True

    @staticmethod
    def ref_of(res, what="caliber"):
        """"own:<id>" for a resolution of the package's own, else its game ID"""
        if res is None:
            return None
        if res.get("own"):
            return "own:" + I.item_id(res["own"]["id"])
        return res.get("game")

    @staticmethod
    def item_id_of(e):
        """the package ID an entry's item gets, as Writer.base makes it"""
        return I.item_id(e["spec"].get("id") or e["wrapper"].get("ItemID") or e["lv"].gos[e["root"]]["m_Name"])

    def sounds_doc(self, ids=None):
        """sounds.json of the converted guns' own sounds, or None when none came over. ids: a package ID -> the ID it
        was renamed to (a duplicate)"""
        if not self.replacements:
            return None
        ids = ids or {}
        reps = []
        for r in self.replacements:
            r = dict(r)
            r["items"] = ["own:" + ids.get(x, x) for x in r["items"]]
            reps.append(r)
        return {"format": "tubekit.sounds", "version": 1, "producer": "tubekit_py",
                "note": "Sounds of the converted guns, each kept to its gun and its magazines. Written by TubeKit's converter.",
                "replace": reps}

    # ------------------------------------------------------------------ writing
    def item(self, spec, lv, root, wrapper, notes):
        """(item dict, None) or (None, why) for a round, magazine, or gun"""
        e = self.last = self.add(spec, lv, root, wrapper)
        if e is None:
            return None, "its first-game component could not be read"
        self.resolve()
        info = e["info"]
        if info["kind"] == "gun" and info["notConverted"]:
            return None, info["notConverted"]
        if not e["choice"].get("template"):
            return None, f"no template for it in this TubeKit version's tables. Give \"template\" in the recipe"
        w = Writer(self, e, notes)
        it = {"round": w.round, "magazine": w.magazine, "gun": w.gun}[info["kind"]]()
        it["_armsKey"] = e["key"]
        e["id"] = it["id"]
        made = {k: v for k, v in e["choice"].items() if k != "why"}
        made.update({k: v for k, v in e.get("record", {}).items()})
        self.choices.made["items"][e["key"]] = made
        return it, None

    def report(self):
        """the choices and what each item became, for report.json"""
        return {"calibers": self.choices.made["calibers"], "fits": self.choices.made["fits"],
                "items": {e["key"]: dict(kind=e["info"]["kind"], id=e.get("id"), **{k: v for k, v in e["choice"].items()},
                                         **e.get("summary", {})) for e in self.entries.values()}}


class Writer:
    """one round, magazine, or gun written as an item of format 2"""

    def __init__(self, plan, e, notes):
        self.plan, self.e, self.cv = plan, e, plan.cv
        self.lv, self.root, self.info = e["lv"], e["root"], e["info"]
        self.notes = notes
        self.summary = e.setdefault("summary", {"bound": [], "unbound": [], "dropped": [], "check": []})
        e["record"] = {}

    def note(self, t):
        self.notes.append(t)

    # ------------------------------------------------------------------ nodes
    def nodes(self, skip=(), split=False, colliders=True, meshes=None):
        """the prefab's active objects as nodes (as for a prop), without the objects in skip and their children.
        split: a mesh of several submeshes is drawn by one child node per submesh (a round's parts need it).
        meshes: game object -> MeshData drawn in place of its own mesh"""
        lv, root, cv = self.lv, self.root, self.cv
        spec = self.e["spec"]
        skipped = set()
        for g in skip:
            skipped.update(lv.walk(g))
        names, nodes, node_of = set(), [], {}

        def unique(n):
            base = n or "Node"
            u, k = base, 2
            while u in names:
                u, k = f"{base}_{k}", k + 1
            names.add(u)
            return u

        self.unique = unique
        for g in lv.walk(root):
            if g in skipped or not lv.active(g, upto=root):
                continue
            nm = unique(lv.gos[g]["m_Name"])
            node_of[g] = nm
            if g == root:
                nd = {"name": nm, "parent": None}
            else:
                parent = lv.go_of_tr(lv.parent_tr(lv.go2tr[g]))
                p, q, s = _place(lv.local(lv.go2tr[g]))
                nd = {"name": nm, "parent": node_of.get(parent)}
                if not (all(abs(x) < 1e-7 for x in p) and all(abs(a - b) < 1e-6 for a, b in zip(q, (0, 0, 0, 1)))
                        and all(abs(x - 1) < 1e-6 for x in s)):
                    nd.update(pos=p, rot=q, scale=s)
                if any(abs(x) < 1e-9 for x in s):
                    nd["scale"] = [x if abs(x) >= 1e-9 else 1e-6 for x in s]
            extra = self._split(g, nd) if split else None
            if extra is None:
                cv.node_mesh(lv, g, nd, self.note, None, root, md=(meshes or {}).get(g))
                extra = []
            if colliders:
                cols = cv.node_colliders(lv, g, nm, spec, self.note)
                if cols:
                    nd["colliders"] = cols
            nodes.append(nd)
            nodes.extend(extra)
        # what is not converted on the way
        from .modscan import GAME_ASSEMBLIES
        for g in lv.walk(root):
            if g not in node_of:
                continue
            for c, mb in lv.scripts(g):
                asm = lv.script_info(mb)[0]
                if asm not in GAME_ASSEMBLIES:
                    self.drop(f"the component {c} on {node_of[g]} ({asm}): its behavior is not converted")
            if lv.component(g, "SkinnedMeshRenderer") is not None:
                self.drop(f"the skinned mesh of {node_of[g]}")
            if lv.component(g, "ParticleSystem") is not None:
                self.drop(f"the particle effect of {node_of[g]}")
        self.node_of = node_of
        self.names = names
        return nodes, node_of

    def _split(self, g, nd):
        """one child node per submesh, or None when the object's mesh has one submesh or none"""
        lv, cv = self.lv, self.cv
        mr, mf = lv.component(g, "MeshRenderer"), lv.component(g, "MeshFilter")
        if mr is None or mf is None or not lv.tt(mr).get("m_Enabled", 1):
            return None
        mo = lv.res(lv.tt(mf).get("m_Mesh"))
        if mo is None:
            return None
        _, _, subs = cv.mcache.get(mo)
        if len(subs) < 2:
            return None
        out = []
        mlist = lv.tt(mr).get("m_Materials") or []
        for k in range(len(subs)):
            md = MS.extract(cv.mcache, mo, k, 1, want_colors=True, want_uv1=True)
            if not md.vcount:
                continue
            if not md.nrm:
                MS.fix_normals(md)
            m = lv.res(mlist[min(k, len(mlist) - 1)]) if mlist else None
            out.append({"name": self.unique(f"{nd['name']}_{k + 1}"), "parent": nd["name"], "mesh": self.cv.writer.add_mesh(md),
                        "materials": [cv.material(lv, m, self.note)], "castShadows": bool(lv.tt(mr).get("m_CastShadows", 1))})
        return out

    def drawn_under(self, nodes, top):
        """names of the nodes that draw, at or under the node named top"""
        kids = {}
        for n in nodes:
            kids.setdefault(n.get("parent"), []).append(n)
        out, stack = [], [next(n for n in nodes if n["name"] == top)]
        while stack:
            n = stack.pop(0)
            if n.get("mesh") is not None or n.get("primitive"):
                out.append(n["name"])
            stack[0:0] = kids.get(n["name"], [])
        return out

    def drop(self, t):
        if t not in self.summary["dropped"]:
            self.summary["dropped"].append(t)

    def check(self, t):
        if t not in self.summary["check"]:
            self.summary["check"].append(t)

    def base(self, kind, nodes):
        rb = self.lv.component(self.root, "Rigidbody")
        mass = (self.lv.tt(rb).get("m_Mass") if rb is not None else None) or None
        spec = self.e["spec"]
        it = {"id": I.item_id(spec.get("id") or self.e["wrapper"].get("ItemID") or self.lv.gos[self.root]["m_Name"]),
              "kind": KIND[kind], "name": self.e["name"], "nodes": nodes}
        if spec.get("mass"):
            it["mass"] = round(float(spec["mass"]), 6)
        elif kind == "round":
            self.drop("its rigid body's mass: the template round's mass is kept")
        elif mass and mass > 0:
            it["mass"] = round(float(mass), 6)
        if spec.get("contentId"):
            it["contentId"] = spec["contentId"]
        it["_first"] = self.e["wrapper"].get("ItemID")
        v = spec.get("vendo", self.cv.recipe.defaults.get("vendo", {}))
        if v is None:
            it["vendo"] = None
        else:
            dv = dict(self.cv.recipe.defaults.get("vendo") or {})
            dv.update(v)
            vd = {"name": dv.get("name", it["name"]), "description": dv.get("description", "")}
            sp = self.cv.spawner.get(self.e["wrapper"].get("ItemID"))
            folders = dv.get("folders") or tables.folders_for_spawner(sp)
            if not folders and kind != "round":
                folders = ["item:" + self.e["choice"]["template"]]
            if folders:
                vd["folders"] = folders
            if dv.get("icon"):
                vd["icon"] = dv["icon"]
            if sp and sp.get("secondaries"):
                it["_related"] = list(sp["secondaries"])
            it["vendo"] = vd
        return it

    # ------------------------------------------------------------------ a round
    def round(self):
        info, ch = self.info, self.e["choice"]
        nodes, node_of = self.nodes(split=True, colliders=False)
        cal = self.plan.calibers[info["caliberNumber"]]
        it = self.base("round", nodes)
        r = {"template": ch["template"]}
        tcal = self.plan.cat.caliber_of_round(ch["template"])
        if cal.get("own"):
            r["caliber"] = Plan.ref_of(cal)
        elif cal.get("game") and tcal and tcal != cal["game"]:
            self.note(f"its template {ch['template']} is of {tcal}, not of {cal['game']}. A round keeps its template's "
                      "caliber or takes one of the package's own, so it is of " + tcal)
        # the drawn parts
        live_go, spent_go = info["live"], info["spent"]
        spent = self.drawn_under(nodes, node_of[spent_go]) if spent_go in node_of else []
        live_all = self.drawn_under(nodes, node_of[live_go]) if live_go in node_of else []
        live = [n for n in live_all if n not in spent]
        others = [n["name"] for n in nodes if (n.get("mesh") is not None or n.get("primitive")) and n["name"] not in live
                  and n["name"] not in spent]
        if spent_go is not None and spent_go == live_go:
            spent = []
        if live or others:
            r["liveNodes"] = live + others
        if spent:
            r["spentNodes"] = spent
        else:
            self.note("it has no spent case of its own: the template's spent case is drawn")
        # the frame: the case head at the origin, +z toward the bullet
        cb = info.get("caseBounds") or info.get("liveBounds")
        lb = info.get("liveBounds") or cb
        if cb:
            reversed_ = lb is not None and (lb[2] < cb[2] - 1e-4) and not (lb[5] > cb[5] + 1e-4)
            root = nodes[0]
            if reversed_:
                root["rot"] = [0.0, 1.0, 0.0, 0.0]
                root["pos"] = [0.0, 0.0, round(cb[5], 5)]
                self.note("its bullet points along -z in the first game: it is turned round so the case head is at "
                          "the origin and the bullet points along +z")
            elif abs(cb[2]) > 1e-5:
                root["pos"] = [0.0, 0.0, round(-cb[2], 5)]
        else:
            self.note("its case could not be measured: the round is drawn at its first-game origin")
        # numbers
        p = info.get("projectile") or {}
        if isinstance(info.get("projectiles"), int) and info["projectiles"] >= 0:
            r["projectiles"] = info["projectiles"]
        if isinstance(p.get("velocity"), (int, float)) and p["velocity"] > 0:
            r["velocity"] = round(float(p["velocity"]), 3)
        if isinstance(info.get("spread"), (int, float)) and info["spread"] > 0:
            r["spread"] = round(float(info["spread"]) * 60.0, 3)
            self.check(f"the spread: the first game's {info['spread']} degrees is written as {r['spread']} MOA")
        proj = {}
        for k, src in (("mass", "mass"), ("diameter", "diameter"), ("length", "length")):
            if isinstance(p.get(src), (int, float)) and p[src] > 0:
                proj[k] = round(float(p[src]), 6)
        if proj:
            r["projectile"] = proj
        it["round"] = r
        rs = self.plan.sheet(ch["template"])
        box = ((rs or {}).get("round") or {}).get("liveBox")
        lb = info.get("liveBounds")
        if box and lb:
            length, dia = (lb[5] - lb[2]) * 1000, max(lb[3] - lb[0], lb[4] - lb[1]) * 1000
            self.summary["size"] = (f"the sheet of {ch['template']}: your round is {length:.1f} mm long and {dia:.1f} mm "
                                    f"across, the template's {box['size'][2] * 1000:.1f} mm and "
                                    f"{max(box['size'][0], box['size'][1]) * 1000:.1f} mm")
        self.drop("its tracer, impact sounds, and impact effects: the template's are used")
        self.check("its size against its caliber's rounds, in a magazine and in a chamber")
        self.check("the live round and the spent case")
        if cal.get("own"):
            self.check(f"it fits only guns and magazines that list the caliber {cal['own']['id']}")
        self.e["record"].update(caliber=Plan.ref_of(cal))
        self.summary.update(caliber=cal["why"])
        return it

    # ------------------------------------------------------------------ a magazine
    def magazine(self):
        info, ch = self.info, self.e["choice"]
        shape = self.body_shape()
        split = shape["split"]
        nodes, node_of = self.nodes(skip=info["display"], meshes={split[0]: split[1]} if split else None)
        if split:
            # the follower made as a loose part of the model's mesh: a node of its own under that mesh's node
            g, _, fmd, fsubs = split
            host = next(n for n in nodes if n["name"] == node_of[g])
            split = self.unique("Follower")
            nodes.append({"name": split, "parent": host["name"], "mesh": self.cv.writer.add_mesh(fmd),
                          "materials": [host["materials"][min(k, len(host["materials"]) - 1)] for k in fsubs],
                          "castShadows": host.get("castShadows", True)})
        it = self.base("magazine", nodes)
        fit = self.plan.fits[info["family"]]
        cal = self.plan.calibers.get(info["caliberNumber"]) if info["caliberNumber"] is not None else None
        m = {"template": ch["template"]}
        tfit = self.plan.cat.fit_of_magazine(ch["template"])
        if fit.get("own"):
            m["fit"] = Plan.ref_of(fit)
        elif fit.get("game") and tfit and fit["game"] != tfit:
            self.note(f"its template {ch['template']} is of the fit {tfit}, not {fit['game']}. A magazine keeps its "
                      "template's fit or takes one of the package's own, so it is of " + tfit)
        if info["capacity"]:
            m["capacity"] = info["capacity"]
        if info["display"]:
            # the first game draws a few display rounds at the top. The game draws every round it holds, which is
            # what a model with witness holes needs
            m["visibleRounds"] = info["capacity"] or len(info["display"])
            self.drop(f"its {len(info['display'])} display round meshes: the game draws every round it holds, where it sits")
        else:
            m["visibleRounds"] = 0
        if cal is not None:
            tcals = {c for g in self.plan.cat.rows if g["fit"] == (tfit or fit.get("game")) for c in g["calibers"]}
            if cal.get("own"):
                m["calibers"] = [Plan.ref_of(cal)]
            elif cal.get("game") and tcals and cal["game"] not in tcals:
                m["calibers"] = [cal["game"]]
        m["hideTemplate"] = "all"
        if info["follower"] is not None and info["follower"] in node_of and self.drawn_under(nodes, node_of[info["follower"]]):
            m["follower"] = node_of[info["follower"]]
            m["spring"] = False
        elif split:
            m["follower"] = split
            m["spring"] = False
            self.note(f"its follower is a loose part of the mesh of {host['name']}, where the first game's magazine "
                      f"leaves it: it is drawn as a node of its own, {m['follower']}, which rides under the rounds")
        else:
            self.note("it has no follower of its own: with the template's hidden, no follower is drawn")
        if any(n.get("colliders") for n in nodes):
            m["colliders"] = "nodes"
        stack = self.stack(fit, shape["rake"], shape.get("holes"), m.get("capacity"), info["caliberNumber"])
        if stack:
            m["stack"] = stack
        it["magazine"] = m
        n = len(info["display"])
        shape_words = ""
        if stack:
            two = self.plan.columns(self.e) == "two columns"
            curve = stack.get("curveRadius")
            shape_words = (f", {'curved' if curve else 'straight'} in {'two columns' if two else 'one column'}"
                           + (f" of {curve * 1000:.0f} mm radius" if curve else "")
                           + (f", {stack['spacing'] * 1000:.2f} mm a round" if stack.get("spacing") else "")
                           + ", the top at the topmost round" + (", centered between the columns" if two else ""))
        self.summary["stack"] = (f"{n} display round{'s' if n != 1 else ''} in the model: visibleRounds "
                                 f"{m.get('visibleRounds', 0)}{shape_words}")
        self.check("the rounds drawn sit inside the model, the top one where the model shows it, and the follower rides "
                   "under them")
        self.check("the magazine's root is the first game's: it sits on the gun's well point as in the first game")
        self.e["record"].update(fit=Plan.ref_of(fit))
        self.summary.setdefault("fit", fit["why"])
        return it

    def body_shape(self):
        """the model's drawn meshes as loose parts, in the magazine's frame: {"rake": how far the body (the largest
        part) leans, in degrees, or None, "split": None or (game object, its mesh without the follower, the follower's
        mesh, the follower's source submeshes)}. A first-game magazine with no follower of its own may have one as a
        loose part of a mesh: a part inside the body, across most of its width, whose top sits under the top display
        round by less than two rounds. The display rounds are no part of it"""
        lv, root, cv, info = self.lv, self.root, self.cv, self.info
        out = {"rake": None, "split": None, "holes": []}
        skipped = set()
        for g in info["display"]:
            skipped.update(lv.walk(g))
        found = []          # (game object, MeshData, parts, the parts' triangles in the magazine's frame)
        for g in lv.walk(root):
            if g in skipped or not lv.active(g, upto=root):
                continue
            mr, mf = lv.component(g, "MeshRenderer"), lv.component(g, "MeshFilter")
            if mr is None or mf is None or not lv.tt(mr).get("m_Enabled", 1):
                continue
            mo = lv.res(lv.tt(mf).get("m_Mesh"))
            if mo is None:
                continue
            try:
                md = MS.extract(cv.mcache, mo, want_colors=True, want_uv1=True)
            except Exception:
                continue
            if not md.vcount:
                continue
            m = lv.relative(g, root)
            pts = [umath.point(m, p) for p in md.pos]
            parts = _loose_parts(md.pos, md.subs)
            found.append((g, md, parts, [[tuple(pts[md.subs[s][i + k]] for k in range(3)) for s, i in pt] for pt in parts]))
        if not found:
            return out
        body = max(((f, k) for f in found for k in range(len(f[2]))), key=lambda x: len(x[0][2][x[1]]))
        btris = body[0][3][body[1]]
        out["rake"] = _rake(btris)
        out["holes"] = WH.find_holes(btris) if info["display"] else []
        if info["follower"] is not None or not info["display"]:
            return out
        top = max(_round_head(lv, cv.mcache, g, root)[1] for g in info["display"])
        cands = [(f, k) for f in found for k in range(len(f[3])) if not (f is body[0] and k == body[1])]
        pick = _follower_pick(MS.bounds([p for t in btris for p in t]),
                              [(MS.bounds([p for t in f[3][k] for p in t]), len(f[3][k])) for f, k in cands], top)
        if pick is None:
            return out
        (g, md, parts, _), k = cands[pick]
        rest = [t for j, pt in enumerate(parts) if j != k for t in pt]
        bmd, bsubs = _subset(md, rest)
        if len(bsubs) != len(md.subs):
            return out      # a submesh would be left empty: the follower stays part of the body
        fmd, fsubs = _subset(md, parts[k])
        out["split"] = (g, bmd, fmd, fsubs)
        return out

    def stack(self, fit, rake=None, holes=None, capacity=None, caliber=None):
        """magazine.stack from the first game's display rounds: the top one's case head (centered between the
        columns, where the game's top round sits) and turn (+z toward the bullet) as stack.top, the step to the next
        one as spacing, straight or curved by the third, and the turn from one to the next as perRound. With the
        template's sheet, a stack of two columns takes its spacing from how far apart the model's columns are, and a
        straight stack is turned to the body's rake (the game turns the stack with its top round). Only for a fit of
        the package's own, which may set the top. With witness holes in the model (holes, from the body), the spacing
        and the top steps that make them read right (witness.plan). None without rounds"""
        lv, root, info = self.lv, self.root, self.info
        if not info["display"] or not fit.get("own"):
            if info["display"]:
                self.note("its fit is the game's, which keeps the template's top round: the rounds are drawn where the "
                          "template draws them")
            return None
        rounds = []
        for g in info["display"]:
            head = _round_head(lv, self.cv.mcache, g, root, self.plan.round_length(info["caliberNumber"]))
            _, q, _ = umath.decompose(lv.relative(g, root))
            rounds.append((head, list(q)))
        rounds.sort(key=lambda r: -r[0][1])
        xs = [r[0][0] for r in rounds]
        top = [(max(xs) + min(xs)) / 2.0] + list(rounds[0][0][1:])
        st = {"top": {"pos": r5(top), "rot": r5(rounds[0][1], 6)}}
        two = any(x > 0.001 for x in xs) and any(x < -0.001 for x in xs)
        r = _stack_curve([(x[0][1], x[0][2]) for x in rounds]) if len(rounds) >= 3 else None
        if len(rounds) >= 2:
            # the distance from one round to the next, as the game counts it, from all the rounds: in two columns the
            # mean step across the zigzag, in one the run from the top round to the bottom one (along the curve when
            # it curves) over the steps between them, so a hand-placed wobble evens out
            n = len(rounds) - 1
            if two:
                d = sum(_dist_mm(rounds[k][0], rounds[k + 1][0]) for k in range(n)) / n / 1000.0
            else:
                chord = _dist_mm(rounds[0][0], rounds[-1][0]) / 1000.0
                d = (2 * r * math.asin(min(1.0, chord / (2 * r))) if r else chord) / n
            st["spacing"] = round(max(1e-4, d), 5)
            rel = _qmul(_qinv(rounds[0][1]), rounds[1][1])
            if abs(rel[3]) < 0.99995:
                st["perRound"] = {"rot": r5(rel, 6)}
        if len(rounds) >= 3:
            st["straight"] = 0.0
        if len(rounds) >= 2:
            st["curveRadius"] = round(r, 4) if r else None
        sh = self.plan.sheet(self.e["choice"]["template"])
        mg = (sh or {}).get("magazine") or {}
        col = _template_column(((mg.get("stacks") or [[]])[0]))
        if col is None:
            return st
        down, angle, step = col
        # two columns: the game steps each round across by the spacing times the sine of the template's angle, so
        # the spacing that puts the columns as far apart as the model's display rounds are
        left, right = [x for x in xs if x < -0.001], [x for x in xs if x > 0.001]
        if left and right and angle > 10.0:
            across = sum(right) / len(right) - sum(left) / len(left)
            d = across / math.sin(math.radians(angle))
            if 0.5 * step < d < 1.5 * step:
                st["spacing"] = round(d, 5)
        # a straight stack along the body's rake: the top round turned by the turn that takes the template's stack
        # direction to the body's
        trot = (mg.get("topRound") or {}).get("rot")
        if rake is not None and trot and st.get("curveRadius") is None:
            want = (0.0, -math.cos(math.radians(rake)), -math.sin(math.radians(rake)))
            q = _qmul(_from_to(down, want), umath.normalize(trot))
            st["top"]["rot"] = r5(q if q[3] >= 0 else [-c for c in q], 6)
            st.pop("perRound", None)
        if holes and trot and st.get("curveRadius") is None and "perRound" not in st:
            self.witness_steps(st, mg, holes, capacity, caliber, trot)
        return st

    def witness_steps(self, st, mg, holes, capacity, caliber, trot):
        """the spacing and top steps that make the model's witness holes read right, written into the stack, with a
        note for the hand-work file either way"""
        n = len(holes)
        words = f"{n} witness hole{'s' if n != 1 else ''} in the model"
        tst = WH.template_stack((mg.get("stacks") or [[]])[0], (self.plan.sheet(self.e["choice"]["template"]) or {})
                                .get("values", {}).get("magazine.stack.spacing"))
        if tst is None or not capacity:
            self.note(f"{words}: the template's sheet has no stack to read them against, so they are not lined up")
            return
        turn = _qmul(st["top"]["rot"], _qinv(umath.normalize(trot)))
        down = umath.normalize(umath.quat_rotate(turn, tst["down"]))
        tst["across"] = umath.normalize(umath.quat_rotate(turn, tst["across"]))
        axis = umath.normalize(umath.quat_rotate(st["top"]["rot"], (0.0, 0.0, 1.0)))
        length = self.plan.round_length(caliber) if caliber is not None else 0.0
        radius = self.round_radius(caliber) or st.get("spacing", 0.01) / 2.0
        got = WH.plan(holes, capacity, tst, st["top"]["pos"], down, axis, st.get("spacing") or 0.01, radius, length or 0.02)
        if got is None:
            self.note(f"{words}: they could not be counted (they need one pitch, the bottom one the full magazine's), "
                      "so the stack is drawn as the game draws it")
            return
        lab = got["labels"]
        what = f"{words}, read as the counts {lab[0]} to {lab[-1]}, {got['pitch'] * 1000:.2f} mm a round along the stack"
        if got["before"] == got["of"]:
            self.note(f"{what}: the game's stack reads right through them")
            return
        if got["right"] <= got["before"]:
            self.note(f"{what}: no top steps read them better than the game's stack ({got['before']} of {got['of']} fills "
                      "right), so it is drawn as the game draws it")
            return
        st["spacing"] = got["spacing"]
        st["topSteps"] = got["steps"]
        steps = [f"{s * 1000:.2f}" for s in got["steps"]]
        said = steps[0] if len(steps) == 1 else ", ".join(steps[:-1]) + (", and " if len(steps) > 2 else " and ") + steps[-1]
        self.note(f"{what}: the stack is spaced {got['spacing'] * 1000:.2f} mm, and the {len(steps)} round"
                  f"{'s' if len(steps) != 1 else ''} under the top one are drawn at steps of {said} mm (magazine.stack"
                  f".topSteps), so the holes read right at {got['right']} of {got['of']} fills (the game's stack: "
                  f"{got['before']})" + (f". A round is {radius * 2000:.2f} mm across, so those rounds overlap under the "
                                         "feed lips" if min(got["steps"]) < radius * 2 * 0.6 else ""))
        self.check("the witness holes: a round shows in each hole up to the count loaded, and none below it")

    def round_radius(self, caliber):
        """half a round's width for a first-game caliber: the template round's sheet, else the caliber's case head"""
        res = self.plan.calibers.get(caliber) or {}
        rs = self.plan.sheet(res.get("round")) if res.get("round") else None
        box = ((rs or {}).get("round") or {}).get("liveBox")
        if box:
            return max(box["size"][0], box["size"][1]) / 2.0
        cal = res.get("game") or (res.get("own") or {}).get("template")
        size = tables.CALIBER_SIZES.get(cal)
        return size[2] / 2000.0 if size and size[2] else None

    # ------------------------------------------------------------------ a gun
    def gun(self):
        info, ch, lv, root = self.info, self.e["choice"], self.lv, self.root
        said = self.e["author"]
        nodes, node_of = self.nodes()
        it = self.base("gun", nodes)
        tid = ch["template"]
        row = self.plan.cat.gun(tid)
        if row is None:
            self.note(f"its template {tid} is not in this TubeKit version's tables: every part is bound, and no rail "
                      "point is written")
        f = {"template": tid}
        # parts
        parts = []
        if said.get("parts") is not None:
            for p in said["parts"]:
                if isinstance(p, dict) and p.get("node") in {n["name"] for n in nodes}:
                    parts.append({k: p[k] for k in ("role", "part", "node", "pivot") if k in p})
                    self.summary["bound"].append(f"{p.get('role') or p.get('part')}: {p['node']} (your choice)")
        else:
            has = self.plan.roles_of(tid)
            for role, g, field in info["parts"]:
                if g not in node_of:
                    continue
                if has is not None and role not in has:
                    self.summary["unbound"].append(f"{node_of[g]} (the first game's {field}): {tid} has no {role}, so it "
                                                   "is drawn fixed to the frame")
                    continue
                b = {"role": role, "node": node_of[g]}
                if role not in ACTION_ROLES:
                    # the first game turns a part about its own transform, which is this node's origin
                    b["pivot"] = True
                    motion = self.part_motion(role, g, node_of[g])
                    if motion is not None:
                        b["motion"] = motion
                    else:
                        self.axis_check(role, g, node_of[g])
                parts.append(b)
                self.summary["bound"].append(f"{role}: {node_of[g]} (the first game's {field})")
        f["parts"] = parts
        if info["family"] in tables.MANUAL_FAMILIES and said.get("parts") is None:
            self.note(f"it is {info['action']}: its moving parts are drawn fixed to the frame. Bind "
                      f"{tables.MANUAL_FAMILIES[info['family']]} by hand, in the recipe's parts or with TubeKit Part in Unity")
        piv = [p.get("role") or p.get("part") for p in parts if p.get("pivot")]
        if piv:
            self.summary["bound"].append("turning about your own pivots (pivot): " + ", ".join(piv))
        f["hideTemplate"] = "all"
        if any(n.get("colliders") for n in nodes):
            f["colliders"] = "nodes"
        # points
        pts = {}
        pg = info["points"]
        ap = said.get("points") or {}
        if "muzzle" in pg and pg["muzzle"] in node_of:
            pts["muzzle"] = node_of[pg["muzzle"]]
        al = self.e.get("align")
        # held as a handgun: a handgun, a revolver, and a break action or rolling block of a pistol's size
        hand = info["family"] in ("handgun", "revolver") or (info["family"] in ("breakaction", "rollingblock") and info["size"] in ("pocket", "pistol"))
        no_well = row is not None and not row["fit"] and info["family"] in tables.MANUAL_FAMILIES
        if "magazine" in pg and pg["magazine"] in node_of and no_well:
            self.note(f"its template {tid} takes no magazine, so the first game's magazine mount is not used")
        elif "magazine" in pg and pg["magazine"] in node_of:
            # where the first game seats a magazine: the root of a converted magazine sits on it
            p, q, _ = _place(lv.relative(pg["magazine"], root))
            pts["well"] = self.point_node(nodes, "Well", p, q)
            self.summary["bound"].append(f"well: at the first game's magazine mount ({node_of[pg['magazine']]}), "
                                         f"{_fmt_mm(p)}, so a magazine goes in along the model's own well")
            entry = self.well_entry(pg, p, q, nodes)
            if entry:
                pts["wellEntry"] = entry
        else:
            self.note("it has no first-game magazine mount: the well moves with the chamber and keeps the template's direction")
        if "chamber" in pg and pg["chamber"] in node_of:
            # the case head of a chambered round, where the game's chamber is (the first game's is the round's middle)
            p = r5(_case_head(lv, pg["chamber"], root, self.plan.round_length(info["caliberNumber"])))
            pts["action"] = self.point_node(nodes, "Action", p, [0.0, 0.0, 0.0, 1.0])
        else:
            self.note("it has no chamber: the template's chamber, slide, and magazine well stay where the template has them")
        grip_mode = said.get("mainGrip") or "converted"
        if "hold" in pg and pg["hold"] in node_of:
            m = lv.relative(pg["hold"], root)
            how = "the first game's hold point as it is"
            if grip_mode == "copied":
                p, q, _ = _place(m)
            else:
                cls = "handgun" if hand else "long"
                c = tables.GRIP_FROM_FIRST_GAME[cls]
                p, q, _ = _place(umath.mul(m, umath.trs(c["pos"], c["rot"], (1, 1, 1))))
                how = "the first game's hold point moved by a fixed step measured on guns both games have"
                on = self.grip_on_magazine(pg) if hand and info["family"] == "handgun" and "well" in pts else None
                if on is not None and p[2] - on[2] > tables.GRIP_ON_MAGAZINE["slack"]:
                    head = on[3]
                    self.note(f"the grip: the first game's hold point puts the hand {(p[2] - head[2]) * 1000:.0f} mm "
                              f"{'ahead of' if p[2] >= head[2] else 'behind'} the chambered round's case head, "
                              f"{(p[2] - on[2]) * 1000:.0f} mm ahead of the magazine, where no hand holds a handgun. The "
                              f"hand is placed on the magazine's line instead, {(head[1] - on[1]) * 1000:.0f} mm under "
                              f"the case head and {(head[2] - on[2]) * 1000:.0f} mm behind it")
                    p = r5(on[:3])
                    how = ("on the magazine's line under the chamber, since the hold point put the hand ahead of the "
                           "magazine")
                if hand:
                    # the game's handguns hold within a few degrees of each other, the first game's hold points
                    # spread far wider: a handgun points in the hand as its template does
                    was = _down_deg(q)
                    q, sheet = self.template_grip_turn(tid)
                    self.note(f"the grip's turn: {_down_deg(q):.1f} degrees down from the bore, "
                              + ("as the template's sheet has it, so the gun points as the template does in the hand"
                                 if sheet else "as the game's handguns hold. The template's sheet gives its own")
                              + f". The first game's hold point gave {was:.1f}")
                    how += (". It turns as the template's grip does, so the gun points as the template does in the hand"
                            if sheet else f". It turns {tables.HANDGUN_GRIP_TURN:.0f} degrees down from the bore, as the "
                            "game's handguns hold")
            pts["mainGrip"] = self.point_node(nodes, "MainGrip", p, q)
            gs = self.plan.sheets.get(tid)
            if al and gs and "mainGrip" in gs["points"]:
                al["distances"]["grip"] = _dist_mm(p, gs["points"]["mainGrip"]["pos"])
            self.check("held at its grip: the hand sits on the grip, and the gun points where the hand points. The grip "
                       "point is " + how)
        else:
            self.note("it has no first-game hold point: the hand holds it at the template's grip")
        if not hand and "foregrip" in pg and pg["foregrip"] in node_of:
            p, q, _ = _place(lv.relative(pg["foregrip"], root))
            pts["foreGrip"] = self.point_node(nodes, "ForeGrip", p, q)
        elif hand and "mainGrip" in pts:
            # a handgun's support hand holds round the main grip, as the game's handguns have it
            pts["foreGrip"] = pts["mainGrip"]
            if "foregrip" in pg:
                self.summary["unbound"].append("the first game's fore grip of a handgun: the support hand holds at the main grip")
        if "stock" in pg and pg["stock"] in node_of and not hand:
            p, q, _ = _place(lv.relative(pg["stock"], root))
            pts["stock"] = self.point_node(nodes, "Stock", p, q)
        own = self.rails(info, row, pts, nodes, pg)
        for k, v in ap.items():
            if v is None:
                pts.pop(k, None)
            elif isinstance(v, str) and v in {n["name"] for n in nodes}:
                pts[k] = v
        f["points"] = pts
        if own:
            f["rails"] = own
        if info["travel"]:
            f["slideTravel"] = info["travel"]
        # calibers and fits
        cal = self.plan.calibers.get(info["caliberNumber"]) if info["caliberNumber"] is not None else None
        fit = self.plan.fits.get(info["familyNumber"]) if info["familyNumber"] is not None and not no_well else None
        if cal is not None and (cal.get("own") or (row and cal.get("game") not in row["calibers"])):
            f["calibers"] = [Plan.ref_of(cal)]
        if fit is not None and (fit.get("own") or (row and fit.get("game") != row["fit"])):
            f["fits"] = [Plan.ref_of(fit)]
        # the shot sound: the gun's own from the first game, else a template of another caliber sounds like its own
        # caliber. A choices file of an earlier run names the gun that run chose (or null for the template's): with the
        # gun's own shot, that is no choice of the author's. The recipe's own "shotSoundFrom" always is
        want = (cal or {}).get("game") or ((cal or {}).get("own") or {}).get("template")
        auto = None
        if row and want and want not in row["calibers"]:
            others = [g for g in self.plan.cat.rows if want in g["calibers"] and g["id"] != tid]
            others.sort(key=lambda g: (g["family"] != row["family"], g["size"] != row["size"],
                                       g["family"] not in tables.AUTO_FAMILIES))
            auto = others[0]["id"] if others else None
        snd = self.own_sounds(tid)
        chosen = said.get("shotSoundFrom", "own")
        if chosen != "own" and snd["shot"] and "shotSoundFrom" not in self.e["spec"] and chosen in (None, auto):
            chosen = "own"
        if chosen != "own":
            if chosen:
                f["shotSoundFrom"] = chosen
                self.summary["sound"] = f"the shot sound of {chosen} (your choice)"
            else:
                self.summary["sound"] = f"the template's shot sound (your choice)"
            snd["shot"] = False
        elif snd["shot"]:
            self.summary["sound"] = "its own shot from the first game, in place of the template's (sounds.json)"
        elif auto:
            f["shotSoundFrom"] = auto
            self.summary["sound"] = (f"the shot sound of {auto}, a game gun of its caliber {want}: "
                                     f"{tid} fires {', '.join(row['calibers'])}")
        elif row and want and want not in row["calibers"]:
            self.summary["sound"] = f"the template's shot sound: no game gun fires {want}"
        self.add_sounds(snd)
        self.e["record"]["shotSoundFrom"] = f.get("shotSoundFrom") if not snd["shot"] else "own"
        it["firearm"] = f
        # what does not carry over
        if row:
            missing = [m for m in info["modes"] if m not in row["modes"]]
            if missing:
                self.drop(f"its fire mode{'s' if len(missing) > 1 else ''} {', '.join(missing)}: {tid} offers "
                          + ", ".join(row["modes"]))
        self.drop("its recoil profile: recoil follows the template")
        if al:
            d = al["distances"]
            words = {"grip": "grip", "chamber": "chamber", "muzzle": "muzzle", "well": "magazine well"}
            far = ", ".join(f"your {words[k]} {d[k]:.0f} mm" for k in ("grip", "chamber", "muzzle", "well") if k in d)
            self.summary["placed"] = f"the sheet of {al['sheet']} puts the template's points this far from yours: {far}"
        if "well" in pts:
            self.check("a magazine goes in along the model's well, seats, and feeds: the bolt strips the top round from "
                       "where the model's magazine holds it")
        else:
            self.check("the magazine seats and feeds. The well moves with the chamber by the template's own distance, so "
                       "a magazine can sit apart from the model's well")
        if f.get("slideTravel"):
            self.check(f"the slide's drawn travel of {f['slideTravel'] * 1000:.1f} mm")
        own = [p["role"] for p in parts if p.get("motion")]
        rest = [p.get("role") or p.get("part") for p in parts if not p.get("motion")]
        if own:
            self.check("each part that moves as the first game moved it reaches both ends in the right place: " + ", ".join(own))
        if rest:
            self.check("each bound part moves with its part of the template: " + ", ".join(rest))
        self.check("it fires, feeds, ejects, and holds open as the template does")
        self.e["record"].update(mainGrip=grip_mode, parts=parts, points=pts)
        self.summary.update(caliber=cal["why"] if cal else None, fit=fit["why"] if fit else None)
        return it

    def template_grip_turn(self, tid):
        """(the turn of the template's main grip, True when from its sheet): else tables.HANDGUN_GRIP_TURN"""
        gs = self.plan.peek(tid)
        rot = (((gs or {}).get("points") or {}).get("mainGrip") or {}).get("rot")
        if rot:
            return list(umath.normalize(rot)), True
        h = math.radians(tables.HANDGUN_GRIP_TURN) / 2
        return [math.sin(h), 0.0, 0.0, math.cos(h)], False

    def grip_on_magazine(self, pg):
        """[x, y, z, case head] of the place on a handgun's magazine line where the hand holds it, or None without a
        chamber or magazine mount: on the line from the first game's magazine eject point to its mount (the way a
        magazine runs in the grip), else along the mount's up, tables.GRIP_ON_MAGAZINE "below" under the chambered
        round's case head, moved "ahead" along the bore"""
        lv, root = self.lv, self.root
        if "chamber" not in pg or "magazine" not in pg:
            return None
        head = _case_head(lv, pg["chamber"], root, self.plan.round_length(self.info["caliberNumber"]))
        seat, q, _ = umath.decompose(lv.relative(pg["magazine"], root))
        up = umath.normalize(umath.quat_rotate(q, (0.0, 1.0, 0.0)))
        if pg.get("magazineEject") is not None:
            e = umath.decompose(lv.relative(pg["magazineEject"], root))[0]
            run = _add(seat, e, -1.0)
            if sum(x * x for x in run) ** 0.5 >= 0.005:
                up = umath.normalize(run)
        if up[1] < 0.5:
            return None         # a magazine that does not run up into the gun is in no grip
        g = tables.GRIP_ON_MAGAZINE
        t = (head[1] - g["below"] - seat[1]) / up[1]
        out = _add(list(seat), up, t)
        out[2] += g["ahead"]
        return [0.0, out[1], out[2], head]

    # ------------------------------------------------------------------ its own sounds
    def own_sounds(self, tid):
        """which of the gun's first-game sounds have a counterpart on its template (tables.FIRST_GUN_SOUNDS), from the
        template sheet's sound sets and its magazines' sheets: {"shot": its own shot comes over, "jobs": one per sound
        that comes over, "left": first-game sounds with no counterpart, "nomag": a magazine's sounds with no magazine
        of its own converted with the gun, "kept": the template's sounds that stay,
        "dropped": why none come over, or None}. Nothing is written here (add_sounds)"""
        out = {"shot": False, "jobs": [], "left": [], "nomag": [], "kept": [], "dropped": None}
        info = self.info
        audio = info.get("audio")
        if self.e["spec"].get("sounds", True) is False:
            out["dropped"] = "its sounds: left out by the recipe (\"sounds\": false), so the template's sounds play"
        elif audio is None:
            out["dropped"] = "its sounds: it names no audio set, so the template's sounds play"
        elif audio == "missing":
            out["dropped"] = "its sounds: its audio set is not in the mod, so the template's sounds play"
        if out["dropped"]:
            return out
        have = [(k, v) for k, v in audio["fields"].items() if isinstance(v, dict) and isinstance(v.get("Clips"), list)
                and any(isinstance(c, dict) and c.get("m_PathID") for c in v["Clips"])]
        if not have:
            out["dropped"] = "its sounds: its audio set holds no sound, so the template's sounds play"
            return out
        gs = self.plan.sheet(tid)
        if gs is None:
            out["dropped"] = (f"its sounds: they need the template sheet of {tid}. Make it and convert again with --sheets, "
                              "and its own sounds come over")
            return out
        sets = list(gs.get("sounds") or [])
        if not sets:
            out["dropped"] = (f"its sounds: the sheet of {tid} names no sounds. Make it again with this TubeKit and convert "
                              "again, and its own sounds come over")
            return out
        gun_id = Plan.item_id_of(self.e)
        mags, mag_sets = [], []
        for m in self.plan.entries.values():
            if m["info"]["kind"] == "magazine" and m["info"]["family"] == info["familyNumber"] and m["choice"].get("template"):
                mags.append(Plan.item_id_of(m))
                ms = self.plan.sheet(m["choice"]["template"])
                mag_sets += [s for s in (ms or {}).get("sounds") or [] if s not in mag_sets]
        table = {k: (w, kind, fields) for k, w, kind, fields in tables.FIRST_GUN_SOUNDS}
        claimed = set()
        for k, ev in have:
            if k not in table:
                out["left"].append(k)
                continue
            words, kind, fields = table[k]
            base, _, sub = kind.partition(":")
            if base.startswith("AudioProfileMagazine") and not mags:
                out["nomag"].append(k)
                continue
            if base.startswith("AudioProfileMagazine"):
                cands, scope = [s for s in mag_sets if s["kind"] == base], [gun_id] + mags
            else:
                cands, scope = [s for s in sets if s["kind"] == base], [gun_id]
            if sub:
                named = [s for s in cands if ("safety" in (s["field"] + s["component"]).lower()) == (sub == "safety")]
                cands = named or [s for s in cands if id(s) not in claimed]
            events = []
            for s in cands:
                for fld in fields:
                    name = s["events"].get(fld)
                    if name and name not in events:
                        events.append(name)
            if not events:
                out["left"].append(k)
                continue
            claimed.update(id(s) for s in cands)
            out["jobs"].append(dict(field=k, words=words, ev=ev, events=events, scope=scope,
                                    shot=k in ("Shots_Main", "Shots_Suppressed")))
            out["shot"] = out["shot"] or k == "Shots_Main"
        used = {n for j in out["jobs"] for n in j["events"]}
        kept = {}
        for s in sets + mag_sets:
            words = tables.SOUND_SET_WORDS.get(s["kind"])
            if words is None:
                continue
            for fld, name in s["events"].items():
                if name not in used and fld not in kept.setdefault(words, []):
                    kept[words].append(fld)
        out["kept"] = [(w, f) for w, f in kept.items() if f]
        return out

    def add_sounds(self, snd):
        """the jobs of own_sounds written: each job's clips into the package's sounds folder and one sound replacement
        per template sound it replaces, kept to the gun (and to its magazines for a magazine's sound), with the lines
        Hand Work shows"""
        if not snd["jobs"]:
            if snd["dropped"]:
                self.drop(snd["dropped"])
            elif self.info.get("audio") not in (None, "missing"):
                self.drop("its sounds: none of them has a counterpart on the template, so the template's sounds play")
            return
        lines = []
        for job in snd["jobs"]:
            if job["shot"] and not snd["shot"]:
                lines.append(f"{job['words']}: your choice of shotSoundFrom plays, so the first game's {job['field']} is not used")
                continue
            files = self.clip_files(job["ev"])
            if not files:
                lines.append(f"{job['words']}: the clips of the first game's {job['field']} could not be read, so the "
                             "template's play")
                continue
            rep = {"files": files, "items": list(job["scope"])}
            for key, name, lo, hi in (("volume", "VolumeRange", 0.0, 4.0), ("pitch", "PitchRange", 0.25, 4.0)):
                r = job["ev"].get(name)
                if isinstance(r, dict) and isinstance(r.get("x"), (int, float)) and isinstance(r.get("y"), (int, float)):
                    a, b = sorted((min(hi, max(lo, float(r["x"]))), min(hi, max(lo, float(r["y"])))))
                    if abs(a - 1.0) > 1e-3 or abs(b - 1.0) > 1e-3:
                        rep[key] = [round(a, 3), round(b, 3)] if abs(a - b) > 1e-3 else round(a, 3)
            for name in job["events"]:
                self.plan.replacements.append(dict({"sound": name}, **rep))
            n = len(files)
            lines.append(f"{job['words']}: {n} clip{'s' if n != 1 else ''} of the first game's {job['field']} in place of "
                         f"the template's {', '.join(job['events'])}"
                         + (", and on its magazines" if len(job["scope"]) > 1 else ""))
        if snd["left"]:
            lines.append("no counterpart on the template, so left out: " + ", ".join(snd["left"]))
        if snd["nomag"]:
            lines.append("no magazine of its own converted with it, so its magazine sounds are left out: "
                         + ", ".join(snd["nomag"]))
        if snd["kept"]:
            lines.append("the template's own still play for " + "; ".join(f"the {w} ({', '.join(f)})" for w, f in snd["kept"]))
        if snd["shot"]:
            lines.append("the shot: your clips play in place of the template's whole shot, which also holds the game's echo "
                         "of the room. Put an echo in the clips if you want one")
        self.summary["sounds"] = lines
        self.check("its own sounds: each plays when it should, as loud as the game's guns, and the shot neither doubled "
                   "nor silent")

    def clip_files(self, ev):
        """the clips of a first-game AudioEvent written as WAV files into the package's sounds folder: their paths"""
        lv, audio = self.lv, self.info["audio"]
        out = []
        for pp in ev.get("Clips") or []:
            o = lv.res(pp, audio["obj"].assets_file) if isinstance(pp, dict) else None
            if o is None or o.type.name != "AudioClip":
                continue
            key = lv.key(o)
            if key not in self.plan.sound_files:
                try:
                    wav, inf = AU.clip_to_wav(o.read())
                except Exception as e:
                    self.note(f"a sound of its audio set could not be decoded ({e}). It is left out")
                    continue
                taken = set(self.plan.sound_files.values())
                base = AU.safe_name(inf.get("name"))
                name, k = base, 2
                while f"sounds/{name}.wav" in taken:
                    name, k = f"{base}_{k}", k + 1
                self.plan.sound_files[key] = self.cv.out.write_bytes(f"sounds/{name}.wav", wav)
            if self.plan.sound_files[key] not in out:
                out.append(self.plan.sound_files[key])
        return out

    def well_entry(self, pg, seat, q, nodes):
        """the well's insertion path from the first game: the first game drops an ejected magazine at its eject point
        (MagazineEjectPos) in the seated magazine's turn, and draws an inserted one gliding back to the mount, so the line
        from the eject point to the mount is the way a magazine goes in, and its length is how far it travels in the
        grip. A node at the eject point becomes the wellEntry point (format 4). Its direction is checked against two
        other measures the first game has: the mount's own up axis (the seated magazine's) and the up axis of the
        trigger that catches a magazine (ReloadTriggerWell). None when the eject point is missing or on the mount"""
        lv, root = self.lv, self.root
        g = pg.get("magazineEject")
        if g is None:
            self.note("the well's path: the first game's gun has no magazine eject point, so the template's path is kept")
            return None
        e, _, _ = _place(lv.relative(g, root))
        run = _add(seat, e, -1.0)
        length = sum(x * x for x in run) ** 0.5
        if length < 0.005:
            self.note("the well's path: the first game's magazine eject point is on the mount, so it gives no direction, "
                      "and the template's path is kept")
            return None
        d = umath.normalize(run)

        def off(axis_q):
            up = umath.normalize(umath.quat_rotate(axis_q, (0.0, 1.0, 0.0)))
            return math.degrees(math.acos(max(-1.0, min(1.0, sum(d[i] * up[i] for i in range(3))))))
        tilt = math.degrees(math.acos(max(-1.0, min(1.0, d[1]))))
        found = [("the seated magazine's up axis", off(q))]
        rw = pg.get("reloadWell")
        if rw is not None:
            _, rq, _ = umath.decompose(lv.relative(rw, root))
            found.append(("the magazine trigger's up axis", off(rq)))
        said = ", ".join(f"{w} {a:.1f}" for w, a in found)
        near = [w for w, a in found if a <= 5.0]
        sure = (f"{' and '.join(near)} agree{'s' if len(near) == 1 else ''} within 5 degrees" if near
                else "no other measure agrees within 5 degrees, so check it in the game")
        full, why = self.well_length(seat, q, d, length)
        e = _add(seat, d, -full)
        name = self.point_node(nodes, "WellEntry", e, [0.0, 0.0, 0.0, 1.0])
        self.summary["bound"].append(f"the well's path: from the mount toward the first game's magazine eject point, "
                                     f"{full * 1000:.0f} mm, running up and {'forward' if d[2] >= 0 else 'back'} "
                                     f"{tilt:.1f} degrees from the gun's up (degrees from it: {said}. {sure[0].upper() + sure[1:]})")
        self.note(why)
        self.check("a magazine slides into the well along the model's grip, from below it, and seats")
        return name

    def well_length(self, seat, q, d, first):
        """(the well's path length, the hand-work line that says why): long enough that at the path's start the
        magazine's top is at the mouth of the gun's well, as on the game's guns, where the game catches it. That is how
        far the gun reaches below the seat around the seated magazine (_well_reach) plus how far the magazine's top is
        above its root along the path: the package's own magazine of the gun's family, else the template magazine's
        sheet. Never shorter than the first game's eject distance (first), and that distance as it is when the path runs
        more than WELL_LEAN off the seated magazine's up"""
        lv, root, info = self.lv, self.root, self.info
        frame = umath.inverse(umath.trs(seat, q, (1, 1, 1)))
        dw = umath.normalize(umath.quat_rotate(_qinv(umath.normalize(q)), d))
        lean = math.degrees(math.acos(max(-1.0, min(1.0, dw[1]))))
        if lean > WELL_LEAN:
            return first, (f"the well's path keeps the first game's eject distance, {first * 1000:.0f} mm: it runs "
                           f"{lean:.0f} degrees off the magazine's own up, so the magazine is not measured along it")
        box, whose = None, None
        for m in self.plan.entries.values():
            if m["info"]["kind"] == "magazine" and m["info"]["family"] == info["familyNumber"]:
                b = _subtree_bounds(m["lv"], self.cv.mcache, m["root"], m["root"])
                if b:
                    box, whose = b, "its magazine's top is {t} mm above its root"
                    break
        if box is None:
            fit = self.plan.fits.get(info["familyNumber"]) or {}
            fname = fit.get("game") or (fit.get("own") or {}).get("template")
            mid = self.plan.cat.magazine_for_fit(fname, None) if fname else None
            ms = self.plan.peek(mid) if mid else None
            corners = []
            for o in (ms or {}).get("objects") or []:
                if not o.get("drawn") or not o.get("box"):
                    continue
                c, s = o["box"]["center"], o["box"]["size"]
                om = umath.trs(o.get("pos") or (0, 0, 0), o.get("rot") or (0, 0, 0, 1), o.get("scale") or (1, 1, 1))
                corners += [umath.point(om, p) for p in _box_corners([c[i] - s[i] / 2 for i in range(3)],
                                                                    [c[i] + s[i] / 2 for i in range(3)])]
            if corners:
                box = [min(p[i] for p in corners) for i in range(3)] + [max(p[i] for p in corners) for i in range(3)]
                whose = f"the top of the template magazine {mid} is {{t}} mm above its root, by its sheet"
        if box is None:
            return first, (f"the well's path keeps the first game's eject distance, {first * 1000:.0f} mm: no magazine of "
                           "its own is converted with it, and no sheet of a template magazine measures one")
        top = max(sum(p[i] * dw[i] for i in range(3)) for p in _box_corners(box[:3], box[3:]))
        cross = (box[0] - WELL_GROW, box[3] + WELL_GROW, box[2] - WELL_GROW, box[5] + WELL_GROW)
        reach = _well_reach(_gun_tris(lv, self.cv.mcache, root, frame), dw, cross)
        want = reach + top
        said = (f"the gun reaches {reach * 1000:.0f} mm below the seat around the magazine, and "
                + whose.format(t=f"{top * 1000:.0f}"))
        if want < first:
            return first, (f"the well's path keeps the first game's eject distance, {first * 1000:.0f} mm, longer than "
                           f"{want * 1000:.0f} mm, where {said}")
        return want, (f"the well's path is {want * 1000:.0f} mm long, so the game catches a magazine as its top reaches "
                      f"the well's mouth: {said}")

    def part_motion(self, role, g, name):
        """the first game's own motion of a bound part, as the item package's part motion in the node's own frame, or None
        when the part keeps the template's motion. One plain line a part either way (summary "motion")"""
        cls = self.info["cls"]
        f = _script(self.lv, self.root, "AudioClipSet")[2] or {}
        lines = self.summary.setdefault("motion", [])
        spec = MOTION_FIELDS.get(cls, {}).get(role)
        if spec is None:
            lines.append(f"{role} {name}: moves as the template's {role}, since the first game's {cls} gives no motion for it")
            return None
        got = first_motion(f, spec, cls)
        if isinstance(got, str):
            lines.append(f"{role} {name}: moves as the template's {role}, since {got}")
            return None
        interp, axis, values = got
        t = self.lv.trs[self.lv.go2tr[g]]
        lp, lr = t["m_LocalPosition"], t["m_LocalRotation"]
        m = motion_in_own_frame(interp, axis, values, [lp["x"], lp["y"], lp["z"]], [lr["x"], lr["y"], lr["z"], lr["w"]])
        if isinstance(m, str):
            lines.append(f"{role} {name}: moves as the template's {role}, since {m}")
            return None
        lines.append(f"{role} {name}: {motion_words(m)}, as the first game moved it (firearm.parts[].motion)")
        return m

    def axis_check(self, role, g, name):
        """a check in the game when the axis the first game turns the part about is not the gun's side-to-side axis,
        about which a template's parts turn"""
        n = (self.info.get("axes") or {}).get(g)
        if n is None:
            return
        m = self.lv.relative(g, self.root)
        v = [m[n], m[4 + n], m[8 + n]]
        ln = sum(x * x for x in v) ** 0.5 or 1.0
        import math
        ang = math.degrees(math.acos(min(1.0, abs(v[0]) / ln)))
        if ang > 10:
            self.check(f"the {role} {name}: the first game turns it about its own {'xyz'[n]} axis, {ang:.0f} degrees from the "
                       "gun's side-to-side axis. It now turns as the template's part does, about the template's axis")

    def point_node(self, nodes, name, pos, rot):
        nm = self.unique(name)
        nd = {"name": nm, "parent": nodes[0]["name"]}
        if any(abs(x) > 1e-7 for x in pos):
            nd["pos"] = r5(pos)
        if any(abs(a - b) > 1e-6 for a, b in zip(rot, (0, 0, 0, 1))):
            nd["rot"] = r5(rot, 6)
        nodes.append(nd)
        return nm

    def rails(self, info, row, pts, nodes, pg):
        """rail points: each first-game rail matched to a template rail of the same place, the nearest one when the
        template has several there. The template's rails come from its sheet when one is given, else from the tables.
        A first-game rail with no template rail at its place becomes a rail of the gun's own (format 4's firearm.rails):
        returned as a list, each on a node of its own"""
        own = []
        lv, root = self.lv, self.root
        # against the case head, as the sheet's rails are against the template's action
        cpos = (_case_head(lv, pg["chamber"], root, self.plan.round_length(info["caliberNumber"])) if "chamber" in pg
                else [0.0, 0.0, 0.0])
        trails = {}               # name -> (place, place against the action, or None)
        gs = self.plan.sheet(self.e["choice"]["template"])
        src = "the tables"
        if gs and gs["points"].get("action"):
            src = "its sheet"
            act = gs["points"]["action"]["pos"]
            for k, v in gs["points"].items():
                if not k.startswith(SH.RAIL) or re.search(r"(?i)muzzle|bayonet|stock|suppress", k):
                    continue
                rel = _add(v["pos"], act, -1.0)
                trails[k[len(SH.RAIL):]] = (_where(rel), rel)
        else:
            for k, v in ((row or {}).get("rails") or {}).items():
                trails[k] = (v, None)
        for mt in info["mounts"]:
            g = mt["go"]
            nm = self.node_of.get(g, lv.gos[g]["m_Name"])
            why = NO_RAIL_MOUNTS.get(mt["type"])
            if why:
                if mt["type"] != 2:
                    self.summary["unbound"].append(f"{nm}: {why}, which the template keeps as it has it")
                continue
            a = lv.relative(mt["front"], root) if mt["front"] is not None else lv.relative(g, root)
            b = lv.relative(mt["rear"], root) if mt["rear"] is not None else a
            mid = [(a[i] + b[i]) / 2 for i in (3, 7, 11)]
            rel = _add(mid, cpos, -1.0)
            place = _where(rel)
            cands = [(k, v) for k, v in trails.items() if v[0] == place]
            if not cands:
                own.append(self.own_rail(nm, mt, g, a, b, mid, cpos, nodes, place, src))
                continue
            name = min(cands, key=lambda kv: _dist_mm(kv[1][1], rel) if kv[1][1] is not None else 0.0)[0]
            trails.pop(name)
            _, q, _ = _place(lv.relative(g, root))
            pts["rail:" + name] = self.point_node(nodes, "Rail" + re.sub(r"[^A-Za-z0-9_]", "", name), mid, q)
            kind = tables.MOUNT_TYPES.get(mt["type"], str(mt["type"]))
            self.summary["bound"].append(f"rail:{name}: {nm} (a first-game {kind} mount {PLACES[place]}, the template's "
                                         f"rail from {src})")
            if mt["type"] != 0:
                self.check(f"the rail {name}: the first game's mount there was {kind}, not a Picatinny rail")
        return own

    def own_rail(self, nm, mt, g, a, b, mid, cpos, nodes, place, src):
        """a rail of the gun's own where the first game has a mount and the template has no rail: on a node at the
        middle of the mount's front and rear points, +z from the rear point to the front one (the mount's own forward
        when they meet), +y out of the rail on the side the mount is on (up on top, down underneath, out to the left or
        right). The node hangs on the mount's own node when the model has one, so a rail on a moving part moves with
        it. Its length is the distance between the points: 0, one place, when they meet, as the first game holds an
        attachment there. A Picatinny rail, whatever the first game's type"""
        lv, root = self.lv, self.root
        front, rear = [a[i] for i in (3, 7, 11)], [b[i] for i in (3, 7, 11)]
        run = _add(front, rear, -1.0)
        length = sum(x * x for x in run) ** 0.5
        m = lv.relative(g, root)
        _, q, _ = umath.decompose(m)
        z = umath.normalize(run) if length > 0.001 else umath.normalize(umath.quat_rotate(q, (0.0, 0.0, 1.0)))
        out = {"top": (0.0, 1.0, 0.0), "under": (0.0, -1.0, 0.0), "left": (-1.0, 0.0, 0.0), "right": (1.0, 0.0, 0.0)}[place]
        y = _add(out, z, -sum(out[i] * z[i] for i in range(3)))
        y = umath.normalize(y) if sum(c * c for c in y) > 1e-8 else (0.0, 1.0, 0.0)
        x = (y[1] * z[2] - y[2] * z[1], y[2] * z[0] - y[0] * z[2], y[0] * z[1] - y[1] * z[0])
        rot = umath.m3_to_quat([x[0], y[0], z[0], x[1], y[1], z[1], x[2], y[2], z[2]])
        name = self.unique("Rail" + re.sub(r"[^A-Za-z0-9_]", "", nm))
        parent = self.node_of.get(g)
        nd = {"name": name, "parent": parent or nodes[0]["name"]}
        if parent:
            # in the mount node's own frame
            pos = umath.point(umath.inverse(m), mid)
            rot = _qmul(_qinv(umath.normalize(q)), rot)
        else:
            pos = mid
        rot = rot if rot[3] >= 0 else [-c for c in rot]
        if any(abs(c) > 1e-7 for c in pos):
            nd["pos"] = r5(pos)
        if any(abs(u - v) > 1e-6 for u, v in zip(rot, (0, 0, 0, 1))):
            nd["rot"] = r5(rot, 6)
        nodes.append(nd)
        node = name
        rail = {"name": node, "node": node, "length": round(length, 5)}
        kind = tables.MOUNT_TYPES.get(mt["type"])
        kind = f"{kind} mount" if kind else f"mount of type {mt['type']}"
        self.summary["bound"].append(f"rail {node}: {nm} (a first-game {kind} {PLACES[place]}): the template has "
                                     f"no rail there in {src}, so the gun has a Picatinny rail of its own there, "
                                     + (f"{length * 1000:.0f} mm long" if length > 0.001 else "one place long, as the first game's"))
        self.check(f"the rail {node}: one of the game's lights or lasers goes on and comes off, and the gun stores with it on"
                   + (f". The first game's mount there was a {kind}, not a Picatinny rail" if mt["type"] != 0 else ""))
        return rail
